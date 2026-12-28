# OKI MSM6585

The voice chip of the Rinco Talkman ([mapper 594](https://www.nesdev.org/wiki/NES_2.0_Mapper_594)). In FamiStudio since 1.2.0.

Sources: pages 48 to 57 of OKI's [databook of 1994](https://www.bitsavers.org/components/oki/_dataBooks/1994_OKI_Voice_Synthesis_ICs.pdf). The filter was read from its printed graph, 616 points.

## The 2 outputs

The chip has one output without filter (DAO) and one with it (AOUT).

The Talkman uses the one without filter. In the [video of a real one](https://www.youtube.com/watch?v=Z1b0M-MEAZ0), the mirror images are only 0.3 to 3.2 dB under a perfect DAC up to 14 kHz.
That's what new projects do since 1.5.1.

The other one was wrong, corrected in 1.5.2. It had a filter that we made up from the text of the data sheet. Now it follows OKI's own graph:

| Hz, at 8 kHz | OKI's graph | FamiStudio 1.5.2 |
|---|---|---|
| 3,000 | -0.5 dB | -0.2 dB |
| 3,500 | -3.2 | -3.7 |
| 3,900 | -9.1 | -8.6 |
| 4,500 | -16.3 | -16.1 |
| 5,500 | -26.4 | -26.6 |
| 6,500 | -36.0 | -36.5 |
| 7,500 | -47.9 | -47.1 |

The biggest difference up to 7,500 Hz is 0.8 dB. Above that, both are 47 dB down or more. The filter moves with the speed of the samples, like in the chip.
At 16 and 32 kHz the match is worse, up to 5 dB at 14 kHz, because it gets close to the limit of a WAV file.

## Checked with the data sheet

| | OKI | FamiStudio |
|---|---|---|
| Speeds | 4, 8, 16 and 32 kHz | The same |
| DAC | 12 bits | 12 bits |
| Order of the 2 codes of a byte | Its own example sends the high half first | The same. Before, we had only supposed it |
| Silence | Half of the supply | The middle |

## Compared with a real Talkman

It plays at 7,964.0 Hz. On paper, 8,000. That 0.5% is the clock of that console, so we didn't change it.

## Overflow, checked for 1.7.0

When a sample goes past the end of the DAC, the MSM6585 stops there, and its brother the MSM5205 jumps to the other end. OKI says both things in its [1994](https://www.bitsavers.org/components/oki/_dataBooks/1994_OKI_Voice_Synthesis_ICs.pdf) and [1987](https://www.bitsavers.org/components/oki/_dataBooks/1987_OKI_Voice_Synthesis_LSI_Data_Book.pdf) books. The app already stops, so nothing changed.

OKI prints the formula of the steps but not the 49 numbers. Those come from emulators. The smallest one agrees with the 5 mV of the book (4.9).

## Not known

- How loud it is next to the NES channels.
- The Talkman has a buffer of 1,024 bytes (Am7202A) between the game and the chip. It matters for an emulator, not for the sound.

Scripts: `okifilter.py` and `okifit.py` in `tests/Manuals and recordings (1.5.2)`, and `App tests`, mode `v152`.
