# Which of the possible VT32 rates stand out in a recording (48 kHz mono WAV) ? The number after "=" is how far it is above its surroundings : 5 or more is real.
#   python -I test_rates.py file.wav [file.wav...]
import os; HERE=os.path.dirname(os.path.abspath(__file__))
import sys,os,numpy as np,importlib.util as u
s=u.spec_from_file_location('im',os.path.join(HERE,'find_rate.py')); im=u.module_from_spec(s); s.loader.exec_module(im)
C={'A 106':1789772.7/106,'A 107':1789772.7/107,'B 111':1789772.7/111,'B 112':1789772.7/112,'214':1789772.7/214,'215':1789772.7/215,'222':1789772.7/222,'223':1789772.7/223,'pal106':1773447.5/106,'pal107':1773447.5/107,'pal111':1773447.5/111,'pal112':1773447.5/112}
n=65536; fs=48000; df=fs/n; h=np.hanning(n); a,b=int(250/df),int(3000/df); m=b-a; M=2*n; k=np.ones(201)/201; ks=np.arange(int(7500/df),int(17600/df)); f=ks*df
for p in sys.argv[1:]:
    y,_=im.load(p); tot=np.zeros(len(ks)); nw=0
    for st in range(0,len(y)-n,60000):
        x=y[st:st+n]
        if x.std()<1e-3: continue
        L=np.log(np.abs(np.fft.rfft(x*h))+1e-7); L=np.maximum(L-np.convolve(L,k,'same'),0); L=np.concatenate([L,np.zeros(b+8)]); base=L[a:b]-L[a:b].mean(); nb=np.sqrt((base**2).sum())+1e-9
        F=np.fft.rfft(L,M); B=np.fft.rfft(base,M); q=np.fft.irfft(F*B,M)[ks-a]/nb; tot+=np.clip(q/(np.std(q)+1e-9),-4,12); nw+=1
    # local contrast: value against the +-60 Hz around it, tonal ridges are wide or repeat, a real DAC rate is a single line
    loc=np.array([ (tot[i]-np.median(tot[max(0,i-80):i+81]))/(1.4826*np.median(np.abs(tot[max(0,i-80):i+81]-np.median(tot[max(0,i-80):i+81])))+1e-9) for i in range(len(tot))])
    top=[]; 
    for i in np.argsort(-loc):
        if all(abs(i-t)>8 for t in top): top.append(i)
        if len(top)==5: break
    print('%-17s w%3d top:'%(os.path.basename(p),nw),['%.1f:%.0f'%(f[i],loc[i]) for i in top],'|',' '.join('%s=%.0f'%(nm,loc[np.abs(f/v-1)<2.2e-4].max()) for nm,v in C.items()),flush=True)
