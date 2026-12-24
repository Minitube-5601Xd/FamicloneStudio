import numpy as np,pickle
from multiprocessing import Pool
from celp import decode
from kor_flower import *
def bug(F): F=F.copy(); F[:,14]=(F[:,14]&~1)|(F[:,13]&1); return F        # what the game really sends
def dec(i): return decode(bug(R[i][0])).astype(np.float32)
CAND=[194,478,167,166]
def job2(a):
    i,fs,y=a; c,p=ncc(rs(y,fs)); return i,fs,float(c),p/FS
if __name__=='__main__':
    A=R[194][0]; W=np.fromfile('apple/out/apple words.bin','<u2'); rev=lambda v,n:int(format(v,'0%db'%n)[::-1],2)
    cap=np.array([[rev(int(W[i+3+3*1+1])>>5&1023,10)] for i in range(0,390,15)])[:,0]; B=bug(A)
    print('places of part 2: ROM equal to the wires in %d of 26 frames; with the bug %d of 26'%((A[:,14]==cap).sum(),(B[:,14]==cap).sum()))
    with Pool(5) as p:
        ys=dict(zip(CAND,p.map(dec,CAND))); rates=np.arange(6880,7000,3.)
        for nm,src in (('ROM as written',{i:R[i][1] for i in CAND}),('as the game sends it',ys)):
            r=p.map(job2,[(i,f,src[i]) for i in CAND for f in rates],chunksize=8)
            print(nm,[(i,)+tuple(np.round(max((q for q in r if q[0]==i),key=lambda q:abs(q[2]))[1:],3)) for i in CAND])
    G=[(i,k,j) for i in CAND for k,f in enumerate(R[i][0]) for j in range(4) if f[12+3*j]>>4&15>=14]
    print('parts with volume 14 or 15 in these words:',[(i,k,j,int(R[i][0][k][12+3*j]>>4&15)) for i in CAND for k in range(len(R[i][0])) for j in range(4) if (R[i][0][k][12+3*j]>>4&15)>=13])
