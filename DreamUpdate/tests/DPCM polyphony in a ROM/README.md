# DPCM polyphony: the ROM against the app

The app writes the ROM and also the bytes that the DPCM channel should play. An emulator (Mesen 2) plays the ROM, and a script compares every byte that the channel really reads.

| Test | Bytes compared | Different |
|---|---|---|
| Every command, NTSC / PAL / Dendy | 59,975 / 56,355 / 71,818 | 0 |
| "Basement Amp", NTSC / PAL / Dendy | 232,729 / 230,821 / 227,794 | 0 |
| A song that ends, then silence | 81,483 / 97,914 / 96,446 | 0 |

With 1 to 6 voices (1.7.1). The song is the heaviest one we could make, to give the CPU as much work as possible:

| Voices | NTSC | PAL | Dendy | Different |
|---|---|---|---|---|
| 1 | 101,750 | 123,016 | 121,648 | 0 |
| 2 | 101,337 | 122,933 | 121,813 | 0 |
| 3 | 102,164 | 122,933 | 121,074 | 0 |
| 4 | 101,750 | 122,850 | 121,074 | 0 |
| 5 | 101,268 | 122,767 | 121,402 | 0 |
| 6 | 101,337 | 122,600 | 121,320 | 0 |

2,075,036 bytes in total. The mixer was always 2 frames ahead or more.

It also checks that the picture is only written when the screen isn't being drawn, and how far each read of the gamepad is from a read of the DPCM channel, because in NTSC consoles they disturb each other.

How to run it:

1. `AppTests polyrom [song.fms]` writes `polyrom_ntsc.nes`, `_pal` and `_dendy`, and their `.bin`.
2. `mesen.sh <rom> <bin> <name> <frames> <voices>` runs `check.lua` in Mesen, from the command line. The paths at the top of the script are the ones of my computer. For PAL and Dendy, add 50 after the voices. It needs `rom_poly<voices>.dbg`: add `-g` to the line of ca65 and `--dbgfile rom_poly<voices>.dbg` to the one of ld65 in `make_poly.bat`.

`AppTests polyheavy` writes the 6 heavy songs, and `polyvoices` checks everything else about the number of voices.

`AppTests polysongs` makes a project with 3 songs, to try the buttons: left and right change the song, A or Start begin it again, B, Select, up and down change the colors.
