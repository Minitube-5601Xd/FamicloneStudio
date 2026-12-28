import os; os.environ['OPENBLAS_NUM_THREADS']='1'
import numpy as np, voices_wave as m, voices_shape as q
from multiprocessing import Pool
WINS=[(34.0,35.9),(36.2,41.2),(66.2,70.0),(70.0,74.4),(76.3,81.6),(93.5,102.6),(102.4,106.3),(106.2,112.8)]
def job(a):
    k,fs=a; Q=q.shape(m.resamp(m.cvsd(m.bits(k),fs),fs)); on=np.nonzero((Q*Q).sum(0))[0]; Q=Q[:,on[0]:on[-1]+1]; n=Q.shape[1]; RF,c,N=q.SH[0]; num=np.fft.irfft((RF*np.conj(np.fft.rfft(Q,q.NN,1))).sum(0),q.NN)[:N-n+1]; e=c[n:N+1]-c[:N-n+1]; r=num/np.sqrt(np.maximum(e,.25*(Q*Q).sum())*(Q*Q).sum())
    o=[]
    for a,b in WINS:
        s=r[int(a*100):max(int(a*100)+1,int(b*100)-int(n*.8))]; i=int(s.argmax()); o.append((float(s[i]),a+i/100))
    return k,fs,n/100,o
if __name__=='__main__':
    with Pool(4,q.init) as p: r=p.map(job,[(k,f) for k in range(12,16) for f in np.geomspace(4000,24000,260)],chunksize=8)
    for k in range(12,16):
        for w in range(len(WINS)):
            s=sorted([x for x in r if x[0]==k],key=lambda x:-x[3][w][0]); t=[s[0]]
            for x in s[1:]:
                if all(abs(np.log(x[1]/y[1]))>.05 for y in t) and len(t)<4: t.append(x)
            print(k,'%-14s'%str(WINS[w]),'  '.join('%6.0f %.3f@%.2f(%.2f)'%(x[1],x[3][w][0],x[3][w][1],x[2]) for x in t))
# length of the sound inside each voice : where does the pirate data stop being 0xAA/0x55 (silence) or repeat?
    for k in range(16):
        b=m.rom[k*2048:k*2048+2048]; y=np.abs(m.cvsd(m.bits(k),20276)); z=[y[i*820:(i+1)*820].max() for i in range(19)]; print(k,'silence at the end %d bytes'%(2048-(np.nonzero((b!=0xAA)&(b!=0x55))[0].max()+1)),' '.join('%.2f'%v for v in z))
