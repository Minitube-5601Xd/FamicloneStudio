# A DAC that holds each value leaves a mirror image of every tone f at fs - f, exactly f / (fs - f) times as loud.
# What is missing from that is the filter of the console (and of the capture).   python -I images.py file.wav rate
import sys,wave,numpy as np
w=wave.open(sys.argv[1]); fs=w.getframerate(); x=np.frombuffer(w.readframes(w.getnframes()),np.int16).astype(np.float64)/32768; R0=float(sys.argv[2])
n=16384; W=np.blackman(n); f=np.fft.rfftfreq(n,1/fs); df=f[1]; out=[]; rates=[]
def top(X,g,r=2):
    j=int(round(g/df)); a=j-r; k=a+int(X[a:j+r+1].argmax())
    if k in(a,j+r): return None
    y0,y1,y2=np.log(X[k-1:k+2]+1e-12); return (k+(y0-y2)/(2*(y0-2*y1+y2)))*df,X[k]
for i in range(0,min(len(x),fs*600)-n,n):
    s=x[i:i+n]
    if s.std()<3e-3: continue
    X=np.abs(np.fft.rfft(s*W)); L=np.median(X[int(300/df):int(R0/2/df)]); p=[k for k in range(int(500/df),int(R0*.47/df)) if X[k]==X[k-3:k+4].max() and X[k]>12*L]
    for k in p:
        a=top(X,k*df); 
        if a is None: continue
        b=top(X,R0-a[0]); fl=np.median(X[int((R0-a[0])/df)-25:int((R0-a[0])/df)+25])
        if b is None or b[1]<3*fl: continue
        if abs(a[0]+b[0]-R0)<2: rates.append(a[0]+b[0]); out.append((b[0],20*np.log10(b[1]/a[1]*(R0-a[0])/a[0])))
o=np.array(out); print(sys.argv[1][-18:],len(o),'pairs, rate %.1f Hz'%np.median(rates))
for a in np.arange(5500,R0,500):
    q=o[(o[:,0]>=a)&(o[:,0]<a+500)]
    if len(q)>30: print('   %5d Hz : %+.1f dB (%d)'%(a+250,np.median(q[:,1]),len(q)))
