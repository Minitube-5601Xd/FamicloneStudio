# FamiStudio: Dream Update

An unofficial fork of [FamiStudio](https://github.com/BleuBleu/FamiStudio), the NES music editor by BleuBleu, with the sound chips that the original doesn't have. Most of them come from forgotten Famicom cartridges, famiclones and plug & play consoles.

For the normal FamiStudio, go to [famistudio.org](https://famistudio.org/). Please don't send problems of this version to its author.

![The Dream Update](DreamUpdate/screenshot.png)

## Download

Windows 64 bits: get the ZIP from the [releases page](https://github.com/Minitube-5601Xd/FamiStudio-Dream-Update/releases/latest), unzip it and open `FamiStudio.exe`. It's portable, so it doesn't touch your normal FamiStudio.

## What's new

| Sound | Where it was used |
|---|---|
| 2A03 7-bit PCM | The sound chip of the NES itself. Many games play samples this way |
| MMC5 8-bit PCM | Shin 4-Nin Uchi Mahjong |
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
| DRIPGAME | The homebrew game Drip. The mapper is by Quietust |

The PCM of the 2A03 and the MMC5 also works in NSF files and NES ROMs. The other chips only play in the app and in WAV, MP3 and video.

Also: make a voice from text (Windows), a description of every chip, WAV samples of up to 8 seconds, and some fixes.

- [How to use the new chips](DreamUpdate/GUIDE.md)
- [Every NES sound chip we know of, and its status](DreamUpdate/CHIPS.md)
- [How accurate each one is, and how we know](DreamUpdate/ACCURACY.md)
- [Research notes, one per chip](DreamUpdate/research)
- [Versions](DreamUpdate/CHANGELOG.md)
- [Demo songs](DreamUpdate/demos)

## How accurate is it?

The goal was to be faithful to the hardware, not only to other emulators. For several of these chips there was no good documentation, or the documentation was wrong, so we worked from ROM dumps, captures of the pins, board drawings and recordings of real units. All of those were made and shared by other people (see the credits).

### Chips that we found no decoder for

- Asder PC-95. It was an unknown chip under a black blob. We worked out its whole format from a capture of its wires while it says "apple": it's a CELP decoder, like the ones in 90s telephones. Played from the bits alone, our version is 0.998 alike the output of the real chip (23.5 dB).
- WR550400 and WR550402. It was known that their data looked like ADPCM, but IMA didn't fit. It's OKI ADPCM with a 12-bit output that starts at 0. With our rules, all 16 voices end at exactly the right number, and they explain 97% to 99.6% of the recordings of the chips. We also worked out how their ROMs are organized.
- Mitsubishi M50805. We found no complete description of how it makes sound. Starting from Sean Riddle's die photos and recordings, we made a model of it: correlation of 0.991 to 0.999 over 8 phrases, and half of the samples are exactly equal. The circuit of the cartridge is simulated too, with its filters and distortion.

### Things that the emulators or documents had wrong

- uPD7756C: MAME stops the chip for a moment every 256 codes. The real one doesn't, and removing that makes the treble cleaner. It also starts 2.1 ms after the signal, like NEC's manual says, and not 0.5.
- VT32: the emulators we checked play both channels at 16,124 Hz. Three real consoles play the first one at 16,727 Hz and the second one at 15,980. The program of a fourth one shows why: each channel has its own speed register.
- 3-bit ADPCM: the documents say that its clock is 4.09 MHz. In the recording of a real console it's about 3.985. The sounds of a real cartridge also prove the decoder: 25 of 41 end at exactly 0, and changing any number of its table by just 1 leaves 12 or less.
- YM2413: we started from emu2413 and changed 5 details to get closer to Nuked-OPLL, which was made from photos of the silicon. The 15 instruments now have a correlation of 0.992 or more.
- City Fighter IV: the picture of its sound on the NESdev wiki comes from a rebuilt cartridge. We used the 4 resistors of the original, so its 16 levels are uneven like the real ones. The speed, 3,605 Hz, was measured in 2 Famicoms.

### The rest

| Chip | Compared with | Result |
|---|---|---|
| VT369 | 24 seconds of real ADPCM from the dump of a console | Our rules fit better than the 14 others we tried. The mixing of 2 real programs: 480,000 steps, 0 different |
| VT369 in PAL | A recording of a PAL console | 13,857.8 Hz in the console, 13,855.1 on paper |
| MSM6585 | A recording of a real Rinco Talkman, and OKI's databook | Speed within 0.5%. No filter by default, like the Talkman. The optional one is within 0.8 dB of OKI's graph |
| TMS5220 | The code of MAME | 1,328,400 samples, 0 different |
| 2A03 and MMC5 PCM, in NSF and ROM | The original samples | 4,506,252 samples, 0 wrong. The CPU has to pause them a bit in every frame, and that adds a buzz |
| VT02 | Its data sheet, and other emulators for the speed | A 440 Hz note plays at 439.999 Hz |
| DRIPGAME | The document of its designer | 8 of 8 rates right, volumes exact |
| Normal FamiStudio projects | The original FamiStudio | 282 exported files, 0 different |

For the speech chips there are converters that turn your own samples into what each chip understands. As a test, the speech recognizer of Windows got 56 of 60 spoken digits through the Asder PC-95, 55 through the TMS5220 and 54 through the M50805.

### What we don't know

- Nothing was played on a real console. The comparisons use data and recordings, and many of those are compressed videos.
- The Asder PC-95 is proved with a single word, because it's the only one that was captured.
- The ADPCM mode of the VT32 is the least certain part. It comes from a single emulator.
- The loudness of several chips next to the 2A03 is unknown.

If you have the hardware and something sounds wrong, please open an issue. A recording by cable would help a lot.

The numbers, the methods and the mistakes that we made on the way are in [ACCURACY.md](DreamUpdate/ACCURACY.md) and in the [research notes](DreamUpdate/research). The [tests](DreamUpdate/tests) are there too.

## Good to know

- Projects that use new features can't be opened by the original FamiStudio.
- It's tested on Windows. The Linux and Mac versions compile, but nobody has run them. The Android version isn't checked.

## Build it

Only needed if you want to change the code. With the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), on Windows:

```
dotnet build FamiStudio/FamiStudio.csproj -c Release
```

Then open `FamiStudio/bin/Release/net8.0/FamiStudio.exe`.

## Credits

- FamiStudio: BleuBleu and its contributors.
- Dream Update: idea, research and direction by [Minitube-5601Xd](https://github.com/Minitube-5601Xd). Programming by Claude.
- The people who made this possible: krzysiobal, NewRisingSun, lidnariq, Sean Riddle, Quietust, the NESdev community, MAME, emu2413, Nuked-OPLL, Furbtendulator and YukiNES.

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
