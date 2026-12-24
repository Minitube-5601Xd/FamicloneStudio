# The rules of the VT32's ADPCM, from the samples in the ROM of a Lexibook console.
#
#   python -I adpcm_rules.py <samples.bin> dump1 [dump2 ...]
#
# A sample starts and ends in silence. The decoder starts at 0, so with the right rules it has to come back to 0. With
# a wrong table it ends anywhere. The samples also go to samples.bin, for the test of the app ("vt32rom").
# Which pieces of the ROM are ADPCM is decided without decoding : they use the 16 nibbles, and none of them too much.
import sys, re, struct, collections
from multiprocessing import Pool

STEPS = [7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
         337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
         5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767]
CHANGE = [-1, -1, -1, -1, 1, 2, 4, 6]

def last_value(data, steps=57, change=CHANGE, limit=2048, high_first=True):
    table = []
    for s in STEPS[:steps]:
        r = [(s >> 3) + (s if c & 4 else 0) + (s >> 1 if c & 2 else 0) + (s >> 2 if c & 1 else 0) for c in range(8)]; table.append(r + [-x for x in r])
    p = s = 0; top = steps - 1
    for x in data:
        for c in ((x >> 4, x & 15) if high_first else (x & 15, x >> 4)):
            p += table[s][c]
            if p >= limit: p = limit - 1
            elif p < -limit: p = -limit
            s += change[c & 7]
            if s < 0: s = 0
            elif s > top: s = top
    return p

RULES = [('57 steps (up to 1552)', {})] + [('%d steps (up to %d)' % (n, STEPS[n - 1]), dict(steps=n)) for n in (55, 56, 58, 59, 89)] + [
    ('57 steps, index 2 4 6 8 like IMA', dict(change=[-1, -1, -1, -1, 2, 4, 6, 8])), ('57 steps, low nibble first', dict(high_first=False)),
    ('57 steps, 11 bits', dict(limit=1024)), ('57 steps, 13 bits', dict(limit=4096))]

def run(job):
    rule, samples = job; return [last_value(b, **RULES[rule][1]) for b in samples]

if __name__ == '__main__':
    found = {}
    for f in sys.argv[2:]:
        rom = open(f, 'rb').read(); ends = []
        for m in re.finditer(rb'\x00\x00\xff+', rom):  # the end, and $FF up to the next multiple of 64.
            e = m.start() + 2; start = -(-e // 64) * 64
            if m.end() >= start: ends.append((e, start))
        for (_, a), (b, _) in zip(ends, ends[1:]):
            if 1000 < b - a < 40000: found.setdefault(rom[a:b], a)
    def is_adpcm(b):
        h = collections.Counter(x >> 4 for x in b); return min(h[i] for i in range(16)) > .01 * len(b) and max(h.values()) < .2 * len(b)
    samples = [b for b in found if is_adpcm(b)]; n = len(samples)
    print('%d samples, %d bytes. %d of them have 00 FF inside, so 00 FF is not the end. Fewest zeros before the last FF : %d' % (n, sum(map(len, samples)), sum(b'\0\xff' in b[:-2] for b in samples), min(len(b) - len(b.rstrip(b'\0')) for b in samples)))
    open(sys.argv[1], 'wb').write(struct.pack('<i', n) + b''.join(struct.pack('<i', len(b) + 1) + b + b'\xff' for b in samples))
    with Pool(4) as p: res = p.map(run, [(r, samples[i::4]) for r in range(len(RULES)) for i in range(4)], chunksize=1)
    for r, (name, _) in enumerate(RULES):
        v = sorted(abs(x) for part in res[r * 4:r * 4 + 4] for x in part); print('  %-36s ends within 30 of 0 : %3d of %d, half of them within %d' % (name, sum(x <= 30 for x in v), n, v[n // 2]))
