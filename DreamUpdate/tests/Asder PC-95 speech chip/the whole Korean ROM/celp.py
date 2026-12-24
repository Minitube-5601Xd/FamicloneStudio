import numpy as np,re
from scipy.signal import lfilter
src=open('<project>/Tests and tools/Asder PC-95 speech chip/decode_apple.py',encoding='utf8').read()
exec(re.search(r'^LSP=.*?^STEP=[^\n]*',src,re.S|re.M).group(0)); exec(re.search(r'^def lpc.*?^K=[^\n]*',src,re.S|re.M).group(0))
def decode(F,pulse=PULSE,rnd=True,parts=False):
    N=len(F)*240; ex=np.zeros(400+N); y=np.zeros(N); mem=np.zeros(10); old=np.array([.03,.05,.09,.13,.19,.23,.29,.33,.39,.44])*8000; n=400; third=0; U=up if rnd else (lambda v:v); C=np.zeros(400+N)
    for f in F:
        new=np.array([LSP[i][c] for i,c in enumerate(f[:10])],float)
        for j in range(4):
            d,a,g=f[10+3*j:13+3*j]; third=39+d if j%2==0 else third+d-16
            m,fr=divmod(int(third),3); i1,i2=pair(min(a&511,434)); sh=a>>9; c=np.zeros(60); c[2*i1+sh]+=1 if g>>9 else -1; c[2*i2+sh]+=1 if g>>8&1 else -1
            k=0
            while k<60:
                L=min(60-k,m-3 if fr else m)
                if fr==0: ex[n+k:n+k+L]=ex[n+k-m:n+k-m+L]
                else:
                    ix=(np.arange(k,k+L)+n-m)[:,None]+K; ex[n+k:n+k+L]=U(ex[ix]*FRAC[fr]).sum(1)
                k+=L
            for k in range(m,60): c[k]+=c[k-m]
            ex[n:n+60]=U(U(PERIOD[g&15]*ex[n:n+60])+pulse[g>>4&15]/STEP*c)
            x=(j+1)/4; y[n-400:n-340],mem=lfilter([1],lpc((1-x)*old+x*new),ex[n:n+60]*STEP,zi=mem); n+=60
        old=new
    return y
