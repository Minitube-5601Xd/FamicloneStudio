# Rate of the chip along a recording, from the mirror images. Prints only the clear windows
import sys,numpy as np,wave
w=wave.open(sys.argv[1]); fs=w.getframerate(); y=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float64)/32768; lo,hi=float(sys.argv[2]),float(sys.argv[3]); th=float(sys.argv[4]); off=float(sys.argv[5])
n=32768; Z=1<<16; df=fs/Z; h=np.hanning(n); a,b=int(300/df),int(3000/df); m=b-a; M=1<<16; ks=np.arange(int(lo/df),int(hi/df)); box=np.ones(301)/301; out=[]
for s in range(0,len(y)-n,n):
    x=y[s:s+n]
    if x.std()<1e-3: continue
    L=np.log(np.abs(np.fft.rfft(x*h,Z))+1e-5)[:int(12500/df)]; L=L-np.convolve(L,box,'same'); base=L[a:b]-L[a:b].mean(); nb=np.sqrt(base@base)
    F=np.fft.rfft(L,M); B=np.fft.rfft(base,M); conv=np.fft.irfft(F*B,M); corr=np.fft.irfft(F*np.conj(B),M); c1=np.concatenate([[0],np.cumsum(L)]); c2=np.concatenate([[0],np.cumsum(L*L)])
    sd=lambda i: np.sqrt(np.maximum(c2[i+m]-c2[i]-(c1[i+m]-c1[i])**2/m,1e-9))
    q=conv[ks-a]/(nb*sd(ks-b+1))+corr[ks+a]/(nb*sd(ks+a)); j=int(q.argmax())
    if q[j]>th: out.append((off+s/fs,ks[j]*df,float(q[j])))
print(sys.argv[1],' '.join('%.1fs:%.1f(%.2f)'%o for o in out),flush=True)
