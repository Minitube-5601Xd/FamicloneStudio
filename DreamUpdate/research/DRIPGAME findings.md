# DRIPGAME: the sound of a homebrew mapper

In FamiStudio since 1.5.4. Quietust designed this mapper for the NES version of the game Drip, on a programmable chip (FPGA). NES 2.0 [mapper 284](https://www.nesdev.org/wiki/UNIF/UNL-DripGame).

Everything comes from [the document of its designer](https://www.qmtpro.com/~nes/drip/dripmap.txt) (2006).

## What it does

| | |
|---|---|
| Channels | 2, of 8-bit PCM |
| Samples | The CPU writes them, to a buffer of 256 bytes per channel. $80 is the middle |
| Rate | A period of 12 bits, in CPU cycles. A change waits for the end of the current sample |
| Volume | 4 bits. It works at once, also in the middle of a sample |
| When the buffer is empty | The channel goes silent |

Its volume isn't a multiplication. Of every 16 CPU cycles, the sample is there for "volume + 1", and the rest is zero. That is too fast to hear, so what is left is the average: volume 5 is 6/16, and volume 0 is 1/16, not silence.

## In the app

- The volume track and the volume envelopes work with samples. Only this chip and the VT369 can do that.
- Option "once per frame": a program that fills the buffer once per frame can't play more than 256 samples per frame, that's 15,297 Hz. With the timer of the mapper it could be more often, and that's the other option.

## What isn't known

- How loud it is next to the 2A03. The document doesn't say, and we found no recording. In FamiStudio each channel is as loud as the DPCM. Change it in the mixer.
- In [a forum post](https://forums.nesdev.org/viewtopic.php?p=16910) he describes the volume as a multiplier. The document gives more detail, so we followed the document. The difference would be the volume 0.
- Looked at again for 1.7.0. The emulators, against a full DPCM channel: the one of the designer plays each channel 2.5 dB louder, NintendulatorNRS 2.3, puNES 2.7 and Mesen 2 12 dB. Ours is at 0. It's a matter of taste until somebody builds a cartridge: we found no trace of a real one.
- The volume of the designer's own emulator is also (volume + 1) / 16, like ours.
- The document says "cycles per sample". His emulator waits one cycle more, that's 15 cents at a period of 117. The app follows the document.
