# Lines up pieces of the emulated clip with the real recording : speed ratio and correlation of the waveforms (8 kHz, 300 to 3300 Hz)
import sys,wave,numpy as np
def load8(p,a=300,b=3300):
    w=wave.open(p); y=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float64)/32768; y=y[:len(y)//48*48]
    F=np.fft.rfft(y); f=np.fft.rfftfreq(len(y),1/48000); F[(f<a)|(f>b)]=0; return np.fft.irfft(F[:len(y)//12+1],len(y)//6)/6
def search(ref,R,D,rs,starts,t0=0,fs=8000):
    N=1<<int(np.ceil(np.log2(len(R)+int(D*fs*1.2)))); FR=np.fft.rfft(R,N); cs=np.concatenate([[0],np.cumsum(R**2)]); out=[]
    for s in starts:
        best=[]
        for r in rs:
            n=int(D*fs/r); q=np.interp(np.arange(n)*r+s*fs,np.arange(len(ref)),ref); q=q-q.mean()
            c=np.fft.irfft(FR*np.conj(np.fft.rfft(q,N)),N)[:len(R)-n]; e=np.sqrt(np.maximum(cs[n:n+len(c)]-cs[:len(c)],1e-6)*max(q@q,1e-6)); c=c/e; j=int(abs(c).argmax()); best.append((round(float(abs(c[j])),3),int(np.sign(c[j])),round(float(r),5),round(t0+j/fs,3)))
        best.sort(reverse=True); out.append((s,best[:3]))
    return out
if __name__=='__main__':
    ref=load8(sys.argv[1]); R=load8(sys.argv[2]); t0,t1=float(sys.argv[3]),float(sys.argv[4]); D=float(sys.argv[5]); lo,hi,st=map(float,sys.argv[6:9])
    for s,b in search(ref,R[int(t0*8000):int(t1*8000)],D,np.arange(lo,hi,st),[float(x) for x in sys.argv[9:]],t0): print('ref %.1fs'%s,b,flush=True)
