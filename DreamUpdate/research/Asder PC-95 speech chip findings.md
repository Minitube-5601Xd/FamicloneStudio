# The unknown speech chip of the Asder / LittleCom PC-95: solved

In FamiStudio since 1.5.4, thanks to krzysiobal's captures.

A black blob without a name, in an English course for Korean kids ([mapper 531](https://www.nesdev.org/wiki/NES_2.0_Mapper_531)). krzysiobal [took it apart](https://forums.nesdev.org/viewtopic.php?t=18077) in 2018 and recorded its wires while it says "apple".
We found nobody who had decoded it. Its name and its maker are still unknown, so we don't give it one.

## What it is

A CELP decoder, the same family as the telephones of the 90s, at about 4,100 bits per second. The chip has a model of a mouth, and the game sends its shape, the pitch and a few pulses.
The tables of the mouth are the ones of a public standard, [FS-1016](https://www.cs.cmu.edu/Groups/AI/areas/speech/systems/celp/), of the government of the United States.

## How it talks

- 3 wires: clock, data, and "busy". Words of 18 clocks: a 0, 16 bits, a 0.
- First, 3 commands: $2803 $0043 $2803. Then, 15 words for every frame of 34.2 ms.
- The low 3 bits of each word say where it goes. The order is always 0, 4, 2, and then 6, 1, 5 four times.

| Part of a frame | Bits |
|---|---|
| The mouth: 10 frequencies | 34 (3, 4, 4, 4, 4, 3, 3, 3, 3, 3) |
| 4 times: pitch period, 13 + code / 3 samples | 8, or 5 as a step from the last one |
| 4 times: the places of 2 pulses, in 60 samples | 9 for the pair (435 pairs) and 1 to move both by one |
| 4 times: volume of the pitch part, volume of the pulses, 2 signs | 4 + 4 + 2 |

- 140 bits per frame. In the ROM they take 18 bytes (144 bits), and that's why lidnariq saw something that repeats every 18 bytes.
- The sound is 7,011.5 samples per second, on 2 wires of PWM at 35,057 Hz.

## What 1.5.4 found

| Detail | How it's known |
|---|---|
| Between the voice and the pins there is a filter of 15 steps, 5 per sample | Undoing it leaves an error of 0.54 parts of 684.6. That's the size of 1 step of the PWM |
| The repeated part has no fade: volume x 0.0753 | The fit, with all 26 frames |
| The mouth glides from frame to frame, 1/4 in each part | The other ways that we tried are worse |
| The multiplications cut the decimals, they don't round | The real chip has a tiny offset. With the cut, the decoder has it too |
| The pulses have 16 volumes, from 0 to 212 | Measured. 14 and 15 aren't in this word, so they are a guess |

## Proof

- From the bits alone, FamiStudio gives almost the same signal as the pins of the real chip: 0.998 alike, 23.5 dB. In 1.5.3 it was 12.6 dB.
- The start and stop bits, the order of the registers and the limit of 435 pairs are right in all of the 390 words. By chance that doesn't happen.

### What isn't proven

- Volumes 14 and 15 of the pulses. The cartridge uses them 306 times of 110,920, but not in the words that are recorded. FamicloneStudio never uses them.
- What the chip has inside before the first frame.
- How loud the voice is next to the music.

## In FamiStudio

- `AsderApu.cs` is the chip, and `AsderEncoder.cs` turns a sample into its words. For every piece of voice it plays the candidates on the emulated chip, and keeps the closest one.
- Windows understands 56 of 60 digits through it. The TMS5220 gets 55 and the M50805 54, so it's almost a tie.
- Its voice starts 43 ms after the note, because the chip needs a complete frame first.
- The app doesn't include the word "apple" or any other voice of the cartridge.

## New in 1.6.0: the whole cartridge

Until now everything came from one word, "apple". Now it's checked with all the words of the Korean ROM.

- The program that talks to the chip is at $E0AC. It has 2 tables with 1,074 words: 27,730 frames, about 16 minutes of speech. "Apple" is number 194.
- We read all of them with the format that we got from "apple": 0 wrong frames. The places of the pulses have a limit of 435, and all the 110,920 respect it. By chance, 15% wouldn't.
- krzysiobal's second recording, "Apple Rides The Flower", has more words. "Apple" is 0.82 alike, "rides" 0.81, "flower" 0.75 and "the" 0.62. So the other words decode as well as the first one.
- The game has a bug. In the second part of each frame it uses the wrong byte, and the lowest bit of the places of the pulses gets lost. With the bug, the ROM is equal to the wires of the chip in 26 of 26 frames. Without it, in 15. You can't hear it, but it's a nice proof.

The 2 videos of the Korean version from 2009 (`Gyu7RTl75Rk` and `dmsX-ep2m78`) never open the course: menus, maths, typing, games, BASIC and a jukebox.

Namu.wiki says that NTDEC changed its name to Asder, that Woorim sold it in Korea as Little Com, and that it was also sold in Arab countries, Poland and Brazil. We didn't check that.

Scripts: `tests/Asder PC-95 speech chip/the whole Korean ROM`.

## New in 1.7.0: the board after the chip

- [krzysiobal's schematic](https://forums.nesdev.org/viewtopic.php?t=18077): each pin goes through 10K to the amplifier (LM386), with 1K and 100 nF to ground. That's a low-pass at 1,751 Hz. After the amplifier there is another capacitor of 100 nF in series, and it takes the bass away. How much depends on what the console has there.
- "Apple Rides The Flower" is a recording of the console. The words 194 (apple), 167 and 478 of the ROM are in it. Against them, the console has less bass: -9.6 dB at 156 Hz and -5 dB at 250 Hz, next to 500 Hz.
- With the low-pass of the schematic, the best cut for the bass is 1,279 Hz: 1.05 dB of error, and 2.97 dB without any filter. Without the low-pass it's 800 Hz and 0.90 dB. So the bass cut is sure, and the low-pass can't be seen there: the recording is 8 bits at 8,000 Hz, with nothing useful above 1,800 Hz.
- In the app it's an option, "Like the console". By default you hear the chip alone, like before.
- Scripts: `tests/Asder PC-95 speech chip/the board (1.7.0)`.

## What would help

A capture of the wires with a loud word, for the volumes 14 and 15. And a photo of the chip without its black blob, for its name.

Script: `tests/Asder PC-95 speech chip/decode_apple.py`. It goes from the capture to the sound by itself, and `results.txt` has its numbers.
