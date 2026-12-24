# recover the sample values: find rate and phase of the hold, then average the middle of each step
import sys,numpy as np,wave
a,l,F0=float(sys.argv[1]),float(sys.argv[2]),float(sys.argv[3])
w=wave.open('../dec23/r2/ab.wav'); w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int(l*48000)),'<i2').reshape(-1,2).astype(float).mean(1)
n=len(x); t=np.arange(n)/48000
def fit(F,p):
    ph=t*F+p; k=np.floor(ph).astype(int); fr=ph-k; m=(fr>.25)&(fr<.80); s=np.bincount(k[m],x[m]); c=np.bincount(k[m]); v=np.where(c>0,s/np.maximum(c,1),0); return ((x[m]-v[k[m]])**2).sum()/m.sum()/x.var(),v
best=(9,)
for F in np.arange(F0-6,F0+6,0.5):
    for p in np.arange(0,1,.1):
        e=fit(F,p)[0]
        if e<best[0]: best=(e,F,p)
for F in np.arange(best[1]-.5,best[1]+.5,.05):
    for p in np.arange(best[2]-.1,best[2]+.1,.02):
        e=fit(F,p)[0]
        if e<best[0]: best=(e,F,p)
print('from %.2f for %.2f s: rate %.2f, error inside the steps %.1f%% of the sound (%.1f dB)'%(a,l,best[1],100*best[0],-10*np.log10(best[0])))
v=fit(best[1],best[2])[1]; np.save(sys.argv[4],v); print(np.round(v[200:260]).astype(int).tolist())
h,e=np.histogram(v,120); print('peak-peak',v.min(),v.max())
