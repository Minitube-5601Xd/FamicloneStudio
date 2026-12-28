import glob,wave,numpy as np
w=wave.open('upd/j.wav'); X=np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32768
st=dict(a=4.3,b=4.6,c=5.1,d=3.52,e=7.5,f=.8,g=.1,h=2.55); sr=44100; per=sr/6169
G=np.exp(np.linspace(np.log(.0012),np.log(.014),1800)); D={}
for k,t in st.items():
    z=np.load(f'upd3/{k}.npz'); L=z['L']; n=np.arange(len(L)); i=(int(t*sr)+(n+6.5)*per).astype(int); D[k]=(L,(np.cumsum(L)-L/2+X[int(int(t*sr)+6*per)]),float(z['al'])); 
tot={}
for hz in np.arange(-20,41,1.):
    al=hz*2*np.pi/sr; p=0; N=0
    for k,(L,c,a0) in D.items():
        M=L+(al-a0)*per*c; s=M[(abs(M)<.08)&(abs(M)>.0015)]; q=np.exp(2j*np.pi*s[None]/G[:,None]).sum(1).real; p=p+q; N+=len(s)
    i=int(np.argmax(p)); tot[hz]=(p[i]/np.sqrt(N/2),G[i],p[i]/N)
for h,(z,g,c) in sorted(tot.items(),key=lambda v:-v[1][0])[:8]: print(f'capacitor {h:.0f} Hz, unit {g:.6f}: coherence {c:.3f}, {z:.1f} sigmas')
print('typical sigmas',np.median([v[0] for v in tot.values()]))
