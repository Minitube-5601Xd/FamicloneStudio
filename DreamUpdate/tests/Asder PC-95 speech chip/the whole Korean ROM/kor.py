# The words of the Korean PC-95, from the two tables of the ROM itself.
import numpy as np,collections
d=open('edu/korean_pc95.nes','rb').read()[16:]
at=lambda b,a: b*0x2000+(a&0x1fff)
def walk(o):
    f=[];c=[]
    while 1:
        h=d[o]&0xF0
        if h==0x80: return f,c,o+1
        if h==0: c.append((len(f),d[o]&15|d[o+1]<<4)); o+=2
        elif h in (0x10,0x20): f.append(d[o:o+18]); o+=18
        else: raise ValueError('%05X %02X'%(o,d[o]))
T1=[]; th=d[0xFE733:0xFE73F]; bk=d[0xFE73F:0xFE74B]; prev=0
for t,b in zip(th,bk):
    for i in range(prev,t): p=at(b,0x8000+2*(i-prev)); T1.append(at(b,d[p]|d[p+1]<<8))
    prev=t
T2=[]; n=(0xEEF7-0xE7ED)//2; lim=[]; q=0xFEEF7
for i in range(60):
    v=d[q+2*i]|d[q+2*i+1]<<8
    if lim and v<=lim[-1]: break
    lim.append(v)
if not lim or lim[-1]<n-1: lim.append(n-1)
print("limits",lim,"n",n)
for i in range(n):
    p=0xFE7ED+2*i; a=d[p]|d[p+1]<<8; y=next(k for k,l in enumerate(lim) if i<=l); T2.append(at(0x48+y,a|0x8000))
def fields(f):
    # bits exactly as the code sends them: low bits first; the header nibble is dropped, each piece continues with the rest of the byte
    v=int.from_bytes(f,'little'); s=[v>>i&1 for i in range(144)]; bits=s[0:4]+s[8:]           # 4 + 136 = 140 bits
    out=[];k=0
    for n in [3,4,4, 4,4,3, 3,3,3,3]+[8,10,10,5,10,10]*2: out.append(sum(bits[k+i]<<i for i in range(n))); k+=n
    return out,k,bits[k:]
if __name__=='__main__':
    print('table 1:',len(T1),'table 2:',len(T2),lim[:14])
    H=collections.Counter();C=collections.Counter();bad=0;F=[];fl=[]
    for name,T in (('1',T1),('2',T2)):
        for i,o in enumerate(T):
            try: f,c,e=walk(o)
            except Exception as x: bad+=1; print('bad',name,i,x); continue
            C.update(b for a,b in c); H.update(x[0]>>4 for x in f); F+=f; w=[k for k,x in enumerate(f) if x[0]>>4==2]
            if w: fl.append((name,i,len(f),w[0],w[-1],len(w)))
    print('bad',bad,'headers',H,'frames',len(F),'= %.0f s'%(len(F)*240/8000),'commands',C.most_common(8)); print('words with header 2:',len(fl),fl[:20])
    A=np.array([fields(f)[0] for f in F]); print('bits used',fields(F[0])[1],'left over',collections.Counter(tuple(fields(f)[2]) for f in F).most_common(4))
    for j,nm in enumerate('L1 L2 L3 L4 L5 L6 L7 L8 L9 L10'.split()): print(nm,np.bincount(A[:,j]))
    P=A[:,10::3];X=A[:,11::3];G=A[:,12::3]
    print('pitch code: sub 0,2 range',P[:,[0,2]].min(),P[:,[0,2]].max(),' sub 1,3 (step)',P[:,[1,3]].min(),P[:,[1,3]].max())
    print('pulse places >434:',int(((X&511)>434).sum()),'of',X.size)
    print('pulse volume  ',np.bincount(G.ravel()>>4&15,minlength=16)); print('period volume ',np.bincount(G.ravel()&15,minlength=16))
    np.save('kor_fields.npy',A)
    W=np.fromfile('apple/out/apple words.bin','<u2')
