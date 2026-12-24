# Is 4 really better than 3 and 5?  Same test as um_fir, but looking at the error block by block (paired bootstrap), at several tau.
import numpy as np
from um import *
from um_fir import TG,GOOD,step,T
from multiprocessing import Pool
def err(p):
    n,tau,fl=p; E=[]
    for k in GOOD:
        b=bits(k); x=step(b,n,tau,fl); y=TG[k]; X=np.stack([np.roll(x,j) for j in range(-T,T+1)],1)[T:-T]; Y=y[T:-T]
        N=len(Y); idx=(np.arange(N)//400)%4; e=np.zeros(N)
        for f in range(4):
            tr=idx!=f; A=X[tr]; G=A.T@A; G+=np.eye(len(G))*1e-3*np.trace(G)/len(G); w=np.linalg.solve(G,A.T@Y[tr]); e[~tr]=Y[~tr]-X[~tr]@w
        m=N//200*200; E.append(((e[:m]**2).reshape(-1,200).sum(1))/(Y@Y))
    return p,np.concatenate(E)
if __name__=="__main__":
    taus=(.7,1,1.5,2,2.5,3,4)
    ps=[(n,t*1e-3,0.0) for n in (2,3,4,5,6) for t in taus]
    with Pool(5) as p: r=dict(p.map(err,ps,chunksize=2))
    rng=np.random.default_rng(1); n0=len(r[ps[0]]); B=rng.integers(0,n0,(4000,n0))
    best={n:np.stack([r[(n,t*1e-3,0.0)] for t in taus]) for n in (2,3,4,5,6)}
    # tau picked again for each n inside every resample, so the choice is fair
    S={n:np.stack([best[n][i][B].sum(1) for i in range(len(taus))]).min(0) for n in best}
    print('blocks',n0,{n:'%.4f'%(1-best[n].sum(1).min()/6) for n in best})
    A=np.stack([S[n] for n in (2,3,4,5,6)]); w=A.argmin(0)
    print('how often each one wins in 4000 resamples:',{n:'%.1f%%'%(100*(w==i).mean()) for i,n in enumerate((2,3,4,5,6))})
    print('4 beats 3: %.1f%%   4 beats 5: %.1f%%'%(100*(S[4]<S[3]).mean(),100*(S[4]<S[5]).mean()))
