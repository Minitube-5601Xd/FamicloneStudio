# How much does each bit of the DAC of a real uPD7756 weigh? Follows the wires in the tracing that org (emu-russia, CC0) made from the photos of
# an opened chip, and adds up the width of the transistors that each wire switches.   python dac_weights.py "<folder with 7756_*.png>"
import sys, numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
X0, Y0, X1, Y1 = 2900, 100, 4900, 1700
def layer(n): return np.array(Image.open(f'{sys.argv[1]}/7756_{n}.png').crop((X0, Y0, X1, Y1)))[..., 3] > 128
diff, metal, poly, via = (layer(n) for n in ('diffusion', 'metal', 'poly', 'vias'))
parent = [0]
def find(a):
    while parent[a] != a: parent[a] = parent[parent[a]]; a = parent[a]
    return a
def join(a, b):
    a, b = find(a), find(b)
    if a != b: parent[max(a, b)] = min(a, b)
def label(m):  # Connected areas, row by row.
    lab = np.zeros(m.shape, np.int32); prev = []
    for y in range(m.shape[0]):
        d = np.diff(np.concatenate(([0], m[y].view(np.int8), [0]))); runs = []; j = 0
        for s, e in zip(np.where(d == 1)[0], np.where(d == -1)[0]):
            n = len(parent); parent.append(n); runs.append((s, e, n)); lab[y, s:e] = n
            for ps, pe, pn in prev:
                if ps < e and pe > s: join(n, pn)
        prev = runs
    return lab
P, M, S, V, G = label(poly), label(metal), label(diff & ~poly), label(via), label(diff & poly)
root = lambda a: np.array([find(i) for i in range(len(parent))])[a]
def objects(L):
    R = root(L); ids = np.unique(R[R > 0]); ys, xs = np.nonzero(R); r = R[ys, xs]; o = np.argsort(r, kind='stable'); r, ys, xs = r[o], ys[o], xs[o]
    b = np.searchsorted(r, ids); e = np.append(b[1:], len(r)); return [(i, ys[s:t], xs[s:t]) for i, s, t in zip(ids, b, e)]
top = lambda L, ys, xs: (lambda v: 0 if len(v) == 0 else int(np.bincount(v).argmax()))(L[ys, xs][L[ys, xs] > 0])
for _, ys, xs in objects(V):  # A contact joins the metal with what is under it.
    if len(ys) < 12: continue
    m, p, s = top(M, ys, xs), top(P, ys, xs), top(S, ys, xs)
    if m and p: join(m, p)
    elif m and s: join(m, s)
nets = {}; H, Wd = diff.shape
for _, ys, xs in objects(G):
    if len(ys) < 20: continue
    h, w = ys.max() - ys.min() + 1, xs.max() - xs.min() + 1
    gate = find(top(P, ys, xs)); yy = np.repeat(np.unique(ys), 1)
    side = lambda x: (lambda v: find(int(np.bincount(v).argmax())) if len(v) else 0)((lambda v: v[v > 0])(S[ys.min():ys.max() + 1, max(0, min(Wd - 1, x))]))
    a, b = side(xs.min() - 5), side(xs.max() + 5)
    nets.setdefault(gate, []).append((h, w, a, b, int(xs.min()), int(ys.min())))
from collections import Counter
unit = np.median([h for T in nets.values() for h, w, a, b, x, y in T if w > 17]); c = Counter()
for T in nets.values():
    for h, w, a, b, x, y in T:
        if w > 17: c[a] += 1; c[b] += 1
two = [n for n, _ in c.most_common(2)]; other = lambda t: {t[2], t[3]} != set(two)
print(f'a full square is {unit:.0f} px high. Wires at the sides:', [(int(n), k) for n, k in c.most_common(4)])
print('squares that each wire switches, between the ground and the output (AVO). Then the ones that go to another place.')
for g, T in sorted(nets.items(), key=lambda k: -len(k[1])):
    T = [t for t in T if t[1] > 17]
    if not T: continue
    A = [t for t in T if not other(t)]; B = [t for t in T if other(t)]
    bars = Counter((round((t[4] - 300) / 44), t[5] > 460) for t in A)
    print(f'{g:6d} : {sum(t[0] for t in A) / unit:7.2f}  other {sum(t[0] for t in B) / unit:5.2f} {set((int(t[2]), int(t[3])) for t in B) or ""}  bars {len(set(t[4] // 20 for t in T))}, partly covered:', [round(float(t[0] / unit), 2) for t in T if abs(t[0] / unit - 1) > 0.12])
