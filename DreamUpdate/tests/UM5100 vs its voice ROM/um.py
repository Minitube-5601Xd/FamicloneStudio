import numpy as np, wave
from scipy.signal import lfilter
ROM="<project>/Chip research/UM5100 research/ROM3.BIN"
def bits(k):
    b=np.frombuffer(open(ROM,'rb').read(),np.uint8)[k*2048:(k+1)*2048]
    n=len(b)
    while n and b[n-1] in(0xAA,0x55): n-=1
    return np.unpackbits(b[:min(2048,n+2)])
def cvsd(bt,fs,n=3,tau=1e-3,f0=1539.,floor=0.0,poles=2,mode='all'):
    s=bt.astype(float)*2-1
    co=np.ones(len(s),bool)
    for j in range(1,n): 
        d=np.roll(s,j)==s; d[:j]=False; co&=d
    a=np.exp(-1/(fs*tau))
    e=lfilter([1-a],[1,-a],co.astype(float))+floor
    x=s*e
    p=np.exp(-2*np.pi*f0/fs)
    for _ in range(poles): x=lfilter([1-p],[1,-p],x)
    return x
def rd(f):
    w=wave.open(f); return np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.,w.getframerate()
