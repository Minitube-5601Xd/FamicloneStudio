import sys,re,glob,wave,numpy as np
src=open('mame/upd7759.cpp').read(); m=re.search(r'upd775x_step\[16\]\[16\] =\s*\{(.*?)\};',src,re.S).group(1)
T0=np.array([int(v) for v in re.findall(r'-?\d+',m)]).reshape(16,16)[:,:8].astype(float); ST=np.array([-1,-1,0,0,1,2,2,3])
w=wave.open('upd/j.wav'); X=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768; sr=44100; per=sr/6169
st=dict(a=4.3,b=4.6,c=5.1,d=3.52,e=7.5,f=.8,g=.1,h=2.55); al=.7*2*np.pi/sr; seg=[]
for k,t in st.items():
    z=np.load(f'upd3/{k}.npz'); L=z['L']; c=np.cumsum(L)-L/2+X[int(int(t*sr)+6*per)]; seg.append(L+(al-float(z['al']))*per*c)
nx=np.clip(np.arange(16)[:,None]+ST[None],0,15); D=nx.ravel(); idx=[np.nonzero(D==s)[0] for s in range(16)]
def cost(T,G,cap):
    tot=0
    for L in seg:
        C=np.minimum(((abs(L)[:,None,None]-G*T[None])/G)**2,cap**2).reshape(len(L),-1); v=np.zeros(16)
        for c in C:
            q=np.repeat(v,8)+c; new=np.array([q[i].min() if len(i) else 1e9 for i in idx]); new[0]=min(new[0],v.min()+cap**2); v=new
        tot+=v.min()
    return tot/sum(map(len,seg))
kind=sys.argv[1]; rng=np.random.default_rng(int(sys.argv[2])); T=T0.copy()
if kind=='false': T=np.sort(np.round(T0*np.exp(rng.normal(0,.12,T0.shape))),1)
r=[]
for G in np.exp(np.linspace(np.log(.0024),np.log(.0085),22)): r.append((cost(T,G,3.),G))
print(kind,sys.argv[2],'best',' '.join(f'{g:.5f}:{c:.3f}' for c,g in sorted(r)[:3]),'| all',' '.join(f'{c:.2f}' for c,g in r))
