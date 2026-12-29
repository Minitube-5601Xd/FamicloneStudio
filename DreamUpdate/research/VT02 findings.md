# VT02 sound: what we found

Sources: the 3 datasheets of this folder, the [NESdev page of the VT02+ sound](https://www.nesdev.org/wiki/VT02%2B_Sound), the emulator YukiNES,
and now the program of a real console: a mini arcade.

## The real program

It was in `Mini arcade dump (has a real VT02 PCM driver)`, at $7D5A2 of the ROM. This console hides its program by swapping bits 5 and 6 of every opcode.
To read it: `python -I dis_vt02.py <the .bin> 7D5A2-7D65F` in `tests/VT02 vs a real program`.

1. Stops the DPCM ($4015 = 0), turns on the DMA mode of the PCM ($4030 = $18) and puts the DAC in the middle ($4031 = $80).
2. Picks the 8 KB bank with $4109, and half of it with $4012 = $00 or $40.
3. Speed in $4010, length $4013 = $FF, which is 4,081 bytes, and starts with $4015 = $10.
4. Every frame it reads $4015. When bit 4 is 0, the block has ended and it starts the next half.

This is how "PCM of the VT02: DMA" works in FamiStudio: same $4030 = $18, blocks of 4,081 bytes at most, speed from $4010, and it shares the DMA with the DPCM channel.

One thing FamiStudio does better than this console: the program only looks once per frame, so it leaves a gap of up to 1/60 s between blocks. FamiStudio leaves none.

## The manuals of the VT03 (1.7.0)

From [the page of V.R. Technology](http://www.vrt.com.tw/old_site/): the data sheet of the VT03 (revision A6), its application note and the "Sound Generator users manual".

- The VT03 has the same list as the VT02: 4 rhythm channels, 2 of low frequency, 2 of noise, and PCM or DPCM by DMA. "Rhythm" is their name for the square.
- The sound manual isn't about the chip. It explains their program that turns a MIDI file into music for the VT03, with 5 tracks.

## Not known

- It was not compared with a recording of a console.
- How loud each new channel is next to the first APU depends on the circuit of each console.
- The VT03, VT09, VT16 and VT18 have the same sound. For the VT16 we compared the 2 data sheets: see `VT16 research`. The VT02S doesn't have the second APU, according to the [NESdev wiki](https://www.nesdev.org/wiki/VTxx).

## The full data sheet, and more dumps (new in 1.7.1)

`VT02 Data Sheet RevisionA5_ENG__1.pdf` is the complete one (Rev. A5, September 13, 2005). What it adds, all of it in agreement with the app:

- The PCM only comes out through XOP2, the output of the second APU. The chip has two DA pins, one for each APU.
- For the PCM by DMA, $4030 has to be $18.
- A sample has 4,081 bytes at most ($000 to $FF0). The bytes from $FF1 to $FFF can't be read.
- It says that the data should be a multiple of 64 bytes, or there can be noise at the end.
- The noise has two bands, wide and narrow.

Dumps, searched for PCM and ADPCM code:

| File | What it has |
|---|---|
| `vtsndtest.zip` (rom.bin, 512 KB, CRC DDC2BC9C) | Only 32 KB of program, plus tiles. It uses the normal APU registers and $4010 to $4013. No PCM, no ADPCM |
| `joysti30.zip` (joystick30.bin, 4 MB, CRC B3F089AF) | Normal APU, DPCM, and the banks of the VT chips. No PCM, no ADPCM |
| `airblsjs.zip` (airblsjs.bin, 4 MB, CRC D10A6A84) | Nothing I could recognise |
| `miwi2_16.zip` (vt168, 16 MB) | Nothing clear |
| `tup240.zip` (mini_arcade240.bin, 8 MB, CRC D4B4BF6C) | The same Thumbs Up mini arcade as before |

## `airblsjs` and `miwi2_16`, looked at again (28 December 2026)

Neither of them is a VT02, so there was nothing to find about it. Both are something else, says MAME:

- `airblsjs` is the Air-Blaster Joystick (AB1500, PAL, 2005). It has an [Elan EU3A05](https://github.com/mamedev/mame/blob/master/src/mame/tvgames/elan_eu3a05.cpp), a 6502 that has nothing to do with the NES. Its program writes to the sound registers of that chip, and never to the ones of a NES. It isn't the Air Blaster 14-in-1 of the UM6578 either, only the name is similar.
- `miwi2_16` is a VT168 / VT1682. Inside there was a surprise, the table of our 3-bit ADPCM: see `3-bit ADPCM chip research`.
