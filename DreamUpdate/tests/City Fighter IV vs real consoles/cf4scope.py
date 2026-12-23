# Reads the steps of the DAC of City Fighter IV in krzysiobal's oscilloscope picture (NESdev wiki, 1 ms per division, 1 V per division)
import sys,numpy as np
from PIL import Image
a=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(float); Y=(a[:,:,0]>150)&(a[:,:,1]>150)&(a[:,:,2]<110); H,Wd=Y.shape
# grid: dotted lines are grey
g=((np.abs(a[:,:,0]-a[:,:,1])<12)&(np.abs(a[:,:,0]-a[:,:,2])<12)&(a[:,:,0]>25)); col=g.sum(0); row=g.sum(1)
cx=[i for i in range(2,Wd-2) if col[i]==max(col[i-2:i+3]) and col[i]>np.percentile(col,93)]; ry=[i for i in range(2,H-2) if row[i]==max(row[i-2:i+3]) and row[i]>np.percentile(row,93)]
print('grid columns',cx,'rows',ry)
y=np.full(Wd,np.nan)
for x in range(Wd):
    r=np.nonzero(Y[:,x])[0]
    if len(r): w=a[r,x,0]+a[r,x,1]; y[x]=np.sum(r*w)/w.sum()
seg=[]; s=0
for x in range(1,Wd+1):
    if x==Wd or np.isnan(y[x]) or abs(y[x]-np.nanmedian(y[s:x]))>3:
        if x-s>5: seg.append((s,x,round(float(np.nanmedian(y[s:x])),1)))
        s=x
print(seg)
