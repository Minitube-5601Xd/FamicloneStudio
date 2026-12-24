import sys,struct,glob,os
from PIL import Image
for f in glob.glob(sys.argv[1]+'/'+sys.argv[2]+'*.rgba'):
    b=open(f,'rb').read(); w,h=struct.unpack('<ii',b[:8]); Image.frombytes('RGBA',(w,h),b[8:]).transpose(Image.FLIP_TOP_BOTTOM).convert('RGB').save(sys.argv[3]+'/'+os.path.basename(f)[:-5]+'.png'); os.remove(f)
