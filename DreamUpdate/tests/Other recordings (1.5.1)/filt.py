# How much a device filters the mirror images of a DAC that plays at "rate" : level of each image against the sound under it,
# with the hold of the DAC discounted (0 dB = no filter).    python -I filt.py file.wav rate [threshold]
import sys,wave,numpy as np
p=sys.argv[1]; fr=float(sys.argv[2]); w=wave.open(p); fs=w.getframerate(); T0=float(sys.argv[3]) if len(sys.argv)>3 else 0; T1=float(sys.argv[4]) if len(sys.argv)>4 else 1e9
w.setpos(int(T0*fs)); y=np.frombuffer(w.readframes(int((min(T1,w.getnframes()/fs)-T0)*fs)),'<i2').astype(float)/32768
n=16384; df=fs/n; h=np.hanning(n); f=np.arange(n//2+1)*df; box=np.ones(61)/61; P={}
used=0
for s in range(0,len(y)-n,n//2):
    x=y[s:s+n]
    if x.std()<2e-3: continue
    S=np.abs(np.fft.rfft(x*h)); L=20*np.log10(S+1e-9); floor=np.convolve(L,box,'same'); pk=np.flatnonzero((L[1:-1]>L[:-2])&(L[1:-1]>=L[2:])&(L[1:-1]>floor[1:-1]+12))+1; pk=pk[(f[pk]>250)&(f[pk]<fr*.47)]
    # only the windows where the images are clearly there
    im=lambda F: L[np.clip(int(round(F/df)),1,len(L)-2)-1:np.clip(int(round(F/df)),1,len(L)-2)+2].max()
    hit=[(im(fr-f[k])-floor[int((fr-f[k])/df)])>8 for k in pk]
    if len(pk)<4 or np.mean(hit)<.5: continue
    used+=1
    for k in pk:
        for F in (fr-f[k],fr+f[k],2*fr-f[k],2*fr+f[k]):
            if F<21500 and im(F)-floor[int(F/df)]>6: ideal=L[k]+20*np.log10(abs(np.sinc(F/fr)/np.sinc(f[k]/fr))+1e-9); P.setdefault(int(F//1000),[]).append(im(F)-ideal)
print(p.split('/')[-1],'rate',fr,'windows used',used); print('   '+' '.join('%dk:%+.1f(%d)'%(k,np.median(v),len(v)) for k,v in sorted(P.items()) if len(v)>25))
