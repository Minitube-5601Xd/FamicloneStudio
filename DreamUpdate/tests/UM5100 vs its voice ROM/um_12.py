import os,sys,numpy as np
from scipy import fft
from um import *
from um_wave import REF,FS,bp,rs
D=6; R3=bp(REF,FS)[::D]; F3=FS/D; N=len(R3); M=fft.next_fast_len(N+9000,real=True); RF=fft.rfft(R3,M); E=np.cumsum(np.pad(R3*R3,(1,0)))
for k,lo,hi in ((12,11000,13000),(8,19900,20600)):
    b=bits(k); out=[]
    for fs in np.arange(lo,hi,25. if k==12 else 40.):
        y=bp(rs(cvsd(b,fs,n=4,tau=2e-3,f0=1539,poles=1),fs),FS)[::D]; L=len(y); c=fft.irfft(RF*np.conj(fft.rfft(y,M)),M)[:N-L]; e=E[L:N]-E[:N-L]; c=np.abs(c/np.sqrt(np.maximum(e,1e-4*E[-1]*L/N)*(y@y))); i=int(c.argmax()); p=i/F3; v=float(c[i]); c[max(0,i-400):i+400]=0; j=int(c.argmax()); out.append((v,fs,p,float(c[j]),j/F3))
    out.sort(reverse=True); print('sound',k,[('%.3f'%a,int(f),'%.2f'%p,'next best %.3f at %.2f'%(q,r)) for a,f,p,q,r in out[:4]])
    s=bp(rs(cvsd(b,out[0][1],n=4,tau=2e-3,f0=1539,poles=1),out[0][1]),FS); S=np.abs(np.fft.rfft(s*np.hanning(len(s))))**2; fr=np.fft.rfftfreq(len(s),1/FS); o=np.argsort(S)[::-1][:400]; print('   energy in its 5 strongest 20 Hz bands: %.0f%%'%(100*sum(sorted((S[(fr>=a)&(fr<a+20)].sum() for a in range(200,2400,20)),reverse=True)[:5])/S.sum()),'strongest %.0f Hz'%fr[o[0]])
