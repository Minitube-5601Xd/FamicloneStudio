# FamiStudio: Dream Update - versions

Based on FamiStudio 4.5.5. Second number: new chips. Third number: improvements and fixes.

## 1.5.4 (23 December 2026)

**The big final one: the chip that nobody had decoded, one more, voices from text, and new songs.**

**Chips**

- **New: the speech chip of the Asder PC-95.** We found no emulator that has it. We worked it out from the wires of the real chip while it says "apple", and now FamiStudio turns your samples into its language.
  Its decoder is much better than the one of 1.5.3: 23.5 dB from the real chip, instead of 12.6. In our tests it is as clear as the TMS5220, or a bit more.
- **New: DRIPGAME**, 2 channels of 8-bit PCM, each one with its own rate and volume. Quietust designed it for a homebrew game.
- The "CF4 DAC" is now the **4-bit DAC (City Fighter IV)**.
- We went through the code of all our chips again and found no mistakes in their sound. 20,000 random mixes of chips: all of them the same as in 1.5.3.
- Research: the "unknown" speech chip CSM04048N is a custom chip of Texas Instruments, a relative of the LPC-D6. It's in the notes, not in the app.
- UM5100: we have its datasheet and the drawing of its board now. It isn't in the app, because 3 things that decide how it sounds aren't written anywhere. `research` explains it.

**App**

- **Make a voice from text.** Click the + of the samples, write something, pick a voice of Windows, and it becomes a sample. Perfect for the speech chips. Only on Windows.
- **Click a chip in Project properties to read what it is**, where it was used and how to use it. The N163 channels only show with the N163.
- **WAV files can last 8 seconds.** It was 2.
- Loading a project with many samples is faster, and undo uses less memory.
- "About" has the new chips and more thanks.
- Fixed: **exporting from the command line lost every channel after number 24.** It's a bug of the original FamiStudio, but there it was hard to notice.
- Fixed: importing songs from another project could give strange names to repeated instruments, like "Bass (2) (3)". Also from the original.
- Fixed: the Linux, Mac and Android versions couldn't be built since our first chip, because their lists of files were old. Linux and Mac compile now, but **we never ran them**. Android isn't checked.

**Songs**

- **New demos**: Daisy Bell (sung by the speech chips), Soft Focus (shoegaze) and Paper Boats (slow alt rock). They are in `demos`.

**Documents**

- New: `GUIDE.md`.

## 1.5.3 (23 December 2026)

**Two new chips, and an unknown one solved on paper.**

**Chips**

- **New: 4-bit DAC (City Fighter IV)**, the 4 bits of City Fighter IV, the pirate Street Fighter that shouts. It has the 16 uneven levels of its resistors, its capacitor, and its speed: 3,605 Hz.
  The speed and the capacitor come from a video with a real cartridge in 2 Famicoms.
- **New: TI TMS5220 (LPC-PE)**, the English voice of the Chinese educational cartridges, a relative of the Speak & Spell. FamiStudio turns your samples into its frames, and it speaks a bit clearer than the M50805.

**App**

- **The list of expansions says what each chip plays**: tones, FM, PCM, ADPCM or speech.
- **"About" has 3 pages.** With so many chips it was taller than the screen, and its button was outside.
- Fixed: in the Spanish registers of the Disk System, 2 names were written over their numbers. It's from the original FamiStudio.

**Research**

- **The speech chip of the Asder PC-95 is decoded**, from krzysiobal's captures. We found nobody who knew what it was. It isn't in the app yet: `research`.

## 1.5.2 (22 December 2026)

No new chips. Research, corrections that come from the manuals of the makers, and ideas that Bleu had in his TODO.

**Chips**

- **uPD7756C and uPD7755C**: a voice starts 2.1 ms after the note, like NEC's manual says. Before, 0.5 ms.
- **MSM6585**: its filter follows the graph that OKI printed, within 0.8 dB up to 7.5 kHz. Only for projects with the filter turned on.
- **VT16**: it's the same sound as the VT02, so you already have it. The TV Pump Active doesn't seem to use its extras.
- **LPC-D6**, the speech chip of the Subor V: its format is solved on paper, thanks to a manual of Texas Instruments. It isn't in the app yet.

**App**

- **Snapping that follows the last note** (right click on the snapping button). Bleu left it half written. If you resize a note, the snapping takes its length.
- **Paste effect values from text** (right click on the effects panel): for lists like `15 14 12 $0A`.
- **The copies of a pattern light up** when the mouse is over one of them.
- **Square videos**, 1080x1080 and 720x720.
- Fixed: the option "Snap Effect Values" was forgotten every time you closed the app. It's a bug of the original FamiStudio.
- Fixed: 2 Spanish texts that were cut.

**Research**

- One folder for each chip in `Chip research`, with the manuals of NEC, OKI, Yamaha and Texas Instruments, and new notes for 7 of them.

## 1.5.1 (22 December 2026)

**One new chip, solved from nothing, and corrections that came from real recordings.**

- **New: WR550400 / WR550402**, the voice chips of a pirate cartridge of Moero!! Pro Yakyuu. We found no emulator that has them.
  we worked out their format and decoder from krzysiobal's captures of the real chips, and all 16 voices come out exact.
- **uPD7756C and uPD7755C: corrected.** The emulator that we followed adds a tiny pause every 256 codes. The real chip doesn't, in 5 recordings of cartridges. The treble is cleaner now.
- **MSM6585: without the filter, like the Rinco Talkman.** You can turn it back on in Project properties. Older projects keep it.
- **VT369: right speeds in PAL.** A real PAL console showed that the samples play 0.9% slower there. PAL projects do the same now, with the same pitch as before.
- **The list of expansions has a scroll bar**, like the classic FamiStudio, and the window is much smaller. The options of each chip only show when the chip is ticked.
- M50805: a second recording of a real cartridge confirms the circuit of 1.5.0. VT32: its speed, confirmed again.

## 1.5.0 (22 December 2026)

One new chip, one big accuracy improvement, and a lot of measuring.

- **New: 3-bit ADPCM (Taikee TK-8007).** Nobody knows the name of this chip. Its decoder is proved with the sounds of a real cartridge (NJ033),
  and a recording of a console showed that the documents have the wrong clock.
- **M50805: the sound of the cartridge.** The circuit between the chip and the console is now simulated, with its filters and its distortion, and at its real loudness.
  You can still choose the chip alone. Older projects keep it, so they sound the same.
- VT369: its 2 speeds, found in recordings of real consoles. Nothing had to change.
- VT32 and uPD7756C: checked again with dumps and with a real cartridge. Nothing had to change.
- An option that Bleu left unfinished now works: exporting separate channels without the triangle inside the DPCM file.
- New documents: `UNFINISHED - what Bleu started and never finished.md`, and new findings for each chip.
- The first half of the WR550402, a speech chip.
- Tests: 4 new ones, and the tool that takes pictures of the app doesn't show a window anymore.

## 1.4.1 (22 December 2026)

Research and accuracy, no new chips.

- VT32 corrected with real consoles: channel 1 plays at 16,727 Hz and channel 2 at 15,980 Hz (before, both at 16,124 Hz). Each channel has its own speed register.
  Your projects keep their notes, pitch and loudness.
- Project properties and the Registers tab show the 2 speeds of the VT32.
- The About page shows the version of the Dream Update.
- New documents: list of all the NES sound chips, VT02, VT1682, 3-bit ADPCM and other chips. All the files are in folders.

## 1.4.0 (22 December 2026)

- New: VT32 and M50805.
- VT369: 4 speeds, 3 ways of mixing, decoder confirmed with a real ROM.
- Expansion menu in order (VT02, VT32, VT369...). New icons, bug fixes.

## 1.3.0

- New: YM2413, VT369 and uPD7755C.
- VT02: DMA mode for the PCM channel.
- MMC5 PCM in NSF and ROM. The 2A03 PCM sounds better there too.
- "DPCM Samples" is now called "Samples".

## 1.2.0

- New: MMC5 PCM, NEC uPD7756C and OKI MSM6585.

## 1.1.x

- 1.1.2: longer expansion list, so VT02 isn't hidden.
- 1.1.1: VT02 improvements and icons, About page.
- 1.1.0: new, VT02.

## 1.0.x

- 1.0.2: better PCM and its options in the UI.
- 1.0.1: 2A03 PCM in NSF and ROM.
- 1.0.0: 7-bit PCM on the 2A03.
