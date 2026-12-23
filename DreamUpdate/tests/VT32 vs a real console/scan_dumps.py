# LDA/LDX/LDY #imm + STA/STX/STY reg, with any constant XOR on the opcodes. Only reports groups of at least 2 different sound registers within 160 bytes with the same key
import sys,os,re,collections
regs=[0x4030,0x4031,0x4032,0x4033,0x4034,0x4035,0x4036,0x4037,0x4038]
pairs={0xA9^0x8D:'A',0xA2^0x8E:'X',0xA0^0x8C:'Y'}
for f in sys.argv[1:]:
    d=open(f,'rb').read(); hits=[]
    for r in regs:
        for m in re.finditer(re.escape(bytes((r&255,0x40))),d):
            o=m.start()
            if o<3: continue
            x=d[o-3]^d[o-1]
            if x in pairs: k=d[o-1]^{'A':0x8D,'X':0x8E,'Y':0x8C}[pairs[x]]; hits.append((o,r,d[o-2],k))
    hits.sort(); G=[]; 
    for h in hits:
        for g in reversed(G[-40:]):
            if g[-1][3]==h[3] and h[0]-g[-1][0]<160: g.append(h); break
        else: G.append([h])
    G=[g for g in G if len({h[1] for h in g})>=2 and any(h[1] in (0x4032,0x4033,0x4035,0x4036) for h in g)]
    c=collections.Counter((hex(g[0][3]),' '.join('%X=%02X'%(h[1],h[2]) for h in g)[:170]) for g in G); print('##',os.path.basename(f)[:50],len(d)>>20,'MB, groups',len(G))
    for (k,t),n in c.most_common(14): print('   key',k,'x%d'%n,t)
