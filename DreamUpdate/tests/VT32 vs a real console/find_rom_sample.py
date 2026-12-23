# finds a ROM sample inside a recording and measures its playback rate
import sys,numpy as np,wave,os,time
from multiprocessing import Pool
FS=6000
def load(p):
    w=wave.open(p); fs=w.getframerate(); y=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)/32768; k=fs//FS; return y[:len(y)//k*k].reshape(-1,k).mean(1)
def rsmp(x,r0,r1):
    n=int((len(x)-2)*r1/r0); t=np.arange(n)*r0/r1; i=t.astype(int); f=t-i; return (x[i]*(1-f)+x[i+1]*f)
def job(a):
    path,rates,segs=a; y=load(path); y=np.diff(y,prepend=0)          # first difference: weigh the highs, drop rumble
    N=1<<17; L=int(FS*0.5)+8; hop=N-L; out=[]
    E=np.concatenate([[0],np.cumsum(y.astype(float)**2)]); ch=[(s,np.fft.rfft(y[s:s+N],N)) for s in range(0,len(y),hop)]
    for r in rates:
        for name,x in segs:
            s=np.diff(rsmp(x[:int(r*0.5)],r,FS),prepend=0).astype(np.float32); s-=s.mean(); es=np.sqrt((s*s).sum()); S=np.conj(np.fft.rfft(s,N)); best=(0,0)
            for st,Y in ch:
                c=np.fft.irfft(Y*S,N)[:hop]; n=min(hop,len(y)-st-len(s)); 
                if n<=0: continue
                e=np.sqrt(np.maximum(E[st+len(s):st+len(s)+n]-E[st:st+n],1e-3)); q=np.abs(c[:n])/(e*es); j=int(q.argmax())
                if q[j]>best[0]: best=(float(q[j]),(st+j)/FS)
            out.append((best[0],r,best[1],name))
    return out
if __name__=='__main__':
    rom=np.fromfile(sys.argv[1],np.uint8,offset=16); m=rom[0x3e0000:0x3e0000+107397].astype(np.float32)-128; f1=rom[0x3fa400:0x3fa400+3021].astype(np.float32)-128
    segs=[('m%d'%o,m[o:]) for o in (30000,)]
    lo,hi,step=float(sys.argv[2]),float(sys.argv[3]),float(sys.argv[4]); rates=np.arange(lo,hi,step); t=time.time()
    with Pool(int(os.environ.get("P","3"))) as p:
        for path in sys.argv[5:]:
            r=sum(p.map(job,[(path,rates[i::27],segs) for i in range(27)],chunksize=1),[]); r.sort(reverse=True)
            print(os.path.basename(path),'%.0fs'%(time.time()-t),[(round(a,3),round(float(b),1),round(c,2),d) for a,b,c,d in r[:8]],flush=True)
