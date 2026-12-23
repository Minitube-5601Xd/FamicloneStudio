# Reads the samples of the 3-bit ADPCM chip in a dump of NJ033 (mapper 163) and tests the decoder with them.
# Nothing of the dump is run.   python -I game_samples.py dump.nes [folder for a .npz with the decoded samples]
import sys,numpy as np
rom=open(sys.argv[1],'rb').read()[16:]
SOUND=0x2FA01-0x7C01+0x0   # file offset (without header) of address 0 in the sound program, which runs at $7A00
at=lambda a: rom[SOUND+a]
w=lambda a: at(a)|at(a+1)<<8
S=[5,8,8,10,12,13,16,18,21,26,29,34,40,45,52,61,69,82,93,109,125]
IDX=[-1,-1,2,4]
def table(S): return [[(2*m+1)*s//8 for m in range(4)] for s in S]
def pieces(ptr):
    """list of (bank, address, frames) of one sound"""
    period=w(ptr); out=[]; p=ptr+2
    while at(p+1)!=0:
        q=w(p); out.append((at(q),w(q+1),0x10000-w(q+3))); p+=2
    return period,out
def frames(pc):
    data=bytearray()
    for bank,adr,n in pc:
        for _ in range(n):
            o=bank*0x8000+adr-0x8000; data+=rom[o:o+8]; adr+=8
            if adr==0xFFC0: adr=0x8000; bank+=1
    return np.frombuffer(bytes(data),dtype='<u8')
def codes(fr):
    ok=fr>>np.uint64(63)==0
    c=((fr[:,None]>>(np.arange(21,dtype=np.uint64)*np.uint64(3)))&np.uint64(7)).astype(np.int64)
    c[~ok]=0
    return c.ravel(),int((~ok).sum())
def decode(c,T,idx=IDX,lim=True,floor=0):
    v=0;i=0;out=np.empty(len(c));clip=0;n=len(T)-1
    for k,x in enumerate(c):
        d=T[i][x&3]; v+= -d if x&4 else d
        if lim:
            if v>127: v=127;clip+=1
            elif v<-128: v=-128;clip+=1
        i+=idx[x&3]; i=0 if i<0 else n if i>n else i
        out[k]=v
    return out,clip,i
if __name__=='__main__':
    first=w(0x7C01); n=(first-0x7C01)//2
    ptrs=[w(0x7C01+2*k) for k in range(n)]
    print(n,'sounds,',len(set(ptrs)),'different')
    seen={};tot=0;ign=0
    for k,p in enumerate(ptrs):
        if p in seen: continue
        per,pc=pieces(p); fr=frames(pc); c,bad=codes(fr); seen[p]=(k,per,c); tot+=len(c); ign+=bad
        o,clip,i=decode(c,table(S))
        print(f'{k:3d} ${p:04X} period {per} pieces {len(pc)} frames {len(fr):5d} {len(c)/7783:6.2f} s  ignored {bad}  peak {np.abs(o).max():4.0f}  rms {o.std():5.1f}  average {o.mean():6.2f}  last 100: {o[-100:].mean():6.1f}  at the limit {clip}')
    print('total codes',tot,' ignored frames',ign)
    if len(sys.argv)>2: np.savez(sys.argv[2]+'/samples.npz',**{f's{v[0]}':v[2] for v in seen.values()})
