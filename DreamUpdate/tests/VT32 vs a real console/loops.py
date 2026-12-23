# When does the music of the menu start again ? The distances are whole numbers of video frames, so they tell if the console is NTSC or PAL.
#   python -I loops.py file.wav
import os; HERE=os.path.dirname(os.path.abspath(__file__))
import sys,numpy as np,importlib.util as u
s=u.spec_from_file_location('im',os.path.join(HERE,'find_rate.py')); im=u.module_from_spec(s); s.loader.exec_module(im)
y,fs=im.load(sys.argv[1]); hp=np.diff(y,prepend=0); N=1<<24; Y=np.fft.rfft(hp,N)
for t0 in (30.0,60.0,100.0):
    seg=hp[int(t0*fs):int((t0+2.0)*fs)]; c=np.fft.irfft(Y*np.conj(np.fft.rfft(seg,N)),N)[:len(y)]; c/= (seg**2).sum(); pk=[]
    cc=c.copy()
    while True:
        j=int(cc.argmax()); 
        if cc[j]<0.25 or len(pk)>60: break
        d=(c[j-1]-c[j+1])/(2*(c[j-1]-2*c[j]+c[j+1])) if 0<j<len(c)-1 else 0; pk.append(((j+d)/fs,float(cc[j]))); cc[max(0,j-fs):j+fs]=0
    pk.sort(); t=np.array([p[0] for p in pk]); iv=np.diff(t); print('seg',t0,len(pk),'hits, corr',round(min(p[1] for p in pk),2),'-',round(sorted(p[1] for p in pk)[-2],2)); print('  intervals (s):',np.round(iv,5).tolist())
    for nm,tf in (('50.007 Hz (VT/UMC PAL)',35464/1773447.5),('49.9 Hz (PAL)',33247.5/1662607),('60.099 Hz (NTSC)',29780.5/1789772.7)):
        x=iv[iv<30]/tf; print('   in frames of %-22s'%nm,np.round(x,3).tolist()[:14],' mean distance to a whole number %.3f'%np.abs(x-np.round(x)).mean())
