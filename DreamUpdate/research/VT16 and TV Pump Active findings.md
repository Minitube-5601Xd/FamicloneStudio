# VT16 and the TV Pump Active

Sources: V.R. Technology's [VT16 data sheet](https://www.vrt.com.tw/old_site/admin/upload/datasheet/VT16%20Data%20Sheet%20RevisionA7_ENG_.pdf) (revision A7, 2007, in this folder), its application note,
the same documents of the VT02, the [NESdev page of the VT chips](https://www.nesdev.org/wiki/VTxx), and a recording of a real TV Pump Active.

## Short answer

- The sound of the VT16 is the one of the VT02. We compared both data sheets line by line: the sound chapter is practically the same text.
- So you can already compose for it: it's the expansion "VT02" of FamiStudio.
- The TV Pump Active doesn't use any of the extras. We read its dump (1.6.0): its program only writes to the sound registers of a normal NES.

## What the famous list means

The VT02 data sheet has the same list, with the same words.

| In the data sheet | What it is | In FamiStudio |
|---|---|---|
| 4 rhythm channels | The 2 squares of the NES, twice | Square 1 and 2, plus the 2 of the VT02 |
| 2 low frequency channels | The triangle, twice | Yes |
| 2 noise channels | The noise, twice | Yes |
| DWS | The normal DPCM of the NES, 1 bit | Yes |
| PCM | Samples of 8 bits. The CPU writes them ($4031), or the chip reads them alone (DMA) | Yes, both ways |
| 2 independent outputs | "XOP1" is the old NES half and "XOP2" the new one. Each has its own pin | Mixed together. When you export, you can pan each channel |

It is a badass chip for a clone: 2 complete NES sound units and real 8-bit samples. It's just that the VT02 already was.

## What does change from the VT02 to the VT16

| Change | For the sound |
|---|---|
| $4030 bits 7 and 6 turn off a "loudness" circuit in each output | Not in FamiStudio. The data sheet doesn't say how much it changes |
| The bit for blocks of 4,081 or 4,096 bytes moved to $4030 bit 5 | None in FamiStudio, it joins the blocks without a gap |
| The samples can have their own bank ($4125, $4126, turned on with $411C) | More room for samples in a game |
| More memory, an input to record sound, serial ports | None |

Rules that the documents give to programmers:

- The PCM with DMA and the DPCM can't play at the same time, because they share the reader. FamiStudio does the same.
- The PCM only exists in the second output.
- The size of a sample should be a multiple of 64 bytes, or it makes noise at the end.
- Reading the controllers while the DMA plays can go wrong.
- The 2 outputs go straight to the 2 plugs of the console. A resistor of 1K to ground is optional and lowers the volume.

NESdev says that these clones swap the duties of 25% and 50%. The VT02 of FamiStudio already takes that into account.

## The TV Pump Active

- Made by Gigggle in the 2000s: farm games that you control with a pump. Its ROM has the text "IC: VT16", says the [BootlegGames wiki](https://bootleggames.fandom.com/wiki/TV_Pump_Active). Only the French one is dumped.
- MAME has it as `pumpactv`, in [the file of the VT09](https://github.com/mamedev/mame/blob/master/src/mame/nintendo/nes_vt09.cpp), marked as not working.
- The "TV Pump" of Sega Retro is another thing: a Korean clone of the Mega Drive.

We measured [ClawGrip's recording of a real one](https://www.youtube.com/watch?v=nb1g17p3qE0) (13 minutes, 2022). It's real hardware: it has the 50 Hz hum of the power. The [other video](https://www.youtube.com/watch?v=YeTO7HPI1zc) is MAME.

| Question | Answer |
|---|---|
| How many notes at the same time? | 2 at most, plus the drums. A normal NES has 3 |
| What are the drums? | A thump that is the same wave every time (0.99 to 1.00 alike: a sample or the triangle), and a hiss that is different every time (the noise channel) |
| Does it use the second half of the chip, or 8-bit samples? | Nothing in the recording needs them |
| Stereo? | No, left and right are the same |

New in 1.6.0: there is a dump, and its program settles it.

- It writes to $4010-$4017, like any NES game, and to $4034, which is for the picture.
- It never writes to the second half of the chip ($4020-$402F) or to the 8-bit PCM ($4030, $4031, $4035, $4036).

So the recording was right: it's normal NES sound. There are no hidden rhythm channels.

Scripts: `heldnotes.py` and `drums.py`, in `tests/Manuals and recordings (1.5.2)`.

## Next

- A dump of any VT16 console that uses $4030 or $4031 would be worth more than the TV Pump.
- A recording with a cable of the 2 plugs separately would tell how loud each half is.
