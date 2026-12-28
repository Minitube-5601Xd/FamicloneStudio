# Draws the tiles and the screen of the DPCM polyphony ROM : rom_poly.chr and rom_poly.nam.
# The letters are the ones of the other ROMs (rom.chr).
import math

chr_ = bytearray(8192)
font = open('rom.chr', 'rb').read()

def put(table, tile, rows):
    o = table * 4096 + tile * 16
    for y in range(8):
        a = b = 0
        for x in range(8):
            v = rows[y][x]
            a |= (v & 1) << (7 - x)
            b |= (v >> 1) << (7 - x)
        chr_[o + y] = a
        chr_[o + 8 + y] = b

# 0 to 74 : letters, all of them with color 3.
for t in range(75):
    rows = [[3 if ((font[t * 16 + y] | font[t * 16 + 8 + y]) >> (7 - x)) & 1 else 0 for x in range(8)] for y in range(8)]
    put(0, t, rows)

# Oscilloscope : each tile has two columns of 4 pixels, with a height from 0 to 8 each. The upper half grows up, the lower one down.
UP, DOWN = 80, 161
def column(h, y, x):
    d = h - 1 - y # Distance to the edge, from the inside.
    if d < 0:
        return 1 if (x in (0,) and y in (3,)) else 0 # A faint grid.
    return 3 if d < 2 and h < 8 else 2
for l in range(9):
    for r in range(9):
        rows = [[column(l if x < 4 else r, y, x) for x in range(8)] for y in range(8)]
        put(0, DOWN + l * 9 + r, rows)
        put(0, UP + l * 9 + r, rows[::-1])

def art(s):
    return [[int(c) if c != '.' else 0 for c in r] for r in s.split()]

LEFT, RIGHT, LINE, WELL, CAPL, CAPR, WELL_A, WELL_B = 242, 243, 244, 245, 246, 247, 248, 249
put(0, LEFT,  art('........ ....22.. ..2222.. 222222.. 222222.. ..2222.. ....22.. ........'))
put(0, RIGHT, art('........ ..22.... ..2222.. ..222222 ..222222 ..2222.. ..22.... ........'))
put(0, LINE,  art('........ ........ ........ 22222222 11111111 ........ ........ ........'))
put(0, WELL,  art('........ .111111. .111111. .111111. ........ .111111. .111111. .111111.'))
put(0, CAPL,  art('........ ........ ........ ....2222 ....1111 ........ ........ ........'))
put(0, CAPR,  art('........ ........ ........ 2222.... 1111.... ........ ........ ........'))

# The same one half a tile to the right, in two pieces.
well = art('........ .111111. .111111. .111111. ........ .111111. .111111. .111111.')
put(0, WELL_A, [[0] * 4 + r[:4] for r in well])
put(0, WELL_B, [r[4:] + [0] * 4 for r in well])

# Sprites : 0 empty, 1 half a tile of the meters, 2 a whole one.
put(1, 0, art(' '.join(['........'] * 8)))
seg = ['........', '.333333.', '.222222.', '.222222.']
put(1, 1, art(' '.join(['........'] * 4 + seg)))
put(1, 2, art(' '.join(seg * 2)))
put(0, 255, art(' '.join(['........'] * 8)))
open('rom_poly.chr', 'wb').write(chr_)

# The screen.
nam = [[255] * 32 for _ in range(30)]
codes = {c: i for i, c in enumerate('ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.:?!()')}
codes.update({'/': 71, '-': 72, '[': 73, ']': 74, ' ': 255})
def text(x, y, s):
    for i, c in enumerate(s):
        nam[y][x + i] = codes[c]
def line(y):
    for x in range(2, 30):
        nam[y][x] = LINE
    nam[y][1] = CAPL; nam[y][30] = CAPR
text(8, 2, 'DPCM  POLYPHONY')
line(3)
# Rows 4 and 5 : name of the project and author, written by the app.
for y in range(8, 12):
    nam[y] = [UP] * 32
for y in range(12, 16):
    nam[y] = [DOWN] * 32
nam[17][1] = LEFT; nam[17][30] = RIGHT
# Row 17 : name of the song, row 18 : its number.
for x, n in ((1, 'SQ1'), (5, 'SQ2'), (9, 'TRI'), (13, 'NOI'), (18, 'P1'), (21, 'P2'), (24, 'P3'), (27, 'SMP')):
    text(x, 27, n)
    for y in range(20, 27):
        if len(n) == 3:
            nam[y][x + 1] = WELL
        else:
            nam[y][x] = WELL_A
            nam[y][x + 1] = WELL_B
pal = [[0] * 16 for _ in range(15)] # One per 16 x 16 pixels.
pal[1] = [3] * 16 # The title and its line.
pal[4] = pal[7] = [1] * 16
pal[5] = pal[6] = [2] * 16
pal[8][0] = pal[8][15] = 0
att = bytearray(64)
for y in range(15):
    for x in range(16):
        att[(y // 2) * 8 + x // 2] |= pal[y][x] << ((y & 1) * 4 + (x & 1) * 2)
open('rom_poly.nam', 'wb').write(bytes(sum(nam, [])) + bytes(att))
