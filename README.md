# <img src="FamiStudio/Resources/Icons/FamiStudio_64.png" width="40" alt=""> FamicloneStudio

I always wanted to use 7-bit PCM in [FamiStudio](https://github.com/BleuBleu/FamiStudio), the NES music editor by BleuBleu. That was the first version of this fork. Then I kept going, and now it has 15 sound chips that the original doesn't, most of them from forgotten Famicom cartridges, famiclones and plug & play consoles. It can also play chords on a plain NES, without any chip.

Until version 1.5.4 its name was FamiStudio: Dream Update.

This is an unofficial FamiStudio fork. For the normal FamiStudio, go to [famistudio.org](https://famistudio.org/), and please don't send problems of this version to its author.

![FamicloneStudio](DreamUpdate/screenshot.png)

## Download

Windows 64 bits: get the ZIP from the [releases page](https://github.com/Minitube-5601Xd/FamicloneStudio/releases/latest), unzip it and open `FamiStudio.exe`. It's portable, so it doesn't touch your normal FamiStudio.

## What's new

| Sound | Where it was used |
|---|---|
| 2A03 7-bit PCM | The sound chip of the NES itself. Many games play samples this way |
| MMC5 8-bit PCM | Shin 4-Nin Uchi Mahjong |
| DPCM polyphony | Not a chip: the NES mixes 3 voices and your samples by itself, and plays them through the DPCM channel |
| V.R. Technology VT02 | Famiclones and plug & play consoles |
| V.R. Technology VT32 | Consoles like the FC Pocket, RS-20 and NX-85 |
| V.R. Technology VT369 | 240-in-1 mini arcades |
| NEC uPD7755C / uPD7756C | Jaleco games, like the Moero!! series |
| OKI MSM6585 | Rinco Talkman |
| Mitsubishi M50805 | Family Trainer 3: Aerobics Studio |
| TI TMS5220 | Chinese educational cartridges |
| Asder PC-95 speech chip (real name unknown) | An English course sold in Korea |
| WR550400 / WR550402 | A pirate copy of Moero!! Pro Yakyuu |
| 3-bit ADPCM | Taikee TK-8007 consoles, and a pirate Samurai Spirits |
| 4-bit DAC | City Fighter IV, a pirate fighting game |
| Yamaha YM2413 | Family Noraebang, a Korean karaoke cartridge |
| TI TSP50C04, or LPC-D6 | Subor V and SB-97, Chinese famiclones with a keyboard |
| UMC UM5100 | Another pirate copy of Moero!! Pro Yakyuu |
| DRIPGAME | The homebrew game Drip. The mapper is by Quietust |

The PCM of the 2A03 and the MMC5 also works in NSF files and NES ROMs, and the DPCM polyphony in NES ROMs. The other chips only play in the app and in WAV, MP3 and video.

Other things that it adds:

- Voices made from text (only on Windows), and samples of up to 8 seconds.
- Hear your song like in two famiclones: a Dendy / Pegasus, or a NES on a chip.
- Stereo that you can hear while you compose.
- Import several songs from an NSF at once, and export every song to its own file.
- Stretch the selected notes, and save one instrument to a file.
- Click any chip to read what it is.
- If the app or the computer dies, it offers you the song back. Many bugs are fixed too, some of them from the original.

- [How to use the new chips](DreamUpdate/GUIDE.md)
- [Every NES sound chip I know of, and its status](DreamUpdate/CHIPS.md)
- [How accurate each one is](DreamUpdate/ACCURACY.md)
- [Research notes, one per chip](DreamUpdate/research)
- [Versions](DreamUpdate/CHANGELOG.md)
- [Demo songs](DreamUpdate/demos)

## How accurate is it?

I just wanted it to be accurate, to the real hardware and not only to other emulators. Some of these chips have no good documentation, so the work started from ROM dumps, captures of the pins, board drawings and recordings of real units. I didn't make any of those. Other people did and shared them, and they are in the credits.

### Chips I found no decoder for

- Asder PC-95. A chip under a black blob that nobody seemed to know. krzysiobal recorded its wires while it says "apple", and that was enough to get the whole format. It's a CELP decoder, like the ones in 90s telephones. From the bits alone, the result is 0.998 alike the output of the real chip (23.5 dB). Later I could check the format with the whole cartridge: 1,074 words, 0 wrong.
- LPC-D6. The format was in a manual of Texas Instruments, and the shape of its voice was hidden there in the listing of an example program. It's 0.94 to 0.99 alike the captures of a real SB-97, also by krzysiobal.
- WR550400 and WR550402. People knew that their data looked like ADPCM, but IMA didn't fit. It's OKI ADPCM, with a 12-bit output that starts at 0. With those rules, all 16 voices end at exactly the right number, and they explain 97% to 99.6% of the recordings of the chips.
- Mitsubishi M50805. This one is a model built on Sean Riddle's die photos and recordings, and Mitsubishi's data sheet of 1987 agrees with it. Correlation of 0.991 to 0.999 over 8 phrases, and half of the samples are exactly equal. The filters and the distortion of the cartridge are simulated too.

### Things that the emulators out there might have had wrong

- uPD7756C. MAME stops the chip for a moment every 256 codes. In 5 recordings of real cartridges that doesn't happen, and without the pause the treble is cleaner. It also starts 2.1 ms after the signal, like NEC's manual says, and not 0.5. Its DAC, 9 bits with equal steps, was checked by counting the transistors in emu-russia's drawing of an opened chip.
- VT32. The emulators I checked play both channels at 16,124 Hz. Three real consoles play the first one at 16,727 Hz and the second one at 15,980. The program of a fourth console shows why: each channel has its own speed register. Its ADPCM was different too: the table has 57 steps and not 89. With the 1,896 samples of a Lexibook console, 1,862 end in silence like they should. With the rules of the emulators, 1,480 at most.
- 3-bit ADPCM. The documents say 4.09 MHz for its clock. In the recording of a real console it's about 3.985.
- YM2413. It gives the same numbers as Nuked-OPLL, sample by sample, drums included. Nuked-OPLL comes from photos of the silicon. The code started from emu2413.
- City Fighter IV. The picture of its sound on the NESdev wiki is from a rebuilt cartridge. Here it uses the 4 resistors of the original one, so the 16 levels are uneven like the real ones. The speed, 3,605 Hz, was measured in 2 Famicoms.

I could be wrong about some of these too. If you know better, please tell me.

### The rest

| Chip | Compared with | Result |
|---|---|---|
| VT369 | 24 seconds of real ADPCM from the dump of a console | These rules fit better than the other 14 that were tried. The mixing of 2 real programs: 480,000 steps, 0 different |
| VT369 in PAL | A recording of a PAL console | 13,857.8 Hz in the console, 13,855.1 on paper |
| 3-bit ADPCM | The sounds of a real cartridge | 25 of 41 end at exactly 0. Change any number of the table by 1, and it's 12 or less |
| MSM6585 | A recording of a real Rinco Talkman, and OKI's databook | Speed within 0.5%. No filter by default, like the Talkman. The optional one is within 0.8 dB of OKI's graph |
| TMS5220 | The code of MAME | 1,328,400 samples, 0 different |
| 2A03 and MMC5 PCM | A recording of a real console that plays 256 known bytes, by rainwarrior | 99.87% and 99.90% the same |
| DPCM polyphony | Its NES ROM, in the emulator Mesen 2 | 691,344 bytes, 0 different, in NTSC, PAL and Dendy |
| 2A03 and MMC5 PCM, in NSF and ROM | The original samples | 4,506,252 samples, 0 wrong. Like in a real game, the CPU pauses them a bit in every frame, and that leaves a soft buzz |
| VT02 | Its data sheet, and other emulators for the speed | A 440 Hz note plays at 439.999 Hz |
| UM5100 | Its voice ROM, against a recording of the original game | 12 of its 16 voices found, all at the same speed. Nobody has recorded the cartridge yet |
| DRIPGAME | The document of its designer | 8 of 8 rates right, volumes exact |
| Normal FamiStudio projects | The original FamiStudio | 282 exported files, 0 different |

The speech chips can say your own samples. To test that, 60 spoken digits went through each one, and then through the speech recognizer of Windows. It got 56 with the Asder PC-95, 55 with the TMS5220 and 54 with the M50805. The LPC-D6 is newer and wasn't in that test.

### What I don't know

- How it sounds on a real console. I haven't tried any of this on one. The comparisons use data and recordings, and many of those are compressed videos.
- If the UM5100 sounds like its cartridge. There is no recording of it. With the cartridge and a multimeter you could check its speed: pin 19 should read about 20,300 Hz while it speaks.
- How the ADPCM of the VT32 sounds in a console. It was checked with data, not with a recording.
- How loud several of these chips are next to the 2A03.

If you have the hardware and something sounds wrong, please open an issue. A recording by cable would help a lot.

## Good to know

- Projects that use the new chips can't be opened by the original FamiStudio. Projects of the Dream Update open here without problems.
- I've only used it on Windows. The Linux and Mac versions compile, but nobody has run them, and the Android one isn't checked.

## Build it

Only needed if you want to change the code. With the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), on Windows:

```
dotnet build FamiStudio/FamiStudio.csproj -c Release
```

Then open `FamiStudio/bin/Release/net8.0/FamiStudio.exe`.

## Credits

- FamiStudio is by BleuBleu and its contributors.
- The idea, the research and the direction of FamicloneStudio are mine ([Minitube-5601Xd](https://github.com/Minitube-5601Xd)). The programming is by Claude, and so is a good part of the analysis.
- None of this would exist without krzysiobal, NewRisingSun, lidnariq, rainwarrior, Sean Riddle, emu-russia, Quietust, the NESdev community, MAME, emu2413, Nuked-OPLL, Furbtendulator and YukiNES. Thank you!

License: MIT, like the original. Some parts come from MAME and emu2413, see [the licenses](DreamUpdate/THIRD-PARTY-LICENSES.md).

---

*The README of the original FamiStudio:*

# Welcome to the FamiStudio GitHub page
This is the GitHub page of FamiStudio, which is intended for people wanting to view/download the source code or report bug fixes.

**If you are simply interested in installing FamiStudio, please visit [famistudio.org](https://famistudio.org/) or [itch.io](https://bleubleu.itch.io/famistudio).**

For any questions, you can reach me at [famistudio@outlook.com](mailto:famistudio@outlook.com).

## Compiled versions
All releases are available in the [Releases](https://github.com/BleuBleu/FamiStudio/releases) section. If you are on Windows, simply download and run the .MSI installer and a shortcut to FamiStudio will be placed in your Start menu.

## Compiling
FamiStudio is composed of a few projects:
- The main FamiStudio application is written in C#. We currently target .NET 8.0 on all platforms.
- NesSndEmu, NotSoFatso, ShineMp3, Vorbis & GifDec are C++ DLLs and binaries are provided since they rarely change. 
- The Setup project (Windows only)

### Windows
On Windows, Visual Studio 2022 is used for development, but VS Code with the C# plugin should work too. The project contains everything, including both DLLs and the Setup project. In you plan to recompile the C++ DLLs, you will need to install C++ support in Visual Studio. The Setup project is built using the "Microsoft Visual Studio Installer Projects" extension which can be installed from Visual Studio in the "Extensions and Updates" menu.

### MacOS
On MacOS, VS Code is used for development, but Visual Studio for Mac might work too. The C++ DLLs can be compiled using a little shell script "build_macos.sh" that is located in the each of the folders. No fancy makefile here. [PortAudio](http://www.portaudio.com/) and [RtMidi](https://www.music.mcgill.ca/~gary/rtmidi/), which are used for audio output and MIDI input respectively have been pre-compiled using Homebrew and are likely not going to change often. The Application bundle is updated manually at each release.

### Linux.
On Linux, VS Code is used for development. Much like MacOS, a little shell script, "build_linux.sh" is provided to compile each of the C++ DLLs. No makefile is provided at the moment. [OpenAL Soft](https://openal-soft.org/) is provided as a precompiled AMD64 binary with ALSA support, if you recompile your own you will need to replace libopenal32.so or edit the [dllmap](https://www.mono-project.com/docs/advanced/pinvoke/dllmap/) (FamiStudio.exe.config) to point to the correct library. Same for [RtMidi](https://www.music.mcgill.ca/~gary/rtmidi/) which is provided as librtmidi.so.

### Android
On Android, Visual Studio 2022 is used and we target API level 33 (Android 13.0), but support a minimum version API level of 26 (Android 8.0, Oreo), so make sure to test features on all versions in between. The C++ DLLs needs to be compiled manually for all 3 architectures (x64, ARM, ARM64) whenever there is a change. 

## Contributing
I'm hesitant to take unsolicited pull requests. If you want to contribute a feature, please get in touch with me first so we can come up with a plan. This will avoid wasting both your time and mine.

## Platforms, Feature Parity & Testing
Assuming we agree on a feature to be developed, I expect:
- All features needs to be implemented and tested on all 4 platforms (Windows, MacOS, Linux and Android). 
- Testing must include Hi-DPI scaling on Windows (150% and 200%), Retina display on MacOS, 100%/200% on Linux as these have been know to break often.
- Any feature that impacts the music needs to be integrated to all import/export format (FamiTracker, NSF, FTI, etc.)
- Any new feature needs to be added to the NSF driver (including its multi-expansion chip variant) and needs to be toggeable if it has a cost (RAM or CPU cycles).
- New features need to be integrated with any of the 3 unit tests that applies (Sound engine code similarity, NSF import/export and sound emulation tests).
- Documentation needs to be updated as well.

## Contact
Please open issues contact me if you find bugs or have feature suggestion ideas. 
You can find me:
- On the [NESDEV Forums](https://forums.nesdev.com/) as BleuBleu 
- On Twitter [@NesBleuBleu](http://www.twitter.com/nesbleubleu)
- On [YouTube](https://www.youtube.com/channel/UC-dGLo2XZqXNA_aOYjaucgA?view_as=subscriber)
- On [Itch.io](https://bleubleu.itch.io/famistudio)
- On the [FamiStudio Discord](https://discord.gg/QRCMe595Pv)
