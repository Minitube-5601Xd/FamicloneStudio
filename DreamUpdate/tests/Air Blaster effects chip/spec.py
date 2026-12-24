# spectrogram pictures of parts of the recording : spec.py start length out.png [fmax]
import sys,numpy as np,wave
from scipy import signal
from PIL import Image,ImageDraw
a,l,o=float(sys.argv[1]),float(sys.argv[2]),sys.argv[3]; fm=float(sys.argv[4]) if len(sys.argv)>4 else 20000
w=wave.open('../dec23/r2/ab.wav'); w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int(l*48000)),'<i2').reshape(-1,2).astype(float)
print('L-R / L rms',(x[:,0]-x[:,1]).std()/(x[:,0].std()+1e-9),'peak',abs(x).max()); x=x.mean(1)
f,t,S=signal.spectrogram(x,48000,'hann',1024,1024-max(64,int(l*48000/1500)),2048,mode='magnitude'); S=20*np.log10(S+1e-2); k=f<=fm; S=S[k][::-1]
S=np.clip((S-S.max()+75)/75,0,1); im=Image.fromarray((S*255).astype('u1')).resize((1500,600)); im=im.convert('RGB'); d=ImageDraw.Draw(im)
for s in np.arange(np.ceil(a),a+l,max(1,round(l/15))): d.line([((s-a)/l*1500,590),((s-a)/l*1500,600)],fill=(255,80,80)); d.text(((s-a)/l*1500+2,585),'%g'%s,fill=(255,200,0))
for q in range(0,int(fm)+1,2000): d.text((2,600-600*q/fm-10),'%dk'%(q//1000),fill=(0,255,255))
im.save(o)
