# Finds the DAC's sample rate in each console's part of the video: the steps of the DAC leave a line at the sample rate in the envelope of the high end
import sys,wave,numpy as np
from scipy.signal import butter,sosfiltfilt
f=sys.argv[1]; w=wave.open(f); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
sos=butter(6,[6500,15000],'band',fs=fs,output='sos'); h=np.abs(sosfiltfilt(sos,x)); n=8192; R=[]
for i in range(0,len(x)-n,2048):
    s=h[i:i+n]; S=np.abs(np.fft.rfft((s-s.mean())*np.hanning(n),4*n)); fr=np.fft.rfftfreq(4*n,1/fs); m=(fr>2600)&(fr<4600); k=np.argmax(S[m]); pk=S[m][k]; R.append((pk/np.median(S[m]),fr[m][k],i/fs,np.sqrt(np.mean(x[i:i+n]**2)),np.abs(x[i:i+n]).max()))
R=np.array(R); g=R[R[:,0]>25]
print(f.split('/')[-1],'frames',len(R),'with a clear line',len(g),'total rms %.3f peak %.3f'%(np.sqrt(np.mean(x**2)),np.abs(x).max()))
if len(g):
    hi,e=np.histogram(g[:,1],bins=np.arange(2600,4600,20)); top=np.argsort(-hi)[:4]; print('  most common lines:',[(int(e[t]),int(hi[t])) for t in top if hi[t]])
    for r in g[np.argsort(-g[:,0])[:8]]: print('   strength %5.0f line %7.1f Hz at %6.2f s rms %.3f peak %.3f'%tuple(r))
