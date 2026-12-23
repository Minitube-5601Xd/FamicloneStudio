# UMC UM5100: known now, but not in FamiStudio

The speech chip of a pirate version of Moero!! Pro Yakyuu, in the place of the NEC chip ([NESdev](https://www.nesdev.org/wiki/NES_2.0_submappers/Proposals)). In 1.5.3 we wrote that there was no usable datasheet. **Now there is one, and the schematic of the cartridge.**

## What is sure

- It's a **1-bit delta chip (CVSD)**. One bit per sample: 1 goes up, 0 goes down. When many bits in a row are equal, the steps grow. Source: the datasheet of UMC, in this folder.
- The size of the step is **analog**. The chip has a pin that says "many equal bits", and a capacitor outside of it slowly turns that into a voltage. So its sound depends on the parts of the board.
- krzysiobal [drew the board](https://forums.nesdev.org/viewtopic.php?start=45&t=762):

| Part | Values |
|---|---|
| Size of the step | 1 k and 1 uF |
| Clock | 2.2 nF with 62 k or 39 k. The game chooses one, so there are 2 speeds |
| Output | The 2 outputs, subtracted with 47 k |
| Filter | 2 x 47 k and 2 x 2.2 nF: about 1.5 kHz |

- The game writes to $7000: bits 0 to 3 are the number of the sound (16 sounds of 2 KB), bit 4 plays it, bit 5 resets the chip.
- The VP-1000A of Eletech has the same pins. Its datasheet is here too.

## Why it isn't in FamiStudio

3 things decide how it sounds, and we couldn't find them:

1. How many equal bits make the step grow. Most CVSD chips use 3 or 4. **It isn't in any document that we found.**
2. The size of the smallest step.
3. The exact speed. The datasheet's drawing divides the clock by 4, and the one of the VP-1000A by 2. That's an octave of difference.

There was one recording, krzysiobal's video, but his YouTube account doesn't exist anymore. Without it we can't check anything, so a "UM5100" in the app would be a guess with a real name.

**What would solve it**: a recording of that cartridge, and its voice ROM.

**A lead**: Maplin's magazine of [February 1989](https://www.worldradiohistory.com/UK/Mapelin/Maplin-1989-02-03.pdf) has a circuit with this chip. It isn't read yet. It could solve number 3, the speed.
