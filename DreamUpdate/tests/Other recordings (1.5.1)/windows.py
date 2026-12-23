# best speed of each window, and a histogram of the clear ones
import sys,numpy as np,wave
def run(p,lo,hi,a,b,step=1.0,thr=.75):
    w=wave.open(p); fs=w.getframerate(); b=min(b,w.getnframes()/fs); w.setpos(int(a*fs)); y=np.frombuffer(w.readframes(int((b-a)*fs)),'<i2').astype(np.float64)/32768
    n=65536; df=fs/n; h=np.hanning(n); A,B=int(250/df),int(3000/df); m=B-A; M=1<<17; ks=np.arange(int(lo/df),int(hi/df)); box=np.ones(201)/201; out=[]
    for s in range(0,len(y)-n,int(step*fs)):
        x=y[s:s+n]
        if x.std()<1e-3: continue
        L=np.log(np.abs(np.fft.rfft(x*h))+1e-7); L=np.maximum(L-np.convolve(L,box,'same'),0); L=np.concatenate([L,np.zeros(B+8)]); base=L[A:B]-L[A:B].mean(); nb=np.sqrt((base**2).sum())+1e-9
        F=np.fft.rfft(L,M); G=np.fft.rfft(base,M); conv=np.fft.irfft(F*G,M); corr=np.fft.irfft(F*np.conj(G),M); c1=np.concatenate([[0],np.cumsum(L)]); c2=np.concatenate([[0],np.cumsum(L*L)])
        def sd(i): i=np.clip(i,0,len(L)-m); u=c1[i+m]-c1[i]; return np.sqrt(np.maximum(c2[i+m]-c2[i]-u*u/m,1e-9))
        q=conv[ks-A]/(nb*sd(ks-B+1))+corr[ks+A]/(nb*sd(ks+A)); j=int(q.argmax()); out.append((s/fs+a,ks[j]*df,float(q[j])))
    good=[o for o in out if o[2]>thr]; print(p.split('/')[-1],int(a),int(b),'windows',len(out),'clear',len(good)); d={}
    for t,f,q in good: d.setdefault(round(f/3),[]).append((q,f,t))
    for k in sorted(d,key=lambda k:-len(d[k]))[:9]: v=d[k]; print('    %.1f Hz : %d windows, best %.2f, times %s'%(np.average([x[1] for x in v],weights=[x[0] for x in v]),len(v),max(v)[0],[int(x[2]) for x in v][:14]))
run(sys.argv[1],*map(float,sys.argv[2:6]))
