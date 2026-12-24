# whole chip: both pins added, ours (per channel, exported by "sum") against the reference
import numpy as np,sys,subprocess,os,glob
CS=os.path.abspath('cs/bin/Release/net8.0/cs.exe')
names=sys.argv[1].split(',')
for f in sorted(glob.glob('seq/*.nk')):
    n=os.path.basename(f)[:-3]
    if not any(n.startswith(q) for q in names): continue
    subprocess.run([CS,'sum','seq',n],check=True)
    N=np.fromfile(f,'<i2').reshape(-1,2).astype(int); O=np.fromfile('seq/%s.sum'%n,'<i4').reshape(-1,14)//8
    fm=-O[:,:9]; dr=-O[:,9:]//2                      # DAC steps, positive like the reference
    best=None
    for leak in (1,):
      for sg in (1,):
        T=fm.sum(1)+2*dr.sum(1); R=N.sum(1)
        for L in range(-1,4):
            a=T[1500:len(T)-8]; b=R[1500+L:len(R)-8+L]; d=a-b; v,c=np.unique(d,return_counts=True); m=v[c.argmax()]; bad=np.flatnonzero(d!=m); r=(len(bad),leak,sg,L,int(m),int(np.abs(d-m).max()),(bad[:4]+1500).tolist())
            if leak==0:
                if best is None or r<best: best=r
            else:
                if 'b1' not in dir() or b1 is None or r<b1: b1=r
    print("%-9s samples %7d  different %5d  max %3d"%(n,len(a),b1[0],b1[5])); b1=None
