# Average of every appearance of one phrase in the recording of the cartridge (sub-sample alignment), saved with the pulses of the chip at 48 kHz
import sys,wave,numpy as np,json,os; HERE=os.path.dirname(os.path.abspath(__file__))
D=sys.argv[1]; k=int(sys.argv[2]); occ=sorted(json.load(open(HERE+'/averages/where in the recording.json'))[str(k)],reverse=True)[:60]; r0=0.993; fs=48000
w=wave.open('%s/aerobics%d.wav'%(D,k)); b=w.readframes(99999); v=np.frombuffer(b,np.int16).astype(int); lv=np.round(v/256/2).astype(int) if abs(v).max()>300 else v
P=np.zeros(len(lv)*64)
for i,x in enumerate(lv): P[i*64:i*64+min(abs(x),63)]=np.sign(x)
n=len(P); X=np.fft.rfft(P)
def render(r): m=int(n/640000/r*fs); m-=m%2; return np.fft.irfft(X[:m//2+1],m)*m/n
def bp(y,a=300,b=3400):
    F=np.fft.rfft(y); f=np.fft.rfftfreq(len(y),1/fs); F[(f<a)|(f>b)]=0; return np.fft.irfft(F,len(y))
w=wave.open(sys.argv[3]); pad=480
# exact speed, on the 6 best ones
cand=[]
for r in np.arange(0.9922,0.9939,0.0001):
    q=render(r); qb=bp(q); s=0
    for c,_,t in occ[:5]:
        w.setpos(int(t*fs)-pad); y=bp(np.frombuffer(w.readframes(len(q)+2*pad),np.int16).astype(float)); z=np.correlate(y,qb,'valid'); s+=-z.min()/np.sqrt((y@y)*(qb@qb))
    cand.append((s/5,r))
r=max(cand)[1]; q=render(r); qb=bp(q); m=len(q); acc=np.zeros(m+2*pad-120); N=0
for c,_,t in occ:
    i0=int(t*fs)-pad; w.setpos(i0); y=np.frombuffer(w.readframes(m+2*pad),np.int16).astype(float)/32768
    if len(y)<m+2*pad: continue
    z=np.correlate(bp(y),qb,'valid'); j=int(z.argmin()); 
    if not 60<j<2*pad-60: continue
    d=(z[j-1]-z[j+1])/(2*(z[j-1]-2*z[j]+z[j+1])); s=j+d-pad; acc+=np.interp(np.arange(len(acc))+60+s,np.arange(len(y)),y); N+=1
y=-acc/N; y=y[pad-60:pad-60+m]; c=bp(y)@qb/np.sqrt((bp(y)@bp(y))*(qb@qb)); print('phrase %d : %d averaged, clock %.2f kHz, match %.3f -> %.3f'%(k,N,640*r,max(cand)[0],c),flush=True); np.save(HERE+'/averages/avg%d.npy'%k,np.stack([q,y]))
