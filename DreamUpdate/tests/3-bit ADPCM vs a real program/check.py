# The sound program of a VT168 console ("miwi2_16", 16 MB, CRC32 00C115C5) has the same decoder as our 3-bit ADPCM chip.
# This reads its numbers from the dump and compares every case with our rules.     python -I check.py dump.bin
import sys, collections
b = open(sys.argv[1], 'rb').read(); B = 0x7A000                                   # Address 0 of the program of the sound CPU. There are 17 copies.
step = [b[B+a:B+a+21] for a in (0x1C9C, 0x1CB1, 0x1CC6, 0x1CDB)]                  # How much it moves, for sizes 0 to 3.
nxt = [b[B+a:B+a+21] for a in (0x1C5D, 0x1C5D, 0x1C72, 0x1C87)]                   # The next step, for sizes 0 to 3.
S = [5, 8, 8, 10, 12, 13, 16, 18, 21, 26, 29, 34, 40, 45, 52, 61, 69, 82, 93, 109, 125]; D = (-1, -1, 2, 4); bad = n = 0
for v in range(256):
    for s in range(21):
        for c in range(8):
            k = c & 3; theirs = (max(0, v - step[k][s]) if c & 4 else min(255, v + step[k][s]), nxt[k][s])
            d = (2*k + 1)*S[s]//8; ours = (max(-128, min(127, v - 128 + (-d if c & 4 else d))) + 128, max(0, min(20, s + D[k])))
            bad += theirs != ours; n += 1
print('copies of the table :', b.count(b''.join(step))); print(n, 'cases,', bad, 'different')
t = [b[0x7E424 + 2*i] | b[0x7E425 + 2*i] << 8 for i in range(4)]                   # Timer of the sound CPU, for each kind of TV.
print('speed : NTSC', [round(21477272/(65536 - v)) for v in t[:3]], 'Hz, PAL', round(26601712/(65536 - t[3])), 'Hz')
