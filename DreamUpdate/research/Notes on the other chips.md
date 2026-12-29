# Notes on the chips without a folder

The status of all of them is in `CHIPS.md`. These are the details.

The chips with a folder of their own: 2A03 and MMC5 PCM, 3-bit ADPCM, Asder PC-95, City Fighter IV, DRIPGAME, LPC speech, UM5100, M50805, MSM6585, uPD7756C, VT02, VT16, VT32, VT369, VT1682, WR550400, YM2413, and the CPUs of the famiclones.

## Rainbow (mapper 682)

[Manual](https://github.com/BrokeStudio/rainbow-net/blob/master/NES/mapper-doc.md). 2 pulses and 1 sawtooth, the same as the VRC6 without its frequency scaling register.
It can also give the mix to the CPU as 6-bit samples at $4011, for consoles without expansion audio.

## Speech chip of the Asder / LittleCom PC-95

Solved, and in FamiStudio since 1.5.4. See `Asder PC-95 research`.

## Pirate speech chips

- WR550400 and WR550402: solved, and in FamiStudio since 1.5.1. See `WR550400 and WR550402 research`.
- HT2880: Krzysiobal found one in the light gun of a clone console, and compares it with the WR chips. It only makes tones, and it has nothing to do with them.
- UM5100: it has its own folder now, with its datasheet and the drawing of its board.
- Air Blaster 14-in-1 ([mapper 600](https://www.nesdev.org/wiki/NES_2.0_Mapper_600)): a chip of effects. The game writes a number in $4026, bits 2 to 7.
  It's a separate chip: the [console itself](https://www.nesdev.org/wiki/UM6576/UM6578) (UM6578) only has the normal NES sound.
  There is a real recording: [the video of pyrite](https://www.youtube.com/watch?v=NKHdu0a4PAg) (the logo at the start, 99 Layers, and Shark from 1:58 to 3:47). Measured in it:
  - It plays 6,276 samples per second, with no filter. Each step of its DAC can be seen, so the sounds can be recovered almost clean.
  - The jumps between steps have all sizes, so it isn't a coarse DAC of 4 or 5 bits. The bottom of the wave is cut flat, maybe by a transistor of the board.
  - About 12 sounds are repeated in the video, and there are some more that we only found once.
  - Not known: the name of the chip, and how it stores the sounds (PCM or ADPCM). That needs a dump, so it isn't in the app.
  - The scripts are in `tests/Air Blaster effects chip`.

## Dumps that were checked

We looked in all of them for sound programs:

| Dump | What it has |
|---|---|
| NX-85 | VT32 driver and samples |
| Mini arcade (Thumbs Up, alternative dump) | VT02 PCM driver |
| 240-in-1 | VT369 sound program |
| Arcade Zone Legami | Almost the same as the mini arcade (99%) |
| CyberArcade, Lexibook, LetsPlay, red console | Consoles of the VT family without sample sound |

## More files and videos (new in 1.7.1)

- Miracle Piano: only documents. The sounds are in the keyboard, not in the cartridge, and there is no public dump of its sample ROM. Without that there is nothing to emulate.
- MSP50X33 and LH-2: patents and a data sheet of the grandchildren of the TMS5220. Good leads, but I haven't seen them in any NES cartridge.
- The complete OKI book of 1994 has the same 10 pages about the MSM6585 that we already used.
- `m50805serialrom.txt` is only the content of the ROM. There is no recording to go with it, so it can't settle the last bit of the multiplier of the M50805.
- `TMS5220_FPGA` and `tms5220.cpp`: the FPGA project includes copies of the files of MAME, that the app is already compared with.
- Videos: Z1b0M-MEAZ0 and JQAy6_ZLE3c were already our references for the MSM6585 and the uPD7756C. vVcsaHgMEHI is Former Dawn's hardware, see `Former Dawn MXM-1 research`. TDbhu6-lrrQ is a game of Moero!! Pro Yakyuu, and I haven't measured it.

## The expansions of FamiStudio, against real cartridges (new in 1.7.1)

FamiStudio already had these, and we had never checked them. The numbers and how to repeat them are in `tests/Expansion levels vs real cartridges` and `tests/5B vs a real console`.

- Loudness: there is a [survey in the NESdev forum](https://nesdev.nes.science/f2/t17741.xhtml) where rainwarrior and James-F measured their cartridges. The FDS of the app is 4.9 dB too quiet, the 5B 1.8, and the VRC6 1.6 too loud. The VRC7, the MMC5 and the N163 are fine. The mixer has a button that sets the measured volumes.
- N163: every cartridge has its own resistors, from 11 to 19.5 dB above a square. There is no single right number.
- 5B: a [recording of a real one](http://rainwarrior.ca/projects/nes/swap_tests.zip) plays the same as the app: pitch, envelopes, noise. The only difference is its amplifier, that [squashes the loudest sounds](https://nesdev.nes.science/f2/t17745.xhtml) a little.
- VRC7: its 15 instruments are the ones read from the chip.
- The recordings of songs (Lagrange Point, Rolling Thunder) weren't compared note by note: without the dump of the game we can't know what they play.
