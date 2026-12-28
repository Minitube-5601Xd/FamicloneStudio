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
