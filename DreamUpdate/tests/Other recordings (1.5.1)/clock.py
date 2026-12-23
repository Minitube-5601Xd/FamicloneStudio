# Follows the sample clock of a voice chip through a recording. A DAC without a filter leaves a mirror image of the voice around its
# sample rate R : voice(t) * cos(2 pi R t + phase). So voice band x image band, shifted by R, gives the phase of the clock at each moment.
# A chip that never stops gives a straight line. One that waits N clocks between blocks gives a jump at each block.
#    python clock.py file.wav rate [start end]           (needs scipy)
import sys,wave,numpy as np
from scipy.signal import firwin,fftconvolve
def track(p,fr,T0=0,T1=1e9,k=1,ms=6.0):
    w=wave.open(p); fs=w.getframerate(); w.setpos(int(T0*fs)); y=np.frombuffer(w.readframes(int((min(T1,w.getnframes()/fs)-T0)*fs)),'<i2').astype(float)/32768
    if w.getnchannels()==2: y=y.reshape(-1,2).mean(1)
    bp=lambda a,b: fftconvolve(y,firwin(801,[a,b],pass_zero=False,fs=fs),'same')
    L=bp(300,2600); t=np.arange(len(y))/fs; z=0; e=0
    for a,b in ((k*fr-2600,k*fr-300),(k*fr+300,k*fr+2600)):
        H=bp(a,b); c=k*fr; z=z+L*H*np.exp(-2j*np.pi*c*t)*(1 if (a+b)/2<c else -1); e=e+H*H      # the hold changes the sign on each side of R
    h=np.hanning(int(ms/1000*fs)|1); h/=h.sum(); Z=fftconvolve(z,h,'same'); q=np.abs(Z)/np.sqrt(fftconvolve(L*L,h,'same')*fftconvolve(e,h,'same')+1e-12)
    s=int(fs/1000); return t[::s]+T0,Z[::s],q[::s],np.sqrt(np.maximum(fftconvolve(e,h,'same'),0))[::s]
def runs(t,Z,q,e,qmin=.25,least=60):
    ok=(q>qmin)&(e>np.percentile(e,60)*.3); out=[];i=0
    while i<len(ok):
        if ok[i]:
            j=i
            while j+1<len(ok) and ok[j+1:j+4].any(): j+=1
            if j-i>=least: out.append((i,j))
            i=j+1
        else: i+=1
    return out
if __name__=='__main__':
    p=sys.argv[1]; fr=float(sys.argv[2]); a=[float(x) for x in sys.argv[3:5]] or [0,1e9]; t,Z,q,e=track(p,fr,*a); R=runs(t,Z,q,e); print(p.split('/')[-1],'stretches where the clock is clear:',len(R),'total %.1f s'%(sum(j-i for i,j in R)/1000))
    for i,j in sorted(R,key=lambda r:r[0]-r[1])[:6]:
        ph=np.unwrap(np.angle(Z[i:j+1])); x=t[i:j+1]; c=np.polyfit(x,ph,1,w=np.abs(Z[i:j+1])**.5); r=ph-np.polyval(c,x); print('  %.2f s, %4d ms : %.2f Hz, phase around a straight line %.0f degrees RMS | every 10 ms: %s'%(x[0],j-i,fr+c[0]/2/np.pi,np.degrees(r.std()),' '.join('%.0f'%np.degrees(v) for v in r[::10][:60])))
