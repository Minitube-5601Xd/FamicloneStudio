# exact speed : pairs of peaks f and R-f. Finds the R that best pairs the peaks above R/2 with those below, with zero-padded peaks
import sys,numpy as np,wave
def peaks(x,fs,n):
    h=np.hanning(len(x)); X=np.abs(np.fft.rfft(x*h,n*2)); L=20*np.log10(X+1e-9); f=[];df=fs/(2*n)
    k=np.flatnonzero((L[1:-1]>L[:-2])&(L[1:-1]>=L[2:]))+1; w=201; med=np.convolve(L,np.ones(w)/w,'same'); k=k[L[k]>med[k]+14]
    for i in k: a,b,c=L[i-1:i+2]; f.append((i+.5*(a-c)/(a-2*b+c))*df)
    return np.array(f)
def run(p,R0,times,dur=1.0,span=25):
    w=wave.open(p); fs=w.getframerate(); H=np.zeros(int(2*span/.25)+1); tot=0
    for t in times:
        w.setpos(int(t*fs)); x=np.frombuffer(w.readframes(int(dur*fs)),'<i2').astype(float); 
        for o in (0,int(dur*fs/2)):
            f=peaks(x[o:o+int(dur*fs/2)] if False else x,fs,1<<17); lo=f[(f>200)&(f<R0*.47)]; hi=f[(f>R0*.53)&(f<R0-200)]; s=(lo[:,None]+hi[None,:]).ravel(); s=s[np.abs(s-R0)<span]; j=((s-R0+span)/.25).round().astype(int); np.add.at(H,j,1); tot+=len(s); break
    K=np.exp(-.5*(np.arange(-12,13)*.25/.8)**2); G=np.convolve(H,K,'same'); i=G.argmax(); e=G.mean(); print(p.split('/')[-1],'near %.0f : %.2f Hz, height %.1f against a mean of %.1f (sd %.1f)'%(R0,R0-span+i*.25,G[i],e,G.std()))
P='../wav/vSZn7h4YsICY.wav'
run(P,7918,[370,507,509,683,684,820,1175,1176,1180,1261,1262,1263,1286,1289,1307,1345,1392,1427,1428,1430,1431,1432,1635,1636,1750])
run(P,13858,range(1124,1153)); run(P,6024,[374,773,1310,1311]); run(P,6034,[1713,1714,1715,1718]); run(P,6216,[943,965,982,1002,1036,1037,1038,1061,1315,1316,1319,1320,1338])
run('../wav/v_nrKeajc8gw.wav',13972,range(155,195)); run('../wav/vVine10.wav',13856,range(200,240)); run('../wav/vVine10.wav',7918,range(0,400,2))
run('../wav/v6i2-HPZqOoM.wav',16727,range(20,200,4))
