import os; os.environ['OPENBLAS_NUM_THREADS']='1'
import numpy as np,sys,wave
from multiprocessing import Pool
ROM=r"<project>\Chip research\UM5100 research\ROM3.BIN"
rom=np.fromfile(ROM,np.uint8); FR=16000;HOP=160;NF=512;WIN=np.hanning(400)
def bits(k): return np.unpackbits(rom[k*2048:k*2048+2048])
def one(x,a):
    y=np.empty(len(x)); s=0.; b=1-a
    for i,v in enumerate(x.tolist()): s=b*v+a*s; y[i]=s
    return y
CV={}
def cvsd(b,fs,n=4,tau=1e-3,f0=1539):
    s=b*2.-1; co=np.ones(len(s),bool)
    for j in range(1,n): d=np.roll(s,j)==s; d[:j]=False; co&=d
    y=s*one(co.astype(float),np.exp(-1/(fs*tau))); a=np.exp(-2*np.pi*f0/fs); return one(one(y,a),a)
def resamp(x,fs):
    n=int(len(x)*FR/fs); m=int(np.ceil(len(x)/2))
    X=np.fft.rfft(x,len(x)*2); f=np.fft.rfftfreq(len(x)*2,1/fs); X[f>7500]=0; y=np.fft.irfft(X,len(x)*2)[:len(x)]; return np.interp(np.arange(n)/FR,np.arange(len(x))/fs,y)
edges=np.unique(np.round(np.geomspace(200,3400,25)/(FR/NF)).astype(int))
def feat(x):
    n=(len(x)-400)//HOP+1
    if n<12: return None
    F=np.lib.stride_tricks.sliding_window_view(x,400)[::HOP]*WIN; P=np.abs(np.fft.rfft(F,NF))**2; P=P.T; B=np.array([P[a:b+1].sum(0) for a,b in zip(edges[:-1],edges[1:])]); return np.log(B+1e-7*B.max()+1e-12)
def nx(R,Q):
    n=Q.shape[1]; N=R.shape[1]
    if n>=N: return np.zeros(1)
    Q=Q-Q.mean(1,keepdims=True); c1=np.cumsum(np.pad(R,((0,0),(1,0))),1); c2=np.cumsum(np.pad(R*R,((0,0),(1,0))),1); s=c1[:,n:]-c1[:,:-n]; v=(c2[:,n:]-c2[:,:-n])-s*s/n
    M=1<<int(np.ceil(np.log2(N+n))); num=np.fft.irfft((np.fft.rfft(R,M,1)*np.conj(np.fft.rfft(Q,M,1))).sum(0),M)[:N-n+1]; return num/np.sqrt(np.maximum(v.sum(0),1e-6)*(Q*Q).sum())
def rd(p): w=wave.open(p); return np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
REF=None; NAMES=('chip alone','video     ')
def init():
    global REF; REF=[feat(rd('2F98V_B4T74.16k.wav')),feat(rd('JQAy6_ZLE3c.16k.wav'))]
def job(a):
    k,fs=a; Q=feat(resamp(cvsd(bits(k),fs),fs)); return k,fs,[(float(c.max()),float(c.argmax()*HOP/FR)) for c in (nx(R,Q) for R in REF)]
if __name__=='__main__':
    rates=np.geomspace(4000,26000,72)
    with Pool(4,init) as p: r=p.map(job,[(k,f) for k in range(16) for f in rates],chunksize=6)
    for k in range(16):
        q=[x for x in r if x[0]==k]
        for j,nm in enumerate(NAMES):
            s=sorted(q,key=lambda x:-x[2][j][0])[:4]; print('%2d'%k,nm,' '.join(f"{x[1]:6.0f} {x[2][j][0]:.3f}@{x[2][j][1]:6.2f}s" for x in s),'median %.3f'%np.median([x[2][j][0] for x in q]))
