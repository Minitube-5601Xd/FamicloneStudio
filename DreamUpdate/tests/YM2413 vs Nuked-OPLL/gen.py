import random,os
# every test: list of (sample,reg,val), length
T={}
FS=3579545/72
def fn(f):
    b=0
    n=f*(1<<18)/FS
    while n>=512: n/=2;b+=1
    return int(round(n)),b
def note(L,t,ch,f,inst,vol,dur,sus=0):
    n,b=fn(f); L+= [(t,0x30+ch,inst<<4|vol),(t,0x10+ch,n&255),(t,0x20+ch,sus<<5|0x10|b<<1|n>>8),(t+dur,0x20+ch,sus<<5|b<<1|n>>8)]
for i in range(1,16):
    L=[];note(L,2000,0,440,i,0,25000);note(L,40000,0,1318.5,i,4,12000,1);note(L,62000,0,98,i,2,14000); T['inst%02d'%i]=(L,85000)
base=[(500,0x0e,0x20),(500,0x16,0x20),(500,0x17,0x50),(500,0x18,0xC0),(500,0x26,0x05),(500,0x27,0x05),(500,0x28,0x01)]
for nm,bit,vr,vv in(('bd',16,0x36,0),('sd',8,0x37,0),('tom',4,0x38,0),('cym',2,0x38,0),('hh',1,0x37,0)):
    L=base+[(600,vr,vv)]
    for k in range(4): L+=[(2000+k*12000,0x0e,0x20|bit),(2000+k*12000+6000,0x0e,0x20)]
    T['drum_'+nm]=(L,52000)
L=list(base)+[(600,0x36,0),(600,0x37,0x22),(600,0x38,0x33)]
pat=[17,1,9,1,17,3,8,5]
for k in range(24): L+=[(2000+k*4500,0x0e,0x20|pat[k%8]),(2000+k*4500+2200,0x0e,0x20)]
for k in range(12): note(L,2000+k*9000,k%6,220*2**(((0,3,7,12,10,7,5,3,2,0,-2,-5)[k])/12),(3,14,9,7,12,1)[k%6],2,8000)
T['song']=(L,115000)
for s in range(6):
    r=random.Random(s);L=[]
    p=[r.randrange(256) for _ in range(8)]
    L+=[(300,i,p[i]) for i in range(8)]
    for k in range(10): note(L,2000+k*9000,k%3,r.uniform(60,2000),0,r.randrange(8),6000,r.randrange(2))
    T['custom%d'%s]=(L,95000)
for n,(L,l) in T.items():
    L=sorted(L,key=lambda x:x[0]); open(n+'.txt','w').write(''.join('%d %d %d\n'%x for x in L)); open(n+'.len','w').write(str(l))
for s in range(12):
    r=random.Random(100+s);L=[];t=100
    for k in range(3000):
        t+=r.choice((0,0,1,3,20,60)); reg=r.choice(list(range(8))+[0x0e]*4+list(range(0x10,0x19))*2+list(range(0x20,0x29))*3+list(range(0x30,0x39))*2+([0x0f] if s>8 else []))
        L.append((t,reg,r.randrange(256)))
    open('rand%02d.txt'%s,'w').write(''.join('%d %d %d\n'%x for x in L)); open('rand%02d.len'%s,'w').write(str(t+3000))
