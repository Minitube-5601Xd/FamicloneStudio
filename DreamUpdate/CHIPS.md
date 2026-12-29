# Every NES / Famicom sound chip we could find, and its status

For FamicloneStudio 1.7.1. The notes of each chip are in [research](research). Checked against the [NESdev list of games with expansion audio](https://www.nesdev.org/wiki/List_of_games_with_expansion_audio),
the wiki's "Expansion audio" category and searches for ADPCM, speech and sound chips. A chip that nobody has documented can still be missing.

Accuracy means how close it is, or could be, to the real chip:

- A: checked against the real chip, photos of its silicon, or data from a real console.
- B: follows official documents or a well tested emulator, and nobody has compared that part with the real chip.
- C: only a "how it could sound". Important parts aren't known.

## 1. In FamiStudio from the start

| Chip | Where it was used | Sound |
|---|---|---|
| Ricoh 2A03 / 2A07 | Every NES and Famicom | 2 squares, triangle, noise, DPCM |
| Konami VRC6 | Akumajou Densetsu, Madara, Esper Dream 2 | 2 squares, sawtooth |
| Konami VRC7 | Lagrange Point | 6 FM channels |
| Famicom Disk System (RP2C33) | Disk games | 1 wavetable channel |
| Nintendo MMC5 | Just Breed, Uchuu Keibitai SDF, Metal Slader Glory... | 2 squares, PCM |
| Namco 163 | Megami Tensei II, Rolling Thunder, King of Kings... | 1 to 8 wavetable channels |
| Sunsoft 5B | Gimmick! | 3 squares, noise, envelope |
| EPSM (Yamaha YMF288) | Modern add-on for the expansion port | 3 squares, 6 FM channels, 6 drums |

FamiStudio's author did these. We didn't re-check their accuracy, only that FamicloneStudio doesn't change them. What we did check: the squares of the 2A03 and the MMC5 are as loud as in a real console, within 0.3 dB. The 5B has the same pitch, envelopes and noise as a real cartridge. The 15 instruments of the VRC7 are the ones of the chip. And the volumes of the VRC6, FDS and 5B are 1 to 5 dB away from real cartridges, so the mixer has a button for that (new in 1.7.1).

## 2. Added by FamicloneStudio

| Chip | Where it was used | Accuracy | What is missing |
|---|---|---|---|
| 2A03 7-bit PCM ($4011) | Many games | A (it was B) | Nothing important. 99.87% the same as [a recording of a real console](http://rainwarrior.ca/projects/nes/swap_tests.zip) that plays the same 256 bytes, and as loud. The NSF and ROM exports play every sample right (0 wrong of 4,506,252), with the small pauses that the CPU of any real game needs |
| MMC5 8-bit PCM ($5011) | Shin 4-Nin Uchi Mahjong | A (it was B) | 99.90% the same as that recording. It was 4.2 dB too loud, corrected in 1.7.0. Only one cartridge was measured |
| DPCM polyphony. Not a chip: the CPU mixes, and the DPCM channel plays | Demos and homebrew do things like this | Exact in the emulator. The ROM plays the same bytes as the app, 0 different of 2,075,036 with 1 to 6 voices in NTSC, PAL and Dendy | A real console |
| Yamaha YM2413 / K-663A | Family Noraebang (Korean karaoke) | A+ | Nothing in the YM2413: identical to the reference, drums included. The K-663A is a clone that nobody has photographed |
| V.R. Technology VT02 (and VT03, VT09, VT16, VT18) | Plug & play consoles. VT16: TV Pump Active | B, and its PCM mode matches a real program | A recording of a console |
| V.R. Technology VT32 | FC Pocket, RS-20, NX-85, some Lexibook consoles | A for PCM, A- for ADPCM (new: checked with 1,896 samples of a Lexibook) | A recording of a console that plays ADPCM |
| V.R. Technology VT369 | 240-in-1 mini arcades, Zuma | A for the decoder and mixing. The mixing comes from the programs of 3 dumps, one of them with about 190 programs. 3 of its speeds, found in recordings of real consoles | A clean recording of a console whose dump we have |
| NEC uPD7756C and uPD7755C | Jaleco: Moero!! games, Terao no Dosukoi Oozumou | A for the DAC, measured in the photos of an opened chip. A- for the speed and the timing, with 5 cartridges. B for the table of the decoder. Start time from NEC's manual | The decoder follows the emulator MAME, and NEC never published its table. We tried to prove it with a clean recording and it wasn't conclusive. New: how loud it is in the cartridges, measured in 3 recordings, as an option |
| OKI MSM6585 | Rinco Talkman | B for the decoder. Speed and lack of filter, with a real one. Its other output, with OKI's own graph | The decoder follows official documents and emulators |
| Mitsubishi M50805 | Family Trainer 3: Aerobics Studio | A- the chip (0.99), B+ the circuit of its cartridge (0.88, and 0.84 in a second recording). New: too loud voices wrap around at 12 bits, like in the captures | How its multiplier rounds. The official data sheet confirms the rest |
| 3-bit ADPCM chip (its name is unknown) | Taikee TK-8007 consoles ([mapper 419](https://www.nesdev.org/wiki/NES_2.0_Mapper_419)), Shin Samurai Spirits NJ033 (mapper 163) | A. Decoder proved with the data of a game, and found in the sound program of a real console (a MiWi 2), speed measured in a real console | Its loudness, and its name |
| WR550400 and WR550402 | A pirate cartridge of Moero!! Pro Yakyuu | A. Decoder and format proved with the data and the sound of the real chips | Its loudness, and who made it |
| 4-bit DAC (City Fighter IV) | City Fighter IV ([mapper 266](https://www.nesdev.org/wiki/NES_2.0_Mapper_266)) | A-. Levels from the board, speed measured in 2 real Famicoms | The exact value of its capacitor, between 0.22 and 0.47 uF. How much it turns down the music: 20 dB by its schematic, 28 dB in a recording |
| TI TMS5220, or LPC-PE | About 18 Chinese educational cartridges (mappers 34, 177, 178, 241, 518, 602) | A- (it was B). The same as MAME, sample by sample, and the tables of MAME were checked with photos of the silicon | Its speed in these cartridges isn't measured |
| Speech chip of the Asder / LittleCom PC-95. Its name is unknown | English course in Korean ([mapper 531](https://www.nesdev.org/wiki/NES_2.0_Mapper_531)) | A-. Decoded from its wires, 23.5 dB from the real chip. Checked with the 1,074 words of its cartridge. New: the filters of its board, as an option | 2 of its 16 pulse volumes. Its loudness, and who made it |
| TI TSP50C04, or LPC-D6 (new) | Subor V, SB-97 and others (mappers 518 and 602). Probably also the [CSM04048N](https://forums.nesdev.org/viewtopic.php?p=247328) of 3 Sunsonic cartridges | A-. The program printed in the manual of Texas Instruments, 1,272 messages of a cartridge, and captures of a real SB-97 (0.94 to 0.99 alike) | Its noise, and its loudness |
| UMC UM5100 (new) | A bootleg of Moero!! Pro Yakyuu (mapper 86) | B-. Datasheet, drawing of the board, and its voice ROM against the original game (12 of its 16 voices identified) | A recording of the cartridge. Its real speeds, its smallest step and its loudness |
| DRIPGAME | Homebrew game Drip ([mapper 284](https://www.nesdev.org/wiki/UNIF/UNL-DripGame)) | B. Follows the document of its designer | Its loudness. It may never have existed as a cartridge: its designer still calls it hypothetical |
| Former Dawn MXM-1 (new) | Former Dawn, an NES game that is still being made | B. The same as the emulator that its authors gave with the demo: 156 cases and the whole filter, 0 different | A real board. The chip isn't released and can still change. Its authors write about 2,048 positions in the filter and a delta-sigma DAC, and that emulator does it in a simpler way |

## 3. Not in FamiStudio, and could be done well

| Chip | Where it was used | How well it could go | Worth it? |
|---|---|---|---|
| VT03, VT09, VT16, VT18 | Plug & play consoles | Same sound as the VT02. For the VT16, checked line by line with its data sheet | Already there: use the VT02 |
| Rainbow ([mapper 682](https://github.com/BrokeStudio/rainbow-net/blob/master/NES/mapper-doc.md)) | Modern games by Broke Studio | Same sound as the VRC6 | Already there: use the VRC6 |
| VT368 | Handhelds similar to the VT369 | Same idea as the VT369, no program of one to check | Use the VT369 |
| VT1682 | Consoles that can't run NES games | 2 DACs of 12 bits. The sound is whatever each program does | Low |

## 4. Not enough information

| Chip | Where it was used | What is known | What would help |
|---|---|---|---|
| Effects chip of Air Blaster 14-in-1 | UM6578 console ([mapper 600](https://www.nesdev.org/wiki/NES_2.0_Mapper_600)) | Games send it numbers through $4026. It's not part of the console chip. Real capture: [pyrite's video](https://www.youtube.com/watch?v=NKHdu0a4PAg), 6,276 samples per second | A dump of the chip: how it stores its sounds |
| VT389 | DreamGear DGUN-2572, says [a forum post](https://bootleg.games/BGC_Forum/index.php?topic=3505.0) | Dumped, and [in MAME](https://github.com/mamedev/mame/commit/d9d53e4ed13d9da6b6c0c2b402c74e3d69a8c0f5) with the VT369. It doesn't boot there yet | Its sound program |
| Chip of the MiWi and Reactor consoles | Plug & play consoles | The chip isn't proven. Their samples play at the 2 speeds of VT369 programs | A dump, or photos of the board |
| VT33, VT38 | Later VT consoles | Names, and that they belong to the VT3x family | Any dump or manual |

## 5. Hardware with sound, but nothing to compose with

| Hardware | Why |
|---|---|
| Family Computer Network System | Mixes the modem's dial tones into the sound |
| Fukutake Study Box | Plays the audio of a cassette tape |
| Karaoke Studio (Bandai) | Mixes a microphone. The music is the normal 2A03 |
| Miracle Piano | The keyboard has its own sounds and speakers. The console doesn't make them |
| Super Russian Roulette | Long voice recordings on the cartridge. We found no documents on how it plays them |
| Everdrive, PowerPak, MiSTer, consoles with FPGA | They copy the chips of section 1 |
| TNS-HFC players | Modern cartridges with real chips (YMZ294, YM2413) in the place of the 5B and the VRC7 |

## 6. Consoles on a chip with only the normal NES sound

VT01, VT02S, VT31, UM6561, UM6576, UM6578 (also sold as NT6578 and SH6578) and most clones.

The [clones of the 2A03](https://www.nesdev.org/wiki/CPU_variants) do sound different in small ways. Since 1.7.0 you can hear two of them in the app (project properties, "Console Sound"):

- UA6527P (Dendy, Pegasus) and many others have the 25% and 50% square waves swapped. Checked in [a recording of 4 chips that play the same song](https://www.youtube.com/watch?v=w6zI6gjdUjc): the UA6527P and the 1818P do it, the UM6561 and the TA-03NP don't.
- UM6561 (NES on a chip) adds its channels in a straight line: one step of a square, of the noise and of the triangle are the same size. The triangle goes back to 0 when it stops. Both measured in [a recording of a real one](http://agatcomp.ru/Garnizon/Dendy/6561ai.wav). It also reads the bits of the DPCM samples backwards, but that comes from one listener of the NESdev forum.
- The first 2A03 of 1983 has no metallic noise mode. Don't use it in the noise channel.

## 7. Games that try to use a chip that isn't there

Some pirate cartridges are copies of disk games and still write to the sound registers of the Disk System, but have no chip for it.
Mappers 125, 303, 305, 306, 307, 309, 347, 353, 535, 538 and 539.

## Claims found online, checked

| Claim | What we found |
|---|---|
| WR550400 / WR550402 exist | True, and they are in FamicloneStudio |
| The DGUN-2572 is a VT389 | One forum post says so. MAME puts it with the VT369 |
| HT2880 is a NES sound chip | No. It was in the light gun of a clone console |
| UM5100 in a pirate baseball game | True (section 2) |
| VT16 with drums like the ones of the YM2413 | Not true, as far as we know. Its data sheet has nothing like that |
| MiWi and Reactor use a VT389 | Not proven. We only know their speeds |

## Corrections of our own mistakes

- We said that the City Fighter IV board had an R-2R ladder. That is the rebuilt cartridge. The real one has 4 different resistors, and a capacitor.
- We said that the Asder PC-95 would be B-, with 12.6 dB. With the right output filter and rounding it's 23.5 dB.
- We said that the last number that the Asder PC-95 gets was the address of the word. It's the first shape of its mouth.
- We said that there wasn't enough information about the LPC-D6. A manual of Texas Instruments had all of it. Then we said that the pulse was missing there. It wasn't, and now the chip is in the app.
- We said that the ADPCM of the VT32 has 89 steps, like the emulators. It has 57.
- We said that the 3-bit ADPCM chip runs at 4.09 MHz, like the documents. A real console says 3.985 MHz.
- We said that the M50805 sounds like its recordings. That is the chip. Through its cartridge it sounds duller, louder and a bit distorted.
- We said that no Famicom cartridge used a TMS5220 or a UM5100. That was wrong: see section 2.
- We said that the uPD7756C was faithful because it matched MAME. MAME has a small mistake, and FamiStudio had it too until 1.5.1.
- We said that both channels of the VT32 play at 16,124 Hz. The real consoles say 16,727 and 15,980 Hz.
