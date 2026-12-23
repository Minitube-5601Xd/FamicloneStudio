# Reader of the captures of the old Saleae Logic (.logicdata, 2018). Worked out by comparing one with its raw export.
# Each pin has 3 lists of distances (8, 16 and 32 bits, the top bit is the level) and a list of runs of 32 bytes : list, end time, 2 indices.
import numpy as np
def num(d,o):
    k=d[o]
    if k>8: raise ValueError
    return int.from_bytes(d[o+1:o+1+k],'little'),o+1+k
def vector(d,o):
    """n, 0, n, blocks of 32768, rest"""
    n,p=num(d,o); z,p=num(d,p)
    if n==0 or z!=0: raise ValueError
    m,p=num(d,p); q,p=num(d,p); r,p=num(d,p)
    if m!=n or q*32768+r!=n: raise ValueError
    return n,p
def find(d,o,limit,size,check=None):
    for i in range(o,min(o+limit,len(d)-8)):
        try: n,p=vector(d,i)
        except (ValueError,IndexError): continue
        if p+n*size<=len(d) and (check is None or check(n,p)): return n,p
    return None
def pins(name,log=None):
    d=open(name,'rb').read(); out=[]; o=300
    # the lists of runs have a clear start : 0, 0, -1
    recs=[];i=0
    while True:
        i=d.find(b'\0'*16+b'\xff'*8,i)
        if i<0: break
        for h in range(5,40):
            try: n,p=vector(d,i-h)
            except (ValueError,IndexError): continue
            if p==i: recs.append((i-h,i,n)); break
        i+=24
    for h,q,n in recs:
        best=None
        # the 3 lists end right before the header of the runs. Try the starts of the first one
        for first in (0,1,2):
            for st in range(o,min(o+500,h)):
                p=st;lists=[np.zeros(0,'<u4')]*first;ok=True
                for k,(size,ty) in list(enumerate(((1,'u1'),(2,'<u2'),(4,'<u4'))))[first:]:
                    r=find(d,p,40 if k>first else 1,size,lambda n_,q_:q_+n_*size<=h)
                    if r is None:
                        if k==first: ok=False;break
                        lists.append(np.zeros(0,'<u4')); continue
                    m,w=r; lists.append(np.frombuffer(d,ty,m,w)); p=w+m*size
                if ok and 0<=h-p<30: best=lists; break
            if best is not None: break
        R=np.frombuffer(d,'<i8',n*4,q).reshape(n,4)
        if log: print('pin',len(out),'lists',None if best is None else [len(x) for x in best],'runs',n)
        out.append((best,R)); o=q+n*32
    return out
def times(lists,R):
    """time and new level of each change"""
    if lists is None: return np.zeros(0,int),np.zeros(0,int)
    bits=(7,15,31); T=[];L=[]
    val=[(x.astype(np.int64)&((1<<b)-1)).tolist() for x,b in zip(lists,bits)]; lev=[(x.astype(np.int64)>>b).tolist() for x,b in zip(lists,bits)]; idx=[0,0,0]; cur=0; R=R.tolist()
    for n in range(1,len(R)):
        k=R[n-1][3]-1; end=R[n][0]; j=idx[k]; v=val[k]; w=lev[k]
        while cur<end:
            cur+=v[j]; T.append(cur); L.append(w[j]); j+=1
        if cur!=end: raise ValueError('a run does not end at its time: %d %d'%(cur,end))
        idx[k]=j
    k=R[-1][3]-1
    if 0<=k<3 and R[-1][2]>=0 or len(R)<3:
        k=max(k,0)
        for j in range(idx[k],len(val[k])): cur+=val[k][j]; T.append(cur); L.append(lev[k][j])
    return np.array(T),np.array(L)
if __name__=='__main__':
    import sys
    for n in sys.argv[1:]:
        print(n)
        for k,(l,R) in enumerate(pins(n,True)):
            try: T,L=times(l,R); print('   ',k,len(T),'changes',T[:4],L[:6])
            except Exception as e: print('   ',k,'error',e)
