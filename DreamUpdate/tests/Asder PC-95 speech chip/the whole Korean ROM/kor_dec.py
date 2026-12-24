import numpy as np,pickle,io,contextlib,time,wave
with contextlib.redirect_stdout(io.StringIO()):
    import kor
from kor import *
from celp import decode
from multiprocessing import Pool
def job(o): F=[fields(f)[0] for f in walk(o)[0]]; return np.array(F),decode(F).astype(np.float32)
if __name__=='__main__':
    t=time.time(); W=np.fromfile('apple/out/apple words.bin','<u2'); rev=lambda v,n:int(format(v,'0%db'%n)[::-1],2); A=[]
    for i in range(0,390,15):
        f=[int(x) for x in W[i:i+15]]; x,yy,z=rev(f[0]>>4&0x7ff,11),rev(f[1]>>4&0x7ff,11),rev(f[2]>>3&0xfff,12)
        r=[x&7,x>>3&15,x>>7&15,yy&15,yy>>4&15,yy>>8&7,z&7,z>>3&7,z>>6&7,z>>9&7]
        for j in range(4): r+=[rev(f[3+3*j]>>7&255,8),rev(f[4+3*j]>>5&1023,10),rev(f[5+3*j]>>5&1023,10)]
        A.append(r)
    A=np.array(A); w=wave.open('apple/out/apple, decoded from the bits.wav'); ref=np.frombuffer(w.readframes(1<<20),'<i2').astype(float); y=decode(A); print('my fast decoder against the old one:',np.corrcoef(y,ref[:len(y)])[0,1])
    with Pool(5) as p: r=p.map(job,T1+T2,chunksize=12)
    pickle.dump(r,open('kor_dec.pkl','wb')); print(len(r),'words decoded in %.0f s'%(time.time()-t))
    peak=np.array([np.abs(x[1]).max() for x in r]); print('peaks: median %.0f max %.0f; over 10000: %d'%(np.median(peak),peak.max(),(peak>10000).sum()))
    hit=[i for i,x in enumerate(r) if len(x[0])==len(A) and (x[0]==A).all()]; near=sorted((-(x[0][:min(len(x[0]),26)]==A[:min(len(x[0]),26)]).mean(),i) for i,x in enumerate(r))[:3]; print('"apple" is word',hit,'nearest',near)
