# Assembles every driver of make.bat / make_pcm.bat with the current engine and compares it with the shipped binary.
import re,subprocess,sys,os
from concurrent.futures import ThreadPoolExecutor
F=sys.argv[1]; W=sys.argv[2]; CA=F+'/../Tools/ca65.exe'; LD=F+'/../Tools/ld65.exe'
jobs=[]
for d,bats in (('Nsf',('make.bat','make_pcm.bat')),('Rom',('make.bat','make_pcm.bat'))):
    for b in bats:
        t=open(f'{F}/{d}/{b}',encoding='utf-8',errors='replace').read()
        var={'%1':'4000'}
        for k,v in re.findall(r'(?m)^SET (\w+)=(.*)$',t): var['%'+k+'%']=v.strip()
        for line in t.splitlines():
            if not line.startswith('CALL :Compile'): continue
            for _ in range(3):
                for k,v in var.items(): line=line.replace(k,v)
            q=re.findall(r'"([^"]*)"',line)
            defs=[x for x in q if '-D' in x][0]; cb=[x for x in q if 'CODEBANKS' in x]
            tail=line.split('"')[-1].strip(' ,').split(',')
            cfg=line.split()[2].strip(',')
            jobs.append((d,cfg,cb[0].split('=')[1] if cb else None,defs.split(),tail[0].strip(),tail[1].strip() if len(tail)>1 else 'bin'))
def run(j):
    d,cfg,cb,defs,name,ext=j
    ref=f'{F}/{d}/{name}.{ext}'
    if not os.path.exists(ref): return ('missing',name)
    o=f'{W}/{d}_{name}'
    c=open(f'{F}/{d}/{cfg}',encoding='utf-8-sig').read()
    if cb: c=c.replace('{CODEBANKS}',cb)
    open(o+'.cfg','w').write(c)
    r=subprocess.run([CA,'nsf.s' if d=='Nsf' else 'rom.s','-g','-o',o+'.o']+defs,cwd=f'{F}/{d}',capture_output=True,text=True)
    if r.returncode: return ('ASM ERROR',name,r.stderr[:300])
    r=subprocess.run([LD,'-C',o+'.cfg','-o',o+'.out',o+'.o'],cwd=f'{F}/{d}',capture_output=True,text=True)
    if r.returncode: return ('LINK ERROR',name,r.stderr[:300])
    a=open(o+'.out','rb').read(); b=open(ref,'rb').read()
    for x in ('.cfg','.o','.out'): os.remove(o+x)
    return ('same' if a==b else 'DIFFERENT',name,len(a),len(b),sum(x!=y for x,y in zip(a,b)))
with ThreadPoolExecutor(6) as ex: res=list(ex.map(run,jobs))
from collections import Counter
print(Counter(r[0] for r in res))
for r in res:
    if r[0]!='same': print(*r)
