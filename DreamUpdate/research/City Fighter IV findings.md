# The 4-bit DAC of City Fighter IV

In FamiStudio since 1.5.3, as "4-bit DAC (City Fighter IV)". A pirate version of Street Fighter with voices ([mapper 266](https://www.nesdev.org/wiki/NES_2.0_Mapper_266)).

## The board

The CPU writes 4 bits to $980C. A PAL chip keeps them, and 4 resistors turn them into sound. The drawing is from krzysiobal, who [took a real cartridge apart](https://forums.nesdev.org/viewtopic.php?t=21522).

| Bit | Resistor | Part of the sound |
|---|---|---|
| 3 | 510 | 52.7% |
| 2 | 1,000 | 26.9% |
| 1 | 2,000 | 13.5% |
| 0 | 3,900 | 6.9% |

- They aren't an exact 8-4-2-1, so the 16 levels aren't even. FamiStudio uses the real ones.
- There is a capacitor, and he couldn't read its value ("?"). It rounds the steps.
- The picture of the wave on NESdev is from the cartridge that he rebuilt, with other resistors and without the capacitor. The real one doesn't look like that.

## The video that was the key

[Famiclone Tests, by 8bitSRMD](https://www.youtube.com/watch?v=kEYjZFWpj_c), has a real cartridge in 5 consoles:

| Console | Speed of the voices |
|---|---|
| Famicom with AV mod | 3,609 to 3,616 Hz |
| AV Famicom | 3,598 to 3,600 Hz |
| Dendy Junior 2 (PAL clone) | 3,548 to 3,555 Hz |

- 3,605 samples per second, 496.5 clocks of the CPU each. The wave of the rebuilt cartridge says 3,608.
- The capacitor is about 0.33 uF (between 0.22 and 0.47), from the shape of the treble in the 2 Famicoms. It cuts from 1,840 Hz.
- Why the voices are so loud: they aren't. They are as loud as the music of a normal cartridge. But this cartridge turns the sound of the console down to 3 - 5%, so everything else almost disappears.
  In FamicloneStudio it doesn't happen by itself. If you want it, turn down the 2A03 in the mixer.
- By how much? The schematic says 19 to 21 dB, and the 3 - 5% of the video is 28 dB. We trust the schematic more (1.7.0), because a video has its own volume and compression. So start with -20.

## In FamiStudio

- 5 speeds: the one of the game, and 5,249, 7,990, 11,186 and 15,980 Hz. No game uses those, but the timer of the cartridge can do them.
- With the capacitor, or the DAC alone.
- Checked: levels, speeds and filter are within 0.03 dB and 0.1% of the calculation, NTSC and PAL.
- The speech recognizer of Windows understands 23 of 60 digits through it. In the TMS5220, 55. So yes, it's as bad as in the video.

## Against the emulators

We read the source of 3 of them:

| Emulator | Speed | Levels | Filter |
|---|---|---|---|
| [puNES](https://github.com/punesemu/puNES/blob/master/src/core/mappers/mapper_266.c) | A real VRC4 timer, right | 16 even ones | 2,000 Hz, very steep |
| [FCEUX](https://github.com/TASEmulators/fceux/blob/master/src/boards/cityfighter.cpp) and [Mesen 2](https://github.com/SourMesen/Mesen2/blob/master/Core/NES/Mappers/Unlicensed/CityFighter.h) | Another timer, too slow says NESdev | Even ones, sent to $4011 | None |
| FamiStudio | 3,605 Hz, measured | The ones of the resistors | 1,840 Hz, a single capacitor, measured |

puNES is good. We found its filter after we measured ours, and both are close, so it's one more clue that the capacitor is right. What FamiStudio adds is the uneven levels and the shape of a real capacitor.

## Photos of the original board (new in 1.7.1)

- The colours of the resistors can be read: R1 510, R2 1 k, R3 2 k, R4 3.9 k and R5 1 k. The same as in the drawing, so the 16 levels of the app are right.
- There is one more in the back, 10 k, between the 2 audio pins of the cartridge.
- The logic chip is an AMI 18CV8PC-25.
- The value of the capacitor can't be seen in any of the photos. In the app it's still the one that I measured in the recording.

## What isn't known

The exact capacitor. Someone with the cartridge could measure it in a minute.
