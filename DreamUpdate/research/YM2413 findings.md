# Yamaha YM2413 (OPLL) and its clone, the K-663A

The FM chip of Family Noraebang, a Korean karaoke cartridge ([mapper 515](https://www.nesdev.org/wiki/NES_2.0_Mapper_515)). In FamiStudio since 1.3.0.

Sources: Yamaha's data sheet (April 1986) and application manual.

## What it was compared with

Nuked-OPLL, an emulator made from photos of the silicon. The numbers are in `ACCURACY.md` and in `tests/YM2413 vs Nuked-OPLL`:
since 1.6.1 both give the same numbers, sample by sample, with the drums included. Until then it was 0.992 to 0.9998.

The 15 instruments are now the ones read from photos of the chip ([siliconpr0n](https://siliconpr0n.org/archive/doku.php?id=vendor:yamaha:opl2)). emu2413 keeps a set
made by ear because its author isn't sure that the original can be shared everywhere. It's 120 numbers, and other emulators already include them, but it's good to know.

It's very close to the VRC7: the same family, with other instruments, 9 channels instead of 6, and drums.

## In the cartridge

- The cartridge doesn't have a YM2413 but a K-663A, a clone. No photos of its silicon that we know of, so nobody can say if it's identical.
- You can't hear the 2A03 and this chip at the same time. The board connects one or the other, says the NESdev wiki. FamiStudio mixes both, because it's more useful to compose.
  If you want to stay true to the cartridge, write the whole song with the YM2413.

## Not known

- A recording of the cartridge. 2 videos don't help: [one](https://www.youtube.com/watch?v=zP16ojrXXng) is a picture of waves made by a computer, and
  [the other](https://www.youtube.com/watch?v=GRYnkLJZrsw) shows an extended version, with nothing that says it's real hardware.
