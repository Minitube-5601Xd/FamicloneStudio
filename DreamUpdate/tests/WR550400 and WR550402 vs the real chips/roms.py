# Rebuilds the ROM of the WR550400 and the WR550402 from the captures of their pins, only with the bits that were read,
# and writes what this folder's decoder says that each voice gives, so the test "wr" of App tests can compare FamiStudio with it.
#   python roms.py <output folder>      (run it in the folder with the unpacked captures)
# The ROMs are the audio of the game : use a temporary folder, they are not part of the project.
import sys,os,numpy as np
from chip import blocks,sounds
from dec import decode,OKI
out=sys.argv[1]
for name in ('WR550400','WR550402'):
    rom=np.full(1<<20,-1,np.int8); twice=bad=0; order=[]
    for adr,t,b in blocks(name+'.logicdata'):
        assert adr>=0,(name,adr,len(b))
        if len(b)==20: order.append(adr)
        old=rom[adr:adr+len(b)]; k=old>=0; twice+=k.sum(); bad+=(old[k]!=b[:len(old)][k]).sum(); rom[adr:adr+len(b)]=b
    known=(rom>=0); last=np.flatnonzero(known[:0xF0000]).max()
    rom[rom<0]=0; np.packbits(rom.astype(np.uint8),bitorder='little').tofile(os.path.join(out,name+'.rom'))
    print(f'{name}: {known.sum()} bits read from the pins, {twice} of them more than once ({bad} different), pointers read {[hex(a) for a in order]}, last bit of data {last:X}')
    with open(os.path.join(out,name+'.txt'),'w') as f:
        for a,s in zip(order,sounds(name+'.logicdata')):
            v=i=0;o=[]
            for adr,t,q in s:
                if adr==0xF0000: o.append([v]*len(q)); continue
                x,st=decode(q,OKI,v=v,i=i); v,i=int(x[-1]),int(st[-1]); o.append([int(z) for z in x])
            f.write(f'{a//20}|'+'|'.join(' '.join(map(str,z)) for z in o)+'\n')
