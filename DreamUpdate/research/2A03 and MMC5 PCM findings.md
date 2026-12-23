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

## Not known

It was never played on a real console. If you have a flash cartridge, `demos/PCM Demo/7-bit PCM demo.nes` is ready to try.
