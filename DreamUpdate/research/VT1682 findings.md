# VT1682: what we found

From its manuals (the Programming Guide V1.5 is the useful one).

It can't run NES games. It's a new console from the same company, with a main CPU, a second CPU only for sound, and other graphics.

- Sound CPU: a 6502 at 21.48 MHz (NTSC) or 26.60 MHz (PAL), with 4 KB of memory shared with the main CPU.
- 2 timers, a multiplier and a divider.
- 2 DACs of 12 bits for audio, left and right ($2118 to $211B), and a digital output (I2S).
- No sound channels at all. The program of each game makes the sound. Most games use the same decoder as the 3-bit ADPCM chip
  (see [3-bit ADPCM](3-bit%20ADPCM%20findings.md)), says the source code of Furbtendulator.

## Is it useful for FamiStudio?

As an expansion, no: there is no fixed "VT1682 sound" to copy. But it helps with the VT369, which has no manual. Its sound CPU works the same way
(timer, shared memory, DACs written by the program), so this is the closest thing to an official confirmation of how we emulate the VT369.

## A real program, read (28 December 2026)

The dump `miwi2_16` ([MAME](https://github.com/mamedev/mame/blob/master/src/mame/nintendo/vt1682.cpp) has it with the VT1682 consoles) has a sound program that can be read:

- The timer of the sound CPU sets the speed: 21,477,272 / 1,926 = 11,151 Hz. In PAL, 26,601,712 / 2,386 = 11,149 Hz.
- 2 voices of 3-bit ADPCM. One goes to the left DAC and the other to the right one, only with the 8 high bits.
- Each voice has a ring of 128 bytes, 16 frames, that the main CPU fills.
- The decoder is the one of our 3-bit ADPCM chip, number by number. See `3-bit ADPCM chip research`.

So the sentence of Furbtendulator is right, at least for this one.
