using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace FamiStudio
{
    public static class NesApu
    {
        private const string NesSndEmuDll = Platform.DllStaticLib ? "__Internal" : Platform.DllPrefix + "NesSndEmu" + Platform.DllExtension;

        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuInit")]
        private extern static int InitNative(int apuIdx, int sampleRate, int bassFreq, int pal, int seperateTnd, int expansion, [MarshalAs(UnmanagedType.FunctionPtr)] DmcReadDelegate dmcCallback);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuWriteRegister")]
        private extern static void WriteRegisterNative(int apuIdx, int addr, int data);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuSamplesAvailable")]
        public extern static int SamplesAvailable(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuReadSamples")]
        private extern static int ReadSamplesNative(int apuIdx, IntPtr buffer, int bufferSize);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuRemoveSamples")]
        private extern static void RemoveSamplesNative(int apuIdx, int count);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuReadStatus")]
        public extern static int ReadStatus(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuEndFrame")]
        private extern static void EndFrameNative(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuSkipCycles")]
        private extern static int SkipCyclesNative(int apuIdx, int cycles);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuReset")]
        private extern static void ResetNative(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuEnableChannel")]
        private extern static void EnableChannelNative(int apuIdx, int exp, int idx, int enable);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuStartSeeking")]
        private extern static void StartSeekingNative(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuStopSeeking")]
        private extern static void StopSeekingNative(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuIsSeeking")]
        public extern static int IsSeeking(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuTrebleEq")]
        public extern static void TrebleEq(int apuIdx, int expansion, double treble, int trebleFreq, int sample_rate);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuBassFilter")]
        public extern static void BassFilter(int apuIdx, int expansion, int bassFreq);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuGetAudioExpansions")]
        public extern static int GetAudioExpansions(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuSetExpansionVolume")]
        public extern static int SetExpansionVolume(int apuIdx, int expansion, double volume);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuGetRegisterValues")]
        public extern unsafe static void GetRegisterValues(int apuIdx, int exp, void* regs);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuGetN163WavePos")]
        public extern static int GetN163WavePos(int apuIdx, int n163ChanIndex);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuGetFdsWavePos")]
        public extern static int GetFdsWavePos(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuResetTriggers")]
        private extern static void ResetTriggersNative(int apuIdx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuGetChannelTrigger")]
        private extern static int GetChannelTriggerNative(int apuIdx, int exp, int idx);
        [DllImport(NesSndEmuDll, CallingConvention = CallingConvention.StdCall, EntryPoint = "NesApuSetN163Mix")]
        public extern static void SetN163Mix(int apuIdx, int mix);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate int DmcReadDelegate(IntPtr data, int addr);

        public const int APU_SONG           = 0;
        public const int APU_INSTRUMENT     = 1;
        public const int APU_WAV_EXPORT     = 2;

        public const int NUM_WAV_EXPORT_APU = 8;

        public const int APU_EXPANSION_NONE    = 0;
        public const int APU_EXPANSION_VRC6    = 1;
        public const int APU_EXPANSION_VRC7    = 2;
        public const int APU_EXPANSION_FDS     = 3;
        public const int APU_EXPANSION_MMC5    = 4;
        public const int APU_EXPANSION_NAMCO   = 5;
        public const int APU_EXPANSION_SUNSOFT = 6;
        public const int APU_EXPANSION_EPSM    = 7;

        public const int APU_EXPANSION_FIRST   = 1;
        public const int APU_EXPANSION_LAST    = 7;

        public const int APU_EXPANSION_MASK_NONE    = 0;
        public const int APU_EXPANSION_MASK_VRC6    = 1 << 0;
        public const int APU_EXPANSION_MASK_VRC7    = 1 << 1;
        public const int APU_EXPANSION_MASK_FDS     = 1 << 2;
        public const int APU_EXPANSION_MASK_MMC5    = 1 << 3;
        public const int APU_EXPANSION_MASK_NAMCO   = 1 << 4;
        public const int APU_EXPANSION_MASK_SUNSOFT = 1 << 5;
        public const int APU_EXPANSION_MASK_EPSM    = 1 << 6;

        // FamiStudio: Dream Update : VT02 is emulated in C# (see Vt02Apu.cs), NesSndEmu never sees it.
        public const int APU_EXPANSION_VT02         = 8;
        public const int APU_EXPANSION_MASK_VT02    = 1 << 7;

        // FamiStudio: Dream Update : also emulated in C# (see Upd7756Apu.cs, Msm6585Apu.cs).
        public const int APU_EXPANSION_UPD7756      = 9;
        public const int APU_EXPANSION_MASK_UPD7756 = 1 << 8;
        public const int APU_EXPANSION_MSM6585      = 10;
        public const int APU_EXPANSION_MASK_MSM6585 = 1 << 9;
        public const int APU_EXPANSION_YM2413       = 11;
        public const int APU_EXPANSION_MASK_YM2413  = 1 << 10;
        public const int APU_EXPANSION_VT369        = 12;
        public const int APU_EXPANSION_MASK_VT369   = 1 << 11;
        public const int APU_EXPANSION_VT32         = 13;
        public const int APU_EXPANSION_MASK_VT32    = 1 << 12;
        public const int APU_EXPANSION_M50805       = 14;
        public const int APU_EXPANSION_MASK_M50805  = 1 << 13;
        public const int APU_EXPANSION_ADPCM3BIT    = 15;
        public const int APU_EXPANSION_MASK_ADPCM3BIT = 1 << 14;
        public const int APU_EXPANSION_WR550400   = 16;
        public const int APU_EXPANSION_MASK_WR550400 = 1 << 15;
        public const int APU_EXPANSION_CF4DAC     = 17;
        public const int APU_EXPANSION_MASK_CF4DAC = 1 << 16;
        public const int APU_EXPANSION_TMS5220    = 18;
        public const int APU_EXPANSION_MASK_TMS5220 = 1 << 17;
        public const int APU_EXPANSION_ASDER      = 19;
        public const int APU_EXPANSION_MASK_ASDER = 1 << 18;
        public const int APU_EXPANSION_DRIPGAME      = 20;
        public const int APU_EXPANSION_MASK_DRIPGAME = 1 << 19;
        public const int APU_EXPANSION_UM5100      = 21;
        public const int APU_EXPANSION_MASK_UM5100 = 1 << 20;
        public const int APU_EXPANSION_TSP50C04      = 22;
        public const int APU_EXPANSION_MASK_TSP50C04 = 1 << 21;
        // FamicloneStudio : not a chip, see PolyDpcm.cs. NesSndEmu only sees its DPCM channel playing.
        public const int APU_EXPANSION_POLYDPCM      = 23;
        public const int APU_EXPANSION_MASK_POLYDPCM = 1 << 22;
        public const int APU_EXPANSION_MXM1      = 24;
        public const int APU_EXPANSION_MASK_MXM1 = 1 << 23;
        public const int APU_EXPANSION_MASK_MANAGED = APU_EXPANSION_MASK_MXM1 | APU_EXPANSION_MASK_POLYDPCM | APU_EXPANSION_MASK_VT02 | APU_EXPANSION_MASK_UPD7756 | APU_EXPANSION_MASK_MSM6585 | APU_EXPANSION_MASK_YM2413 | APU_EXPANSION_MASK_VT369 | APU_EXPANSION_MASK_VT32 | APU_EXPANSION_MASK_M50805 | APU_EXPANSION_MASK_ADPCM3BIT | APU_EXPANSION_MASK_WR550400 | APU_EXPANSION_MASK_CF4DAC | APU_EXPANSION_MASK_TMS5220 | APU_EXPANSION_MASK_ASDER | APU_EXPANSION_MASK_DRIPGAME | APU_EXPANSION_MASK_UM5100 | APU_EXPANSION_MASK_TSP50C04;

        public const int APU_PL1_VOL        = 0x4000;
        public const int APU_PL1_SWEEP      = 0x4001;
        public const int APU_PL1_LO         = 0x4002;
        public const int APU_PL1_HI         = 0x4003;
        public const int APU_PL2_VOL        = 0x4004;
        public const int APU_PL2_SWEEP      = 0x4005;
        public const int APU_PL2_LO         = 0x4006;
        public const int APU_PL2_HI         = 0x4007;
        public const int APU_TRI_LINEAR     = 0x4008;
        public const int APU_TRI_LO         = 0x400a;
        public const int APU_TRI_HI         = 0x400b;
        public const int APU_NOISE_VOL      = 0x400c;
        public const int APU_NOISE_LO       = 0x400e;
        public const int APU_NOISE_HI       = 0x400f;
        public const int APU_DMC_FREQ       = 0x4010;
        public const int APU_DMC_RAW        = 0x4011;
        public const int APU_DMC_START      = 0x4012;
        public const int APU_DMC_LEN        = 0x4013;
        public const int APU_SND_CHN        = 0x4015;
        public const int APU_FRAME_CNT      = 0x4017;
                                            
        public const int VRC6_CTRL          = 0x9003;
        public const int VRC6_PL1_VOL       = 0x9000;
        public const int VRC6_PL1_LO        = 0x9001;
        public const int VRC6_PL1_HI        = 0x9002;
        public const int VRC6_PL2_VOL       = 0xA000;
        public const int VRC6_PL2_LO        = 0xA001;
        public const int VRC6_PL2_HI        = 0xA002;
        public const int VRC6_SAW_VOL       = 0xB000;
        public const int VRC6_SAW_LO        = 0xB001;
        public const int VRC6_SAW_HI        = 0xB002;
                                            
        public const int VRC7_SILENCE       = 0xe000;
        public const int VRC7_REG_SEL       = 0x9010;
        public const int VRC7_REG_WRITE     = 0x9030;

        public const int VRC7_REG_LO_1      = 0x10;
        public const int VRC7_REG_LO_2      = 0x11;
        public const int VRC7_REG_LO_3      = 0x12;
        public const int VRC7_REG_LO_4      = 0x13;
        public const int VRC7_REG_LO_5      = 0x14;
        public const int VRC7_REG_LO_6      = 0x15;
        public const int VRC7_REG_HI_1      = 0x20;
        public const int VRC7_REG_HI_2      = 0x21;
        public const int VRC7_REG_HI_3      = 0x22;
        public const int VRC7_REG_HI_4      = 0x23;
        public const int VRC7_REG_HI_5      = 0x24;
        public const int VRC7_REG_HI_6      = 0x25;
        public const int VRC7_REG_VOL_1     = 0x30;
        public const int VRC7_REG_VOL_2     = 0x31;
        public const int VRC7_REG_VOL_3     = 0x32;
        public const int VRC7_REG_VOL_4     = 0x33;
        public const int VRC7_REG_VOL_5     = 0x34;
        public const int VRC7_REG_VOL_6     = 0x35;

        public const int FDS_WAV_START      = 0x4040;
        public const int FDS_VOL_ENV        = 0x4080;
        public const int FDS_FREQ_LO        = 0x4082;
        public const int FDS_FREQ_HI        = 0x4083;
        public const int FDS_SWEEP_ENV      = 0x4084;
        public const int FDS_SWEEP_BIAS     = 0x4085;
        public const int FDS_MOD_LO         = 0x4086;
        public const int FDS_MOD_HI         = 0x4087;
        public const int FDS_MOD_TABLE      = 0x4088;
        public const int FDS_VOL            = 0x4089;
        public const int FDS_ENV_SPEED      = 0x408A;

        public const int MMC5_PL1_VOL       = 0x5000;
        public const int MMC5_PL1_SWEEP     = 0x5001;
        public const int MMC5_PL1_LO        = 0x5002;
        public const int MMC5_PL1_HI        = 0x5003;
        public const int MMC5_PL2_VOL       = 0x5004;
        public const int MMC5_PL2_SWEEP     = 0x5005;
        public const int MMC5_PL2_LO        = 0x5006;
        public const int MMC5_PL2_HI        = 0x5007;
        public const int MMC5_SND_CHN       = 0x5015;
                                            
        public const int N163_SILENCE       = 0xe000;
        public const int N163_ADDR          = 0xf800;
        public const int N163_DATA          = 0x4800;
        
        public const int N163_REG_FREQ_LO   = 0x78;
        public const int N163_REG_PHASE_LO  = 0x79;
        public const int N163_REG_FREQ_MID  = 0x7a;
        public const int N163_REG_PHASE_MID = 0x7b;
        public const int N163_REG_FREQ_HI   = 0x7c;
        public const int N163_REG_PHASE_HI  = 0x7d;
        public const int N163_REG_WAVE      = 0x7e;
        public const int N163_REG_VOLUME    = 0x7f;
        
        public const int S5B_ADDR           = 0xc000;
        public const int S5B_DATA           = 0xf000; // F000 to prevent conflict with VRC7.
                                            
        public const int S5B_REG_LO_A          = 0x00;
        public const int S5B_REG_HI_A          = 0x01;
        public const int S5B_REG_LO_B          = 0x02;
        public const int S5B_REG_HI_B          = 0x03;
        public const int S5B_REG_LO_C          = 0x04;
        public const int S5B_REG_HI_C          = 0x05;
        public const int S5B_REG_NOISE_FREQ    = 0x06;
        public const int S5B_REG_MIXER_SETTING = 0x07;
        public const int S5B_REG_VOL_A         = 0x08;
        public const int S5B_REG_VOL_B         = 0x09;
        public const int S5B_REG_VOL_C         = 0x0a;
        public const int S5B_REG_ENV_LO        = 0x0b;
        public const int S5B_REG_ENV_HI        = 0x0c;
        public const int S5B_REG_SHAPE         = 0x0d;
        public const int S5B_REG_IO_A          = 0x0e;
        public const int S5B_REG_IO_B          = 0x0f;

        // VT02 XOP2 (FamiStudio: Dream Update). Same layout as the 2A03, $20 higher.
        public const int VT02_REG_OFFSET    = 0x20;
        public const int VT02_PL1_VOL       = 0x4020;
        public const int VT02_PL1_SWEEP     = 0x4021;
        public const int VT02_PL1_LO        = 0x4022;
        public const int VT02_PL1_HI        = 0x4023;
        public const int VT02_PL2_VOL       = 0x4024;
        public const int VT02_PL2_SWEEP     = 0x4025;
        public const int VT02_PL2_LO        = 0x4026;
        public const int VT02_PL2_HI        = 0x4027;
        public const int VT02_TRI_LINEAR    = 0x4028;
        public const int VT02_TRI_LO        = 0x402a;
        public const int VT02_TRI_HI        = 0x402b;
        public const int VT02_NOISE_VOL     = 0x402c;
        public const int VT02_NOISE_LO      = 0x402e;
        public const int VT02_NOISE_HI      = 0x402f;
        public const int VT02_DA_CTRL       = 0x4030; // DP / DA2 / DA1 / ~A15 / ~A14
        public const int VT02_PCM_DATA      = 0x4031; // 8-bit PCM, directly to the XOP2 DA.
        public const int VT02_SND_CHN       = 0x4035; // XOP2 channel enables.

        // MMC5 PCM (FamiStudio: Dream Update, emulated in C#, see Mmc5PcmApu.cs).
        public const int MMC5_PCM_MODE      = 0x5010;
        public const int MMC5_PCM_DATA      = 0x5011;

        // Rinco Talkman MSM6585 (FamiStudio: Dream Update, see Msm6585Apu.cs).
        public const int MSM6585_DATA       = Msm6585Apu.RegData; // $5000 on the Talkman, moved out of the MMC5 range.
        public const int MSM6585_RATE       = Msm6585Apu.RegRate; // $5001

        // YM2413 (FamiStudio: Dream Update, see Ym2413Apu.cs). Same internal registers as the VRC7, plus 3 channels and the drums.
        public const int YM2413_REG_SEL     = Ym2413Apu.RegSelect;
        public const int YM2413_REG_WRITE   = Ym2413Apu.RegData;
        public const int YM2413_REG_LO_1    = 0x10;
        public const int YM2413_REG_HI_1    = 0x20;
        public const int YM2413_REG_VOL_1   = 0x30;

        public const int EPSM_ADDR0         = 0x401c;
        public const int EPSM_DATA0         = 0x401d;
        public const int EPSM_ADDR1         = 0x401e;
        public const int EPSM_DATA1         = 0x401f;

        public const int EPSM_REG_LO_A          = 0x00;
        public const int EPSM_REG_HI_A          = 0x01;
        public const int EPSM_REG_LO_B          = 0x02;
        public const int EPSM_REG_HI_B          = 0x03;
        public const int EPSM_REG_LO_C          = 0x04;
        public const int EPSM_REG_HI_C          = 0x05;
        public const int EPSM_REG_NOISE_FREQ    = 0x06;
        public const int EPSM_REG_MIXER_SETTING = 0x07;
        public const int EPSM_REG_VOL_A         = 0x08;
        public const int EPSM_REG_VOL_B         = 0x09;
        public const int EPSM_REG_VOL_C         = 0x0a;
        public const int EPSM_REG_ENV_LO        = 0x0b;
        public const int EPSM_REG_ENV_HI        = 0x0c;
        public const int EPSM_REG_SHAPE         = 0x0d;
        public const int EPSM_REG_IO_A          = 0x0e;
        public const int EPSM_REG_IO_B          = 0x0f;
        public const int EPSM_REG_RYTHM         = 0x10;
        public const int EPSM_REG_RYTHM_LEVEL   = 0x18;
        public const int EPSM_REG_FM_LO_A       = 0xA0;
        public const int EPSM_REG_FM_HI_A       = 0xA4;

        // See comment in Simple_Apu.h.
        public const int TND_MODE_SINGLE           = 0;
        public const int TND_MODE_SEPARATE         = 1;
        public const int TND_MODE_SEPARATE_TN_ONLY = 2;

        // Mirrored from Nes_Apu.h.
        public const int TRIGGER_NONE = -2; // Unable to provide trigger, must use fallback.
        public const int TRIGGER_HOLD = -1; // A valid trigger should be coming, hold previous valid one until.

        // NES period was 11 bits.
        public const int MaximumPeriod11Bit = 0x7ff;
        public const int MaximumPeriod12Bit = 0xfff;
        public const int MaximumPeriod15Bit = 0x7fff;
        public const int MaximumPeriod16Bit = 0xffff;

        public const float FpsPAL  = 50.0070f;
        public const float FpsNTSC = 60.0988f;

        // NesSndEmu assumes the same values.
        public const int FreqNtsc = 1789773;
        public const int FreqPal  = 1662607;
        public const int FreqEPSM = 8000000;

        public const double FreqRatioA4ToC1 = 1.0 / 13.454340859610068739450573644169; // Ratio between A4 (440 Hz) to C1 (32.70320 Hz).
        public const double FreqC0 = 16.3516;
        public const double FreqRegMin = 15.8862;  //The minimum frequency displayed in the registers tab, C0 - 49.9893 cents

        // One day this will be a setting.
        public const int EmulationSampleRate = 44100;

        // When playing back in the app, we always put samples at 0xc000. Completely arbitrary.
        public const int DPCMSampleAddr = 0xc000;

        // Volume set in Nes_Apu::volume for the DMC channel. This is simply to 
        // make sure our preview of DPCM sample somewhat matches the volume of 
        // the real emulated one.
        public const float DPCMVolume = 0.42545f;

        // Default "center" value for the DPCM channel. May be configurable one day.
        public const int DACDefaultValue = 64;

        // All of our DPCM processing uses 1/2 values (0-63) since the
        // DMC channel increments/decrements by steps of 2 anyways.
        public const int DACDefaultValueDiv2 = DACDefaultValue / 2;

        // Number of cycles to skip at each EPSM register writes.
        public const int EpsmCycleAddrSkip = 4;
        public const int EpsmCycleDataSkip = 20;
        public const int EpsmCycleDataSkipShort = 10;
        public const int EpsmCycleKeyOnSkip = 36;

        private class NoteTableSet
        {
            public readonly ushort[]   NoteTableNTSC       = new ushort[97];
            public readonly ushort[]   NoteTablePAL        = new ushort[97];
            public readonly ushort[]   NoteTableVrc6Saw    = new ushort[97];
            public readonly ushort[]   NoteTableVrc6SawPAL = new ushort[97];
            public readonly ushort[]   NoteTableVrc7       = new ushort[97];
            public readonly ushort[]   NoteTableFds        = new ushort[97];
            public readonly ushort[]   NoteTableFdsPAL     = new ushort[97];
            public readonly ushort[]   NoteTablePolyDpcm    = new ushort[97];
            public readonly ushort[]   NoteTablePolyDpcmPAL = new ushort[97];
            public readonly ushort[]   NoteTableEPSM       = new ushort[97];
            public readonly ushort[]   NoteTableEPSMFm     = new ushort[97];
            public readonly ushort[][] NoteTableN163       = new ushort[8][]
            {
                new ushort[97], 
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97]
            };  
            public readonly ushort[][] NoteTableN163PAL    = new ushort[8][]
            {
                new ushort[97], 
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97],
                new ushort[97]
            };  
        };

        private static Dictionary<int, NoteTableSet> NoteTables = new Dictionary<int, NoteTableSet>();

        public static int ExpansionToMask(int exp)
        {
            return exp == APU_EXPANSION_NONE ? APU_EXPANSION_MASK_NONE : 1 << (exp - 1);
        }

        public static void DumpNoteTableBin(string filename, int tuning = 440, int expansion = ExpansionType.None, bool pal = false, int numN163Channels = 8, bool fm = false)
        {
            // Dump a single table, for a single expansion, tuning, machine, n163 channel.
            var tableSet = GetOrCreateNoteTableSet(tuning);
            var table = new ushort[97];

            switch (expansion)
            {
                case ExpansionType.None:
                case ExpansionType.Mmc5:
                case ExpansionType.S5B:
                    table = pal ? tableSet.NoteTablePAL : tableSet.NoteTableNTSC; break;
                case ExpansionType.Vrc6:
                    table = pal ? tableSet.NoteTableVrc6SawPAL : tableSet.NoteTableVrc6Saw; break;
                case ExpansionType.Vrc7:
                    table = tableSet.NoteTableVrc7; break;
                case ExpansionType.Fds:
                    table = pal ? tableSet.NoteTableFdsPAL : tableSet.NoteTableFds; break;
                case ExpansionType.N163:
                    table = pal ? tableSet.NoteTableN163PAL[numN163Channels - 1] : tableSet.NoteTableN163[numN163Channels - 1]; break;
                case ExpansionType.EPSM:
                    // Workaround for EPSM having two notetables
                    table = fm ? tableSet.NoteTableEPSMFm : tableSet.NoteTableEPSM; break;
            }

            // Separate LSB and MSB
            foreach (var (type, shift) in new[] { ("lsb", 0), ("msb", 8) })
            {
                using FileStream fs = new($"{filename}_{type}.bin", FileMode.Create);
                using BinaryWriter writer = new(fs);

                var bytes = table.Select(i => (byte)(i >> shift)).ToArray();

                writer.Write(bytes);
            }
        }

        public static void DumpNoteTableBinSet(string path, int tuning = 440, int expansionMask = ExpansionType.NoneMask, int machine = MachineType.NTSC, int numN163Channels = 8)
        {
            if (machine == MachineType.NTSC || machine == MachineType.Dual)
            {
                DumpNoteTableBin(Path.Combine(path, "famistudio_note_table"), tuning);
            }
            if (machine == MachineType.PAL || machine == MachineType.Dual)
            {
                DumpNoteTableBin(Path.Combine(path, "famistudio_note_table_pal"), tuning, pal: true);
            }
            if ((expansionMask & ExpansionType.Vrc6Mask) != 0)
            {
                if (machine == MachineType.NTSC || machine == MachineType.Dual)
                {
                    DumpNoteTableBin(Path.Combine(path, "famistudio_saw_note_table"), tuning, ExpansionType.Vrc6);
                }
                if (machine == MachineType.PAL || machine == MachineType.Dual)
                {
                    DumpNoteTableBin(Path.Combine(path, "famistudio_saw_note_table_pal"), tuning, ExpansionType.Vrc6, true);
                }
            }
            if ((expansionMask & ExpansionType.Vrc7Mask) != 0)
            {
                DumpNoteTableBin(Path.Combine(path, "famistudio_vrc7_note_table"), tuning, ExpansionType.Vrc7);
            }
            if ((expansionMask & ExpansionType.FdsMask) != 0)
            {
                if (machine == MachineType.NTSC || machine == MachineType.Dual)
                {
                    DumpNoteTableBin(Path.Combine(path, "famistudio_fds_note_table"), tuning, ExpansionType.Fds);
                }
                if (machine == MachineType.PAL || machine == MachineType.Dual)
                {
                    DumpNoteTableBin(Path.Combine(path, "famistudio_fds_note_table_pal"), tuning, ExpansionType.Fds, true);
                }
            }
            if ((expansionMask & ExpansionType.N163Mask) != 0)
            {
                // If we pass -1 for number of n163 channels, we dump all.
                for (var i = 1; i <= 8; i++)
                {
                    if (numN163Channels == -1 || numN163Channels == i)
                    {
                        if (machine == MachineType.NTSC || machine == MachineType.Dual)
                        {
                            DumpNoteTableBin(Path.Combine(path, $"famistudio_n163_note_table_{i}ch"), tuning, ExpansionType.N163, false, i);
                        }
                        if (machine == MachineType.PAL || machine == MachineType.Dual)
                        {
                            DumpNoteTableBin(Path.Combine(path, $"famistudio_n163_note_table_pal_{i}ch"), tuning, ExpansionType.N163, true, i);
                        }
                    }
                }
            }
            if ((expansionMask & ExpansionType.EPSMMask) != 0)
            {
                DumpNoteTableBin(Path.Combine(path, "famistudio_epsm_note_table"), tuning, ExpansionType.EPSM, fm: true);
                DumpNoteTableBin(Path.Combine(path, "famistudio_epsm_s_note_table"), tuning, ExpansionType.EPSM);
            }
        }

        private static NoteTableSet GetOrCreateNoteTableSet(int tuning)
        {
            // TODO : Use TLS to avoid blocking?
            lock (NoteTables)
            {
                if (NoteTables.TryGetValue(tuning, out var noteTableSet))
                {
                    return noteTableSet;
                }

                noteTableSet = new NoteTableSet();

                double freqC1 = tuning * FreqRatioA4ToC1;


                double clockNtsc = FreqNtsc / 16.0;
                double clockPal  = FreqPal  / 16.0;
                double clockEPSM = FreqEPSM / 32.0;

                for (int i = 1; i < noteTableSet.NoteTableNTSC.Length; ++i)
                {
                    var octave = (i - 1) / 12;
                    var freq = freqC1 * Math.Pow(2.0, (i - 1) / 12.0);
                    noteTableSet.NoteTableNTSC[i]       = (ushort)(clockNtsc / freq - 0.5);
                    noteTableSet.NoteTablePAL[i]        = (ushort)(clockPal  / freq - 0.5);
                    noteTableSet.NoteTableEPSM[i]       = (ushort)Math.Round(clockEPSM / freq);
                    noteTableSet.NoteTableEPSMFm[i]     = octave == 0 ? (ushort)((144 * (double)freq * 1048576 / 8000000)/4) : (ushort)((noteTableSet.NoteTableEPSMFm[(i - 1) % 12 + 1]) << octave);
                    noteTableSet.NoteTableVrc6Saw[i]    = (ushort)((clockNtsc * 16.0) / (freq * 14.0) - 0.5);
                    noteTableSet.NoteTableVrc6SawPAL[i] = (ushort)((clockPal * 16.0) / (freq * 14.0) - 0.5);
                    noteTableSet.NoteTableFds[i]        = (ushort)((freq * 65536.0) / (clockNtsc / 1.0) + 0.5);
                    noteTableSet.NoteTableFdsPAL[i]     = (ushort)((freq * 65536.0) / (clockPal / 1.0) + 0.5);
                    noteTableSet.NoteTablePolyDpcm[i]    = PolyDpcmMixer.GetPhaseStep(freq * 0.5, false); // One octave below the squares, like the triangle.
                    noteTableSet.NoteTablePolyDpcmPAL[i] = PolyDpcmMixer.GetPhaseStep(freq * 0.5, true);
                    noteTableSet.NoteTableVrc7[i]       = octave == 0 ? (ushort)(freq * 262144.0 / 49715.0 + 0.5) : (ushort)(noteTableSet.NoteTableVrc7[(i - 1) % 12 + 1] << octave);

                    for (int j = 0; j < 8; j++)
                    {
                        noteTableSet.NoteTableN163[j][i]    = (ushort)Math.Min(0xffff, ((freq * (j + 1) * 983040.0) / clockNtsc) / 4);
                        noteTableSet.NoteTableN163PAL[j][i] = (ushort)Math.Min(0xffff, ((freq * (j + 1) * 983040.0) / clockPal) / 4);
                    }
                }

                #if FALSE // For debugging
                    DumpNoteTableSetToFile(noteTableSet, $"NoteTables{tuning}.txt");
                #endif

                NoteTables.Add(tuning, noteTableSet);
                return noteTableSet;
            }
        }

        // These structs must perfectly match the ones in NesSndEmu.
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct ApuRegisterValues
        {
            // $4000 to $4013
            public fixed byte Regs[20];
            public fixed byte Ages[20];

            // Extra internal states.
            public ushort DpcmBytesLeft;
            public byte DpcmDac;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct Vrc6RegisterValues
        {
            // $9000 to $9002
            // $A000 to $A002
            // $B000 to $B002
            public fixed byte Regs[9];
            public fixed byte Ages[9];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct Vrc7RegisterValues
        {
            // $e000 
            public fixed byte Regs[1];
            public fixed byte Ages[1];

            // $9030 (Internal registers $00 to $35)
            public fixed byte InternalRegs[54];
            public fixed byte InternalAges[54];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct FdsRegisterValues
        {
            // $4080 to $408A
            public fixed byte Regs[11];
            public fixed byte Ages[11];

            // Waveform + modulation
            public fixed byte Wave[64];
            public fixed byte Mod [64];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct Mmc5RegisterValues
        {
            // $5000 to $5007
            // $5015
            public fixed byte Regs[9];
            public fixed byte Ages[9];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct N163RegisterValues
        {
            // $4800 (Internal registers 0 to 127).
            public fixed byte Regs[128];
            public fixed byte Ages[128];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct S5bRegisterValues
        {
            // e000 (Internal registers 0 to f).
            public fixed byte Regs[16];
            public fixed byte Ages[16];
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public unsafe struct EpsmRegisterValues
        {
            // (Internal registers 0 to B4).
            public fixed byte Regs_A0[184];
            public fixed byte Ages_A0[184];
            public fixed byte Regs_A1[184];
            public fixed byte Ages_A1[184];
        }

        public struct N163InstrumentRange
        {
            public byte Pos;
            public byte Size;
            public bool AnyNotePlaying;
            public int  InstrumentId;
            public int  LastUpdate; // Higher number = more recently updated.
        }

        public unsafe class NesRegisterValues
        {
            public ApuRegisterValues  Apu;
            public Vrc6RegisterValues Vrc6;
            public Vrc7RegisterValues Vrc7;
            public FdsRegisterValues  Fds;
            public Mmc5RegisterValues Mmc5;
            public N163RegisterValues N163;
            public S5bRegisterValues  S5B;
            public EpsmRegisterValues Epsm;
            public byte[] Vt02Regs = new byte[0x20];
            public byte[] Vt02Ages = new byte[0x20];

            // FamiStudio: Dream Update : chips emulated in C#.
            public int[]  Mmc5PcmState = new int[4];
            public byte[] Mmc5PcmAges  = new byte[2];
            public int[]  Upd7756State = new int[9];
            public int[]  Msm6585State = new int[8];
            public byte[] Msm6585Ages  = new byte[2];
            public byte[] Ym2413Regs   = new byte[0x40];
            public byte[] Ym2413Ages   = new byte[0x40];
            public int[]  Vt369State   = new int[2 + Vt369Apu.NumVoices * 4]; // DAC, sample rate, then playing / volume / output / header of each voice.
            public int[]  Vt32State    = new int[Vt32Apu.NumVoices * Vt32Apu.NumStateValues]; // Playing / format / address / output / step / cycles / rate of each voice.
            public int[]  M50805State  = new int[M50805Apu.NumStateValues];
            public int[]  Adpcm3BitState = new int[Adpcm3BitApu.NumStateValues]; // Playing, period, rate, frames in the buffer, step, output.
            public int[]  Wr550400State = new int[Wr550400Apu.NumStateValues]; // Playing, clock, rate, address, step, output.
            public int[]  Cf4DacState  = new int[Cf4DacApu.NumStateValues]; // Playing, rate, code, level (per thousand).
            public int[]  Tms5220State = new int[Tms5220Apu.NumStateValues];
            public int[]  AsderState   = new int[AsderApu.NumStateValues];
            public int[]  DripGameState = new int[DripGameApu.NumVoices * DripGameApu.NumStateValues];
            public int[]  Mxm1State = new int[Mxm1Chip.NumVoices * Mxm1Apu.NumStateValues];
            public int[]  Um5100State = new int[Um5100Apu.NumStateValues];
            public int[]  Tsp50C04State = new int[Tsp50C04Apu.NumStateValues];
            public int[]  PolyDpcmState = new int[PolyDpcmStream.NumStates];
            public byte[] PolyDpcmWaves = new byte[PolyDpcmMixer.MaxVoices * PolyDpcmMixer.WaveLength];

            // Extra information for the register viewer.
            public int[] InstrumentIds = new int[ChannelType.Count];
            public Color[] InstrumentColors = new Color[ChannelType.Count];
            public N163InstrumentRange[]  N163InstrumentRanges = new N163InstrumentRange[8];

            private bool pal = false;

            public bool Pal => pal;
            public int  CpuFrequency => pal ? FreqPal : FreqNtsc;

            public void CopyTo(NesRegisterValues other)
            {
                other.Apu  = Apu;
                other.Vrc6 = Vrc6;
                other.Vrc7 = Vrc7;
                other.Fds  = Fds;
                other.Mmc5 = Mmc5;
                other.N163 = N163;
                other.S5B  = S5B;
                other.Epsm = Epsm;
                other.pal  = pal;

                Array.Copy(Vt02Regs, other.Vt02Regs, Vt02Regs.Length);
                Array.Copy(Vt02Ages, other.Vt02Ages, Vt02Ages.Length);
                Array.Copy(Mmc5PcmState, other.Mmc5PcmState, Mmc5PcmState.Length);
                Array.Copy(Mmc5PcmAges, other.Mmc5PcmAges, Mmc5PcmAges.Length);
                Array.Copy(Upd7756State, other.Upd7756State, Upd7756State.Length);
                Array.Copy(Msm6585State, other.Msm6585State, Msm6585State.Length);
                Array.Copy(Msm6585Ages, other.Msm6585Ages, Msm6585Ages.Length);
                Array.Copy(Ym2413Regs, other.Ym2413Regs, Ym2413Regs.Length);
                Array.Copy(Ym2413Ages, other.Ym2413Ages, Ym2413Ages.Length);
                Array.Copy(Vt369State, other.Vt369State, Vt369State.Length);
                Array.Copy(Vt32State, other.Vt32State, Vt32State.Length);
                Array.Copy(M50805State, other.M50805State, M50805State.Length);
                Array.Copy(Adpcm3BitState, other.Adpcm3BitState, Adpcm3BitState.Length);
                Array.Copy(Wr550400State, other.Wr550400State, Wr550400State.Length);
                Array.Copy(Cf4DacState, other.Cf4DacState, Cf4DacState.Length);
                Array.Copy(Tms5220State, other.Tms5220State, Tms5220State.Length);
                Array.Copy(AsderState, other.AsderState, AsderState.Length);
                Array.Copy(DripGameState, other.DripGameState, DripGameState.Length);
                Array.Copy(Mxm1State, other.Mxm1State, Mxm1State.Length);
                Array.Copy(Um5100State, other.Um5100State, Um5100State.Length);
                Array.Copy(Tsp50C04State, other.Tsp50C04State, Tsp50C04State.Length);
                Array.Copy(PolyDpcmState, other.PolyDpcmState, PolyDpcmState.Length);
                Array.Copy(PolyDpcmWaves, other.PolyDpcmWaves, PolyDpcmWaves.Length);

                Array.Copy(InstrumentIds, other.InstrumentIds, InstrumentIds.Length);
                Array.Copy(InstrumentColors, other.InstrumentColors, InstrumentColors.Length);
                Array.Copy(N163InstrumentRanges, other.N163InstrumentRanges, N163InstrumentRanges.Length);
            }

            public void ReadRegisterValues(int apuIdx)
            {
                var expansionMask = NesApu.GetAudioExpansions(apuIdx);

                fixed (void* p = &Apu)
                    NesApu.GetRegisterValues(apuIdx, ExpansionType.None, p);

                // Show what the program wrote.
                if (consoleSounds[apuIdx] == ConsoleSoundType.Ua6527P)
                {
                    Apu.Regs[0] = (byte)SwapDutyBits(Apu.Regs[0]);
                    Apu.Regs[4] = (byte)SwapDutyBits(Apu.Regs[4]);
                }

                if ((expansionMask & ExpansionType.Vrc6Mask) != 0)
                {
                    fixed (void* p = &Vrc6)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.Vrc6, p);
                }

                if ((expansionMask & ExpansionType.Vrc7Mask) != 0)
                {
                    fixed (void* p = &Vrc7)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.Vrc7, p);
                }

                if ((expansionMask & ExpansionType.FdsMask) != 0)
                {
                    fixed (void* p = &Fds)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.Fds, p);
                }

                if ((expansionMask & ExpansionType.Mmc5Mask) != 0)
                {
                    fixed (void* p = &Mmc5)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.Mmc5, p);
                }

                if ((expansionMask & ExpansionType.N163Mask) != 0)
                {
                    fixed (void* p = &N163)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.N163, p);
                }

                if ((expansionMask & ExpansionType.S5BMask) != 0)
                {
                    fixed (void* p = &S5B)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.S5B, p);
                }

                if ((expansionMask & ExpansionType.EPSMMask) != 0)
                {
                    fixed (void* p = &Epsm)
                        NesApu.GetRegisterValues(apuIdx, ExpansionType.EPSM, p);
                }

                NesApu.GetVt02Apu(apuIdx)?.GetRegisterValues(Vt02Regs, Vt02Ages);
                NesApu.GetMmc5PcmApu(apuIdx)?.GetState(Mmc5PcmState, Mmc5PcmAges);

                var upd = NesApu.GetUpd7756Apu(apuIdx);
                if (upd != null)
                {
                    Upd7756State[0] = upd.IsBusy ? 1 : 0;
                    Upd7756State[1] = upd.SampleNumber;
                    Upd7756State[2] = upd.Divider;
                    Upd7756State[3] = upd.SampleRateHz;
                    Upd7756State[4] = upd.AdpcmState;
                    Upd7756State[5] = upd.DacValue;
                    Upd7756State[6] = upd.RomOffset;
                    Upd7756State[7] = upd.RomUsed;
                    Upd7756State[8] = upd.ProjectRomSize;
                }

                NesApu.GetYm2413Apu(apuIdx)?.GetRegisterValues(Ym2413Regs, Ym2413Ages);

                var vt369 = NesApu.GetVt369Apu(apuIdx);
                if (vt369 != null)
                {
                    Vt369State[0] = vt369.DacValue;
                    Vt369State[1] = (int)Math.Round(vt369.SampleRateHz);
                    for (int i = 0; i < Vt369Apu.NumVoices; i++)
                    {
                        Vt369State[2 + i * 4] = vt369.IsVoicePlaying(i) ? 1 : 0;
                        Vt369State[3 + i * 4] = vt369.GetVoiceVolume(i);
                        Vt369State[4 + i * 4] = vt369.GetVoiceOutput(i);
                        Vt369State[5 + i * 4] = vt369.GetVoiceHeader(i);
                    }
                }

                NesApu.GetVt32Apu(apuIdx)?.GetState(Vt32State);
                NesApu.GetM50805Apu(apuIdx)?.GetState(M50805State);
                NesApu.GetAdpcm3BitApu(apuIdx)?.GetState(Adpcm3BitState);
                NesApu.GetWr550400Apu(apuIdx)?.GetState(Wr550400State);
                NesApu.GetCf4DacApu(apuIdx)?.GetState(Cf4DacState);
                NesApu.GetTms5220Apu(apuIdx)?.GetState(Tms5220State);
                NesApu.GetAsderApu(apuIdx)?.GetState(AsderState);
                NesApu.GetDripGameApu(apuIdx)?.GetState(DripGameState);
                NesApu.GetMxm1Apu(apuIdx)?.GetState(Mxm1State);
                NesApu.GetUm5100Apu(apuIdx)?.GetState(Um5100State);
                NesApu.GetTsp50C04Apu(apuIdx)?.GetState(Tsp50C04State);
                NesApu.GetPolyDpcm(apuIdx)?.GetState(PolyDpcmState);
                NesApu.GetPolyDpcm(apuIdx)?.GetWaves(PolyDpcmWaves);

                var msm = NesApu.GetMsm6585Apu(apuIdx);
                if (msm != null)
                {
                    Msm6585State[0] = msm.Rate;
                    Msm6585State[1] = msm.RateHz;
                    Msm6585State[2] = msm.Signal;
                    Msm6585State[3] = msm.StepIndex;
                    Msm6585State[4] = msm.FifoCount;
                    Msm6585State[5] = msm.IsPlaying ? 1 : 0;
                    Msm6585State[6] = msm.LastData;
                    Msm6585Ages[0] = msm.DataAge;
                    Msm6585Ages[1] = msm.RateAge;
                    msm.UpdateAges();
                }
            }

            public void SetPalMode(bool p)
            {
                pal = p;
            }

            private byte GetApuRegisterValue(int reg, out byte age)
            {
                var idx = reg - NesApu.APU_PL1_VOL;
                age = Apu.Ages[idx];
                return Apu.Regs[idx];
            }

            private byte GetVrc6RegisterValue(int reg, out byte age)
            {
                int idx;

                if (reg <= NesApu.VRC6_CTRL)
                    idx = reg - NesApu.VRC6_PL1_VOL;
                else if (reg <= NesApu.VRC6_PL2_HI)
                    idx = reg - NesApu.VRC6_PL2_VOL + 3;
                else
                    idx = reg - NesApu.VRC6_SAW_VOL + 6;

                age = Vrc6.Ages[idx];
                return Vrc6.Regs[idx];
            }

            private byte GetVrc7RegisterValue(int reg, int sub, out byte age)
            {
                Debug.Assert(reg == NesApu.VRC7_REG_WRITE || reg == NesApu.VRC7_SILENCE);

                if (reg == NesApu.VRC7_SILENCE)
                {
                    age = Vrc7.Ages[0];
                    return Vrc7.Regs[0];
                }
                else
                {
                    age = Vrc7.InternalAges[sub];
                    return Vrc7.InternalRegs[sub];
                }
            }

            private byte GetFdsRegisterValue(int reg, int sub, out byte age)
            {
                if (reg < NesApu.FDS_VOL_ENV)
                {
                    age = 0xff;
                    return Fds.Wave[reg - NesApu.FDS_WAV_START];
                }
                else if (reg == NesApu.FDS_MOD_TABLE && sub >= 0) // Hacky wait to access the mod table.
                {
                    age = 0xff;
                    return Fds.Mod[sub];
                }
                else
                {
                    var idx = reg - NesApu.FDS_VOL_ENV;
                    age = Fds.Ages[idx];
                    return Fds.Regs[idx];
                }
            }

            private byte GetN163RegisterValue(int reg, int sub, out byte age)
            {
                Debug.Assert(reg == NesApu.N163_DATA);

                age = N163.Ages[sub];
                return N163.Regs[sub];
            }

            private byte GetMmc5RegisterValue(int reg, out byte age)
            {
                // MMC5 PCM, emulated in C# (FamiStudio: Dream Update).
                if (reg == NesApu.MMC5_PCM_MODE || reg == NesApu.MMC5_PCM_DATA)
                {
                    var pcmIdx = reg - NesApu.MMC5_PCM_MODE;
                    age = Mmc5PcmAges[pcmIdx];
                    return (byte)Mmc5PcmState[pcmIdx];
                }

                var idx = reg == NesApu.MMC5_SND_CHN ? 8 : reg - NesApu.MMC5_PL1_VOL;
                age = Mmc5.Ages[idx];
                return Mmc5.Regs[idx];
            }

            private byte GetS5BRegisterValue(int reg, int sub, out byte age)
            {
                Debug.Assert(reg == NesApu.S5B_DATA);

                age = S5B.Ages[sub];
                return S5B.Regs[sub];
            }

            private byte GetEpsmRegisterValue_A0(int reg, int sub, out byte age)
            {
                //Debug.Assert(reg == NesApu.EPSM_DATA0 || reg == NesApu.EPSM_DATA1);
                if (reg == NesApu.EPSM_DATA0)
                {
                    age = Epsm.Ages_A0[sub];
                    return Epsm.Regs_A0[sub];
                }
                else
                {
                    age = Epsm.Ages_A1[sub];
                    return Epsm.Regs_A1[sub];
                }
            }

            private byte GetVt02RegisterValue(int reg, out byte age)
            {
                var idx = Utils.Clamp(reg - NesApu.VT02_PL1_VOL, 0, Vt02Regs.Length - 1);
                age = Vt02Ages[idx];
                return Vt02Regs[idx];
            }

            public byte GetRegisterValue(int exp, int reg, out byte age, int sub = -1)
            {
                switch (exp)
                {
                    case ExpansionType.None: return GetApuRegisterValue(reg, out age);
                    case ExpansionType.Vrc6: return GetVrc6RegisterValue(reg, out age);
                    case ExpansionType.Vrc7: return GetVrc7RegisterValue(reg, sub, out age);
                    case ExpansionType.Fds:  return GetFdsRegisterValue(reg, sub, out age);
                    case ExpansionType.Mmc5: return GetMmc5RegisterValue(reg, out age);
                    case ExpansionType.N163: return GetN163RegisterValue(reg, sub, out age);
                    case ExpansionType.S5B:  return GetS5BRegisterValue(reg, sub, out age);
                    case ExpansionType.EPSM: return GetEpsmRegisterValue_A0(reg, sub, out age);
                    case ExpansionType.VT02: return GetVt02RegisterValue(reg, out age);
                    case ExpansionType.Msm6585:
                        age = Msm6585Ages[Utils.Clamp(reg - MSM6585_DATA, 0, 1)];
                        return reg == MSM6585_DATA ? (byte)Msm6585State[6] : (byte)(Msm6585State[0] << 6);
                    case ExpansionType.Ym2413:
                        age = Ym2413Ages[sub & 0x3f];
                        return Ym2413Regs[sub & 0x3f];
                    case ExpansionType.Upd7756:
                    case ExpansionType.Vt369:
                        age = 255;
                        return 0;
                }

                Debug.Assert(false);
                age = 0;
                return 0;
            }

            public byte GetRegisterValue(int exp, int reg, int sub = -1)
            {
                return GetRegisterValue(exp, reg, out _, sub);
            }

            public int GetMergedRegisterValue(int exp, int regLo, int regHi, int maskHi)
            {
                var periodLo = GetRegisterValue(exp, regLo);
                var periodHi = GetRegisterValue(exp, regHi) & maskHi;

                return (periodHi << 8) | periodLo;
            }

            public int GetMergedSubRegisterValue(int exp, int reg, int subLo, int subHi, int maskHi)
            {
                var periodLo = GetRegisterValue(exp, reg, subLo);
                var periodHi = GetRegisterValue(exp, reg, subHi) & maskHi;

                return (periodHi << 8) | periodLo;
            }

            public int GetMergedSubRegisterValue(int exp, int reg, int subLo, int subMi, int subHi, int maskHi)
            {
                var periodLo = GetRegisterValue(exp, reg, subLo);
                var periodMd = GetRegisterValue(exp, reg, subMi);
                var periodHi = GetRegisterValue(exp, reg, subHi) & maskHi;

                return (periodHi << 16) | (periodMd << 8) | periodLo;
            }
        };

        public static ushort[] GetNoteTableForChannelType(int channelType, bool pal, int numN163Channels, int tuning = 440)
        {
            var noteTableSet = GetOrCreateNoteTableSet(tuning);

            // Same chip as the VRC7, same clock (FamiStudio: Dream Update).
            if (ChannelType.IsYm2413Channel(channelType))
                return noteTableSet.NoteTableVrc7;

            switch (channelType)
            {
                case ChannelType.Vrc6Saw:
                    return pal ? noteTableSet.NoteTableVrc6SawPAL : noteTableSet.NoteTableVrc6Saw;
                case ChannelType.FdsWave:
                    return pal ? noteTableSet.NoteTableFdsPAL : noteTableSet.NoteTableFds;
                case ChannelType.PolyDpcm1:
                case ChannelType.PolyDpcm2:
                case ChannelType.PolyDpcm3:
                case ChannelType.PolyDpcm4:
                case ChannelType.PolyDpcm5:
                case ChannelType.PolyDpcm6:
                    return pal ? noteTableSet.NoteTablePolyDpcmPAL : noteTableSet.NoteTablePolyDpcm;
                case ChannelType.N163Wave1:
                case ChannelType.N163Wave2:
                case ChannelType.N163Wave3:
                case ChannelType.N163Wave4:
                case ChannelType.N163Wave5:
                case ChannelType.N163Wave6:
                case ChannelType.N163Wave7:
                case ChannelType.N163Wave8:
                    return pal ? noteTableSet.NoteTableN163PAL[numN163Channels - 1] : noteTableSet.NoteTableN163[numN163Channels - 1];
                case ChannelType.Vrc7Fm1:
                case ChannelType.Vrc7Fm2:
                case ChannelType.Vrc7Fm3:
                case ChannelType.Vrc7Fm4:
                case ChannelType.Vrc7Fm5:
                case ChannelType.Vrc7Fm6:
                    return noteTableSet.NoteTableVrc7;
                case ChannelType.EPSMSquare1:
                case ChannelType.EPSMSquare2:
                case ChannelType.EPSMSquare3:
                    return noteTableSet.NoteTableEPSM;
                case ChannelType.EPSMFm1:
                case ChannelType.EPSMFm2:
                case ChannelType.EPSMFm3:
                case ChannelType.EPSMFm4:
                case ChannelType.EPSMFm5:
                case ChannelType.EPSMFm6:
                    return noteTableSet.NoteTableEPSMFm;
                default:
                    return pal ? noteTableSet.NoteTablePAL : noteTableSet.NoteTableNTSC;
            }
        }

        public static ushort GetPitchLimitForChannelType(int channelType)
        {
            if (ChannelType.IsYm2413Channel(channelType) || ChannelType.IsPolyDpcmChannel(channelType))
                return NesApu.MaximumPeriod16Bit;

            switch (channelType)
            {
                case ChannelType.FdsWave:
                case ChannelType.Vrc6Saw:
                case ChannelType.Vrc6Square1:
                case ChannelType.Vrc6Square2:
                case ChannelType.EPSMSquare1:
                case ChannelType.EPSMSquare2:
                case ChannelType.EPSMSquare3:
                case ChannelType.S5BSquare1:
                case ChannelType.S5BSquare2:
                case ChannelType.S5BSquare3:
                    return NesApu.MaximumPeriod12Bit;
                case ChannelType.Vrc7Fm1:
                case ChannelType.Vrc7Fm2:
                case ChannelType.Vrc7Fm3:
                case ChannelType.Vrc7Fm4:
                case ChannelType.Vrc7Fm5:
                case ChannelType.Vrc7Fm6:
                case ChannelType.EPSMFm1:
                case ChannelType.EPSMFm2:
                case ChannelType.EPSMFm3:
                case ChannelType.EPSMFm4:
                case ChannelType.EPSMFm5:
                case ChannelType.EPSMFm6:
                case ChannelType.N163Wave1:
                case ChannelType.N163Wave2:
                case ChannelType.N163Wave3:
                case ChannelType.N163Wave4:
                case ChannelType.N163Wave5:
                case ChannelType.N163Wave6:
                case ChannelType.N163Wave7:
                case ChannelType.N163Wave8:
                    return NesApu.MaximumPeriod16Bit;
            }

            return NesApu.MaximumPeriod11Bit;
        }

        // ------------------------------------------------------------------------------------
        // 7-bit PCM ("raw $4011") streaming.
        //
        // Real games play raw PCM by writing the DMC delta counter ($4011) at a regular
        // interval from a cycle-counted loop or an IRQ. We emulate this by "pumping" $4011
        // writes at their exact CPU cycle. Every register write / cycle skip done by the
        // channel states first flushes the PCM writes that are due, so the samples stay
        // perfectly evenly spaced even while the rest of the sound engine is running, and
        // end of frame flushes the remaining ones. No changes to NesSndEmu are needed.
        // ------------------------------------------------------------------------------------

        private class PcmStream
        {
            public byte[] Data;
            public int    Position;
            public int    Period;   // In CPU cycles, same as the DMC period table.
            public int    NextTime; // CPU cycle (relative to start of the current frame) of the next write.
            public bool   Loop;
            public bool   Active;
        }

        // Must match "dmc_period_table" in Nes_Oscs.cpp.
        public static readonly int[,] DmcPeriods = new int[2, 16]
        {
            { 428, 380, 340, 320, 286, 254, 226, 214, 190, 160, 142, 128, 106,  84,  72,  54 }, // NTSC
            { 398, 354, 316, 298, 276, 236, 210, 198, 176, 148, 132, 118,  98,  78,  66,  50 }  // PAL
        };

        // Must match "frame_length" in Simple_Apu.cpp.
        private const int FrameLengthNTSC = 29780;
        private const int FrameLengthPAL  = 33247;

        private static readonly PcmStream[] pcmStreams   = CreatePcmStreams();
        private static readonly int[]       frameLengths = CreateFrameLengths();
        private static readonly bool[]      apuIsPal     = new bool[2 + NUM_WAV_EXPORT_APU];
        private static readonly bool[]      apuSeeking   = new bool[2 + NUM_WAV_EXPORT_APU];

        private static PcmStream[] CreatePcmStreams()
        {
            var streams = new PcmStream[2 + NUM_WAV_EXPORT_APU];
            for (int i = 0; i < streams.Length; i++)
                streams[i] = new PcmStream();
            return streams;
        }

        private static int[] CreateFrameLengths()
        {
            var lengths = new int[2 + NUM_WAV_EXPORT_APU];
            for (int i = 0; i < lengths.Length; i++)
                lengths[i] = FrameLengthNTSC;
            return lengths;
        }

        public static int GetPcmPeriod(int apuIdx, int dmcRateIndex)
        {
            return DmcPeriods[apuIsPal[apuIdx] ? 1 : 0, dmcRateIndex & 15];
        }

        // Starts streaming 7-bit values (0-127) to $4011, one every "period" CPU cycles.
        public static void StartPcm(int apuIdx, byte[] data, int period, bool loop)
        {
            var pcm = pcmStreams[apuIdx];

            pcm.Active = false;

            if (data == null || data.Length == 0 || period <= 0)
                return;

            pcm.Data     = data;
            pcm.Position = 0;
            pcm.Period   = period;
            pcm.Loop     = loop;
            pcm.NextTime = apuSeeking[apuIdx] ? 0 : SkipCyclesNative(apuIdx, 0); // First sample goes out right away.
            pcm.Active   = true;
        }

        public static void StopPcm(int apuIdx)
        {
            pcmStreams[apuIdx].Active = false;
        }

        public static bool IsPcmPlaying(int apuIdx)
        {
            return pcmStreams[apuIdx].Active;
        }

        // While seeking (no audio is produced), simply advance the stream by one frame
        // worth of samples so that a long sample resumes at the correct place.
        public static void AdvancePcmWhileSeeking(int apuIdx)
        {
            var pcm = pcmStreams[apuIdx];

            if (!pcm.Active || !apuSeeking[apuIdx])
                return;

            var frameLength = frameLengths[apuIdx];

            while (pcm.Active && pcm.NextTime < frameLength)
            {
                AdvancePcmPosition(pcm);
                pcm.NextTime += pcm.Period;
            }

            pcm.NextTime -= frameLength;
        }

        private static void AdvancePcmPosition(PcmStream pcm)
        {
            if (++pcm.Position >= pcm.Data.Length)
            {
                if (pcm.Loop)
                {
                    pcm.Position = 0;
                }
                else
                {
                    // Like most raw PCM players, we simply leave the DAC at the last value.
                    pcm.Active = false;
                }
            }
        }

        // Writes all the PCM samples that are due within the next "aheadCycles" cycles.
        // Returns the emulator time after the writes.
        private static int PumpPcm(int apuIdx, PcmStream pcm, int aheadCycles)
        {
            var now = SkipCyclesNative(apuIdx, 0);
            var target = now + aheadCycles;

            while (pcm.Active && pcm.NextTime <= target)
            {
                // NesSndEmu advances 4 cycles before applying a write, so skip to 4 cycles before.
                var skip = pcm.NextTime - 4 - now;
                if (now + Math.Max(skip, 0) + 4 > target)
                    break;
                if (skip > 0)
                    now = SkipCyclesNative(apuIdx, skip);

                WriteApuRegister(apuIdx, APU_DMC_RAW, pcm.Data[pcm.Position] & 0x7f);
                now += 4;

                AdvancePcmPosition(pcm);
                pcm.NextTime += pcm.Period;
            }

            return now;
        }

        public static int Init(int apuIdx, int sampleRate, int bassFreq, int pal, int seperateTnd, int expansion, DmcReadDelegate dmcCallback)
        {
            pcmStreams[apuIdx].Active = false;
            apuSeeking[apuIdx] = false;
            apuIsPal[apuIdx] = pal != 0;
            lastSkipTimes[apuIdx] = 0;
            frameLengths[apuIdx] = pal != 0 ? FrameLengthPAL : FrameLengthNTSC;
            vt02FrameLengths[apuIdx] = frameLengths[apuIdx];
            apuStereo[apuIdx] = (expansion & APU_EXPANSION_MASK_EPSM) != 0;

            // VT02 is not known by NesSndEmu, we emulate it ourselves.
            vt02Apus[apuIdx] = (expansion & APU_EXPANSION_MASK_VT02) != 0 ? new Vt02Apu(pal != 0, sampleRate, bassFreq, -5.0f, 14000) : null;

            // Same for all the other chips of FamiStudio: Dream Update.
            var managed = new List<ManagedExpansionApu>();

            for (int exp = 1; exp < NumExpansions; exp++)
            {
                var chip = (expansion & (1 << (exp - 1))) != 0 ? CreateManagedApu(exp, pal != 0, sampleRate, bassFreq) : null;
                chipApus[apuIdx][exp] = chip;
                if (chip != null)
                    managed.Add(chip);
            }

            managedApus[apuIdx] = managed.ToArray();
            polyDpcms[apuIdx] = (expansion & APU_EXPANSION_MASK_POLYDPCM) != 0 ? new PolyDpcmStream(polyDpcmVoices[apuIdx], pal != 0, sampleRate) : null;

            um6561Apus[apuIdx] = consoleSounds[apuIdx] == ConsoleSoundType.Um6561 ? new Um6561Apu(pal != 0, sampleRate, bassFreq, -5.0f, 14000) : null;

            expansion &= ~APU_EXPANSION_MASK_MANAGED;

            return InitNative(apuIdx, sampleRate, bassFreq, pal, seperateTnd, expansion, dmcCallback);
        }

        public static void Reset(int apuIdx)
        {
            pcmStreams[apuIdx].Active = false;
            vt02Apus[apuIdx]?.Reset();
            foreach (var m in managedApus[apuIdx])
                m.Reset();
            um6561Apus[apuIdx]?.Reset();
            ResetNative(apuIdx);
        }

        private static readonly int[] consoleSounds = new int[2 + NUM_WAV_EXPORT_APU];
        private static readonly byte[] ReversedBits = CreateReversedBits();

        private static byte[] CreateReversedBits()
        {
            var table = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                for (int b = 0; b < 8; b++)
                    table[i] |= (byte)(((i >> b) & 1) << (7 - b));
            }
            return table;
        }

        // See ConsoleSoundType. Set once, before Init.
        public static void SetConsoleSound(int apuIdx, int console)
        {
            consoleSounds[apuIdx] = console;
        }

        // The 5 channels of the NES on a chip, that replace the sound of the ones of NesSndEmu. Null for the other consoles.
        private static readonly Um6561Apu[] um6561Apus = new Um6561Apu[2 + NUM_WAV_EXPORT_APU];

        public static Um6561Apu GetUm6561Apu(int apuIdx) => um6561Apus[apuIdx];

        // Every write to NesSndEmu goes through here.
        private static void WriteApuRegister(int apuIdx, int addr, int data)
        {
            WriteRegisterNative(apuIdx, addr, data);

            var um6561 = um6561Apus[apuIdx];
            if (um6561 != null && um6561.IsRegister(addr))
            {
                if (apuSeeking[apuIdx])
                    um6561.WriteShadowRegister(addr, data);
                else
                    um6561.WriteRegister(SkipCyclesNative(apuIdx, 0), addr, data);
            }
        }

        // The famiclones have the 25% and 50% duties swapped. Doing it twice gives the original value.
        private static int SwapDutyBits(int data)
        {
            return (data & 0x3f) | (Vt02Apu.SwapDuty((data >> 6) & 3) << 6);
        }

        public static void WriteRegister(int apuIdx, int addr, int data)
        {
            if (consoleSounds[apuIdx] == ConsoleSoundType.Ua6527P && (addr == APU_PL1_VOL || addr == APU_PL2_VOL))
                data = SwapDutyBits(data);

            // The DPCM channel of the polyphony never stops.
            if (addr == APU_SND_CHN && polyDpcms[apuIdx] != null)
                data |= 0x10;

            var pcm = pcmStreams[apuIdx];
            if (pcm.Active && !apuSeeking[apuIdx])
                PumpPcm(apuIdx, pcm, 4);

            // C# chips (FamiStudio: Dream Update). Not NesSndEmu registers, but the CPU still takes 4 cycles to write them.
            var managed = managedApus[apuIdx];
            for (int i = 0; i < managed.Length; i++)
            {
                if (managed[i].IsRegister(addr))
                {
                    managed[i].WriteRegister(SkipCyclesNative(apuIdx, 4), addr, data);
                    return;
                }
            }

            var vt02 = vt02Apus[apuIdx];
            if (vt02 != null)
            {
                if (Vt02Apu.IsVt02Register(addr))
                {
                    // Not a NesSndEmu register, but the CPU still takes 4 cycles to write it.
                    vt02.WriteRegister(SkipCyclesNative(apuIdx, 4), addr, data);
                    return;
                }

                WriteApuRegister(apuIdx, addr, data);

                // The frame counter is shared by both XOPs.
                if (addr == APU_FRAME_CNT)
                    vt02.WriteRegister(SkipCyclesNative(apuIdx, 0), addr, data);

                return;
            }

            WriteApuRegister(apuIdx, addr, data);
        }

        // NesSndEmu closes the app if the writes of a frame don't fit in it. The heaviest song with 64 channels uses 88% of a frame, so
        // this is only in case something bigger appears : near the end of the frame, nobody waits for the chips anymore.
        // It doesn't ask NesSndEmu for the time until then, because asking also moves the chips, and the FDS sounds slightly different.
        private const int FrameReserveCycles = 2048;
        private static readonly int[] lastSkipTimes = new int[2 + NUM_WAV_EXPORT_APU];

        public static int SkipCycles(int apuIdx, int cycles)
        {
            var frameEnd = frameLengths[apuIdx] - FrameReserveCycles;
            if (lastSkipTimes[apuIdx] > frameEnd - 1024 && !apuSeeking[apuIdx])
                cycles = Utils.Clamp(frameEnd - SkipCyclesNative(apuIdx, 0), 0, cycles);

            return lastSkipTimes[apuIdx] = SkipCyclesInternal(apuIdx, cycles);
        }

        private static int SkipCyclesInternal(int apuIdx, int cycles)
        {
            var pcm = pcmStreams[apuIdx];
            if (pcm.Active && !apuSeeking[apuIdx] && cycles > 0)
            {
                var start = SkipCyclesNative(apuIdx, 0);
                var now = PumpPcm(apuIdx, pcm, cycles);
                var remaining = start + cycles - now;
                return remaining > 0 ? SkipCyclesNative(apuIdx, remaining) : now;
            }

            return SkipCyclesNative(apuIdx, cycles);
        }

        public static void EndFrame(int apuIdx)
        {
            var pcm = pcmStreams[apuIdx];

            // Simple_Apu::end_frame alternates between 2 lengths that are 1 cycle apart (29780/29781 cycles in NTSC,
            // 33246/33247 in PAL), and asserts if we go past the shortest one. A sample due on that last cycle simply
            // goes out at the start of the next frame.
            var frameLength = frameLengths[apuIdx] & ~1;

            if (pcm.Active && !apuSeeking[apuIdx])
            {
                var now = SkipCyclesNative(apuIdx, 0);
                if (frameLength > now)
                    PumpPcm(apuIdx, pcm, frameLength - now);
            }

            var vt02 = vt02Apus[apuIdx];
            var managed = managedApus[apuIdx];
            var um6561 = um6561Apus[apuIdx];
            var samplesBefore = vt02 != null || um6561 != null || managed.Length > 0 ? SamplesAvailable(apuIdx) : 0;

            EndFrameNative(apuIdx);
            lastSkipTimes[apuIdx] = 0;

            // Actual length of the frame that just ended.
            frameLengths[apuIdx] ^= 1;

            if (pcm.Active && !apuSeeking[apuIdx])
                pcm.NextTime -= frameLengths[apuIdx];

            if (vt02 != null || um6561 != null || managed.Length > 0)
            {
                vt02FrameLengths[apuIdx] = frameLengths[apuIdx];

                var numSamples = SamplesAvailable(apuIdx) - samplesBefore;

                vt02?.EndFrame(vt02FrameLengths[apuIdx], numSamples, apuSeeking[apuIdx]);
                um6561?.EndFrame(vt02FrameLengths[apuIdx], numSamples, apuSeeking[apuIdx]);

                for (int i = 0; i < managed.Length; i++)
                    managed[i].EndFrame(vt02FrameLengths[apuIdx], numSamples, apuSeeking[apuIdx]);
            }

            polyDpcms[apuIdx]?.EndFrame(frameLengths[apuIdx], apuSeeking[apuIdx]);
        }

        public static void StartSeeking(int apuIdx)
        {
            apuSeeking[apuIdx] = true;
            um6561Apus[apuIdx]?.StartSeeking();
            StartSeekingNative(apuIdx);
        }

        // ------------------------------------------------------------------------------------
        // FamicloneStudio : DPCM polyphony, see PolyDpcm.cs.
        // ------------------------------------------------------------------------------------

        private static readonly PolyDpcmStream[] polyDpcms = new PolyDpcmStream[2 + NUM_WAV_EXPORT_APU];

        private static readonly int[] polyDpcmVoices = Enumerable.Repeat(PolyDpcmMixer.DefaultVoices, 2 + NUM_WAV_EXPORT_APU).ToArray();

        public static PolyDpcmStream GetPolyDpcm(int apuIdx) => polyDpcms[apuIdx];

        // Set once, before Init.
        public static void SetPolyDpcmVoices(int apuIdx, int numVoices)
        {
            polyDpcmVoices[apuIdx] = numVoices;
        }

        // Takes the DAC to the middle before the song starts, so that nobody hears it, then leaves the DPCM
        // channel playing for good. A ROM does the same with a slow ramp.
        // To call after muting the channels : NesSndEmu hides the jump of doing it only in its first samples.
        public static unsafe void StartPolyDpcm(int apuIdx)
        {
            if (polyDpcms[apuIdx] == null)
                return;

            const int SilentFrames = 32; // Even, the length of the frames alternates.

            WriteApuRegister(apuIdx, APU_DMC_RAW, PolyDpcmMixer.InitialLevel);

            for (int i = 0; i < SilentFrames; i++)
            {
                EndFrameNative(apuIdx);

                var count = SamplesAvailable(apuIdx);
                um6561Apus[apuIdx]?.EndFrame(frameLengths[apuIdx] ^ (~i & 1), count, true);
                var discarded = new short[count * 2 + 1];
                fixed (short* p = discarded)
                    ReadSamplesNative(apuIdx, new IntPtr(p), count);
            }

            StartPolyDpcmDma(apuIdx);
            polyDpcms[apuIdx].Start(SkipCyclesNative(apuIdx, 0));
        }

        private static void StartPolyDpcmDma(int apuIdx)
        {
            WriteApuRegister(apuIdx, APU_DMC_START, 0x00);
            WriteApuRegister(apuIdx, APU_DMC_LEN,   0xff);
            WriteApuRegister(apuIdx, APU_DMC_FREQ,  0x40 | PolyDpcmMixer.DmcRateIndex);
            WriteApuRegister(apuIdx, APU_SND_CHN,   0x1f);
        }

        public static void PolyDpcmSetVoice(int apuIdx, int voice, ushort step, int volume, byte[] wave)
        {
            // What it takes the CPU to leave the values ready for the mixer.
            polyDpcms[apuIdx]?.SetVoice(SkipCycles(apuIdx, 16), voice, step, volume, wave);
        }

        public static void PolyDpcmResetPhase(int apuIdx, int voice)
        {
            polyDpcms[apuIdx]?.ResetPhase(SkipCycles(apuIdx, 8), voice);
        }

        public static void PolyDpcmStartSample(int apuIdx, byte[] data, bool loop)
        {
            polyDpcms[apuIdx]?.StartSample(SkipCycles(apuIdx, 16), data, loop);
        }

        public static int GetPolyDpcmWavePos(int apuIdx, int voice)
        {
            var poly = polyDpcms[apuIdx];
            return poly != null ? poly.Mixer.GetPhase(voice) >> 10 : 0;
        }

        // ------------------------------------------------------------------------------------
        // FamiStudio: Dream Update : VT02 (XOP2), see Vt02Apu.cs.
        // ------------------------------------------------------------------------------------

        private static readonly Vt02Apu[] vt02Apus         = new Vt02Apu[2 + NUM_WAV_EXPORT_APU];
        private static readonly int[]     vt02FrameLengths = new int[2 + NUM_WAV_EXPORT_APU];
        private static readonly bool[]    apuStereo        = new bool[2 + NUM_WAV_EXPORT_APU];

        public static Vt02Apu GetVt02Apu(int apuIdx)
        {
            return vt02Apus[apuIdx];
        }

        // Streams 8-bit PCM to the XOP2 DA, one value every "period" CPU cycles. This
        // is what a CPU loop writing $4031 does, or the PCM DMA of the VT02 if "dma" is true.
        public static void Vt02StartPcm(int apuIdx, byte[] data, int period, bool loop, bool dma = false)
        {
            vt02Apus[apuIdx]?.StartPcm(SkipCyclesNative(apuIdx, 0), data, period, loop, dma);
        }

        // True if $4030 gives the DMA to the XOP2 PCM instead of the DPCM channel.
        public static bool IsVt02DmaInPcmMode(int apuIdx)
        {
            return vt02Apus[apuIdx] != null && vt02Apus[apuIdx].IsDmaInPcmMode;
        }

        public static void Vt02StopPcm(int apuIdx)
        {
            vt02Apus[apuIdx]?.StopPcm(SkipCyclesNative(apuIdx, 0));
        }

        // ------------------------------------------------------------------------------------
        // FamiStudio: Dream Update : the chips that are emulated in C#, see ManagedExpansionApu.cs.
        // ------------------------------------------------------------------------------------

        private const int NumExpansions = APU_EXPANSION_MXM1 + 1;

        private static readonly ManagedExpansionApu[][] chipApus    = CreateManagedArrays(NumExpansions); // One per expansion, null if the project doesn't use it.
        private static readonly ManagedExpansionApu[][] managedApus = CreateManagedArrays(0);             // The ones that the project uses.

        private static ManagedExpansionApu[][] CreateManagedArrays(int size)
        {
            var arrays = new ManagedExpansionApu[2 + NUM_WAV_EXPORT_APU][];
            for (int i = 0; i < arrays.Length; i++)
                arrays[i] = new ManagedExpansionApu[size];
            return arrays;
        }

        // To add a chip : its class here, and its functions below. The treble is replaced by the one of the mixer.
        private static ManagedExpansionApu CreateManagedApu(int exp, bool pal, int sampleRate, int bassFreq)
        {
            const float Treble = -5.0f;
            const int   Rolloff = 14000;

            switch (exp)
            {
                case APU_EXPANSION_MMC5:      return new Mmc5PcmApu(pal, sampleRate, bassFreq, Treble, Rolloff); // Only its PCM, NesSndEmu has the squares.
                case APU_EXPANSION_UPD7756:   return new Upd7756Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_MSM6585:   return new Msm6585Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_YM2413:    return new Ym2413Apu(pal, sampleRate, bassFreq, -15.0f, Rolloff);
                case APU_EXPANSION_VT369:     return new Vt369Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_VT32:      return new Vt32Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_M50805:    return new M50805Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_ADPCM3BIT: return new Adpcm3BitApu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_WR550400:  return new Wr550400Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_CF4DAC:    return new Cf4DacApu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_TMS5220:   return new Tms5220Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_ASDER:     return new AsderApu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_DRIPGAME:  return new DripGameApu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_MXM1:      return new Mxm1Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_TSP50C04:  return new Tsp50C04Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
                case APU_EXPANSION_UM5100:    return new Um5100Apu(pal, sampleRate, bassFreq, Treble, Rolloff);
            }

            return null;
        }

        private static void SetManagedMixer(ManagedExpansionApu apu, ExpansionMixer[] expMixerSettings, int exp, float globalVolumeDb)
        {
            if (apu != null && expMixerSettings.Length > exp)
            {
                var settings = expMixerSettings[exp];
                apu.SetTreble(settings.TrebleDb, settings.TrebleRolloffHz);
                apu.SetVolume(Utils.DbToAmplitude(settings.VolumeDb + globalVolumeDb));
            }
        }

        public static Mmc5PcmApu   GetMmc5PcmApu  (int apuIdx) => (Mmc5PcmApu)chipApus[apuIdx][APU_EXPANSION_MMC5];
        public static Upd7756Apu   GetUpd7756Apu  (int apuIdx) => (Upd7756Apu)chipApus[apuIdx][APU_EXPANSION_UPD7756];
        public static Msm6585Apu   GetMsm6585Apu  (int apuIdx) => (Msm6585Apu)chipApus[apuIdx][APU_EXPANSION_MSM6585];
        public static Ym2413Apu    GetYm2413Apu   (int apuIdx) => (Ym2413Apu)chipApus[apuIdx][APU_EXPANSION_YM2413];
        public static Vt369Apu     GetVt369Apu    (int apuIdx) => (Vt369Apu)chipApus[apuIdx][APU_EXPANSION_VT369];
        public static Vt32Apu      GetVt32Apu     (int apuIdx) => (Vt32Apu)chipApus[apuIdx][APU_EXPANSION_VT32];
        public static M50805Apu    GetM50805Apu   (int apuIdx) => (M50805Apu)chipApus[apuIdx][APU_EXPANSION_M50805];
        public static Adpcm3BitApu GetAdpcm3BitApu(int apuIdx) => (Adpcm3BitApu)chipApus[apuIdx][APU_EXPANSION_ADPCM3BIT];
        public static Wr550400Apu  GetWr550400Apu (int apuIdx) => (Wr550400Apu)chipApus[apuIdx][APU_EXPANSION_WR550400];
        public static Cf4DacApu    GetCf4DacApu   (int apuIdx) => (Cf4DacApu)chipApus[apuIdx][APU_EXPANSION_CF4DAC];
        public static Tms5220Apu   GetTms5220Apu  (int apuIdx) => (Tms5220Apu)chipApus[apuIdx][APU_EXPANSION_TMS5220];
        public static AsderApu     GetAsderApu    (int apuIdx) => (AsderApu)chipApus[apuIdx][APU_EXPANSION_ASDER];
        public static DripGameApu  GetDripGameApu (int apuIdx) => (DripGameApu)chipApus[apuIdx][APU_EXPANSION_DRIPGAME];
        public static Um5100Apu    GetUm5100Apu   (int apuIdx) => (Um5100Apu)chipApus[apuIdx][APU_EXPANSION_UM5100];
        public static Mxm1Apu      GetMxm1Apu     (int apuIdx) => (Mxm1Apu)chipApus[apuIdx][APU_EXPANSION_MXM1];
        public static Tsp50C04Apu  GetTsp50C04Apu (int apuIdx) => (Tsp50C04Apu)chipApus[apuIdx][APU_EXPANSION_TSP50C04];

        // Streams 8-bit PCM to the MMC5 DAC ($5011), one value every "period" CPU cycles.
        public static void Mmc5StartPcm(int apuIdx, byte[] data, int period, bool loop)
        {
            GetMmc5PcmApu(apuIdx)?.StartPcm(SkipCyclesNative(apuIdx, 0), data, period, loop);
        }

        public static void Mmc5StopPcm(int apuIdx)
        {
            GetMmc5PcmApu(apuIdx)?.StopPcm(SkipCyclesNative(apuIdx, 0));
        }

        // For the chips with a single channel. See "GetChipSample" in BasePlayer.cs.
        public static void StartSample(int apuIdx, int expansion, object sample, int param, bool loop)
        {
            (chipApus[apuIdx][expansion] as SingleVoiceApu)?.Start(SkipCyclesNative(apuIdx, 0), sample, param, loop);
        }

        public static void StopSample(int apuIdx, int expansion)
        {
            (chipApus[apuIdx][expansion] as SingleVoiceApu)?.Stop(SkipCyclesNative(apuIdx, 0));
        }

        // These are the commands the main CPU sends to the sound CPU of the VT369.
        public static void Vt369Start(int apuIdx, int voice, byte[] data, bool loop)
        {
            GetVt369Apu(apuIdx)?.StartVoice(SkipCyclesNative(apuIdx, 0), voice, data, loop);
        }

        public static void Vt369Stop(int apuIdx, int voice)
        {
            GetVt369Apu(apuIdx)?.StopVoice(SkipCyclesNative(apuIdx, 0), voice);
        }

        public static void Vt369SetVolume(int apuIdx, int voice, int volume)
        {
            GetVt369Apu(apuIdx)?.SetVoiceVolume(SkipCyclesNative(apuIdx, 0), voice, volume);
        }

        public static void Vt32Start(int apuIdx, int voice, byte[] data, bool pcm, bool loop)
        {
            GetVt32Apu(apuIdx)?.StartVoice(SkipCyclesNative(apuIdx, 0), voice, data, pcm, loop);
        }

        public static void Vt32Stop(int apuIdx, int voice)
        {
            GetVt32Apu(apuIdx)?.StopVoice(SkipCyclesNative(apuIdx, 0), voice);
        }

        public static void DripGameStart(int apuIdx, int voiceIdx, byte[] data, int period, bool loop)
        {
            GetDripGameApu(apuIdx)?.Start(SkipCyclesNative(apuIdx, 0), voiceIdx, data, period, loop);
        }

        public static void DripGameStop(int apuIdx, int voiceIdx)
        {
            GetDripGameApu(apuIdx)?.Stop(SkipCyclesNative(apuIdx, 0), voiceIdx);
        }

        public static void DripGameSetVolume(int apuIdx, int voiceIdx, int volume)
        {
            GetDripGameApu(apuIdx)?.SetVoiceVolume(SkipCyclesNative(apuIdx, 0), voiceIdx, volume);
        }

        public static void Mxm1Start(int apuIdx, int voiceIdx, byte[] data, int step, bool loop)
        {
            GetMxm1Apu(apuIdx)?.Start(SkipCyclesNative(apuIdx, 0), voiceIdx, data, step, loop);
        }

        public static void Mxm1Stop(int apuIdx, int voiceIdx)
        {
            GetMxm1Apu(apuIdx)?.Stop(SkipCyclesNative(apuIdx, 0), voiceIdx);
        }

        public static void Mxm1SetVolume(int apuIdx, int voiceIdx, int volume)
        {
            GetMxm1Apu(apuIdx)?.SetVoiceVolume(SkipCyclesNative(apuIdx, 0), voiceIdx, volume);
        }

        public static unsafe int ReadSamples(int apuIdx, IntPtr buffer, int bufferSize)
        {
            var result = ReadSamplesNative(apuIdx, buffer, bufferSize);
            var vt02 = vt02Apus[apuIdx];

            if (vt02 != null)
            {
                if (buffer == IntPtr.Zero)
                    vt02.DiscardSamples(bufferSize);
                else
                    vt02.MixInto((short*)buffer.ToPointer(), bufferSize, apuStereo[apuIdx]);
            }

            var um6561 = um6561Apus[apuIdx];
            if (um6561 != null)
            {
                if (buffer == IntPtr.Zero)
                    um6561.DiscardSamples(bufferSize);
                else
                    um6561.MixInto((short*)buffer.ToPointer(), bufferSize, apuStereo[apuIdx]);
            }

            foreach (var m in managedApus[apuIdx])
            {
                if (!m.Emulated)
                    continue;

                if (buffer == IntPtr.Zero)
                    m.DiscardSamples(bufferSize);
                else
                    m.MixInto((short*)buffer.ToPointer(), bufferSize, apuStereo[apuIdx]);
            }

            return result;
        }

        public static void RemoveSamples(int apuIdx, int count)
        {
            RemoveSamplesNative(apuIdx, count);
            vt02Apus[apuIdx]?.DiscardSamples(count);
            um6561Apus[apuIdx]?.DiscardSamples(count);
            foreach (var m in managedApus[apuIdx])
                m.DiscardSamples(count);
        }

        // Only saves the time of the C# chips, that is most of it. Until the next Init.
        public static void SetEmulatedExpansions(int apuIdx, int expansionMask)
        {
            for (int exp = 1; exp < NumExpansions; exp++)
            {
                if (chipApus[apuIdx][exp] != null)
                    chipApus[apuIdx][exp].Emulated = (expansionMask & ExpansionToMask(exp)) != 0;
            }
        }

        // Emulated in C#, except the VT02 and the PCM of the MMC5, that have their own rules.
        private static bool IsManagedExpansion(int exp) => exp > APU_EXPANSION_VT02;

        public static void EnableChannel(int apuIdx, int exp, int idx, int enable)
        {
            var poly = polyDpcms[apuIdx];
            if (poly != null && (exp == APU_EXPANSION_POLYDPCM || exp == APU_EXPANSION_NONE && idx == ChannelType.Dpcm))
            {
                // They all go out through the same channel.
                poly.EnableVoice(exp == APU_EXPANSION_POLYDPCM ? idx : PolyDpcmMixer.SampleVoice, enable != 0);
                EnableChannelNative(apuIdx, APU_EXPANSION_NONE, ChannelType.Dpcm, poly.AnyEnabled ? 1 : 0);
                um6561Apus[apuIdx]?.EnableChannel(ChannelType.Dpcm, poly.AnyEnabled);
                return;
            }

            if (exp == APU_EXPANSION_VT02)
                vt02Apus[apuIdx]?.EnableChannel(idx, enable != 0);
            else if (exp == APU_EXPANSION_MMC5 && idx == 2)
                GetMmc5PcmApu(apuIdx)?.EnableChannel(0, enable != 0);
            else if (IsManagedExpansion(exp))
                chipApus[apuIdx][exp]?.EnableChannel(idx, enable != 0);
            else
                EnableChannelNative(apuIdx, exp, idx, enable);

            if (exp == APU_EXPANSION_NONE)
                um6561Apus[apuIdx]?.EnableChannel(idx, enable != 0);
        }

        public static void ResetTriggers(int apuIdx)
        {
            ResetTriggersNative(apuIdx);
            vt02Apus[apuIdx]?.ResetTriggers();
            um6561Apus[apuIdx]?.ResetTriggers();
            foreach (var m in managedApus[apuIdx])
                m.ResetTriggers();
            polyDpcms[apuIdx]?.ResetTriggers();
        }

        public static int GetChannelTrigger(int apuIdx, int exp, int idx)
        {
            if (exp == APU_EXPANSION_VT02)
                return vt02Apus[apuIdx] != null ? vt02Apus[apuIdx].GetChannelTrigger(idx) : TRIGGER_NONE;
            else if (exp == APU_EXPANSION_MMC5 && idx == 2)
                return TRIGGER_NONE;
            else if (exp == APU_EXPANSION_POLYDPCM)
                return polyDpcms[apuIdx] != null ? polyDpcms[apuIdx].GetTrigger(idx) : TRIGGER_NONE;
            else if (IsManagedExpansion(exp))
                return chipApus[apuIdx][exp] != null ? chipApus[apuIdx][exp].GetChannelTrigger(idx) : TRIGGER_NONE;
            else if (exp == APU_EXPANSION_NONE && idx == ChannelType.Triangle && um6561Apus[apuIdx] != null)
                return um6561Apus[apuIdx].GetChannelTrigger(idx);
            else
                return GetChannelTriggerNative(apuIdx, exp, idx);
        }

        public static void StopSeeking(int apuIdx)
        {
            um6561Apus[apuIdx]?.StopSeeking(SkipCyclesNative(apuIdx, 0));
            StopSeekingNative(apuIdx);
            apuSeeking[apuIdx] = false;

            // Resume streaming right away.
            var pcm = pcmStreams[apuIdx];
            if (pcm.Active)
                pcm.NextTime = SkipCyclesNative(apuIdx, 0);

            var poly = polyDpcms[apuIdx];
            if (poly != null)
            {
                WriteApuRegister(apuIdx, APU_DMC_RAW, poly.Mixer.Level);
                StartPolyDpcmDma(apuIdx);
                poly.Start(SkipCyclesNative(apuIdx, 0));
            }
        }

        public static byte[][] CurrentSample = new byte[2 + NUM_WAV_EXPORT_APU][];

        public static int DmcReadCallback(IntPtr data, int addr)
        {
            var apuIdx = data.ToInt32();
            var value = ReadSampleByte(apuIdx, addr);
            um6561Apus[apuIdx]?.AddDmcByte(value);
            return value;
        }

        private static int ReadSampleByte(int apuIdx, int addr)
        {
            var poly = polyDpcms[apuIdx];
            if (poly != null)
                return ReadDmcByte(apuIdx, poly.ReadByte());

            var sample = CurrentSample[apuIdx];
            var offset = addr - DPCMSampleAddr;
            if (sample == null || offset < 0 || offset >= sample.Length)
                return DACDefaultValue;
            else
                return ReadDmcByte(apuIdx, sample[offset]);
        }

        private static int ReadDmcByte(int apuIdx, int value)
        {
            return consoleSounds[apuIdx] == ConsoleSoundType.Um6561 ? ReversedBits[value & 0xff] : value;
        }

        // The low-pass filter of the FDS is the only thing that the reset of the emulation forgets : the end of the last song was heard as a
        // very short click at the start of the next one, and in the exports too. It's cleared with a frame of silence. There is another one
        // before, with the wave all the way up, because the filter rounds down : it goes back to 0 from above, but not from below.
        private static unsafe void ClearFdsFilter(int apuIdx, int sampleRate, int bassCutoffHz, bool pal, int separateTndMode, int expansions, DmcReadDelegate dmcCallback)
        {
            for (int i = 0; i < 2; i++)
            {
                InitNative(apuIdx, sampleRate, bassCutoffHz, pal ? 1 : 0, separateTndMode, expansions, dmcCallback);
                ResetNative(apuIdx);

                if (i == 0)
                {
                    WriteRegisterNative(apuIdx, FDS_VOL, 0x80);
                    WriteRegisterNative(apuIdx, FDS_WAV_START, 0x3f);
                    WriteRegisterNative(apuIdx, FDS_VOL, 0x00);
                }

                EndFrameNative(apuIdx);

                var samples = new short[SamplesAvailable(apuIdx) * 2]; // 2 channels with the EPSM.
                fixed (short* p = samples)
                    ReadSamplesNative(apuIdx, (IntPtr)p, samples.Length / 2);
            }
        }

        public static void InitAndReset(
            int apuIdx, 
            int sampleRate,
            float globalVolumeDb,
            int bassCutoffHz,
            ExpansionMixer[] expMixerSettings,
            bool pal, 
            bool namcoMix,
            int seperateTndMode, 
            int expansions, 
            int numNamcoChannels, 
            [MarshalAs(UnmanagedType.FunctionPtr)] DmcReadDelegate dmcCallback)
        {
            if ((expansions & APU_EXPANSION_MASK_FDS) != 0)
                ClearFdsFilter(apuIdx, sampleRate, bassCutoffHz, pal, seperateTndMode, expansions, dmcCallback);

            Init(apuIdx, sampleRate, bassCutoffHz, pal ? 1 : 0, seperateTndMode, expansions, dmcCallback);
            Reset(apuIdx);

            var apuSettings = expMixerSettings[NesApu.APU_EXPANSION_NONE];
            TrebleEq(apuIdx, NesApu.APU_EXPANSION_NONE, apuSettings.TrebleDb, apuSettings.TrebleRolloffHz, sampleRate);
            SetExpansionVolume(apuIdx, NesApu.APU_EXPANSION_NONE, Utils.DbToAmplitude(apuSettings.VolumeDb + globalVolumeDb));

            var um6561 = um6561Apus[apuIdx];
            if (um6561 != null)
            {
                um6561.SetTreble(apuSettings.TrebleDb, apuSettings.TrebleRolloffHz);
                um6561.SetVolume(Utils.DbToAmplitude(apuSettings.VolumeDb + globalVolumeDb));
                SetExpansionVolume(apuIdx, NesApu.APU_EXPANSION_NONE, 0.0);
            }

            if (expansions != APU_EXPANSION_MASK_NONE)
            {
                for (int expansion = APU_EXPANSION_FIRST; expansion <= APU_EXPANSION_LAST; expansion++)
                {
                    if ((expansions & ExpansionToMask(expansion)) != 0)
                    {
                        var expSettings = expMixerSettings[expansion];
                        TrebleEq(apuIdx, expansion, expSettings.TrebleDb, expSettings.TrebleRolloffHz, sampleRate);
                        var volume = Utils.DbToAmplitude(expSettings.VolumeDb + globalVolumeDb);

                        // FamicloneStudio : NesSndEmu rounds the volume of FDS, VRC7 and 5B to 2, 3 or 4 times a small number, so their sliders moved in
                        // steps of up to 3.5 dB. After a much smaller volume, it keeps 4 more bits. At 0 dB, it stays like it always was.
                        if (expSettings.VolumeDb != 0.0f)
                            SetExpansionVolume(apuIdx, expansion, volume / 16);
                        SetExpansionVolume(apuIdx, expansion, volume);

                        // Set the FDS bass filter separately.
                        if (expansion == ExpansionType.Fds)
                            BassFilter(apuIdx, expansion, expMixerSettings[expansion].BassCutoffHz);
                    }
                }

                if ((expansions & ExpansionToMask(APU_EXPANSION_NAMCO)) != 0)
                {
                    SetN163Mix(apuIdx, namcoMix ? 1 : 0);
                }

                var vt02 = vt02Apus[apuIdx];
                if (vt02 != null && expMixerSettings.Length > APU_EXPANSION_VT02)
                {
                    var vt02Settings = expMixerSettings[APU_EXPANSION_VT02];
                    vt02.SetTreble(vt02Settings.TrebleDb, vt02Settings.TrebleRolloffHz);
                    vt02.SetVolume(Utils.DbToAmplitude(vt02Settings.VolumeDb + globalVolumeDb));
                }

                // The MMC5 PCM uses the MMC5 settings, like the MMC5 squares.
                for (int exp = 1; exp < NumExpansions; exp++)
                    SetManagedMixer(chipApus[apuIdx][exp], expMixerSettings, exp, globalVolumeDb);
            }

            WriteRegister(apuIdx, APU_SND_CHN,    0x0f); // enable channels, stop DMC
            WriteRegister(apuIdx, APU_TRI_LINEAR, 0x80); // disable triangle length counter
            WriteRegister(apuIdx, APU_NOISE_HI,   0x00); // load noise length
            WriteRegister(apuIdx, APU_PL1_VOL,    0x30); // volumes to 0
            WriteRegister(apuIdx, APU_PL2_VOL,    0x30);
            WriteRegister(apuIdx, APU_NOISE_VOL,  0x30);
            WriteRegister(apuIdx, APU_PL1_SWEEP,  0x08); // no sweep
            WriteRegister(apuIdx, APU_PL2_SWEEP,  0x08);

            if (expansions != APU_EXPANSION_MASK_NONE)
            {
                for (int expansion = APU_EXPANSION_FIRST; expansion <= APU_EXPANSION_LAST; expansion++)
                {
                    if ((expansions & ExpansionToMask(expansion)) != 0)
                    {
                        switch (expansion)
                        {
                            case APU_EXPANSION_VRC6:
                                WriteRegister(apuIdx, VRC6_CTRL, 0x00);  // No halt, no octave change
                                break;
                            case APU_EXPANSION_FDS:
                                break;
                            case APU_EXPANSION_MMC5:
                                WriteRegister(apuIdx, MMC5_PL1_VOL, 0x10);
                                WriteRegister(apuIdx, MMC5_PL2_VOL, 0x10);
                                WriteRegister(apuIdx, MMC5_SND_CHN, 0x03); // Enable both square channels.
                                break;
                            case APU_EXPANSION_VRC7:
                                WriteRegister(apuIdx, VRC7_SILENCE, 0x00); // Enable VRC7 audio.
                                break;
                            case APU_EXPANSION_NAMCO:
                                // This is mainly because the instrument player might not update all the channels all the time.
                                WriteRegister(apuIdx, N163_ADDR, N163_REG_VOLUME);
                                WriteRegister(apuIdx, N163_DATA, (numNamcoChannels - 1) << 4);
                                break;
                            case APU_EXPANSION_SUNSOFT:
                                WriteRegister(apuIdx, S5B_ADDR, S5B_REG_MIXER_SETTING);
                                WriteRegister(apuIdx, S5B_DATA, 0x38); // No noise, just 3 tones for now.
                                if ((expansions & APU_EXPANSION_MASK_NAMCO) != 0) // See comment in "ChannelStateS5B.cs".
                                    WriteRegister(apuIdx, S5B_ADDR, S5B_REG_IO_A);
                                break;
                            case APU_EXPANSION_EPSM:
                                WriteRegister(apuIdx, EPSM_ADDR0, EPSM_REG_MIXER_SETTING); SkipCycles(apuIdx, EpsmCycleAddrSkip);
                                WriteRegister(apuIdx, EPSM_DATA0, 0x38); SkipCycles(apuIdx, EpsmCycleDataSkip); // No noise, just 3 tones for now.
                                WriteRegister(apuIdx, EPSM_ADDR0, 0x29); SkipCycles(apuIdx, EpsmCycleAddrSkip);
                                WriteRegister(apuIdx, EPSM_DATA0, 0x80); SkipCycles(apuIdx, EpsmCycleDataSkip);
                                WriteRegister(apuIdx, EPSM_ADDR0, 0x27); SkipCycles(apuIdx, EpsmCycleAddrSkip);
                                WriteRegister(apuIdx, EPSM_DATA0, 0x00); SkipCycles(apuIdx, EpsmCycleDataSkip);
                                WriteRegister(apuIdx, EPSM_ADDR0, 0x11); SkipCycles(apuIdx, EpsmCycleAddrSkip);
                                WriteRegister(apuIdx, EPSM_DATA0, 0x37); SkipCycles(apuIdx, EpsmCycleDataSkip);
                                break;
                        }
                    }
                }

                if ((expansions & APU_EXPANSION_MASK_MMC5) != 0)
                {
                    // Write mode, no IRQ. Takes no CPU time, to not change the timing of the songs that don't use this channel.
                    GetMmc5PcmApu(apuIdx)?.WriteRegister(SkipCyclesNative(apuIdx, 0), MMC5_PCM_MODE, 0x00);
                }

                if ((expansions & APU_EXPANSION_MASK_VT02) != 0)
                {
                    // $4030 = $08 turns on the XOP2 output (off at power-on) and leaves the DMA to the
                    // 2A03 DPCM channel. The XOP2 8-bit PCM is streamed to $4031, it doesn't need the DMA.
                    WriteRegister(apuIdx, VT02_DA_CTRL,    0x08);
                    WriteRegister(apuIdx, VT02_PCM_DATA,   Vt02Apu.PcmRestValue); // DA at rest, no pop
                    WriteRegister(apuIdx, VT02_SND_CHN,    0x0f); // enable XOP2 channels
                    WriteRegister(apuIdx, VT02_TRI_LINEAR, 0x80); // same as 2A03 below
                    WriteRegister(apuIdx, VT02_NOISE_HI,   0x00);
                    WriteRegister(apuIdx, VT02_PL1_VOL,    0x30);
                    WriteRegister(apuIdx, VT02_PL2_VOL,    0x30);
                    WriteRegister(apuIdx, VT02_NOISE_VOL,  0x30);
                    WriteRegister(apuIdx, VT02_PL1_SWEEP,  0x08);
                    WriteRegister(apuIdx, VT02_PL2_SWEEP,  0x08);
                }
            }
        }
    }
}
