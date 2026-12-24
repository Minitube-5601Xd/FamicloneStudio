import numpy as np,sys
from scipy.signal import fftconvolve,butter,sosfiltfilt
from um import *
from multiprocessing import Pool
FS=48000
REF=rd('vid/JQ48.wav')[0]
GOOD={1:56.30,4:73.06,0:106.26,3:43.10,5:203.32,7:219.40,8:0.04,14:62.68}
def bp(x,fs,lo=250,hi=2200): return sosfiltfilt(butter(3,[lo,hi],'band',fs=fs,output='sos'),x)
def rs(x,fs):
    n=int(len(x)*FS/fs); return np.interp(np.arange(n)*fs/FS,np.arange(len(x)),x)
def ncc(r,y):
    c=fftconvolve(r,y[::-1],mode='valid'); e=np.cumsum(np.pad(r*r,(1,0))); e=e[len(y):]-e[:-len(y)]
    c=c/np.sqrt(np.maximum(e,1e-12)*(y@y)); i=np.abs(c).argmax(); return c[i],i
def job(a):
    k,fs,par=a; x=cvsd(bits(k),fs,**par); y=bp(rs(x,fs),FS)
    t=GOOD[k]; a0=max(0,int((t-.08)*FS)); r=bp(REF[a0:a0+len(y)+int(.16*FS)],FS)
    c,i=ncc(r,y); return k,fs,par,float(c),(a0+i)/FS
if __name__=='__main__':
    with Pool(5) as p:
        rates=np.arange(19700,21100,12.)
        r=p.map(job,[(k,f,{}) for k in GOOD for f in rates],chunksize=16)
        best={}
        for k in GOOD:
            q=max((x for x in r if x[0]==k),key=lambda x:abs(x[3])); best[k]=q
            print(k,'%.0f Hz corr %.3f at %.4fs'%(q[1],q[3],q[4]),'dur %.2fs'%(len(bits(k))/q[1]))
        print('--- parameters: mean |corr| over the good ones')
        res=[]
        tasks=[(n,tau,f0,po,fl) for n in (2,3,4,5) for tau in (.5e-3,1e-3,2e-3,4e-3,8e-3) for f0,po in ((1539,2),(1539,1),(700,1),(300,1),(150,1)) for fl in (0,.02,.1)]
        jobs=[(k,best[k][1],dict(n=n,tau=t,f0=f,poles=po,floor=fl)) for (n,t,f,po,fl) in tasks for k in GOOD]
        o=p.map(job,jobs,chunksize=12)
        for i,t in enumerate(tasks):
            v=[abs(x[3]) for x in o[i*len(GOOD):(i+1)*len(GOOD)]]; res.append((np.mean(v),t,v))
        for m,t,v in sorted(res,key=lambda x:-x[0])[:12]: print('%.4f'%m,'n=%d tau=%.1fms f0=%d poles=%d floor=%.2f'%(t[0],t[1]*1e3,t[2],t[3],t[4]),np.round(v,3))
        for n in (2,3,4,5): m,t,v=max((x for x in res if x[1][0]==n),key=lambda x:x[0]); print('best with n',n,'%.4f'%m,t)
