# The recording of the console against the WAV files of FamicloneStudio (same bytes, same speed).
import sys, wave, numpy as np
rec,appd=sys.argv[1:3]
def load(f):
    w=wave.open(f); return np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768, w.getframerate()
x,sr=load(rec); CPU=1789773.
def coef(s,f0,K):
    n=len(s); h=np.hanning(n); t=np.arange(n)/sr; g=s*h; k=np.arange(1,K+1)
    return np.array([2*np.sum(g*np.exp(-2j*np.pi*q*f0*t)) for q in k])/h.sum()
def cut(s,a,b): return s[int(a*sr):int(b*sr)]
def amp(s,F):
    h=np.hanning(len(s)); n=np.arange(len(s))/sr
    return max(2*abs(np.sum(s*h*np.exp(-2j*np.pi*q*n)))/h.sum() for q in np.linspace(F*.9995,F*1.0005,21))
fr=CPU/29780.5; F15=CPU/256
def compare(A,C,f,lim):
    # smooth filter of the console between both, without the samples where the recording runs out of range
    k=np.arange(1,len(A)+1); r=np.abs(A)**2
    q=np.linspace(0,1/f[0],8192,endpoint=False); s=np.array([abs(np.sum(np.conj(A)*C*np.exp(2j*np.pi*f*t))) for t in q]); d=q[int(np.argmax(s))]
    for w in (1/f[0]/8192,1/f[0]/8192/16):
        g=d+np.linspace(-w,w,33); s=[abs(np.sum(np.conj(A)*C*np.exp(2j*np.pi*f*t))) for t in g]; d=g[int(np.argmax(s))]
    u=np.log(f/2000.); U=np.array([u**i for i in range(9)]).T; B=(A*np.exp(-2j*np.pi*f*d))[:,None]*U
    N=4096; E=np.exp(2j*np.pi*np.outer(np.arange(N),k)/N); EB=E@B; X=np.concatenate([EB.real,-EB.imag],1); y=(E@C).real; ok=np.ones(N,bool)
    for _ in range(4):
        p,*_=np.linalg.lstsq(X[ok],y[ok],rcond=None); m=X@p; ok=(m>-lim)&(y>-lim)&(abs(y)<.9)&(abs(m)<.9)
    e=np.sum((y-m)[ok]**2)/np.sum(y[ok]**2); H=U@(p[:9]+1j*p[9:]); G=lambda F:np.interp(F,f,abs(H))
    band=(f>1000)&(f<5000); ph=np.degrees(np.angle(np.sum(H[band])))
    return e,ok.mean(),G,ph
gain={}
for ps,(o,segs) in enumerate(((0,{'4011':(30.42,31.40),'5011':(31.70,32.68),'5011 read':(33.05,33.95)}),(1,{'4011':(64.68,65.62),'5011':(65.98,66.92),'5011 read':(67.3,68.2)}))):
    G={}
    for n,(a,b) in segs.items():
        s,_=load(f'{appd}/{n.split()[0]}.wav'); f0a=CPU/(256*289); K=int(16000/f0a); A=coef(cut(s,.3,1.7),f0a,K)
        f0=CPU/(256*289+4); C=coef(cut(x,a,b),f0,K); e,used,g,ph=compare(A,C,f0*np.arange(1,K+1),.5); G[n]=g
        print(f'pass {ps+1} {n:10s} match {100*(1-e):.2f}% (error {10*np.log10(e):.1f} dB, {100*used:.0f}% of the samples), {"upside down" if abs(ph)>90 else "same side"}')
    t=(3.55,8.86) if ps==0 else (37.77,43.10); gs={}
    for n,t0 in zip(('sq2a03','sqmmc5'),t):
        s,_=load(f'{appd}/{n}.wav'); gs[n]=amp(cut(x,t0+.04,t0+.26),F15)/amp(cut(s,.3,1.7),F15)
    base=gs['sq2a03']; db=lambda v:20*np.log10(v/base)
    print(f'   loudness, console minus app, with the 2A03 square as 0 dB:  $4011 {db(G["4011"](F15)):+.2f}  MMC5 square {db(gs["sqmmc5"]):+.2f}  $5011 {db(G["5011"](F15)):+.2f}  $5011 read {db(G["5011 read"](F15)):+.2f} dB (at 7 kHz)')
    for q in (1000,2000,4000): print(f'   $5011 against $4011 at {q} Hz: {20*np.log10(G["5011"](q)/G["4011"](q)):+.2f} dB')
