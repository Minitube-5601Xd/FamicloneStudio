# NEC uPD7756C and uPD7755C

The voice chips of Jaleco's cartridges (mappers 18, 72, 86 and 92). In FamiStudio since 1.2.0.

Sources:

- NEC's own manual (March 1985), from [bitsavers](https://www.bitsavers.org/components/nec/).
- A real cartridge, recorded by lidnariq for the [NESdev forum](https://forums.nesdev.org/viewtopic.php?t=16129), without compression.

## What the manual says, against FamiStudio

| | NEC's manual | FamiStudio |
|---|---|---|
| From the start signal to the first sound | 2.1 ms, 2.2 at most | Corrected in 1.5.2: 2.1 ms. Before, 0.5 ms, copied from MAME |
| Speeds | 4, 5, 6 and 8 kHz | The one of the samples of Jaleco, 6,154 Hz |
| Output | 9 bits, a current | 9 bits |
| Filter | It asks for one outside the chip, of 24 dB per octave | None by default: the cartridges of Jaleco don't have it. You can turn down the treble in the mixer |
| Sleeps after 3 s of silence | Yes. Waking up takes 4 to 80 ms, plus a ramp of 46.5 ms | Not emulated. It depends on the crystal of each cartridge, and lidnariq's recording shows no ramp |
| If the start signal stays on | The sound repeats, with the same 2.1 ms between copies | Loops have no gap, on purpose |

The start time is the same for every note, so all of them move 1.6 ms together. You won't hear it alone, but it's right against the drums now.

## Compared with real cartridges (1.5.1)

| Recording | Speed |
|---|---|
| uPD7756C, lidnariq's file | 6,169.0 Hz |
| uPD7756C, [Moero!! Pro Yakyuu](https://www.youtube.com/watch?v=JQAy6_ZLE3c) | 6,160.9 Hz |
| uPD7756C, [Shin Moero!! Pro Yakyuu](https://www.youtube.com/watch?v=MnOuLL2yQdE) | 6,160.0 Hz |
| uPD7756C, [Moero!! Pro Tennis](https://www.youtube.com/watch?v=Eq-vzXZRVkc) | 6,141.3 Hz |
| uPD7755C, [Terao no Dosukoi Oozumou](https://www.youtube.com/watch?v=oUS1dbnrtfw) | 6,158.6 Hz |
| On paper | 6,153.8 Hz |

- A mistake in the emulation, fixed in 1.5.1. MAME, and FamiStudio until 1.5.0, make the chip wait 36 clocks after every 256 codes. The real chip doesn't wait. We followed its clock in lidnariq's file for 2.4 seconds
  (almost 60 blocks): it never jumps, with an error of less than 1 degree. The wait would be a jump of 125 degrees each time. The videos say the same.
  What changes in the sound: the treble is cleaner. The pitch was already right, because FamiStudio took the wait into account.
- The cartridges have no filter: up to 19 kHz, the mirror images of lidnariq's file are within 1 dB of a perfect DAC. FamiStudio's normal treble setting for expansions (-5 dB at 14 kHz) is a bit dull for it.
  For the sound of the cartridge, set the treble of the uPD to 0 dB in the mixer of the project.

## The new datasheet (1.6.0)

A second one, from the Wayback Machine. It confirms what we have, so nothing changed in the app:

- The DAC has 9 bits and gives current. 5, 6 or 8 kHz, a start of 2.1 to 2.2 ms, and it goes to sleep after 3 seconds.
- Waking up the DAC takes 46.5 to 47 ms.
- The clock can go from 630 to 650 kHz. So a real cartridge can play at 6,058 to 6,250 Hz instead of exactly 6,154. The 5 that we measured (6,141 to 6,169) are inside.

## How loud it is next to the NES (1.7.0)

The triangle of the NES has only one volume, so it works as a ruler. In 2 recordings of real cartridges the loudest voice is 4.8 and 5.3 times the triangle. The parts of [the schematic](https://www.nesdev.org/wiki/Jaleco_SS_88006_pinout) give about 4 times, and with NEC's tolerances 2 cartridges can be 8 dB apart, so the three agree.

That's much louder than in the app, so there is an option now: "Like the cartridges" turns down the rest of the song by 7 dB, or "Easy to mix", as before. Scripts: `tests/uPD7756C vs a real cartridge/voice level in videos`.

## Other things found for 1.7.0

- The voice ROM of the Jaleco cartridges was never dumped. MAME marks it as "no dump" for the NES, the MSX2 and the arcade versions.
- 120 of the 128 numbers of MAME's table follow one simple formula, so it looks like a real design. A MAME developer said in 2008 that it comes from "actual specs", without saying which.
- In [a patent of NEC](https://patents.google.com/patent/JPH0833742B2/en), each repeat puts the sample back to 0. MAME doesn't do that. The patent doesn't name the chip, and our converter never uses repeats, so nothing changes in the app.

## The chip out of its cartridge (1.7.0)

[kohalab](https://www.youtube.com/watch?v=2F98V_B4T74) took the uPD7756C out of a Moero!! Pro Yakyuu and built a circuit for it. [The page](http://kohacraft.com/archives/1073743020.html) (in Japanese) says what is on the board of the cartridge:

- 1 k from REF, that sets the current of the DAC, and 150 ohms from the output to 5 V. No filter, as we measured.
- A ceramic resonator of 640 kHz with 150 pF on each side (the data sheet asks for 220).
- 16 messages. The list is in the [notes of the UM5100](UM5100%20findings.md), because the pirate chip has the same ones.

The video can't be used to measure the speed: the resonator broke and he made another clock with a resistor and a capacitor.

[cpu-world](https://www.cpu-world.com/Support/7/77.html) also agrees with the app: a DAC of 9 bits, and 256 Kbit of ROM in the 7756.

## The chip, opened (1.7.0)

org, of emu-russia, bought a Moero!! Pro Tennis, opened its uPD7756C, took photos and [drew its circuit](https://github.com/emu-russia/mappers/tree/main/Famicom/UPD775X_Speech) (CC0). The story is in [this topic](https://forums.nesdev.org/viewtopic.php?t=24220). Nobody had used the drawing of the DAC to measure it, so we did, with `tests/uPD7756C DAC from the chip photos`:

| | What the drawing shows |
|---|---|
| The bits | 2 sets of 128, 64, 32, 16, 8, 4, 2 and 1 equal transistors, plus 1 alone. Total, 511. All the steps are the same size, within 1% |
| How it works | One set for the positive values and one for the negative ones. Together, a DAC of 9 bits in a straight line, from -256 to 255. It's what FamicloneStudio does |
| The current | The reference uses 15 transistors, so the output gives 511 / 15 = 34 times that current. NEC's manual says 32 to 36 |

NEC's manual and the photos don't know about each other, and they agree. The DAC isn't a guess anymore.

What the photos can't show: the voices and the small ROM with the table of the decoder. Their bits are made with ions, that leave no mark. The page of Sean Riddle with other photos of the chip (seanriddle.com/d7756) is gone since he moved his site.

## Not known

- The start time, measured. No recording shows the signal and the sound together, so 2.1 ms is NEC's number.
- The decoder table comes from MAME. The manual explains the idea but doesn't print the numbers.
  For 1.7.0 we read the steps of the DAC from lidnariq's file, without assuming any table, and looked for codes that give those steps. MAME's table fits about 10% better than 3 false ones, but the error (0.003 to 0.004) is several times the noise (0.0007), and we didn't find why. It isn't proof.
  What would settle it: the 32 KB of the voice ROM of that same cartridge. With the bytes and the recording, it's the same test that worked for the 2A03.

Scripts: `tests/uPD7756C vs a real cartridge` (filter), `tests/Other recordings (1.5.1)` (`clock.py` and `jumps.py`) and `App tests`, mode `v152` (start time).

## Another recording, from a Twin Famicom (28 December 2026)

[This video](https://www.youtube.com/watch?v=TDbhu6-lrrQ) is a whole game of the first Moero!! Pro Yakyuu, 36 minutes, from a real Sharp Twin Famicom. Its first 5 minutes were already used for the loudness of the voices. Now we looked for the clock of the chip in all of it.

There is a line at 6,149 Hz in 3 moments that are far apart (minutes 1 to 3, 15 to 17, and 29 to 31), always between 6,149.0 and 6,149.4. On paper it would be 6,153.8, so this cartridge runs 0.08% slow. The other cartridges go from 6,141 to 6,169, and the data sheet allows 6,058 to 6,250. It's probably the chip, because music doesn't stay on the same note for half an hour.

What it can't say: how long the chip takes to wake up after a pause. The crowd is noisy almost all the time.
