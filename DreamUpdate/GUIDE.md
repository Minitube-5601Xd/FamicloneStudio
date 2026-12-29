# How to use the new chips

For FamicloneStudio 1.7.2.

## Turn on a chip

1. Click the gear next to the name of the project, then "Expansions".
2. Tick the chips. Click one to read what it is. You can mix as many as you want.
3. The options of each chip (speed, filter...) show up when it's ticked.

## Two kinds of chips

Chips that play notes: YM2413 (FM) and the squares, triangle and noise of the VT02. Use them like the ones that you know. The YM2413 has its own instruments: make one with the + of the instruments.

Chips that play samples: all the others, the PCM channel of the VT02 and the one of the MMC5. They work like the DPCM:

1. Load a WAV with the folder icon of "Samples" (8 seconds at most).
2. Give the sample to a key of an instrument: click the sample icon of the instrument, then a key of the piano.
3. Write that note in the channel of the chip. FamiStudio converts the sample to the format of the chip by itself.

The same instrument works in all the sample channels, so you can move a drum from one chip to another and hear the difference.

## DPCM polyphony: chords without any chip

The program of the NES mixes up to 6 voices and your samples, and plays all of it through the DPCM channel. Any NES can do it, no cartridge chip needed.

1. In the project properties, first page, choose how many voices you want in "DPCM Polyphony". You get that many channels: Poly 1, Poly 2...
2. Make an instrument for it with the + of the instruments, and pick or draw its wave, like in the FDS. It can have up to 16 waves, one after another, for a sound that changes. Or let the Sample Synth make one: it's the "Poly DPCM" option in its list of chips.
3. The DPCM channel still plays your drums, in the same mix.
4. To hear it on a real NES or an emulator: export, "NES ROM". For that it can't share the song with any expansion chip.

How many voices? They all share the same DAC, so each one you add makes the others quieter. Against a single voice, each one is 3.6 dB down with 2, 6 dB with 3, 8.1 with 4, 10.3 with 5 and 11.2 with 6. The hiss stays, so 1 to 3 is the sweet spot, and 6 is for big chords that don't mind some dirt.

It sounds a little rough, so give it things that like that: distorted guitars, organs, basses, brass. For a clean melody use the squares and the triangle, they stay free. High and quiet notes are its weak point.

In the ROM, left and right change the song, A or Start begin it again, and the other buttons change the colors.

## Make your own instruments for the sample chips

Click the + of "Instruments" (or the one of "Samples") and pick "Make an Instrument with the Sample Synth...".

1. Pick something in "Start from", or press "Surprise me" until you like what you hear.
2. Pick the chip. The samples are tuned for that one. If it isn't in your project, it gets added at the end.
3. Move things. It plays again by itself after each change, through the chip. Click the piano to hear other notes.
4. Draw your own wave in the box at the bottom left. Right click there makes it smoother.
5. Choose the first note and how many octaves, and accept. You get an instrument with a sample in each key, ready to use in the channel of that chip.

The first three chips of the list are the NES itself, and they aren't the same thing:

- DPCM: samples of 1 bit for the DPCM channel. One note at a time. If the project uses polyphony, they get mixed with the other voices.
- PCM: samples of 7 bits, also for the DPCM channel. Cleaner, but the CPU has to play them.
- Poly DPCM: no samples. You get an instrument with waves for the Poly channels, so you can play chords with it. If the polyphony is off, it gets turned on with 3 voices, and you can change that in the project properties. The instrument plays every note, one octave below the squares like all the Poly channels. The range that you choose decides how bright its waves are: the mixer can't play anything over 2 kHz, so waves for high notes have less in them. After that it's a normal instrument, and you can change its waves and its volume by hand.

"Hold the notes" decides how it works:

- On: each sample is a few cycles that repeat for as long as the note lasts, like in a wavetable chip. Very small. Good for basses, organs, strings and leads. The VT369, the DRIPGAME and the MXM-1 have a volume, so there the notes also fade in and out. In the other chips they start and stop at once.
- Off: the whole sound plays once. Good for drums, pianos, bells, and anything that changes along the way. It takes more space.

Some chips can't repeat a sample (the speech chips, the uPD7756C, the MSM6585 and a few more), so there the notes always play once.

"Share samples between notes" uses the other speeds of the chip to get several notes from one sample. It saves between a third and almost half of the space, and some notes end up a few cents off. In PAL it only helps the DPCM. In DPCM it's on by default, because there space matters.

Already have a sample? Right-click it, "Make Octaves from It...". It guesses its note. If the guess is wrong, move "Its note" until it's right, or everything will be out of tune. "Same length in every note" stretches the sound, and it can get a bit rough.

"Add a Drum Kit..." gives you 16 drums in one instrument: kick in the first key, snare in the third one, closed hat in the seventh one... the same keys as MIDI files if you leave the first note in C2, so an imported drum track finds its drums.

To change one of these later, right-click any of its samples (or the instrument itself if it is a Poly DPCM one), "Edit in the Sample Synth...".

And if you use WAV samples in the DPCM channel, open the sample in the list and try "Cleaner DPCM". Same size, less noise.

## Hear it on every chip

Not sure which chip fits your sample? Right-click it, "Hear It on Every Chip...", and click them one by one. What you hear is what your song would play, with the options of your project. The number on the right is how much space the sample takes in that chip. If you like one, turn it on in "Expansions", or save it as a WAV with the button.

Want numbers? Press "Compare them all". Each chip gets a score, 100% would be your original sample, and the best ones go first. It compares what you would hear, moment by moment, in each range of the sound. Volume and a small delay don't count. The speech chips lose with drums, that's normal, they only understand voices. A low score isn't bad, sometimes the dirty one is the good one.

"Save them all as WAV" makes a folder with every version, named with its place and its score.

## Make a voice from text

Click the + of "Samples" and pick "Make a Voice from Text...". Write something, pick a voice, its speed and its pitch, listen, and accept. It uses the voices of your Windows, so it needs no internet. You can add more voices and languages in the settings of Windows.

## Which chip for what?

| You want | Try | Why |
|---|---|---|
| Clean samples | MXM-1, VT02 PCM, MMC5 PCM, DRIPGAME, MSM6585 | 8 bits, or ADPCM at up to 32 kHz |
| Chords with samples | MXM-1, VT369 | 8 voices with echo, or 4. Each one with its volume |
| Drums | VT32, or the DPCM as 7-bit PCM | 2 channels: kick and snare in one, cymbals in the other |
| Two guitars, or a sample with fades | DRIPGAME, VT369, MXM-1 | The only sample chips where the volume track and the volume envelopes work |
| Crunchy samples | 3-bit ADPCM, uPD7756C, WR550400 | Few bits and low speeds |
| Dark, old and with hiss | UM5100 | 1 bit per sample, like the DPCM, but its steps change size |
| Horrible, muffled shouts | 4-bit DAC (City Fighter IV) | 16 uneven levels |
| A robot | Asder PC-95, LPC-D6, TMS5220, M50805 | They don't play samples. They make a voice from scratch |
| Chords on a plain NES | DPCM polyphony | Up to 6 voices and samples, no chip |
| FM | YM2413 | 9 channels, or 6 and 5 drums |

## Tips for the speech chips

- Use one voice, clean, without music, echo or other sounds. They don't understand drums or chords.
- They keep the pitch of the voice, so they can sing: see the demo "Daisy Bell".
- Asder PC-95: the clearest one in our tests, by very little. A long sample can take 2 or 3 seconds to convert. Its voice starts 43 ms after the note, like the real chip.
- LPC-D6 (TSP50C04): the child of the TMS5220. More detail and a rounder voice. In our measurements it's a bit closer to the original than the TMS5220 and the M50805.
- TMS5220: relative of the Speak & Spell. The classic robot.
- M50805: the loud and obnoxious one, a robot that screams at you. In Project properties you can pick the sound of its cartridge, louder and distorted, or the chip alone.

## Like the real machine, or easy to mix?

Some options let you choose. None of them is needed to make music.

- Project properties > Info > Console Sound: how your song sounds in a famiclone. Dendy / Pegasus swaps two of the square sounds. The NES on a chip has louder squares and drums, a bass that clicks when it stops, and dirty DPCM samples.
- µPD7756C Balance: "Like the cartridges" has the voices much louder than the music, as in the baseball games.
- Asder PC-95 Sound: "Like the console" adds the filters of its board, thinner and darker.
- 4-bit DAC Sound and M50805 Sound: with the circuit of the cartridge, or the chip alone.

## New in 1.6.0, not about chips

- Stereo: right click on a channel of the sequencer > "Stereo Panning...". You hear it right away, and WAV, MP3, OGG and videos use the same positions. NES files are always mono.
- Stretch notes: select them, right click > "Stretch Selection".
- Several songs of an NSF: pick them in the list when you import it. If the file says how long they are, you don't have to write the duration.
- One file per song: in the export window, choose "All the songs (1 file each)".
- One instrument to a file: right click on it > "Save Instrument to File...". To load it, use the folder icon of the instruments.

## If the app ever crashes (new in 1.7.0)

- While you have changes that aren't saved, the app keeps a copy of the song apart, every 10 seconds. If something goes wrong, open the app again and it asks if you want that copy back. Save it with "Save as" or over your file, as you prefer.
- Your own file isn't touched until you save.
- If you say no, the copy isn't lost: it stays in the AutoSaves folder, and its name starts with "Recovered".
- The option is the one of the automatic saves, in the settings.
- What failed is written in `CrashLog.txt`, in the folder "Recovery" of the settings. Send it with your report.

## Good to know

- Most of the new chips only play in the app and in WAV, MP3 and videos. The 2A03 7-bit PCM and the MMC5 PCM also play in NSF files and NES ROMs, if the MMC5 is the only expansion.
- Don't play the same sample on the 2A03 PCM and the MMC5 PCM at the same time. In a real Famicom they would almost cancel out.
- In a ROM or an NSF, PCM has a slight buzz. The processor has to stop sending samples in every frame to play the rest of the song.
- If something is too loud or too quiet, use the mixer: the icon with 3 sliders next to the name of the project. For some chips nobody knows the real loudness.
- For the expansions of real cartridges (VRC6, VRC7, FDS, MMC5, 5B), the mixer has a button: "Volumes of real cartridges". It puts them as loud as people measured them. Inside of a project it only changes that project.
- Projects with new chips only open in FamicloneStudio (before, Dream Update), and in this version or a newer one.
- If you save a project as text, the samples stay only as DPCM. It's how FamiStudio does it. Save it as .fms to keep them clean.

## Demos

| Demo | Style | Chips |
|---|---|---|
| Daisy Bell | Waltz of 1892. A computer sang it in 1961 | Asder PC-95, TMS5220, M50805, uPD7756C, DRIPGAME, YM2413 |
| Soft Focus | Shoegaze | VT369, MSM6585, VT32, YM2413 |
| Paper Boats | Slow alt rock, 6/8 | Asder PC-95, VT02, 3-bit ADPCM, WR550400 |
| Basement Amp | Heavy rock, also a NES ROM | DPCM polyphony, no chip |
| Night Bus Home | Synth pop. Every sound comes from the Sample Synth | MXM-1 |

They are in `demos`, as projects and MP3. The instruments and the lyrics were made for them, except Daisy Bell, which is public domain. The singing starts as a voice of Windows, and then the chips sing it.
