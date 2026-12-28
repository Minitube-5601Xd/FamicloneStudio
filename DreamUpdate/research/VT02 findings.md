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
