# A tiny NSF : each song plays the same A4 on the last N163 channel, with 4, 1 and 8 channels.
import sys, struct
num=[4,1,8]; L=32
def regs(n):
    f=round(440*15*65536*L*n/1789773); return bytes([f&255,0,(f>>8)&255,0,((256-L)&0xFC)|((f>>16)&3),0,0,((n-1)<<4)|15])
base=0x8000; code=bytearray()
def lo(a): return a&255
def hi(a): return a>>8
code+=bytes([0x0A,0x0A,0x0A,0xAA])             # asl*3, tax : X = song*8
code+=bytes([0xA9,0x80,0x8D,0x00,0xF8,0xA0,0x00]) # address 0, autoincrement ; ldy #0
loop=len(code); wfix=len(code)+1
code+=bytes([0xB9,0,0,0x8D,0x00,0x48,0xC8,0xC0,16,0xD0]); code+=bytes([(loop-(len(code)+1))&255])
code+=bytes([0xA9,0xF8,0x8D,0x00,0xF8,0xA0,0x08])
loop2=len(code); tfix=len(code)+1
code+=bytes([0xBD,0,0,0x8D,0x00,0x48,0xE8,0x88,0xD0]); code+=bytes([(loop2-(len(code)+1))&255])
code+=bytes([0x60]); play=base+len(code); code+=bytes([0x60])
wave=base+len(code); s=[min(15,i) if i<16 else 31-i for i in range(32)]
code+=bytes(s[i]|s[i+1]<<4 for i in range(0,32,2)); table=base+len(code)
for n in num: code+=regs(n)
code[wfix:wfix+2]=struct.pack('<H',wave); code[tfix:tfix+2]=struct.pack('<H',table)
h=b'NESM\x1a\x01'+bytes([len(num),1])+struct.pack('<HHH',base,base,play)
h+=b'N163 channels'.ljust(32,b'\0')+b'test'.ljust(32,b'\0')+b'-'.ljust(32,b'\0')+struct.pack('<H',16639)+bytes(8)+struct.pack('<H',19997)+bytes([0,0x10])+bytes(4)
assert len(h)==128; open(sys.argv[1],'wb').write(h+code)
