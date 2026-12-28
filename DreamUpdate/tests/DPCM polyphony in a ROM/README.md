# DPCM polyphony: the ROM against the app

The app writes the ROM and also the bytes that the DPCM channel should play. An emulator (Mesen 2) plays the ROM, and a script compares every byte that the channel really reads.

| Test | Bytes compared | Different |
|---|---|---|
| Every command, NTSC / PAL / Dendy | 59,975 / 56,355 / 71,818 | 0 |
| "Basement Amp", NTSC / PAL / Dendy | 232,729 / 230,821 / 227,794 | 0 |
| A song that ends, then silence | 81,483 / 97,914 / 96,446 | 0 |

It also checks that the picture is only written when the screen isn't being drawn, and how far each read of the gamepad is from a read of the DPCM channel, because in NTSC consoles they disturb each other.

How to run it:

1. `AppTests polyrom [song.fms]` writes `polyrom_ntsc.nes`, `_pal` and `_dendy`, and their `.bin`.
2. `mesen.sh <rom> <bin> <name> <frames>` runs `check.lua` in Mesen, from the command line. The paths at the top of the script are the ones of our computer. For PAL and Dendy, the last number is 50.

`AppTests polysongs` makes a project with 3 songs, to try the buttons: left and right change the song, A or Start begin it again, B, Select, up and down change the colors.
