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

## Not known

- The start time, measured. No recording shows the signal and the sound together, so 2.1 ms is NEC's number.
- The decoder table comes from MAME. The manual explains the idea but doesn't print the numbers.

Scripts: `tests/uPD7756C vs a real cartridge` (filter), `tests/Other recordings (1.5.1)` (`clock.py` and `jumps.py`) and `App tests`, mode `v152` (start time).
