# Compares each sound of rainwarrior's 5b_test, recorded from a real console, with FamicloneStudio. Arguments : the recording and ours (16-bit mono, 44100 Hz).
import sys, numpy as np
real=np.fromfile(sys.argv[1],'<i2').astype(float); ours=np.fromfile(sys.argv[2],'<i2').astype(float); R=44100; FR=R/60.0988
def onset(x,frm): e=np.convolve(np.abs(np.diff(x[frm:])),np.ones(32)/32,'same'); return frm+int(np.argmax(e>0.35*np.percentile(e,99.5)))
def freq(x,lo,hi):
    n=1<<19; s=np.abs(np.fft.rfft(x*np.hanning(len(x)),n)); i0,i1=int(lo*n/R),int(hi*n/R); k=i0+int(np.argmax(s[i0:i1])); a,b,c=np.log(s[k-1:k+2]); return (k+0.5*(a-c)/(a-2*b+c))*R/n
def amp(x,f): h=np.hanning(len(x)); return 2*abs(np.sum(x*h*np.exp(-2j*np.pi*f*np.arange(len(x))/R)))/np.sum(h)
db=lambda v:20*np.log10(v)
S=lambda x,o,f0,f1:x[int(o+f0*FR):int(o+f1*FR)]
# Start of the first tone (frame 20) and of the 13 Hz one (frame 1208), to have the same clock in both.
a=onset(real,int(1.9*R))-20*FR; b=onset(ours,int(.2*R))-20*FR; print(f'the recording starts {(a-b)/R:.3f} s later')
fa,fb=freq(S(real,a,24,76),300,600),freq(S(ours,b,24,76),300,600); print(f'tone A : {fa:.3f} Hz real, {fb:.3f} Hz ours, {1200*np.log2(fb/fa):+.2f} cents')
ra,oa=amp(S(real,a,24,76),fa),amp(S(ours,b,24,76),fb)
print('its harmonics, dB from the first one :'); print('   real '+' '.join(f'{db(amp(S(real,a,24,76),fa*k)/ra):6.1f}' for k in range(2,26))); print('   ours '+' '.join(f'{db(amp(S(ours,b,24,76),fb*k)/oa):6.1f}' for k in range(2,26)))
# Volumes : tone B, 2 frames each.
fB=freq(S(ours,b,1130,1133),200,1000); print(f'tone B {fB:.1f} Hz. Volume, dB from the top :')
top=[amp(S(x,o,1130.4,1132.4),fB) for x,o in((real,a),(ours,b))]
for v in range(1,16): print(f'   {v:2d}  real {db(amp(S(real,a,1100+2*v+.4,1100+2*v+1.8),fB)/top[0]):6.2f}  ours {db(amp(S(ours,b,1100+2*v+.4,1100+2*v+1.8),fB)/top[1]):6.2f}')
def bands(x):
    n=4096; w=np.hanning(n); p=sum(np.abs(np.fft.rfft(x[i:i+n]*w))**2 for i in range(0,len(x)-n,n//2)); e=[125,250,500,1000,2000,4000,6000,8000,11000,14000]; return np.array([10*np.log10(np.mean(p[int(l*n/R):int(h*n/R)])) for l,h in zip(e,e[1:])])
for n,f0,f1 in(('noise B',144,196),('noise and tone C',264,316)):
    r,o=bands(S(real,a,f0,f1)),bands(S(ours,b,f0,f1)); print(f'{n}, bands from 125 Hz to 14 kHz, dB from the first one :\n   real '+' '.join(f'{x:6.1f}' for x in r-r[0])+'\n   ours '+' '.join(f'{x:6.1f}' for x in o-o[0]))
for n,f0,f1,lo,hi in(('envelope, saw',384,436,100,600),('envelope, triangle',504,556,60,600)):
    x,y=freq(S(real,a,f0,f1),lo,hi),freq(S(ours,b,f0,f1),lo,hi); X,Y=amp(S(real,a,f0,f1),x),amp(S(ours,b,f0,f1),y)
    print(f'{n} : {x:.2f} Hz real, {y:.2f} Hz ours\n   real '+' '.join(f'{db(amp(S(real,a,f0,f1),x*k)/X):6.1f}' for k in range(2,20))+'\n   ours '+' '.join(f'{db(amp(S(ours,b,f0,f1),y*k)/Y):6.1f}' for k in range(2,20)))
def curve(x,o): return np.array([np.std(S(x,o,f,f+6)) for f in range(744,1036,12)])
r,o=curve(real,a),curve(ours,b); print('slow envelope (0.2 Hz) on noise, dB from the start :\n   real '+' '.join(f'{v:5.1f}' for v in db(r/r[0]))+'\n   ours '+' '.join(f'{v:5.1f}' for v in db(o/o[0])))
