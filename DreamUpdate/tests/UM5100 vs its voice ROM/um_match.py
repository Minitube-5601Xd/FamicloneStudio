import numpy as np,sys
from scipy.signal import resample_poly,stft,fftconvolve
from fractions import Fraction
from um import *
from multiprocessing import Pool
FR=16000;HOP=160;NF=512
edges=np.unique(np.round(np.geomspace(200,3400,25)/ (FR/NF)).astype(int))
def feat(x):
    f,t,Z=stft(x,FR,nperseg=400,noverlap=400-HOP,nfft=NF,boundary=None,padded=False)
    P=np.abs(Z)**2; B=np.array([P[a:b+1].sum(0) for a,b in zip(edges[:-1],edges[1:])])
    return np.log(B+1e-7*B.max()+1e-12)
def nxcorr(R,Q):
    # sum over bands, zero-mean per band in the window
    n=Q.shape[1]; Q=Q-Q.mean(1,keepdims=True); num=0;den=0
    c1=np.cumsum(np.pad(R,((0,0),(1,0))),1); c2=np.cumsum(np.pad(R*R,((0,0),(1,0))),1)
    s=c1[:,n:]-c1[:,:-n]; v=(c2[:,n:]-c2[:,:-n])-s*s/n
    num=fftconvolve(R,Q[:,::-1],mode='valid',axes=1).sum(0)
    return num/np.sqrt(np.maximum(v.sum(0),1e-6)*(Q*Q).sum())
def job(a):
    k,fs=a; x=cvsd(bits(k),fs)
    fr=Fraction(FR/fs).limit_denominator(200); y=resample_poly(x,fr.numerator,fr.denominator)
    Q=feat(y); 
    if Q.shape[1]<12: return k,fs,[(0,0)]*len(REF)
    return k,fs,[(float(c.max()),float(c.argmax()*HOP/FR)) for c in (nxcorr(R,Q) for R in REF)]
REF=[feat(rd('vid/JQAy6_ZLE3c.16k.wav')[0]),feat(rd('vid/lidnariq.16k.wav')[0])]
if __name__=='__main__':
    rates=np.geomspace(6000,30000,55)
    with Pool(5) as p: r=p.map(job,[(k,f) for k in range(16) for f in rates],chunksize=8)
    for k in range(16):
        q=[x for x in r if x[0]==k]
        for j,nm in enumerate(('moero video','lidnariq')):
            s=sorted(q,key=lambda x:-x[2][j][0])[:3]
            print(k,nm,' '.join(f"{x[1]:.0f}Hz c={x[2][j][0]:.3f}@{x[2][j][1]:.2f}s" for x in s), 'median %.3f'%np.median([x[2][j][0] for x in q]))
