import numpy as np
IMA=[7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767]
OKI=[int(16*1.1**i) for i in range(49)]
IX=[-1,-1,-1,-1,2,4,6,8]
def dl(S,m,trunc=True):
    return S//8+(S if m&4 else 0)+(S//2 if m&2 else 0)+(S//4 if m&1 else 0)
def decode(q,tab=OKI,ix=IX,v=0,i=0,lo=None,hi=None,no8=False):
    o=[];st=[];T=[[dl(s,m)-(s//8 if no8 else 0) for m in range(8)] for s in tab];n=len(tab)-1
    for x in q:
        x=int(x);m=x&7;d=T[i][m];v+=-d if x&8 else d
        if hi is not None and v>hi:v=hi
        if lo is not None and v<lo:v=lo
        i+=ix[m]; i=0 if i<0 else n if i>n else i
        o.append(v);st.append(i)
    return np.array(o),np.array(st)
