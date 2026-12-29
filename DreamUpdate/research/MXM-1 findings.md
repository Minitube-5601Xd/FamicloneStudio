# Former Dawn MXM-1

A mapper of today, made by Former Dawn (Something Nerdy) for their own NES games. It isn't in the app: what is public isn't enough to do it right. It's the first candidate as soon as there is more.

## What is known

From [Expansion Evolution](https://somethingnerdy.com/expansion-evolution/), by its authors:

- 8 mono channels of 8-bit PCM, up to 44.1 kHz. In their games, 4 for effects and 4 for music.
- Each channel changes its speed with a sinc filter of 7 lobes with a Hann window. The table has 2,048 values and takes 1 KB.
- 2 echo buffers.
- A mixer of 14 bits, and then a delta-sigma DAC of 11 bits.
- The loop points are in the header of each sample.

They have also shown "quadDPCM": 4 DPCM streams mixed by a table of 32 KB, all of them at 33,144 Hz, without pitch. That one doesn't need a sound chip.

## What is missing

- The registers.
- How the volume works, and with how many bits.
- The arithmetic of the echo: how it is fed, and where it is rounded.
- The order of the DAC, and how loud all of it is next to the 2A03.

They say that the Verilog will be published later: [Unlocking the NES](https://somethingnerdy.com/unlocking-the-nes-for-former-dawn/). With that, it could be done exactly. Until then anything would be invented.

## It's in the app now (28 December 2026, late)

The text above is the one from before. What changed: two projects, by Zaxnes and YukiNES, studied the emulator that comes with the demo of the game (MesenMXM, demo v3.2). They document the registers, the volume, the echo and how everything is rounded, so there is nothing left to invent for that version. Both are GPL, so we only read them. The code of the app is new.

| | What the emulator does |
|---|---|
| Voices | 8, of signed 8-bit PCM, at 44,100 Hz. A step of 16 bits and a volume of 6 bits |
| Speed | The first 4 can go 4 times faster, up to 176 kHz inside |
| End of a sample | It can't just stop. It has to finish in a loop, even if it's of silence |
| Filter | The last 7 samples, with a table of 1 KB that the game uploads. Of all its positions, only the ones of whole and half samples are used |
| Echo | 2 of them, in 8-bit memory. What comes back is noisy when it's quiet |
| Output | 10 bits. It doesn't clip: if it's too loud, it goes around to the other side |

Checks: 156 cases and the 1,024 positions of the filter, 0 different (`tests/MXM-1 vs its emulator`).

Still not known, or different:

- The chip isn't released, and it can change until then.
- [Its authors](https://somethingnerdy.com/expansion-evolution/) write about 2,048 positions of the filter, a mix of 14 bits and a delta-sigma DAC of 11 bits. The emulator is simpler. The app follows the emulator, because it's the part that can be checked.
- The table of the game belongs to its authors and isn't here. Ours is made from their description, 7 lobes with a Hann window.
- How loud a real board is next to the 2A03.
- The demo wasn't run to compare a whole song.
- [The same article](https://somethingnerdy.com/expansion-evolution/) lists wavetables with loops chosen by the composer among its features. They also say that the mapper would come out before the game, and that they plan to publish its Verilog with a free license like MIT. When that happens, everything here can be checked against the real design. (Read on 29 December 2026.)
