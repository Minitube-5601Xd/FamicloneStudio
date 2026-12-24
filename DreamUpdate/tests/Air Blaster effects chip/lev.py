# how many different levels does the DAC have? (values and jumps between neighbours, per short piece)
import numpy as np,wave,sys
w=wave.open('../dec23/r2/ab.wav')
def get(a,l,F0=6275.8):
    w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int(l*48000)),'<i2').reshape(-1,2).astype(float).mean(1); t=np.arange(len(x))/48000
    def fit(F,p):
        ph=t*F+p; k=np.floor(ph).astype(int); fr=ph-k; m=(fr>.3)&(fr<.85); s=np.bincount(k[m],x[m]); c=np.bincount(k[m]); v=np.where(c>0,s/np.maximum(c,1),0); return ((x[m]-v[k[m]])**2).sum()/m.sum()/x.var(),v
    b=(9,)
    for F in np.arange(F0-1.5,F0+1.51,.25):
        for p in np.arange(0,1,.05):
            e=fit(F,p)
            if e[0]<b[0]: b=(e[0],F,p,e[1])
    return b
def comb(d,lo,hi):
    # best regular grid of the jumps
    d=d[np.abs(d)>0]; q=np.arange(lo,hi,.5); z=np.array([np.abs(np.exp(2j*np.pi*d/s).mean()) for s in q]); i=np.argsort(-z)[:6]; return [(round(float(q[j]),1),round(float(z[j]),3)) for j in i]
for a,l in [(0.6,.3),(1.0,.3),(1.5,.3),(2.0,.3),(2.4,.3),(40.3,.3),(56.7,.3),(76.6,.3),(87.3,.3),(88.0,.3),(125.3,.3)]:
    e,F,p,v=get(a,l); v=v[2:-2]; d=np.diff(v); noise=np.sqrt(e*v.var()/8)
    print('%.1f s: err %.2f%% rate %.2f  range %d..%d  noise~%.0f  grid of jumps %s'%(a,100*e,F,v.min(),v.max(),noise,comb(d[np.abs(d)<4000],60,3000)))
np.save('one.npy',get(1.0,.3)[3])
