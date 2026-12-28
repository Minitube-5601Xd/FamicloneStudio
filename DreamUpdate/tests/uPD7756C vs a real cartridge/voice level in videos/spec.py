import numpy as np, wave
from PIL import Image
import sys
def load(f):
    w=wave.open(f); return np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float32)
def sg(x,t0,t1,W=1900,H=420):
    x=x[int(t0*44100):int(t1*44100)]; N=1024; n=W; idx=np.linspace(0,len(x)-N-1,n).astype(int)[:,None]+np.arange(N)[None]
    S=20*np.log10(np.abs(np.fft.rfft(x[idx]*np.hanning(N),axis=1))+1)[:,:H]; S=np.clip((S-20)/90,0,1); return (S.T[::-1]*255).astype(np.uint8)
