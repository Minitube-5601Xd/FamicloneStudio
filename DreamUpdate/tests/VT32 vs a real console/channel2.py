# Rate of channel 2 : finds the menu sound of the FC Pocket in the recordings and undoes its pitch, so its mirror image becomes one line at the rate of the DAC.
#   python -I channel2.py <recording with the sound at 3.495 s (6i2-HPZqOoM)> file.wav [file.wav...]
import os; HERE=os.path.dirname(os.path.abspath(__file__))
# same idea, with the menu sound of the FC Pocket as the template for the other recordings, and a fine frequency axis
import sys,os,numpy as np,importlib.util as u
s=u.spec_from_file_location('im',os.path.join(HERE,'find_rate.py')); im=u.module_from_spec(s); s.loader.exec_module(im)
def bands(p):
    y,fs=im.load(p); N=1<<int(np.ceil(np.log2(len(y)))); Y=np.fft.fft(y,N); f=np.fft.fftfreq(N,1/fs); g=lambda lo,hi: np.fft.ifft(np.where((f>=lo)&(f<=hi),2*Y,0))[:len(y)].astype(np.complex64); return g(450,1450),g(13000,19500),N
fs=48000; tc,_,_=bands(sys.argv[1]); n=int(.115*fs); seg=tc[int(3.495*fs):int(3.495*fs)+n]
for p in sys.argv[2:]:
    c,h,N=bands(p); C=np.fft.ifft(np.fft.fft(c,N)*np.conj(np.fft.fft(seg,N)))[:len(c)-n]; E=np.concatenate([[0],np.cumsum(np.abs(c).astype(float)**2)]); q=np.abs(C)/np.sqrt((E[n:n+len(C)]-E[:len(C)])*(np.abs(seg)**2).sum()+1e-9)
    ev=[]; qq=q.copy()
    while len(ev)<150:
        j=int(qq.argmax())
        if qq[j]<0.62: break
        ev.append(j); qq[max(0,j-6000):j+6000]=0
    if len(ev)<3: print(os.path.basename(p),'best match',round(float(q.max()),2),'- not this sound'); continue
    M=1<<17; df=fs/M; w=np.hanning(n); r=np.arange(M)*df; m=(r>15300)&(r<17400); out=[]
    for conj in (0,1):
        P=np.zeros(M)
        for e in ev: cc=c[e:e+n]; cc=np.conj(cc) if conj else cc; P+=np.abs(np.fft.fft(h[e:e+n]*cc/(np.abs(cc).mean()+1e-9)*w,M))**2
        k=np.ones(1201)/1201; R=np.where(m,P/np.convolve(P,k,'same'),0); i=int(R.argmax()); d=(P[i-1]-P[i+1])/(2*(P[i-1]-2*P[i]+P[i+1])); out.append((round(float((i+d)*df),2),round(float(P[i]/np.median(P[m])),1)))
    print(os.path.basename(p),len(ev),'sounds, lower / upper image (Hz, x over the median):',out)
print('expected with 71 ppm of that camera: 111 -> %.2f, 112 -> %.2f, 113 -> %.2f'%tuple(1789772.7/x*1.000071 for x in (111,112,113)))
