import numpy as np, sys
from spec import load
sr=44100
def tri(x,t0,t1):
    N=16384; w=np.hanning(N); r=[]
    for o in range(int(t0*sr),int(t1*sr)-N,2205):
        P=np.abs(np.fft.rfft(x[o:o+N]*w))*4/N; hz=sr/N; b=P[int(50/hz):int(260/hz)]; i=int(b.argmax()); f=(i+int(50/hz))*hz
        p1,p2,p3=(P[max(0,int(round(f*k/hz))-2):int(round(f*k/hz))+3].max() for k in (1,2,3))
        lo=P[int(30/hz):int((f-12)/hz)].max() if f>50 else 0
        if p2<p1*0.08 and lo<p1*0.1: r.append((round(o/sr,1),round(f,1),round(float(p1),0),round(float(p3/p1),3)))
    return r
if __name__=='__main__':
    for f,spans in (('JQAy6_ZLE3c.wav',((1,28),(123,129))),('nqoPQKfidnk.wav',((0,33),)),('TDbhu6-lrrQ.wav',((0,100),))):
        x=load(f); print(f,'peak',np.abs(x).max())
        for a,b in spans:
            r=tri(x,a,b); v=np.array([q[2] for q in r]); 
            if len(v): print('  bass notes',len(v),'level 10/50/90%',np.percentile(v,[10,50,90]).round(),'3rd harmonic',np.median([q[3] for q in r]),r[:6])
        # loudest 1 s pieces, minus the slow part
        n=len(x)//sr; pp=[]
        for k in range(n):
            s=x[k*sr:(k+1)*sr]; hf=np.abs(np.fft.rfft(s))[9000:12000].mean(); pp.append((float(np.percentile(s,99.9)-np.percentile(s,0.1)),k,round(float(hf))))
        print('  loudest seconds (p-p, second, treble)',sorted(pp,reverse=True)[:12])
