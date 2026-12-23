# Turns the DAC writes logged by nesemu into a WAV (44.1 kHz, box filter) and compares it with the audio of the app.
# render.py <log> <pal 0/1> <register hex> <out.wav> [app.wav]
import sys,wave,numpy as np
dt=np.dtype([('c','<i8'),('a','<u2'),('v','u1'),('z','u1')]); log,pal,reg,out=sys.argv[1],int(sys.argv[2]),int(sys.argv[3],16),sys.argv[4]
clk=1662607.0 if pal else 1789772.727; l=np.fromfile(log,dt); w=l[(l['a']==reg)|((reg==0x4011)&(l['a']==0xc011))]
c=w['c'].astype(float); v=w['v'].astype(float); fs=44100; n=int(c[-1]/clk*fs)+2000
# Integral of the held value, sampled at the output rate.
I=np.r_[0,np.cumsum(v[:-1]*np.diff(c))]; t=np.arange(n+1)*clk/fs; k=np.clip(np.searchsorted(c,t,'right')-1,0,len(c)-1); J=np.where(t<c[0],0,I[k]+v[k]*(t-c[k]))
y=np.diff(J)*fs/clk; y[:int(c[0]/clk*fs)+2]=v[0]
def hp(x,f=20.0):
    a=np.exp(-2*np.pi*f/fs); N=int(fs*.5); h=(1-a)*a**np.arange(N); m=1<<int(np.ceil(np.log2(len(x)+N))); return x-np.fft.irfft(np.fft.rfft(x-x[0],m)*np.fft.rfft(h,m),m)[:len(x)]-x[0]
y=hp(y); y=y/np.abs(y).max()*.8
with wave.open(out,'wb') as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(fs); f.writeframes((y*32767).astype('<i2').tobytes())
if len(sys.argv)>5:
    with wave.open(sys.argv[5]) as f: a=np.frombuffer(f.readframes(f.getnframes()),'<i2').astype(float).reshape(-1,f.getnchannels()).mean(1)
    a=hp(a); m=1<<int(np.ceil(np.log2(len(a)+len(y)))); X=np.fft.irfft(np.fft.rfft(y,m)*np.conj(np.fft.rfft(a,m)),m); lag=int(np.argmax(np.abs(X))); lag=lag-m if lag>m//2 else lag
    p=y[max(lag,0):]; q=a[max(-lag,0):]; L=min(len(p),len(q)); p,q=p[:L],q[:L]; r=float((p@q)/np.sqrt((p@p)*(q@q)))
    print(f'  {out.split("/")[-1]:34s} vs the app: correlation {r:+.4f}, delay {lag/fs*1000:.1f} ms')
