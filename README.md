# <img src="FamiStudio/Resources/Icons/FamiStudio_64.png" width="40" alt=""> FamicloneStudio

I always wanted 7-bit PCM in [FamiStudio](https://github.com/BleuBleu/FamiStudio), BleuBleu's NES music editor, so I made a fork for it. Then it got a bit out of hand. Now it also has 16 sound chips from forgotten Famicom cartridges, famiclones and plug & play consoles, including one horrible bootleg DAC.

It's an unofficial fork. The normal FamiStudio is at [famistudio.org](https://famistudio.org/), and if something breaks here, tell me and not BleuBleu. Until version 1.5.4 this was called FamiStudio: Dream Update.

![FamicloneStudio](DreamUpdate/screenshot.png)

## Download

Windows 64 bits. Get the ZIP from the [releases page](https://github.com/Minitube-5601Xd/FamicloneStudio/releases/latest), unzip it, open `FamiStudio.exe`. It's portable and it leaves your normal FamiStudio alone.

## The chips

| Chip | What it is |
|---|---|
| V.R. Technology VT02 | A second NES inside of the NES, plus 8-bit PCM. Famiclones and plug & play consoles |
| V.R. Technology VT32 | 2 channels of samples. FC Pocket, RS-20, NX-85 |
| V.R. Technology VT369 | 4 voices of samples. The 240-in-1 mini arcades |
| NEC uPD7755C / uPD7756C | The voices of Jaleco's baseball games, the Moero!! series |
| OKI MSM6585 | The Rinco Talkman |
| Mitsubishi M50805 | The voice of Family Trainer 3: Aerobics Studio |
| TI TMS5220 | The English teacher of the Chinese educational cartridges |
| TI TSP50C04 (LPC-D6) | The Mandarin voice of the Subor V and SB-97 |
| Asder PC-95 | The voice of an English course for Korean kids. Nobody seems to know the name of the chip |
| WR550400 / WR550402 | The voices of a pirate Moero!! Pro Yakyuu |
| UMC UM5100 | The voices of *another* pirate Moero!! Pro Yakyuu |
| 4-bit DAC | The thing that shouts in City Fighter IV. Four resistors and zero shame |
| 3-bit ADPCM | Another chip without a name, from the Taikee TK-8007 consoles |
| Yamaha YM2413 | FM! From Family Noraebang, a Korean karaoke cartridge |
| DRIPGAME | 8-bit PCM for a homebrew game, Drip. Designed by Quietust |
| MXM-1 | 8 channels of PCM with echo, for Former Dawn, an NES game that is still being made |

And without any extra chip:

- 7-bit PCM on the 2A03, and the 8-bit PCM of the MMC5. Both also work in NSF files and NES ROMs.
- DPCM polyphony. Up to 6 voices with your own waves, plus your samples, on a stock NES. The CPU mixes everything and plays it through the DPCM channel. You can export it as a NES ROM.

The other chips only play in the app and in WAV, MP3 and video.

## Other things

- Sample Synth: make your own instruments for the sample chips. Basses, strings, bells, drum kits, or a wave that you draw, tuned to every note of up to 6 octaves. It can also make the octaves from a sample that you already have, and instruments for DPCM polyphony.
- Cleaner DPCM: an option for WAV samples. Same size, less noise, and it still plays on a real NES.
- Hear it on every chip: right-click a sample and listen to it through all the chips. It also scores how close each one is to your sample, and saves them all as WAVs.
- Voices made from text (Windows only), and samples of up to 8 seconds.
- Hear your song like a Dendy or a NES on a chip would play it.
- Stereo while you compose, not only in the exported file.
- Import many songs of an NSF at once. Export each song to its own file.
- Stretch notes, save a single instrument to a file.
- If the app or the computer dies, you get your song back.

There is a [guide](DreamUpdate/GUIDE.md), some [demo songs](DreamUpdate/demos) and a [list of versions](DreamUpdate/CHANGELOG.md).

## Is it accurate?

That's what I care about the most. Not "sounds like another emulator", but like the real thing. So the work starts from data sheets, ROM dumps, captures of the pins, photos of opened chips and recordings of real units, and each chip is compared with whatever exists of it. I didn't make any of those recordings or dumps. The people who did are in the credits, and without them there is nothing here.

A few favourites:

- Asder PC-95: a black blob that nobody seemed to know. krzysiobal recorded its wires while it says "apple", and the whole format came out of that one word. Later I checked it with the entire cartridge: 1,074 words, 0 wrong.
- VT32: the emulators I looked at play its two channels at the same speed. Three real consoles don't. Its ADPCM table was different too.
- uPD7756C: MAME stops the chip for a moment every 256 codes. 5 recordings of real cartridges say that it doesn't.
- VT369: each game mixes its 4 voices with its own program. I went through a dump with about 190 of them, and the app now has the way that most of them use.
- YM2413: the same numbers as Nuked-OPLL, which comes from photos of the silicon. Sample by sample, drums included.
- DPCM polyphony: the ROM plays the same bytes that you hear in the app. More than 2 million compared, 0 different.

All the results, with the bad ones too, are in [ACCURACY.md](DreamUpdate/ACCURACY.md). There is also a [list of every NES sound chip I know of](DreamUpdate/CHIPS.md), and the [research notes](DreamUpdate/research), one per chip. Those are long.

What I don't know:

- How any of this sounds on a real console. I haven't tried it on one. Everything is compared with data and recordings that other people made, and many of those are compressed videos.
- If the UM5100 sounds like its cartridge. I can't find a recording of it. If you have the cartridge and a multimeter: pin 19 should read about 20,300 Hz while it speaks.
- How loud several of these chips are next to the 2A03.

If you have one of these and something sounds wrong, please open an issue. A recording by cable would make my day.

And if you have any NES, Famicom or famiclone and a flash cart: there is a [test ROM](DreamUpdate/tests/Sound%20test%20ROM%20for%20real%20consoles) that plays 100 known sounds in a minute. Record it, and a script says what your console does differently.

## Good to know

- Songs that use the new things can't be opened in the original FamiStudio. Songs from the Dream Update open here just fine.
- I only use it on Windows. The Linux and Mac versions compile, and an [automatic test](.github/workflows/linux-and-mac.yml) plays 5 songs on both: they sound exactly like on Windows, 0 samples different. But nobody has used their windows yet. The Android one isn't checked.

## Build it

Only if you want to change the code. With the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), on Windows:

```
dotnet build FamiStudio/FamiStudio.csproj -c Release
```

Then open `FamiStudio/bin/Release/net8.0/FamiStudio.exe`.

## Credits

- FamiStudio is by BleuBleu and its contributors. Its own README is [over there](https://github.com/BleuBleu/FamiStudio#readme).
- The idea, the research and the direction of FamicloneStudio are mine ([Minitube-5601Xd](https://github.com/Minitube-5601Xd)). The programming is by Claude, and so is a good part of the analysis.
- krzysiobal, NewRisingSun, lidnariq, rainwarrior, James-F, jrlepage, Something Nerdy Studios, Zaxnes, Sean Riddle, emu-russia, Quietust, David Haywood, 8bitSRMD, the NESdev community, MAME, emu2413, Nuked-OPLL, Furbtendulator and YukiNES. Thank you!

License: MIT, like the original. Some parts come from MAME and emu2413, see [the licenses](DreamUpdate/THIRD-PARTY-LICENSES.md).
