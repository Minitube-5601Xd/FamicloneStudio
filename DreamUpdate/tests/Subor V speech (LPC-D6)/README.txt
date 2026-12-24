LPC-D6, the Mandarin voice of the Subor V (mapper 518) and of the SB-97. In the app since 1.6.0, as TSP50C04.

subor.py           : finds the tables in bank $30 and reads every message. python -I subor.py <rom>
                     2,064 messages, 45,725 frames. All of them end where the next one starts (0 or 1 bytes before).
                     Reading them in another way, only about 1% do. So the format is right. 1,272 are LPC-D6.
export_messages.py : writes those 1,272 to a file, for the test of the app.
                     python export_messages.py <this folder> <rom> "d6 messages.bin"
                     then, in "App tests" : dotnet bin/AppTests.dll d6 "<full path>/d6 messages.bin"
                     It plays them all and writes "App tests/out/d6 messages.f32".
tsp.py             : a second version of the chip, written apart, from the program printed in the manual of TI.
prog_c.txt         : that program, copied from the PDF (spss011d.pdf, appendix B). It isn't here, it's TI's text.
compare.py         : the app against tsp.py, and against the captures of a real SB-97.
                     python compare.py <this folder> <rom> "<...>/d6 messages.f32" <folder with the captures, or ->
                     The captures are krzysiobal's : https://forums.nesdev.org/viewtopic.php?t=18248
gencs.py           : writes the tables of Tsp50C04Apu.cs from prog_c.txt.
lpcsyn.py          : my first synthesizer, with an invented pulse. Not used anymore.
dis65.py           : a small 6502 disassembler. The player of the game is at $D7E4.

The ROM isn't here. They need numpy.
