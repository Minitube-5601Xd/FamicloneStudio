# where in the video does something play at 6275.8 Hz : findabl.py part parts
import sys,numpy as np,wave
q,Q=int(sys.argv[1]),int(sys.argv[2]); w=wave.open('../dec23/r2/ab.wav'); T=w.getnframes()/48000; a,b=T*q/Q,T*(q+1)/Q
N=1<<16; H=int(.25*48000); F=6275.8; df=48000/N; f=np.arange(N//2+1)*df; win=np.hanning(H)
def sc(X,F):
    k=int(round(F/df)); m=(f>300)&(f<F-200); i=np.flatnonzero(m); A,B=X[i]*f[i]/(f[i]+F),X[i+k]; r=abs((A.conj()*B).sum())/np.sqrt((abs(A)**2).sum()*(abs(B)**2).sum()+1e-9); return r
out=[]
w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int((b-a)*48000)+H),'<i2').reshape(-1,2).astype(float).mean(1)
for p in range(0,len(x)-H,H//2):
    y=x[p:p+H]; r=y.std()
    if r<60: continue
    X=np.fft.rfft((y-y.mean())*win,N); s=max(sc(X,F+d) for d in (-.7,0,.7)); o=np.median([sc(X,F+d) for d in (-700,-400,-230,230,400,700)])
    if s>.35 and s>2.5*o: out.append((a+p/48000,s,o,r))
g=[]
for t,s,o,r in out:
    if g and t-g[-1][1]<.3: g[-1][1]=t; g[-1][2]=max(g[-1][2],s); g[-1][3]=max(g[-1][3],r)
    else: g.append([t,t,s,r])
for t0,t1,s,r in g: print('%7.2f (%d:%05.2f) to %7.2f  score %.2f  loudness %d'%(t0,t0//60,t0%60,t1+.25,s,r))
