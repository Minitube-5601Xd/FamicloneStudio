import numpy as np, sys; sys.argv=['x']; exec(open('lev.py').read().split("for a,l in [")[0])
import warnings; warnings.filterwarnings('ignore')
for a,l in [(0.48,.1),(2.55,.15),(2.7,.15),(2.85,.1),(57.2,.12),(77.2,.12),(89.2,.12),(2262.0,.3)]:
    e,F,p,v=get(a,l); v=v[2:-2]; d=np.diff(v); n=np.sqrt(e*v.var()/8)
    s=np.sort(np.abs(d)); print('%.2f s err %.2f%% range %d..%d noise~%.0f'%(a,100*e,v.min(),v.max(),n),'jumps:',np.round(s[::max(1,len(s)//40)]).astype(int).tolist())
# repeated sounds: the same recording twice, how equal are the decoded steps?
import pickle
S=[s for s in pickle.load(open('segs.pkl','rb')) if s[2]>.6 and s[3]>.7]; print(len(S),'good places')
def nc(a,b):
    # best normalized correlation of a 0.25 s piece of a in b
    a=a[:1500] if len(a)>1500 else a; a=a-a.mean(); L=len(a)
    if len(b)<L: return 0
    n=len(b)+L; X=np.fft.irfft(np.fft.rfft(b,n)*np.conj(np.fft.rfft(a,n)),n)[:len(b)-L+1]; c=np.r_[0,np.cumsum(b)]; c2=np.r_[0,np.cumsum(b*b)]; v=(c2[L:]-c2[:-L])-(c[L:]-c[:-L])**2/L; return float((X/np.sqrt(np.maximum(v,1)*(a*a).sum())).max())
V=[s[5].astype(float) for s in S]; g=[]; 
for i,v in enumerate(V):
    k=len(v)//4; piece=v[k:k+900]
    for G in g:
        if any(nc(piece,V[j])>.8 for j in G[:3]) : G.append(i); break
    else: g.append([i])
print(len(g),'different; repeated:',[(len(G),[round(S[j][0],1) for j in G][:8]) for G in g if len(G)>1])
print('once:',[round(S[G[0]][0],1) for G in g if len(G)==1][:60])
