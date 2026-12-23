# level of the voice in the recording for 1 volt at the collector
import numpy as np
fs=48000
def win(a,lo,hi): F=np.fft.rfft(a); f=np.fft.rfftfreq(len(a),1/fs); F[(f<lo)|(f>hi)]=0; return np.fft.irfft(F,len(a))
for k in (0,1,2,3):
    q,y=np.load('avg%d.npy'%k); z=np.fromfile('fast/f%d.f32'%k,np.float32).astype(float); m=len(q); X=np.fft.rfft(z); z=-np.fft.irfft(X[:m//2+1],m)*m/len(z)
    for lo,hi in ((60,8000),(60,400),(400,1200),(1200,3400)):
        a,b=win(y,lo,hi),win(z,lo,hi); c=[(np.dot(a[max(0,d):m+min(0,d)],b[max(0,-d):m-max(0,d)]),d) for d in range(-30,31)]; v,d=max(c); print(k,lo,hi,'match %.3f  gain %.4f (projection) %.4f (rms ratio)'%(v/np.sqrt((a@a)*(b@b)),v/(b@b),np.sqrt((a@a)/(b@b))),end=' | ')
    print()
