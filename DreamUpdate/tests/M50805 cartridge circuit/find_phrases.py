# Finds the 8 phrases of the chip (digital recordings) in a recording of the cartridge, at 10 kHz, 300 to 3400 Hz
import sys,wave,numpy as np
def pick(res):
    o=[]
    for t in res:
        if t[0]>0.45 and all(abs(t[3]-u[2])>0.05 for u in o): o.append((float(t[0]),t[1],float(t[3])))
    return sorted(o,key=lambda t:t[2])
D,p,t0,t1=sys.argv[1],sys.argv[2],float(sys.argv[3]),float(sys.argv[4])
w=wave.open(p); w.setpos(min(int(t0*48000),w.getnframes())); y=np.frombuffer(w.readframes(int((t1-t0)*48000)),np.int16).astype(np.float64)/32768; y=y[:len(y)//48*48]
def bp(y,a,b,fs):
    F=np.fft.rfft(y); f=np.fft.rfftfreq(len(y),1/fs); F[(f<a)|(f>b)]=0; return F
if len(y)<48000*3: sys.exit()
Y=bp(y,300,3400,48000); m0=len(y)*10//48; y=np.fft.irfft(Y[:m0//2+1],m0)*m0/len(y); N=1<<int(np.ceil(np.log2(len(y)+20000))); FY=np.fft.rfft(y,N); cs=np.concatenate([[0],np.cumsum(y*y)]); y=None
for k in range(8):
    w=wave.open('%s/aerobics%d.wav'%(D,k)); x=np.frombuffer(w.readframes(99999),np.int16).astype(float); x=np.fft.irfft(bp(x,300,3400,10000),len(x)); res=[]
    for r in [0.993]:
        m=int(len(x)/r); q=np.interp(np.arange(m)*r,np.arange(len(x)),x); c=np.fft.irfft(FY*np.conj(np.fft.rfft(q,N)),N)[:m0-m]; e=cs[m:m+len(c)]-cs[:len(c)]; c=c/np.sqrt((e+1e-4*e.max())*(q@q)); 
        for j in np.argsort(-abs(c))[:4000:1]: res.append((round(float(abs(c[j])),3),int(np.sign(c[j])),round(float(r),4),round(t0+j/10000,3)))
    res.sort(reverse=True); print('%4d s phrase %d'%(t0,k),pick(res),flush=True)
