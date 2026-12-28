How the UM5100 was worked out (1.6.0)

reference.py  : decodes the 16 sounds without the app and compares them. Result: 0.000142 of 1 at the worst point.
um_wave.py    : looks for the voices of ROM3.BIN in the recording of the original game (youtube JQAy6_ZLE3c, as a 48 kHz mono WAV).
um_more.py    : the same for the sounds that um_wave.py didn't find. um_12.py: is the match of sound 12 real? (No.)
um_fir.py     : 2, 3, 4, 5 or 6 equal bits? With any filter allowed, so the filter can't change the answer.
um_boot.py    : the same, 4000 times with random pieces of the data. 4 bits win 95.4% of the time, 3 bits 4.6%.

Voices found, correlation and bits per second:
  0 at 106.26 s, 1 at 56.30 s, 3 at 43.10 s, 4 at 73.06 s, 5 at 203.32 s, 7 at 219.40 s, 8 at 0.04 s, 14 at 62.68 s
  0.60 to 0.87, all at 20,260 to 20,288
Not found: 2, 6, 9, 10, 11, 12, 13, 15 (0.24 to 0.54, at speeds that don't agree)

The recording isn't here. The paths at the top of the scripts are the ones of my temporary folder: change them to run them again.

1.7.0, against the chip alone (youtube 2F98V_B4T74 and JQAy6_ZLE3c, as 16 kHz mono WAVs next to the scripts; only numpy is needed):
voices_shape.py : the 16 voices at 96 speeds, only by the shape of the sound. Finds 0 to 11, in order. voices_last4.py : the same for 12 to 15.
voices_wave.py  : has the common parts. Its own comparison is worse, silences fool it.
