# The CPUs of the famiclones: UA6527P, UM6561 and TA-03NP1

The sound of the NES is made inside of its CPU, the 2A03. The famiclones have a copy of that CPU, and no copy is perfect. In FamicloneStudio since 1.7.0: Project properties > Info > Console Sound.

## What each one does

| | UA6527P (Dendy, Pegasus) | UM6561 (NES on a chip) | TA-03NP1 (many Dendys) |
|---|---|---|---|
| Squares of 25% and 50% | Swapped (measured) | Normal (measured) | Normal (measured) |
| How it mixes | Not known | A plain sum, nothing gets quieter (measured) | Between that and a NES (measured) |
| Squares against the triangle | Not known | 3.7 to 4.3 dB louder than in a NES (measured) | Not known |
| Noise against the triangle | "Slightly louder", nobody says how much | 3.4 dB louder (measured) | 0.5 to 1.7 dB louder (measured) |
| When the triangle stops | Stays where it was, in a normal 6527 (measured) | Jumps to 0, a click (measured) | |
| DPCM samples | Normal | Bits backwards (one listener) | Normal |
| In the app | Yes | Yes | No, half of it is missing |

## The UM6561, step by step

Everything comes from [a recording of a Dendy Junior](http://agatcomp.ru/Garnizon/Dendy/6561ai.wav). The same person recorded the same tune [on a console with a normal 6527](http://agatcomp.ru/Garnizon/Dendy/6527ai.wav), so there is something to compare with.

1. One size for everything. One step of volume measures 0.0143 in the triangle, 0.0142 in the noise and 0.0135 to 0.0145 in the squares. We repeated the measurement apart, with the 9,700 clearest edges of the file, and 0.0136 is the size that fits them best.
2. No compression. The noise goes down from 15 to 0 in a straight line. In a NES, a channel gets quieter when the others are loud.
3. The triangle goes back to its start. In the 68 notes where it plays alone, it stops with a jump of 1 to 14 steps, and always lands at the bottom. In the 6527, the last step is a normal one and it stays anywhere, from 0 to 14.
4. The new notes go up from 0. The clearest ones are at 27.12 s and 5.20 s.

Points 3 and 4 are the same thing: a triangle that goes back to its first step while it's silent. That is how the app does it.

How the app compares:

| | Real UM6561 | App, UM6561 | App, 2A03 |
|---|---|---|---|
| Step of a square, against the triangle | 0.94 to 1.01 | 1.00 | 0.64 |
| Step of the noise, against the triangle | 0.99 | 1.01 | 0.53 |
| Where the triangle stays when it stops | 0 | 0 in 16 of 16 notes | 0 to 15 |

## What isn't known

- The level of the DPCM channel in the UM6561. The app gives it the one of a NES.
- Its bits backwards. One person says it in [the NESdev forum](https://forums.nesdev.org/viewtopic.php?t=23916), about a chip under a blob of black glue. That person also describes the other two things, and those turned out to be true. The tune of the recording doesn't help with this.
- It's one console. There are versions F, AF, BF and CF of the chip, and [some notes](https://github.com/emu-russia/breaks/blob/master/Docs/Famiclones/ChipFeatures.md) say that the last two have problems with the DPCM.
- How loud a console is depends on its amplifier. In the app, a square alone is as loud as in the 2A03, and the triangle goes down.

What would settle all of it: a small test ROM in each console, recorded with a cable. Each channel alone from volume 15 to 0, a ramp in $4011, and a sine as DPCM, that sounds dirty if the bits are backwards.


In the code: `Um6561Apu.cs`. App tests: `um6561` and `console`.
