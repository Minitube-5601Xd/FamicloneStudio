# Looks for the step table of the 3-bit ADPCM (any row, column order, also XORed with a constant) in every dump
import sys,glob,os
T=[[0,1,1,1,1,1,2,2,2,3,3,4,5,5,6,7,8,10,11,13,15],[1,3,3,3,4,4,6,6,7,9,10,12,15,16,19,22,25,30,34,40,46],[3,5,5,6,7,8,10,11,13,16,18,21,25,28,32,38,43,51,58,68,78],[4,7,7,8,10,11,14,15,18,22,25,29,35,39,45,53,60,71,81,95,109]]
S=[5,8,8,10,12,13,16,18,21,26,29,34,40,45,52,61,69,82,93,109,125]
pats={}
for i in range(4): pats['row%d'%i]=bytes(T[i][8:]); pats['row%d neg'%i]=bytes((-v)&255 for v in T[i][8:]); pats['row%d x2'%i]=bytes(2*v&255 for v in T[i][8:])
pats['cols']=bytes(T[c][i] for i in range(12,20) for c in range(4))
pats['cols+-']=bytes(v&255 for i in range(14,18) for v in [T[c][i] for c in range(4)]+[-T[c][i] for c in range(4)])
pats['S']=bytes(S[9:])
pats['row3 w']=b''.join(bytes((v,0)) for v in T[3][10:20]); pats['row2 w']=b''.join(bytes((v,0)) for v in T[2][10:20])
def delta(b,k): return bytes(b[i]^b[i+k] for i in range(len(b)-k))
import re
for f in sys.argv[1:]:
    d=open(f,'rb').read(); dx=(int.from_bytes(d[:-1],'big')^int.from_bytes(d[1:],'big')).to_bytes(len(d)-1,'big')
    for n,p in pats.items():
        q=delta(p,1); o=dx.find(q)
        while o>=0:
            print(os.path.basename(f)[:60],n,hex(o),'xor',hex(d[o]^p[0]), d[o:o+len(p)].hex()); o=dx.find(q,o+1)
print('files',len(sys.argv)-1)
