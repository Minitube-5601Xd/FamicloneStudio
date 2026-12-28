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
