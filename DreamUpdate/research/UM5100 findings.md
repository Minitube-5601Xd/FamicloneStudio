# UMC UM5100

The speech chip of a pirate version of Moero!! Pro Yakyuu, in the place of the NEC chip ([NESdev](https://www.nesdev.org/wiki/NES_2.0_submappers/Proposals)). In FamicloneStudio since 1.6.0.

It is the least proven of the new chips. There is still no recording of that cartridge, so nobody can say "it sounds the same". What changed is that its voice ROM answers most of the questions that stopped us before.

## How it works

- It's a 1-bit delta chip (CVSD). One bit per sample: 1 goes up, 0 goes down. When the last 4 bits are equal, the steps grow. When they aren't, they shrink. Source: the datasheet of UMC.
- The size of the step is analog. The chip has a pin that says "many equal bits", and a capacitor outside of it turns that into a voltage. So its sound depends on the board, and krzysiobal [drew the board](https://forums.nesdev.org/viewtopic.php?start=45&t=762):

| Part | Values | What it does |
|---|---|---|
| Size of the step | 1 k and 1 uF | It grows and shrinks in about 1 ms |
| Clock | 2.2 nF with 62 k, or with 39 k more in parallel | 2 speeds. Bit 7 of $5000 on: the slow one |
| Output | 2 outputs, subtracted with 47 k | |
| Filter | 2 x 47 k and 2 x 2.2 nF | 1,539 Hz, two times. That's why it sounds dark |

- The game writes to $7000: bits 0 to 3 are the number of the sound (16 sounds of 2 KB), bit 4 plays it, bit 5 resets the chip.
- The VP-1000A of Eletech has the same pins. Its datasheet is here too.

## What the voice ROM says

We compared `ROM3.BIN` with a recording of the original game, `JQAy6_ZLE3c`.

- 8 of its 16 sounds are the same voices as in the original (0, 1, 3, 4, 5, 7, 8 and 14), between 0.60 and 0.87 alike. So the pirates recorded them from the original.
- All 8 match at 20,260 to 20,288 bits per second. That is the speed of the recording, and Furbtendulator's guess of 20,338 was very close.
- 4 equal bits explain the voices better than any other number. We repeated the test 4,000 times with random pieces of the data: 4 bits win 95.4% of the time and 3 bits 4.6%. 2, 5 and 6 never win.
- The high bit of each byte goes first. The other way is only noise.
- The other 8 sounds don't match anything in the recording. Some are probably different, like the crowd, as Great Hierophant said.

## What isn't proven

1. 4 equal bits, or 3. 95% is a lot, but it isn't 100%. This measures the machine that made the data, and it's normal that the chip works the same way.
2. The speed of the real cartridge. Nobody measured its clock. The fast one in the app (20,276) is the one that makes the voices sound right. The slow one (9,897) is a calculation from the resistors.
   It can be measured without a recording: pin 19 (CLK DRV) gives a square wave at the sampling rate while the chip speaks, says the data sheet of the VP-1000A, and a multimeter with Hz reads it
   ([citylan's page of the chip](https://www.citylan.it/index.php/Um5100) has the pinout and the same trick). It has to read about 20,300 in the voices, and about 9,900 in the slow ones.
3. The smallest step. In the app it's 0. Any value up to 3% gives the same result in our tests, so we can't tell.
4. How loud it is next to the NES channels.

## In FamicloneStudio

- `Um5100Apu.cs` is the chip and its board. `AdpcmEncoder.EncodeUm5100` turns a sample into bits: it tries many combinations and keeps the one that is closest after the filter.
- It has no volume and no pitch, only the 2 speeds. The app picks the closest one to the rate of the sample.
- Voices are about 12 dB from the original at the fast speed and 10 dB at the slow one. It's rough, but it's 2.5 KB per second.
- A sample can have up to 32 KB, the most that the chip can read. That's 12.9 seconds.

## Checks

- A second decoder, written apart in Python and in 16 small steps per bit, gives the same 16 sounds. Biggest difference: 0.00014 of 1.
- 400 Hz comes out as 400.00 Hz. Silence is exactly 0.
- Scripts: `tests/UM5100 vs its voice ROM`. App tests: mode `um`.

## What would help

A recording of the cartridge, even a bad one. With it, the 4 things above could be checked.

## 3 old circuits with this chip

Maplin of February 1989, Electronique Pratique 166 (January 1993) and a Russian book by Patrick Gueulle. The three have a circuit with this chip, and all of them agree with the app:

- It's a CVSD chip, with 1 bit per clock. Maplin gives 13.65 seconds for a full memory of 32 KB, and that is 1 bit for each clock of its circuit.
- They run the clock at 40 kHz with 7.2 k and 4.7 nF. The same formula with the parts of the cartridge gives 9,897, the slow speed of the app.
- For the size of the step they use 3 k with 1 uF. The cartridge has 1 k with 1 uF, so its steps change 3 times faster. The app does it like the cartridge.
- The two outputs carry the same sound upside down. Using both only adds a bit of very low bass.

Nothing had to change in the app. They don't say how many equal bits make the steps grow, so that part is still 95% sure.
