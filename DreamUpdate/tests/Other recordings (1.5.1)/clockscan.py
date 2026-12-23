# Speed of a voice chip in each moment of a recording : the spectrum of (voice band x image band) has a line at the sample rate.
#    python clockscan.py file.wav from to [start end] [window in ms]       (from, to : speeds to look at, in Hz)
import sys,wave,numpy as np
from scipy.signal import firwin,fftconvolve
p=sys.argv[1]; A,B=float(sys.argv[2]),float(sys.argv[3]); T0,T1=[float(x) for x in sys.argv[4:6]] if len(sys.argv)>5 else (0,1e9); ms=float(sys.argv[6]) if len(sys.argv)>6 else 170
w=wave.open(p); fs=w.getframerate(); w.setpos(int(T0*fs)); y=np.frombuffer(w.readframes(int((min(T1,w.getnframes()/fs)-T0)*fs)),'<i2').astype(float)/32768; c=(A+B)/2; m=min(2600,c*.42); g=(B-A)/2+300
bp=lambda a,b: fftconvolve(y,firwin(601,[a,b],pass_zero=False,fs=fs),'same')
L=bp(300,m); z=L*bp(c-m-g+300,c-300) - L*bp(c+300,min(c+m+g-300,fs*.49)); n=int(ms/1000*fs); h=np.hanning(n); N=1<<17; f=np.arange(N//2+1)*fs/N; k=(f>=A)&(f<=B); R=[]
for s in range(0,len(z)-n,n//2):
    x=z[s:s+n]
    if y[s:s+n].std()<3e-3: continue
    S=np.abs(np.fft.rfft(x*h,N))[k]; i=S.argmax(); far=np.abs(f[k]-f[k][i])>3000/ms; R.append((S[i]/np.sqrt((S[far]**2).mean()),f[k][i],T0+s/fs))
R=np.array(R); G=R[R[:,0]>4.5]; print(p.split('/')[-1],'windows',len(R),'with a clear line',len(G))
H,e=np.histogram(G[:,1],np.arange(A,B+5,5)); top=np.argsort(-H)[:8]; print('  most common : '+', '.join('%.0f-%.0f Hz x%d'%(e[i],e[i+1],H[i]) for i in top if H[i])); q=G[G[:,0].argsort()[::-1]][:14]; print('  clearest : '+', '.join('%.1f Hz (%.1f, %.1f s)'%(a,b,t) for b,a,t in q))
