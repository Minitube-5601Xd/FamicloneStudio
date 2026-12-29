# Tests

The results, explained: [ACCURACY.md](../ACCURACY.md).

| Folder | What it does |
|---|---|
| `App tests` | Runs the code of the real app: tuning, drums, encoders, every new chip, saving and loading, registers, channel limits. Also makes the demos and takes pictures of the UI |
| `App tests/scripts` | How to build and run all of them, see below |
| `App tests/results of 1.7.2`, `1.7.1`, `1.7.0`, `1.6.1`, `1.6.0` and `1.5.4` | What every test wrote with each version |
| `App tests/n163 channels.nsf` | 3 songs with 4, 1 and 8 channels of the N163, to test the NSF import. `mkn163.py` makes it |
| `DPCM polyphony in a ROM` | Plays the ROM of the app in the emulator Mesen 2, and compares every byte of the DPCM channel with the app. It has its own README |
| `YM2413 vs Nuked-OPLL` | Plays the same register writes on FamiStudio and on Nuked-OPLL and compares the sound. `exact comparison` is the one of 1.6.1: sample by sample, 0 different |
| `VT369 vs a real ROM` | Checks the VT369 decoder with the music and the sound program of the 240-in-1 dump: `python -I check.py` |
| `VT32 vs a real console` | Measures the speed of the VT32 in recordings of real consoles, and reads the sound program of the NX-85. `results.txt` has the numbers. `adpcm_rules.py` finds the rules of its ADPCM with the samples of a Lexibook |
| `VT369 vs real consoles` | Speed and filter of the samples in recordings of MiWi and Reactor consoles. `results.txt` has the numbers |
| `3-bit ADPCM vs a real console` | The decoder tested with the sounds of a cartridge (`results NJ033.txt`), and a recording of a console: speed and filter |
| `WR550400 and WR550402 vs the real chips` | Rebuilds the memory of both chips from the captures of their pins, decodes the 16 voices and compares them with the recordings |
| `MXM-1 vs its emulator` | 156 cases and the whole filter against the documented emulator. `rt.sh mxm1` runs it |
| `Sound test ROM for real consoles` | A ROM with 100 known sounds, and a script that reads a recording and says what the console does differently. It has its own README |
| `Expansion levels vs real cartridges` | How loud the VRC6, VRC7, FDS, MMC5, N163 and 5B are next to the 2A03, against the survey of the NESdev forum. `results.txt` has the numbers |
| `5B vs a real console` | Plays the register writes of rainwarrior's test on the app, and compares it with his recording |
| `3-bit ADPCM vs a real program` | Finds our decoder in the dump of a MiWi 2 and compares every case: `python -I check.py dump.bin` |
| `Linux and Mac` | GitHub's computers build the app on the three systems and compare how it sounds |
| `Other recordings (1.5.1)` | Speed, pauses and filter of real consoles and cartridges: VT369, VT32, uPD7756C, uPD7755C, MSM6585, and a second M50805. `results.txt` has the numbers |
| `Manuals and recordings (1.5.2)` | The filter of the MSM6585 from OKI's graph (`okifilter.py`), the LPC-D6 format from the manual of Texas Instruments (`d6.py`), and the notes and drums of the TV Pump Active (`heldnotes.py`, `drums.py`) |
| `M50805 cartridge circuit` | The complete simulation of the circuit, against a recording of a cartridge: `bash run.sh` (10 seconds) |
| `uPD7756C vs a real cartridge` | Speed and filter of a real Jaleco cartridge. `voice level in videos`: how loud the voice is against the music |
| `VT02 vs a real program` | Reads the PCM program of a mini arcade with a VT02 |
| `M50805 voice test` | Spoken digits before and after the M50805, the TMS5220, the Asder PC-95 and the 4-bit DAC (City Fighter IV). `digits.ps1` counts how many Windows understands, `mel_distance.py` compares the spectrum. Pass every new folder through `add_noise.py` first |
| `TMS5220 vs MAME` | The same phrases in FamiStudio and in the code of MAME, sample by sample |
| `City Fighter IV vs real consoles` | Speed, filter and loudness of its voices in a video with real consoles. `results.txt` has the numbers |
| `Asder PC-95 speech chip` | `decode_apple.py`: from the wires of the real chip to the sound, and then it compares the app with the chip. `the board (1.7.0)` finds the filters of the console in a recording. The rest are the steps that led there |
| `UM5100 vs its voice ROM` | A second decoder of the UM5100, and how its speed and its equal bits were found. It has its own README |
| `Subor V speech (LPC-D6)` | Reads every message of the Subor V, plays it with a second version of the chip, and compares the app with it and with the captures of a real SB-97. It has its own README |
| `VT369 vs Furbtendulator` | Compares the ADPCM decoder with Furbtendulator's, sample by sample |
| `2A03 and MMC5 PCM vs a real console` | The same bytes in the app and in a real console, by rainwarrior. Build `RealPcm.csproj`, copy the files of the app to its `bin`, give it `mmc5_test_2.s` and a folder, and compare with `compare.py` |
| `MMC5 PCM in NSF and ROM` | A small NES emulator that counts cycles, runs the exports and checks every PCM sample. |
| `Regression vs original FamiStudio` | 43 projects exported 7 ways with the original and this version: 282 files, 0 different |

## Run them again

Build FamiStudio (Release) first. The comparisons need Python 3 with numpy, and Git Bash for `run.sh`.

- App tests: in `App tests`, `dotnet build -c Release`, then `dotnet bin/AppTests.dll tuning drums sharing vt369enc vt369 vt369dec dma upd save regs limit vt32 vt369rates vt369mix m50805 preview adpcm3 m5circuit options tnd wr v151 v152 v153 v154 tables demohash`
  (faster: each one in its own process)
- The demos: `dotnet bin/AppTests.dll demo2` (VT32, VT369 and M50805) `demo3` (3-bit ADPCM and M50805 with its circuit) `demo4` (WR550400) and `demo5` (4-bit DAC and TMS5220). They overwrite the files in `demos`
- The tests of 1.6.0: `stereo0` to `2`, `stereospeed`, `onechip0` to `3`, `manysongs`, `nsfsongs0` to `2`, `saveinst`, `regrows`, `nsfdmc`, `playstop0`, and `update "<answer of GitHub>.json"`. `ui160 <song.fms> <songs.nsf>` stretches notes and takes pictures, no window is shown
- `d6 "<d6 messages.bin>"`: the LPC-D6. `vt32rom "<samples.bin>"`: the ADPCM of a Lexibook. The scripts of their folders make both files.
- The tests of 1.7.0: `poly` (DPCM polyphony), `polyrom [song.fms]` and `polysongs` (its ROM), `console` (famiclone sounds), `updlevel` and `asderboard` (the options of those chips). `ui170` takes the pictures
- The tests of 1.7.1: `onchips` (your sample on every chip), `closeness` (its score), `mxm1`, `vt369mix` and `polyvoices`
- The tests of 1.7.2: `synthloops`, `synthclicks`, `synthpresets`, `synthoctaves`, `synthsave`, `synthkits` and `synthdpcm` (the Sample Synth, measured in what each chip plays), `synthpoly` (its Poly DPCM instruments), `synthpolyrom` (a chord with three of them, as a ROM), and `cleandpcm`. `demosynth "<folder>"` makes the demo Night Bus Home. For the window: `ui` with the variable `SYNTH=1` (pictures), `SYNTH=2` (every chip, and hundreds of random changes) or `SYNTH=3` (every chip in a song that doesn't have it yet)
- The easy way for all of them is in `App tests/scripts`: `build.sh` makes the app and the tests in a temporary folder, `all.sh "results of 1.7.2"` runs the old tests, 4 at a time, and says what changed, and `rt.sh <mode>` runs one
- The robot: `fuzzall.sh <first seed> <seconds> [at] [view]` uses the app at random, 4 songs at a time, and looks for crashes, for undos that don't bring back everything, and for songs that change when they are saved. With `build.sh debug` first, it also runs the checks inside of the app. No window is shown
- `same <song>`: does it sound the same every time it's played? `stereotnd <song>` and `polystereo`: is the exported stereo the one of the app? `integrity <folder>`: are the songs healthy inside? `allchips <song.fms>` makes a song with 84 channels
- `recover1` to `3`: the app is killed with changes that aren't saved, and has to offer them back. `lockedfile`: saving and exporting over a file that is open. `selectionmenu`: the menu that crashed
- `slow <song>`: how long the usual things take in that song. With `SAMPLES=1`, how long each chip takes to convert its samples. `encoders.sh <name>`: what every converter gives with the sounds of all the demos, to compare 2 versions of the app
- To run the tests from another folder, put the path of the project in the variable `FAMICLONE_ROOT`
- The scripts work in the temporary folder. If something cleans it while they run, put another one in the variable `FAMICLONE_WORK`
- The tests use a copy of your settings, in `App tests/out/settings`. The app takes that folder from the variable `FAMICLONESTUDIO_SETTINGS`.
- `um "<full path>/ROM3.BIN"`: the UM5100. Then `python reference.py` in `UM5100 vs its voice ROM`
- `v154`: the Asder, DRIPGAME, 20,000 mixes of chips, and the command line. `voice`: voices from text. `speed`: how much processor each chip needs. `ranges`: the lowest and highest note of each demo
- `asder "<folder>"` plays the words of the capture with the app. Before and after it, `python decode_apple.py <capture> <folder>` in `Asder PC-95 speech chip`. The capture is from [krzysiobal's topic](https://forums.nesdev.org/viewtopic.php?t=18077)
- `wr` also checks the real ROMs of the WR550400 and WR550402 if they are in `App tests/out/wr`. They aren't kept, because they are the voices of the game. To make them, unpack the captures of
  [krzysiobal's topic](https://forums.nesdev.org/viewtopic.php?t=17478) in an empty folder and, there, `python "<full path>/roms.py" "<full path>/App tests/out/wr"` (needs numpy)
- `Other recordings (1.5.1)`: the scripts need numpy, `clock.py`, `clockscan.py` and `jumps.py` also scipy, and WAV files of 48 kHz, mono. `python clock.py file.wav 6153.8` follows the clock of a chip and says if it stops
- UI pictures: `dotnet bin/AppTests.dll ui <song.fms> <name> [rows]` (`rows`: expansions to tick in the window, like `9,15`. Raw RGBA files in `App tests/out/ui`, `python shots.py out/ui` turns them into PNG). No window is shown
- The functions of the piano roll of 1.5.2: `dotnet bin/AppTests.dll ui152 <song.fms>`, and `uivideo <song.fms> <ffmpeg.exe>` makes 6 square videos. No window is shown, and your clipboard and settings are not touched
- MMC5 PCM: `dotnet bin/AppTests.dll mmc5eng`, then `bash run.sh "<full path>/nesemu.exe" python` in `MMC5 PCM in NSF and ROM`
- YM2413: `gen.py` writes the sequences in the current folder (use `App tests/out/opll`), `dotnet bin/AppTests.dll opllseq` plays them on
  FamiStudio, `nk.exe <name>.txt <length> <name>.nk` on Nuked-OPLL, and `ana.py .fs .nk` compares them. `exact comparison` is the new test, sample by sample

- Regression: `bash run.sh <original> <new> <results folder> python` in `Regression vs original FamiStudio`. The first lines of the script say how to get the original.
- VT32: the scripts need numpy and WAV files of 48 kHz, mono. The videos are listed in `research/VT32 findings.md`.

Nuked-OPLL and the files of Furbtendulator are GPL. They are only used by these tests, FamiStudio contains no code from them.

The recordings, dumps, manuals and the GPL code that some of these tests need belong to other people. They are not in this repository.
