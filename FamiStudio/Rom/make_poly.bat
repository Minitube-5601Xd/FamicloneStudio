@echo off
:: FamicloneStudio : builds the ROM of the DPCM polyphony. The app adds the songs, see PolyDpcmRomFile.cs.
python make_poly_gfx.py
..\..\Tools\ca65 rom_poly.s -g -o rom_poly.o
..\..\Tools\ld65 -C rom_poly.cfg -o rom_poly.nes rom_poly.o --mapfile rom_poly.map --dbgfile rom_poly.dbg
