import numpy as np,sys,subprocess,os
nm=lambda s:(s//2)//3*6+(s//2)%3+3*(s%2)
def go(n,slots,egs,N=70000):
    B=None
    subprocess.run([os.path.abspath('nk3.exe'),'seq/%s.txt'%n,str(N),'seq/%s.ntr'%n]); B=np.fromfile('seq/%s.ntr'%n,'<i4').reshape(-1,18,3)
    for e in egs:
        subprocess.run([os.path.abspath('cs/bin/Release/net8.0/cs.exe'),'trace','seq',n,'0',str(e),'1',str(N)]); A=np.fromfile('seq/%s.tr'%n,'<i4').reshape(-1,18,3); out=[]
        for s in slots:
            k=nm(s); ph=B[:,k,0]; q=(k+17)%18; lv=B[:,q,1]; 
            lv=lv if q==16 else np.r_[lv[:1],lv[:-1]]     # operator 16 is updated before it is used
            i=np.arange(1600,N-9); ap,al=A[:,s,0],A[:,s,1]
            sh=min(range(-1,5),key=lambda M:int(((ap[i]!=ph[i+M])&(al[i]<120)).sum())); bad=i[(al[i]!=lv[i+sh])&((al[i]<120)|(lv[i+sh]<120))]
            out.append('slot %d shift %d level wrong %d phase wrong %d %s'%(s,sh,len(bad),int(((ap[i]!=ph[i+sh])&(al[i]<120)).sum()),[(int(j),int(al[j]),int(lv[j+sh])) for j in bad[np.r_[True,np.diff(bad)>50]][:6]] if len(bad) else 0))
        print(n,'eg',e,' | '.join(out))
for a in sys.argv[1:]:
    n,s=a.split(':'); go(n,[int(x) for x in s.split(',')],range(-1,1))
