# Same music, same console: how much quieter is it on the City Fighter IV cartridge than on Master Fighter II (no speech, no resistors)?
import sys,wave,numpy as np
from scipy.signal import stft,correlate
def rd(p): w=wave.open(p); return np.frombuffer(w.readframes(w.getnframes()),np.int16)/32768.
D=sys.argv[1]
def feat(x):
    f,t,Z=stft(x,48000,nperseg=4096,noverlap=4096-1024); m=(f>120)&(f<5000); return np.abs(Z[m])
for c in sys.argv[2:]:
    a=rd(D+'/%sMF.wav'%c); b=rd(D+'/%s.wav'%c); A=feat(a); B=feat(b); lA=np.log(A+1e-4); lB=np.log(B+1e-4); lA-=lA.mean(0); lB-=lB.mean(0); lA/=np.linalg.norm(lA,axis=0)+1e-9; lB/=np.linalg.norm(lB,axis=0)+1e-9
    L=90; out=[]  # 1.9 s pieces
    for i in range(0,lA.shape[1]-L,45):
        if A[:,i:i+L].mean()<2e-4: continue
        q=np.zeros(lB.shape[1]-L)
        G=lA[:,i:i+L].T@lB  # L x TB
        q=sum(G[k,k:k+len(q)] for k in range(L))/L; j=int(np.argmax(q)); 
        r=np.median(B[:,j:j+L][A[:,i:i+L]>.004]/A[:,i:i+L][A[:,i:i+L]>.004]) if (A[:,i:i+L]>.004).any() else np.nan
        out.append((q[j],i*1024/48000,j*1024/48000,r))
    out.sort(reverse=True); g=[o for o in out if o[0]>.75]; print(c,'matching pieces',len(g),'of',len(out),' music level City Fighter IV / Master Fighter II: median',np.round(np.median([o[3] for o in g]),3) if g else None); print('   ',[tuple(round(float(v),2) for v in o) for o in out[:7]])
    p=lambda x:np.array([np.ptp(x[k:k+2400]) for k in range(0,len(x)-2400,2400)]); print('    peak-to-peak (50 ms): Master Fighter II p50 %.3f p90 %.3f p99 %.3f | City Fighter IV p50 %.3f p90 %.3f p99 %.3f'%(*np.percentile(p(a)[p(a)>.01],[50,90,99]),*np.percentile(p(b)[p(b)>.01],[50,90,99])))
