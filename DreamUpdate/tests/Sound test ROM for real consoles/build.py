# Builds "famiclone-sound-test.nes", a ROM (NROM, 32 KB + 8 KB) that plays known sounds, to record them from a real console.
# It also writes "steps.tsv", the list of what plays in each moment, for check.py. No other programs are needed, the assembler is here.
import re, math
OPS = {}
for l in """lda imm a9 zp a5 abs ad abx bd aby b9 iny b1|sta zp 85 abs 8d abx 9d aby 99 iny 91|ldx imm a2 zp a6|ldy imm a0 zp a4|stx zp 86 abs 8e|sty zp 84|tax imp aa|txa imp 8a|tay imp a8|tya imp 98
inx imp e8|iny imp c8|dex imp ca|dey imp 88|clc imp 18|sec imp 38|cld imp d8|sei imp 78|pha imp 48|pla imp 68|txs imp 9a|rti imp 40|rts imp 60|jsr abs 20|jmp abs 4c|bit abs 2c|nop imp ea
cmp imm c9 zp c5|cpx imm e0|cpy imm c0|adc imm 69 zp 65|sbc imm e9 zp e5|and imm 29|ora imm 09|inc zp e6|bne rel d0|beq rel f0|bcs rel b0|bcc rel 90|bpl rel 10|bmi rel 30""".replace('\n', '|').split('|'):
    p = l.split(); OPS[p[0]] = {p[i]: int(p[i+1], 16) for i in range(1, len(p), 2)}
def asm(src, org, sym):
    for last in (0, 1):
        pc = org; out = bytearray()
        for l in re.split(r'[\n;]', src):
            l = l.strip()
            if not l: continue
            if l.endswith(':'): sym[l[:-1]] = pc; continue
            mn, _, a = l.partition(' '); a = a.strip(); T = OPS[mn]
            def ev(s):
                try: return eval(s.replace('$', '0x'), {}, sym)
                except NameError:
                    if last: raise
                    return 0xE000
            if not a: m, v = 'imp', 0
            elif a[0] == '#': m, v = 'imm', ev(a[1:]) & 255
            elif a[0] == '(': m, v = 'iny', ev(a[1:a.index(')')])
            elif 'rel' in T: m, v = 'rel', ev(a) - pc - 2
            else:
                b = a[:-2] if a[-2:] in (',x', ',y') else a; v = ev(b); m = 'zp' if v < 256 and b == a else 'ab' + (a[-1] if b != a else 's')
            if m == 'rel' and last: assert -128 <= v <= 127, l
            out.append(T[m]); n = {'imp': 0, 'abs': 2, 'abx': 2, 'aby': 2}.get(m, 1); out += (v & (0xffff if n == 2 else 255)).to_bytes(n, 'little') if n else b''; pc = org + len(out)
    return bytes(out)

# ---------------- The sounds ----------------
# Each step : its name (22 letters), frames of sound, what it writes [(register, value)], and maybe a wave for a DAC : (register, 32 values).
# A period of 253 and a wave of 32 values every 127 cycles are the same : 4064 cycles, 440.4 Hz in NTSC.
GAP = 12; STEPS = []
def step(name, frames, writes, wave=None, kind=''): assert len(name) <= 22, name; STEPS.append((name, frames, writes, wave, kind or name))
A = 253; PUL = lambda ch, duty, vol, per=A: [(0x4000 + 4*ch, duty << 6 | 0x30 | vol), (0x4001 + 4*ch, 8), (0x4002 + 4*ch, per & 255), (0x4003 + 4*ch, per >> 8 | 0xF8)]
# The level where the triangle stops changes how loud the noise and the PCM are, so it runs in them at a pitch that nobody hears (56 kHz) : always the same average.
TRI = [(0x4008, 0xFF), (0x400A, 0), (0x400B, 0xF8)]; VTRI = [(a + 0x20, v) for a, v in TRI]
square = lambda lo, hi: [hi]*16 + [lo]*16
sine = lambda mid, amp: [round(mid + amp*math.sin(2*math.pi*i/32)) for i in range(32)]
for i in range(3): step('START', 10, PUL(0, 2, 15, 111), kind='sync')
for d, n in enumerate(('12.5', '25', '50', '75')): step(f'SQUARE 1 DUTY {n}', 40, PUL(0, d, 15))
step('SQUARE 2 DUTY 50', 40, PUL(1, 2, 15))
step('BOTH SQUARES', 60, PUL(0, 2, 15) + PUL(1, 2, 15, 337))
for v in range(14, 0, -1): step(f'SQUARE 1 VOLUME {v}', 12, PUL(0, 2, v))
step('SQUARE 1 DECAY', 60, [(0x4000, 0x83), (0x4001, 8), (0x4002, A), (0x4003, 0x08)])
step('SQUARE 1 SWEEP', 50, [(0x4000, 0xBF), (0x4001, 0xA2), (0x4002, 0xF0), (0x4003, 0xF9)])
step('TRIANGLE', 60, [(0x4008, 0xFF), (0x400A, 126), (0x400B, 0xF8)])
for p in range(16): step(f'NOISE {p}', 24, TRI + [(0x400C, 0x3F), (0x400E, p), (0x400F, 0xF8)])
for p in (2, 5, 8, 11): step(f'SHORT NOISE {p}', 24, TRI + [(0x400C, 0x3F), (0x400E, 0x80 | p), (0x400F, 0xF8)])
for r in range(16): step(f'DPCM RATE {r}', 20, TRI + [(0x4011, 64), (0x4010, 0x40 | r), (0x4012, 0), (0x4013, 2), (0x4015, 0x1F)])
for v in range(8, 128, 8): step(f'PCM LEVEL {v}', 16, TRI, (0x4011, square(0, v)))
step('PCM LEVEL 127', 16, TRI, (0x4011, square(0, 127)))
step('PCM SINE', 60, TRI, (0x4011, sine(64, 63)))
for v in (0, 64, 127): step(f'TRIANGLE WITH PCM {v}', 40, [(0x4011, v), (0x4008, 0xFF), (0x400A, 126), (0x400B, 0xF8)])
for v in (0, 64, 127): step(f'NOISE WITH PCM {v}', 40, TRI + [(0x4011, v), (0x400C, 0x3F), (0x400E, 5), (0x400F, 0xF8)])
# The second sound chip of the VT02, VT03 and the ones that came later. Other consoles play nothing here.
VT = [(0x4030, 0x08), (0x4035, 0x0F)]
for d, n in enumerate(('12.5', '25', '50', '75')): step(f'VT SQUARE DUTY {n}', 40, VT + PUL(8, d, 15))
step('VT AND NES SQUARES', 60, VT + PUL(8, 2, 15) + PUL(0, 2, 15, 337))
step('VT TRIANGLE', 40, VT + [(0x4028, 0xFF), (0x402A, 126), (0x402B, 0xF8)])
step('VT NOISE', 40, VT + VTRI + [(0x402C, 0x3F), (0x402E, 5), (0x402F, 0xF8)])
for v in (32, 64, 128, 192, 255): step(f'VT PCM LEVEL {v}', 16, VT + VTRI, (0x4031, square(0, v)))
step('VT PCM SINE', 60, VT + VTRI, (0x4031, sine(128, 127)))
for i in range(2): step('END', 10, PUL(0, 2, 15, 111), kind='sync')

# ---------------- The program ----------------
DPCM = bytes((0xFF, 0x0F, 0x00))*11  # 12 bits up, 12 bits down. A console that takes the bits of each byte backwards goes 8 up, 4 down, 4 up, 8 down, another sound.
Z = {k: i + 0x10 for i, k in enumerate('fr last ptr ptrh wav wavh reg regh idx len cnt cnth num ten one sys'.split())}
QUIET = [(0x4015, 0x0F), (0x4000, 0x30), (0x4001, 8), (0x4004, 0x30), (0x4005, 8), (0x4008, 0x80), (0x400C, 0x30), (0x4010, 0), (0x4011, 0),
         (0x4020, 0x30), (0x4024, 0x30), (0x4028, 0x80), (0x402C, 0x30), (0x4031, 0), (0x4035, 0), (0x4030, 0)]
CODE = """
reset:; sei; cld; ldx #$40; stx $4017; ldx #$ff; txs; inx; stx $2000; stx $2001; stx $4010; stx $4015
bit $2002
v1:; bit $2002; bpl v1
lda #0; tax
clr:; sta $00,x; sta $0200,x; inx; bne clr
v2:; bit $2002; bpl v2
lda #$3f; sta $2006; lda #0; sta $2006; ldx #0
pal:; lda PAL,x; sta $2007; inx; cpx #32; bne pal
lda #$20; sta $2006; lda #0; sta $2006; tax; ldy #4
nt:; sta $2007; inx; bne nt; dey; bne nt
ldy #0; sty idx
txt:; ldy idx; lda TEXT,y; beq txtend; sta $2006; iny; lda TEXT,y; sta $2006; iny
tx1:; lda TEXT,y; iny; cmp #0; beq tx2; sta $2007; jmp tx1
tx2:; sty idx; jmp txt
txtend:; jsr quiet; bit $2002; lda #$80; sta $2000
; ---- how long is a frame? 17 cycles each turn : 1751 turns are NTSC, 1955 PAL and 2086 Dendy
jsr wait; lda #0; sta cnt; sta cnth; lda fr; sta last
tim:; inc cnt; bne ti1; inc cnth
ti1:; lda fr; cmp last; beq tim
lda cnt; sec; sbc #$3D; lda cnth; sbc #7; ldx #0; bcc sys1; inx; lda cnt; sec; sbc #$E4; lda cnth; sbc #7; bcc sys1; inx
sys1:; stx sys; txa; jsr mul; tax; jsr wait; lda #$22; sta $2006; lda #$28; sta $2006; ldy #16
sy3:; lda SYS,x; sta $2007; inx; dey; bne sy3
lda #0; sta $2005; sta $2005; lda #$0a; sta $2001
ldx #90; jsr waits
; ---- all the steps
again:; lda #STEPS&255; sta ptr; lda #STEPS>>8; sta ptrh; lda #0; sta num; sta ten; sta one
next:; ldy #0; lda (ptr),y; bne play; ldx #240; jsr waits; jmp again
play:; sta len; inc one; lda one; cmp #10; bne pl1; lda #0; sta one; inc ten
pl1:; jsr wait; lda #$21; sta $2006; lda #$85; sta $2006; ldy #1
nm:; lda (ptr),y; sta $2007; iny; cpy #23; bne nm
lda #$21; sta $2006; lda #$45; sta $2006; lda ten; cmp #10; bcc nh; sbc #10; pha; lda #49; sta $2007; pla; jmp nh2
nh:; pha; lda #48; sta $2007; pla
nh2:; clc; adc #48; sta $2007; lda one; clc; adc #48; sta $2007; lda #0; sta $2005; sta $2005
lda (ptr),y; sta wav; iny; lda (ptr),y; sta wavh; iny; lda (ptr),y; sta reg; iny; lda #$40; sta regh
jsr wait
wr:; lda (ptr),y; iny; cmp #$ff; beq wrend; tax; lda (ptr),y; iny; sta $4000,x; jmp wr
wrend:; tya; clc; adc ptr; sta ptr; bcc wr2; inc ptrh
wr2:; lda fr; clc; adc len; sta last; lda wavh; bne wave
hold:; lda fr; cmp last; bne hold; jmp done
; ---- a wave for the DAC : 127 cycles for each of its 32 values
wave:; ldy #0; sty idx
wa1:; ldy idx; lda (wav),y; ldy #0; sta (reg),y; iny; ldx #16
wa2:; dex; bne wa2
nop; nop; nop; inc idx; lda idx; and #31; sta idx; lda fr; cmp last; bne wa1
done:; jsr quiet; ldx #GAP; jsr waits; jmp next
; ---- the small things
wait:; lda fr
wa:; cmp fr; beq wa; rts
waits:; jsr wait; dex; bne waits; rts
mul:; tax; lda #0
mu1:; cpx #0; beq mu2; clc; adc #16; dex; jmp mu1
mu2:; rts
quiet:; ldx #0
qu:; lda QUIET,x; tay; lda QUIET+1,x; sta $4000,y; inx; inx; cpx #QLEN; bne qu; rts
nmi:; inc fr
irq:; rti
"""
def text(row, s): a = 0x2000 + row*32 + (32 - len(s))//2; return bytes((a >> 8, a & 255)) + s.encode() + b'\0'
waves = []; data = bytearray(); org = 0x8000
TEXT = text(4, 'FAMICLONESTUDIO') + text(6, 'SOUND TEST') + text(20, 'RECORD IT FROM START TO END') + text(22, 'NO EFFECTS, SAME VOLUME') + text(24, 'IT STARTS AGAIN BY ITSELF') + b'\0'
steps = bytearray()
for name, frames, writes, wave, _ in STEPS:
    if wave and list(wave[1]) not in waves: waves.append(list(wave[1]))
sym = dict(Z); base = 0xA000; WAVES = base; assert all(max(w) < 256 for w in waves)
wavedata = b''.join(bytes(w) for w in waves); STEPS_AT = WAVES + len(wavedata)
for name, frames, writes, wave, _ in STEPS:
    w = WAVES + 32*waves.index(list(wave[1])) if wave else 0
    steps += bytes([frames]) + name.ljust(22).encode() + bytes([w & 255, w >> 8, wave[0] & 255 if wave else 0]) + b''.join(bytes([r & 255, v]) for r, v in writes) + b'\xff'
steps += b'\0'; PAL_AT = STEPS_AT + len(steps); PALETTE = bytes([0x0F, 0x30, 0x21, 0x16]*8); TEXT_AT = PAL_AT + 32; SYS_AT = TEXT_AT + len(TEXT); SYS = b''.join(s.center(16).encode() for s in ('NTSC, 60 HZ', 'PAL, 50 HZ', 'DENDY, 50 HZ')); Q_AT = SYS_AT + len(SYS)
q = b''.join(bytes([r & 255, v]) for r, v in QUIET); blob = wavedata + steps + PALETTE + TEXT + SYS + q; assert len(TEXT) < 256 and base + len(blob) <= 0xC000, len(blob)
sym.update(STEPS=STEPS_AT, PAL=PAL_AT, TEXT=TEXT_AT, SYS=SYS_AT, QUIET=Q_AT, QLEN=len(q), GAP=GAP)
CODE = re.sub(r'(?m)^; ----.*$', '', CODE); code = asm(CODE, 0x8000, sym); assert len(code) < 0x2000
prg = bytearray(b'\xff'*0x8000); prg[:len(code)] = code; prg[0x2000:0x2000 + len(blob)] = blob; prg[0x4000:0x4000 + len(DPCM)] = DPCM
for i, n in enumerate(('nmi', 'reset', 'irq')): prg[0x7ffa + 2*i:0x7ffc + 2*i] = sym[n].to_bytes(2, 'little')
FONT = {' ': '0000000000', ',': '0050300000', '.': '0060600000', '0': '3E5149453E', '1': '00427F4000', '2': '4261514946', '3': '2141454B31', '4': '1814127F10', '5': '2745454539', '6': '3C4A494930', '7': '0171090503', '8': '3649494936', '9': '064949291E',
        'A': '7E1111117E', 'B': '7F49494936', 'C': '3E41414122', 'D': '7F4141221C', 'E': '7F49494941', 'F': '7F09090101', 'G': '3E41415132', 'H': '7F0808087F', 'I': '00417F4100', 'J': '2040413F01', 'K': '7F08142241', 'L': '7F40404040', 'M': '7F0204027F',
        'N': '7F0408107F', 'O': '3E4141413E', 'P': '7F09090906', 'Q': '3E4151215E', 'R': '7F09192946', 'S': '4649494931', 'T': '01017F0101', 'U': '3F4040403F', 'V': '1F2040201F', 'W': '7F2018207F', 'X': '6314081463', 'Y': '0304780403', 'Z': '6151494543'}
chr_ = bytearray(0x2000)
for c, h in FONT.items():
    for x, col in enumerate(bytes.fromhex(h)):
        for y in range(8):
            if col >> y & 1: chr_[ord(c)*16 + y] |= 0x40 >> x
open('famiclone-sound-test.nes', 'wb').write(b'NES\x1a\x02\x01\x00\x00' + bytes(8) + prg + chr_)
t = 0; out = ['frame\tframes\tkind\tname']
for name, frames, _, _, kind in STEPS: out.append(f'{t}\t{frames}\t{kind}\t{name}'); t += frames + GAP + 2
open('steps.tsv', 'w', newline='\n').write('\n'.join(out) + '\n'); print(f'{len(STEPS)} sounds, {t/60:.0f} seconds, {len(code)} bytes of code, {len(blob)} of data')
