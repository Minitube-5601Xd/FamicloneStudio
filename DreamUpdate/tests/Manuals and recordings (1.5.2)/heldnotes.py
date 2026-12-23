# How many notes sound at the same time in a recording : python heldnotes.py file.wav   (48 kHz, needs numpy and scipy)
# Held notes only: a peak that keeps its frequency and level in 3 windows, 60 ms apart.
import sys,numpy as np
from scipy.io import wavfile
from collections import Counter
r,x=wavfile.read(sys.argv[1],mmap=True); n=6144; w=np.blackman(n); pad=65536; hop=int(r*0.06)
def peaks(i):
    y=np.array(x[i:i+n],float); y=y.mean(1) if y.ndim>1 else y
    S=abs(np.fft.rfft(y*w,pad)); lo,hi=int(90*pad/r),int(4000*pad/r); s=S[lo:hi]; med=np.median(s)
    pk=np.where((s[1:-1]>s[:-2])&(s[1:-1]>=s[2:])&(s[1:-1]>max(med*8,s.max()*0.05)))[0]+1
    return [((lo+p)*r/pad,s[p]) for p in pk]
L=[peaks(i) for i in range(0,len(x)-n,hop)]; out=[]
for k in range(1,len(L)-1):
    P=[(f,a) for f,a in L[k] if all(any(abs(f-g)<1.2 and 0.6<a/b<1.7 for g,b in L[j]) for j in (k-1,k+1))]; F=[]
    for f,a in P:
        if any(round(f/g)>1 and abs(f/g-round(f/g))*g<3.5 for g,b in F): continue
        F.append((f,a))
    out.append((len(F),round(k*hop/r,2),[(round(float(f),1),int(a/1000)) for f,a in F]))
print(sorted(Counter(o[0] for o in out).items()))
for o in sorted(out,reverse=True)[:25]: print(o)
print('--- without the mains hum and with a tighter harmonic rule')
from itertools import product
res=[]
for k in range(1,len(L)-1):
    P=[(f,a) for f,a in L[k] if all(any(abs(f-g)<1.2 and 0.6<a/b<1.7 for g,b in L[j]) for j in (k-1,k+1)) and not (abs(f/50-round(f/50))*50<1.6 and a<130e3)]
    if not P: continue
    m=max(a for _,a in P); P=[p for p in P if p[1]>0.12*m]
    # smallest set of fundamentals (allowing a fundamental at f, f/2, f/3) that explains every peak
    F=[]
    for f,a in P:
        if any(abs(f/g-round(f/g))*g<max(2.5,f*0.0015) and round(f/g)>=1 for g in F): continue
        F.append(f)
    if len(F)>1:
        # merge if two "fundamentals" are 2x and 3x of a common lower one
        G=list(F); 
        for a in F:
            for b in F:
                if b>a and abs(b/a-1.5)<0.002: G=[g for g in G if g!=b]
        F=G
    res.append((len(F),round(k*hop/r,2),[round(float(f),1) for f in F]))
print(sorted(Counter(o[0] for o in res).items()))
for o in sorted(res,reverse=True)[:16]: print(o)
