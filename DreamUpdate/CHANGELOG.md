# FamicloneStudio - versions

Until 1.5.4 its name was FamiStudio: Dream Update.

Based on FamiStudio 4.5.5. Made throughout December 2026.

The second number usually goes up with new chips, and the third one with improvements and fixes.

## 1.7.2

A synth for the chips that play samples.

- New: Sample Synth. The FM and wavetable chips always had their own instruments, but the sample chips only had the WAVs that you could find. Now you can make them: 2 waves, or one that you draw, with FM, noise, filters, drive and envelopes. There are 25 sounds to start from, and a button that makes a random one. Everything you change plays through the chip you picked, so what you hear is what your song will play. It's in the + of the instruments and in the + of the samples.
- It makes up to 6 octaves at once, with a sample for each note, tuned for the speeds of that chip. Played by the emulated chips and measured, held notes are 4 cents off at worst, or 7 if they share samples. A held note is just a few cycles that repeat without a click, so 3 octaves of an organ take 6.3 KB in DPCM and 3.2 KB in the VT369.
- It also makes instruments for DPCM polyphony. In the list of chips, DPCM gives you samples for the DPCM channel, and Poly DPCM gives you a real Poly DPCM instrument: up to 16 waves that change along the note, with its volume, so you can play chords with it. If the polyphony was off, it gets turned on. A song with one of these instruments only opens from this version on.
- When you accept, the app goes to a channel that can play the new instrument.
- New: Make Octaves from It. Right-click any sample that you already have. It finds which note it is, you correct it if it's wrong, and you get an instrument with all the others.
- New: Drum Kit. 16 drums in one go, in the keys where MIDI files have them. Three kits: rock, electro and arcade.
- Changed your mind? Right-click one of those samples, or the Poly DPCM instrument, "Edit in the Sample Synth". It opens with everything as you left it, and your song gets the new sound.
- New option for WAV samples, "Cleaner DPCM". It looks for the best bits instead of deciding them one by one: 1 to 7 dB less noise, the same size, and a real NES plays it like any other sample. It's off until you turn it on, so your songs don't change. A song that uses it only opens from this version on.
- VT369, DRIPGAME and MXM-1: now a note can have a release, so instruments can fade away in these chips too.
- New demo, Night Bus Home. Synth pop for the MXM-1. 97 samples, and none of them was recorded: they all come from the synth.

## 1.7.1

A new chip, polyphony with as many voices as you want (up to 6), a new toy for your samples, and volumes measured from real cartridges.

- New chip: MXM-1, the mapper of Former Dawn, an NES game that is still being made. 8 channels of 8-bit PCM at 44.1 kHz, with an echo. It follows the emulator that its authors gave with the demo of the game. The chip isn't out yet, so it can still change.
- New: Hear It on Every Chip. Right-click a sample, and click the chips one by one to hear your sample through them. It sounds the same as in a song, and it tells you how many bytes it takes in each one.
- "Compare them all" gives each chip a score, how close it is to your original, and puts the best ones first. You can save one of them as a WAV, or all of them at once.
- Mixer: a new button, "Volumes of real cartridges". It sets the VRC6, VRC7, FDS, MMC5 and 5B as loud next to the NES as people measured them in real cartridges. The Disk System was almost 5 dB too quiet. Your songs only change if you press it.
- Mixer: the sliders of the FDS, VRC7 and 5B moved in big jumps, of up to 3.5 dB. Now they do what they say, within 0.13 dB. If a song had one of them away from 0, that chip can sound up to 1.6 dB different now, because before it was wrong. At 0 nothing changes.
- DPCM polyphony: now you choose how many voices, from 1 to 6. Fewer voices are louder and cleaner, more voices are quieter and noisier. It isn't in the list of chips anymore, because it isn't a chip: look for it in the first page of the project properties. Your songs with 3 voices sound the same.
- VT369: a new way to mix its 4 voices, "16 bits, x2". A dump of another 240-in-1 has about 190 sound programs, and 174 of them add the voices like this: 16 bits, twice as loud, and clipped at the limit. The option that was called "16 bits" is still there, but no game is known to use it. Old songs don't change. If you use the new one, versions before this can't open the song.
- 3-bit ADPCM: its decoder was found inside of the sound program of a real console, a MiWi 2. It has our 84 numbers and our rules, 43,008 cases and 0 different. Nothing changes, but it doesn't depend on an emulator anymore.
- Sunsoft 5B and VRC7: compared with a recording of a real cartridge and with the instruments read from the chip. They were already right.
- A test ROM for real consoles. It plays 100 known sounds, and a script reads the recording and says what that NES or famiclone does differently. It's in the folder of the tests.
- The texts of the app were rewritten, in English and Spanish. The descriptions of the chips, the tooltips, the About window. Same facts, fewer words.
- Five tooltips said "### MISSING ###", in the mixer and in the export window. They came like that from the original FamiStudio.
- Fixed: deleting a piece of a sample could fail if the sample had become shorter than the selection, for example after an undo.

## 1.7.0

DPCM polyphony: 3 more voices for a plain NES, without any sound chip.

- New "expansion": DPCM Polyphony. The CPU mixes 3 voices and the samples, and plays the result through the DPCM channel, that is part of every NES. You draw the waves like in the FDS, up to 16 per instrument.
- It exports to a NES ROM that plays it for real, with a picture of the wave, a light for each channel, and 4 sets of colors. The ROM plays the same bytes as the app, one by one, checked in an emulator with NTSC, PAL and Dendy consoles. No NSF, it needs all the time of the CPU.
- It sounds a bit rough, that's how the DPCM channel is, and it goes well with distorted guitars, organs and basses. There is a demo, [Basement Amp](demos), with its ROM.

### The famiclones, in the project properties

- New option, "Console Sound": NES / Famicom (2A03), Dendy / Pegasus (UA6527P) or NES on a chip (UM6561). In the UA6527P, the squares of 25% and 50% are swapped. The UM6561 has its own sound now: it adds its channels in a straight line, so the squares and the noise are 3 to 5 dB louder against the triangle, and the triangle goes back to 0 with a click when it stops. Both chips were checked with recordings of real consoles. The UM6561 also plays the bits of the DPCM samples backwards, as a listener reported in the NESdev forum.
- It only changes what you hear in the app. NSF files and ROMs don't need it, a real famiclone does it by itself.

### Chips

- The PCM of the 2A03 and the MMC5 was compared with a recording of a real console. The 7-bit PCM of the 2A03 was already right, 99.87% the same, and it doesn't change.
- The PCM channel of the MMC5 is 4.2 dB quieter, like in the real cartridge. Until now it was too loud. If a song uses it and you miss the old balance, turn it up in the mixer or in the sample. NSF files and ROMs don't change: the console always played them like this.
- uPD7756C: its DAC is now proven with the photos of an opened chip. It was right, nothing changes.
- uPD7756C: new option to have the voices as loud as in the real cartridges, much louder than the music. Measured in 3 recordings. By default, nothing changes.
- Asder PC-95: new option to hear it like the console, with the filters of its board. By default, the clean voice of the chip.
- M50805: when a voice is too loud, its filter now fails like the one of the real chip, 12 bits that wrap around. Read from captures of the chip. Normal voices sound the same.
- 4-bit DAC: the text of its option now has both numbers for how much it turns down the music, the one of the schematic and the one of a recording. They don't agree.

### Crashes

- Right click inside of a selection of notes closed the app. The menu asked for a picture that was only in the phone version. This was in 1.6.0 and 1.6.1 too.
- Drawing a wavetable or an envelope: pressing a key in the middle of the drawing could break the app, for example one that opens another instrument. Now the drawing ends first.
- Exporting over a file that is open in another program closed the app. Now it tells you.
- A robot used the app for more than 100,000 clicks, keys, drags and undos, with 8 songs and all the chips, and what it broke is fixed: clicks in the grid of the mixer, the border under the last item of a list, Enter and arrows in a list with nothing chosen, Space in an empty table, assigning a sample to a key, and copying values without a selection. Several of these come from the original FamiStudio.

### Your song is safer

- If something fails, the app tells you, keeps the song open and lets you go on. If it can't go on, it saves a copy first.
- While you work, a copy of the unsaved song is kept apart. If the app or the computer dies, the next time you open it, it offers that copy. Your own file is never touched.
- Saving writes a new file first and changes it for the old one at the end, so a power cut or a full disk can't leave you with half a song.
- Saving and undoing are 5 to 10 times faster in big songs.

### Faster

- Songs with many voices and samples start right away. Converting the samples for the chips is slow, and it was done again each time you opened the song: "Soft Focus" took 13 seconds the first time you pressed play. Now they are kept (in the settings folder, 64 MB at most), and the new ones are converted while you look at the song.
- The converters are up to 5 times faster and give exactly the same, byte by byte: 2,570 conversions compared.
- Big changes in a song with a lot of samples: from 0.6 to 0.06 seconds.

### Undo

- A drag that was interrupted can be undone. Before, that change stayed out of the history.
- Undo also brings back the order of the lists after sorting them or renaming a sample.
- Deleting an instrument left its arpeggio, slide and attack in the empty notes. They showed up when you wrote a note there again.

### Sound

- Stereo: the exported file is exactly what you hear in the app, sample by sample. Before, two channels in the same place were added in the file and mixed like the chip in the app, and the file could be a bit louder. It's also faster to export.
- FDS: a very short click, the end of the last song, could be heard when you pressed play again and at the start of an exported file. It comes from the original FamiStudio.

## 1.6.1

The YM2413 is now identical to the real chip's best emulator, drums included.

- The YM2413 gives the same numbers as Nuked-OPLL, an emulator made from photos of the chip, sample by sample. The noise of the drums and the start and end of the notes are corrected.
- 10 of its 15 instruments change a little. The old ones were made by ear, by the author of the emulator that this one started from. The new ones are the ones of the chip.
- If you copied one of those instruments to a custom one in an old project, that copy doesn't change.
- The portable version doesn't change which program opens your .fms files anymore. Before, like the original one, it took them from your installed FamiStudio, just by opening it.
- Research: the official data sheet of the M50805 turned up, in a Mitsubishi book from 1987. It says the same as what we had worked out from the recordings: 8 stages, 12 bits, 10,000 samples per second. The app sounds the same.

## 1.6.0

New name, new logo, 2 more chips, and a lot of small things that people asked for in FamiStudio.

- The app is now called FamicloneStudio. It's still an unofficial FamiStudio fork, and it keeps your settings and opens all your projects.
- New logo, also in the small icons of the window and the taskbar.

### Chips

- New chip: TI TSP50C04, or LPC-D6. It's the Mandarin voice of the Subor V and the SB-97, two Famiclones with a keyboard. It was missing the shape of its pulse, and it was hidden in the manual all along. Checked with captures of a real SB-97 (0.94 to 0.99 alike).
- New chip: UMC UM5100, the voices of a bootleg of Moero!! Pro Yakyuu. It's like the DPCM of the NES, 1 bit per sample, but its steps grow and shrink. It wasn't in 1.5.4 because 3 things weren't known. Its voice ROM answered most of them. It's still less proven than the others, because nobody has recorded that cartridge.
- The ADPCM of the VT32 is corrected, with 1,896 samples from the ROM of a Lexibook console. It was the weakest chip. Its table has 57 steps and not 89, and 1,862 samples now end in silence like they should. Your samples change very little.
- The speech chip of the Asder PC-95 is now checked with its whole cartridge: 1,074 words, 0 wrong. Before, it was worked out from only one. It sounds the same as before.
- Research: the TV Pump Active has normal NES sound.

### Asked for in FamiStudio

The number is the one of its issue in the [GitHub of FamiStudio](https://github.com/BleuBleu/FamiStudio/issues).

- Hear the stereo while you compose. Right click on a channel of the sequencer > "Stereo Panning...". The export uses the same positions ([#187](https://github.com/BleuBleu/FamiStudio/issues/187), [#451](https://github.com/BleuBleu/FamiStudio/issues/451)).
- Import several songs from an NSF at once, with their real lengths. They share the instruments and the samples ([#159](https://github.com/BleuBleu/FamiStudio/issues/159), [#445](https://github.com/BleuBleu/FamiStudio/issues/445)).
- Export every song to its own WAV, MP3 or OGG: "All the songs (1 file each)" ([#398](https://github.com/BleuBleu/FamiStudio/issues/398), [#461](https://github.com/BleuBleu/FamiStudio/issues/461)).
- Stretch the selected notes: x2, x3, x1/2 and more. Right click on the selection > "Stretch Selection" ([#182](https://github.com/BleuBleu/FamiStudio/issues/182)).
- Save one instrument to a file: right click on it > "Save Instrument to File..." ([#387](https://github.com/BleuBleu/FamiStudio/issues/387)).
- The highest note isn't hidden under the icons of the effects anymore ([#379](https://github.com/BleuBleu/FamiStudio/issues/379)).
- A double click with a key held doesn't write 2 notes ([#430](https://github.com/BleuBleu/FamiStudio/issues/430)).

### Faster and smaller

- Exporting the channels apart, in stereo or as a video is up to 17 times faster in songs with many chips. The sound is exactly the same.
- The download is smaller: 58 MB with the demo songs, instead of 75. It doesn't include the parts of .NET that the app never uses.
- Almost 900 lines of repeated or unused code are gone.

### Fixed

- The drums of an imported NSF could start too loud or too quiet. Also from the original.
- 2 windows exporting at the same time broke each other's files. Also from the original.
- The update check looked at the original FamiStudio, so one day it would have told you to "update" to a version without these chips. Now it looks at FamicloneStudio.
- The title of the window and the welcome message show the version of FamicloneStudio, not the one of FamiStudio.

## 1.5.4

The big one: 2 new chips, voices from text, and new songs.

### Chips

- New: the speech chip of the Asder PC-95. We found no emulator that has it. It was worked out from the wires of a real chip while it says "apple", and now FamiStudio turns your samples into its language.
  Its decoder is much better than the one of 1.5.3: 23.5 dB from the real chip, instead of 12.6. In our tests it is as clear as the TMS5220, or a bit more.
- New: DRIPGAME, 2 channels of 8-bit PCM, each one with its own rate and volume. Quietust designed it for a homebrew game.
- The "CF4 DAC" is now the 4-bit DAC (City Fighter IV).
- The code of every chip was checked again. Nothing changed in their sound.
- Research: the "unknown" speech chip CSM04048N is a custom chip of Texas Instruments, a relative of the LPC-D6. It's in the notes, not in the app.
- The UM5100 isn't in the app. There is a datasheet and a drawing of its board, but 3 things that decide how it sounds aren't written anywhere. The notes explain it.

### App

- Make a voice from text. Click the + of the samples, write something, pick a voice of Windows, and it becomes a sample. It goes well with the speech chips. Only on Windows.
- Click a chip in Project properties to read what it is, where it was used and how to use it. The N163 channels only show with the N163.
- WAV files can last 8 seconds. It was 2.
- Loading a project with many samples is faster, and undo uses less memory.
- "About" has the new chips and more thanks.
- Fixed: exporting from the command line lost every channel after number 24. It's a bug of the original FamiStudio, but there it was hard to notice.
- Fixed: importing songs from another project could give strange names to repeated instruments, like "Bass (2) (3)". Also from the original.
- Fixed: the Linux, Mac and Android versions couldn't be built since the first new chip. Linux and Mac compile now, but nobody has run them. Android isn't checked.

### Songs and documents

- New demos: Daisy Bell (sung by the speech chips), Soft Focus (shoegaze) and Paper Boats (slow alt rock). They are in `demos`.
- There is a [guide](GUIDE.md) for the new chips.

## 1.5.3

Two new chips, and an unknown one solved on paper.

### Chips

- New: 4-bit DAC (City Fighter IV), the 4 bits of City Fighter IV, the pirate Street Fighter that shouts. It has the 16 uneven levels of its resistors, its capacitor, and its speed: 3,605 Hz.
  The speed and the capacitor come from a video with a real cartridge in 2 Famicoms.
- New: TI TMS5220 (LPC-PE), the English voice of the Chinese educational cartridges, a relative of the Speak & Spell. FamiStudio turns your samples into its frames, and it speaks a bit clearer than the M50805.

### App

- The list of expansions says what each chip plays: tones, FM, PCM, ADPCM or speech.
- "About" has 3 pages. With so many chips it was taller than the screen, and its button was outside.
- Fixed: in the Spanish registers of the Disk System, 2 names were written over their numbers. It's from the original FamiStudio.

### Research

- The speech chip of the Asder PC-95 is decoded, from krzysiobal's captures. It isn't in the app yet.

## 1.5.2

No new chips. Research, corrections that come from the manuals of the makers, and ideas that Bleu had in his TODO.

### Chips

- uPD7756C and uPD7755C: a voice starts 2.1 ms after the note, like NEC's manual says. Before, 0.5 ms.
- MSM6585: its filter follows the graph that OKI printed, within 0.8 dB up to 7.5 kHz. Only for projects with the filter turned on.
- VT16: it's the same sound as the VT02, so you already have it. The TV Pump Active doesn't seem to use its extras.
- LPC-D6, the speech chip of the Subor V: its format is solved on paper, thanks to a manual of Texas Instruments. It isn't in the app yet.

### App

- Snapping that follows the last note (right click on the snapping button). Bleu left it half written. If you resize a note, the snapping takes its length.
- Paste effect values from text (right click on the effects panel): for lists like `15 14 12 $0A`.
- The copies of a pattern light up when the mouse is over one of them.
- Square videos, 1080x1080 and 720x720.
- Fixed: the option "Snap Effect Values" was forgotten every time you closed the app. It's a bug of the original FamiStudio.
- Fixed: 2 Spanish texts that were cut.

### Research

- New notes for 7 chips, with the manuals of NEC, OKI, Yamaha and Texas Instruments.

## 1.5.1

One new chip, and corrections that came from recordings of real cartridges and consoles.

- New: WR550400 / WR550402, the voice chips of a pirate cartridge of Moero!! Pro Yakyuu. We found no emulator that has them.
  Their format comes from krzysiobal's captures of the real chips, and all 16 voices end exactly where they should.
- uPD7756C and uPD7755C: the emulator that we followed adds a tiny pause every 256 codes. The real chip doesn't, in 5 recordings of cartridges. The treble is cleaner now.
- MSM6585: without the filter, like the Rinco Talkman. You can turn it back on in Project properties. Older projects keep it.
- VT369: right speeds in PAL. A real PAL console showed that the samples play 0.9% slower there. PAL projects do the same now, with the same pitch as before.
- The list of expansions has a scroll bar, like the classic FamiStudio, and the window is much smaller. The options of each chip only show when the chip is ticked.
- M50805: a second recording of a real cartridge confirms the circuit of 1.5.0. VT32: its speed, confirmed again.

## 1.5.0

One new chip, and a lot of measuring.

- New: 3-bit ADPCM (Taikee TK-8007). Nobody knows the name of this chip. Its decoder is proved with the sounds of a real cartridge (NJ033),
  and a recording of a console showed that the documents have the wrong clock.
- M50805: the sound of the cartridge. The circuit between the chip and the console is now simulated, with its filters and its distortion, and at its real loudness.
  You can still choose the chip alone. Older projects keep it, so they sound the same.
- VT369: its 2 speeds, found in recordings of real consoles. Nothing had to change.
- VT32 and uPD7756C: checked again with dumps and with a real cartridge. Nothing had to change.
- An option that Bleu left unfinished now works: exporting separate channels without the triangle inside the DPCM file.
- New notes for each chip, and 4 new tests.

## 1.4.1

Research and accuracy, no new chips.

- VT32 corrected with real consoles: channel 1 plays at 16,727 Hz and channel 2 at 15,980 Hz (before, both at 16,124 Hz). Each channel has its own speed register.
  Your projects keep their notes, pitch and loudness.
- Project properties and the Registers tab show the 2 speeds of the VT32.
- The About page shows the version of the Dream Update.
- New documents: a list of all the NES sound chips, and notes for the VT02, the VT1682, the 3-bit ADPCM and others.

## 1.4.0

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
