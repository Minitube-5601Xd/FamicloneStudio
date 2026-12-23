# Exact speed ratio (real / emulated) of one sound, then coherence and frequency response between both
import sys,numpy as np,importlib.util as u,os
sp=u.spec_from_file_location('al',os.path.join(os.path.dirname(os.path.abspath(sys.argv[0])),'align.py')); al=u.module_from_spec(sp); sp.loader.exec_module(al)
ref=al.load8(sys.argv[1],150,3700); R=al.load8(sys.argv[2],150,3700); s,D,t,r0=map(float,sys.argv[3:7])
best=(0,)
for r in np.arange(r0-0.003,r0+0.003,0.00005):
    n=int(D*8000/r); q=np.interp(np.arange(n)*r+s*8000,np.arange(len(ref)),ref)
    for o in range(-24,25):
        i=int(t*8000)+o; x=R[i:i+n]; c=float(x@q/np.sqrt((x@x)*(q@q)+1e-12))
        if abs(c)>abs(best[0]): best=(c,r,i,n)
c,r,i,n=best; print('ref %.2f s + %.2f s : corr %.4f ratio %.5f at %.4f s'%(s,D,c,r,i/8000),flush=True)
