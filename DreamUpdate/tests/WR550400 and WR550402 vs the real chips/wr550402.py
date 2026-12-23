# Reads the capture of the pins of a WR550402 (audiochip-analyze.rar, krzysiobal, NESdev 2018) and lines up its codes with the recording.
# Unpack the .rar with 7-Zip in a new folder, then:   python wr550402.py <that folder>
import sys,os,wave,numpy as np
d=sys.argv[1]; raw=np.fromfile(os.path.join(d,'WR550402.bin'),dtype=np.uint8); CAP=1e7        # 10 MHz, 1 bit per pin
ch=np.flatnonzero(np.diff(raw))+1; val=raw[ch].astype(int); first=int(raw[0]); del raw
PIN={16:0,14:1,13:2,12:3,11:4,10:5}
def edges(pin):
    b=(np.concatenate([[first],val])>>PIN[pin])&1; e=np.flatnonzero(np.diff(b)); return ch[e],b[e+1]
def at(pin,x):
    i=np.searchsorted(ch,x,side='right')-1; return (np.where(i>=0,val[np.maximum(i,0)],first)>>PIN[pin])&1
def runs():                                # pin 10 = address clock, pin 11 = data clock, pin 12 = address and data
    t,l=edges(10); A=t[l==1]; t,l=edges(11); D=t[l==1]
    ev=sorted([(int(x),0) for x in A]+[(int(x),1) for x in D]); out=[]; last=None
    for x,k in ev:
        if not out or out[-1][0]!=k or x-last>3000: out.append((k,[]))
        out[-1][1].append(x); last=x
    return [(k,np.array(x)) for k,x in out]
R=runs(); blocks=[]
for i,(k,x) in enumerate(R):
    if k==0: adr=int(''.join(map(str,at(12,x+78))),2); continue
    b=at(12,x+156)
    if len(x)==40:
        n=int(''.join(map(str,b[:20][::-1])),2); print(f'entry at {adr:05X}: flags {n&15:X}, bits {(n>>4)+1 if n else 0}, start {int("".join(map(str,b[20:][::-1])),2):05X}')
    elif len(x)>40:
        q=b[:len(b)//4*4].reshape(-1,4)@np.array([1,2,4,8]); blocks.append((adr,x[::4][:len(q)]/CAP,q)); t=blocks[-1][1]
        print(f'  data  {adr:05X}: {len(q)} codes, {(len(q)-1)/(t[-1]-t[0]):.1f} per second, count of each code {np.bincount(q,minlength=16).tolist()}')
def ima(q):
    S=[7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767]
    i=0;o=[]
    for x in q:
        m=int(x)&7; o.append((2*m+1)*S[i]/8*(-1 if x&8 else 1)); i=min(88,max(0,i+[-1,-1,-1,-1,2,4,6,8][m]))
    return np.array(o)
w=wave.open(os.path.join(d,'WR550402.wav')); a=np.frombuffer(w.readframes(1<<30),dtype='<i2').astype(float); fs=w.getframerate()
C=np.concatenate([[0],np.cumsum(a)]); WAVRATE=4802.6; CAPRATE=4013.3   # the recording was made with a faster clock than the capture
def levels(start,n):                       # average of the recording during each code
    e=start+np.arange(n+1)*fs/WAVRATE; return np.diff(np.interp(e,np.arange(len(C)),C))*WAVRATE/fs
starts=[];i=fs
while i<len(a):
    if a[i]>1500 and np.abs(a[i-3000:i-300]).max()<1200: starts.append(i/fs); i+=int(.12*fs)
    i+=1
ramps=[t[0] for adr,t,q in blocks if adr==0x708]
print('\nThe jumps of the recording against the ones of an IMA decoder (1 = the same):')
for k,(s,t0) in enumerate(zip(starts,ramps)):
    for adr,t,q in blocks:
        if t[0]<t0 or (k+1<len(ramps) and t[0]>=ramps[k+1]) or len(q)<500 or adr==0xF0000: continue
        r=ima(q[:500]); best=(0,0)
        for ph in np.arange(0,1,1/12):
            y=np.diff(levels((s+(t[0]-t0)*CAPRATE/WAVRATE)*fs+(ph-60)*fs/WAVRATE,621))
            for sh in range(120):
                z=y[sh:sh+500]; c=(r*z).sum()/np.sqrt((r*r).sum()*(z*z).sum())
                if c>best[0]: best=(c,sh+ph-60)
        print(f'  sound {adr:05X}: {best[0]:.3f} at {best[1]:+.2f} codes')
