# LPC-D6, the speech format of the chip of the Subor V : reads its tables and its example from the manual of Texas Instruments, and checks that they agree.
#   python d6.py "<spss011d.pdf>" tables.txt [speech.wav]        (needs pymupdf, and numpy for the speech)
import sys,re,pymupdf
t='\n'.join(p.get_text(sort=True) for p in pymupdf.open(sys.argv[1])).split('\n')
a=next(i for i,l in enumerate(t) if 'D6 SPEECH DECODING TABLES' in l); cur=None; T={}; names=[]
for l in t[a:a+2500]:
    m=re.search(r'\b([A-Z][A-Z0-9_]{3,})\s+BYTE',l)
    if m: cur=m.group(1); T[cur]=[]; names.append(cur)
    m=re.search(r'BYTE\s+(#.*)',l)
    if m and cur: T[cur]+=[int(x,16) for x in re.findall(r'#([0-9A-Fa-f]{2})',m.group(1))]
print([(k,len(T[k])) for k in names])
BITS=[6,6,5,5,4,4,4,3,3,3]
def parse(d,msb):
    s=''.join((f'{b:08b}' if msb else f'{b:08b}'[::-1]) for b in d); p=0; f=[]
    def g(n):
        nonlocal p; v=int(s[p:p+n] or '0',2); p+=n; return v
    while p+4<=len(s):
        e=g(4)
        if e==0: f.append(('silent',)); continue
        if e==15: return f,p,'stop'
        r=g(1); pi=g(7)
        if r: f.append(('repeat',e,pi)); continue
        n=4 if pi==0 else 10; f.append(('unvoiced' if pi==0 else 'voiced',e,pi,[g(b) for b in BITS[:n]]))
    return f,p,'no stop'
if __name__=='__main__':
    tb=[k for k in names if k.startswith('TBL')]
    with open(sys.argv[2],'w') as o:
        o.write('# LPC-D6 decoding tables, from appendix B of the TSP50C0x/1x Family Design Manual (Texas Instruments). Hexadecimal.\n# Pitch, K1 and K2 : 2 bytes for each value. The others : 1 byte.\n')
        for k in tb: o.write(f'\n{k} ({len(T[k])} bytes)\n'+'\n'.join(' '.join('%02X'%x for x in T[k][i:i+16]) for i in range(0,len(T[k]),16))+'\n')
    # The example : the words "One" to "Six", at the offsets that the manual gives. Each one must stop inside its own space, and right at its end.
    V=T['PHRASE2']; at=[0,0x84,0xF6,0x17A,0x1E0,0x28C]
    for w,a,e in zip(('One','Two','Three','Four','Five','Six'),at,at[1:]+[None]):
        for msb in (False,True):
            f,q,why=parse(V[a:e],msb); n=(e or a+(q+7)//8)-a
            print(f"{w:6} {'highest' if msb else 'lowest '} bit first : {len(f):3} frames, {why}, {(q+7)//8} bytes used of {n if e else '?'}  "+''.join(x[0][0] for x in f)[:60])
    # Speaks the example, at 10 kHz. The tables, the filter and the frames of 200 samples come from the manual. The pulse of the voice doesn't :
    # the chip has it in a ROM of 384 bytes that the manual doesn't print. This one is a plain click with less treble.
    if len(sys.argv)>3:
        import wave,numpy as np
        at=at+[None]
        s8=lambda b:b-256 if b>127 else b
        K=[[(s8(T['TBLK%d'%(k+1)][2*i])+T['TBLK%d'%(k+1)][2*i+1]/16)/128 for i in range(64)] if k<2 else [s8(v)/128 for v in T['TBLK%d'%(k+1)]] for k in range(10)]
        E=T['TBLEN']; P=[T['TBLPH'][2*i]+T['TBLPH'][2*i+1]/16 for i in range(128)]
        def syn(w,pulse,uv,tilt):
            f,_,_=parse(V[at[w]:at[w+1]],False); rng=np.random.default_rng(1); k=[0.0]*10; en=0.0; pi=80.0; x=[0.0]*11; ph=0.0; pos=10**6; out=[]; y=0.0; was=None
            for fr in f+[('silent',)]*3:
                te=E[fr[1]] if len(fr)>1 else 0; tk=k[:]; tp=pi; un=len(fr)>2 and fr[2]==0
                if fr[0] in('voiced','unvoiced'): tk=[K[i][v] for i,v in enumerate(fr[3])]+[0.0]*(10-len(fr[3]))
                if len(fr)>2 and fr[2]: tp=P[fr[2]]
                if was is None or (un!=was and len(fr)>1): k=tk[:]; pi=tp
                if len(fr)>1: was=un
                e0,k0,p0=en,k[:],pi
                for n in range(200):
                    m=(n//25+1)/8; en=e0+(te-e0)*m; pi=p0+(tp-p0)*m; k=[i+(j-i)*m for i,j in zip(k0,tk)]
                    if was: u=rng.choice((-1,1))*uv
                    else:
                        ph+=1; pos+=1
                        if ph>=pi: ph-=pi; pos=0
                        u=pulse[pos] if pos<len(pulse) else 0.0
                    u*=en
                    for i in range(9,-1,-1): u-=k[i]*x[i]; x[i+1]=x[i]+k[i]*u
                    x[0]=u; y=y*tilt+u; out.append(y)
            return np.array(out)
        y=np.concatenate([syn(w,[4.0],.15,0.6) for w in range(6)]); o=wave.open(sys.argv[3],'wb'); o.setnchannels(1); o.setsampwidth(2); o.setframerate(10000); o.writeframes((y*28000/abs(y).max()).astype(np.int16).tobytes()); o.close()
