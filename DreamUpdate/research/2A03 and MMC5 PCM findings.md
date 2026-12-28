# 7-bit PCM of the 2A03 and 8-bit PCM of the MMC5

Both work the same way: there is a DAC that the program can write directly, and it plays a sample if you write fast enough and on time.

| | 2A03 | MMC5 |
|---|---|---|
| Register | [$4011](https://www.nesdev.org/wiki/APU_DMC), 7 bits | [$5011](https://www.nesdev.org/wiki/MMC5_audio), 8 bits |
| Used by | Many games | Shin 4-Nin Uchi Mahjong |
| The value 0 | A normal value | Not allowed: the chip ignores it, so 1 is the lowest |
| Mixing | Shares the output with the triangle and the noise. They push each other | Its own output, no pushing |
| The other way | - | The chip can also catch the bytes while the CPU reads them ($5010 bit 0). FamiStudio doesn't use it |

## In FamiStudio

- In the app, WAV, MP3 and video: perfect timing.
- In NSF and ROM: 1 program feeds both. The CPU has to stop for 13-27% of every frame to play the rest of the song, and that makes a soft buzz at 60 Hz. Real games have the same problem.
- The proof: 0 wrong samples of 4,506,252, running the exports in an emulator that counts cycles. See `tests/MMC5 PCM in NSF and ROM`.

## Compared with a real console (1.7.0)

[rainwarrior's hardware tests](http://rainwarrior.ca/projects/nes/swap_tests.zip), from the topic [Famicom expansion hardware recordings](https://forums.nesdev.org/viewtopic.php?t=8639). `mmc5_test_2` plays the same 256 bytes through $4011, $5011 and the reading mode of the MMC5.

| | Result |
|---|---|
| Speed of its loop | 24.190 times per second. The program says 24.190 |
| $4011 against the app | 99.87% the same |
| $5011 against the app | 99.90%, in both modes. 6% of the samples are left out, because the recording runs out of range there |
| Curve of $4011 | Half of the value gives 0.57 of the level. The formula of the app gives 0.59 |
| Curve of $5011 | Straight |
| $00 in the MMC5 | Ignored. If it counted, the match would go down to 96% |
| Polarity of the MMC5 | Upside down next to the 2A03, squares and PCM |
| Loudness, $5011 = $7F against $4011 = $7F | 0.8 times. The app had 1.3 until 1.6.1 |
| When it turns on | The DAC of the MMC5 seems to start at $FF, like the wiki says |

Test: `tests/2A03 and MMC5 PCM vs a real console`.

## Not known

The exports of FamicloneStudio were never played on a real console. If you have a flash cartridge, you can export a ROM from FamiStudio and try it.
