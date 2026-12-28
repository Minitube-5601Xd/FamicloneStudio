# Joins the results of the fuzz runs : each different error once, shorter, with how many runs had it.
import sys,re,glob,collections
d=collections.OrderedDict()
for f in sys.argv[1:]:
    t=open(f,encoding='utf-8',errors='replace').read()
    for b in re.split(r'(?m)^(?=\*\*\* |  \S.*seed \d+|exit )',t):
        if not b.startswith('***'):
            if b.strip().startswith('exit') and b.strip()!='exit 0' or 'seed' in b[:200]: print(f.split('/')[-1],b.strip())
            continue
        L=b.strip().split('\n'); st=[re.sub(r'\s+at (FamiStudio\.)?(.*?)\(.*?\) in .*\\(\w+\.cs):line (\d+)',r'\2 \3:\4',l).strip() for l in L[1:] if l.strip().startswith(('at ','line ','the text'))]
        a=[l.strip() for l in L if l.strip().startswith('after:')]; m=re.search(r'after: (.*)',b)
        k=L[0][:160] if not st else L[0][:60]+' || '+re.sub(r'\d+','#',st[0]) if not st[0].startswith(('line','the')) else re.sub(r'\d+','#',L[0][:60]+st[0][:60])
        k=re.sub(r'\d+','#',k)
        if k in d: d[k][0]+=1
        else: d[k]=[1,L[0][:200],st[:int(9)],(m.group(1) if m else '')[-420:]]
for n,h,st,a in d.values(): print(f'\n[{n}] {h}'); [print('     ',s[:150]) for s in st]; print('   after:',a) if a else None
