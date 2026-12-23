# Checks that the MMC5 PCM drivers do not change what the other channels play : compares the register writes of each frame with
# the ones of the regular MMC5 driver, for the same song without PCM notes. others.py <folder>
import sys,os,numpy as np
dt=np.dtype([('c','<i8'),('a','<u2'),('v','u1'),('z','u1')]); d=sys.argv[1]
def load(f):
    l=np.fromfile(f,dt); fr=l['c'][l['a']==0]; w=l[(l['a']>=0x4000)&(l['a']<0x6000)&(l['a']!=0x5011)&(l['a']!=0x5010)]
    k=np.searchsorted(fr,w['c'],'right')-1; out=[[] for _ in fr]; first=np.full(len(fr),-1,'i8')
    for i,q in enumerate(k):
        if q>=0:
            out[q].append((int(w['a'][i]),int(w['v'][i])))
            if first[q]<0: first[q]=w['c'][i]-fr[q]
    return out,first,fr
for a,b in (('busy','nopcm'),('busyft','nopcmft')):
    for m in ('ntsc','pal'):
        for k in ('.nsf','_dual.nsf'):
            x,fx,rx=load(f'{d}/{a}_{m}{k}.log'); y,fy,ry=load(f'{d}/{b}_{m}{k}.log'); n=min(len(x),len(y))-1
            bad=[i for i in range(n) if x[i]!=y[i]]; tot=sum(len(q) for q in x[:n])
            pcm=np.fromfile(f'{d}/{a}_{m}{k}.log',dt); g=fx[2:n]; g=g[g>=0]
            print(f'  {a}_{m}{k:10s}: {n} frames, {tot} register writes of the other channels, {len(bad)} frames different; they start {g.min()}..{g.max()} cycles after the start of the frame')
            for i in bad[:2]: print('     frame',i,[hex(p[0])+'='+str(p[1]) for p in x[i] if p not in y[i]][:8],'|',[hex(p[0])+'='+str(p[1]) for p in y[i] if p not in x[i]][:8])
