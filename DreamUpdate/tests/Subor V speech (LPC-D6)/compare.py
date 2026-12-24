# The app (App tests, mode "d6") against this model of the program of TI's manual, and against the captures of a real SB-97.
# compare.py <subor.py folder> <rom> <d6 messages.f32> <la folder or -> 
import sys,os,struct,numpy as np
sys.path[:0]=[sys.argv[1],os.path.dirname(os.path.abspath(__file__))]; import subor; os.chdir(os.path.dirname(os.path.abspath(__file__))); from tsp import EN,PH,K,EX
raw=open(sys.argv[3],'rb').read(); A=[]; p=0
while p<len(raw): n=struct.unpack_from('<i',raw,p)[0]; A.append(np.frombuffer(raw,'<f4',n,p+4)); p+=4+4*n
d=open(sys.argv[2],'rb').read()[16:]; M,info=subor.messages(d); ms=[]; ids=[]
for i,f,o,a in M:
    if a==0xffff or a<0x8000 or f!='D6': continue
    fr,e=subor.parse(d,o,f)
    if fr: ms.append(fr); ids.append(i)
assert len(ms)==len(A)
# all the messages at once, one sample at a time : the timer goes 60 / 47 ticks per sample, 256 per frame
n=len(ms); nf=max(map(len,ms))+2; E=np.zeros((n,nf),int); Q=np.full((n,nf),192); KK=np.zeros((n,nf,10),int); U=np.zeros((n,nf),bool); Z=np.ones((n,nf),bool)
for a,fr in enumerate(ms):
    last=np.zeros(10,int); pq=192
    for j,(e,r,p,q) in enumerate(fr):
        if e==0: last=np.zeros(10,int); Q[a,j]=pq; continue
        Z[a,j]=False; E[a,j]=EN[e]*16; Q[a,j]=pq=PH[p]; U[a,j]=p==0
        if q is not None: last=np.array([K[b][v] for b,v in enumerate(q)]+[0]*(10-len(q)))
        KK[a,j]=last
    Q[a,len(fr):]=pq
ns=max(map(len,A)); L=np.array([len(x) for x in A]); order=np.argsort(-L); err=np.zeros(n); tot=np.zeros(n); worst=np.zeros(n)
b=np.zeros((n,11)); ppc=np.zeros(n,int); lfsr=np.full(n,0xace1); below=np.ones(n,bool); reg=en=k=uv=None
B=np.zeros((ns,n),np.float32)
for j,x in enumerate(A): B[:len(x),j]=x
def blend(m,f,t):
    global reg,en,k,uv
    inh=Z[:,f+1]|(U[:,f]!=U[:,f+1]); s=np.where(inh,127,(255-t)>>1); g=lambda c,w,s: w+((c-w)*s>>7)
    r=g(Q[:,f],Q[:,f+1],s)*2; e=g(E[:,f],E[:,f+1],s); q=g(KK[:,f],KK[:,f+1],s[:,None])
    if m is None: reg,en,k,uv=r,e,q,U[:,f].copy()
    else: reg=np.where(m,r,reg); en=np.where(m,e,en); k=np.where(m[:,None],q,k); uv=np.where(m,U[:,f],uv)
blend(None,0,0)
for i in range(ns):
    t=i*60//47; f=t>>8; t&=255
    if f+1>=nf: break
    ppc-=32; w=ppc<0; ppc=np.where(w,ppc+reg,ppc); low=ppc<0x200; go=low&(~below|w); below=low
    lf=(lfsr>>1)^np.where(lfsr&1,0xb400,0); lfsr=np.where(uv,lf,lfsr)
    x=np.where(uv,np.where(lfsr&1,1408,-1408),np.where((ppc<0x140)&(ppc>=0),EX[np.clip(ppc,0,0x13f)>>1],0))*en/2048.; y=x
    for j in range(9,-1,-1): y=y-k[:,j]/2048.*b[:,j]; b[:,j+1]=b[:,j]+k[:,j]/2048.*y
    b[:,0]=y; on=i<L-1; dd=np.where(on,y-B[i],0); err+=dd**2; tot+=np.where(on,y*y,0); worst=np.maximum(worst,np.abs(dd))
    if go.any(): blend(go,f,t)
print('%d messages, %d samples : biggest difference %.4f (limit 3840), different messages %d'%(n,L.sum(),worst.max(),(worst>.01).sum()))
if sys.argv[4]!='-':
    la=sys.argv[4]; R=np.array([1,1,2,3,4,4,5,9,14,17,9,-3,-12,-16,-15,-12,-12,-10,-5,5,12,16.])/38.64
    for nm,s,k0 in (('logic analyzer',R,54),('oscilloscope 1',np.load(la+'/s100.npy'),61),('oscilloscope 2',np.load(la+'/s200.npy'),111)):
        y=A[ids.index(18)]; z=np.clip(np.round(np.interp(np.arange(2*len(y))/2.-.5,np.arange(len(y)),y)/8),-480,480); best=max((float(z[q:q+len(s)]@s/np.linalg.norm(z[q:q+len(s)])/np.linalg.norm(s)),q) for q in range(k0-2,k0+4)); print('  message 18 (the digit 2) against the %s : correlation %.4f, at %d'%(nm,*best))
