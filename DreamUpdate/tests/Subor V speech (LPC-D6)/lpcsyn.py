import os; os.environ.setdefault('OPENBLAS_NUM_THREADS','1')
import re,numpy as np
from scipy.signal import lfilter
U='<project>/'
T={}
for m in re.finditer(r'^(TBL\w+) \((\d+) bytes\)\n((?:[0-9A-F ]+\n?)+)',open(U+'Chip research/LPC speech chips research/LPC-D6 decoding tables.txt').read(),re.M): T[m.group(1)]=np.array([int(x,16) for x in m.group(3).split()])
two=lambda a:(a[0::2]*16+(a[1::2]&15))/16.; s8=lambda a:np.where(a>127,a-256,a)
D6E=T['TBLEN'].astype(float); D6P=two(T['TBLPH'])
def s12(a): v=(a[0::2]*16+(a[1::2]&15)).astype(int); return np.where(v>2047,v-4096,v)/2048.
D6K=[s12(T['TBLK1']),s12(T['TBLK2'])]+[s8(T['TBLK%d'%i])/128. for i in range(3,11)]
cs=open(U+'FamiStudio-master/FamiStudio-master/FamiStudio/Source/Player/Tms5220Apu.cs',encoding='utf8').read()
arr=lambda n:[int(x,0) for x in re.findall(r'-?(?:0x[0-9a-fA-F]+|\d+)',re.search(n+r'\s*=\s*\{(.*?)\};',cs,re.S).group(1))]
PEE=np.array(arr('EnergyTable'),float); PEP=np.array(arr('PitchTable'),float); CH=np.array(arr('ChirpTable'),float)
_k=re.search(r'KTables\s*=\s*\{(.*?)\n        \};',cs,re.S).group(1); PEK=[np.array([int(x) for x in re.findall(r'-?\d+',g)])/512. for g in re.findall(r'\{([^}]*)\}',_k)]
def k2a(k):
    a=np.array([1.])
    for x in k: a=np.r_[a,0]+x*np.r_[0,a[::-1]]
    return a
def synth(fr,fmt,chirp=None,sign=1,N=200,sub=8,parts=False):
    E,P,K=(D6E,D6P,D6K) if fmt=='D6' else (PEE,PEP,PEK); c=CH if chirp is None else chirp; rng=np.random.default_rng(7); out=[];ex=[]
    oe=0.;op=0.;ok=np.zeros(10);pc=0.;zi=np.zeros(10); M=N//sub; ouv=True; osil=True
    kk=np.zeros(10)
    for e,r,p,q in fr:
        if e: 
            if q is not None: kk=np.array([K[i][v] for i,v in enumerate(q)]+[0.]*(10-len(q)))
        ne=E[e];np_=P[p];uv=p==0; jump=(uv!=ouv) or (osil and e)
        for s in range(sub):
            t=0. if jump and s<sub-1 else (s+1)/sub
            if jump: ee,pp,k=(oe,op,ok) if s<sub-1 else (ne,np_,kk)
            else: ee,pp,k=oe+(ne-oe)*t,op+(np_-op)*t,ok+(kk-ok)*t
            u=(ouv if jump and s<sub-1 else uv)
            if u or pp<8: x=rng.choice([-1.,1.],M)*.5*64
            else:
                x=np.zeros(M)
                for j in range(M):
                    i=int(pc); x[j]=c[i] if i<len(c) else 0; pc+=1
                    if pc>=pp: pc-=pp
            x=x*ee/128; y,zi=lfilter([1.],k2a(sign*k),x,zi=zi); out.append(y); ex.append(x)
        oe,op,ok,ouv,osil=ne,np_,kk,uv,not e
    y=np.concatenate(out); return (y,np.concatenate(ex)) if parts else y
