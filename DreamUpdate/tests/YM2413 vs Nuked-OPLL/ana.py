# Compares 2 renders of each sequence : python ana.py .fs .nk (FamiStudio against Nuked-OPLL).
import numpy as np,sys,glob
def best(a,b,L=60):
    a=a-a.mean();b=b-b.mean();n=1<<int(np.ceil(np.log2(len(a)*2)));c=np.fft.irfft(np.conj(np.fft.rfft(a,n))*np.fft.rfft(b,n),n)
    c=np.r_[c[-L:],c[:L+1]];k=abs(c).argmax();return c[k]/np.sqrt((a*a).sum()*(b*b).sum()+1e-9),k-L,c[k]/((a*a).sum()+1e-9)
def env(x,n=512): x=x[:len(x)//n*n].reshape(-1,n); return np.sqrt(x.var(1))
def spec(x): 
    f=np.fft.rfft(x*np.hanning(len(x))); e=np.geomspace(1,len(f)-1,25).astype(int); return np.array([10*np.log10((abs(f[p:q])**2).mean()+1) if q>p else 0 for p,q in zip(e[10:],e[11:])])
segs=lambda n,l: {'inst':[(2000,40000),(40000,62000),(62000,l)],'cust':[(2000+9000*k,11000+9000*k) for k in range(10)]}.get(n[:4],[(0,l)])
if __name__=='__main__':
    ext=sys.argv[1] if len(sys.argv)>1 else '.emu'; ref=sys.argv[2] if len(sys.argv)>2 else '.nk'
    print('test      ch  corr min   lags   gain(dB)     env diff dB mean/max  | noise: spectrum diff dB')
    for f in sorted(glob.glob('*'+ref)):
        n=f[:-len(ref)]; A=np.fromfile(n+ext,'<i2').reshape(-1,2).astype(float); B=np.fromfile(f,'<i2').reshape(-1,2).astype(float)
        for c in (0,1):
            a,b=A[1500:,c],B[1500:,c]
            if a.std()<1 or b.std()<1:
                if max(a.std(),b.std())>2: print('%-9s %s  ONLY ONE IS SILENT'%(n,'MR'[c]))
                continue
            R=[best(A[p:q,c],B[p:q,c]) for p,q in segs(n,len(A)) if B[p:q,c].std()>2 or A[p:q,c].std()>16]
            if not R: print('%-9s %s  almost silent (1 step of the 9-bit DAC)'%(n,'MR'[c])); continue
            g=np.sqrt(b.var()/a.var()); ea,eb=env(a)*g,env(b); m=(eb>eb.max()*0.05); d=20*np.log10((ea[m]+1e-3)/(eb[m]+1e-3))
            print('%-9s %s  %.5f  %-14s %6.2f   %5.2f %5.2f  | %.2f'%(n,'MR'[c],min(abs(r[0]) for r in R),','.join(str(r[1]) for r in R)[:14],20*np.log10(g),abs(d).mean(),abs(d).max(),abs(spec(a*g)-spec(b)).mean()))
