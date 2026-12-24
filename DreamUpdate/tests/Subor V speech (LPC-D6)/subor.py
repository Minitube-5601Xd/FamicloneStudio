# All the messages of a Subor cartridge (mapper 518), from its own tables, read as LPC-D6 or as LPC-PE.
import sys,collections,pickle
FMT={'D6':(7,[6,6,5,5,4,4,4,3,3,3]),'PE':(6,[5,5,4,4,4,4,4,3,3,3])}
def parse(d,o,fmt,rev=False,lim=1500):
    P,K=FMT[fmt]; pos=o*8
    def get(n):
        nonlocal pos; v=0
        for _ in range(n): b=d[pos>>3]; v=v<<1|(b>>(7-(pos&7)) if rev else b>>(pos&7))&1; pos+=1
        return v
    fr=[]
    while len(fr)<lim:
        e=get(4)
        if e==15: return fr,(pos+7)>>3
        if e==0: fr.append((0,0,0,None)); continue
        r=get(1); p=get(P)
        fr.append((e,r,p,None if r else [get(n) for n in (K if p else K[:4])]))
    return None,None
def messages(d,base=0x30):
    b=base*0x4000; w=lambda a:d[b+(a&0x3fff)]|d[b+(a&0x3fff)+1]<<8
    e0,e1=w(0x8004),w(0x8008); lim=[w(0x800C+2*x) for x in range(0x17)]; tab=w(0x803A); n=max(lim); out=[]
    for i in range(n):
        bank=next(x for x,l in enumerate(lim) if i<l)+base; a=w(tab+2*i); out.append((i,'D6' if i<e0 or i>=e1 else 'PE',bank*0x4000+(a&0x3fff),a))
    return out,(e0,e1,lim,hex(tab))
if __name__=='__main__':
    for rom in sys.argv[1:]:
        d=open(rom,'rb').read()[16:]; M,info=messages(d); print(rom,len(M),'messages',info)
        real=[m for m in M if m[3]!=0xffff and m[3]>=0x8000]; st=sorted({m[2] for m in real}); nxt={a:b for a,b in zip(st,st[1:])}
        for rev in (False,True):
            for swap in (False,True):
                ok=bad=0; gap=collections.Counter(); T=0
                for i,f,o,a in real:
                    f=('PE' if f=='D6' else 'D6') if swap else f
                    try: fr,e=parse(d,o,f,rev)
                    except IndexError: fr=None
                    if fr is None: bad+=1; continue
                    ok+=1; T+=len(fr)
                    if o in nxt: gap[nxt[o]-e]+=1
                print(' bit order','high first' if rev else 'low first','| swapped formats' if swap else '','| end found',ok,'not',bad,'| frames',T,'| distance to the next message',gap.most_common(4))
