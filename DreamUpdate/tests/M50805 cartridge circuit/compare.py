# The recording of the real cartridge against 3 models : the chip alone, the linear filter of the schematic, and the complete simulation.
#   python compare.py <folder with the .f32 of run.sh> <beta>
# "averages/avgN.npy" : phrase N, the pulses of the chip and the average of up to 60 appearances in the recording, both at 48 kHz.
import os, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import schematic
fs = 48000; K = [0, 1, 2, 3, 4, 6, 7]; A = [np.load(HERE + '/averages/avg%d.npy' % k) for k in K]; OUT, BETA = sys.argv[1:3]
def win(a, lo, hi): F = np.fft.rfft(a); f = np.fft.rfftfreq(len(a), 1 / fs); F[(f < lo) | (f > hi)] = 0; return np.fft.irfft(F, len(a))
def filt(q, H): n = len(q) + 4800; f = np.fft.rfftfreq(n, 1 / fs); return np.fft.irfft(np.fft.rfft(q, n) * H(f), n)[:len(q)]
def match(z, y, lo=60, hi=16000):
    z = win(z, lo, hi); y = win(y, lo, hi); N = 1 << int(np.ceil(np.log2(2 * len(y)))); c = np.fft.irfft(np.fft.rfft(y, N) * np.conj(np.fft.rfft(z, N)), N); c = np.concatenate([c[-40:], c[:41]]); return c.max() / np.sqrt((y @ y) * (z @ z)), c.max() / (z @ z)
g = np.concatenate([[1.], np.geomspace(20, 24000, 400)]); H = np.array([schematic.response(x, load=1670) for x in g]); H = -H / abs(schematic.response(800, load=1670))
def full(k, m): z = np.fromfile('%s/c%d_%s.f32' % (OUT, k, BETA), np.float32).astype(float); z = z[0] - z; X = np.fft.rfft(z); return np.fft.irfft(X[:m // 2 + 1], m) * m / len(z)
rows = (('the chip alone (1.4.1)', lambda k, q: q), ('linear filter of the schematic', lambda k, q: filt(q, lambda f: np.interp(f, g, H.real) + 1j * np.interp(f, g, H.imag))), ('complete simulation, beta ' + BETA, lambda k, q: full(k, len(q))))
print('phrases', K)
for name, model in rows: r = [match(model(k, a[0]), a[1]) for k, a in zip(K, A)]; print('%-32s mean %.4f ' % (name, np.mean([x[0] for x in r])), ' '.join('%.3f' % x[0] for x in r))
print('level of the recording for each volt at Q4 (the triangle of the console is 0.100) :', ' '.join('%.3f' % x[1] for x in r))
