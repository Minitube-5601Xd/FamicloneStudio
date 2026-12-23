# Reads the low-pass curve that OKI printed for the AOUT pin of the MSM6585, and compares FamiStudio's filter with it.
#   python okifilter.py "<the MSM6585 data sheet of Chip research/MSM6585 research>" curve.txt        (needs numpy, pillow and pymupdf)
# The grid was located once by hand, for this page at 400 dpi.
import sys,numpy as np,pymupdf
from PIL import Image
p=pymupdf.open(sys.argv[1])[7]; r=p.rect
pm=p.get_pixmap(dpi=400,clip=pymupdf.Rect(0,r.height*0.08,r.width,r.height*0.55)); a=np.array(Image.frombytes('RGB',(pm.width,pm.height),pm.samples).convert('L'))<110
rows=[399,518,636.5,749,855.5,976.5,1088.5,1205.5,1326,1444,1558]; db=[20,10,0,-10,-20,-30,-40,-50,-60,-70,-80]
fx=np.array([611,773,875,939,985,1028,1062,1090.5,1118.5,1144.5,1303,1400,1464,1509,1552,1588.5,1614.5,1642,1667,1828,1925,1989,2046.]); fv=np.array([100,200,300,400,500,600,700,800,900,1000,2000,3000,4000,5000,6000,7000,8000,9000,10000,20000,30000,40000,50000.])
grid=[round(c) for c in fx]
pts=[]; y=636.5
for x in range(1350,2044):
    if any(abs(x-c)<=3 for c in grid): continue
    ys=np.where(a[405:1552,x])[0]+405
    if not len(ys): continue
    # runs of dark pixels; a grid line alone is a run at a grid row of <=4 px
    runs=np.split(ys,np.where(np.diff(ys)>1)[0]+1); best=None
    for q in runs:
        m=q.mean()
        if min(abs(m-r) for r in rows)<3.5 and len(q)<=5: continue
        if len(q)>140: continue
        c=abs(m-y); 
        if best is None or c<best[0]: best=(c,m)
    if best and best[0]<70: y=best[1]; pts.append((x,y))
X=np.array([p[0] for p in pts],float); Y=np.array([p[1] for p in pts]); f=10**np.interp(X,fx,np.log10(fv)); d=np.interp(Y,rows,db)
np.savetxt(sys.argv[2],np.c_[f,d],fmt='%.1f\t%.2f',header='Hz (at a sample rate of 8 kHz)\tdB. Read from the graph of the AOUT pin, page 55 of the OKI databook of 1994',encoding='utf-8')
# FamiStudio : poles Hz, Q, notch Hz.
S=((3294.8,2.4344,14230.5),(2336.6,0.6293,8828.4)); g=f; h=np.ones(len(g),complex)
for fp,q,fz in S: s=1j*g; h*=(1+(s/fz)**2)/(1+s/(fp*q)+(s/fp)**2)
e=20*np.log10(abs(h)); print('Hz      OKI     FamiStudio')
for t in (2500,3000,3200,3500,3900,4500,4800,5500,6500,7500,8500,9500,11000,13000,20000):
    i=np.argmin(abs(f-t)); print(f'{t:6} {d[i]:7.1f} {e[i]:9.1f}')
k=f<7500; print('biggest difference up to 7.5 kHz :',round(abs(e-d)[k].max(),2),'dB')
