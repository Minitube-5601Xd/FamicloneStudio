@echo off
:: FamiStudio PCM Edition : builds the NSF drivers with 7-bit PCM support (2A03 only).
:: FAMISTUDIO_PCM_WINDOW_HI is the DPCM page, just below the code: $E0 with 1 code bank, $D0 with 2 (dual drivers).
:: PCM_RESERVED is the number of cycles per frame left for famistudio_update (see famistudio_pcm_update), it must
:: match NsfPcmReservedCycles in NsfFile.cs. The NTSC and PAL drivers fill that pause with DMC bridges (64 slots
:: per 4KB bank), the dual drivers don't (the bridges depend on the machine).

SETLOCAL
SET PCM=-D FAMISTUDIO_USE_PCM=1 -D FAMISTUDIO_PCM_IDLE_WAIT=1 -D FAMISTUDIO_PCM_WINDOW_HI=224 -D FAMISTUDIO_PCM_RESERVED_CYCLES=%1 -D FAMISTUDIO_PCM_BRIDGES=1 -D FAMISTUDIO_PCM_BRIDGE_SLOTS=64
SET PCM2=-D FAMISTUDIO_USE_PCM=1 -D FAMISTUDIO_PCM_IDLE_WAIT=1 -D FAMISTUDIO_PCM_WINDOW_HI=208 -D FAMISTUDIO_PCM_RESERVED_CYCLES=%1

CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=1", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %PCM%", nsf_famistudio_pcm_ntsc
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=1", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %PCM%", nsf_famistudio_pcm_pal
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %PCM2%", nsf_famistudio_pcm_dual
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=1", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %PCM%", nsf_famistudio_famitracker_pcm_ntsc
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=1", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %PCM%", nsf_famistudio_famitracker_pcm_pal
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %PCM2%", nsf_famistudio_famitracker_pcm_dual

:: FamiStudio: Dream Update : drivers with the 8-bit PCM channel of the MMC5. The PCM banks are mapped at $8000, on top of
:: the song data, while the PCM loop runs. They need 2 code banks, so the DPCM page is at $D000. The number of cycles left
:: per frame doesn't need to match anything in NsfFile.cs (there are no DMC bridges).
SET MMC5=-D FAMISTUDIO_EXP_MMC5=1 -D FAMISTUDIO_USE_MMC5_PCM=1 -D FAMISTUDIO_PCM_WINDOW_HI=128 -D FAMISTUDIO_PCM_IDLE_WAIT=1 -D FAMISTUDIO_PCM_RESERVED_CYCLES=8600 -D FAMISTUDIO_PCM_NOTE_CYCLES=650

CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %MMC5%", nsf_famistudio_mmc5_pcm_ntsc
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %MMC5%", nsf_famistudio_mmc5_pcm_pal
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %MMC5%", nsf_famistudio_mmc5_pcm_dual
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 %MMC5%", nsf_famistudio_famitracker_mmc5_pcm_ntsc
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %MMC5%", nsf_famistudio_famitracker_mmc5_pcm_pal
CALL :CompileNsfPermutation nsf.cfg, "{CODEBANKS}=2", "-D FAMISTUDIO=1 -D FAMISTUDIO_USE_FAMITRACKER_TEMPO=1 -D FAMISTUDIO_CFG_NTSC_SUPPORT=1 -D FAMISTUDIO_CFG_PAL_SUPPORT=1 %MMC5%", nsf_famistudio_famitracker_mmc5_pcm_dual

EXIT /B %ERRORLEVEL%

:CompileNsfPermutation
@echo %~4
.\PatchText %~1 tmp.cfg %~2
..\..\Tools\ca65 nsf.s -g -o %~4.o %~3 
..\..\Tools\ld65 -C tmp.cfg -o %~4.bin %~4.o --mapfile %~4.map --dbgfile %~4.dbg
.\PrintCodeSize %~4.bin %~2
.\ExtractNoteTable %~4.dbg %~2
del tmp.cfg
EXIT /B 0
