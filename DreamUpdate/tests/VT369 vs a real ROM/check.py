# Checks the VT369 rules of FamiStudio: Dream Update with data and code of a real console : the dump of the
# "Thumbs Up 240-in-1" mini arcade. It only reads the file, it doesn't run anything from it, and it saves no audio.
#
#   python -I check.py ["path to rom.bin"]          (plain Python 3, about 20 seconds)
#
# How data can prove a decoder right : the chip keeps the signal in 8 bits, without a limit. An encoder never lets it go
# past 127, because it would jump to the other side and sound like a loud click. So with the right rules the signal
# almost never overflows, and with a wrong rule it drifts away and overflows all the time.
import os, sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
ROM  = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', '..', 'Chip research', 'VT369 research', 'VT369 SOIC-16 W25Q64FVFIG', 'rom.bin')
DATA, BLOCKS = 0x7E0000, 4050

# Same step table as Vt369Apu.cs : code x step size, rounded.
SIZES = [13.92, 13.0, 10.72, 8.85, 6.72, 5.52, 4.52, 3.76, 2.91, 2.4, 2.0, 1.6, 1.23, 1.0, 0.85, 0.72]
def rnd(x): return int(abs(x) + 0.5) * (1 if x >= 0 else -1)
TABLE = [[rnd((c if c < 8 else c - 16) * s) for c in range(16)] for s in SIZES]

def decode(rom, table, bit6=-1, bit7=2, swap=0, half=24, first=0, shift='floor', clamp=0, wide=0, modes=(0, 1, 2, 3)):
    y1 = y2 = 0; over = 0
    for b in range(BLOCKS):
        a = DATA + b * 25; h = rom[a]; mode = modes[h >> 4 & 3]
        change = bit6 * (h >> 6 & 1) + bit7 * (h >> 7 & 1)
        rows = [table[(h + (change if (part == 1) != bool(first) else 0)) & 15] for part in (0, 1)]
        for i in range(48):
            code = rom[a + 1 + (i >> 1)] >> (4 if (i & 1) ^ swap else 0) & 15
            y = rows[i >= half][code]
            if mode == 1: y += y1
            elif mode == 2: y += 2 * y1 - y2
            elif mode == 3: y += y1 - (y2 >> 1 if shift == 'floor' else -(-y2 >> 1) if shift == 'ceil' else int(y2 / 2))
            if y > 127 or y < -128:
                over += 1
                if clamp: y = 127 if y > 0 else -128
                elif not wide: y = (y + 128) % 256 - 128
            y2 = y1; y1 = y
    return over

RULES = [('The rules of FamiStudio (and Furbtendulator)', {}), ('codes in the other order', dict(swap=1)), ('without bits 6 and 7 of the header', dict(bit6=0, bit7=0)),
    ('bit 6 = +1', dict(bit6=1)), ('bit 7 = +1', dict(bit7=1)), ('bit 7 = -2', dict(bit7=-2)), ('bits 6 and 7 on the first half', dict(first=1)),
    ('halves of 16 and 32 codes', dict(half=16)), ('halves of 32 and 16 codes', dict(half=32)), ('predictor 3 rounds up', dict(shift='ceil')),
    ('predictor 3 rounds to zero', dict(shift='zero')), ('limits to 127 instead of wrapping', dict(clamp=1)), ('more than 8 bits', dict(wide=1)),
    ('predictors 2 and 3 swapped', dict(modes=(0, 1, 3, 2))), ('predictors 0 and 1 swapped', dict(modes=(1, 0, 2, 3)))]

rom = None
def init(path):
    global rom; rom = open(path, 'rb').read()
def rule(k): return decode(rom, TABLE, **k)
def change(rcd):
    r, c, d = rcd; t = [list(x) for x in TABLE]; t[r][c] += d; return decode(rom, t)

if __name__ == '__main__':
    init(ROM); assert rom[DATA + BLOCKS * 25] == 0xFF and all(rom[DATA + i * 25] != 0xFF for i in range(BLOCKS))
    with ProcessPoolExecutor(6, initializer=init, initargs=(ROM,)) as ex:
        print(f'{BLOCKS} blocks of 25 bytes = {BLOCKS * 48} samples of real music from the console. Overflows with each version of the rules :\n')
        res = list(ex.map(rule, [k for _, k in RULES]))
        for (n, _), o in zip(RULES, res): print(f'  {o:7d}  {n}')
        uses = [[0] * 16 for _ in range(16)]
        for b in range(BLOCKS):
            a = DATA + b * 25; h = rom[a]
            for i in range(48): uses[(h + ((-(h >> 6 & 1) + 2 * (h >> 7 & 1)) if i >= 24 else 0)) & 15][rom[a + 1 + (i >> 1)] >> (4 * (i & 1)) & 15] += 1
        tests = [(r, c, d) for r in range(16) for c in range(16) if uses[r][c] >= 200 for d in (-1, 1)]
        out = list(ex.map(change, tests, chunksize=8))
        print(f'\nStep table : {len(tests) // 2} of the 256 values are used 200 times or more. Each one changed by +1 and by -1 : {len(tests)} tests,')
        print(f'  {sum(o > res[0] * 1.05 for o in out)} are clearly worse, {sum(res[0] * 0.95 <= o <= res[0] * 1.05 for o in out)} about the same, {sum(o < res[0] * 0.95 for o in out)} better.')

    # The driver, read from its machine code.
    lo, hi = rom[0x7EE90], rom[0x7EE92]; assert rom[0x7EE8F:0x7EE96] == bytes([0xA9, lo, 0xA2, hi, 0x20, 0x03, 0x60])
    period = 0x10000 - (hi << 8 | lo); print(f'\nTimer set by this console : ${hi:02X}{lo:02X} = {period} clocks = {10738636 / period:.0f} Hz')
    mix = bytes.fromhex('ad1022100c2e11222e102230 10a980d00f2e11222e10221004a97fd003ad10228d00288d02288e01288e0328'.replace(' ', ''))
    print('Mixing code (sum x2, limited, only the high byte goes to the DACs) found at', hex(rom.find(mix)))
