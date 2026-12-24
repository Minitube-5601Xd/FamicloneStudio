import numpy as np,sys
n=sys.argv[1]; O=np.fromfile('seq/%s.sum'%n,'<i4').reshape(-1,14)//8; N=np.fromfile('seq/%s.nk'%n,'<i2').reshape(-1,2).astype(int).sum(1)
fm=-O[:,:9]; dr=O[:,9:]//2; T=(fm+np.sign(fm)).sum(1)+2*(dr+np.sign(dr)).sum(1); d=T[:-1]-N[1:len(T)]; v,c=np.unique(d[1500:],return_counts=True); d=d-v[c.argmax()]
W=[tuple(map(int,l.split())) for l in open('seq/%s.log'%n) if l[0]!='#']; bad=np.flatnonzero(d[1500:])+1500
st=[bad[0]]+[int(b) for a,b in zip(bad,bad[1:]) if b-a>40]; print(n,len(bad),'in',len(st),'groups')
R={}
from collections import Counter
C=Counter()
for b in st:
    w=[x for x in W if b-3<=x[0]<=b+1]; C.update(('%02x'%x[1])[0]+'x' if x[1]>=16 else '%02x'%x[1] for x in w[-1:]) if w else C.update(['none'])
print(C)
for b in st[:int(sys.argv[2])]:
    e=[x for x in bad if b<=x<b+400]; print(int(b),'n',len(e),'max',int(np.abs(d[e]).max()),['%d:%02x=%02x'%x for x in W if b-6<=x[0]<=b+1])
