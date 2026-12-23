# Wave against wave : pieces of the decoded dump in the video. NCC in the band 200-3400 Hz
import numpy as np,wave,sys
from scipy.signal import butter,sosfiltfilt
S=[13.92,13.0,10.72,8.85,6.72,5.52,4.52,3.76,2.91,2.4,2.0,1.6,1.23,1.0,0.85,0.72]
T=[[int(abs((c if c<8 else c-16)*s)+.5)*(1 if c<8 else -1) for c in range(16)] for s in S]
def decode(rom,b0,b1,mode=None,bits=True):
    y1=y2=0;o=[]
    for b in range(b0,b1):
        a=0x7E0000+b*25; h=rom[a]; m=h>>4&3 if mode is None else mode; ch=(-(h>>6&1)+2*(h>>7&1)) if bits else 0; R=(T[h&15],T[(h+ch)&15])
        for i in range(48):
            y=R[i>=24][rom[a+1+(i>>1)]>>(4 if i&1 else 0)&15]; y+=y1 if m==1 else 2*y1-y2 if m==2 else y1-(y2>>1) if m==3 else 0
            y=(y+128)%256-128; y2=y1;y1=y;o.append(y)
    return np.array(o,float)
def zoh(o,r,fs=48000): n=int(len(o)*fs/r); return o[np.minimum((np.arange(n)*r/fs).astype(int),len(o)-1)]
def load(p,a=0,b=None):
    w=wave.open(p); fs=w.getframerate(); w.setpos(int(a*fs)); return np.frombuffer(w.readframes(int(((b or w.getnframes()/fs)-a)*fs)),'<i2').astype(float)
def ncc(x,q):
    n=1<<int(np.ceil(np.log2(len(x)+len(q)))); c=np.fft.irfft(np.fft.rfft(x,n)*np.conj(np.fft.rfft(q,n)),n)[:len(x)-len(q)]; e=np.concatenate([[0],np.cumsum(x*x)]); return c/np.sqrt((e[len(q):len(q)+len(c)]-e[:len(c)]+1e-3)*(q*q).sum())
band=butter(4,[200,3400],'band',fs=48000,output='sos')
if __name__=='__main__':
    rom=open(sys.argv[1],'rb').read(); video=sys.argv[2]; a,b=float(sys.argv[3]),float(sys.argv[4]); b0,b1=int(sys.argv[5]),int(sys.argv[6]); r=float(sys.argv[7]) if len(sys.argv)>7 else 8000.2
    x=sosfiltfilt(band,load(video,a,b)); o=decode(rom,b0,b1); L=60; res=[]
    ends=[k for k in range(b0,b1) if rom[0x7E0000+k*25]==0xFF]; print('blocks that start with FF',ends[:20])
    for k in range(0,b1-b0-L,20):
        q=sosfiltfilt(band,zoh(o[k*48:(k+L)*48],r)); z=ncc(x,q); j=int(np.abs(z).argmax()); res.append((round(float(z[j]),3),b0+k,round(a+j/48000,4)))
    res.sort(key=lambda t:-abs(t[0])); print(res[:14],'median',np.median([abs(t[0]) for t in res]))
