# Loud voices of City Fighter IV against the music: finds the passages with the DAC's stair-step line, any console
import sys,wave,numpy as np
from scipy.signal import butter,sosfiltfilt
f=sys.argv[1]; w=wave.open(f); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
sos=butter(6,[5000,15000],'band',fs=fs,output='sos'); h=np.abs(sosfiltfilt(sos,x)); n=4096; F=[]
for i in range(0,len(x)-n,1024):
    s=h[i:i+n]; r=np.sqrt(np.mean(x[i:i+n]**2))
    if r<.004: F.append((0,0,r,0)); continue
    S=np.abs(np.fft.rfft((s-s.mean())*np.hanning(n),4*n)); fr=np.fft.rfftfreq(4*n,1/fs); m=(fr>3300)&(fr<3800); a=(fr>2600)&(fr<4600); k=np.argmax(S[m]); F.append((S[m][k]/np.median(S[a]),fr[m][k],r,np.ptp(x[i:i+n])))
F=np.array(F); v=(F[:,0]>12)&(F[:,2]>.01); idx=np.nonzero(v)[0]; mus=(F[:,2]>.01)&~v
print(f.split('/')[-1],'voice frames',v.sum(),'of',len(F))
if v.sum():
    print('  rate median %.1f  quartiles %.1f - %.1f'%(np.median(F[v,1]),*np.percentile(F[v,1],[25,75])))
    print('  rms voice median %.3f p90 %.3f | rest median %.3f p90 %.3f'%(np.median(F[v,2]),np.percentile(F[v,2],90),np.median(F[mus,2]),np.percentile(F[mus,2],90)))
    print('  peak-to-peak voice p90 %.3f | rest p90 %.3f'%(np.percentile(F[v,3],90),np.percentile(F[mus,3],90)))
    g=np.split(idx,np.nonzero(np.diff(idx)>20)[0]+1); print('  passages (s):',[(round(a[0]*1024/fs,1),round(a[-1]*1024/fs,1),len(a)) for a in g if len(a)>3][:14])
