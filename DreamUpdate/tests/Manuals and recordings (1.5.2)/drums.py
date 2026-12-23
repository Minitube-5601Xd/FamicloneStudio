# python drums.py file.wav <from second> <to second>   (stereo, 48 kHz, needs numpy and scipy)
# Is the drum a sample (same waveform every time) or the noise channel (random each time)?
import sys,numpy as np
from scipy.io import wavfile
from scipy.signal import butter,sosfiltfilt,fftconvolve
r,x=wavfile.read(sys.argv[1],mmap=True); t0,t1=float(sys.argv[2]),float(sys.argv[3]); x=np.array(x[int(t0*r):int(t1*r)],float).mean(1)
for lo,hi in ((40,300),(2500,9000)):
    s=sosfiltfilt(butter(4,[lo,hi],'bandpass',fs=r,output='sos'),x); e=np.convolve(s**2,np.ones(480)/480,'same'); d=np.diff(np.log(e+1),prepend=0)
    ev=[]; thr=np.percentile(e,90)*0.5; i=0
    while i<len(e)-6000:
        if e[i]>thr and (i<2400 or e[max(0,i-2400)]<thr*0.4): ev.append(i); i+=5000
        i+=48
    n=4000; M=[]
    for a in range(min(12,len(ev))):
        row=[]
        for b in range(min(12,len(ev))):
            p=s[ev[a]:ev[a]+n]; q=s[max(0,ev[b]-700):ev[b]+n+700]; c=fftconvolve(q,p[::-1],'valid'); nn=np.sqrt(np.convolve(q**2,np.ones(n),'valid')*(p**2).sum()); row.append(abs(c/nn).max())
        M.append(row)
    print(lo,hi,'events',[round(t0+v/r,2) for v in ev[:12]]); print(np.round(np.array(M),2))
