# How much of the original wave can be explained by  bit * step  through ANY linear filter?  (so the filter can't bias the answer)
import numpy as np
from um import *
from um_wave import REF,GOOD,FS,bp,ncc,rs
from multiprocessing import Pool
BEST={0:(20276,106.2583),3:(20276,43.1003),5:(20276,203.3206),7:(20276,219.4023),8:(20276,.0389),14:(20276,62.6796)}
RB=bp(REF,FS,120,3000)
T=48
def align(k):
    fs=20276.; b=bits(k); y=bp(rs(cvsd(b,fs),fs),FS); t=GOOD[k]; a0=max(0,int((t-.08)*FS)); r=bp(REF[a0:a0+len(y)+int(.16*FS)],FS); c,i=ncc(r,y); return (a0+i)/FS
AL={k:align(k) for k in GOOD}
def tgt(k):
    fs=20276.; n=len(bits(k)); return np.interp((AL[k]+np.arange(n)/fs)*FS,np.arange(len(RB)),RB)
TG={k:tgt(k) for k in GOOD}
def step(b,n,tau,floor,fs=20276.):
    s=b*2.-1; co=np.ones(len(s),bool)
    for j in range(1,n): d=np.roll(s,j)==s; d[:j]=False; co&=d
    if tau==0: e=co.astype(float)
    else:
        a=np.exp(-1/(fs*tau)); e=lfilter([1-a],[1,-a],co.astype(float))
    return s*(e+floor)
def job(p):
    n,tau,fl=p; num=0;den=0; per=[]
    for k in GOOD:
        b=bits(k); x=np.zeros(len(b)) if False else step(b,n,tau,fl); y=TG[k]
        X=np.stack([np.roll(x,j) for j in range(-T,T+1)],1)[T:-T]; Y=y[T:-T]
        # 4-fold cross validation in blocks
        N=len(Y); idx=(np.arange(N)//400)%4; e=np.zeros(N)
        for f in range(4):
            tr=idx!=f; A=X[tr]; G=A.T@A; G+=np.eye(len(G))*1e-3*np.trace(G)/len(G); w=np.linalg.solve(G,A.T@Y[tr]); e[~tr]=Y[~tr]-X[~tr]@w
        per.append(1-(e@e)/(Y@Y))
    return p,np.mean(per),per
if __name__=="__main__":
    ps=[(n,t*1e-3,f) for n in (2,3,4,5,6) for t in (0,.3,.6,1,1.5,2.5,4,7) for f in (0,.01,.03,.1)]+[(2,1e-3,1e3)]
    with Pool(5) as p: r=p.map(job,ps,chunksize=4)
    r.sort(key=lambda x:-x[1])
    for p,m,per in r[:14]: print('%.4f'%m,'n=%d tau=%.1f ms floor=%.2f'%(p[0],p[1]*1e3,p[2]),np.round(per,3))
    for n in (2,3,4,5,6):
        q=next(x for x in r if x[0][0]==n and x[0][2]<1e3); print('best for',n,'equal bits: %.4f'%q[1],q[0])
    print('plain delta (no adaptive step):',[ '%.4f'%x[1] for x in r if x[0][2]==1e3])
