The Korean PC-95 cartridge (mapper 531), all its words (1.6.0)

kor.py        : finds the 2 tables of words and reads every frame. 1,074 words, 27,730 frames, 0 wrong.
celp.py       : a fast copy of the decoder of decode_apple.py. kor_dec.py: decodes every word (kor_dec.pkl, not kept).
kor_bug.py    : the bug of the game. With it, the ROM is equal to the wires of the chip in 26 of 26 frames. Without it, in 15.
kor_flower.py : looks for the words in the second recording, "Apple Rides The Flower.wav" (krzysiobal's folder).
                apple 0.82, rides 0.81, flower 0.75, the 0.62, at about 6,950 Hz.
allwords.py   : makes the WAV with all the words. dis65.py: a small 6502 disassembler, to read the program of the game ($E0AC).

korean_pc95.nes is the Korean ROM. It isn't here. The scripts look for it in the folder "edu".
