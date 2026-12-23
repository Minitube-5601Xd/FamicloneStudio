# Checks the $5011 writes logged by nesemu against the samples of the song : compare.py <folder> <name> [...]
import sys,os,numpy as np
NT=[428,380,340,320,286,254,226,214,190,160,142,128,106,84,72,54]; PA=[398,354,316,298,276,236,210,198,176,148,132,118,98,78,66,50]
dt=np.dtype([('c','<i8'),('a','<u2'),('v','u1'),('z','u1')])
OFFS=sorted(range(-250,251),key=abs)
def check(d,name,kind,verbose=False):
    reg=0x4011 if name.startswith('dmc') else 0x5011 # 7-bit PCM of the 2A03, or MMC5 PCM.
    pal='_pal' in name; per=PA if pal else NT; fc=33247.5 if pal else 29780.5; clk=1662607.0 if pal else 1789772.727
    ev=[l.split() for l in open(f'{d}/{name}.txt')][1:]
    lg=np.fromfile(f'{d}/{name}{kind}.log',dt); fr=lg['c'][lg['a']==0]; w=lg[lg['a']==reg]
    dat={}
    plays=[]
    for i,e in enumerate(ev):
        if e[0]=='play': plays.append((int(e[1]),e[2],int(e[3]),int(e[4]),int(ev[i+1][1]),int(e[5]) if len(e)>5 else None))
        if e[0]=='play' and e[2] not in dat: dat[e[2]]=np.fromfile(f'{d}/{name}_{e[2]}.raw','u1')
    # Frame 0 of the song : the first sample of the song goes out in it.
    c=w['c']; v=w['v']; rest=np.where(c>fr[2])[0]
    if kind=='.nes':
        c0=c[rest[0]] if len(rest) else 0
        if '--late' in sys.argv or name.startswith('busy'): # The song was picked with the pad : first write after the last long silence.
            s0=dat[plays[0][1]][:60]; k=[i for i in rest if len(v)>i+60 and np.array_equal(v[i:i+60],s0)]; c0=c[k[0]]
        f0=np.searchsorted(fr,c0)-2-plays[0][0]
    else: f0=0
    T=lambda f: fr[f0]+(f+1)*fc # The samples start in the frame after the one that reads the note.
    bad=0; tot=0; errs=[]; lat=[]; cov=[]; spac=[]; rng=[]
    for f,s,r,loop,end,delta in plays:
        p=per[r]; x=dat[s]; a,b=np.searchsorted(c,[T(f)-fc*(.2 if delta is None else .45),T(end)-fc*.05]); 
        cc=c[a:b]; vv=v[a:b].astype(int)
        if delta is not None:
            if vv[0]!=max(1,delta*2): bad+=1; print('   wrong delta counter',vv[0],delta)
            cc=cc[1:]; vv=vv[1:]
        if len(cc)==0: print('   no writes for',s); bad+=1; continue
        # Runs of consecutive samples.
        gap=np.diff(cc); cut=np.where(gap>p*1.6+12)[0]+1; st=np.r_[0,cut]; en=np.r_[cut,len(cc)]
        nper=len(x); N=(end-f)*fc/p; X=np.tile(x,int(np.ceil((N+400)/nper))+1) if loop else x
        t0=cc[0]; cover=0; er=[]
        for i,j in zip(st,en):
            e=int(round((cc[i]-t0)/p)); seg=vv[i:j]; best=None
            for o in OFFS:
                k=e+o
                if k<0 or k+len(seg)>len(X): continue
                m=int(np.count_nonzero(X[k:k+len(seg)]!=seg))
                if best is None or m<best[0]: best=(m,k)
                if m==0: break
            if best is None: bad+=len(seg); tot+=len(seg); continue
            bad+=best[0]; tot+=len(seg); er.append((cc[i]-t0-best[1]*p)/clk*1e6); 
            if j-i>1: spac.append(np.diff(cc[i:j])-p)
            cover+=(j-i)*p
        dur=min(T(end)-t0,(nper*p) if not loop else 1e18); cov.append(cover/dur); lat.append((t0-T(f))/clk*1e6); errs+=er
        if verbose: print(f'     {s} rate {r:2d} : runs {len(st):4d}, starts {lat[-1]:6.0f} us after the frame, timing error {min(er):+7.1f}..{max(er):+7.1f} us, playing {100*cov[-1]:.1f}% of the time')
    sp=np.concatenate(spac); errs=np.array(errs)
    print(f'  {name+kind:24s} {len(plays):2d} notes {tot:7d} samples, {bad} wrong; spacing error {sp.min():+d}..{sp.max():+d} cycles (exact {100*np.mean(sp==0):.2f}%); run timing rms {np.sqrt(np.mean((errs-errs.mean())**2)):5.1f} us, worst {np.abs(errs-np.median(errs)).max():6.1f} us; playing {100*np.mean(cov):.1f}% of the time; first sample {min(lat):.0f}..{max(lat):.0f} us')
    return bad
if __name__=='__main__':
    d=sys.argv[1]; vb='-v' in sys.argv
    for n in [a for a in sys.argv[2:] if a[0]!='-']:
        for k in ('.nsf','_dual.nsf','.nes'):
            if os.path.exists(f'{d}/{n}{k}.log'): check(d,n,k,vb)
