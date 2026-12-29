# The 3-bit ADPCM chip: what we found

A chip under a black blob, and nobody knows its name. In FamiStudio it's called "3-bit ADPCM (Taikee TK-8007)", after the console and not after an invented name.
It makes most of the sound of the Taikee TK-8007 consoles ([mapper 419](https://www.nesdev.org/wiki/NES_2.0_Mapper_419)) and of the cartridge NJ033,
Shin Samurai Spirits ([mapper 163](https://www.nesdev.org/wiki/INES_Mapper_163)).

## Compared with a real console (new in 1.5.0)

Recording: [Doctor Eeg, 2015](https://www.youtube.com/watch?v=prkvfJd8mSI). The same game in an emulator: [clip](https://www.youtube.com/watch?v=H84KChJR19s).
We lined up the same sounds in both. Scripts: `tests/3-bit ADPCM vs a real console`.

| Question | Answer | How sure |
|---|---|---|
| Are the decoder and its table right? | The waves follow each other, up to 0.94. The best part of the video is under a voice, so it can't reach 1 | High |
| Does the console filter the sound? | The volume is the same from 200 to 3,200 Hz, within about 1 dB. No filter seen | Medium: it's a compressed video |
| How fast is it? | 7,783 Hz for period 512, drifting between 7,768 and 7,795. So its clock is about 3.985 MHz | High for this console |
| Is that what the documents say? | No. They say 4.09 MHz, a guess from the numbers. The real console is 2.6% slower | - |
| How loud is it next to the NES channels? | Not known. No part of the recording has a note that can be used as a ruler | - |

A clock that drifts isn't a crystal, so another console can be a bit faster or slower. The photos of the NJ033 board fit with that: we don't see any crystal on it.

## Checked with the NJ033 cartridge, without any emulator (new in 1.5.0)

The complete dump is the good one. The one that was going around (CRC32 191F7D5E) had the code of the sound chip erased, so that it could run in emulators. In [August 2025](https://bootleg.games/BGC_Forum/index.php?topic=3401.0),
the owner of the cartridge found the original data, and NewRisingSun posted the correct file.

It has 45 sounds: 41 voices and effects, and 4 pieces of music. We only read them, we didn't run the game. Scripts: `game_samples.py` and `decoder_test.py`, in the same folder.

The idea: each code moves the sound up or down from where it was, so an error in the table never goes away. If the rules are right, a voice that ends in silence must land on exactly 0.

| Rules | Sounds that end at exactly 0, of 41 |
|---|---|
| The ones of FamiStudio | 25 |
| Limits of -127..127, instead of -128..127 | 15 |
| Any of the 84 numbers of the table, changed by 1 | 12 or less |
| Without rounding down, or without limits | 0 |
| Any of the other step changes that we tried | 0 |

The other 16 probably end while there is still some sound. So the decoder isn't "what the emulator does" anymore: the data of the game proves it. Also:

- The voices use period 512, and the 4 pieces of music use period 384. Before, we didn't know of any game that used it. In FamiStudio, that's 10,378 Hz.
- No sound uses the bit that means "ignore this frame".
- The program sends $55 $AA at the start, $03 with the period, $06 with frames while the chip is ready, and $07 at the end. It's what the documents say.
- The board says 南晶 (Nanjing), NJ-YUYIN0106. "Yuyin" is "voice" in Chinese. That's the name of the board, not of the chip: the chips are 2 black blobs without a name.
- The video of this game is an emulator (50.007 frames per second, and the clock is within 0.02% of the one in the source of the emulator), so it doesn't say anything about the real clock or loudness.

## How it works

- 1 channel. Frames of 8 bytes: 21 codes of 3 bits, lowest bits first, and 1 bit that means "ignore this frame".
- The output has 8 bits, limited to -128..127. The chip keeps 12 frames in a buffer.
- Code: 1 bit of sign and 2 bits of size. After sizes 0, 1, 2 and 3, the step goes down 1, down 1, up 2 and up 4 places.
- Commands: $03 and a period, $04 and 96 bytes, $06 and 8 bytes, $07 empties the buffer, $55 $AA reset.

## The table is a formula

The emulator has a table of 84 numbers. All of them are `floor((2 x size + 1) x S / 8)`, with only 21 values of S:

5, 8, 8, 10, 12, 13, 16, 18, 21, 26, 29, 34, 40, 45, 52, 61, 69, 82, 93, 109, 125

(8 can be 9, 16 can be 17 and 40 can be 41: the table is the same.) It's the same family as the decoders of OKI and Yamaha, with fewer steps. We haven't seen this written anywhere else.
We looked for the table in 35 dumps. It isn't in any of them.

## In FamiStudio

- Expansion with 1 channel. It plays the samples of your instruments, converted to 3 bits. Project properties > Expansions has the speed: 7,783 Hz (voices), 10,378 Hz (music) and 15,566 Hz (possible, not seen).
- The code is new, written from the rules. `s_ADPCM3Bit.cpp`, from Furbtendulator, is GPL: it's only here to read it.
- Only in the app, WAV, MP3 and video. There is no NSF or ROM format for this chip.

## Checks

- Decoder: 43,008 cases against the table of the emulator, 0 different.
- The whole chip: 200 random runs with loops, stops and ignored frames, 704,318 values, 0 different.
- Tuning error 0.06 cents at most, NTSC and PAL. Speech: 17 dB at 7,783 Hz, 22 dB at 15,566 Hz.

## Not known

Its name, its loudness, if every console has the same clock, and what it plays during an ignored frame (the emulator plays 21 codes of 0, and so do I).
A clean recording by cable of a TK-8007 would answer the loudness and the clock.

## The table, found in a console (28 December 2026, late)

`miwi2_16`, the 16 MB dump of a MiWi 2 with 16 games and a drum game (a VT168, a console that can't run NES games), has it. Its sound program is there 17 times, and its decoder is ours:

| | In that program | Ours |
|---|---|---|
| The table | 84 numbers, 4 lists of 21 | The same 84 |
| How the step changes | Another 4 lists: -1, -1, +2, +4, between 0 and 20 | The same |
| Limits | 0 to 255, with the silence in the middle | The same, written as -128 to 127 |
| Data | 8 bytes, 21 codes of 3 bits, the low ones first, 1 bit left over | The same |
| Sign | Codes 4 to 7 go down | The same |

All the values, steps and codes: 43,008 cases, 0 different. `tests/3-bit ADPCM vs a real program/check.py` does it from the dump.

Before, the rules came from the source of Furbtendulator, and we had proved them with the sounds of a cartridge. Now they are also in a program written by the industry, for another machine. It also confirms what Furbtendulator says about the VT1682: same decoder. It doesn't say who made the chip of the TK-8007, only that both use the same recipe.

That program plays 2 voices, one for each of its DACs, at 11,151 Hz (11,149 in PAL). Our chip has its own clock, so its speeds don't change.
