import numpy as np
from spec import load
from level import tri
sr=44100; FS=6160.0
def voice(x,t0,t1):
    # moments where the voice dominates: energy between the nulls at FS and 2FS, but a dip at them
    N=4096; w=np.hanning(N); hz=sr/N; out=[]
    for o in range(int(t0*sr),int(t1*sr)-N,2048):
        P=np.abs(np.fft.rfft(x[o:o+N]*w))**2; b=lambda f0,f1:P[int(f0/hz):int(f1/hz)].mean()
        dip=(b(FS-120,FS+120)+b(2*FS-120,2*FS+120))/2; mid=(b(FS-2500,FS-1200)+b(FS+1200,FS+2500)+b(2*FS+1000,2*FS+2200))/3
        if mid>dip*150: s=x[o:o+N]; out.append((float(s.max()-s.min()),round(o/sr,2),round(float(s.max())),round(float(s.min()))))
    return sorted(out,reverse=True)
for f,a,b,m in (('JQAy6_ZLE3c.wav',0,222,(1,28)),('nqoPQKfidnk.wav',0,33,(0,32)),('TDbhu6-lrrQ.wav',0,300,(0,300))):
    x=load(f); b=min(b,len(x)/sr-0.5); v=voice(x,a,b); r=tri(x,m[0],min(m[1],len(x)/sr-0.5)); T=np.array([q[2] for q in r])
    print(f,len(v),'voice moments; widest',[(round(q[0]),q[1],q[2],q[3]) for q in v[:6]])
    if len(T)>5 and v:
        t=np.median(T); print('   triangle fundamental 25/50/75%',np.percentile(T,[25,50,75]).round(),len(T),' voice p-p / triangle p-p =',round(v[0][0]/(t*2.467),2),' median of the 30 widest',round(np.median([q[0] for q in v[:30]])/(t*2.467),2))
