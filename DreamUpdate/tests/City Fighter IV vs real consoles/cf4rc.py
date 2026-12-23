# Works out C1 of City Fighter IV from a recording: a DAC that holds each sample makes mirror images of the voice around its sample rate.
# Image at fs-f = same strength as the voice at f, times the known shape of the hold, times the filter. So the ratio of both gives the filter.
import sys,wave,numpy as np
f=sys.argv[1]; w=wave.open(f); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
from scipy.signal import butter,sosfiltfilt
sos=butter(6,[5000,15000],'band',fs=fs,output='sos'); h=np.abs(sosfiltfilt(sos,x)); n=4096; nf=16*n; win=np.hanning(n); fr=np.fft.rfftfreq(nf,1/fs); df=fr[1]
bands=np.arange(200,1750,150); A=[]; 
for i in range(0,len(x)-n,1024):
    s=h[i:i+n]
    if np.sqrt(np.mean(x[i:i+n]**2))<.02: continue
    S=np.abs(np.fft.rfft((s-s.mean())*win,nf)); m=(fr>3400)&(fr<3750); a=(fr>2600)&(fr<4600); k=np.argmax(np.where(m,S,0)); q=S[k]/np.median(S[a])
    if q<14: continue
    X=np.fft.rfft(x[i:i+n]*win,nf); row=[]
    # refine the sample rate so that voice and mirror line up
    best=None
    for kk in range(k-12,k+13):
        b=np.arange(int(300/df),int(1700/df)); c=abs(np.sum(X[b]*X[kk-b]))/np.sqrt(np.sum(abs(X[b])**2)*np.sum(abs(X[kk-b])**2))
        if best is None or c>best[0]: best=(c,kk)
    c,kk=best; R=kk*df
    if c<.5: continue
    for f0 in bands:
        b=np.arange(int(f0/df),int((f0+150)/df)); p=np.sum(abs(X[b])**2); coh=abs(np.sum(X[b]*X[kk-b])); c2=np.arange(len(b)); up=abs(np.sum(np.conj(X[b])*X[kk+b]))
        sh=lambda g:abs(np.sinc(g/R)); fm=f0+75; row.append((coh/p/(sh(R-fm)/sh(fm)),up/p/(sh(R+fm)/sh(fm)),p))
    A.append((i/fs,R,c,row))
print(f.split('/')[-1],'frames',len(A))
if A:
    P=np.array([a[3] for a in A]); W=P[:,:,2]; L=(P[:,:,0]*W).sum(0)/W.sum(0); U=(P[:,:,1]*W).sum(0)/W.sum(0); Rm=np.median([a[1] for a in A]); fm=bands+75
    print('  sample rate',round(Rm,1),' agreement voice/mirror',round(np.median([a[2] for a in A]),2)); print('  f      ',fm.tolist()); print('  H(R-f)/H(f)',np.round(L,3).tolist()); print('  H(R+f)/H(f)',np.round(U,3).tolist())
    for nm,Y,g in (('lower mirror',L,Rm-fm),('upper mirror',U,Rm+fm)):
        fc=np.exp(np.linspace(np.log(30),np.log(20000),600)); e=[np.sum((np.log(Y)-np.log(np.sqrt((1+(fm/c)**2)/(1+(g/c)**2))))**2) for c in fc]; j=np.argmin(e); print('  %s: first-order filter at %.0f Hz (error %.3f)'%(nm,fc[j],np.sqrt(e[j]/len(fm))))
