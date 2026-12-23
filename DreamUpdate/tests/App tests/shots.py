import glob,struct,sys,os
from PIL import Image
for p in sorted(glob.glob(sys.argv[1]+'/*.rgba')):
    b=open(p,'rb').read(); w,h=struct.unpack('<ii',b[:8]); Image.frombytes('RGBA',(w,h),b[8:]).convert('RGB').transpose(Image.FLIP_TOP_BOTTOM).save(p[:-5]+'.png'); os.remove(p); print(os.path.basename(p),w,h)
