# Small-signal response of the cartridge of Family Trainer 3 (schematic by Krzysiobal), by nodal analysis. No fitted numbers.
import numpy as np
def par(*r): return 1/sum(1/x for x in r)
def response(f,beta=200.,Vcc=5.0,load=None,full=False):
    s=2j*np.pi*f; k=1e3; n=1e-9
    # Bias, to get re of each transistor (2SC2603, beta 90 to 600 in its datasheet)
    Vb=2.5-0.0; Ie2=(Vb-0.65)/15e3; Ie3=(Vb-1.3)/15e3
    re2,re3=0.02585/Ie2,0.02585/Ie3
    # nodes: 0 a (R12/R11/C8), 1 b (base Q2), 2 e2, 3 c (base Q3), 4 e3, 5 d (R14/C7), 6 base Q4, 7 collector Q4
    Y=np.zeros((8,8),complex); I=np.zeros(8,complex)
    def g(a,b,y):
        for p,q in ((a,b),(b,a)):
            if p>=0:
                Y[p,p]+=y
                if q>=0: Y[p,q]-=y
    Rs=par(560,560) # what drives R12 when no pulse is on. It changes with the pulses, and it's small next to 15k
    I[0]+=1/(15*k+Rs); Y[0,0]+=1/(15*k+Rs)
    g(0,1,1/(15*k)); g(1,-1,s*1.5*n); g(0,2,s*6.8*n)
    def follower(b,e,re):
        rpi=(beta+1)*re; Y[b,b]+=1/rpi; Y[b,e]-=1/rpi; Y[e,e]+=1/re; Y[e,b]-=1/re
    follower(1,2,re2); g(2,-1,1/(15*k)); g(2,3,1/(15*k)); g(3,-1,s*3.3*n); follower(3,4,re3); g(4,-1,1/(15*k))
    g(4,5,s*100*n); g(5,6,1/(15*k)); g(6,7,1/(270*k))
    Ic=(Vcc-0.65)/(1.1e3+270e3/beta) if True else 0; gm=Ic/0.02585; g(6,-1,gm/beta); Y[7,6]+=gm
    g(7,-1,1/(1.1*k)); # R13, plus R7 (100 ohm) behind C11
    if load: g(7,-1,1/load)
    V=np.linalg.solve(Y,I); return V[7]
if __name__=='__main__':
    F=[20,50,100,200,300,500,1000,1500,2000,2500,3000,3300,4000,5000,6000,8000,10000,15000,20000]
    for beta in (100,200,400):
        H=np.array([response(f,beta,load=1200+470) for f in F]); print('beta',beta,'gain at 700 Hz %.2f'%abs(response(700,beta,load=1670)),' '.join('%d:%.1f'%(f,20*np.log10(abs(h)/abs(response(700,beta,load=1670)))) for f,h in zip(F,H)))
    B=[-10*np.log10(1+(f/3300)**6)-10*np.log10(1+(106/f)**2) for f in F]; print('Butterworth 3 poles at 3300 Hz + 1 pole at 106 Hz   ',' '.join('%d:%.1f'%(f,b) for f,b in zip(F,B)))
