# The low-pass of the board of the Asder PC-95 : a recording of the console against the decoded word. Run it in "Chip research/Asder PC-95 research".
import wave, numpy as np
from scipy.signal import resample_poly, correlate, welch, csd, resample
def rd(f):
    w = wave.open(f); b = w.readframes(w.getnframes()); return (np.frombuffer(b, np.uint8).astype(float) - 128 if w.getsampwidth() == 1 else np.frombuffer(b, '<i2').astype(float)), w.getframerate()
r, _ = rd('Apple Rides The Flower (unedited).wav'); r -= r.mean(); W, _ = rd('All 1074 words of the Korean cartridge, decoded.wav')
starts = {int(l.split()[0]): (int(l.split()[1].split(':')[0]) * 60 + float(l.split()[1].split(':')[1]), float(l.split()[2])) for l in open('All 1074 words, where each one starts.txt') if l.strip()[:1].isdigit()}
print('recording : RMS per second', [round(float(np.sqrt(np.mean(r[i:i+8000]**2))), 1) for i in range(0, len(r) - 8000, 8000)])
apple, _ = rd('apple, decoded by FamiStudio 1.5.4.wav')
def best(x, lo=0.985, hi=1.015, n=31):
    """Finds the word in the recording, with a small error of the clock."""
    out = (0,)
    for s in np.linspace(lo, hi, n):
        y = resample(x, int(round(len(x) * 8000 / 7011.5 * s))); y -= y.mean(); c = correlate(r, y, 'valid'); e = np.sqrt(np.convolve(r * r, np.ones(len(y)), 'valid') * np.sum(y * y)) + 1; k = np.argmax(np.abs(c / e)); v = (c / e)[k]
        if abs(v) > abs(out[0]): out = (v, k, s, y)
    return out
v, k, s, y = best(apple); print(f'apple : at {k / 8000:.2f} s, clock x{s:.4f}, alike {v:.3f}')
seg = r[k:k + len(y)]; f, Pyx = csd(y, seg, 8000, nperseg=256, noverlap=192); _, Pyy = welch(y, 8000, nperseg=256, noverlap=192); _, Prr = welch(seg, 8000, nperseg=256, noverlap=192)
H = np.abs(Pyx) / Pyy; C = np.abs(Pyx) ** 2 / (Pyy * Prr); ref = np.mean(H[(f > 300) & (f < 700)])
for a, b in [(100, 200), (200, 400), (400, 700), (700, 1000), (1000, 1400), (1400, 1800), (1800, 2300), (2300, 2800), (2800, 3300)]:
    m = (f >= a) & (f < b); fm = (a + b) / 2; print(f'  {a:5}-{b} Hz : {20 * np.log10(np.mean(H[m]) / ref):6.1f} dB (coherence {np.mean(C[m]):.2f}, power ratio {10 * np.log10(np.mean(Prr[m]) / np.mean(Pyy[m]) / ref ** 2):6.1f}), one pole at 1751 Hz {-10 * np.log10(1 + (fm / 1751) ** 2) + 10 * np.log10(1 + (500 / 1751) ** 2):6.1f}')
print('the opposite sign' if v < 0 else 'same sign')
