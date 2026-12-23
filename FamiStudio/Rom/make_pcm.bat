@echo off
:: FamiStudio PCM Edition : builds the ROMs with 7-bit PCM support (2A03 only, MMC5 mapper).
:: The PCM banks are mapped at $C000, like the DPCM banks.
:: The PCM loop leaves FAMISTUDIO_PCM_RESERVED_CYCLES per frame for the NMI and the main loop (must match
:: RomPcmReservedCycles in RomFile.cs), that pause is filled with DMC bridges (128 slots per 8KB bank).

SETLOCAL
SET PCM=-D FAMISTUDIO_USE_PCM=1 -D FAMISTUDIO_PCM_IDLE_WAIT=1 -D FAMISTUDIO_PCM_WINDOW_HI=192 -D FAMISTUDIO_PCM_RESERVED_CYCLES=7000 -D FAMISTUDIO_PCM_BRIDGES=1 -D FAMISTUDIO_PCM_BRIDGE_SLOTS=128

CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %PCM%", rom_pcm_ntsc, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 %PCM%", rom_pcm_ntsc_famitracker, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_PAL_SUPPORT=1 %PCM%", rom_pcm_pal, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_PAL_SUPPORT=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 %PCM%", rom_pcm_pal_famitracker, nes

:: FamiStudio: Dream Update : ROMs with the 8-bit PCM channel of the MMC5. The PCM banks are mapped at $8000, on top of the
:: song data, while the PCM loop runs. There are no DMC bridges, instead the pause is shorter when there are few new notes.
SET MMC5=-D FAMISTUDIO_EXP_MMC5=1 -D FAMISTUDIO_USE_MMC5_PCM=1 -D FAMISTUDIO_PCM_WINDOW_HI=128 -D FAMISTUDIO_PCM_IDLE_WAIT=1 -D FAMISTUDIO_PCM_RESERVED_CYCLES=11600 -D FAMISTUDIO_PCM_NOTE_CYCLES=650

CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %MMC5%", rom_mmc5_pcm_ntsc, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 %MMC5%", rom_mmc5_pcm_ntsc_famitracker, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_PAL_SUPPORT=1 %MMC5%", rom_mmc5_pcm_pal, nes
CALL :CompileRomPermutation rom.cfg, "-D FAMISTUDIO_CFG_PAL_SUPPORT=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 %MMC5%", rom_mmc5_pcm_pal_famitracker, nes

EXIT /B %ERRORLEVEL%

:CompileRomPermutation
@echo %~3
..\..\Tools\ca65 rom.s -g -o %~3.o %~2
..\..\Tools\ld65 -C %~1 -o %~3.%~4 %~3.o --mapfile %~3.map --dbgfile %~3.dbg
.\ExtractNoteTable %~3.dbg %~4
EXIT /B 0
