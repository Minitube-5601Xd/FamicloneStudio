# Reads a recording of "famiclone-sound-test.nes" and says how the console sounds next to a normal NES. Needs Python, numpy and ffmpeg.
#   python check.py recording.wav            compares it with reference.tsv
#   python check.py recording.wav --save     makes a new reference.tsv (the one here is Mesen 2, NTSC)
import sys, os, subprocess, numpy as np
here = os.path.dirname(os.path.abspath(__file__)); R = 48000
x = np.frombuffer(subprocess.run(['ffmpeg', '-v', 'error', '-i', sys.argv[1], '-f', 's16le', '-ac', '1', '-ar', str(R), '-'], capture_output=True, check=True).stdout, '<i2').astype(float)
steps = [l.rstrip('\n').split('\t') for l in open(os.path.join(here, 'steps.tsv'))][1:]; steps = [(int(a), int(b), k, n) for a, b, k, n in steps]
db = lambda v: 20*np.log10(max(v, 1e-9))
def tone(s, f): h = np.hanning(len(s)); return 2*abs(np.sum(s*h*np.exp(-2j*np.pi*f*np.arange(len(s))/R)))/np.sum(h)
def pitch(s, f):  # Exact pitch, near f.
    n = 1 << 18; m = np.abs(np.fft.rfft(s*np.hanning(len(s)), n)); a, b = int(f*.93*n/R), int(f*1.07*n/R); k = a + int(np.argmax(m[a:b])); l, c, r = np.log(m[k-1:k+2] + 1e-9); return (k + .5*(l - r)/(l - 2*c + r))*R/n
# ---- Where it starts : 3 beeps, and 2 more at the end. It also gives the speed of the console.
sync = [(f, n) for f, n, k, _ in steps if k == 'sync']; best = (0,); H = 240
for name, fps, cpu in (('NTSC', 60.0988, 1789773), ('PAL', 50.007, 1662607), ('Dendy', 50.007, 1773448)):
    f = cpu/16/112; t = np.arange(len(x))/R; y = x*np.exp(-2j*np.pi*f*t); c = np.concatenate([[0], np.cumsum(y)]); W = 1440; e = np.abs(c[W::H] - c[:-W:H])/W; full = np.array([np.sqrt(np.mean(x[i*H:i*H + W]**2)) for i in range(len(e))]) + 1
    e = np.log(e + 1) * (e/full > .5); tpl = [(int((a + .5*n)/fps*R/H), int((a + n + 7)/fps*R/H)) for a, n in sync]
    for i in range(len(e) - tpl[-1][1]):
        s = sum(e[i + a] - e[i + b] for a, b in tpl)
        if s > best[0]: best = (s, i, name, fps, cpu)
if best[0] < 8: sys.exit("I can't find the beeps of the start and the end. Is the whole test in the recording?")
_, i0, region, fps, cpu = best; f = cpu/16/112
def edge(t0):  # The start of a beep, in samples.
    a = int(t0 - .04*R); s = x[a:a + int(.24*R)]; w = 96; e = np.array([np.sqrt(np.mean((s[k:k + w] - s[k:k + w].mean())**2)) for k in range(0, len(s) - w, 8)]); return a + 8*int(np.argmax(e > .5*e.max()))
E = [edge(i0*H + a/fps*R) for a, n in sync]; k, start = np.polyfit([a for a, n in sync], E, 1); fps = R/k
at = lambda a, b: x[int(start + a*k):int(start + b*k)]
print(f'{region} console, {fps:.3f} frames per second. The test starts at {start/R:.2f} s.')
# ---- Measure every sound.
rms = lambda s: np.std(s)
A4 = cpu/4064; quiet = np.median([rms(at(a + n + 6, a + n + 12)) for a, n, _, _ in steps]); ref = rms(at(*[(a + 4, a + n - 2) for a, n, _, s in steps if s == 'SQUARE 2 DUTY 50'][0])); M = {}
for a, n, kind, name in steps:
    s = at(a + 3, a + n - 1)
    if kind == 'sync': continue
    even = db(tone(s, 2*A4)/max(tone(s, A4), 1e-9)) if 'DUTY' in name else 0
    M[name] = (db(rms(s)/ref), pitch(s, A4) if name in ('SQUARE 2 DUTY 50', 'TRIANGLE') else 0, even)
floor = db(quiet/ref); reff = os.path.join(here, 'reference.tsv')
print(f'Tuning : {1200*np.log2(M["SQUARE 2 DUTY 50"][1]/A4):+.1f} cents. Background noise : {floor:.0f} dB under a square.')
if '--save' in sys.argv: open(reff, 'w', newline='\n').write('name\tdB\teven\n' + '\n'.join(f'{n}\t{max(v[0], -60):.2f}\t{max(v[2], -60):.1f}' for n, v in M.items()) + '\n')
ref = {l.split('\t')[0]: tuple(map(float, l.split('\t')[1:])) for l in open(reff).read().split('\n')[1:] if l}
# ---- What it means.
d25, d50 = M['SQUARE 1 DUTY 25'][2], M['SQUARE 1 DUTY 50'][2]
print('Duty cycles : ' + ('in the normal order' if d25 > d50 + 6 else '25% and 50% are SWAPPED, like in many famiclones' if d50 > d25 + 6 else 'not clear'))
def rough(name, turns): a, n = [(a, n) for a, n, _, s in steps if s == name][0]; s = at(a + 3, a + n - 1); f = pitch(s, turns); return db(np.sqrt(max(np.mean((s - s.mean())**2)*2 - tone(s, f)**2, 1e-9))/max(tone(s, f), 1e-9))
r = rough('DPCM RATE 0', cpu/(428 if region == 'NTSC' else 398)/24); print(f'DPCM : ' + ('reads the bits in the normal order' if r < -10 else 'reads the bits BACKWARDS, like the UM6561') + f' (the rest is {r:.0f} dB next to the tone)')
lv = [8*i for i in range(1, 16)] + [127]; got = np.array([M[f'PCM LEVEL {v}'][0] for v in lv]); got -= got[-1]
dac = lambda v: 159.79/(1/(v/22638 + 7.5/8227) + 100)  # With the triangle in the middle.
nes = np.array([db((dac(v) - dac(0))/(dac(127) - dac(0))) for v in lv]); lin = np.array([db(v/127) for v in lv]); en, el = np.abs(got - nes)[1:].mean(), np.abs(got - lin)[1:].mean()
print(f'7-bit DAC : {"curved, like the NES" if en < el else "LINEAR, not like the NES"} (average error {en:.2f} dB as a NES, {el:.2f} dB as a line)')
m = [M[f'TRIANGLE WITH PCM {v}'][0] - M['TRIANGLE WITH PCM 0'][0] for v in (64, 127)]; print(f'Triangle with the PCM at 64 and 127 : {m[0]:.1f} and {m[1]:.1f} dB (a NES : {ref["TRIANGLE WITH PCM 64"][0] - ref["TRIANGLE WITH PCM 0"][0]:.1f} and {ref["TRIANGLE WITH PCM 127"][0] - ref["TRIANGLE WITH PCM 0"][0]:.1f}, no change if it mixes in a straight line)')
vt = [M[n][0] for n in M if n.startswith('VT ') and n != 'VT AND NES SQUARES']; print('Second sound chip of the VT02 and its family : ' + (f'YES, up to {max(vt):.1f} dB next to a square' if max(vt) > max(-30, floor + 8) else 'no'))
print('\nEvery sound, dB next to "SQUARE 2 DUTY 50" :\n' + f'{"":24s}{"this one":>9s}{"a NES":>9s}'); n = 0
for name, (v, _, _) in M.items():
    w = ref[name][0]; bad = abs(v - w) > 1.5 and max(v, w) > max(floor + 6, -45); n += bad; print(f'{name:24s}{v:9.1f}{w:9.1f}' + (f'   {v - w:+.1f}' if bad else ''))
print(f'\n{n} of {len(M)} sounds are more than 1.5 dB away from a NES.')
