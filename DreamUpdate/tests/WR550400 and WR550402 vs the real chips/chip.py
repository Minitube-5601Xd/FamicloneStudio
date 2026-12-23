# Sounds of a WR550400 / WR550402 from the capture of its pins 10, 11 and 12
import numpy as np
from logicdata import pins,times
from dec import decode,OKI
def at(T,L,x):
    i=np.searchsorted(T,x,side='right')-1; return np.where(i>=0,L[np.maximum(i,0)],1-L[0])
def blocks(name):
    P=pins(name); tA,lA=times(*P[5]); tC,lC=times(*P[4]); tD,lD=times(*P[3])
    # the level that is stored is the one before the change
    A=tA[lA==0]; C=tC[lC==0]; lv=1-lD; h=int(np.median(np.diff(tC))/2)
    ev=np.concatenate([np.stack([A,A*0],1),np.stack([C,C*0+1],1)]); ev=ev[ev[:,0].argsort(kind='stable')]
    cut=np.flatnonzero((np.diff(ev[:,1])!=0)|(np.diff(ev[:,0])>9*h))+1; out=[];adr=None
    for r in np.split(ev,cut):
        x=r[:,0]
        if r[0,1]==0: adr=int(''.join(map(str,at(tD,lv,x+h))),2) if len(x)==20 else -len(x)
        else: out.append((adr,x/1e7,at(tD,lv,x+h)))
    return out
def sounds(name):
    """list of sounds : [(start address, times, codes)]"""
    out=[];entry=None
    for adr,t,b in blocks(name):
        if len(b)==20: out.append([])
        elif len(b)==40: entry=(int(''.join(map(str,b[:20][::-1])),2),int(''.join(map(str,b[20:][::-1])),2))
        else:
            q=b[:len(b)//4*4].reshape(-1,4)@np.array([1,2,4,8]); assert entry is None or (entry[1]==adr and (entry[0]>>4)+1==len(b)),(entry,hex(adr),len(b)); out[-1].append((adr,t[::4][:len(q)],q))
    return out
if __name__=='__main__':
    import sys
    for name in sys.argv[1:]:
        print(name)
        for k,s in enumerate(sounds(name)):
            v=i=0;l=f'  sound {k}:'
            for adr,t,q in s:
                if adr==0xF0000: l+=f' silence {len(q)}'; continue
                o,st=decode(q,OKI,v=v,i=i); v,i=int(o[-1]),int(st[-1]); l+=f' {adr:05X} {len(q)} codes {o.min()}..{o.max()} ends at {v} (step {i}) |'
            t=np.concatenate([x[1] for x in s]); print(l,'| rate %.0f'%(1/np.median(np.diff(t))))
