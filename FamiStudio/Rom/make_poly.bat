@echo off
:: FamicloneStudio : builds the ROMs of the DPCM polyphony, one for each number of voices. The app adds the songs, see PolyDpcmRomFile.cs.
python make_poly_gfx.py
for %%n in (1 2 3 4 5 6) do (
    ..\..\Tools\ca65 rom_poly.s -D NUM_VOICES=%%n -o rom_poly%%n.o
    ..\..\Tools\ld65 -C rom_poly.cfg -o rom_poly%%n.nes rom_poly%%n.o
    del rom_poly%%n.o
)
