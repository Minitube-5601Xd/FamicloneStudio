# Loudness of the voice of the cartridge against the triangle channel of the console (which has only one volume), in the recording
import wave,json,numpy as np
w=wave.open('yt/m_wfd8YJ3N27I.wav'); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(float)/32768; print(fs,len(x)/fs)
N=9600; H=2400; W=np.blackman(N); cg=W.sum()/2; P=8
f=np.fft.rfftfreq(N*P,1/fs); rows=[]
for i in range(0,len(x)-N,H):
    s=x[i:i+N]
    if s.std()<1e-3: continue
    X=np.abs(np.fft.rfft(s*W,N*P))/cg
    a,b=np.searchsorted(f,[45,300]); j=a+X[a:b].argmax(); f0=f[j]; A=X[j]
    pk=lambda k: X[np.searchsorted(f,k*f0-3):np.searchsorted(f,k*f0+3)+1].max()/A
    h=[pk(k) for k in (2,3,4,5,7)]
    if h[0]<.05 and h[2]<.04 and .07<h[1]<.15 and .02<h[3]<.065: rows.append((i/fs,f0,A,*h))
R=np.array(rows); print(len(R),'windows look like a lone triangle')
np.save('tri.npy',R)
for n in np.unique(np.round(12*np.log2(R[:,1]/440)*1)):
    m=np.round(12*np.log2(R[:,1]/440))==n; q=R[m]
    if m.sum()>=5: print('%6.1f Hz  n %4d  level %.4f  (10%% %.4f, 90%% %.4f)  h2 %.3f h3 %.3f (1/9=.111) h5 %.3f (.040) h7 %.3f (.020)'%(np.median(q[:,1]),m.sum(),np.median(q[:,2]),np.percentile(q[:,2],10),np.percentile(q[:,2],90),*[np.median(q[:,k]) for k in (3,4,6,7)]))
