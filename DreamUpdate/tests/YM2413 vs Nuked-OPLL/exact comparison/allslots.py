import numpy as np,sys,subprocess,os
n=sys.argv[1]; N=int(sys.argv[2]); nm=lambda s:(s//2)//3*6+(s//2)%3+3*(s%2)
subprocess.run([os.path.abspath('nk3.exe'),'seq/%s.txt'%n,str(N),'seq/%s.ntr'%n]); subprocess.run([os.path.abspath('cs/bin/Release/net8.0/cs.exe'),'trace','seq',n,'0','0','0',str(N)])
A=np.fromfile('seq/%s.tr'%n,'<i4').reshape(-1,18,3); B=np.fromfile('seq/%s.ntr'%n,'<i4').reshape(-1,18,3)
W=[tuple(map(int,l.split())) for l in open('seq/%s.log'%n) if l[0]!='#']
for s in range(18):
    k=nm(s); q=(k+17)%18; i=np.arange(1500,N-9); lv=B[:,q,1]; best=None
    for a in (0,1,2):
        r=(int((A[i,s,1]!=lv[i+a]).sum()),a); best=r if best is None or r<best else best
    pb=min((int((A[i,s,0]!=B[i+a,k,0]).sum()),a) for a in (0,1,2,3))
    bl=i[A[i,s,1]!=lv[i+best[1]]]; bp=i[A[i,s,0]!=B[i+pb[1],k,0]]
    f=lambda b,ours,ref:[(int(j),int(ours[j]),int(ref[j])) for j in b[np.r_[True,np.diff(b)>40]][:3]] if len(b) else ''
    print('slot %2d level wrong %5d (shift %d) %s  phase wrong %5d (shift %d) %s'%(s,best[0],best[1],f(bl,A[:,s,1],np.r_[lv[best[1]:],[0]*3]),pb[0],pb[1],f(bp,A[:,s,0],np.r_[B[pb[1]:,k,0],[0]*3])))
print(['%d:%02x=%02x'%x for x in W if x[0]<int(sys.argv[3])][-int(sys.argv[4]):])
