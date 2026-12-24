# decode every place where the chip plays to its own samples, and group the repeated sounds
import sys,numpy as np,wave,re,pickle
from concurrent.futures import ProcessPoolExecutor
F=6275.85
def segs():
    s=[]
    for q in range(4):
        for l in open('f%d.txt'%q):
            m=re.match(r'\s*([\d.]+) .* to\s+([\d.]+)\s+score ([\d.]+)',l); s.append((float(m[1]),float(m[2]),float(m[3])))
    return s
def dec(s):
    a,b,sc=s; a=max(0,a-.15); b+=.15; w=wave.open('../dec23/r2/ab.wav'); w.setpos(int(a*48000)); x=np.frombuffer(w.readframes(int((b-a)*48000)),'<i2').reshape(-1,2).astype(float).mean(1); t=np.arange(len(x))/48000
    best=(9,)
    dx=np.abs(np.diff(x)); 
    for dF in np.arange(-.8,.81,.2):
        for p in np.arange(0,1,.05):
            ph=(t[1:]-.5/48000)*(F+dF)+p; fr=ph-np.floor(ph); e=dx[(fr>.3)&(fr<.75)].mean()/dx.mean()
            if e<best[0]: best=(e,F+dF,p)
    e,f,p=best; ph=t*f+p; k=np.floor(ph).astype(int); fr=ph-k; m=(fr>.25)&(fr<.8); v=np.bincount(k[m],x[m])/np.maximum(np.bincount(k[m]),1)
    return a,b,sc,e,f,v
if __name__=='__main__':
    S=segs(); 
    with ProcessPoolExecutor(4) as ex: R=list(ex.map(dec,S,chunksize=8))
    pickle.dump(R,open('segs.pkl','wb'))
    print(len(R),'places; the 60 cleanest:'); 
    for a,b,sc,e,f,v in sorted(sorted(R,key=lambda r:r[3])[:60]): print('%7.2f %5.2f s  score %.2f  change inside the step %.3f  rate %.2f'%(a,b-a,sc,e,f))
