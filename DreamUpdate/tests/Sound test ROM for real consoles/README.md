# Sound test ROM

`famiclone-sound-test.nes` plays 100 known sounds, one after another, for about a minute. Record it from any NES, Famicom or famiclone, and `check.py` tells you what that console does differently.

It's for people who have the hardware, because I don't.

## Play it and record it

1. Put the ROM in a flash cart (Everdrive, PowerPak) or in an NROM board. It's a plain 40 KB ROM without mapper.
2. The screen says NTSC, PAL or Dendy, and the name of each sound.
3. Record it with a cable from the AV output, not with a phone in front of the TV. WAV or FLAC, 44.1 or 48 kHz, no volume changes and no "enhancements". It starts with 3 beeps and ends with 2. Record all of it, it repeats by itself.
4. In a computer with Python 3 and numpy: `python check.py recording.wav`

If you want to share it, open an issue in [the repository](https://github.com/Minitube-5601Xd/FamicloneStudio/issues) with the recording, and the model of the console and of its chip if you can see it.

## What it finds out

- NTSC, PAL or Dendy, the exact speed, and if it's in tune.
- If the 25% and 50% squares are swapped, like in the UA6527P.
- If the DPCM reads its bits backwards, like people say about the UM6561.
- If the 7-bit DAC is curved like the one of a NES, or a straight line.
- If the channels push each other down when they play together. In a NES they do.
- If there is a second sound chip, the one of the VT02 and its family, with its 8-bit PCM.
- How loud each of the sounds is, next to `reference.tsv`.

## Is the test itself right?

- The reference comes from the emulator Mesen 2 as an NTSC NES. Every write to the sound registers was checked with a log: the 100 steps, at their time, with their value.
- In PAL, 0 of the 95 sounds are more than 1.5 dB away from that reference.
- It was also given a fake clone (swapped squares and DPCM backwards) and it found both. A quiet and muffled MP3 can still be read.
- The part of the VT02 can't be heard in Mesen, so only its writes were checked.
- It was never run on a real console. If you do it, you are the first one.

`build.py` makes the ROM, without any other program. `steps.tsv` is the list of sounds.
