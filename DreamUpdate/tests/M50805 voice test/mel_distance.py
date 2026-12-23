# Average distance (dB) between the mel spectrum of the original and of the chip, with the best delay and gain removed.
import sys,wave,glob,os,numpy as np
from scipy.signal import resample_poly
from math import gcd
def rd(f):
    w=wave.open(f); r=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float); g=gcd(r,8000); return resample_poly(x,8000//g,r//g)
n=256; fr=np.fft.rfftfreq(n,1/8000); m=lambda f:2595*np.log10(1+f/700); e=np.linspace(m(100),m(3800),24)
B=np.array([np.clip(np.minimum((m(fr)-e[i])/(e[i+1]-e[i]),(e[i+2]-m(fr))/(e[i+2]-e[i+1])),0,None) for i in range(22)])
def mel(x): k=(len(x)-n)//80; s=np.abs(np.fft.rfft(np.stack([x[i*80:i*80+n] for i in range(k)])*np.hanning(n),axis=1))**2; return 10*np.log10(s@B.T+1e-3)
o,d=sys.argv[1:3]; res=[]
for f in sorted(glob.glob(d+'/*.wav')):
    a=mel(rd(o+'/'+os.path.basename(f))); b=mel(rd(f)); best=99
    for sh in range(0,9):
        k=min(len(a),len(b)-sh); p,q=a[:k],b[sh:sh+k]; lv=p.mean(1); s=lv>lv.max()-35; q=np.maximum(q,q.max()-60); p=np.maximum(p,p.max()-60); df=(q-p)[s]; df=df-df.mean(); best=min(best,np.sqrt((df**2).mean()))
    res.append(best)
print('mel distance %.2f dB'%np.mean(res))
