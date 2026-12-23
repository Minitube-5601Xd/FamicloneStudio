# WR550400 and WR550402: solved

2 voice chips in a pirate cartridge of Moero!! Pro Yakyuu Saikyou-hen, with 8 fixed voices each. We found no document or emulator that explains how they work inside.

All the evidence comes from **krzysiobal**, who captured the pins of both chips and recorded their sound, and shared it in [this forum post](https://forums.nesdev.org/viewtopic.php?t=17478).
His files are in `Moe Pro! Saikyou-hen Baseball - bootleg with ex audio`. In the same thread, lidnariq tried the data as IMA ADPCM and saw that it was similar but not right.

## The decoder

**It's OKI ADPCM, the same steps as the MSM5205 and the MSM6585**, with 3 details of its own:

- The output has 12 bits without sign (0 to 4095) and starts at 0, not in the middle.
- One code of 4 bits every 16 clocks, about 5,000 per second.
- The clock comes from a resistor, so each chip has its own speed. In the recordings: 5,008.5 Hz (WR550400) and 4,802.6 Hz (WR550402).

## How we know that it's right

| Test | Result |
|---|---|
| The ramp at the start of each voice must end in the middle | It ends at **exactly 2048**, in 16 of 16 voices |
| Each voice must end in the middle | It ends at **exactly 2048**, in 16 of 16 |
| The ramp at the end must reach 0 | It ends at **exactly 0**, in 16 of 16 |
| Nothing can go out of 12 bits | The voices go from 29 to 4,089 |
| Compared with the recordings of the chips | 97% to 99.6% of the sound explained |
| The same with IMA, or with OKI without one of its terms | 21% at best. Most are worse than nothing |

For the recordings, we adjusted the curve of the output with some voices and tested it on the others, so it can't fit by accident.

## Its memory

It reads the ROM one bit at a time, lowest bit first, and the addresses count bits.

| Part | What it is |
|---|---|
| $00000 | 8 pointers of 20 bits, one for each voice |
| Entries of 40 bits | 4 bits at 1, 16 bits with the size in bits minus 1, and 20 bits with the address of the data. An entry of zeros ends the list |
| Each voice | Ramp up (128 codes), the voice, ramp down (128 codes), and 3,072 codes at the address $F0000 |

- A block has 16,384 codes at most. Longer voices use several.
- It waits 25 codes after the trigger and 20 between blocks. The sound comes out 6 codes after the data.
- We rebuilt both ROMs from the captures. 93,184 bits were read more than once in each chip, and they were always the same. The WR550400 is used up to bit $C6BF and the WR550402 up to $22D07.

## In the cartridge

- The game writes to $E001 for a voice of the WR550400, to $E003 for one of the WR550402, and to $E002 to clear both. A new voice cuts the one before.
- The audio pins go straight to the output of the cartridge, with no filter.
- Each of the 8 inputs starts one voice. If 2 of them start exactly at the same time, the chip plays nothing, says krzysiobal.
- The resistor of the clock is 750K. In his first message it says 150K, and that was a mistake: with it, everything is too fast.

## In FamiStudio (1.5.1)

Expansion "WR550400 / WR550402": 1 channel. It converts your samples to the format of the chip, with its ramps, and builds its ROM. You choose between the 2 speeds in Project properties > Expansions.
FamiStudio emulates the chip reading that ROM. With the 2 real ROMs, 602,506 values of the app and 101,692 of the decoder: 0 different. **The voices of the game are not included.**

## Not known

- How loud it is next to the NES channels. We used the level of the DPCM channel.
- The recordings flatten the loud parts. We can't tell if the cartridge does that or if it was the recorder, so FamiStudio doesn't.
- What happens above 4095 or under 0. No voice gets there, and FamiStudio never makes one that does.
- What the chip has at $F0000. The output stays still there, so it must be silence.
- The captures run 20% slower than the recordings. Our guess is that the probe on the clock pin slowed it down.
- Who made it. "WR" doesn't lead to any company that we could find.

## Run it again

In `tests/WR550400 and WR550402 vs the real chips`: unpack the captures, and `python roms.py <folder>` rebuilds both ROMs. `record.py` compares with the recordings (`recording.txt` has the results).
`wr550402.py` and `results so far.txt` are the first attempt, for 1.5.0.
