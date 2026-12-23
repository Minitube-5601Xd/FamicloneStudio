# Second recording of a real Aerobics Studio cartridge (kgpRx_ypbxQ) : phrase 7 with the 3 models
import sys,numpy as np,wave
sys.path.insert(0,sys.argv[1]); import schematic
fs=48000; w=wave.open(sys.argv[2]); y=np.frombuffer(w.readframes(1<<30),'<i2').astype(float)/32768
def win(a,lo,hi): F=np.fft.rfft(a); f=np.fft.rfftfreq(len(a),1/fs); F[(f<lo)|(f>hi)]=0; return np.fft.irfft(F,len(a))
A=np.load(sys.argv[1]+'/averages/avg7.npy'); q=A[0]; m=len(q)
g=np.concatenate([[1.],np.geomspace(20,24000,400)]); H=np.array([schematic.response(x,load=1670) for x in g]); H=-H/abs(schematic.response(800,load=1670))
def lin(q): n=len(q)+4800; f=np.fft.rfftfreq(n,1/fs); return np.fft.irfft(np.fft.rfft(q,n)*(np.interp(f,g,H.real)+1j*np.interp(f,g,H.imag)),n)[:len(q)]
z=np.fromfile(sys.argv[3]+'/c7.f32',np.float32).astype(float); z=z[0]-z; X=np.fft.rfft(z); full=np.fft.irfft(X[:m//2+1],m)*m/len(z)
def res(q,r): n=int(len(q)*r); return np.interp(np.arange(n)/r,np.arange(len(q)),q)
def best(q,lo,hi):
    b=(0,)
    Y=win(y,lo,hi); e=np.concatenate([[0],np.cumsum(Y*Y)])
    for r in np.arange(.985,1.0151,.0005):
        z=win(res(q,r),lo,hi); N=1<<18; s=Y[:N-len(z)]; c=np.fft.irfft(np.fft.rfft(s,N)*np.conj(np.fft.rfft(z,N)),N)[:len(s)-len(z)]; c=c/np.sqrt((e[len(z):len(z)+len(c)]-e[:len(c)]+1e-4)*(z@z)); j=int(np.abs(c).argmax()); 
        if abs(c[j])>abs(b[0]): b=(float(c[j]),round(float(r),4),round(j/fs,3))
    return b
for lo,hi in ((60,12000),(300,3400)):
    print(lo,hi,'Hz | chip alone %.3f (speed %.4f, at %.3f s) | linear filter %.3f (%.4f, %.3f) | full circuit %.3f (%.4f, %.3f)'%(*best(q,lo,hi),*best(lin(q),lo,hi),*best(full,lo,hi)))
