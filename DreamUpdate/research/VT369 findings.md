# VT368 / VT369 sound: what we found

There is no public datasheet. Sources:

- The dump of a Thumbs Up 240-in-1. It has the console's whole sound program and 24 seconds of real ADPCM.
- [zumavt369-disasm](https://github.com/GamingFanboy365/zumavt369-disasm), the disassembly of the game Zuma.
- The emulators [Furbtendulator](https://github.com/FurblandChannel/Furbtendulator), [YukiNES](https://github.com/Yuki001/YukiNES) and [MAME](https://github.com/mamedev/mame).
- The [VT268 programming guide](https://ds0.me/ds/VT268PG_EN_v100.pdf), about a related chip.

## How it works

- A second CPU just for sound (a 6502), with 8 KB of RAM, a timer, a hardware ADPCM decoder, a hardware adder and two 16-bit DACs.
- At each tick of the timer, the program takes the next sample of 4 voices, the decoder multiplies each by its volume, and the program adds them and writes the
  result to both DACs.
- ADPCM frames of 25 bytes: a header, then 48 codes of 4 bits, low half first. The header picks the step size, one of 4 predictors
  (none, last sample, 2 x last - previous, last - half of the previous) and how the step changes in the second half. $FF ends the sample.

## What that dump proves

Run it again: `tests/VT369 vs a real ROM/check.py`.

- The decoder is right. The signal has 8 bits and jumps to the other side if it overflows, so real music must almost never overflow. With the rules of FamiStudio it
  happens 506 times in 194,400 samples. We tried 14 other versions of the rules: 1,574 to 39,831.
- The step table is right, at least the 143 values that the music uses often. We changed each one by +1 and by -1: 286 tries, all of them clearly worse.
- The speed: this console sets the timer to 976 clocks, 11,003 Hz. Zuma uses 1342, 8,002 Hz.
- The mixing depends on the game, because it's software. The emulators skip this when they use their fast mode:

| Program | How it adds the 4 voices |
|---|---|
| Zuma | Only the high byte of each voice, limited to 8 bits |
| 240-in-1 | The 16-bit values, x2, limited. Only the high byte goes to the DAC. The low byte is the last ADPCM byte it read, by accident |

- In both, a voice that ends or stops leaves its last value there, and a sample that loops repeats its last value once and doesn't reset the decoder.

## Real consoles, recorded (new in 1.5.0)

These playlists are real captures. A DAC that holds each sample leaves mirror images of the sound, and their position gives the exact speed.
Scripts and numbers: `tests/VT369 vs real consoles`.

| Recording | Speed 1 | Speed 2 | Speed 2 / speed 1 |
|---|---|---|---|
| [MiWi, Mi-Sports](https://www.youtube.com/watch?v=lRSorlHrBcQ) | 7,947.2 Hz | 10,927.2 Hz | 1.37498 |
| [Reactor](https://www.youtube.com/watch?v=sED5Izmy5Qk) (Vinesauce) | 7,996 Hz (few windows) | 10,995.0 Hz | 1.3750 |
| [MiWi, Mi-Fiit](https://www.youtube.com/watch?v=nShEDS5j1DM) | - | 10,924.1 Hz | |
| [MiWi, Mi-Games](https://www.youtube.com/watch?v=wl-esKKJ73M) | - | 10,929.6 Hz | |
| [MiWi](https://www.youtube.com/watch?v=bCl9WfQwv2E) (Vinesauce) | - | 11,019.8 Hz | |
| The 2 timers we read in the ROMs: 1342 and 976 | 8,001.9 Hz | 11,002.7 Hz | 1.37500 |

- The 2 speeds of FamiStudio exist in real consoles. The ratio is the same within 0.002%, so these games use the timers 1342 and 976.
- The consoles run between 0.7% slower and 0.2% faster than the number on paper. We can't tell if that is the console or the capture.
- No filter: in 2 MiWi recordings the mirror images are only 1.1 dB below a perfect DAC at 10 kHz. The plain sound of FamiStudio is right.
- This says that the MiWi and the Reactor use the same timers as VT369 programs. It doesn't say which chip is inside.
- No speed came out of the [camera video of a 666-in-1](https://www.youtube.com/watch?v=DrGuZalDV2I) or of the 2 DreamGear videos (too noisy, and people talk over them).
  we also looked for the samples of that dump in the first one and in one of the others. No match.

### Lexibook consoles (new in 1.5.1)

From the 2 videos of the JG7800, and one more:

| Recording | Speed | What it is |
|---|---|---|
| [JG7800](https://www.youtube.com/watch?v=SZn7h4YsICY) (ThePizzaByte) | 13,857.8 Hz | Timer 768 with the clock of a PAL console: 13,855.1 Hz on paper |
| The same | 7,917 and 6,025 Hz | Speeds of the normal DPCM in PAL. Not the ADPCM |
| [JG7800](https://www.youtube.com/watch?v=-gLP869g8Qs) (Vinesauce) | 13,834 to 13,877 Hz | The same speed, with voices on top |
| [Compact Cyber Arcade](https://www.youtube.com/watch?v=_nrKeajc8gw) | about 13,972 Hz, weak | The timer 768 in NTSC would be 13,982.6 Hz |

- The JG7800 is a VT369 console, according to [NESdev](https://www.nesdev.org/wiki/NES_2.0_Mapper_424).
- So the timer counts the clock of each region. FamiStudio used the NTSC one in PAL projects. Corrected in 1.5.1.
- The timer 768 was already one of the 4 speeds of FamiStudio. Now there is a console that uses it.
- The videos of the [Orb 240-in-1](https://www.youtube.com/watch?v=HnS7dm2H8Mk), the console of that dump, still don't give any clear speed. The decoder is not compared with the sound of a real console yet.

### VT389

The DreamGear DGUN-2572 has been dumped. MAME has it [under its VT369 driver](https://github.com/mamedev/mame/commit/d9d53e4ed13d9da6b6c0c2b402c74e3d69a8c0f5), and it doesn't boot there yet.
A post in the [BootlegGames forum](https://bootleg.games/BGC_Forum/index.php?topic=3505.0) says that it's a VT389. We found nothing about how the sound of a VT389 could be different.

## In FamiStudio

Project properties > Expansions: "VT369 sample rate" and "VT369 mixing" (16 bits, 8 bits like Zuma, 8 bits x2 like the 240-in-1).
Projects saved before this keep the 16-bit mixing, so they sound the same.

## A small discovery

The emulators use a table of 256 values, copied from the chip's behaviour. All 256 are just `round(code x step size)`, code from -8 to 7, with 16 step sizes:

13.92, 13.0, 10.72, 8.85, 6.72, 5.52, 4.52, 3.76, 2.91, 2.4, 2.0, 1.6, 1.23, 1.0, 0.85, 0.72

(known to about 1%, any value in that range gives the same table). We haven't seen this written anywhere else.

## Checks

- 960,000 random samples against Furbtendulator's decoder, all 4 predictors and all 256 table values: 0 different.
- 480,000 ticks of the 2 mixing programs, with random notes, volumes, stops and loops, against a version written line by line from their machine code: 0 different.

## Another 240-in-1, with about 190 sound programs (new in 1.7.1)

The dump `240in1ar.zip` has one file, `mw-106-2g.u3`: 128 MB, CRC C46D2CA9. It writes to $4162 (where the main CPU starts the sound CPU) 221 times, and most games bring their own copy of a sound program. Script: `tests/VT369 vs a real ROM/mixers.py`.

| How it adds the 4 voices | Copies |
|---|---|
| 16 bits, x2, limited to 16 bits. Both bytes go to the DAC | 174 |
| The same idea with other code, and the result in $1840-$1842 | 16 (14 + 2) |
| No ADPCM: the CPU mixes 3 voices of bytes into a ring buffer at $1980 | 22 |

The code of the 174: it flips the top bit of each voice, so they are never negative, adds them in 24 bits, shifts left once, and if the result doesn't fit it writes $7FFF or $8000. As a formula, clamp(2 x sum).

- I ran those bytes of the ROM in a small 6502 with 100,000 random groups of 4 voices, 31,178 of them over the limit, against the formula: 0 different, in the 2 versions. Script: `run_mix.py`, same folder.
- There are 2 versions. 114 copies write 0 in the 4 results at the start of each interrupt, so a voice that ends goes back to silence. The other 60 don't, and the last value stays there, like in Zuma and in the first 240-in-1.
- A sample that loops: in the first version it is silent for 1 tick. The decoder isn't reset.
- Before, the app had "16 bits" without the x2, as the emulators do, and no program of a game does that. That option stays for the old songs, and the new one is "16 bits, x2", with the rules of the 114.
- Their timers: $FAC2 (1342 clocks, 8,002 Hz) 177 times, and $FC30 (976 clocks, 11,003 Hz) 20 times. In the other 58 places the value isn't a constant. They are the first two speeds of the app. The program of the ring buffer uses $FE41 (447 clocks, 24,024 Hz).
- The programs read each ADPCM byte twice, until 2 reads agree. It must be to not catch the bus in the middle of a change. It doesn't change the sound.

So of all the mixing programs seen until now, the most common one is this.

## The new file of MAME, and one more video (new in 1.7.1)

- `nes_vt369_vtunknown_soc.cpp` (MAME, in `VT32 research/MAME`, by David Haywood, BSD-3) agrees with the app: 4 voices, DACs of 16 bits, and the adder wraps. It lists the timer of several consoles: denv150 $FC30, tetrtin $FF18, lxcmcysp $FD00, rtvgc300 $FAC0, red5mam and dgun2593 $FAC2, nubsupmf $FD61. The app already has 1342, 976, 768 and 671.
- [-mgGNaDQ1HE](https://www.youtube.com/watch?v=-mgGNaDQ1HE), a 240-in-1 in front of a camera. I looked for the 194,400 samples of the dump in its sound, at 11,003, 10,950, 11,050 and 8,002 Hz. The best match is 0.13 to 0.15, and by chance you get 0.10. So nothing.

## Not known

- The speeds and the lack of a filter are confirmed with recordings, but the decoder was only checked with the dump. In 1.4.1 we looked for the speed of the chip in 17 videos of mini arcades and Lexibook consoles, and in 11 of them for the
  samples of that dump. Nothing clear came out, because they were recorded with a microphone or use other sounds.
- The video [Cube Tech's VT369 Hack Games](https://www.youtube.com/watch?v=QOTEH332jhw) is very clean and plays at 8,002.4 Hz, the same as our 8,002 Hz (timer 1342).
  But it's an emulator, so it only confirms what the games ask for.
- When the sum of the voices doesn't fit in 16 bits, the adder of the 240-in-1 wraps in MAME and in YukiNES. Nobody has proven it on the chip.
- The loudness against the NES channels depends on each console's circuit. We used the level of the DPCM channel.
