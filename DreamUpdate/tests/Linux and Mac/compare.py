# compare.py <WAVs of Windows> <other folders...> : how different each one sounds. The libraries come from other compilers, so a tiny rounding is normal.
import sys, os, wave, numpy as np
def load(p):
    with wave.open(p) as w: return np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float)
bad = 0
for d in sys.argv[2:]:
    for f in sorted(os.listdir(sys.argv[1])):
        a = load(os.path.join(sys.argv[1], f)); p = os.path.join(d, f)
        if not os.path.exists(p): print(f'{os.path.basename(d)} : {f} is missing'); bad += 1; continue
        b = load(p); n = min(len(a), len(b)); e = a[:n] - b[:n]; snr = 99 if not e.any() else 10*np.log10(np.mean(a[:n]**2)/np.mean(e**2)); ok = len(a) == len(b) and snr > 50; bad += not ok
        print(f'{os.path.basename(d):16s} {f:20s} {"ok " if ok else "BAD"} biggest difference {int(np.abs(e).max())} of 32768, the error is {snr:.0f} dB under the music' + ('' if len(a) == len(b) else f', and the lengths are {len(a)} and {len(b)}'))
sys.exit(bad > 0)
