# The 16 sounds of the UM5100's voice ROM, decoded without the app, in small steps of time (16 per bit) as the circuit would do it.
#   1) App tests : "AppTests um <ROM3.BIN>"     2) python reference.py <ROM3.BIN> "../App tests/out/um5100"      (needs numpy)
import sys,numpy as np
rom=np.fromfile(sys.argv[1],np.uint8); RATE=20276.; SUB=16; dt=1/RATE/SUB; TAU=1e3*1e-6; RC=47e3*2.2e-9; worst=0
for k in range(16):
    bits=np.unpackbits(rom[k*2048:k*2048+2048]); step=y1=y2=0.; out=np.zeros(len(bits)); app=np.fromfile('%s/sound %d.f64'%(sys.argv[2],k))
    for i in range(len(bits)):
        same=i>=3 and bits[i]==bits[i-1]==bits[i-2]==bits[i-3]
        # the app moves the step once per bit; the capacitor moves all the time. Here it's charged first, so both can be compared.
        step=1-(1-step)*np.exp(-1/RATE/TAU) if same else step*np.exp(-1/RATE/TAU)
        u=step if bits[i] else -step
        for _ in range(SUB):              # Heun, 2 RC filters in a row
            a1=(u-y1)/RC; b1=(y1-y2)/RC; p1=y1+dt*a1; p2=y2+dt*b1; a2=(u-p1)/RC; b2=(p1-p2)/RC; y1+=dt*(a1+a2)/2; y2+=dt*(b1+b2)/2
        out[i]=y2
    e=np.abs(out-app).max(); worst=max(worst,e); print('sound %2d : loudest %.3f, biggest difference with the app %.6f'%(k,np.abs(out).max(),e))
print('worst : %.6f of 1'%worst)
