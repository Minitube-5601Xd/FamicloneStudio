# Phase of the clock against 2 models : straight, and MAME (a wait of 36 clocks every 256 codes). For each clear stretch, fits each model and compares the errors.
import sys,numpy as np
sys.path.insert(0,sys.argv[1]); from clock import track,runs
def model(x,ph,wt,N):
    # best sawtooth with a jump of N clocks every (256*104+N) clocks, at any moment
    best=(1e9,)
    P=(256*104+N)/640000*(6153.8/float(sys.argv[3])); amp=2*np.pi*N/104
    for o in np.arange(0,1,.02)*P:
        s=-amp*np.floor((x-o)/P); A=np.stack([x-x[0],x*0+1],1)*wt[:,None]; b=(ph-s)*wt
        c=np.linalg.lstsq(A,b,rcond=None)[0]; r=(b-A@c)/wt; r=np.angle(np.exp(1j*r)); e=np.sqrt((wt*r**2).sum()/wt.sum()); best=min(best,(e,o))
    return np.degrees(best[0])
t,Z,q,e=track(sys.argv[2],float(sys.argv[3]),*[float(v) for v in sys.argv[4:6]]); tot={}
for i,j in runs(t,Z,q,e,least=150):
    ph=np.unwrap(np.angle(Z[i:j+1])); x=t[i:j+1]; wt=np.abs(Z[i:j+1])**.5
    if j-i<150: continue
    for N in (0,4,8,16,24,36,48): tot.setdefault(N,[]).append((model(x,ph,wt,N) if N else model(x,ph,wt,1e-9),j-i))
print(sys.argv[2].split('/')[-1],'%d stretches of 150 ms or more, %.1f s'%(len(tot[0]),sum(n for _,n in tot[0])/1000)); print('   error (degrees, median) with a wait of N clocks between blocks: '+', '.join('%g: %.0f'%(N,np.median([a for a,_ in v])) for N,v in tot.items()),'| stretches where no wait fits best: %d'%sum(1 for k in range(len(tot[0])) if min(tot,key=lambda N:tot[N][k][0])==0))
