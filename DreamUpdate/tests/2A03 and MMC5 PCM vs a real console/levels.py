# Edge heights of every sound of the test, all measured with the same ruler (samples 3..9 after minus 3..9 before the edge).
import sys, wave, numpy as np
w=wave.open(sys.argv[1]); sr=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768
cs=np.concatenate([[0],np.cumsum(x)])
m=lambda a,b:(cs[b]-cs[a])/(b-a)
def edges(a,b,gap,thr):
    i0,i1=int(a*sr),int(b*sr); i=np.arange(i0,i1); d=(cs[i+9]-cs[i+3]-(cs[i-3]-cs[i-9]))/6
    out=[]; 
    while True:
        j=int(np.argmax(abs(d))); 
        if abs(d[j])<thr: break
        out.append((j,d[j])); d[max(0,j-gap):j+gap]=0
    v=np.array([q for _,q in sorted(out)]); return v
for n,a,b,g,t in(('2A03 square 1 25%',2.70,3.05,45,.08),('2A03 square 2 50%',3.20,3.55,70,.08),('MMC5 square 1 25%',3.72,4.05,45,.08),('MMC5 square 2 50%',4.22,4.55,70,.08),('MMC5 PCM 7F-01',143.625,143.775,300,.1),('MMC5 PCM FF-01',144.77,144.92,300,.1),('MMC5 PCM 7F-00',145.7,146.2,300,.1),('MMC5 PCM FF-00',146.8,147.3,300,.1),('2A03 PCM 7F-00',148.2,148.37,300,.1)):
    v=edges(a,b,g,t); p,q=v[v>0],v[v<0]
    print(f'{n:20s} up {np.median(p) if len(p) else 0:.4f} ({len(p)})  down {np.median(q) if len(q) else 0:.4f} ({len(q)})  spread {p.std() if len(p) else 0:.4f}')
