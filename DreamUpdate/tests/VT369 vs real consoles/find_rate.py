# Measures the rate of a sample chip from a recording. A DAC that holds each value leaves copies of the sound at fs-f and fs+f :
# for every window, finds the fs around which the spectrum of the low frequencies is mirrored. All the rates are tried at once (FFT).
#   python -I find_rate.py lo hi file.wav [file.wav...]
import sys,numpy as np,wave,os
def load(p):
    w=wave.open(p); return np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)/32768,w.getframerate()
def analyse(p,lo,hi,step=1.5):
    y,fs=load(p); n=65536; df=fs/n; h=np.hanning(n); a,b=int(250/df),int(3000/df); m=b-a; M=1<<17
    ks=np.arange(int(lo/df),int(hi/df)); box=np.ones(201)/201; res=[]; tot=np.zeros(len(ks))
    for s in range(0,len(y)-n,int(step*fs)):
        x=y[s:s+n]
        if x.std()<1e-3: continue
        L=np.log(np.abs(np.fft.rfft(x*h))+1e-7); L=np.maximum(L-np.convolve(L,box,'same'),0); L=np.concatenate([L,np.zeros(b+8)])
        base=L[a:b]-L[a:b].mean(); nb=np.sqrt((base**2).sum())+1e-9
        F=np.fft.rfft(L,M); B=np.fft.rfft(base,M); conv=np.fft.irfft(F*B,M); corr=np.fft.irfft(F*np.conj(B),M)
        c1=np.concatenate([[0],np.cumsum(L)]); c2=np.concatenate([[0],np.cumsum(L*L)])
        def sd(i): i=np.clip(i,0,len(L)-m); u=c1[i+m]-c1[i]; return np.sqrt(np.maximum(c2[i+m]-c2[i]-u*u/m,1e-9))
        q=conv[ks-a]/(nb*sd(ks-b+1))+corr[ks+a]/(nb*sd(ks+a))
        j=int(q.argmax()); res.append((float(q[j]),ks[j]*df,s/fs)); tot+=np.maximum(q,0)**3
    if not res: return
    o=np.argsort(-tot); top=[]
    for i in o:
        if all(abs(i-t)>8 for t in top): top.append(i)
        if len(top)==4: break
    med=np.median(tot); res.sort(reverse=True)
    print('%-18s'%os.path.basename(p),'overall',['%.1f Hz x%.1f'%(ks[i]*df,tot[i]/med) for i in top],'| best windows',['%.2f %.1f @%ds'%r for r in res[:7]],flush=True)
if __name__=='__main__':
    for p in sys.argv[3:]: analyse(p,float(sys.argv[1]),float(sys.argv[2]))
