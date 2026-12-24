# TSP50C0x/1x running the LPC-D6 program of the manual (appendix B), many messages at once
import re,numpy as np
txt=open('prog_c.txt',encoding='utf-8').read()
def tab(a,b):
    v=[]
    for l in txt.split('\n'):
        m=re.match(r'(\d+) .*?BYTE ([#0-9A-F,]+)',l)
        if m and a<=int(m.group(1))<=b: v+= [int(x[1:],16) for x in m.group(2).split(',') if x]
    return v
EN=np.array(tab(1244,1245)); P=np.array(tab(1250,1377)); PH=P[0::2]*16+P[1::2]
def k12(v): v=np.array(v); x=v[0::2]*16+v[1::2]; return np.where(x>2047,x-4096,x)
def k8(v): x=np.array(v)*16; return np.where(x>2047,x-4096,x)
K=[k12(tab(1382,1445)),k12(tab(1450,1513)),k8(tab(1518,1521)),k8(tab(1526,1529)),k8(tab(1534,1535)),k8(tab(1540,1541)),k8(tab(1546,1547)),k8(tab(1552,1552)),k8(tab(1557,1557)),k8(tab(1562,1562))]
ex=tab(1736,1783); EX=np.array(ex); EX=EX[0::2]*256+EX[1::2]; EX=np.where(EX>8191,EX-16384,EX)
assert len(EN)==16 and len(PH)==128 and [len(k) for k in K]==[64,64,32,32,16,16,16,8,8,8] and len(EX)==160,(len(EN),len(PH),[len(k) for k in K],len(EX))
def frames(msgs,nf):
    # -> arrays energy, pitch, k (12 bit), unvoiced, silent  [message, frame]
    n=len(msgs); E=np.zeros((n,nf),int); Q=np.zeros((n,nf),int); KK=np.zeros((n,nf,10),int); U=np.zeros((n,nf),bool); S=np.zeros((n,nf),bool); st=np.full(n,nf)
    for i,fr in enumerate(msgs):
        last=np.zeros(10,int); pq=0xC0
        for j in range(nf):
            if j>=len(fr): S[i,j]=True; Q[i,j]=pq; st[i]=min(st[i],j); continue
            e,r,p,q=fr[j]
            if e==0: S[i,j]=True; Q[i,j]=pq; last=np.zeros(10,int); continue
            E[i,j]=EN[e]*16; Q[i,j]=pq=PH[p]; U[i,j]=p==0
            if q is not None: last=np.array([K[a][v] for a,v in enumerate(q)]+[0]*(10-len(q)))
            KK[i,j]=last
    return E,Q,KK,U,S,st
def synth(msgs,ns,flen=200.53,seed=3,nf=None,c1=None,up='hold'):
    nf=nf or int(ns/flen)+3; E,Q,KK,U,S,st=frames(msgs,nf); n=len(msgs); I=np.arange(n); rng=np.random.default_rng(seed)
    b=np.zeros((n,11)); ppc=np.zeros(n,int); reg=Q[:,0]*2; en=E[:,0]*1.; k=KK[:,0]/2048.; uv=U[:,0].copy(); out=np.zeros((n,ns)); below=np.ones(n,bool)
    def interp(m,f,t):
        nonlocal reg,en,k,uv
        sc=max(0,min(127,int(127*(1-t)+.999))); cu,nw=f,f+1
        inh=S[:,nw]|(U[:,cu]!=U[:,nw])|(S[:,cu]&~S[:,nw]&U[:,nw]); s=np.where(inh,127,sc)
        L=lambda c,w: w+np.floor((c-w)*s.reshape((-1,)+(1,)*(c.ndim-1))/128)
        r=L(Q[:,cu],Q[:,nw]).astype(int)*2; e=L(E[:,cu]*1.,E[:,nw]*1.); kk=L(KK[:,cu]*1.,KK[:,nw]*1.)/2048
        reg=np.where(m,r,reg); en=np.where(m,e,en); k=np.where(m[:,None],kk,k); uv=np.where(m,U[:,cu],uv)
    interp(np.ones(n,bool),0,0.)
    for i in range(ns):
        f=int(i/flen); t=i/flen-f
        if f+1>=nf: break
        ppc-=32; w=ppc<0; ppc=np.where(w,ppc+reg,ppc); lo=ppc<0x200; irq=lo&(~below|w); below=lo
        x=np.where(uv,np.where(rng.random(n)<.5,1408,-1408),np.where((ppc<0x140)&(ppc>=0),EX[np.clip(ppc,0,0x13f)>>1],0))*en/2048.
        y=x
        for j in range(9,-1,-1):
            y=y-k[:,j]*b[:,j]; b[:,j+1]=b[:,j]+k[:,j]*y
        b[:,0]=y; out[:,i]=y
        if irq.any(): interp(irq,f,t)
    return out
C1=(0xF61-4096)/2048.; C2=(0xB67-4096)/2048.
def post(y,mode='hold',order=0):
    # 2 poles at twice the speed. order 0: C2 is the first coefficient (like K1) and C1 the second (like K2)
    from scipy.signal import lfilter
    k1,k2=(C2,C1) if order==0 else (C1,C2); a=[1.,k1*(1+k2),k2]; u=np.repeat(y,2,-1).astype(float)
    if mode=='zero': u[...,1::2]=0; u*=2
    if mode=='none': return u
    return lfilter([1.],a,u,axis=-1)
