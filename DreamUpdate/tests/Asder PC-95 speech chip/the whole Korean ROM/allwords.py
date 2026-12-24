import numpy as np,wave,sys,time
from multiprocessing import Pool
from kor_bug import dec,R
if __name__=='__main__':
    t=time.time(); out=[]; at=0; L=[]
    with Pool(4) as p:
        for i,y in enumerate(p.imap(dec,range(len(R)),chunksize=16)):
            y=np.asarray(y,float); L.append((i,at/7011.5,len(y)/7011.5)); g=np.zeros(1750); out+=[y,g]; at+=len(y)+len(g)
    y=np.concatenate(out); top=np.percentile(np.abs(y),99.99); w=wave.open(sys.argv[1],'wb'); w.setparams((1,2,7012,0,'NONE','')); w.writeframes((np.clip(y/top*.9,-1,1)*32767).astype('<i2').tobytes()); w.close()
    open(sys.argv[2],'w',newline='\r\n').write('Word, start (min:sec), length (s). The words 0 to 172 are the first table of the game, the rest the second.\n'+''.join('%4d  %2d:%05.2f  %.2f\n'%(i,a//60,a%60,l) for i,a,l in L)); print('%d words, %.1f min, made in %.0f s, apple at %.1f s'%(len(L),at/7011.5/60,time.time()-t,L[194][1]))
