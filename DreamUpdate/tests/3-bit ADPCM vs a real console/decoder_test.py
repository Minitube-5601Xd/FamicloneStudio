# Independent test of the decoder: with the right rules, the sounds of the game end at exactly 0. Changes one rule at a time and counts how many still do.
# python -I decoder_test.py samples.npz part parts
import sys,numpy as np
S=[5,8,8,10,12,13,16,18,21,26,29,34,40,45,52,61,69,82,93,109,125]
IDX=[-1,-1,2,4]
z=np.load(sys.argv[1]); part,parts=int(sys.argv[2]),int(sys.argv[3])
snd=[z[f's{k}'] for k in range(41)]
snd=[s for s in snd]
def ends(T,idx=IDX,hi=127,lo=-128):
    n=0
    for c in snd:
        v=0;i=0;last=len(T)-1
        for x in c[:-100].tolist():
            m=x&3; d=T[i][m]; v= v-d if x&4 else v+d
            if v>hi: v=hi
            elif v<lo: v=lo
            i+=idx[m]
            if i<0: i=0
            elif i>last: i=last
        ok=True
        for x in c[-100:].tolist():
            m=x&3; d=T[i][m]; v= v-d if x&4 else v+d
            i+=idx[m]; i=0 if i<0 else last if i>last else i
            if v!=0: ok=False;break
        n+=ok
    return n
T0=[[(2*m+1)*s//8 for m in range(4)] for s in S]
jobs=[('the rules as they are',T0,{})]
jobs+=[('limits -127..127',T0,dict(lo=-127)),('limits -128..128',T0,dict(hi=128)),('limits -126..126',T0,dict(hi=126,lo=-126)),('no limits',T0,dict(hi=1<<30,lo=-(1<<30)))]
jobs+=[('steps down 1, down 1, up 2, up 3',T0,dict(idx=[-1,-1,2,3])),('steps down 1, down 1, up 1, up 4',T0,dict(idx=[-1,-1,1,4])),('steps down 1, same, up 2, up 4',T0,dict(idx=[-1,0,2,4]))]
jobs+=[('table without rounding down',[[(2*m+1)*s/8 for m in range(4)] for s in S],{}),('table rounded to the nearest',[[int((2*m+1)*s/8+.5) for m in range(4)] for s in S],{}),
       ('table with shifts like OKI: s/8 + s/2 + s/4',[[(s>>3)+((s>>2) if m&1 else 0)+((s>>1) if m&2 else 0) for m in range(4)] for s in S],{})]
for i in range(21):
    for m in range(4):
        for d in (-1,1):
            T=[r[:] for r in T0]; T[i][m]+=d; jobs.append((f'step {i:2d}, size {m}: {T0[i][m]} -> {T[i][m]}',T,{}))
for k,(n,T,kw) in enumerate(jobs):
    if k%parts==part: print(f'{k:3d} {ends(T,**kw):3d} of {len(snd)}  {n}',flush=True)
