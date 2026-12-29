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
- The other 8 sounds didn't match anything in that recording. In 1.7.0 we found 4 more, see below.

## What isn't proven

1. 4 equal bits, or 3. 95% is a lot, but it isn't 100%. This measures the machine that made the data, and it's normal that the chip works the same way.
2. The speed of the real cartridge. Nobody measured its clock. The fast one in the app (20,276) is the one that makes the voices sound right. The slow one (9,897) is a calculation from the resistors.
   It can be measured without a recording: pin 19 (CLK DRV) gives a square wave at the sampling rate while the chip speaks, says the data sheet of the VP-1000A, and a multimeter with Hz reads it
   ([citylan's page of the chip](https://www.citylan.it/index.php/Um5100) has the pinout and the same trick). About 20,300 in the voices would confirm the fast one. The slow one could be anything from 5,000 to 14,000 (see "The clock" below).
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
- They run the clock at 40 kHz with 7.2 k and 4.7 nF. The same formula with the parts of the cartridge gives 9,897, the slow speed of the app. (In 1.7.0 : it has to be divided by 2, see below.)
- For the size of the step they use 3 k with 1 uF. The cartridge has 1 k with 1 uF, so its steps change 3 times faster. The app does it like the cartridge.
- The two outputs carry the same sound upside down. Using both only adds a bit of very low bass.

Nothing had to change in the app. They don't say how many equal bits make the steps grow, so that part is still 95% sure.

## The 16 voices, one by one (1.7.0)

Someone took the NEC chip out of the original cartridge and [played it alone](https://www.youtube.com/watch?v=2F98V_B4T74), message by message. [His page](http://kohacraft.com/archives/1073743020.html) has the list, and the pirate ROM has the same one in the same order:

| Number | Message | In the pirate ROM |
|---|---|---|
| 0 to 11 | Strike, ball, time, out, safe, foul, fair, batter out, play ball, four balls, home run, change of pitcher | Found, all at the fast speed. In the video they come one after the other, in the order of the ROM |
| 12 | "Ite!" (ouch) | Probably, also at the fast speed. It's very short |
| 13, 14 | "Aho" (dummy), the bat | Not clear. Too short |
| 15 | The crowd | Can't be compared, it's noise. The only one that fills its 2 KB to the end |

Before, only 8 of them were found. Scripts: `voices_shape.py` and `voices_last4.py`.

## The clock (1.7.0)

The oscillator is divided by 2, not by 4, and it isn't used as it is either. Three sources agree:

- VP-1000A (compatible chip), data sheet: an oscillator of 64 kHz is a sampling of 32 kHz.
- UMC, data sheet: the example has an oscillator of 40 kHz. Divided by 2 it's 20 kbit/s, under its own limit of 28.
- Maplin: with 10 nF and 4.92 k the oscillator runs at 27.5 kHz, and the article gives 20 seconds for 32 KB. That's 13.1 kbit/s, the half.

So the calculation of the slow speed (9,897) was missing that division: with the parts of the drawing it would be about 4,950. But the same calculation gives 12,850 at most for the fast one, and the voices were recorded for 20,276. Something doesn't fit: a part of the drawing, or the pirates playing the voices slower than they recorded them.

We didn't change the app. The fast speed is the right one for the voices, and nothing here is good enough to move the slow one. It only matters if you pick the slow speed, and what the chip does with the bits is the same at any speed. A multimeter with Hz on pin 19 of that cartridge would settle it.

Also new, Elettronica 2000 number 123 (December 1989): a talking Santa Claus with this chip. Both outputs are used with 47 k, like in the cartridge, and the step uses 3.3 k with 1 uF, like in the French circuit.

## Three more magazines (new in 1.7.1)

- Fare Elettronica, May 1991 (number 71, page 72). The names of the pins: 14 C1, 15 R1, 16 reset, 17 play, 18 compdata, 19 clock driver, 21 filter, 22 envelope, 23 and 25 the analog outputs, 32 read, 34 record.
- Fare Elettronica, October 1991 (number 76, pages 50 to 54). A trimmer of 4.7 k with 10 nF in pins 14 and 15 (the clock), 3.3 k with 1 uF in pins 21 and 22 (the step), and the outputs through 47 k. Pin 19 also makes the -3 V of the circuit. It reads an EPROM of 256 Kbit in about 5 seconds, 6 or 7 at most: 40 to 52 kbit/s.
- Elettronica 2000, April 1991 (number 137). A programmer for 4 messages. A band of 3 kHz, and 4 seconds at most in each 64 Kbit: 16 kbit/s.

The parts of the step are always the same, 3.3 k and 1 uF, and so are the 47 k of the outputs. That agrees with the cartridge and with the app.

The clock still doesn't agree between articles: with almost the same parts (10 nF and about 4.7 k) one says 13 kbit/s and another one 40 or more. So the open question of the slow speed stays open, and the app doesn't change.
