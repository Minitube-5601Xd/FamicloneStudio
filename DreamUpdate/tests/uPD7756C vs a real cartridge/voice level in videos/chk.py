import numpy as np
from spec import load
from PIL import Image, ImageDraw
sr=44100
W=Image.new('RGB',(1800,900),'white'); d=ImageDraw.Draw(W); row=0
def plot(x,t,L,lab):
    global row
    s=x[int(t*sr):int((t+L)*sr)]; m=max(np.abs(s).max(),1); y0=row*150+75; pts=[(i*1800/len(s),y0-float(v)/m*70) for i,v in enumerate(s)]; d.line(pts,fill=(0,60,160)); d.text((5,row*150+2),f'{lab} t={t} s, {L*1000:.0f} ms, max {m:.0f}',fill=(200,0,0)); row+=1
for f,spans in (('JQAy6_ZLE3c.wav',((1,28),(40,108),(125,129))),('TDbhu6-lrrQ.wav',((0,20),(20,60),(60,100)))):
    x=load(f)
    for a,b in spans:
        s=x[a*sr:b*sr]; k=len(s)//4410; e=s[:k*4410].reshape(k,4410); pp=e.max(1)-e.min(1); print(f,a,b,'p-p of 0.1 s pieces 5/50/90/99%',np.percentile(pp,[5,50,90,99]).round())
        # quietest non silent moment with a clean bass: the triangle alone
        N=8192; w=np.hanning(N); hz=sr/N; best=[]
        for o in range(0,len(s)-N,2205):
            P=np.abs(np.fft.rfft(s[o:o+N]*w))*4/N; i=int(50/hz)+int(P[int(50/hz):int(400/hz)].argmax()); T=np.sqrt((P**2).sum()); 
            tone=np.sqrt(sum((P[i*h-3:i*h+4]**2).sum() for h in (1,3,5,7))); best.append((float(tone/T),round(a+o/sr,2),round(i*hz),round(float(P[i-1:i+2].max())),round(float(P[2*i-1:2*i+2].max()/P[i]),3),round(float(P[3*i-2:3*i+3].max()/P[i]),3)))
        best.sort(reverse=True); print('   purest odd-harmonic tones',best[:5])
x=load('JQAy6_ZLE3c.wav'); plot(x,1.2,0.05,'AV Famicom music'); plot(x,10,0.05,'AV Famicom music'); plot(x,158.17,0.09,'AV Famicom voice'); plot(x,214.05,0.09,'AV Famicom voice')
x=load('TDbhu6-lrrQ.wav'); plot(x,238.05,0.09,'Twin voice'); plot(x,10,0.05,'Twin')
W.save('wave.png')
