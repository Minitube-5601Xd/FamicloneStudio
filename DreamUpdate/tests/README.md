# tests

The results, explained: [ACCURACY.md](../ACCURACY.md).

| Folder | What it does |
|---|---|
| `App tests` | Runs the code of the real app: tuning, drums, encoders, every new chip, saving and loading, registers, channel limits. Also makes the demos and takes pictures of the UI |
| `App tests/results of 1.5.4` | What every test wrote with the final version |
| `App tests/demo songs` | The 5 songs of 1.5.4, as Python: notes, guitars, drums and the singing voice |
| `YM2413 vs Nuked-OPLL` | Plays the same register writes on FamiStudio and on Nuked-OPLL and compares the sound |
| `VT369 vs a real ROM` | Checks the VT369 decoder with the music and the sound program of the 240-in-1 dump: `python -I check.py` |
| `VT32 vs a real console` | Measures the speed of the VT32 in recordings of real consoles, and reads the sound program of the NX-85. `results.txt` has the numbers |
| `VT369 vs real consoles` | Speed and filter of the samples in recordings of MiWi and Reactor consoles. `results.txt` has the numbers |
| `3-bit ADPCM vs a real console` | The decoder tested with the sounds of a cartridge (`results NJ033.txt`), and a recording of a console: speed and filter |
| `WR550400 and WR550402 vs the real chips` | Rebuilds the memory of both chips from the captures of their pins, decodes the 16 voices and compares them with the recordings |
| `Other recordings (1.5.1)` | Speed, pauses and filter of real consoles and cartridges: VT369, VT32, uPD7756C, uPD7755C, MSM6585, and a second M50805. `results.txt` has the numbers |
| `Manuals and recordings (1.5.2)` | The filter of the MSM6585 from OKI's graph (`okifilter.py`), the LPC-D6 format from the manual of Texas Instruments (`d6.py`), and the notes and drums of the TV Pump Active (`heldnotes.py`, `drums.py`) |
| `M50805 cartridge circuit` | The complete simulation of the circuit, against a recording of a cartridge: `bash run.sh` (10 seconds) |
| `uPD7756C vs a real cartridge` | Speed and filter of a real Jaleco cartridge |
| `VT02 vs a real program` | Reads the PCM program of a mini arcade with a VT02 |
| `M50805 voice test` | Spoken digits before and after the M50805, the TMS5220, the Asder PC-95 and the 4-bit DAC (City Fighter IV). `digits.ps1` counts how many Windows understands, `mel_distance.py` compares the spectrum. Pass every new folder through `add_noise.py` first |
| `TMS5220 vs MAME` | The same phrases in FamiStudio and in the code of MAME, sample by sample |
| `City Fighter IV vs real consoles` | Speed, filter and loudness of its voices in a video with real consoles. `results.txt` has the numbers |
| `Asder PC-95 speech chip` | `decode_apple.py`: from the wires of the real chip to the sound, and then it compares the app with the chip. The rest are the steps that led there |
| `VT369 vs Furbtendulator` | Compares the ADPCM decoder with Furbtendulator's, sample by sample |
| `MMC5 PCM in NSF and ROM` | A small NES emulator that counts cycles, runs the exports and checks every PCM sample. |
| `Regression vs original FamiStudio` | 43 projects exported 7 ways with the original and this version: 282 files, 0 different |
| `Backup of the original files` | The source files of older versions. `1.5.0`, `1.5.1`, `1.5.2` and `1.5.3` have the ones of those versions |

## Run them again

Build FamiStudio (Release) first. The comparisons need Python 3 with numpy, and Git Bash for `run.sh`.

- App tests: in `App tests`, `dotnet build -c Release`, then `dotnet bin/AppTests.dll tuning drums sharing vt369enc vt369 vt369dec dma upd save regs limit vt32 vt369rates vt369mix m50805 preview adpcm3 m5circuit options tnd wr v151 v152 v153 v154`
  (faster: each one in its own process)
- The demos: `dotnet bin/AppTests.dll demo2` (VT32, VT369 and M50805) `demo3` (3-bit ADPCM and M50805 with its circuit) `demo4` (WR550400) and `demo5` (4-bit DAC and TMS5220). They overwrite the files in `demos`
- The songs of 1.5.4: `python songs.py` in `App tests/demo songs` (needs numpy and scipy, and Windows for the voices), then `dotnet bin/AppTests.dll songs "<full path>/daisy.txt"`, one per song. `check_voices.py` measures every sung note
- `v154`: the Asder, DRIPGAME, 20,000 mixes of chips, and the command line. `voice`: voices from text. `speed`: how much processor each chip needs. `ranges`: the lowest and highest note of each demo
- `asder "<folder>"` plays the words of the capture with the app. Before and after it, `python decode_apple.py <capture> <folder>` in `Asder PC-95 speech chip`. The capture is in `research`
- `wr` also checks the real ROMs of the WR550400 and WR550402 if they are in `App tests/out/wr`. They aren't kept, because they are the voices of the game. To make them, unpack the captures of
  `research/Moe Pro! Saikyou-hen Baseball - bootleg with ex audio` in an empty folder and, there, `python "<full path>/roms.py" "<full path>/App tests/out/wr"` (needs numpy)
- `Other recordings (1.5.1)`: the scripts need numpy, `clock.py`, `clockscan.py` and `jumps.py` also scipy, and WAV files of 48 kHz, mono. `python clock.py file.wav 6153.8` follows the clock of a chip and says if it stops
- UI pictures: `dotnet bin/AppTests.dll ui <song.fms> <name> [rows]` (`rows`: expansions to tick in the window, like `9,15`. Raw RGBA files in `App tests/out/ui`, `python shots.py out/ui` turns them into PNG). No window is shown
- The functions of the piano roll of 1.5.2: `dotnet bin/AppTests.dll ui152 <song.fms>`, and `uivideo <song.fms> <ffmpeg.exe>` makes 6 square videos. No window is shown, and your clipboard and settings are not touched
- MMC5 PCM: `dotnet bin/AppTests.dll mmc5eng`, then `bash run.sh "<full path>/nesemu.exe" python` in `MMC5 PCM in NSF and ROM`
- YM2413: `gen.py` writes the sequences in the current folder (use `App tests/out/opll`), `dotnet bin/AppTests.dll opllseq` plays them on
  FamiStudio, `nk.exe <name>.txt <length> <name>.nk` on Nuked-OPLL, and `ana.py .fs .nk` compares them

- Regression: `bash run.sh <original> <new> <results folder> python` in `Regression vs original FamiStudio`. The first lines of the script say how to get the original.
- VT32: the scripts need numpy and WAV files of 48 kHz, mono. The videos are listed in `research/VT32 findings.md`.

Nuked-OPLL and the files of Furbtendulator are GPL. They are only used by these tests, FamiStudio contains no code from them.

The recordings, dumps, manuals and the GPL code that some of these tests need belong to other people. They are not in this repository.
