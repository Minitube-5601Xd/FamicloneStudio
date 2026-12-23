# Is a recording filtered as a whole? The harmonics of the NES squares have known levels (50% duty : 1/n, odd only ; 25% : sin(n pi/4)/n)
import sys,wave,numpy as np
p=sys.argv[1]; w=wave.open(p); fs=w.getframerate(); y=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768; n=8192; df=fs/n; h=np.hanning(n); P={}; used=0
for s in range(0,len(y)-n,n*2):
    x=y[s:s+n]
    if x.std()<5e-3: continue
    L=20*np.log10(np.abs(np.fft.rfft(x*h))+1e-9); fl=np.convolve(L,np.ones(81)/81,'same'); pk=np.flatnonzero((L[1:-1]>L[:-2])&(L[1:-1]>=L[2:])&(L[1:-1]>fl[1:-1]+15))+1
    best=None
    for k in pk[(pk*df>220)&(pk*df<900)]:
        a,b,c=L[k-1:k+2]; f0=(k+.5*(a-c)/(a-2*b+c))*df
        lv=[]
        for m in (3,5,7,9,11): i=int(round(f0*m/df)); q=L[i-1:i+2].max(); lv.append((q-L[k]+20*np.log10(m),q-fl[i]))
        ev=[L[int(round(f0*m/df))]-L[k]+20*np.log10(m) for m in (2,4,6)]
        if all(z[1]>10 for z in lv[:4]) and max(ev)<-14 and abs(lv[0][0])<9: 
            if best is None or L[k]>best[0]: best=(L[k],f0)
    if best is None: continue
    used+=1; f0=best[1]; k0=int(round(f0/df)); r=L[k0-1:k0+2].max()
    for m in range(3,60,2):
        F=f0*m
        if F>20000: break
        i=int(round(F/df)); q=L[i-1:i+2].max()
        if q-fl[i]>8: P.setdefault(int(F//1000),[]).append(q-r+20*np.log10(m))
print(p.split('/')[-1],'windows with a clean 50% square',used,' '.join('%dk:%+.1f(%d)'%(k,np.median(v),len(v)) for k,v in sorted(P.items()) if len(v)>4))
