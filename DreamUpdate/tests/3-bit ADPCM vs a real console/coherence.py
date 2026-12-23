# Coherence, gain and exact rate, following the drift of the clock :  python -I coherence.py emulator.wav console.wav   (48 kHz mono, see README)
import sys,wave,numpy as np
def load(p):
    w=wave.open(p); return np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float64)/32768
ref=load(sys.argv[1]); R=load(sys.argv[2]); fs=48000
def bp(y,a,b):
    F=np.fft.rfft(y); f=np.fft.rfftfreq(len(y),1/fs); F[(f<a)|(f>b)]=0; return np.fft.irfft(F,len(y))
segs=[(11.90,60.8640,0.97388,0.55),(12.50,61.4801,0.97388,0.40),(14.70,63.7611,0.97380,1.30)]
n=2048; h=np.hanning(n); Sxx=Syy=0; Sxy=0; tot=[]
for s,t,r,D in segs:
    m=int(D*fs/r); pad=2000; q=np.interp((np.arange(m+2*pad)-pad)*r+s*fs,np.arange(len(ref)),ref); x=R[int(t*fs)-pad:int(t*fs)+m+pad]
    qb,xb=bp(q,200,3700),bp(x,200,3700); K=[];Lg=[];W=[]
    for k in range(pad,pad+m-n,512):
        a=qb[k:k+n]*h; c=np.array([a@(xb[k+l:k+l+n]*h) for l in range(-60,61)]); e=np.sqrt((a@a)*((xb[k:k+n]*h)@(xb[k:k+n]*h)))+1e-9; j=int(np.argmin(c)) # inverted polarity
        if 0<j<120 and -c[j]/e>0.7:
            d=(c[j-1]-c[j+1])/(2*(c[j-1]-2*c[j]+c[j+1])); K.append(k); Lg.append(j-60+d); W.append(-c[j]/e)
    p=np.polyfit(K,Lg,min(4,len(K)//4),w=W); res=np.array(Lg)-np.polyval(p,K); keep=abs(res)<1.0; p=np.polyfit(np.array(K)[keep],np.array(Lg)[keep],min(5,keep.sum()//4)); 
    lag=np.polyval(p,np.arange(len(q))); rate=1-np.gradient(lag); idx=np.arange(len(q))+lag; x2=-np.interp(idx,np.arange(len(x)),x)
    a,b=bp(q,200,3700)[pad:pad+m],bp(x2,200,3700)[pad:pad+m]; kk=np.array(K)[keep]
    print('piece %.1fs: frames %d of %d, corr %.4f, lag %.1f..%.1f samples, rate of the chip %.1f..%.1f Hz'%(s,keep.sum(),len(range(pad,pad+m-n,512)),a@b/np.sqrt((a@a)*(b@b)),lag[kk].min(),lag[kk].max(),7990.06*(r/(1+np.gradient(lag)))[kk].min(),7990.06*(r/(1+np.gradient(lag)))[kk].max()))
    for k in range(kk.min(),kk.max(),n//4):
        A=np.fft.rfft(q[k:k+n]*h); B=np.fft.rfft(x2[k:k+n]*h); Sxx=Sxx+abs(A)**2; Syy=Syy+abs(B)**2; Sxy=Sxy+A*np.conj(B)
f=np.fft.rfftfreq(n,1/fs); C=abs(Sxy)**2/(Sxx*Syy); H=abs(Sxy)/Sxx
print('Hz    coherence gain dB  real level dB')
for a in range(100,3900,200):
    i=(f>=a)&(f<a+200); print('%4d  %.3f  %6.1f %6.1f'%(a+100,(C[i]*Syy[i]).sum()/Syy[i].sum(),10*np.log10((H[i]**2*Sxx[i]).sum()/Sxx[i].sum()),10*np.log10(Syy[i].mean())))
