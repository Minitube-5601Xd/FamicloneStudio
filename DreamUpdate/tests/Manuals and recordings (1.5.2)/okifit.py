# Finds the filter of FamiStudio : fits 2 and 3 sections of 2 poles and 2 zeros to the curve. python okifit2.py curve.txt   (needs numpy and scipy, a minute)
import sys,numpy as np
from scipy.optimize import least_squares
f,d=np.loadtxt(sys.argv[1]).T
g=np.geomspace(300,48000,500); D=np.interp(g,f,d); D[g<f[0]]=0
w=np.where(g<3600,6,np.where(g<8000,2.0,0.35))
def H(p,g,n):
    s=1j*g/1000; h=np.ones(len(g),complex)
    for i in range(n):
        fp,q,fz=abs(p[3*i]),abs(p[3*i+1]),abs(p[3*i+2]); h*=(1+(s/fz)**2)/(1+s/(fp*q)+(s/fp)**2)
    return h
best=None; rng=np.random.default_rng(1)
for n in (2,3):
    best=None
    for t in range(60):
        p0=[]
        for i in range(n): p0+=[rng.uniform(2.5,5),rng.uniform(.5,3),rng.uniform(8,60)]
        r=least_squares(lambda p:w*(20*np.log10(abs(H(p,g,n))+1e-9)-D),p0,loss='soft_l1')
        if best is None or r.cost<best.cost: best=r
    p=abs(best.x).reshape(-1,3); print(n,round(best.cost,1),np.round(p,4).tolist())
    e=20*np.log10(abs(H(best.x,g,n))+1e-9)
    print([ (t,round(float(np.interp(t,g,D)),1),round(float(np.interp(t,g,e)),1)) for t in (1000,2500,3000,3200,3500,3900,4500,4800,5500,6500,7500,8500,9500,11000,13000,20000,30000,48000)])
