import sys,wave,numpy as np
rom=open(sys.argv[1],'rb').read(); S=[13.92,13.0,10.72,8.85,6.72,5.52,4.52,3.76,2.91,2.4,2.0,1.6,1.23,1.0,0.85,0.72]
T=[[int(abs((c if c<8 else c-16)*s)+.5)*(1 if c<8 else -1) for c in range(16)] for s in S]; y1=y2=0; o=[]
for b in range(4050):
    a=0x7E0000+b*25; h=rom[a]; m=h>>4&3; ch=-(h>>6&1)+2*(h>>7&1); R=(T[h&15],T[(h+ch)&15])
    for i in range(48):
        y=R[i>=24][rom[a+1+(i>>1)]>>(4 if i&1 else 0)&15]
        y+= y1 if m==1 else 2*y1-y2 if m==2 else y1-(y2>>1) if m==3 else 0
        y=(y+128)%256-128; y2=y1; y1=y; o.append(y)
o=np.array(o,float)
def feat(x,fs,hop=.02,n=.064):
    N=int(n*fs); H=hop*fs; f=np.fft.rfftfreq(N,1/fs); e=np.geomspace(300,3600,29); I=[(f>=e[k])&(f<e[k+1]) for k in range(28)]; w=np.hanning(N); out=[]
    for k in range(int((len(x)-N)/H)): P=np.abs(np.fft.rfft(x[int(k*H):int(k*H)+N]*w))**2; out.append([np.log(P[i].mean()+1e-9) if i.any() else 0 for i in I])
    F=np.array(out); F=F-F.mean(0); return F
for v in sys.argv[2:]:
    w=wave.open(v); fs=w.getframerate(); x=np.frombuffer(w.readframes(min(w.getnframes(),fs*300)),np.int16).astype(float); V=feat(x,fs); V=(V-V.mean(1,keepdims=True)); res=[]
    for r in (8002,11003*.9932,11003,13983,16004):
        D=feat(o,r); D=D-D.mean(1,keepdims=True); L=100   # pieces of 2 s
        for s in range(0,len(D)-L,25):
            q=D[s:s+L]; q=q/np.sqrt((q*q).sum()); n=1<<int(np.ceil(np.log2(len(V)+L))); c=np.fft.irfft((np.fft.rfft(V,n,axis=0)*np.conj(np.fft.rfft(q,n,axis=0))).sum(1),n)[:len(V)-L]; e=np.concatenate([[0],np.cumsum((V*V).sum(1))]); z=c/np.sqrt(e[L:L+len(c)]-e[:len(c)]+1e-9); j=int(z.argmax()); res.append((round(float(z[j]),3),int(r),round(s*.02,1),round(j*.02,1)))
    res.sort(reverse=True); print(v,'best (match, rate, second of the dump, second of the video):',res[:6],'median',np.median([t[0] for t in res]))
