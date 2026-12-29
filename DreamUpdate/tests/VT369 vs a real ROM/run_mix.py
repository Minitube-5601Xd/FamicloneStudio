# First: python -I mixers.py 240in1ar.zip <folder>, that writes w1.bin (clears the results) and w2.bin (does not).
# Runs the mixing code of the 240-in-1 of 128 MB (the bytes of the ROM, with a small 6502) and compares it with "add, double, clip to 16 bits".
#   python -I run_mix.py w1.bin 816 87D
import sys,random
m=open(sys.argv[1],'rb').read(); a0,end=(int(x,16) for x in sys.argv[2:4])
def run(v):
    r=[0]*65536
    for i,x in enumerate(v): r[0x1820+2*i]=x&255; r[0x1821+2*i]=(x>>8)&255
    r[0x80]=0x20; r[0x81]=0x18; A=X=Y=C=N=Z=0; st=[]; p=a0
    def nz(x):
        nonlocal N,Z; N=x>>7; Z=int(x==0); return x
    while p<end:
        o=m[p]; b=m[p+1]; w=b|m[p+2]<<8; rel=p+2+(b-256 if b>127 else b)
        if o==0xA0: Y=nz(b); p+=2
        elif o==0xB1: A=nz(r[(r[b]|r[b+1]<<8)+Y]); p+=2
        elif o==0x18: C=0; p+=1
        elif o==0x6D: s=A+r[w]+C; C=s>>8; A=nz(s&255); p+=3
        elif o==0x8D: r[w]=A; p+=3
        elif o==0x8E: r[w]=X; p+=3
        elif o==0x08: st.append((C,N,Z)); p+=1
        elif o==0x28: C,N,Z=st.pop(); p+=1
        elif o==0xC8: Y=nz(Y+1&255); p+=1
        elif o==0x49: A=nz(A^b); p+=2
        elif o==0x29: A=nz(A&b); p+=2
        elif o==0x90: p=rel if not C else p+2
        elif o==0xD0: p=rel if not Z else p+2
        elif o==0xF0: p=rel if Z else p+2
        elif o==0xEE: r[w]=nz(r[w]+1&255); p+=3
        elif o==0xC0: C=int(Y>=b); nz(Y-b&255); p+=2
        elif o==0xC9: C=int(A>=b); nz(A-b&255); p+=2
        elif o==0x0E: C=r[w]>>7; r[w]=nz(r[w]<<1&255); p+=3
        elif o==0x2E: t=r[w]<<1|C; C=t>>8; r[w]=nz(t&255); p+=3
        elif o==0x0A: C=A>>7; A=nz(A<<1&255); p+=1
        elif o==0xAD: A=nz(r[w]); p+=3
        elif o==0xAE: X=nz(r[w]); p+=3
        elif o==0xA2: X=nz(b); p+=2
        elif o==0xA9: A=nz(b); p+=2
        else: raise SystemExit(f'opcode {o:02X} at {p:X}')
    return [ (r[0x2800+i]<<8|r[0x2801+i]) for i in (0,2)]
rnd=random.Random(1); bad=0; clip=0; n=100000; edge=(-32768,-32767,-16384,-1,0,1,16383,32767)
for k in range(n):
    s=rnd.choice((1,4,16)); v=[rnd.choice(edge) if rnd.random()<.05 else rnd.randint(-32768,32767)//s for _ in range(4)]; want=max(-32768,min(32767,2*sum(v))); clip+=want in(-32768,32767)
    if run([x&65535 for x in v])!=[want&65535]*2: bad+=1
print(f'{n} random groups of 4 voices, {clip} of them clipped : {bad} different')
