import os; os.environ['OPENBLAS_NUM_THREADS']='1'
import sys,time,numpy as np
from scipy import fft
from um import *
from um_wave import REF,FS,bp,rs
D=3; R3=bp(REF,FS)[::D]; F3=FS/D; N=len(R3); M=fft.next_fast_len(N+30000,real=True); RF=fft.rfft(R3,M); E=np.cumsum(np.pad(R3*R3,(1,0)))
k0=[int(a) for a in sys.argv[1].split(',')]; t=time.time()
for k in k0:
    b=bits(k); best=[]
    for fs in np.r_[np.arange(20200,20360,20.),np.arange(9800,10400,25.),np.arange(10400,12200,50.)]:
        y=bp(rs(cvsd(b,fs,n=4,tau=2e-3,f0=1539,poles=1),fs),FS)[::D]; L=len(y); c=fft.irfft(RF*np.conj(fft.rfft(y,M)),M)[:N-L]; e=E[L:N]-E[:N-L]; c=c/np.sqrt(np.maximum(e,1e-4*E[-1]*L/N)*(y@y)); i=int(np.abs(c).argmax()); best.append((abs(float(c[i])),fs,i/F3))
    best.sort(reverse=True); print('sound',k,'len %d'%len(b),[('%.3f'%a,int(f),'%.2f s'%p) for a,f,p in best[:3]],'%.0f s'%(time.time()-t))
