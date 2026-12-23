# python -I cmp.py <results folder of run.sh> <UnitTests folder>
import os,glob,re,collections,sys
R=sys.argv[1].rstrip('/\\')+'/'; S=sys.argv[2].rstrip('/\\')+'/'
c=collections.defaultdict(collections.Counter); diff=[]
fs=[x for x in os.listdir(R+'up') if not x.endswith('.log')]; fn=[x for x in os.listdir(R+'new') if not x.endswith('.log')]; print('only in one:',sorted(set(fs)^set(fn)))
for f in sorted(set(fs)&set(fn)):
    k=f[-6:] if f.endswith(('ut.txt','fs.txt')) else f.rsplit('.',1)[-1]; a=open(R+'up/'+f,'rb').read(); b=open(R+'new/'+f,'rb').read()
    if k=='fs.txt': a=re.sub(rb'Version="[^"]*"',b'',a,1); b=re.sub(rb'Version="[^"]*"',b'',b,1)
    c[k]['identical' if a==b else 'DIFFERENT']+=1
    if a!=b: diff.append((f,len(a),len(b)))
for k in c: print(' ',k,dict(c[k]))
print('files:',sum(sum(x.values()) for x in c.values()),' different:',len(diff),diff[:20])
rn=lambda f: R+'new/'+os.path.basename(f)[:-18]+'.ut.txt'
print('reference files of FamiStudio itself:',{os.path.basename(f)[:-18]:open(f,'rb').read().replace(b'\r',b'')==open(rn(f),'rb').read().replace(b'\r',b'') for f in glob.glob(S+'*_FamiStudioRef.txt') if os.path.exists(rn(f))})
