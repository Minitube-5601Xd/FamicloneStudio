import numpy as np,pickle,wave
from scipy.signal import fftconvolve,butter,sosfiltfilt,resample_poly
from multiprocessing import Pool
from celp import *
R=pickle.load(open('kor_dec.pkl','rb'))
w=wave.open('flower/Apple Rides The Flower.wav'); FS=w.getframerate(); x=np.frombuffer(w.readframes(1<<24),np.uint8).astype(float)-128
def bp(v,fs,lo=150,hi=3000): return sosfiltfilt(butter(3,[lo,hi],'band',fs=fs,output='sos'),v)
X=bp(x,FS); E=np.cumsum(np.pad(X*X,(1,0)))
def rs(y,fs): n=int(len(y)*FS/fs); return np.interp(np.arange(n)*fs/FS,np.arange(len(y)),y)
def ncc(y):
    y=bp(y,FS); c=fftconvolve(X,y[::-1],mode='valid'); e=E[len(y):]-E[:-len(y)]; c=c/np.sqrt(np.maximum(e,1e-3*E[-1]*len(y)/len(X))*(y@y)); i=np.abs(c).argmax(); return c[i],i
def job(a):
    i,fs=a; y=R[i][1]; c,p=ncc(rs(y,fs)); return i,fs,float(c),p/FS
if __name__=='__main__':
    a=R[194][0]
    print('level of the recording by 0.5 s:',np.round([X[i:i+FS//2].std() for i in range(0,len(X),FS//2)],1))
    rates=np.arange(6850,7200,14.)
    with Pool(5) as p: r=p.map(job,[(i,f) for i in range(len(R)) for f in rates[::3]],chunksize=60)
    best={}
    for q in r:
        if q[0] not in best or abs(q[2])>abs(best[q[0]][2]): best[q[0]]=q
    top=sorted(best.values(),key=lambda q:-abs(q[2]))[:16]
    for q in top: print('word %d  %.0f Hz  corr %.3f  at %.2f s, frames %d'%(*q[:4],len(R[q[0]][0])))
