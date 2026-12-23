# Any lone triangle in a recording? Argument: wav
import sys,wave,numpy as np
w=wave.open(sys.argv[1]); fs=w.getframerate(); ch=w.getnchannels(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(float).reshape(-1,ch).mean(1)/32768
N=int(.12*fs); H=N//3; W=np.blackman(N); cg=W.sum()/2; P=4; f=np.fft.rfftfreq(N*P,1/fs); rows=[]
for i in range(0,len(x)-N,H):
    s=x[i:i+N]
    if s.std()<1e-3: continue
    X=np.abs(np.fft.rfft(s*W,N*P))/cg; a,b=np.searchsorted(f,[60,500]); j=a+X[a:b].argmax(); f0=f[j]; A=X[j]
    pk=lambda k: X[np.searchsorted(f,k*f0-4):np.searchsorted(f,k*f0+4)+1].max()/A
    h=[pk(k) for k in (2,3,4,5)]
    if h[0]<.06 and h[2]<.05 and .07<h[1]<.15 and .02<h[3]<.065: rows.append((i/fs,f0,A))
print(sys.argv[1],fs,'Hz,',round(len(x)/fs),'s,',len(rows),'lone triangles'); 
for r in rows[:25]: print('   %.2f s %.1f Hz %.4f'%r)
