# FamicloneStudio - how faithful is each chip?

For FamicloneStudio 1.6.1. Nothing was tested on a real console. Each result says what it was compared with, and that is as far as the claim goes.
What does come from real hardware is data and recordings that other people made: Asder PC-95, LPC-D6, M50805, 3-bit ADPCM, WR550400, 4-bit DAC (City Fighter IV), VT32, VT369, MSM6585 and uPD7756C. Most are YouTube videos, so they are compressed, and there is only one or a few
consoles of each. When something matches an emulator, we say "emulator", because that doesn't prove it matches the chip.
The status of every NES chip, also the ones that are not in FamiStudio: `CHIPS.md`.

## Short version

| Chip | Compared with | Result | Verdict |
|---|---|---|---|
| YM2413 (full chip) | Nuked-OPLL, an emulator made from photos of the silicon | Identical, sample by sample: instruments, channels, drums and a whole song | Exact |
| MMC5 PCM in NSF / ROM | The song's own samples, by running the exports in a cycle-counting NES emulator | 0 wrong samples of 4,506,252 (with the 2A03 PCM) | Faithful. Like in a real game, the CPU leaves a soft buzz (see below) |
| VT02 DMA PCM mode | Datasheet for the registers, YukiNES and the NESdev wiki for the speed | 439.999 Hz for a 440 Hz sine | Faithful to the documents |
| WR550400 / WR550402 | The data and the sound of the real chips, by krzysiobal | 16 of 16 voices end at exactly the right number. 97% to 99.6% of the recordings explained | Faithful. Loudness: unknown |
| uPD7756C / 7755C (corrected) | 5 recordings of real cartridges for the speed, the timing and the filter. NEC's manual for the start. MAME for the decoder | Speed within 0.3%, clock without pauses, like the real one | Faithful, and better than MAME in the timing |
| MSM6585 (corrected) | A recording of a Rinco Talkman for the speed and the filter. Documents for the decoder | Speed within 0.5%. No filter, like the Talkman. The optional filter: within 0.8 dB of OKI's graph | Faithful to the documents |
| VT369 ADPCM | Real music and the real sound program of a 240-in-1 console, the program of Zuma, Furbtendulator, and recordings of MiWi and Reactor consoles | Decoder confirmed with 194,400 real samples. Mixing: 480,000 ticks, 0 different. Both speeds found in real consoles, and a third one in a PAL console | Faithful to the dump. The decoder was never compared with the sound of a console |
| VT32 (ADPCM corrected) | The sound programs of 2 real consoles, recordings of 3 others, and 1,896 ADPCM samples from the ROM of a Lexibook | Speeds within 0.01% on the cleanest recording. 1,862 of the 1,896 samples end in silence, like they should (with the rules of the emulators, 1,480 at most) | Faithful, and better than the emulators. Its ADPCM was checked with data, not with a recording |
| M50805 (Bandai) | Recordings of the real chip (Sean Riddle) | Correlation 0.991-0.999, SNR 17.5-26.4 dB, half of the samples exactly equal, 4 of 5 within 1 step of the DAC. The official data sheet agrees with the model | Faithful to the ear. Only the last bit of its multiplier is unknown |
| M50805, circuit of the cartridge | 2 recordings of real cartridges | 0.88 alike in the first one, on average (chip alone: 0.66). 0.84 in the second (chip alone: 0.70) | Close to the cartridge. Its loudness is measured |
| 3-bit ADPCM | The sounds of the NJ033 cartridge, a recording of a real console, and Furbtendulator's rules | 25 of 41 sounds end at exactly 0; with any number of the table changed by 1, 12 or less. Clock measured | Decoder and speed: faithful. Loudness: unknown |
| 4-bit DAC (City Fighter IV) | The drawing of the board, and a video of a real cartridge in 2 Famicoms | Speed: 3,605 Hz, between the 3,599 and 3,612 of the 2 consoles. Levels and filter within 0.03 dB of the calculation | Faithful. The capacitor is measured, but not exact |
| TMS5220 (LPC-PE) | The code of MAME | 1,328,400 samples, 0 different | As faithful as MAME. Not compared with a real cartridge |
| Asder PC-95 (its name is unknown) | The wires of the real chip while it says "apple", and the whole ROM of the cartridge | 23.5 dB from the real chip, running alone from the bits. 1,074 words of the ROM, 27,730 frames, 0 wrong | Very close. Loudness: unknown |
| TSP50C04, or LPC-D6 (new) | The program printed in the manual of Texas Instruments, the ROM of a Subor V, and captures of a real SB-97 | 1,272 messages, the same as in a second version written apart. 0.94 to 0.99 alike to the 4 captures | Very close for the voice. Its noise is another one. Loudness: unknown |
| UM5100 (new) | Its voice ROM against a recording of the original game, and a second decoder written apart | 8 of 16 voices found, all at 20,260 to 20,288 bits per second. 4 equal bits: 95% sure. 0.00014 from the second decoder | Faithful to its data sheet and its ROM. Nobody has recorded the cartridge yet |
| DRIPGAME | The document of its designer | 8 of 8 rates right, volumes exact | Faithful to the document. Loudness: unknown |

## YM2413 (OPLL): 9 FM channels, 15 original instruments, 5 drums

Folder: `tests/YM2413 vs Nuked-OPLL`.

- Every sample is the same number as in Nuked-OPLL: the 15 instruments, the 9 channels, custom patches, the 5 drums and a
  whole song with drums. In the 17 seconds of the demo song, 1 sample of 857,163 is different.
- The drums too. Before 1.6.1 they looked bad (0.50 to 0.64) because their noise was inverted and started at another point.
  The noise isn't really random: it's a counter, and with the same start it gives the same hiss.
- The other big difference was the instruments. The core we started from, emu2413, has a set
  [made by ear on purpose](https://github.com/digital-sound-antiques/emu2413/issues/16). 10 of the 15 were a bit different. Now they are the ones of the chip.
- Tuning: worst note 4.4 cents off. That comes from the chip's own pitch steps.
- Where it can still differ: random writes to all the registers, thousands per second. The envelopes are still the same, but some
  changes arrive 1 sample before or after. No song does that.
- The test: `exact comparison/results.txt`, in the same folder. `results.txt` is the old one.
- The cartridge has a clone (K-663A), and nobody has photos of that one.

## MMC5 PCM (and 2A03 7-bit PCM) in NSF and ROM exports

Folder: `tests/MMC5 PCM in NSF and ROM` (`results.txt`).

- 36 exports checked (NTSC, PAL, dual, NSF and ROM; sines at the 16 speeds, speech, songs with every channel busy).
  0 wrong samples of 4,506,252. The other channels play exactly the same as before.
- Timing was the problem. Our first version moved the samples by up to 4.8 ms per frame. Now it is 0.02-0.15 ms on
  average (0.74 ms worst). The 2A03 7-bit PCM exports got the same fix, so they sound better too.
- The buzz is from the NES, not from the export: the CPU has to stop sending samples for 13-27% of every frame to play the rest of the song. That adds a
  buzz at 60 Hz (50 Hz in PAL). Against a player that never stops, the correlation of speech is 0.78-0.89 in NSF and 0.72-0.83 in ROM.
  Inside FamiStudio (and in WAV / MP3) there is no such pause. Any real NES program doing this has the same problem.
- It works when MMC5 is the only expansion. With more expansions, FamiStudio warns you and the PCM channel is silent.
- In a real Famicom, everything from the MMC5 comes out upside down next to the 2A03 ([rainwarrior's tests](https://forums.nesdev.org/viewtopic.php?t=8639)). You can't hear that, except if the same sample plays on
  both PCM channels at once: on the console they would almost cancel out. FamicloneStudio adds them, like FamiStudio does with the MMC5 squares.

## VT02 DMA PCM mode ($4030 bit 4)

- Project properties > Expansions > "PCM of the VT02": CPU or DMA.
- In DMA mode the chip reads the samples alone, so the DPCM channel shares the same DMA: when a DPCM note starts, the PCM is cut.
  With CPU mode both can play. Both give 439.999 Hz for a 440 Hz sine.
- The program of a real console (a mini arcade) uses this mode in the same way: `research/VT02 findings.md`.
- The datasheet doesn't say how fast the DMA reads. YukiNES and the [NESdev wiki](https://www.nesdev.org/wiki/VT02%2B_Sound) agree: the same speeds as the DPCM.

## WR550400 and WR550402

Tests: `App tests`, mode `wr`, and `tests/WR550400 and WR550402 vs the real chips`. Notes: `research`.

- Both ROMs were rebuilt from the captures of the pins. Played in FamiStudio: 602,506 values compared, 0 different.
- The proof doesn't need any emulator: with the right rules, every ramp and every voice ends at exactly 2048 or exactly 0. With other rules, they miss by hundreds.
- Speech keeps 20 dB of quality at 5,009 Hz. Tuning within 0.2 cents, NTSC and PAL.

## uPD7756C and uPD7755C

- Corrected in 1.5.2. From the start signal to the sound: 2.07 to 2.12 ms in the app, NTSC and PAL. NEC says 2.1, and 2.2 at most. It was 0.5, like in MAME.
- Corrected in 1.5.1. Until now, the chip stopped for 36 clocks every 256 codes, like in MAME. In lidnariq's recording the clock of the real chip goes on for 2.4 seconds without a jump (error under 1 degree; the pause would be 125).
  The pauses smeared the treble: at 13 kHz, its tones were 10 dB lower than in a perfect DAC. Now they are within 1 dB, like in the cartridge.

- FamiStudio picks the smallest chip where your samples fit: 8.8 KB of samples -> 7755C (12 KB), 26 KB -> 7756C (32 KB).
  If they don't fit in either, the Registers tab shows "!".

## MSM6585

- Corrected in 1.5.2. The output with filter follows the graph of OKI's databook: 0.8 dB of difference at most, up to 7.5 kHz. Numbers: `research`.
- Corrected in 1.5.1. The chip has an output with a filter and one without. FamiStudio used the first one, and the real Talkman sounds like the second one. There is a switch in Project properties > Expansions.
- The Talkman plays at 7,964 Hz and FamiStudio at 8,000. That 0.5% is the clock of that console, so we didn't change it.

## VT369 / VT368

Folders: `tests/VT369 vs a real ROM` and `VT369 vs Furbtendulator`. Notes: `research/VT369 findings.md`.

- Checked with the ROM dump of a real console. It has 24 seconds of real ADPCM. The rules of FamiStudio fit it better than the 14 others we tried, and changing any
  of the 143 most used values of the step table by just 1 makes it worse, in 286 of 286 tries.
- Mixing, new: it's software, so each game does it its own way. You can pick 16 bits, 8 bits (Zuma) or 8 bits x2 (240-in-1).
  Both real programs were rewritten from their machine code to test FamiStudio: 480,000 ticks, 0 different.
- Speeds, new: 8,002, 11,003, 13,983 and 16,004 Hz. Zuma uses the first one and the 240-in-1 the second one. Tuning within 0.05 cents.
- Real consoles, new in 1.5.0: a MiWi plays samples at 7,947.2 and 10,927.2 Hz. The ratio is 1.37498, and the 2 timers of the ROMs give 1.37500. A Reactor console gives the same ratio.
  Their DACs have no filter, like FamiStudio. This doesn't prove which chip is inside those consoles.
- PAL, corrected in 1.5.1: a Lexibook JG7800 sold in Europe plays samples at 13,857.8 Hz. The timer 768 gives 13,855.1 with the clock of a PAL console and 13,982.6 with the NTSC one. FamiStudio used the NTSC clock in PAL projects too.
- Quality of the converter: speech 27.3 dB at 8 kHz, 31.9 dB at 16 kHz.
- It emulates what the sound program does, not the sound CPU itself. It can't run code from a game.

## VT16

Same sound as the VT02: we compared the 2 data sheets line by line. The only thing about sound that FamiStudio doesn't have is a "loudness" bit that the data sheet doesn't explain. See `research`.

## VT32

Test: `App tests`, mode `vt32`. Notes: `research/VT32 findings.md`.

- Corrected in 1.4.1. 3 real consoles play channel 1 at 16,727 Hz and channel 2 at 15,980 Hz. The emulators, and FamiStudio 1.4.0, used 16,124 Hz for both.
  The program of a 4th console (NX-85) shows why: each channel has its own speed register. Scripts and numbers: `tests/VT32 vs a real console`.
- 2 channels, 4-bit ADPCM or 8-bit PCM. Tuning within 0.10 cents. Speech at 16 kHz: 24 dB in ADPCM, 44 dB in PCM.
- The ADPCM was corrected in 1.6.0 with the dump of a Lexibook console: its table has 57 steps, not 89, and the end mark is $00 $00 $FF. The proof needs no emulator: the samples start in silence, and with the right rules they come back to it. Script: `adpcm_rules.py`.

## M50805

Notes: `research/M50805 findings.md`.

- It's in FamiStudio now, and it speaks with your samples. It turns a voice into pitch, energy and mouth shapes, like Bandai did with special equipment.
- The chip: 8 phrases rebuilt from the bits of the game and compared with the real recordings. 51% of the samples are exactly the same, 79% within 1 step of its
  7-bit DAC. The code in FamiStudio gives the same 48,741 samples as our model.
- The official data sheet (Mitsubishi, 1987) turned up for 1.6.1, and it says the same as the recordings: a filter of 8 stages and 12 bits, 10,000 samples per second, and the same steps between frames.
- The circuit of the cartridge, new in 1.5.0: filters, distortion and loudness, simulated from the schematic. The version in the app and the complete simulation are 0.999 alike.
  In FamiStudio, 1 volt of voice is 2.43 times the triangle. In the recording of the cartridge, 2.5.
- The converter: the speech recognizer of Windows understood 60 of 60 spoken digits in the originals, and 54 of 60 through the chip.
- What it loses: consonants like T, F and S. It's a 1980s speech chip with 8 filters and frames of 20 ms. Clear voices without music work best.

## Asder PC-95

Tests: `App tests`, modes `v154`, `asder` and `asdervoices`, and `tests/Asder PC-95 speech chip`. Notes: `research`. Listen: the demos "Daisy Bell" and "Paper Boats".

- What changed since 1.5.3: the chip has a digital filter before its output pins, and it cuts the decimals of its multiplications. With both, the decoder went from 12.6 dB to 23.5. An error of 23.5 dB is 1/15 of the voice.
- The converter: Windows understands 56 of 60 digits, and the spectrum is at 4.25 dB from the original voice (TMS5220: 55 and 4.52. M50805: 54 and 5.69). It's the best one, but with 60 digits the difference is too small to be sure.
- With noise in the background, Windows understands 55 of 60 with the chip and 55 without it.
- Its voice starts 43 ms after the note. The chip needs a complete frame before it can speak.
- What isn't known: the pulse volumes 14 and 15 (that word doesn't have them, so FamiStudio never uses them), what the chip has inside before the first frame, the amplifier of the board, and how loud it is next to the music.

- New in 1.6.0: the 1,074 words of the Korean cartridge, all in this format without one wrong frame. 4 of them (apple, rides, the, flower) also match a second recording of the console, between 0.62 and 0.82.

## LPC-D6 (TSP50C04)

Tests: `App tests`, mode `d6`, and `tests/Subor V speech (LPC-D6)`. Notes: `research`.

- Everything comes from the program that Texas Instruments printed in the manual: the tables, the pulse and how the frames blend.
- krzysiobal's captures of a real SB-97 have one word in Mandarin, the "2". Out of the 1,272 messages of the ROM it's the only one that fits. The logic analyzer is 0.99 alike, and the 3 captures of the oscilloscope 0.99, 0.98 and 0.94.
- The speed was measured there too: 10,150 samples per second. The manual says 10,000.
- The converter: the shape of the spectrum is 2.7 dB from the original voice, with 164 bytes per second. In the same test (5 voices) the TMS5220 gives 3.2, with 113 bytes.
- What isn't known: its noise (for F, S and T), how it rounds inside, and how loud it is. And it's only one word.

## UM5100

Test: `App tests`, mode `um`, and `tests/UM5100 vs its voice ROM`. Notes: `research`.

- The voices of the pirate cartridge were recorded from the original game. Comparing both gives the speed of the voices and how many equal bits make the steps grow. It says nothing about the cartridge itself, that nobody recorded.
- The rest comes from the datasheet and from the parts of the board: the step grows and shrinks in 1 ms, and the filter is 1,539 Hz, two times.
- The converter: 12.5 dB from the original voice at 20,276 bits per second, 9.7 dB at 9,897. It's 1 bit per sample, so don't expect clean sounds.
- What isn't known: if it's 4 equal bits or 3 (95% against 5%), the exact speeds of the cartridge, the smallest step, and how loud it is.

## DRIPGAME

Test: `App tests`, mode `v154`. Notes: `research`. Listen: the demo "Daisy Bell".

- The volume isn't a multiplication: the chip turns each sample on and off very fast. What you hear is the average, and it matches the document exactly. Volume 0 is 1/16, not silence.
- Not compared with a real one or with an emulator.

## 4-bit DAC (City Fighter IV)

Tests: `App tests`, mode `v153`, and `tests/City Fighter IV vs real consoles`. Notes: `research`.

- The 4 resistors give 16 levels that aren't even, and a capacitor rounds them. The best match in the 2 Famicoms is a cut between 1.6 and 2.8 kHz. FamiStudio uses 1.84.
- What it doesn't do: the real cartridge turns the music down to 3 - 5% of its volume. In FamiStudio you do that in the mixer, if you want it.
- Windows understands 23 of 60 digits through it. The game sounds as bad as in the video, and so does this.

## TMS5220 (LPC-PE)

Tests: `App tests`, modes `tmsdump` and `tmsvoices`, `tests/TMS5220 vs MAME` and `M50805 voice test`. Notes: `research`.

- 23 voices and 300 phrases with random bits, against the functions of MAME as they are: 0 different samples.
- The converter is new: Windows understands 55 of 60 digits. Its spectrum is at 4.5 dB from the original voice. The M50805 is at 5.7.
- Not proven: the speed of the chip in the real cartridges. We used the normal one, 8,000 Hz.

## 3-bit ADPCM

Tests: `App tests`, mode `adpcm3`, and `tests/3-bit ADPCM vs a real console`. Notes: `research/3-bit ADPCM findings.md`.

- The data of a game proves the table and the limits, without an emulator. The recording of a console agrees (up to 0.94), and corrects the clock: 3.985 MHz, not 4.09.
- The games play voices at 7,783 Hz and music at 10,378 Hz. The second number supposes the same clock in the cartridge.
- Speech keeps 17 dB of quality at that speed. It's the crunchiest chip of all.
- The real loudness is unknown. We used the level of the DPCM channel.

## Did we break anything?

- The 43 projects that come with FamiStudio were exported with the original version and with this one: NSF, ROM, WAV, assembly, text
  and register dumps. 282 files, 0 different. The 10 reference files of FamiStudio's own unit tests match too.
- 1.6.0 against 1.5.4, with an older song and the demos: the same sound, except in a song that uses the ADPCM of the VT32, that was corrected. It changes very little (0.99995 alike).
- The smaller ZIP: the same exports, byte by byte, and the same results in all the tests.
- Every version was also compared with the one before, with older songs and, in 1.5.4, with 20,000 random mixes of chips. Only the chips that were corrected on purpose sound different.
- Fixed in 1.5.4: from the command line, the channels after number 24 were silent. The original FamiStudio does it too. Now it's the same as the app, and there is a test for it.
- The 259 sound engine binaries of the original FamiStudio are byte-identical. The PCM ones are 20 new files.

## The new functions of 1.6.0

Tests: `App tests`, modes `stereo0` to `2`, `onechip0` to `3`, `nsfsongs0` to `2`, `manysongs`, `saveinst`, `nsfdmc`, `regrows`, `update` and `ui160`.

- Channels apart, faster: 163 channels of 15 demos exported alone, 0 different samples. "Paper Boats" takes 0.4 seconds instead of 7.1.
- Stereo while composing: the same as the exported file in all the demos except 2. When many channels of the VT02 or the UM5100 are in the same position, you hear the mix of the console, that isn't a perfect sum. The export adds each channel on its own, like FamiStudio always did.
- Several songs of an NSF: 28 songs of 12 files sound the same as when you import them one by one.
- Save an instrument: 110 of 110 come back the same.
- Stretch a selection: notes, releases, effects and undo, checked with 5 cases.

## Not tested

- Real hardware.
- Linux and macOS: they compile without errors, but nobody has run them. Android: not even compiled.
- The mobile interface.
- The demos were mixed by measuring their volumes and tuning, not by ear.
