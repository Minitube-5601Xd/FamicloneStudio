# Sample rate from the mirror images of a DAC without filter. If y = hold(x) at rate F, the spectrum repeats every F:
# correlate the (complex, hold-corrected) spectrum X(f) with X(f+F) for each F.
import sys,numpy as np,wave
a,l=float(sys.argv[1]),float(sys.argv[2]); lo,hi=(float(sys.argv[3]),float(sys.argv[4])) if len(sys.argv)>4 else (3000,17000)
w=wave.open('../dec23/r2/ab.wav'); w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int(l*48000)),'<i2').reshape(-1,2).astype(float).mean(1)
n=len(x); x=x-x.mean(); x*=np.hanning(n); N=1<<int(np.ceil(np.log2(n*2))); X=np.fft.rfft(x,N); df=48000/N
def score(F):
    k=int(round(F/df)); f=np.arange(len(X))*df
    # base band f in (150, F-150), shifted by F.  Hold: H(f)=sinc(f/F)*exp(-i pi f/F) -> H(f+F)/H(f) = -f/(f+F) * -1...
    m=(f>150)&(f+F<17500)&(f<F-150); A=X[m]; B=X[np.flatnonzero(m)+k]
    A=A/np.maximum(abs(A),1e-9)*np.minimum(abs(A),np.percentile(abs(A),99)); B=B/np.maximum(abs(B),1e-9)*np.minimum(abs(B),np.percentile(abs(B),99))
    wt=f[m]/(f[m]+F); C=A*wt
    # allow an unknown time shift (phase slope between images is constant = 2 pi F t0): only one constant phase
    return abs((C.conj()*B).sum())/np.sqrt((abs(C)**2).sum()*(abs(B)**2).sum())
Fs=np.arange(lo,hi,df); s=np.array([score(F) for F in Fs]); o=np.argsort(-s); got=[]
for i in o:
    if all(abs(Fs[i]-g)>20 for g in got): got.append(Fs[i]); print('  %.2f Hz  %.3f'%(Fs[i],s[i]))
    if len(got)>=6: break
print('  noise floor (median) %.3f'%np.median(s),' resolution %.2f Hz'%df)
