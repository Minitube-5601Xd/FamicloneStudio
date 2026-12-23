# How to use the new chips

For FamiStudio: Dream Update 1.5.4.

## Turn on a chip

1. Click the gear next to the name of the project, then "Expansions".
2. Tick the chips. **Click one to read what it is.** You can mix as many as you want.
3. The options of each chip (speed, filter...) show up when it's ticked.

## Two kinds of chips

**Chips that play notes**: YM2413 (FM) and the squares, triangle and noise of the VT02. Use them like the ones that you know. The YM2413 has its own instruments: make one with the + of the instruments.

**Chips that play samples**: all the others, the PCM channel of the VT02 and the one of the MMC5. They work like the DPCM:

1. Load a WAV with the folder icon of "Samples" (8 seconds at most).
2. Give the sample to a key of an instrument: click the sample icon of the instrument, then a key of the piano.
3. Write that note in the channel of the chip. FamiStudio converts the sample to the format of the chip by itself.

The same instrument works in all the sample channels, so you can move a drum from one chip to another and hear the difference.

## Make a voice from text

Click the + of "Samples" and pick "Make a Voice from Text...". Write something, pick a voice, its speed and its pitch, listen, and accept. It uses the voices of your Windows, so it needs no internet. You can add more voices and languages in the settings of Windows.

## Which chip for what?

| You want | Try | Why |
|---|---|---|
| Clean samples | VT02 PCM, MMC5 PCM, DRIPGAME, MSM6585 | 8 bits, or ADPCM at up to 32 kHz |
| Chords with samples | VT369 | 4 voices, each one with its volume |
| Drums | VT32, or the DPCM as 7-bit PCM | 2 channels: kick and snare in one, cymbals in the other |
| Two guitars, or a sample with fades | DRIPGAME, VT369 | The only sample chips where the volume track and the volume envelopes work |
| Crunchy samples | 3-bit ADPCM, uPD7756C, WR550400 | Few bits and low speeds |
| Shouts, dirty and loud | 4-bit DAC (City Fighter IV) | 16 uneven levels |
| A robot | Asder PC-95, TMS5220, M50805 | They don't play samples. They make a voice from scratch |
| FM | YM2413 | 9 channels, or 6 and 5 drums |

## Tips for the speech chips

- Use one voice, clean, without music, echo or other sounds. They don't understand drums or chords.
- They keep the pitch of the voice, so they can sing: see the demo "Daisy Bell".
- **Asder PC-95**: the clearest one in our tests, but it is almost a tie. A long sample can take 2 or 3 seconds to convert. Its voice starts 43 ms after the note, like the real chip.
- **TMS5220**: relative of the Speak & Spell. The classic robot.
- **M50805**: the roughest one. In Project properties you can pick the sound of its cartridge, louder and distorted, or the chip alone.

## Good to know

- **Most of the new chips only play in the app and in WAV, MP3 and videos.** The 2A03 7-bit PCM and the MMC5 PCM also play in NSF files and NES ROMs, if the MMC5 is the only expansion.
- In a ROM or an NSF, PCM has a slight buzz. The processor has to stop sending samples in every frame to play the rest of the song.
- If something is too loud or too quiet, use the mixer: the icon with 3 sliders next to the name of the project. For some chips nobody knows the real loudness.
- Projects with new chips only open in the Dream Update, and in this version or a newer one.
- If you save a project as text, the samples stay only as DPCM. It's how FamiStudio does it. Save it as .fms to keep them clean.

## Demos

| Demo | Style | Chips |
|---|---|---|
| **Daisy Bell** | Waltz of 1892. A computer sang it in 1961 | Asder PC-95, TMS5220, M50805, uPD7756C, DRIPGAME, YM2413 |
| **Soft Focus** | Shoegaze | VT369, MSM6585, VT32, YM2413 |
| **Paper Boats** | Slow alt rock, 6/8 | Asder PC-95, VT02, 3-bit ADPCM, WR550400 |

They are in `demos`, as projects and MP3. The instruments and the lyrics were made for them, except Daisy Bell, that is public domain. The voices were made with the voices of Windows, and then sung by the chips.
