# The decoded sounds of a WR550400 / WR550402 against the recording of the real chip.
# recording = curve(decoder output), through two input capacitors. ONE curve for all the sounds, fitted with 4 of them and tested with the other 4.
import numpy as np,wave,sys
from chip import sounds
from dec import decode,OKI,IMA
name=sys.argv[1]; WR=float(sys.argv[2]); fs=44100
w=wave.open(name+'.wav'); a=np.frombuffer(w.readframes(1<<30),dtype='<i2').astype(float); S=sounds(name+'.logicdata'); starts=[];i=fs//2
while i<len(a):
    if a[i]>1500 and np.abs(a[i-3000:i-300]).max()<1200: starts.append(i/fs); i+=int(.12*fs)
    i+=1
p1,p2=46.33,15.38   # the two input capacitors (measured with the ramps of the WR550402)
def undo(s,dur):
    i=int((s-.05)*fs); n=int((dur+.05)*fs); y=a[i:i+n].copy(); off=y[:1500].mean()
    def run(o): z=y-o; I1=np.cumsum(z)/fs; I2=np.cumsum(I1)/fs; return z+(p1+p2)*I1+p1*p2*I2
    u0=run(off); u1=run(off+1); e0=u0[-2000:].mean(); e1=u1[-2000:].mean(); return i,run(off-e0/(e1-e0))
def voice(s,tab,no8):
    v=i=0;V=[];T=[]
    for adr,t,q in s:
        if adr==0xF0000: break
        o,st=decode(q,tab,v=v,i=i,no8=no8); v,i=o[-1],st[-1]; V.append(o); T.append(t-s[0][1][0])
    return np.concatenate(V).astype(float),np.concatenate(T)
KN=np.concatenate([np.arange(0,900,40),np.arange(900,2100,150),np.arange(2100,4200,300)]).astype(float)
def basis(V):
    V=np.clip(V,0,4095); B=np.zeros((len(V),len(KN))); j=np.clip(np.searchsorted(KN,V,side='right')-1,0,len(KN)-2); f=(V-KN[j])/(KN[j+1]-KN[j]); r=np.arange(len(V)); B[r,j]=1-f; B[r,j+1]=f; return B
def drift(n,slow):
    t=np.arange(n)/slow; nk=max(2,int(n/slow)+1); D=np.zeros((n,nk+1)); j=np.minimum(t.astype(int),nk-1); f=t-j; r=np.arange(n); D[r,j]=1-f; D[r,j+1]=f; return D
def solve(A,y): return np.linalg.solve(A.T@A+np.eye(A.shape[1])*1e-3,A.T@y)
def fit(V,y,slow=400): A=np.hstack([basis(V),drift(len(V),slow)]); c=solve(A,y); return c[:len(KN)],A[:,len(KN):]@c[len(KN):],y-A@c
def measure(k,V,TC):
    P0=fs/WR; dur=(S[k][-1][1][-1]-S[k][0][1][0])*RC/WR+.35; dur=min(dur,(starts[k+1] if k+1<len(starts) else len(a)/fs)-starts[k]-.06); i0,u=undo(starts[k],dur); c=np.concatenate([[0],np.cumsum(u)]); g=np.arange(len(c)); base=starts[k]*fs-i0
    n=len(V); Y=np.empty(n); prev=None; T=TC*RC/WR*fs; lags=[]
    for s in range(0,n,600):
        e=min(n,s+600); best=(1e18,)
        for lag in (np.arange(-8,-3,.1) if prev is None else np.arange(prev-.5,prev+.5,.05)):
            x=base+T[s:e]+lag*P0; y=(np.interp(x+.9*P0,g,c)-np.interp(x+.3*P0,g,c))/(.6*P0); er=fit(V[s:e],y)[2]
            if (er**2).mean()<best[0]: best=((er**2).mean(),lag,y)
        prev=best[1]; lags.append(round(float(prev),2)); Y[s:e]=best[2]
    return Y,lags
RC=1/np.median(np.diff(S[0][0][1])); print(name,'rate in the capture %.0f, in the recording %.1f'%(RC,WR))
def r2(e,y): return 1-e.var()/y.var()
for title,tab,no8 in (('OKI',OKI,False),('OKI without the 1/8 term',OKI,True),('IMA',IMA,False)):
    R=[]
    for k in range(8):
        V,TC=voice(S[k],tab,no8); Y,lags=measure(k,V,TC); cc,dd,er=fit(V,Y); m=slice(130,len(V)-130); R.append((V,Y,cc,dd)); 
        if tab is OKI and not no8: print('  sound',k,'lag',lags[:3],'own curve: whole %.4f voice %.4f'%(r2(er,Y-dd),r2(er[m],(Y-dd)[m])))
    # one common curve, from the even sounds, tested in the odd ones (and the other way round)
    out=[]
    for tr,te in ((range(0,8,2),range(1,8,2)),(range(1,8,2),range(0,8,2))):
        A=np.zeros((len(KN),)*2); b=np.zeros(len(KN))
        for k in tr: B=basis(R[k][0]); D=drift(len(B),400); y=R[k][1]; Q,_=np.linalg.qr(D+1e-12*np.random.rand(*D.shape)); B-=Q@(Q.T@B); y=y-Q@(Q.T@y); A+=B.T@B; b+=B.T@y
        c=np.linalg.solve(A+np.eye(len(KN))*1e-3,b)
        for k in te: p=basis(R[k][0])@c; D=drift(len(p),400); e=R[k][1]-p; e=e-D@solve(D,e); y=R[k][1]-D@solve(D,R[k][1]); m=slice(130,len(p)-130); out.append((k,r2(e[m],y[m])))
    print(' ',title,': voice explained by the curve of OTHER sounds:',' '.join('%d:%.3f'%x for x in sorted(out)))
