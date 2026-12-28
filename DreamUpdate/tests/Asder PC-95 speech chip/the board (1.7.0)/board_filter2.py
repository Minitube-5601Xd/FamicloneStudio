# Finds which words of the cartridge are in the recording, then fits the filter of the board (one low-pass and one high-pass) with all of them.
import sys, time; t0 = time.time(); exec(open(sys.argv[1]).read().split("print('recording")[0])
from scipy.fft import rfft, irfft, next_fast_len
N = next_fast_len(len(r) + 12000); R = rfft(r, N); cum = np.concatenate([[0], np.cumsum(r * r)]); S = 1.0110; found = []
words = {}
for i, (st, ln) in starts.items():
    x = W[int(st * 7011.5):int((st + ln) * 7011.5)]
    if len(x) < 1500 or not np.any(x): continue
    y = resample(x, int(round(len(x) * 8000 / 7011.5 * S))); y -= y.mean(); n = len(y); c = irfft(R * np.conj(rfft(y, N)), N)[:len(r) - n]; e = np.sqrt((cum[n:len(r)] - cum[:len(r) - n]) * np.sum(y * y)) + 1; q = c / e; k = int(np.argmax(q)); words[i] = y; found.append((float(q[k]), i, k))
found.sort(reverse=True); print([(i, round(v, 2), round(k / 8000, 2)) for v, i, k in found[:14]], f'{time.time() - t0:.0f} s')
use = [x for x in found if x[0] > 0.55]; Pyx = Pyy = Prr = 0
for v, i, k in use:
    y = words[i]; g = r[k:k + len(y)]; f, a = csd(y, g, 8000, nperseg=256, noverlap=192); Pyx = Pyx + a * len(y); Pyy = Pyy + welch(y, 8000, nperseg=256, noverlap=192)[1] * len(y); Prr = Prr + welch(g, 8000, nperseg=256, noverlap=192)[1] * len(y)
H = np.abs(Pyx) / Pyy; C = np.abs(Pyx) ** 2 / (Pyy * Prr); m = (f > 90) & (f < 3300) & (C > 0.3); fm = f[m]; w = C[m] / (1 - C[m] + 0.02); L = 20 * np.log10(H[m])
def model(lp, hp): return -10 * np.log10(1 + (fm / lp) ** 2) * (lp > 0) - 10 * np.log10(1 + (hp / fm) ** 2)
def fit(lps, hps):
    b = (1e9,)
    for lp in lps:
        for hp in hps:
            d = L - model(lp, hp); g = np.sum(w * d) / np.sum(w); e = np.sqrt(np.sum(w * (d - g) ** 2) / np.sum(w)); b = min(b, (e, lp, hp))
    return b
hps = np.geomspace(20, 4000, 80); print('words used', len(use), ', bins', len(fm), f'{fm[0]:.0f} to {fm[-1]:.0f} Hz')
for name, lps in (('both free', np.geomspace(500, 40000, 90)), ('low-pass 1751 Hz', [1751.0]), ('no low-pass', [1e9])): e, lp, hp = fit(lps, hps); print(f'  {name:18}: error {e:.2f} dB, low-pass {lp:.0f} Hz, high-pass {hp:.0f} Hz')
e0 = np.sqrt(np.sum(w * (L - np.sum(w * L) / np.sum(w)) ** 2) / np.sum(w)); print(f'  no filter at all  : error {e0:.2f} dB')
for q in range(0, len(fm), 3): print(f'  {fm[q]:5.0f} Hz {L[q] - np.interp(500, fm, L):6.1f} dB  coherence {C[m][q]:.2f}')
def flt(y, lp=1751.0, hp=1279.0):
    F = np.fft.rfftfreq(len(y), 1 / 8000); s = 1j * F; return np.fft.irfft(np.fft.rfft(y) / (1 + s / lp) * s / (s + hp), len(y))
print('  words, alike with the recording, bare chip / with the board :', [(i, round(v, 3), round(float(max(np.dot(r[q:q + len(y)], z) / np.sqrt(np.dot(r[q:q + len(y)], r[q:q + len(y)]) * np.dot(z, z)) for z in [flt(y)] for q in range(max(0, k - 8), k + 9))), 3)) for v, i, k in use for y in [words[i]]])
