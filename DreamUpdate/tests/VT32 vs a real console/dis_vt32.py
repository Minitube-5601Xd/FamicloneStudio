# 6502 disassembler for the encrypted programs of the VT32 : only the opcodes are XORed with $A1.
#   python -I dis_vt32.py file.nes start end [xor]      NX-85 : 7D50E 7D660 is the sound driver of the menu
import os; HERE=os.path.dirname(os.path.abspath(__file__))
import sys,importlib.util
spec=importlib.util.spec_from_file_location('dis',os.path.join(HERE,'..','VT369 vs a real ROM','dis.py')); d=importlib.util.module_from_spec(spec); spec.loader.exec_module(d)
for k in (0x62,0x5a,0x7a,0xa7,0xbf,0x3c,0x34,0xc2,0xd2): d.OPS.pop(k,None)
def run(b,a,end,xor=0xA1,org=None):
    while a<end:
        o=bytearray(b[a:a+3]); o[0]^=xor; t,z,_,_=d.one(o+b'\0\0\0',0)
        if t.startswith(('B','.')) and z==2 and t[1:3] in('CC','CS','EQ','NE','MI','PL','VC','VS'):
            v=b[a+1]; t=t[:3]+' %X'%((a+2+(v-256 if v>127 else v)))
        print('%07X %s %-8s %s'%(a,'' if org is None else '$%04X'%(org+a-ORG0),b[a:a+z].hex(' '),t)); a+=z
if __name__=='__main__':
    b=open(sys.argv[1],'rb').read()[16:]; s,e=(int(x,16) for x in sys.argv[2:4]); ORG0=s&~0x1fff; run(b,s,e,int(sys.argv[4],16) if len(sys.argv)>4 else 0xa1,0xC000)
