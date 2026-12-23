# VT32 sound: what we found

The VT32 came after the VT02 / VT03 and before the VT368 / VT369. No public datasheet explains its sound.
Until version 1.4.0 everything came from one emulator author. **Now there is evidence from 4 real consoles**, and it corrected the emulation.

## What changed in 1.4.1

| | Emulators, and FamiStudio 1.4.0 | Real consoles, and FamiStudio 1.4.1 |
|---|---|---|
| Channel 1 | 111 cycles, 16,124 Hz | **107 cycles, 16,727 Hz**, set by $4010 |
| Channel 2 | 111 cycles, 16,124 Hz | **112 cycles, 15,980 Hz**, set by $4032 |

Each channel has its own rate register, and both count one cycle more than the number written: $4010 = $0C means 106 in the DMC table and plays at 107,
$4032 = 111 plays at 112.

## Evidence 1: the sound program of a real console (NX-85)

From the dump of an NX-85 console. Its menu has a small sound driver at $7D50E of the ROM. The opcodes are XORed with $A1:
`python -I dis_vt32.py file.nes 7D50E 7D660` in `tests/VT32 vs a real console`.

- Channel 1 (music): writes $4031 = $80, then the address, then bit 4 of $4033. Its rate comes from $4010. It never writes $4032.
- Channel 2 (effects): writes $4038 and $4032, then the address, then bit 3 of $4033. It never writes $4010.
- It has a table of values for $4032: 111, 222, 105, 94, 84, 79, 70, 63, 56. **That is a do-re-mi scale**, so $4032 is a speed and not a volume, as the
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
| $4033 | Bit 7 PCM, bit 6 ADPCM, bit 4 plays channel 1, bit 3 plays channel 2 | Sure, except the ADPCM bit |
| $4014 (read) | Bit 0 channel 1 is playing, bit 1 channel 2 | Sure, driver |
| $4031, $4038 | The games write $80 before each sample. Volume, or where the DAC starts? | Not known |

- **PCM**: 8 bits, unsigned. $FF ends the sample. Sure.
- **ADPCM**: IMA with 2 changes: the value has 12 bits (not 16), and the step index goes up by 1, 2, 4 or 6 (not 2, 4, 6 or 8). $00 $FF ends the sample.
  **Only from [Furbtendulator](https://github.com/FurblandChannel/Furbtendulator).** The NX-85 never uses it, so we couldn't check it.

## In FamiStudio

Expansion "V.R. Technology VT32": 2 channels, ADPCM or PCM. In Project properties > Expansions you can pick the speed of channel 1 / channel 2:

| Option | $4010 | $4032 | |
|---|---|---|---|
| 8,325 / 8,026 Hz | $07 | 222 | Written by the menu of the NX-85 |
| 11,117 / 11,117 Hz | $09 | 160 | Possible, not seen |
| **16,727 / 15,980 Hz** | $0C | 111 | The one of the games |
| 21,056 / 21,056 Hz | $0D | 84 | Possible, not seen |

Projects saved with 1.4.0 open normally. Notes, pitch and loudness stay the same: with an older song, the VT32 channels are 0.997 alike and the others are identical.
In PAL it uses the same numbers of cycles, because [no known clone has the PAL table](https://www.nesdev.org/wiki/CPU_variants).

## Checks

- 60 random runs with a different speed in each channel, 1,159,024 values, against a separate version of the rules: 0 different.
- Tuning error 0.10 cents at most, NTSC and PAL, 4 speeds, both formats.

## Looked at again for 1.5.0

- We searched the dumps for any program that writes to $4031-$4036, also with scrambled opcodes. Only the driver of the NX-85 does, and it plays PCM. **Still nothing that uses ADPCM.**
- The emulator smooths the sound of this chip with a very strong filter at half of the rate. The real consoles don't: their mirror images are there. FamiStudio never had that filter, and that's right.

## Looked at again for 1.5.1

- The FC Pocket video is the first one of the table above. With a better tool: 16,727.8 Hz in 182 of 182 clear windows. In pieces of 0.6 seconds the clock never jumps.
- It has no filter: the mirror images are 0.6 to 1.4 dB under a perfect DAC up to 19 kHz.

## Not known

- The ADPCM mode has never been compared with a real console. **A dump of a VT32 game that plays ADPCM would settle it.**
- How loud it is next to the NES channels. We used the level of the DPCM channel.
- If $4031 / $4038 are volumes. The games only write $80.
- "Plus 1 cycle" is measured at one speed per channel. For the others we assume the same.
