import sys,wave,numpy as np
from PIL import Image,ImageDraw
im=Image.new('RGB',(1500,900),'white'); d=ImageDraw.Draw(im)
for r,(f,t0) in enumerate((('famicom',32.85),('famicom',45.65),('avfamicom',45.6))):
    w=wave.open(sys.argv[1]+'/%s.wav'%f); x=np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.; i=int(t0*48000); s=x[i:i+500]; m=(s.max()+s.min())/2; g=130/(np.ptp(s)/2)
    d.line([(k*3,150+r*300-(v-m)*g) for k,v in enumerate(s)],fill='black',width=2); d.text((5,5+r*300),'%s %.2f s  p2p %.3f'%(f,t0,np.ptp(s)),fill='red')
im.save(sys.argv[2])
