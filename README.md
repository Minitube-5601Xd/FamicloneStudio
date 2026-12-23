# FamiStudio: Dream Update

An **unofficial** fork of [FamiStudio](https://github.com/BleuBleu/FamiStudio), the NES music editor by BleuBleu, with the sound chips that the original doesn't have. Most of them come from forgotten Famicom cartridges, famiclones and plug & play consoles.

For the normal FamiStudio, go to [famistudio.org](https://famistudio.org/). Please don't send problems of this version to its author.

![The Dream Update](DreamUpdate/screenshot.png)

## What's new

| Sound | Where it comes from |
|---|---|
| **7-bit PCM of the 2A03** and **8-bit PCM of the MMC5** | Also in NSF files and NES ROMs |
| V.R. Technology **VT02**, **VT32**, **VT369** | Famiclones and plug & play consoles |
| NEC **uPD7755C / uPD7756C** | Jaleco's Moero!! games |
| OKI **MSM6585** | Rinco Talkman |
| Mitsubishi **M50805** | Family Trainer 3: Aerobics Studio |
| TI **TMS5220** | Chinese educational cartridges |
| **Speech chip of the Asder PC-95** | A Korean English course. We found no other decoder for it |
| **WR550400 / WR550402** | A pirate baseball cartridge |
| **3-bit ADPCM** | Taikee TK-8007 consoles |
| **4-bit DAC (City Fighter IV)** | A pirate fighting game that shouts |
| Yamaha **YM2413** | A Korean karaoke cartridge |
| **DRIPGAME** | A homebrew mapper by Quietust |

Also: make a voice from text (Windows), a description of every chip, WAV samples of up to 8 seconds, and some fixes.

- [How to use the new chips](DreamUpdate/GUIDE.md)
- [Every NES sound chip we know of, and its status](DreamUpdate/CHIPS.md)
- [How accurate each one is, and how we know](DreamUpdate/ACCURACY.md)
- [Research notes, one per chip](DreamUpdate/research)
- [Versions](DreamUpdate/CHANGELOG.md)
- [Demo songs](DreamUpdate/demos)

## How accurate is it?

The goal was to be faithful to the hardware, not only to other emulators. Every chip says what it was compared with. Some examples:

- 282 exports of normal projects are identical to the ones of the original FamiStudio.
- The Asder PC-95 is 23.5 dB from the output pins of a real chip, in the only word that was captured.
- The TMS5220 gives the same samples as MAME.

**What we haven't checked**: nothing was played on a real console. The ADPCM mode of the VT32 is the least certain part. The loudness of several chips next to the 2A03 is unknown. If you have the hardware and something sounds wrong, please open an issue. A recording by cable would help a lot.

## Good to know

- Most of the new chips only play in the app and in WAV, MP3 and video. NSF files and ROMs can use the PCM of the 2A03 and the MMC5.
- Projects that use new features can't be opened by the original FamiStudio.
- It's tested on Windows. The Linux and Mac versions compile, but nobody has run them. The Android version isn't checked.

## Build it

There is no installer yet. With the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), on Windows:

```
dotnet build FamiStudio/FamiStudio.csproj -c Release
```

Then open `FamiStudio/bin/Release/net8.0/FamiStudio.exe`.

## Credits

- **FamiStudio**: BleuBleu and its contributors.
- **Dream Update**: idea, research and direction by [Minitube-5601Xd](https://github.com/Minitube-5601Xd). Programming by Claude.
- **The people who made this possible**: krzysiobal, NewRisingSun, lidnariq, Sean Riddle, Quietust, the NESdev community, MAME, emu2413, Nuked-OPLL, Furbtendulator and YukiNES.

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
