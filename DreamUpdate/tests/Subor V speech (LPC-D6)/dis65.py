import re,sys
d=open(__import__('os').environ.get('ROM','edu/korean_pc95.nes'),'rb').read()[16:]
IM={}
T="""00 BRK 1|01 ORA (z,X) 2|05 ORA z 2|06 ASL z 2|08 PHP 1|09 ORA # 2|0A ASL 1|0D ORA a 3|0E ASL a 3|10 BPL r 2|11 ORA (z),Y 2|15 ORA z,X 2|16 ASL z,X 2|18 CLC 1|19 ORA a,Y 3|1D ORA a,X 3|1E ASL a,X 3|20 JSR a 3|21 AND (z,X) 2|24 BIT z 2|25 AND z 2|26 ROL z 2|28 PLP 1|29 AND # 2|2A ROL 1|2C BIT a 3|2D AND a 3|2E ROL a 3|30 BMI r 2|31 AND (z),Y 2|35 AND z,X 2|36 ROL z,X 2|38 SEC 1|39 AND a,Y 3|3D AND a,X 3|3E ROL a,X 3|40 RTI 1|41 EOR (z,X) 2|45 EOR z 2|46 LSR z 2|48 PHA 1|49 EOR # 2|4A LSR 1|4C JMP a 3|4D EOR a 3|4E LSR a 3|50 BVC r 2|51 EOR (z),Y 2|55 EOR z,X 2|56 LSR z,X 2|58 CLI 1|59 EOR a,Y 3|5D EOR a,X 3|5E LSR a,X 3|60 RTS 1|61 ADC (z,X) 2|65 ADC z 2|66 ROR z 2|68 PLA 1|69 ADC # 2|6A ROR 1|6C JMP (a) 3|6D ADC a 3|6E ROR a 3|70 BVS r 2|71 ADC (z),Y 2|75 ADC z,X 2|76 ROR z,X 2|78 SEI 1|79 ADC a,Y 3|7D ADC a,X 3|7E ROR a,X 3|81 STA (z,X) 2|84 STY z 2|85 STA z 2|86 STX z 2|88 DEY 1|8A TXA 1|8C STY a 3|8D STA a 3|8E STX a 3|90 BCC r 2|91 STA (z),Y 2|94 STY z,X 2|95 STA z,X 2|96 STX z,Y 2|98 TYA 1|99 STA a,Y 3|9A TXS 1|9D STA a,X 3|A0 LDY # 2|A1 LDA (z,X) 2|A2 LDX # 2|A4 LDY z 2|A5 LDA z 2|A6 LDX z 2|A8 TAY 1|A9 LDA # 2|AA TAX 1|AC LDY a 3|AD LDA a 3|AE LDX a 3|B0 BCS r 2|B1 LDA (z),Y 2|B4 LDY z,X 2|B5 LDA z,X 2|B6 LDX z,Y 2|B8 CLV 1|B9 LDA a,Y 3|BA TSX 1|BC LDY a,X 3|BD LDA a,X 3|BE LDX a,Y 3|C0 CPY # 2|C1 CMP (z,X) 2|C4 CPY z 2|C5 CMP z 2|C6 DEC z 2|C8 INY 1|C9 CMP # 2|CA DEX 1|CC CPY a 3|CD CMP a 3|CE DEC a 3|D0 BNE r 2|D1 CMP (z),Y 2|D5 CMP z,X 2|D6 DEC z,X 2|D8 CLD 1|D9 CMP a,Y 3|DD CMP a,X 3|DE DEC a,X 3|E0 CPX # 2|E1 SBC (z,X) 2|E4 CPX z 2|E5 SBC z 2|E6 INC z 2|E8 INX 1|E9 SBC # 2|EA NOP 1|EC CPX a 3|ED SBC a 3|EE INC a 3|F0 BEQ r 2|F1 SBC (z),Y 2|F5 SBC z,X 2|F6 INC z,X 2|F8 SED 1|F9 SBC a,Y 3|FD SBC a,X 3|FE INC a,X 3"""
for e in T.split('|'):
    p=e.split(' '); IM[int(p[0],16)]=(p[1],' '.join(p[2:-1]),int(p[-1]))
def dis(o,end,org):
    while o<end:
        op=d[o]; 
        if op not in IM: print('%05X %04X  .db %02X'%(o,org,op)); o+=1; org+=1; continue
        n,m,l=IM[op]; v=d[o+1] if l==2 else d[o+1]|d[o+2]<<8 if l==3 else 0
        if m=='r': a='$%04X'%((org+2+(v-256 if v>127 else v))&0xffff)
        elif l==1: a=''
        else: a=re.sub('[za#]',lambda q:('#$%02X' if q[0]=='#' else '$%02X' if q[0]=='z' else '$%04X')%v,m,1)
        print('%05X %04X  %s %s'%(o,org,n,a)); o+=l; org+=l
if __name__=='__main__':
    if len(sys.argv)>1: dis(int(sys.argv[1],16),int(sys.argv[2],16),int(sys.argv[3],16))
    else:
        for r in (3,4,5,6,7):
            print(r,[hex(m.start()) for op in (0x8D,0x8E,0x8C,0xAD,0x2C) for m in re.finditer(re.escape(bytes([op,r,0x4C])),d)])
