import os; os.environ['OPENBLAS_NUM_THREADS']='1'
import numpy as np
from multiprocessing import Pool
import voices_wave as m
def shape(x,cut=-28):
    n=(len(x)-400)//m.HOP+1; F=np.lib.stride_tricks.sliding_window_view(x,400)[::m.HOP]*m.WIN; P=(np.abs(np.fft.rfft(F,m.NF))**2).T; B=np.array([P[a:b+1].mean(0) for a,b in zip(m.edges[:-1],m.edges[1:])]); e=B.sum(0)
    # loudness of the surroundings, 1 s around, so quiet messages count too
    k=100; pad=np.pad(e,k,mode='edge'); loc=np.lib.stride_tricks.sliding_window_view(pad,2*k+1).max(1)[:len(e)]
    on=(e>loc*10**(cut/10))&(e>e.max()*1e-5); L=np.log(B+e.mean()*1e-6+1e-4*B.max(0,keepdims=True)); L-=L.mean(0); L-=L[:,on].mean(1,keepdims=True); L[:,~on]=0; return L
SH=None;NN=1<<16
def init():
    global SH; SH=[]
    for f in ('2F98V_B4T74.16k.wav','JQAy6_ZLE3c.16k.wav'):
        S=shape(m.rd(f)); c=np.cumsum(np.pad((S*S).sum(0),(1,0))); SH.append((np.fft.rfft(S,NN,1),c,S.shape[1]))
def job(a):
    k,fs=a; Q=shape(m.resamp(m.cvsd(m.bits(k),fs),fs)); on=np.nonzero((Q*Q).sum(0))[0]; Q=Q[:,on[0]:on[-1]+1]; n=Q.shape[1]; QF=np.conj(np.fft.rfft(Q,NN,1)); o=[]
    for RF,c,N in SH:
        num=np.fft.irfft((RF*QF).sum(0),NN)[:N-n+1]; e=c[n:N+1]-c[:N-n+1]; r=num/np.sqrt(np.maximum(e,.25*(Q*Q).sum())*(Q*Q).sum()); i=int(r.argmax()); o.append((float(r[i]),i*m.HOP/m.FR,n/100))
    return k,fs,o
if __name__=='__main__':
    rates=np.geomspace(4000,27000,96)
    with Pool(4,init) as p: r=p.map(job,[(k,f) for k in range(16) for f in rates],chunksize=8)
    for k in range(16):
        q=[x for x in r if x[0]==k]
        for j,nm in enumerate(m.NAMES):
            s=sorted(q,key=lambda x:-x[2][j][0]); t=[s[0]]
            for x in s[1:]:
                if all(abs(np.log(x[1]/y[1]))>.06 for y in t) and len(t)<3: t.append(x)
            print('%2d'%k,nm,'  '.join(f"{x[1]:6.0f} {x[2][j][0]:.3f}@{x[2][j][1]:6.2f}s({x[2][j][2]:.2f})" for x in t),'median %.3f'%np.median([x[2][j][0] for x in q]))
