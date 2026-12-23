# Audio fidelity of the PCM channel in NSF/ROM : DAC output of the emulated export vs an ideal player that never pauses.
# fidelity.py <folder> <name> [...]
import sys,os,numpy as np
from compare import NT,PA,dt
d=sys.argv[1]; fs=44100
def render(c,v,t0,n,clk):
    c=c.astype(float); v=v.astype(float); I=np.r_[0,np.cumsum(v[:-1]*np.diff(c))]; t=t0+np.arange(n+1)*clk/fs
    k=np.clip(np.searchsorted(c,t,'right')-1,0,len(c)-1); return np.diff(np.where(t<c[0],(t-c[0])*v[0],I[k]+v[k]*(t-c[k])))*fs/clk
for name in sys.argv[2:]:
    reg=0x4011 if name.startswith('dmc') else 0x5011; pal='_pal' in name; per=PA if pal else NT; clk=1662607.0 if pal else 1789772.727
    ev=[l.split() for l in open(f'{d}/{name}.txt')][1:]; plays=[e for e in ev if e[0]=='play']
    for kind in ('.nsf','_dual.nsf','.nes'):
        f=f'{d}/{name}{kind}.log'
        if not os.path.exists(f): continue
        l=np.fromfile(f,dt); w=l[(l['a']==reg)|((reg==0x4011)&(l['a']==0xc011))]; p=w[w['a']==reg]; pc=p['c']; out=[]
        for e in plays:
            x=np.fromfile(f'{d}/{name}_{e[2]}.raw','u1'); q=per[int(e[3])]; h=x[:80]; pv=p['v']; i=next(i for i in range(len(pv)-80) if pv[i]==h[0] and pv[i+1]==h[1] and np.array_equal(pv[i:i+80],h))
            c0=pc[i]; n=int(len(x)*q/clk*fs)-20; A=render(c0+np.arange(len(x))*q,x,c0,n,clk); B=render(w['c'],w['v'],c0,n,clk); A=A-A.mean(); B=B-B.mean()
            out.append(f"{clk/q/1000:.1f} kHz: corr {A@B/np.sqrt((A@A)*(B@B)):.3f}, SNR {10*np.log10((A@A)/((A-B)@(A-B))):.1f} dB")
        print(f'  {name+kind:24s}',' | '.join(out))
