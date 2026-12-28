# DAC steps of a real uPD7756C, with an exact band-limited filter and the coupling capacitor solved too.
import sys, wave, numpy as np, time
fn,a,b,out=sys.argv[1],float(sys.argv[2]),float(sys.argv[3]),sys.argv[4]; T00=time.time()
w=wave.open(fn); sr=w.getframerate(); X=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768
i0,i1=int(a*sr),int(b*sr); y=np.diff(X)[i0:i1]; xm=(X[i0:i1]+X[i0+1:i1+1])/2; n=len(y); H=16; OV=2; m=np.arange(-H*OV,H*OV+1)/OV
def geom(R,ph):
    c=(np.arange(int(np.ceil((n-1)*R/sr))-1)+ph)*sr/R; I=np.floor(c).astype(int)[:,None]+np.arange(-H+1,H+1); ok=(I>=0)&(I<n); return c,np.clip(I,0,n-1),I-c[:,None],ok
def levels(g,G,al):
    c,I,u,ok=G; V=np.where(ok,np.sinc(OV*(u[...,None]-m))@g,0); N=len(c); z=y+al*xm
    M=np.zeros((N,n)); M[np.arange(N)[:,None],I]=V; A=M@M.T; A[np.arange(N),np.arange(N)]+=1e-5; L=np.linalg.solve(A,M@z); return L,L@M
def kernel(L,G):
    c,I,u,ok=G; S=np.sinc(OV*(u[...,None]-m))*np.where(ok,L[:,None],0)[...,None]; P=np.zeros((n,len(m)+1))
    np.add.at(P,I.ravel(),np.concatenate([S.reshape(-1,len(m)),np.zeros((I.size,1))],1)); P[:,-1]=-xm
    q=np.linalg.lstsq(np.vstack([P,1e-4*np.eye(len(m)+1)]),np.concatenate([y,np.zeros(len(m)+1)]),rcond=None)[0]; return q[:-1],q[-1]
E=lambda p,z:np.sum((z-p)[60:-60]**2)/np.sum(y[60:-60]**2)
g=.95*np.sinc(.95*m)*np.cos(np.pi*m/(2*H+2))**2; al=0.; R=6169.; ph=0.
def tryit(R,ph): L,p=levels(g,geom(R,ph),al); return E(p,y+al*xm)
e,ph=min((tryit(R,q),q) for q in np.arange(0,1,1/10))
for it in range(int(sys.argv[5])):
    st=.03/2**it
    for dp,dr in ((st,0),(-st,0),(0,st*8),(0,-st*8)):
        z=tryit(R+dr,ph+dp-dr*n/sr/2)
        if z<e: e,ph,R=z,ph+dp-dr*n/sr/2,R+dr
    for _ in range(3): G=geom(R,ph); L,p=levels(g,G,al); g,al=kernel(L,G); g/=g.sum()/OV
    L,p=levels(g,G,al); e=E(p,y+al*xm)
r=(y+al*xm-p)[60:-60]
print(f'{a:.2f}-{b:.2f}: {R:.2f}/s, {len(L)} steps, explained {100*(1-e):.4f}%, capacitor {al*sr/2/np.pi:.1f} Hz, noise per step {np.sqrt(np.mean(r**2)/(np.sum(g**2)/OV)):.6f}, size {np.sqrt(np.mean(L**2)):.4f}, {time.time()-T00:.0f} s',flush=True)
np.savez(out,L=L[6:-6],g=g,al=al)
