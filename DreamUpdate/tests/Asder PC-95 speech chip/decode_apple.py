# The unknown speech chip of the Asder / LittleCom PC-95, decoded from the wires.
#   python decode_apple.py <sound_apple.logicdata> <folder for the results>        (needs numpy and scipy)
# The first run saves the words of the capture. Then "AppTests asder" plays them with the chip of the app (AsderApu.cs),
# and the second run compares both, and this one, with the real chip.
# 1) reads the capture of krzysiobal (Saleae Logic, 24 MHz), 2) takes the words that the game sends, 3) decodes them into sound,
# and 4) compares it with the real output of the chip, that is in the same capture (2 wires of PWM).
import re,struct,sys,wave,os,numpy as np
from scipy.signal import lfilter
HZ=24e6; b=open(sys.argv[1],'rb').read(); out=sys.argv[2]; os.makedirs(out,exist_ok=True)

# ---- 1. The capture. Each wire has 3 lists of times (8, 16 and 32 bits) and an index that says which one is next.
def blocks():
    o=[]
    for m in re.finditer(rb'(\x02..\x00)\1(\x02..)|(\x03...\x00)\3(\x03...)|(\x01.\x00)\5(\x01.)',b,re.S):
        g=m.group(1) or m.group(3) or m.group(5); h=m.group(2) or m.group(4) or m.group(6)
        if g[:-1]==h: o.append((m.end(),int.from_bytes(h[1:],'little')))
    return o
def follow(arrays,idx):
    A={1:arrays[0]+(1,),2:arrays[1]+(2,),3:arrays[2]+(4,)}; ev=[]
    for i,(t,p,_,d) in enumerate(idx):
        (o,cnt,sz)=A[d]; hi=1<<(8*sz-1); end=idx[i+1][0] if i+1<len(idx) else None
        while p<cnt and (end is None or t<end): v=int.from_bytes(b[o+p*sz:o+(p+1)*sz],'little'); ev.append((t,1 if v&hi else 0,v&(hi-1))); t+=v&(hi-1); p+=1
    return ev
def index(o,n=None):
    r=[]
    while o+32<=len(b) and (n is None or len(r)<n):
        x=struct.unpack_from('<QQQQ',b,o)
        if not 1<=x[3]<=4 or (r and x[0]<=r[-1][0]): break
        r.append(x); o+=32
    return r
B=blocks(); wires=[]
for k,(o,n) in enumerate(B):
    if n>=2 and o+32*n<=len(b) and len(index(o,n))==n: wires.append(follow(B[k-3:k],index(o,n)))
data,clock,busy,pwmA=wires[:4]
last=B[-3:] if len(wires)<5 else None                       # The index of the 5th wire has no header of its own.
o=last[2][0]+last[2][1]*4; o=next(s for s in range(o,o+80) if len(index(s))>=40); pwmB=follow(last,index(o))

# ---- 2. The words : 18 clocks each, start bit, 16 bits, stop bit.
t=np.array([e[0] for e in data]); lv=[e[1] for e in data]; bits=[lv[np.searchsorted(t,e[0],side='right')-1] for e in clock if e[1]]
assert len(bits)%18==0; W=[bits[i:i+18] for i in range(0,len(bits),18)]; assert all(w[0]==0 and w[17]==0 for w in W); words=[int(''.join(map(str,w[1:17])),2) for w in W]
print('commands',' '.join('%04X'%w for w in words[:3])); words=words[3:]; print(len(words),'words =',len(words)//15,'frames of 15')
np.array(words,'<u2').tofile(os.path.join(out,'apple words.bin'))
rev=lambda v,n:int(format(v,'0%db'%n)[::-1],2); frames=[]
for i in range(0,len(words)-14,15):
    f=words[i:i+15]; assert [w&7 for w in f]==[0,4,2]+[6,1,5]*4  # The low 3 bits are the number of the register.
    x,y,z=rev(f[0]>>4&0x7ff,11),rev(f[1]>>4&0x7ff,11),rev(f[2]>>3&0xfff,12)
    mouth=[x&7,x>>3&15,x>>7&15,y&15,y>>4&15,y>>8&7,z&7,z>>3&7,z>>6&7,z>>9&7]
    frames.append((mouth,[(rev(f[3+3*j]>>7&255,8),rev(f[4+3*j]>>5&1023,10),rev(f[5+3*j]>>5&1023,10)) for j in range(4)]))

# ---- 3. The decoder. Mouth : the tables of the US standard FS-1016. Volumes : measured in this same word, 14 and 15 aren't used.
LSP=[[100,170,225,250,280,340,420,500],[210,235,265,295,325,360,400,440,480,520,560,610,670,740,810,880],[420,460,500,540,585,640,705,775,850,950,1050,1150,1250,1350,1450,1550],[620,660,720,795,880,970,1080,1170,1270,1370,1470,1570,1670,1770,1870,1970],[1000,1050,1130,1210,1285,1350,1430,1510,1590,1670,1750,1850,1950,2050,2150,2250],[1470,1570,1690,1830,2000,2200,2400,2600],[1800,1880,1960,2100,2300,2480,2700,2900],[2225,2400,2525,2650,2800,2950,3150,3350],[2760,2880,3000,3100,3200,3310,3430,3550],[3190,3270,3350,3420,3490,3590,3710,3830]]
PERIOD=.0753*np.arange(16)
PULSE=np.array([0,.28,.65,3.47,9.34,17.1,25.7,36.9,47.2,60.4,75.,90.8,107.2,139.9,171.,212.])
STEP=.28; up=lambda v:np.ceil(v-1e-9)                        # The chip works with integers and truncates, and its output is upside down.
def lpc(f):
    w=2*np.pi*f/8000; p=np.array([1.,1.]); q=np.array([1.,-1.])
    for i in range(0,10,2): p=np.convolve(p,[1,-2*np.cos(w[i]),1]); q=np.convolve(q,[1,-2*np.cos(w[i+1]),1])
    return ((p+q)/2)[:11]
def pair(n): # 435 pairs of places
    g=0
    while n>=29-g: n-=29-g; g+=1
    return g,g+1+n
K=np.arange(-4,4); FRAC=[np.sinc(K+f/3)*(.5+.5*np.cos(np.pi*(K+f/3)/4)) for f in range(3)]
ex=np.zeros(400+len(frames)*240); y=np.zeros(len(frames)*240); mem=np.zeros(10); old=np.array([.03,.05,.09,.13,.19,.23,.29,.33,.39,.44])*8000; n=400; third=0
for mouth,subs in frames:
    new=np.array([LSP[i][c] for i,c in enumerate(mouth)],float)
    for j,(d,a,g) in enumerate(subs):
        third=39+d if j%2==0 else third+d-16                 # Period in thirds of a sample : 13 + d / 3, or a step from the last one.
        m,f=divmod(third,3); i1,i2=pair(min(a&511,434)); sh=a>>9; c=np.zeros(60); c[2*i1+sh]+=1 if g>>9 else -1; c[2*i2+sh]+=1 if g>>8&1 else -1
        for k in range(60): ex[n+k]=ex[n+k-m] if f==0 else up(ex[n+k-m+K]*FRAC[f]).sum()
        for k in range(m,60): c[k]+=c[k-m]
        ex[n:n+60]=up(up(PERIOD[g&15]*ex[n:n+60])+PULSE[g>>4&15]/STEP*c)
        x=(j+1)/4; y[n-400:n-340],mem=lfilter([1],lpc((1-x)*old+x*new),ex[n:n+60]*STEP,zi=mem); n+=60
    old=new

# ---- 4. The real chip : 2 wires of PWM, 684.6 clocks of the analyzer per period, and 5 periods per sample.
P=684.6; ev=sorted([(t+d-P,-d) for t,l,d in pwmA if l==0]+[(t,d) for t,l,d in pwmB if l==0]); k=0; last=ev[0][0]; ks=[]
for t,d in ev:
    r=round((t-last)/P); k+=r; last=t if r else last; ks.append(k)
pwm=np.zeros(ks[-1]+1); np.add.at(pwm,ks,[d for t,d in ev]); fs=HZ*ks[-1]/(ev[-1][0]-ev[0][0]); print('PWM %.0f Hz, samples %.1f Hz'%(fs,fs/5))
# The filter between the samples and the PWM : 15 taps, measured with the samples and the filter as unknowns. Undone with least squares.
H=np.array([-.1024,-.1427,-.1305,.0219,.3429,.7601,1.1195,1.2623,1.1195,.7601,.3429,.0219,-.1305,-.1427,-.1024])
from scipy.sparse import csr_matrix; from scipy.sparse.linalg import lsqr
def undo(off):
    ns=len(pwm)//5+4; r,c,v=[],[],[]
    for i in range(len(pwm)):
        for t in range(3):
            q=(i+off)//5-t
            if 0<=q<ns: r.append(i); c.append(q); v.append(H[(i+off)%5+5*t])
    A=csr_matrix((v,(r,c)),(len(pwm),ns)); z=lsqr(A,pwm,damp=1e-3,iter_lim=60)[0]; return z,np.sqrt(np.mean((A@z-pwm)**2))
z,left,off=min(((*undo(o),o) for o in range(5)),key=lambda q:q[1]); print('undoing the filter of the output : %.2f ticks of 684.6 can\'t be explained'%left)
def score(name,y):
    best=None
    for lag in range(-4,12):
        r=z[max(lag,0):max(lag,0)+len(y)] if lag>=0 else np.r_[np.zeros(-lag),z][:len(y)]; r=np.r_[r,np.zeros(len(y)-len(r))]; d=(r@r)/((r-y)@(r-y))
        if best is None or d>best[0]: best=(d,r,lag)
    d,r,lag=best; seg=[10*np.log10((r[i:i+60]@r[i:i+60])/((r-y)[i:i+60]@(r-y)[i:i+60]+1e-9)) for i in range(0,len(y),60) if r[i:i+60]@r[i:i+60]>1500]
    print('%-34s correlation %.4f, SNR %.1f dB, %.1f dB per piece of 60 samples'%(name,r@y/np.sqrt((r@r)*(y@y)),10*np.log10(d),np.mean(seg))); return r
r=score('this decoder against the chip :',y)
app=os.path.join(out,'apple app.bin')
if os.path.exists(app):
    v=np.fromfile(app,'<f8'); score('the app against the chip :',v[:len(y)]); print('biggest difference between both : %.1e'%np.abs(v[:len(y)]-y).max())
    p=np.fromfile(os.path.join(out,'apple app pwm.bin'),'<f8'); best=max(range(-30,60),key=lambda q:np.dot(pwm[max(q,0):max(q,0)+30000],p[max(-q,0):max(-q,0)+30000])); a_,b_=pwm[max(best,0):][:30000],p[max(-best,0):][:30000]; n=min(len(a_),len(b_)); print('the PWM of the app against the wires, nothing undone : %.1f dB'%(10*np.log10((a_[:n]@a_[:n])/((a_[:n]-b_[:n])@(a_[:n]-b_[:n])))))
for name,v in (('apple, decoded from the bits',y),('apple, the real chip',r)):
    w=wave.open(os.path.join(out,name+'.wav'),'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(7011); w.writeframes(np.clip(v/np.abs(r).max()*29000,-32768,32767).astype('<i2').tobytes()); w.close()
