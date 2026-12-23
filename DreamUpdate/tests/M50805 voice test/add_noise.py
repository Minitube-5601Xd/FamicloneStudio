# add_noise.py <folder with WAVs> <new folder> <level> : the speech recognizer of Windows gets lost when a file has perfect digital
# silence, so a very faint noise is added to every file (level 80 of 32767 : -52 dB). The same for the originals and for the chip.
import sys, os, wave, glob, array, random
src, dst, level = sys.argv[1], sys.argv[2], float(sys.argv[3]); os.makedirs(dst, exist_ok=True)
for f in sorted(glob.glob(os.path.join(src, 'v*.wav'))):
    w = wave.open(f); a = array.array('h', w.readframes(w.getnframes())); r = w.getframerate(); assert w.getnchannels() == 1 and w.getsampwidth() == 2
    g = 0.8 * 32767 / max(1, max(abs(v) for v in a)); rnd = random.Random(1)
    o = array.array('h', (max(-32768, min(32767, round(v * g + rnd.gauss(0, level)))) for v in a))
    w = wave.open(os.path.join(dst, os.path.basename(f)), 'w'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(r); w.writeframes(o.tobytes()); w.close()
