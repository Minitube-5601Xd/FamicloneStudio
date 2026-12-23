# Clock of the APU of a console from the notes of a recording : the period of a note is a whole number of CPU cycles x 16 (squares) or x 32 (triangle)
import sys,wave,numpy as np
w=wave.open(sys.argv[1]); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float64)/32768
N=int(.12*fs)//2*2; H=int(.06*fs); P=8; W=np.blackman(N); f=np.fft.rfftfreq(N*P,1/fs); df=f[1]; notes=[]
def peak(X,g):
    a=max(int((g-6)/df),1); b=int((g+6)/df)+1; j=a+int(X[a:b].argmax())
    if j in (a,b-1): return None
    y0,y1,y2=np.log(X[j-1:j+2]+1e-12); return (j+(y0-y2)/(2*(y0-2*y1+y2)))*df,X[j]
for i in range(0,len(x)-N,H):
    s=x[i:i+N]
    if s.std()<3e-3: continue
    X=np.abs(np.fft.rfft(s*W,N*P)); a,b=int(150/df),int(1800/df); j=a+int(X[a:b].argmax()); g=j*df
    p=peak(X,g)
    if p is None: continue
    g,A=p; fr=[]; am=[]
    for k in (3,5,7,9):
        q=peak(X,g*k)
        if q is None or abs(q[0]/k/g-1)>.0012: break
        fr.append(q[0]/k); am.append(q[1]/A)
    if len(fr)==4 and am[0]>.05 and am[1]>.02: notes.append((np.average(fr,weights=[3,5,7,9]),am[0],i/fs))
F=np.array([n[0] for n in notes]); print(sys.argv[1],len(F),'clean notes, third harmonic',np.round(np.median([n[1] for n in notes]),3) if notes else '')
if len(F)>20:
    F=F[(F>150)&(F<1500)]; r=np.arange(.985,1.012,.00005); S=[]
    for q in r:
        t=1789772.7*q/16/F; e=np.abs(t-np.round(t)); ok=t*2e-4<.12; S.append(np.cos(2*np.pi*t[ok]).mean())
    S=np.array(S); o=np.argsort(-S); top=[]
    for i in o:
        if all(abs(r[i]-r[j])>.0006 for j in top): top.append(i)
        if len(top)==5: break
    print('   clock / NTSC clock :',['%.5f (%.3f)'%(r[i],S[i]) for i in top],' at 1.0000: %.3f  at 0.9931: %.3f'%(S[np.abs(r-1).argmin()],S[np.abs(r-.9931).argmin()]))
