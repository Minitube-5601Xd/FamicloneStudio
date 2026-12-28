# Mitsubishi M50805: what we found

The speech chip of Bandai's aerobics game. There is an official data sheet (see below), but it doesn't explain the arithmetic.
This is a behavioural model, recovered by comparing against Sean Riddle's digital recordings of the chip's DAC
([seanriddle.com/m50805.html](https://seanriddle.com/m50805.html)). His page, his decoded frames and his die photos are the base of all this.

## What works like a TMS5220-type LPC chip

- 200 samples per frame at 10 kHz, 8 reflection coefficients (K1-K8), energy and pitch per frame, voiced / unvoiced.
- The decoding ROM (energy, pitch, K tables) was read from the die photo.
- Parameters move towards the next frame in 8 steps of 25 samples, with shifts 3,3,3,2,2,2,1,0 (same idea as TI's chips).
  Between voiced and unvoiced, or coming out of silence, they wait and jump at the last step.

## What the recordings say

| Part | Behaviour | Confidence |
|---|---|---|
| DAC | Top 7 bits, sign and magnitude, limited to +-63 | High |
| Pitch period | Table value + 1 samples | High |
| When values update | Not all at once: K1 changes 28 samples after the frame starts, K2 at 30... K8 at 42, pitch and energy at 38, then every 25 | High |
| Noise | 13-bit LFSR, x^13 + x^4 + x^3 + x + 1. The same phase fits every phrase, so it seems to restart with each one | High |
| Voiced excitation | One pulse of energy x 4 (in eighths of a step), 0 the rest of the time | High |
| Unvoiced excitation | Energy x 4 or energy x -12, chosen by the noise | High |
| Multiplier | The low bits are dropped: `(k*x) >> 7`, in a filter of 12 bits | High, except the last bit |
| Output | The low 3 bits are dropped | High |
| Energy table | Code 0 is 0 (sure), 2 is 0 (weak), 8 to 30 known within 1-2 units | Codes 1 and 3-7 never appear in the recordings: unknown |

## How close it gets

SNR 17.5 to 26.4 dB, correlation 0.991 to 0.999 over the 8 phrases. 51% of the samples are exactly the same, 79% within 1 step. The pitch, the noise, the timing and the tables are right: the 191 values that the 8 phrases use agree with the recordings.

What is missing is the last bit of the multiplier, and it can't be heard. How much is it? We changed about 1 of every 128 results of the first multiplication by the smallest possible step, and only 60% of the samples stayed the same.
So a model that is right 99% of the time can give 60%, and this one gives 51% against the real chip. Each tiny difference stays in the filter for a while and moves the next samples.

## The official data sheet (new in 1.6.1)

Mitsubishi printed it in 1987: [General Purpose ICs data book](https://bitsavers.trailing-edge.com/components/mitsubishi/_dataBooks/1987_General_Purpose_ICs.pdf), pages 10-120 to 10-134 (739 to 753 of the PDF). It confirms what came out of the recordings:

| The data sheet says | What the recordings said before |
|---|---|
| Lattice filter of 8 stages and 12 bits | 8 K values, and a filter in eighths of a step of the DAC. The model reaches 239 steps, and 12 bits reach 256 |
| Output by pulses, +-6 bits, every 100 us, the shortest one of 1.56 us | +-63 levels, 10 kHz |
| K, pitch and energy interpolated every 2.5 ms | 8 steps of 25 samples |
| Parameter ROM of 960 x 8, decoding ROM of 312 x 8 | The same sizes in the die photo |
| Up to 8 words, about 5 seconds of speech | 8 phrases |

The filter with 14 bits and 10 stages that we mentioned before (Hibino, 1984) is the one of its bigger brother, the M50800.

What we learned about the rounding, with 5 phrases that start from silence, where everything is known (1,240 samples):

- Both multiplications just drop the low bits. We moved 9 constants around that, one by one, and all of them are best at exactly 0.
- With 1 more bit in the adder, the noise is exactly energy x 4, times 1 or -3, without any correction. It's the most natural model, and it matches 84% of those samples.
- With this rounding, 72 corrections of the smallest step are enough to follow the 1,240 samples exactly. The wrong ones need 98 to 140, or can't follow them at all.
- More than 20 million combinations of multipliers were tried and none gives 100%. The best ones aren't closer to the whole recordings than the model of the app, so the app didn't change.

## 14 more captures (1.7.0)

Sean Riddle's page had 2 more files in the Wayback Machine: 14 captures of the real chip while it speaks words with some bits changed. All of them are decoded.

- The adder of the chip wraps. When a word is too loud for the 12 bits, the number jumps from one end to the other. The app does that now. It only changes voices that were already too loud.
- In 5 captures the filter is still for 985 samples, the cleanest test possible. We tried many ways of rounding with them and none gives the exact samples, so the last bit of the multiplier is still missing.

## The sound of the cartridge (new in 1.5.0)

Sean Riddle's recordings are the pulses of the chip. In the game you hear them through 4 transistors, and that changes the sound a lot. The schematic was traced by Krzysiobal,
on the [NESdev forum](https://forums.nesdev.org/viewtopic.php?t=16129).

- The chip has no DAC: every 100 us, one of 2 pins is on for 0 to 63 clocks.
- The board filters the treble at 3.3 kHz (3 poles), cuts the bass at 106 Hz, and the last transistor is overdriven: the loud parts are flattened.

Compared with a [recording of a real cartridge](https://www.youtube.com/watch?v=wfd8YJ3N27I) (nensondubois, 2019). We found 494 phrases in it and averaged the repeated ones, to remove the music under them.

| Model | How alike (average of 7 phrases) |
|---|---|
| The chip alone, FamiStudio 1.4.1 | 0.66 |
| Only the filters of the schematic | 0.80 |
| The whole circuit, FamiStudio 1.5.0 | 0.88 (0.81 to 0.92) |

- Nothing was adjusted to the recording, except the gain of the transistors. They were sold with a gain of 90 to 800, and 200, 300, 500 and 800 give 0.84, 0.85, 0.88 and 0.90. We used 500.
- Loudness, measured: the triangle of the console has only one volume, so it's a ruler. The voice is about 3.7 times as loud as the triangle. It's much louder than in 1.4.1.
- FamiStudio uses a fast version of the simulation, 0.999 alike, 300 times faster than real time.
- Project properties > Expansions > "M50805 sound": cartridge, or the chip alone. Projects saved before 1.5.0 keep the chip alone, so they sound the same.
- Loud voices can reach the maximum when the music is loud too. Lower the M50805 in the mixer of the project, like the demo does (-6 dB).

A second recording says the same (1.5.1). The [video of a real one](https://www.youtube.com/watch?v=kgpRx_ypbxQ) has one clear phrase. Nothing was adjusted to it:

| Model | 60 to 12,000 Hz | 300 to 3,400 Hz (voice) |
|---|---|---|
| The chip alone | 0.70 | 0.82 |
| Only the filters | 0.81 | 0.82 |
| The whole circuit | 0.84 | 0.87 |

Not sure: they are compressed videos, and the recorders could also have flattened the loud parts. Run it again: `bash run.sh` in `tests/M50805 cartridge circuit`.

## Your own voice

FamiStudio has the expansion "Mitsubishi M50805". The chip doesn't play samples, it plays speech parameters, so FamiStudio converts them: for each frame of 20 ms, the pitch,
the energy and 8 filter values, always picked among the ones that the chip has.

- On Bandai's own recordings it finds voiced / unvoiced right 97.8% of the time, with a median pitch error of 0.00 semitones, and needs 1,931 bits per second (Bandai: 1,459).
- The Registers tab shows if your phrases fit in the ROM of the chip (7,680 bits, about 4 seconds of speech).
- Spoken digits understood by the speech recognizer of Windows: 60 of 60 in the originals, 54 of 60 through the chip (`tests/M50805 voice test`).

The [NESdev wiki](https://www.nesdev.org/wiki/CNROM) now has an official format for the ROM of this chip in NES files (mapper 3, submapper 3): 312 bytes of decoding ROM, 960 bytes
of speech and the start of the 8 phrases. The same sizes as here. It says nothing new about the synthesizer.

To improve it further: recordings of other games, or a scan of the multiplier in the photo of the chip.
