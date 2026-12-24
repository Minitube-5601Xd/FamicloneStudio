# VT32 sound: what we found

The VT32 came after the VT02 / VT03 and before the VT368 / VT369. No public datasheet explains its sound.
Until version 1.4.0 everything came from one emulator author. Now there is evidence from 4 real consoles, and it corrected the emulation.

## What changed in 1.4.1

| | Emulators, and FamiStudio 1.4.0 | Real consoles, and FamiStudio 1.4.1 |
|---|---|---|
| Channel 1 | 111 cycles, 16,124 Hz | 107 cycles, 16,727 Hz, set by $4010 |
| Channel 2 | 111 cycles, 16,124 Hz | 112 cycles, 15,980 Hz, set by $4032 |

Each channel has its own rate register, and both count one cycle more than the number written: $4010 = $0C means 106 in the DMC table and plays at 107,
$4032 = 111 plays at 112.

## Evidence 1: the sound program of a real console (NX-85)

From the dump of an NX-85 console. Its menu has a small sound driver at $7D50E of the ROM. The opcodes are XORed with $A1:
`python -I dis_vt32.py file.nes 7D50E 7D660` in `tests/VT32 vs a real console`.

- Channel 1 (music): writes $4031 = $80, then the address, then bit 4 of $4033. Its rate comes from $4010. It never writes $4032.
- Channel 2 (effects): writes $4038 and $4032, then the address, then bit 3 of $4033. It never writes $4010.
- It has a table of values for $4032: 111, 222, 105, 94, 84, 79, 70, 63, 56. That is a do-re-mi scale, so $4032 is a speed and not a volume, as the
  [NESdev page](https://www.nesdev.org/wiki/NES_2.0_Mapper_296) says. The same page does say that the rate comes from $4010, and that is right for channel 1.
- 3 samples in the ROM: music (107,397 bytes) and 2 effects (3,021 and 22,021 bytes). They are 8-bit PCM and end with $FF.
- This console never plays them: the calls are disabled in its program. That is why no NX-85 video on YouTube has this music. We compared 6.

## Evidence 2: recordings of 3 other consoles

A DAC that holds each sample leaves mirror images of the sound above it. Their position gives the exact speed of the chip.

| Recording | Channel 1 | Channel 2 |
|---|---|---|
| [FC Pocket 472-in-1](https://www.youtube.com/watch?v=6i2-HPZqOoM) | 16,728 Hz, in 81 of 81 windows | 15,979 Hz, 68 menu sounds |
| [FC Pocket, a review](https://www.youtube.com/watch?v=LGfcZ3C--88) | 16,727 Hz | 15,980 Hz, 65 menu sounds |
| [RS-20](https://www.youtube.com/watch?v=NmPdECr8Trg) | 16,727 Hz | 15,965 to 15,988 Hz, 21 menu sounds |
| 107 and 112 cycles would give | 16,726.9 Hz | 15,980.1 Hz |

- 16,124 Hz (111 cycles for channel 1) doesn't stand out in any of them.
- The music loops every 429 frames at 60 Hz. With PAL frames the number isn't whole, so these consoles are NTSC.
- The measuring tool was tested first: 4 known speeds, compressed like YouTube does, came back within 0.6 Hz.
- 8 more recordings had too much noise or compression to tell.

## How it works

| Register | What it does | How sure |
|---|---|---|
| $4012, $4035, $4036 | Address of the sample, in units of 64 bytes | Sure, driver |
| $4010 | Rate of channel 1, table of the DMC, plus 1 cycle | Sure for $0C |
| $4032 | Rate of channel 2, in CPU cycles, plus 1 | Sure for 111 |
| $4033 | Bit 7 PCM, bit 6 ADPCM, bit 4 plays channel 1, bit 3 plays channel 2 | Sure. The Lexibook writes $50 for ADPCM |
| $4014 (read) | Bit 0 channel 1 is playing, bit 1 channel 2 | Sure, driver |
| $4031, $4038 | The games write $80 before each sample. Volume, or where the DAC starts? | Not known |

- PCM: 8 bits, unsigned. $FF ends the sample. Sure.
- ADPCM (corrected in 1.6.0): IMA with 3 changes: the value has 12 bits (not 16), the step index goes up by 1, 2, 4 or 6 (not 2, 4, 6 or 8), and the table stops after 57 steps, at 1,552 (not 89). $00 $00 $FF ends the sample.
  Checked with the samples of a real console, see "Solved in 1.6.0".

## In FamiStudio

Expansion "V.R. Technology VT32": 2 channels, ADPCM or PCM. In Project properties > Expansions you can pick the speed of channel 1 / channel 2:

| Option | $4010 | $4032 | |
|---|---|---|---|
| 8,325 / 8,026 Hz | $07 | 222 | Written by the menu of the NX-85 |
| 11,117 / 11,117 Hz | $09 | 160 | Possible, not seen |
| 16,727 / 15,980 Hz | $0C | 111 | The one of the games |
| 21,056 / 21,056 Hz | $0D | 84 | Possible, not seen |

Projects saved with 1.4.0 open normally. Notes, pitch and loudness stay the same: with "Alarm for Tapeworms", the VT32 channels are 0.997 alike and the others are identical.
In PAL it uses the same numbers of cycles, because [no known clone has the PAL table](https://www.nesdev.org/wiki/CPU_variants).

## Checks

- 60 random runs with a different speed in each channel, 1,159,024 values, against a separate version of the rules: 0 different.
- Tuning error 0.10 cents at most, NTSC and PAL, 4 speeds, both formats.

## Looked at again for 1.5.0

- We searched the dumps for any program that writes to $4031-$4036, also with scrambled opcodes. Only the driver of the NX-85 does, and it plays PCM. Still nothing that uses ADPCM.
- December 23: Furbtendulator's code names a game, "Got On" (it writes $4037 at the start), and says how ADPCM samples "seem" to end. So its author probably saw a game with ADPCM. Which console has it isn't known.
- The emulator smooths the sound of this chip with a very strong filter at half of the rate. The real consoles don't: their mirror images are there. FamiStudio never had that filter, and that's right.

## Looked at again for 1.5.1

- The FC Pocket video is the first one of the table above. With a better tool: 16,727.8 Hz in 182 of 182 clear windows. In pieces of 0.6 seconds the clock never jumps.
- It has no filter: the mirror images are 0.6 to 1.4 dB under a perfect DAC up to 19 kHz.

## Solved in 1.6.0: the ADPCM

The dump of a Lexibook console has what was missing for 3 versions: 1,896 ADPCM samples and the program that plays them.

- The program writes the address to $4012, $4035 and $4036, $0C to $4010, $80 to $4031, and $50 to $4033, that is "ADPCM, channel 1". It stops with $10 in $4039.
- A sample starts and ends in silence, so with the right rules the decoder has to come back to 0 at the end. That checks the rules without any emulator:

| Rules | Samples that end in silence, of 1,896 |
|---|---|
| 57 steps, up to 1,552 (the app since 1.6.0) | 1,862 |
| 56 steps | 1,342 |
| 58 steps | 1,475 |
| 59 steps | 1,480 |
| 89 steps, like IMA (the app until 1.5.4) | 1,463 |
| 57 steps, but with the index of IMA | 23 |

- The end mark is $00 $00 $FF. 150 of the samples have $00 $FF in the middle, so the old mark would have cut them.
- With your samples you will hear little difference: only the loud and sudden parts change. Projects open normally.
- Scripts: `tests/VT32 vs a real console/adpcm_rules.py` and its results.

The registers come from the work of NewRisingSun (NintendulatorNRS) and of the author of Furbtendulator, who are two different people.

## Looked at again for 1.6.0

- A video of the Orb console, `3pecnBCTQNI`. At 9:35 there are samples, but the console is out of the picture, the sound comes from the microphone of the camera, and we couldn't find out which game it is. We compared 9:20 to 10:40 with the video of "Got On" (`gjPjSXyaILk`, an emulator) and they aren't the same.
- "Got On" was the best lead: Furbtendulator names it next to the registers of the VT32. It isn't needed anymore.
- Correction: we said that NewRisingSun is the one to ask about those comments. He isn't. NewRisingSun says [in the forum](https://forums.nesdev.org/viewtopic.php?t=26879) that they have nothing to do with Furbtendulator: it's somebody else's fork of an old version of NintendulatorNRS.

## Not known

- Nobody has recorded a console that plays ADPCM, so its decoder is checked with data and not with sound.
- How loud it is next to the NES channels. We used the level of the DPCM channel.
- If $4031 / $4038 are volumes. The games only write $80.
- "Plus 1 cycle" is measured at one speed per channel. For the others we assume the same.
