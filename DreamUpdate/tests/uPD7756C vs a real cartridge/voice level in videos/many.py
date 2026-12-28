import numpy as np, sys
from spec import load
sr=44100
def pure(x,b):
    N=8192; w=np.hanning(N); hz=sr/N; r=[]
    for o in range(0,int(b*sr)-N,2205):
        P=np.abs(np.fft.rfft(x[o:o+N]*w))*4/N; i=int(50/hz)+int(P[int(50/hz):int(400/hz)].argmax()); T=np.sqrt((P[3:]**2).sum()); p=P[i-1:i+2].max()
        if p<40: continue
        tone=np.sqrt(sum((P[i*h-3:i*h+4]**2).sum() for h in (1,3,5,7) if i*h+4<len(P))); h2=P[2*i-1:2*i+2].max()/p; h3=P[3*i-2:3*i+3].max()/p
        if tone/T>0.985 and h2<0.06 and 0.095<h3<0.135: r.append((float(p),round(o/sr,1),round(i*hz)))
    return r
def voice(x,b):
    N=4096; w=np.hanning(N); hz=sr/N; out=[]
    for FS in (6160,):
        for o in range(0,int(b*sr)-N,2048):
            P=np.abs(np.fft.rfft(x[o:o+N]*w))**2; m=lambda a,c:P[int(a/hz):int(c/hz)].mean()
            dip=(m(FS-120,FS+120)+m(2*FS-120,2*FS+120))/2; mid=(m(FS-2500,FS-1200)+m(FS+1200,FS+2500)+m(2*FS+1000,2*FS+2200))/3
            if mid>dip*120: s=x[o:o+N]; out.append((float(s.max()-s.min()),round(o/sr,1)))
    return sorted(out,reverse=True)
for f in sys.argv[1:]:
    x=load(f+'.wav'); b=min(len(x)/sr-0.3,222 if f.startswith('JQ') else 420); t=pure(x,b); v=voice(x,b); print(f,'peak',np.abs(x).max(),'| triangle alone:',len(t),'moments',t[:3],'| voice:',len(v),'moments',[(round(a),c) for a,c in v[:4]])
    if t and v: k=np.median([q[0] for q in t]); r=np.array([a for a,_ in v])/(k*2.467); print('    voice p-p over triangle p-p: widest',round(r[0],2),' 90% ',round(float(np.percentile(r,90)),2),' median',round(float(np.median(r)),2),' in dB over the app (2.2):',round(20*np.log10(r[0]/2.22),1))
