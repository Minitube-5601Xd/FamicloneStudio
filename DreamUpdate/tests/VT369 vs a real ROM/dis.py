# Small 6502 disassembler for the sound program of the VT369 (with its extra instructions).
#   python -I dis.py rom.bin 7819C 78417      (start and end in the file, in hexadecimal)
import sys
OPS={}
def d(s,mode,*codes):
    for m,c in zip(s.split(),codes): OPS[c]=(m,mode)
L="""ADC 69 imm 65 zp 75 zpx 6D abs 7D abx 79 aby 61 izx 71 izy
AND 29 imm 25 zp 35 zpx 2D abs 3D abx 39 aby 21 izx 31 izy
ASL 0A acc 06 zp 16 zpx 0E abs 1E abx
BCC 90 rel;BCS B0 rel;BEQ F0 rel;BMI 30 rel;BNE D0 rel;BPL 10 rel;BVC 50 rel;BVS 70 rel
BIT 24 zp 2C abs;BRK 00 imp;CLC 18 imp;CLD D8 imp;CLI 58 imp;CLV B8 imp
CMP C9 imm C5 zp D5 zpx CD abs DD abx D9 aby C1 izx D1 izy
CPX E0 imm E4 zp EC abs;CPY C0 imm C4 zp CC abs
DEC C6 zp D6 zpx CE abs DE abx;DEX CA imp;DEY 88 imp
EOR 49 imm 45 zp 55 zpx 4D abs 5D abx 59 aby 41 izx 51 izy
INC E6 zp F6 zpx EE abs FE abx;INX E8 imp;INY C8 imp
JMP 4C abs 6C ind;JSR 20 abs
LDA A9 imm A5 zp B5 zpx AD abs BD abx B9 aby A1 izx B1 izy
LDX A2 imm A6 zp B6 zpy AE abs BE aby;LDY A0 imm A4 zp B4 zpx AC abs BC abx
LSR 4A acc 46 zp 56 zpx 4E abs 5E abx;NOP EA imp
ORA 09 imm 05 zp 15 zpx 0D abs 1D abx 19 aby 01 izx 11 izy
PHA 48 imp;PHP 08 imp;PLA 68 imp;PLP 28 imp
ROL 2A acc 26 zp 36 zpx 2E abs 3E abx;ROR 6A acc 66 zp 76 zpx 6E abs 7E abx
RTI 40 imp;RTS 60 imp
SBC E9 imm E5 zp F5 zpx ED abs FD abx F9 aby E1 izx F1 izy
SEC 38 imp;SED F8 imp;SEI 78 imp
STA 85 zp 95 zpx 8D abs 9D abx 99 aby 81 izx 91 izy
STX 86 zp 96 zpy 8E abs;STY 84 zp 94 zpx 8C abs
TAX AA imp;TAY A8 imp;TSX BA imp;TXA 8A imp;TXS 9A imp;TYA 98 imp"""
for l in L.replace('\n',';').split(';'):
    p=l.split()
    for i in range(1,len(p),2): OPS[int(p[i],16)]=(p[0],p[i+1])
N={'imp':1,'acc':1,'imm':2,'zp':2,'zpx':2,'zpy':2,'izx':2,'izy':2,'rel':2,'abs':3,'abx':3,'aby':3,'ind':3}
F={'imp':'','acc':'A','imm':'#$%02X','zp':'$%02X','zpx':'$%02X,X','zpy':'$%02X,Y','izx':'($%02X,X)','izy':'($%02X),Y','abs':'$%04X','abx':'$%04X,X','aby':'$%04X,Y','ind':'($%04X)'}
def one(m,a):
    o=m[a]
    if o not in OPS: return '.byte $%02X'%o,1,None,None
    n,k=OPS[o]; z=N[k]; v=m[a+1] if z==2 else m[a+1]|m[a+2]<<8 if z==3 else 0
    if k=='rel': t=a+2+(v-256 if v>127 else v); return '%s $%04X'%(n,t),2,t,n
    return (n+' '+(F[k]%v if '%' in F[k] else F[k])).strip(),z,v if n in('JMP','JSR') and k=='abs' else None,n
for _o, _m in {0x62: ('ADX', 'abs'), 0x5A: ('TAD', 'imp'), 0x7A: ('TDA', 'imp'), 0xA7: ('LDAXD', 'izy'), 0xBF: ('LDAD', 'abx'), 0x3C: ('PLX', 'imp'), 0x34: ('PLY', 'imp'), 0xC2: ('PHX', 'imp'), 0xD2: ('PHY', 'imp')}.items(): OPS[_o] = _m
if __name__ == '__main__':
    m = open(sys.argv[1], 'rb').read(); a, end = (int(x, 16) for x in sys.argv[2:4])
    while a < end:
        t, z, _, _ = one(m, a); print('%06X  %-9s %s' % (a, m[a:a + z].hex(' '), t)); a += z
