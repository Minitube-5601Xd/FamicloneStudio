# The speech chips of the educational cartridges: LPC-PE and LPC-D6

**LPC-PE is in FamiStudio since 1.5.3, as "TI TMS5220". LPC-D6 isn't yet.** These chips don't play samples. They have a model of a mouth, and the game sends its shape 40 or 50 times per second. The Speak & Spell sound.

- `spss011d.pdf`: the design manual of Texas Instruments for the TSP50C0x/1x. **It has everything about LPC-D6**.
- `LPC-D6 decoding tables.txt`: the tables, taken from its appendix B.
- `TMS5220C data manual (Texas Instruments).pdf`: the chip that LPC-PE copies. It's a scan without text.

## Which cartridges

| Mapper | Address | Data | "Ready" bit | Format |
|---|---|---|---|---|
| [177](https://www.nesdev.org/wiki/INES_Mapper_177) (ABC 声霸) | $5000-$5FFF | 4 bits | 7 | PE |
| [241](https://www.nesdev.org/wiki/INES_Mapper_241) and [178](https://www.nesdev.org/wiki/INES_Mapper_178) submapper 2 | $5000-$5FFF | 4 bits | 6 | PE |
| [518](https://www.nesdev.org/wiki/NES_2.0_Mapper_518) (Subor 999, Subor V) | $5300 | 8 bits | 7 | **PE and D6** |
| [602](https://www.nesdev.org/wiki/NES_2.0_Mapper_602) (Subor SB-2000) | $4302 | 8 bits | 7 | The same chip as 518 |

- With 4 bits, bits 4 and 6 have to be on. If both are off, the chip resets.
- In the Subor, the first byte says the format: $0A is D6 (Mandarin) and $0B is PE (English). The message ends with a frame of energy 15, and then a byte $0F.

## New: LPC-D6 is solved on paper

We had it under "not enough information". That was wrong: the PDF prints the format, all the tables, and an example.

| Part of a frame | Bits |
|---|---|
| Energy | 4. 0 is silence and 15 is the end |
| Repeat | 1. If it's on, the mouth doesn't change, and the frame ends after the pitch |
| Pitch | 7. If it's 0, the sound is noise (F, S, T) and only K1 to K4 follow |
| K1 to K10, the mouth | 6, 6, 5, 5, 4, 4, 4, 3, 3, 3 |

So a frame has 4, 12, 34 or 55 bits. Each one is 200 sounds long: 20 ms at 10 kHz.

**How we know that we read it right.** The manual has 6 words as an example. We read them with `d6.py`:

| Word | Frames | Bytes used, of its space | What it does |
|---|---|---|---|
| One | 19 | 132 of 132 | All voice |
| Two | 18 | 114 of 114 | Noise (T), then voice |
| Three | 21 | 132 of 132 | Noise (TH), then voice |
| Four | 17 | 101 of 102 | Noise (F), then voice |
| Five | 27 | 171 of 172 | Noise (F), then voice |
| Six | 20 | 84, it's the last one | Noise (S), voice, silence (K), noise (S) |

Reading the bits in the other order gives garbage. The resonances are also the ones of the words: "Five" goes from A to we, and "One" ends in N.

**It speaks a bit already**: `LPC-D6 example of the manual, One to Six (pulse is a guess).wav`. The speech recognizer of Windows gets "two", "three" and "five", but not "one", "four" and "six".
We think that the reason is the pulse: the chip has the shape of its voice in a ROM of 384 bytes, and the manual doesn't print it.

## LPC-PE

The same idea with other sizes and tables, those of the TMS5220. [MAME has them](https://github.com/mamedev/mame/blob/master/src/devices/sound/tms5220.cpp), checked with photos of the silicon, and its pulse too.

**In FamiStudio (1.5.3)**

- The chip is the one of MAME, rewritten. We played 323 phrases in both: 1,328,400 samples, 0 different. So it's exactly as good as MAME, not better.
- The converter from your samples is ours. The speech recognizer of Windows understands **55 of 60 digits** (originals: 60. Mitsubishi M50805: 54).
- A voice starts 28 ms after its note, because the chip needs a whole frame to get to the first shape.
- It runs at 8,000 Hz, the normal speed of the TMS5220. We found no measure of a real Subor or of the other cartridges, so that part isn't proven.
- 116 bytes per second of voice. It's the smallest of all the sample chips.

## New in 1.5.4: the "unknown" CSM04048N is one of these

3 educational cartridges for a Sunsonic console, in Thai, have a speech chip that nobody could identify: the [CSM04048N](https://forums.nesdev.org/viewtopic.php?p=247328). One of them says "Human Voice" on its cover.

- "CSM" is the number that Texas Instruments gives to the chips that it makes for a customer. NewRisingSun says it in that topic, and `spss011d.pdf` agrees.
- krzysiobal drew the board: the game talks to it at $5000-$5FFF, and its pins match the speech chip of a Subor computer.
- So it's a TSP50C0x with its own program. The "04" is probably TSP50C04, the one of the LPC-D6, but that's our guess. Its format isn't checked: we have no dump.

## What is missing to add LPC-D6

1. The pulse of the TSP50C04, for D6. A recording of a Subor V would be enough to fit it.
2. The converter is done: the one of the TMS5220 has 10 resonances too.
3. Which speed the Subor uses, 8 or 10 kHz.
