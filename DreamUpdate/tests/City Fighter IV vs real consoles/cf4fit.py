# Fits "steps + one resistor-capacitor filter" to the loud voices of the recording. Unknown: the height of every step, the filter, the speed and the phase.
import sys,wave,numpy as np
from scipy.signal import butter,sosfiltfilt
f=sys.argv[1]; w=wave.open(f); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
sos=butter(6,[5000,15000],'band',fs=fs,output='sos'); h=np.abs(sosfiltfilt(sos,x)); n=480; t=np.arange(n)
FC=np.array([600,900,1200,1500,1800,2100,2400,2800,3200,3700,4300,5000,6000,8000,12000,20000.]); fmt=[]
def design(R,ph,fc):
    T=fs/R; tau=fs/(2*np.pi*fc); e=np.arange(ph-2*T,n,T); U=np.maximum(0,t[:,None]-e[None,:]); g=np.where(t[:,None]>e[None,:],1-np.exp(-U/tau),0); 
    return np.hstack([g,np.vander(t/n,5)])
cand=[]
for i in range(0,len(x)-4096,480):
    s=x[i:i+4096]; r=np.sqrt(np.mean(x[i:i+n]**2))
    if r<.07: continue
    S=np.abs(np.fft.rfft((h[i:i+4096]-h[i:i+4096].mean())*np.hanning(4096),65536)); fr=np.fft.rfftfreq(65536,1/fs); m=(fr>3450)&(fr<3700); k=np.argmax(np.where(m,S,0)); q=S[k]/np.median(S[(fr>2600)&(fr<4600)])
    if q>14: cand.append((q,i,fr[k]))
cand=sorted(cand,reverse=True)[:14]; tot=np.zeros(len(FC)); best=[]
for q,i,R0 in cand:
    y=x[i:i+n]; E=np.full(len(FC),9e9)
    for R in (R0-15,R0,R0+15):
        for ph in np.arange(0,fs/R,1.0):
            for j,fc in enumerate(FC):
                if j%3 and E[j-1]==9e9: pass
                A=design(R,ph,fc); c=np.linalg.lstsq(A,y,rcond=1e-6)[0]; e=np.mean((A@c-y)**2)
                if e<E[j]: E[j]=e
    tot+=np.log(E/np.var(y)); best.append(FC[np.argmin(E)])
print(f.split('/')[-1],'windows',len(cand),'best filter per window',[int(b) for b in best])
if cand: print('   average misfit in dB',dict(zip(FC.astype(int).tolist(),np.round(tot/len(cand)*4.343,1).tolist())))
