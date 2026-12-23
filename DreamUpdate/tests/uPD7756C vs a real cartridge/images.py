# How much the cartridge filters : each mirror image against the original sound under it, once the hold of the DAC is discounted
#   python -I images.py cartridge.wav   (48 kHz mono)
import sys,wave,numpy as np
w=wave.open(sys.argv[1]); fs=48000; y=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(float)/32768; n=2048; h=np.hanning(n); f=np.fft.rfftfreq(n,1/fs); fr=6169.2
R=[]
for i in range(0,len(y)-n,n//4):
    S=abs(np.fft.rfft(y[i:i+n]*h))**2
    if S.sum()<30: continue
    g=np.abs((f+fr/2)%fr-fr/2); base=np.interp(g,f,S)/np.sinc(g/fr)**2; p=base*np.sinc(f/fr)**2
    ok=(g>300)&(g<2700)&(base>base.max()*1e-3); R.append(np.where(ok,10*np.log10((S+1e-9)/(p+1e-9)),np.nan))
R=np.array(R); print(len(R),'windows'); 
for a in range(3500,22000,1000):
    i=(f>=a)&(f<a+1000); v=R[:,i]; v=v[~np.isnan(v)]
    if len(v)>50: print('%5d Hz : %5.1f dB (n=%d)   1 pole 5k %.1f, 8k %.1f, 12k %.1f, 20k %.1f'%(a+500,np.median(v),len(v),*[-10*np.log10(1+((a+500)/c)**2) for c in (5000,8000,12000,20000)]))
