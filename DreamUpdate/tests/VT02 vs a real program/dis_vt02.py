# Disassembler for the mini arcade dumps with a VT02 : bits 5 and 6 of the opcodes are swapped.
#   python -I dis_vt02.py file.bin start-end [start-end...]      7D5A2-7D65F is the PCM driver of the menu
import os; HERE=os.path.dirname(os.path.abspath(__file__))
import sys,importlib.util
spec=importlib.util.spec_from_file_location('dis',os.path.join(HERE,'..','VT369 vs a real ROM','dis.py')); d=importlib.util.module_from_spec(spec); spec.loader.exec_module(d)
for k in (0x62,0x5a,0x7a,0xa7,0xbf,0x3c,0x34,0xc2,0xd2,0xa3): d.OPS.pop(k,None)
b=open(sys.argv[1],'rb').read(); 
if b[:4]==b'NES\x1a': b=b[16:]
for r in sys.argv[2:]:
    s,e=(int(x,16) for x in r.split('-')); print('---',r); a=s; line=[]
    while a<e:
        o=bytearray(b[a:a+3]); q=o[0]; o[0]=(q&0x9f)|((q&0x20)<<1)|((q&0x40)>>1); o=bytes(o); t,z,_,_=d.one(o+b'\0\0\0',0)
        if z==2 and t[:3] in('BCC','BCS','BEQ','BNE','BMI','BPL','BVC','BVS'): v=b[a+1]; t=t[:3]+' %X'%(a+2+(v-256 if v>127 else v))
        line.append('%06X %-8s %-13s'%(a,o[:z].hex(),t)); a+=z
        if len(line)==4: print(' | '.join(line)); line=[]
    print(' | '.join(line))
