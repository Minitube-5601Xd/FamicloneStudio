# TMS5220 vs MAME

`mameref.py` takes the functions of MAME's `tms5220.cpp` as they are, and puts them in a small C++ program. It plays the same phrases as FamiStudio and compares every sample.

1. `dotnet bin/AppTests.dll tmsdump` in `App tests` makes the phrases in `App tests/out/tms5220`: 23 voices, and 300 with random bits.
2. `python mameref.py mame ref.cpp`, and compile `ref.cpp` with any C++ compiler (we used `pip install ziglang`, then `zig c++ -O2 -w ref.cpp -o ref.exe`).
3. In `App tests/out/tms5220`: `ls p*.bin | sed 's/\.bin$//' | xargs ref.exe`

The folder `mame` has 3 files of MAME (Frank Palazzolo, Aaron Giles, Jonathan Gevaryahu, Raphael Nabet, Couriersud, Michael Zapf; BSD-3-Clause).
