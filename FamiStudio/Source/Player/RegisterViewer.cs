using System;
using System.Diagnostics;

namespace FamiStudio
{
    public class RegisterViewer
    {
        protected LocalizedString HzLabel;
        protected LocalizedString PitchLabel;
        protected LocalizedString VolumeLabel;
        protected LocalizedString DutyLabel;
        protected LocalizedString WaveOverlap;
        protected LocalizedString WaveWrongPlaying;

        // These are really UI specific things... Should be somewhere else.
        protected static readonly string IconSquare    = "ChannelSquare";
        protected static readonly string IconTriangle  = "ChannelTriangle";
        protected static readonly string IconNoise     = "ChannelNoise";
        protected static readonly string IconDPCM      = "ChannelDPCM";
        protected static readonly string IconSaw       = "ChannelSaw";
        protected static readonly string IconFM        = "ChannelFM";
        protected static readonly string IconWaveTable = "ChannelWaveTable";
        protected static readonly string IconRhythm    = "ChannelRythm";

        protected int expansion;

        public string[] InterpreterLabels { get; internal set; }
        public string[] InterpreterIcons { get; internal set; }
        public RegisterViewerRow[] RegisterRows { get; internal set; }
        public RegisterViewerRow[][] InterpeterRows { get; internal set; }
        public int Expansion => expansion;
        public virtual int GetNumInterpreterRows(Project p) => InterpeterRows.Length;
        public virtual RegisterViewerRow[] GetRegisterRows(Project p) => RegisterRows;

        public delegate object GetRegisterValueDelegate();
        public delegate void DrawRegisterDelegate(CommandList c, Fonts res, Rectangle rect, bool video);

        protected static readonly string[] NoteNamesPadded =
        {
            "C-",
            "C#",
            "D-",
            "D#",
            "E-",
            "F-",
            "F#",
            "G-",
            "G#",
            "A-",
            "A#",
            "B-"
        };

        public RegisterViewer(int exp)
        {
            expansion = exp;
        }

        protected double NoteFromFreq(double f)
        {
            return 12.0 * Math.Log(f / NesApu.FreqC0, 2.0);
        }

        protected string GetNoteString(int value)
        {
            int octave = value / 12;
            int note = value % 12;

            return $"{NoteNamesPadded[note]}{octave}";
        }

        protected string GetPitchString(int period, double frequency)
        {
            if (period == 0 || frequency < NesApu.FreqRegMin)
            {
                return $"---+{Math.Abs(0):00} ({0,7:0.00}{HzLabel})";
            }
            else
            {
                var noteFloat = NoteFromFreq(frequency);
                Debug.Assert(noteFloat >= -0.5);

                var note = (int)Math.Round(noteFloat);
                var cents = (int)Math.Round((noteFloat - note) * 100.0);

                return $"{GetNoteString(note),-3}{(cents < 0 ? "-" : "+")}{Math.Abs(cents):00} ({frequency,7:0.00}{HzLabel.ToString()})";
            }
        }

        public static RegisterViewer CreateForExpansion(int exp, NesApu.NesRegisterValues r)
        {
            switch (exp)
            {
                case ExpansionType.None: return new ApuRegisterViewer(r);
                case ExpansionType.Vrc6: return new Vrc6RegisterViewer(r);
                case ExpansionType.Vrc7: return new Vrc7RegisterViewer(r);
                case ExpansionType.Fds:  return new FdsRegisterViewer(r);
                case ExpansionType.Mmc5: return new Mmc5RegisterViewer(r);
                case ExpansionType.N163: return new N163RegisterViewer(r);
                case ExpansionType.S5B:  return new S5BRegisterViewer(r);
                case ExpansionType.EPSM: return new EpsmRegisterViewer(r);
                case ExpansionType.VT02: return new Vt02RegisterViewer(r);
                case ExpansionType.Upd7756: return new Upd7756RegisterViewer(r);
                case ExpansionType.Msm6585: return new Msm6585RegisterViewer(r);
                case ExpansionType.Ym2413: return new Ym2413RegisterViewer(r);
                case ExpansionType.Vt369: return new Vt369RegisterViewer(r);
                case ExpansionType.Vt32: return new Vt32RegisterViewer(r);
                case ExpansionType.M50805: return new M50805RegisterViewer(r);
                case ExpansionType.Adpcm3Bit: return new Adpcm3BitRegisterViewer(r);
                case ExpansionType.Wr550400: return new Wr550400RegisterViewer(r);
                case ExpansionType.Cf4Dac: return new Cf4DacRegisterViewer(r);
                case ExpansionType.Tms5220: return new Tms5220RegisterViewer(r);
                case ExpansionType.Tsp50C04: return new Tsp50C04RegisterViewer(r);
                case ExpansionType.Asder: return new AsderRegisterViewer(r);
                case ExpansionType.DripGame: return new DripGameRegisterViewer(r);
                case ExpansionType.Mxm1: return new Mxm1RegisterViewer(r);
                case ExpansionType.Um5100: return new Um5100RegisterViewer(r);
                case ExpansionType.PolyDpcm: return new PolyDpcmRegisterViewer(r);
            }

            Debug.Assert(false);
            return null;
        }
    }

    public class ApuRegisterViewer : RegisterViewer
    {
        LocalizedString ModeLabel;
        LocalizedString FrequencyLabel;
        LocalizedString LoopLabel;
        LocalizedString LoopOption;
        LocalizedString OnceOption;
        LocalizedString SizeLabel;
        LocalizedString BytesLeftLabel;
        LocalizedString DACLabel;

        ApuRegisterInterpreter i;

        public ApuRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.None)
        {
            InterpreterLabels = new string[5];
            for (int j = 0; j < 5; j++){
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Square1+j];
            };
            InterpreterIcons = new string[]{ IconSquare, IconSquare, IconTriangle, IconNoise, IconDPCM };
            Localization.Localize(this);
            i = new ApuRegisterInterpreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$4000", 0x4000, 0x4003),
                new RegisterViewerRow("$4004", 0x4004, 0x4007),
                new RegisterViewerRow("$4008", 0x4008, 0x400b),
                new RegisterViewerRow("$400C", 0x400c, 0x400f),
                new RegisterViewerRow("$4010", 0x4010, 0x4013)
            };
            InterpeterRows = new RegisterViewerRow[5][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(PitchLabel,     () => GetPitchString(i.GetSquarePeriod(0), i.GetSquareFrequency(0)), true),
                new RegisterViewerRow(VolumeLabel,    () => i.GetSquareVolume(0).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,      () => i.GetSquareDuty(0), true)
            };                                        
            InterpeterRows[1] = new[]                    
            {                                         
                new RegisterViewerRow(PitchLabel,     () => GetPitchString(i.GetSquarePeriod(1), i.GetSquareFrequency(1)), true),
                new RegisterViewerRow(VolumeLabel,    () => i.GetSquareVolume(1).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,      () => i.GetSquareDuty(1), true)
            };                                        
            InterpeterRows[2] = new[]                    
            {                                         
                new RegisterViewerRow(PitchLabel,     () => GetPitchString(i.TrianglePeriod, i.TriangleFrequency), true),
            };                                        
            InterpeterRows[3] = new[]                    
            {                                         
                new RegisterViewerRow(PitchLabel,     () => i.NoisePeriod.ToString("X"), true),
                new RegisterViewerRow(VolumeLabel,    () => i.NoiseVolume.ToString("00"), true),
                new RegisterViewerRow(ModeLabel,      () => i.NoiseMode, true)
            };
            InterpeterRows[4] = new[]
            {
                new RegisterViewerRow(FrequencyLabel, () => DPCMSampleRate.GetString(false, r.Pal, true, true, i.DpcmFrequency), true),
                new RegisterViewerRow(LoopLabel,      () => i.DpcmLoop ? LoopOption : OnceOption, false),
                new RegisterViewerRow(SizeLabel,      () => i.DpcmSize, true),
                new RegisterViewerRow(BytesLeftLabel, () => i.DpcmBytesLeft, true),
                new RegisterViewerRow(DACLabel,       () => i.DpcmDac, true)
            };
        }
    }

    // FamiStudio: Dream Update : VT02 XOP2, same layout as the 2A03 at $4020, plus the 8-bit DA.
    public class Vt02RegisterViewer : RegisterViewer
    {
        LocalizedString ModeLabel;
        LocalizedString DACLabel;
        LocalizedString OutputLabel;
        LocalizedString OnOption;
        LocalizedString OffOption;
        LocalizedString DmaLabel;
        LocalizedString DmaPcmOption;
        LocalizedString DmaDpcmOption;

        ApuRegisterInterpreter i;

        public Vt02RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.VT02)
        {
            InterpreterLabels = new string[5];
            for (int j = 0; j < 5; j++){
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Vt02Square1+j];
            };
            InterpreterIcons = new string[]{ IconSquare, IconSquare, IconTriangle, IconNoise, IconDPCM };
            Localization.Localize(this);
            i = new ApuRegisterInterpreter(r, true);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$4020", 0x4020, 0x4023),
                new RegisterViewerRow("$4024", 0x4024, 0x4027),
                new RegisterViewerRow("$4028", 0x4028, 0x402b),
                new RegisterViewerRow("$402C", 0x402c, 0x402f),
                new RegisterViewerRow("$4030", 0x4030, 0x4031),
                new RegisterViewerRow("$4035", 0x4035, 0x4035)
            };
            InterpeterRows = new RegisterViewerRow[5][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(0), i.GetSquareFrequency(0)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(0).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(0), true)
            };
            InterpeterRows[1] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(1), i.GetSquareFrequency(1)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(1).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(1), true)
            };
            InterpeterRows[2] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.TrianglePeriod, i.TriangleFrequency), true),
            };
            InterpeterRows[3] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => i.NoisePeriod.ToString("X"), true),
                new RegisterViewerRow(VolumeLabel, () => i.NoiseVolume.ToString("00"), true),
                new RegisterViewerRow(ModeLabel,   () => i.NoiseMode, true)
            };
            InterpeterRows[4] = new[]
            {
                new RegisterViewerRow(DACLabel,    () => i.Vt02PcmDac, true),
                new RegisterViewerRow(OutputLabel, () => i.Vt02DaEnabled ? OnOption : OffOption, false),
                new RegisterViewerRow(DmaLabel,    () => i.Vt02DmaPcm ? DmaPcmOption : DmaDpcmOption, false)
            };
        }
    }

    public class Vrc6RegisterViewer : RegisterViewer
    {
        Vrc6RegisterInterpreter i;

        public Vrc6RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Vrc6)
        {
            InterpreterLabels = new string[3];
            for (int j = 0; j < 3; j++){
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Vrc6Square1+j];
            };
            InterpreterIcons = new string[]{ IconSquare, IconSquare, IconSaw };
            Localization.Localize(this);
            i = new Vrc6RegisterInterpreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$9000", 0x9000, 0x9002),
                new RegisterViewerRow("$A000", 0xA000, 0xA002),
                new RegisterViewerRow("$B000", 0xB000, 0xB002)
            };
            InterpeterRows = new RegisterViewerRow[3][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(0), i.GetSquareFrequency(0)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(0).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(0), true)
            };
            InterpeterRows[1] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(1), i.GetSquareFrequency(1)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(1).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(1), true)
            };
            InterpeterRows[2] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.SawPeriod, i.SawFrequency), true),
                new RegisterViewerRow(VolumeLabel, () => i.SawVolume.ToString("00"), true),
            };
        }
    }

    public class Vrc7RegisterViewer : RegisterViewer
    {
        LocalizedString PatchLabel;
        Vrc7RegisterIntepreter i;

        public Vrc7RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Vrc7)
        {
            InterpreterLabels = new string[6];
            InterpreterIcons = new string[6];
            Localization.Localize(this);
            i = new Vrc7RegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$10", 0x9030, 0x10, 0x16),
                new RegisterViewerRow("$20", 0x9030, 0x20, 0x26),
                new RegisterViewerRow("$30", 0x9030, 0x30, 0x36)
            };
            InterpeterRows = new RegisterViewerRow[6][];
            for (int j = 0; j < 6; j++)
            {
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Vrc7Fm1+j];
                InterpreterIcons[j] = IconFM;
                var c = j; // Important, need to make a copy for the lambda.
                InterpeterRows[c] = new[]
                {
                    new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetPeriod(c), i.GetFrequency(c)), true),
                    new RegisterViewerRow(VolumeLabel, () => i.GetVolume(c).ToString("00"), true),
                    new RegisterViewerRow(PatchLabel,  () => i.GetPatch(c), true),
                };
            }
        }
    }

    public class FdsRegisterViewer : RegisterViewer
    {
        LocalizedString ModSpeedLabel;
        LocalizedString ModDepthLabel;
        LocalizedString WaveLabel;
        LocalizedString ModLabel;
        FdsRegisterIntepreter i;

        public FdsRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Fds)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.FdsWave] };
            InterpreterIcons = new string[] { IconWaveTable };
            Localization.Localize(this);
            i = new FdsRegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$4080", 0x4080, 0x4083),
                new RegisterViewerRow("$4084", 0x4084, 0x4087),
                new RegisterViewerRow("$4088", 0x4088, 0x408b),
                new RegisterViewerRow(WaveLabel, DrawWaveTable, 32),
                new RegisterViewerRow(ModLabel,  DrawModTable, 32)
            };
            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(PitchLabel,    () => GetPitchString(i.WavePeriod, i.WaveFrequency), true), 
                new RegisterViewerRow(VolumeLabel,   () => i.Volume.ToString("00"), true),
                new RegisterViewerRow(ModSpeedLabel, () => $"{i.ModSpeed,-4} ({i.ModFrequency,7:0.00}{HzLabel.ToString()}, {GetPitchString(i.ModSpeed, i.ModFrequency)[..6]})", true),
                new RegisterViewerRow(ModDepthLabel, () => i.ModDepth.ToString("00"), true)
            };
        }

        void DrawInternal(CommandList c, Fonts res, Rectangle rect, byte[] vals, int maxVal, bool signed, bool video)
        {
            var sx = rect.Width  / 64;
            var sy = rect.Height / (float)maxVal;
            var h = rect.Height;

            for (int x = 0; x < 64; x++)
            {
                var y = vals[x] * sy;
                var color = i.Registers.InstrumentColors[ChannelType.FdsWave];

                if (color.A == 0)
                    color = Theme.LightGreyColor2;

                if (signed)
                    c.FillRectangle(x * sx, h - y, (x + 1) * sx, h / 2, color);
                else
                    c.FillRectangle(x * sx, h - y, (x + 1) * sx, h, color);
            }

            if (!video)
            {
                c.FillRectangle(64 * sx, 0, 64 * sx, rect.Height, Theme.DarkGreyColor3); 
                c.DrawLine(64 * sx, 0, 64 * sx, rect.Height, Theme.BlackColor);
            }
        }

        void DrawWaveTable(CommandList c, Fonts res, Rectangle rect, bool video)
        {
            DrawInternal(c, res, rect, i.GetWaveTable(), 63, false, video);
        }

        void DrawModTable(CommandList c, Fonts res, Rectangle rect, bool video)
        {
            DrawInternal(c, res, rect, i.GetModTable(), 7, false, video);
        }
    }

    public class Mmc5RegisterViewer : RegisterViewer
    {
        LocalizedString DACLabel;
        LocalizedString ModeLabel;
        LocalizedString WriteModeOption;
        LocalizedString ReadModeOption;
        LocalizedString StreamLabel;
        LocalizedString PlayingOption;
        LocalizedString StoppedOption;

        Mmc5RegisterIntepreter i;

        public Mmc5RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Mmc5)
        {
            InterpreterLabels = new string[] 
            { 
                ChannelType.LocalizedNames[ChannelType.Mmc5Square1],
                ChannelType.LocalizedNames[ChannelType.Mmc5Square2],
                ChannelType.LocalizedNames[ChannelType.Mmc5Dpcm]
            };
            InterpreterIcons = new string[] { IconSquare, IconSquare, IconDPCM };
            Localization.Localize(this);
            i = new Mmc5RegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$5000", 0x5000, 0x5003),
                new RegisterViewerRow("$5004", 0x5004, 0x5007),
                new RegisterViewerRow("$5010", 0x5010, 0x5011),
            };
            InterpeterRows = new RegisterViewerRow[3][];
            InterpeterRows[2] = new[]
            {
                new RegisterViewerRow(DACLabel,    () => r.Mmc5PcmState[1].ToString("000"), true),
                new RegisterViewerRow(ModeLabel,   () => (r.Mmc5PcmState[0] & 1) != 0 ? ReadModeOption : WriteModeOption, false),
                new RegisterViewerRow(StreamLabel, () => r.Mmc5PcmState[2] != 0 ? PlayingOption : StoppedOption, false)
            };
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(0), i.GetSquareFrequency(0)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(0).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(0), true)
            };
            InterpeterRows[1] = new[]
            {
                new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetSquarePeriod(1), i.GetSquareFrequency(1)), true),
                new RegisterViewerRow(VolumeLabel, () => i.GetSquareVolume(1).ToString("00"), true),
                new RegisterViewerRow(DutyLabel,   () => i.GetSquareDuty(1), true)
            };

        }
    }

    // FamiStudio: Dream Update : NEC uPD7756C (Jaleco).
    public class Upd7756RegisterViewer : RegisterViewer
    {
        LocalizedString SampleLabel;
        LocalizedString BusyLabel;
        LocalizedString RomLabel;
        LocalizedString ChipLabel;
        LocalizedString RateLabel;
        LocalizedString StepLabel;
        LocalizedString DACLabel;
        LocalizedString BusyOption;
        LocalizedString IdleOption;

        // The uPD7755C and the uPD7756C are the same chip, with 96 or 256 Kbit of mask ROM. This is
        // the smallest one that can hold all the samples of the project.
        public static string GetChipString(int romSize)
        {
            var small = romSize <= Upd7756Apu.RomSize7755;
            var max   = small ? Upd7756Apu.RomSize7755 : Upd7756Apu.RomSize;
            return $"{(small ? "µPD7755C" : "µPD7756C")} {romSize / 1024.0:0.0} / {max / 1024} KB{(romSize > max ? " !" : "")}";
        }

        public Upd7756RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Upd7756)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Upd7756Adpcm] };
            InterpreterIcons = new string[] { "InstrumentUPD7756" };
            Localization.Localize(this);
            RegisterRows = new[]
            {
                new RegisterViewerRow(SampleLabel, () => $"${r.Upd7756State[1]:X2}", true),
                new RegisterViewerRow(BusyLabel,   () => r.Upd7756State[0] != 0 ? BusyOption : IdleOption, false),
                new RegisterViewerRow(RomLabel,    () => $"${r.Upd7756State[6]:X4} / {r.Upd7756State[7]} B", true),
                new RegisterViewerRow(ChipLabel,   () => GetChipString(r.Upd7756State[8]), true),
            };
            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(RateLabel, () => r.Upd7756State[2] > 0 ? $"{r.Upd7756State[3]} {HzLabel} (/{r.Upd7756State[2]})" : "-", true),
                new RegisterViewerRow(StepLabel, () => r.Upd7756State[4].ToString("00"), true),
                new RegisterViewerRow(DACLabel,  () => r.Upd7756State[5].ToString("+000;-000"), true)
            };
        }
    }

    // FamiStudio: Dream Update : OKI MSM6585 (Rinco Talkman).
    public class Msm6585RegisterViewer : RegisterViewer
    {
        LocalizedString RateLabel;
        LocalizedString FifoLabel;
        LocalizedString StepLabel;
        LocalizedString DACLabel;

        public Msm6585RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Msm6585)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Msm6585Adpcm] };
            InterpreterIcons = new string[] { "InstrumentMSM6585" };
            Localization.Localize(this);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$5000", NesApu.MSM6585_DATA, NesApu.MSM6585_RATE),
                new RegisterViewerRow(FifoLabel, () => $"{r.Msm6585State[4]} / {Msm6585Apu.FifoSize}", true),
            };
            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(RateLabel, () => $"{r.Msm6585State[1]} {HzLabel}", true),
                new RegisterViewerRow(StepLabel, () => r.Msm6585State[3].ToString("00"), true),
                new RegisterViewerRow(DACLabel,  () => r.Msm6585State[2].ToString("+0000;-0000"), true)
            };
        }
    }

    // FamiStudio: Dream Update : Yamaha YM2413.
    public class Ym2413RegisterViewer : RegisterViewer
    {
        LocalizedString PatchLabel;
        LocalizedString RhythmLabel;
        LocalizedString OnOption;
        LocalizedString OffOption;
        LocalizedString KeyLabel;

        private static readonly int[] KeyBits = { 0x10, 0x08, 0x04, 0x02, 0x01 };
        private static readonly int[] VolumeRegs = { 0x36, 0x37, 0x38, 0x38, 0x37 };
        private static readonly int[] VolumeShifts = { 0, 0, 4, 0, 4 };

        public Ym2413RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Ym2413)
        {
            var count = Ym2413Apu.NumFmChannels + Ym2413Apu.NumDrumChannels;
            InterpreterLabels = new string[count];
            InterpreterIcons = new string[count];
            Localization.Localize(this);

            var regs = r.Ym2413Regs;
            RegisterRows = new[]
            {
                new RegisterViewerRow("$00", NesApu.YM2413_REG_WRITE, 0x00, 0x07),
                new RegisterViewerRow("$0E", NesApu.YM2413_REG_WRITE, 0x0e, 0x0f),
                new RegisterViewerRow("$10", NesApu.YM2413_REG_WRITE, 0x10, 0x17),
                new RegisterViewerRow("$18", NesApu.YM2413_REG_WRITE, 0x18, 0x18),
                new RegisterViewerRow("$20", NesApu.YM2413_REG_WRITE, 0x20, 0x27),
                new RegisterViewerRow("$28", NesApu.YM2413_REG_WRITE, 0x28, 0x28),
                new RegisterViewerRow("$30", NesApu.YM2413_REG_WRITE, 0x30, 0x37),
                new RegisterViewerRow("$38", NesApu.YM2413_REG_WRITE, 0x38, 0x38),
                new RegisterViewerRow(RhythmLabel, () => IsRhythmMode(regs) ? OnOption : OffOption, false)
            };

            InterpeterRows = new RegisterViewerRow[count][];
            for (int j = 0; j < count; j++)
            {
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Ym2413Fm1 + j];

                if (j < Ym2413Apu.NumFmChannels)
                {
                    var c = j; // Important, need to make a copy for the lambda.
                    InterpreterIcons[j] = IconFM;
                    InterpeterRows[j] = new[]
                    {
                        // FM 7, 8 and 9 make the drums in rhythm mode, their registers have another meaning.
                        new RegisterViewerRow(PitchLabel,  () => IsDrum(regs, c) ? "-" : GetPitchString(GetPeriod(regs, c), GetFrequency(regs, c)), true),
                        new RegisterViewerRow(VolumeLabel, () => IsDrum(regs, c) ? "-" : (15 - (regs[0x30 + c] & 15)).ToString("00"), true),
                        new RegisterViewerRow(PatchLabel,  () => IsDrum(regs, c) ? "-" : Ym2413InstrumentPatch.Names[regs[0x30 + c] >> 4], true),
                    };
                }
                else
                {
                    var d = j - Ym2413Apu.NumFmChannels;
                    InterpreterIcons[j] = IconRhythm;
                    InterpeterRows[j] = new[]
                    {
                        new RegisterViewerRow(KeyLabel,    () => IsRhythmMode(regs) && (regs[0x0e] & KeyBits[d]) != 0 ? OnOption : OffOption, false),
                        new RegisterViewerRow(VolumeLabel, () => !IsRhythmMode(regs) ? "-" : (15 - ((regs[VolumeRegs[d]] >> VolumeShifts[d]) & 15)).ToString("00"), true),
                    };
                }
            }
        }

        private static bool IsRhythmMode(byte[] regs) => (regs[0x0e] & 0x20) != 0;
        private static bool IsDrum(byte[] regs, int c) => c >= 6 && IsRhythmMode(regs);

        private static int GetPeriod(byte[] regs, int c)
        {
            return ((regs[0x20 + c] & 1) << 8) | regs[0x10 + c];
        }

        private static double GetFrequency(byte[] regs, int c)
        {
            return (double)Opll.ClockRate / Opll.ClockDivider * GetPeriod(regs, c) / (1 << (19 - ((regs[0x20 + c] >> 1) & 7)));
        }
    }

    // FamiStudio: Dream Update : V.R. Technology VT369 ADPCM.
    public class Vt369RegisterViewer : RegisterViewer
    {
        LocalizedString DACLabel;
        LocalizedString RateLabel;
        LocalizedString StateLabel;
        LocalizedString HeaderLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public Vt369RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Vt369)
        {
            InterpreterLabels = new string[Vt369Apu.NumVoices];
            InterpreterIcons = new string[Vt369Apu.NumVoices];
            Localization.Localize(this);

            var state = r.Vt369State;
            RegisterRows = new[]
            {
                new RegisterViewerRow(DACLabel,  () => state[0].ToString("+00000;-00000"), true),
                new RegisterViewerRow(RateLabel, () => $"{state[1]} {HzLabel}", true)
            };

            InterpeterRows = new RegisterViewerRow[Vt369Apu.NumVoices][];
            for (int j = 0; j < Vt369Apu.NumVoices; j++)
            {
                var o = 2 + j * 4;
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Vt369Adpcm1 + j];
                InterpreterIcons[j] = "InstrumentVT369";
                InterpeterRows[j] = new[]
                {
                    new RegisterViewerRow(StateLabel,  () => state[o] != 0 ? PlayingOption : IdleOption, false),
                    new RegisterViewerRow(VolumeLabel, () => state[o + 1].ToString("000"), true),
                    new RegisterViewerRow(HeaderLabel, () => state[o + 3] >= 0 ? $"${state[o + 3]:X2}" : "-", true),
                    new RegisterViewerRow(OutputLabel, () => state[o + 2].ToString("+000;-000"), true)
                };
            }
        }
    }

    // FamiStudio: Dream Update : V.R. Technology VT32 ADPCM / PCM.
    public class Vt32RegisterViewer : RegisterViewer
    {
        LocalizedString DmcRateLabel;
        LocalizedString PeriodLabel;
        LocalizedString RateLabel;
        LocalizedString StateLabel;
        LocalizedString CyclesLabel;
        LocalizedString AddressLabel;
        LocalizedString StepLabel;
        LocalizedString OutputLabel;
        LocalizedString IdleOption;

        private static string FormatDmcRate(int cycles)
        {
            for (int i = 0; i < 16; i++)
            {
                if (NesApu.DmcPeriods[0, i] == cycles - 1)
                    return $"${i:X2} ({cycles - 1})";
            }

            return "-";
        }

        public Vt32RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Vt32)
        {
            InterpreterLabels = new string[Vt32Apu.NumVoices];
            InterpreterIcons = new string[Vt32Apu.NumVoices];
            Localization.Localize(this);

            var state = r.Vt32State;
            RegisterRows = new[]
            {
                new RegisterViewerRow(DmcRateLabel, () => FormatDmcRate(state[5]), true),
                new RegisterViewerRow(PeriodLabel,  () => { var p = state[Vt32Apu.NumStateValues + 5] - 1; return $"${p:X2} ({p})"; }, true)
            };

            InterpeterRows = new RegisterViewerRow[Vt32Apu.NumVoices][];
            for (int j = 0; j < Vt32Apu.NumVoices; j++)
            {
                var o = j * Vt32Apu.NumStateValues;
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Vt32Sample1 + j];
                InterpreterIcons[j] = "InstrumentVT32";
                InterpeterRows[j] = new[]
                {
                    new RegisterViewerRow(StateLabel,   () => state[o] == 0 ? IdleOption : state[o + 1] != 0 ? "PCM" : "ADPCM", false),
                    new RegisterViewerRow(CyclesLabel,  () => state[o + 5].ToString(), true),
                    new RegisterViewerRow(RateLabel,    () => $"{state[o + 6]} {HzLabel}", true),
                    new RegisterViewerRow(AddressLabel, () => $"${state[o + 2]:X5}", true),
                    new RegisterViewerRow(StepLabel,    () => state[o + 1] != 0 ? "-" : state[o + 4].ToString("00"), true),
                    new RegisterViewerRow(OutputLabel,  () => state[o + 3].ToString("+0000;-0000"), true)
                };
            }
        }
    }

    // FamiStudio: Dream Update : Mitsubishi M50805 speech synthesizer (Bandai).
    public class M50805RegisterViewer : RegisterViewer
    {
        LocalizedString StateLabel;
        LocalizedString FrameLabel;
        LocalizedString RomLabel;
        LocalizedString EnergyLabel;
        LocalizedString FilterLabel;
        LocalizedString OutputLabel;
        LocalizedString VoiceOption;
        LocalizedString NoiseOption;
        LocalizedString IdleOption;

        public M50805RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.M50805)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.M50805Speech] };
            InterpreterIcons = new string[] { "InstrumentM50805" };
            Localization.Localize(this);

            var state = r.M50805State;
            RegisterRows = new[]
            {
                new RegisterViewerRow(FrameLabel, () => $"{state[1]:00} / {state[2]:00}", true),
                new RegisterViewerRow(RomLabel,   () => $"{state[4]} / {M50805Synth.RomBits} bits{(state[4] > M50805Synth.RomBits ? " !" : "")}", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel,  () => state[0] == 0 ? IdleOption : state[6] != 0 ? VoiceOption : NoiseOption, false),
                new RegisterViewerRow(PitchLabel,  () => state[0] != 0 && state[6] != 0 ? GetPitchString(state[8] + 1, M50805Synth.SampleRateHz / (state[8] + 1.0)) : "-", true),
                new RegisterViewerRow(EnergyLabel, () => state[7].ToString("000"), true),
                new RegisterViewerRow(FilterLabel + " 1-4", () => GetK(state, 0), true),
                new RegisterViewerRow(FilterLabel + " 5-8", () => GetK(state, 4), true),
                new RegisterViewerRow(OutputLabel, () => state[5].ToString("+00;-00"), true)
            };
        }

        private static string GetK(int[] state, int idx)
        {
            var o = 9 + idx;
            return $"{state[o]:+000;-000} {state[o + 1]:+000;-000} {state[o + 2]:+000;-000} {state[o + 3]:+000;-000}";
        }
    }

    // FamiStudio: Dream Update : 3-bit ADPCM (Taikee TK-8007).
    public class Adpcm3BitRegisterViewer : RegisterViewer
    {
        LocalizedString PeriodLabel;
        LocalizedString BufferLabel;
        LocalizedString RateLabel;
        LocalizedString StateLabel;
        LocalizedString StepLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public Adpcm3BitRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Adpcm3Bit)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Adpcm3BitSample] };
            InterpreterIcons = new string[] { "InstrumentADPCM3" };
            Localization.Localize(this);

            var state = r.Adpcm3BitState;
            RegisterRows = new[]
            {
                new RegisterViewerRow(PeriodLabel, () => $"{state[1]} (${state[1]:X4})", true),
                new RegisterViewerRow(BufferLabel, () => $"{state[3]:00} / {Adpcm3BitApu.BufferFrames}", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel,  () => state[0] != 0 ? PlayingOption : IdleOption, false),
                new RegisterViewerRow(RateLabel,   () => $"{state[2]} {HzLabel}", true),
                new RegisterViewerRow(StepLabel,   () => state[4].ToString("00"), true),
                new RegisterViewerRow(OutputLabel, () => state[5].ToString("+000;-000"), true)
            };
        }
    }

    // FamiStudio: Dream Update : WR550400 / WR550402.
    public class Wr550400RegisterViewer : RegisterViewer
    {
        LocalizedString ClockLabel;
        LocalizedString AddressLabel;
        LocalizedString RateLabel;
        LocalizedString StateLabel;
        LocalizedString StepLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public Wr550400RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Wr550400)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Wr550400Adpcm] };
            InterpreterIcons = new string[] { "InstrumentWR550400" };
            Localization.Localize(this);

            var state = r.Wr550400State;
            RegisterRows = new[]
            {
                new RegisterViewerRow(ClockLabel,   () => $"{state[1]} {HzLabel}", true),
                new RegisterViewerRow(AddressLabel, () => $"${state[3]:X5}", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel,  () => state[0] != 0 ? PlayingOption : IdleOption, false),
                new RegisterViewerRow(RateLabel,   () => $"{state[2]} {HzLabel}", true),
                new RegisterViewerRow(StepLabel,   () => state[4].ToString("00"), true),
                new RegisterViewerRow(OutputLabel, () => state[5].ToString("0000"), true)
            };
        }
    }

    // FamiStudio: Dream Update : 4-bit DAC (City Fighter IV).
    public class Cf4DacRegisterViewer : RegisterViewer
    {
        LocalizedString RateLabel;
        LocalizedString StateLabel;
        LocalizedString LevelLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public Cf4DacRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Cf4Dac)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Cf4DacSample] };
            InterpreterIcons = new string[] { "InstrumentCF4DAC" };
            Localization.Localize(this);

            var state = r.Cf4DacState;
            RegisterRows = new[]
            {
                new RegisterViewerRow("$980C", () => $"${state[2]:X2}", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel, () => state[0] != 0 ? PlayingOption : IdleOption, false),
                new RegisterViewerRow(RateLabel,  () => $"{state[1]} {HzLabel}", true),
                new RegisterViewerRow(LevelLabel, () => $"{state[2]:00} / 15 ({state[3] / 10.0:00.0}%)", true)
            };
        }
    }

    // FamiStudio: Dream Update : the speech synthesizers of Texas Instruments.
    public abstract class TiSpeechRegisterViewer : RegisterViewer
    {
        protected LocalizedString StateLabel;
        protected LocalizedString FrameLabel;
        protected LocalizedString SizeLabel;
        protected LocalizedString EnergyLabel;
        protected LocalizedString FilterLabel;
        protected LocalizedString OutputLabel;
        protected LocalizedString VoiceOption;
        protected LocalizedString NoiseOption;
        protected LocalizedString IdleOption;

        // "pitchRate" / the pitch in the state = frequency of the voice.
        protected TiSpeechRegisterViewer(int expansion, int channelType, string icon, int[] state, double pitchRate) : base(expansion)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[channelType] };
            InterpreterIcons = new string[] { icon };
            Localization.Localize(this);

            RegisterRows = new[]
            {
                new RegisterViewerRow(FrameLabel, () => state[1].ToString("000"), true),
                new RegisterViewerRow(SizeLabel,  () => $"{state[2]} bytes", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel,  () => state[0] == 0 ? IdleOption : state[4] != 0 ? VoiceOption : NoiseOption, false),
                new RegisterViewerRow(PitchLabel,  () => state[0] != 0 && state[4] != 0 && state[6] > 0 ? GetPitchString(state[6], pitchRate / state[6]) : "-", true),
                new RegisterViewerRow(EnergyLabel, () => state[5].ToString("000"), true),
                new RegisterViewerRow(FilterLabel + " 1-3",  () => GetK(state, 0), true),
                new RegisterViewerRow(FilterLabel + " 4-6",  () => GetK(state, 3), true),
                new RegisterViewerRow(FilterLabel + " 7-9",  () => GetK(state, 6), true),
                new RegisterViewerRow(FilterLabel + " 10",   () => state[16].ToString("+000;-000"), true),
                new RegisterViewerRow(OutputLabel, () => state[3].ToString("+000;-000"), true)
            };
        }

        private static string GetK(int[] state, int idx)
        {
            var o = 7 + idx;
            return $"{state[o]:+000;-000} {state[o + 1]:+000;-000} {state[o + 2]:+000;-000}";
        }
    }

    // LPC-PE.
    public class Tms5220RegisterViewer : TiSpeechRegisterViewer
    {
        public Tms5220RegisterViewer(NesApu.NesRegisterValues r) :
            base(ExpansionType.Tms5220, ChannelType.Tms5220Speech, "InstrumentTMS5220", r.Tms5220State, Tms5220Synth.SampleRateHz)
        {
        }
    }

    // LPC-D6.
    public class Tsp50C04RegisterViewer : TiSpeechRegisterViewer
    {
        public Tsp50C04RegisterViewer(NesApu.NesRegisterValues r) :
            base(ExpansionType.Tsp50C04, ChannelType.Tsp50C04Speech, "InstrumentTSP50C04", r.Tsp50C04State, Tsp50C04Synth.SampleRateHz * (double)Tsp50C04Synth.PitchScale)
        {
        }
    }

    // FamiStudio: Dream Update : speech chip of the Asder PC-95.
    public class AsderRegisterViewer : RegisterViewer
    {
        LocalizedString StateLabel;
        LocalizedString FrameLabel;
        LocalizedString SizeLabel;
        LocalizedString PeriodVolumeLabel;
        LocalizedString PulseVolumeLabel;
        LocalizedString MouthLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public AsderRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Asder)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.AsderSpeech] };
            InterpreterIcons = new string[] { "InstrumentASDER" };
            Localization.Localize(this);

            var state = r.AsderState;
            RegisterRows = new[]
            {
                new RegisterViewerRow(FrameLabel, () => $"{state[1]:000} / {state[2]:000}", true),
                new RegisterViewerRow(SizeLabel,  () => $"{state[7]} bytes", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel, () => state[0] == 0 ? IdleOption : PlayingOption, false),
                new RegisterViewerRow(PitchLabel, () => state[0] != 0 && state[4] > 0 ? GetPitchString(state[4] / 3, AsderSynth.SampleRateHz * 3.0 / state[4]) : "-", true),
                new RegisterViewerRow(PeriodVolumeLabel, () => state[5].ToString("00"), true),
                new RegisterViewerRow(PulseVolumeLabel,  () => state[6].ToString("00"), true),
                new RegisterViewerRow(MouthLabel + " 1-3",  () => GetMouth(state, 0), true),
                new RegisterViewerRow(MouthLabel + " 4-6",  () => GetMouth(state, 3), true),
                new RegisterViewerRow(MouthLabel + " 7-9",  () => GetMouth(state, 6), true),
                new RegisterViewerRow(MouthLabel + " 10",   () => state[17].ToString("0000"), true),
                new RegisterViewerRow(OutputLabel, () => state[3].ToString("+000;-000"), true)
            };
        }

        private static string GetMouth(int[] state, int idx)
        {
            var o = 8 + idx;
            return $"{state[o]:0000} {state[o + 1]:0000} {state[o + 2]:0000}";
        }
    }

    // FamiStudio: Dream Update : UMC UM5100 (bootleg of Moero!! Pro Yakyuu).
    public class Um5100RegisterViewer : RegisterViewer
    {
        LocalizedString StateLabel;
        LocalizedString RateLabel;
        LocalizedString PositionLabel;
        LocalizedString StepLabel;
        LocalizedString BitLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;
        LocalizedString UpOption;
        LocalizedString DownOption;

        public Um5100RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Um5100)
        {
            InterpreterLabels = new string[] { ChannelType.LocalizedNames[ChannelType.Um5100Sample] };
            InterpreterIcons = new string[] { "InstrumentUM5100" };
            Localization.Localize(this);

            var state = r.Um5100State;
            RegisterRows = new[]
            {
                new RegisterViewerRow(PositionLabel, () => $"${state[2]:X4}", true),
            };

            InterpeterRows = new RegisterViewerRow[1][];
            InterpeterRows[0] = new[]
            {
                new RegisterViewerRow(StateLabel, () => state[0] != 0 ? PlayingOption : IdleOption, false),
                new RegisterViewerRow(RateLabel,  () => $"{state[1]} {HzLabel}", true),
                new RegisterViewerRow(BitLabel,   () => state[0] == 0 ? "-" : state[4] != 0 ? UpOption : DownOption, false),
                new RegisterViewerRow(StepLabel,  () => $"{state[3] / 10.0:00.0}%", true)
            };
        }
    }

    // FamiStudio: Dream Update : DRIPGAME mapper.
    public class DripGameRegisterViewer : RegisterViewer
    {
        LocalizedString StateLabel;
        LocalizedString RateLabel;
        LocalizedString BufferLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public DripGameRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.DripGame)
        {
            InterpreterLabels = new string[DripGameApu.NumVoices];
            InterpreterIcons = new string[DripGameApu.NumVoices];
            Localization.Localize(this);

            var state = r.DripGameState;
            RegisterRows = new RegisterViewerRow[DripGameApu.NumVoices];
            InterpeterRows = new RegisterViewerRow[DripGameApu.NumVoices][];

            for (int j = 0; j < DripGameApu.NumVoices; j++)
            {
                var o = j * DripGameApu.NumStateValues;

                RegisterRows[j] = new RegisterViewerRow($"$800{j * 4 + 2:X}", () => $"${state[o + 1] & 0xff:X2} ${(state[o + 2] << 4) | (state[o + 1] >> 8):X2}", true);
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.DripGamePcm1 + j];
                InterpreterIcons[j] = "InstrumentDRIPGAME";
                InterpeterRows[j] = new[]
                {
                    new RegisterViewerRow(StateLabel,  () => state[o] == 0 ? IdleOption : PlayingOption, false),
                    new RegisterViewerRow(RateLabel,   () => state[o + 5] > 0 ? $"{state[o + 5]} {HzLabel}" : "-", true),
                    new RegisterViewerRow(VolumeLabel, () => state[o + 2].ToString("00"), true),
                    new RegisterViewerRow(BufferLabel, () => $"{state[o + 4]:000} bytes", true),
                    new RegisterViewerRow(OutputLabel, () => state[o + 3].ToString("+000;-000"), true)
                };
            }
        }
    }

    // FamicloneStudio : MXM-1 (Former Dawn).
    public class Mxm1RegisterViewer : RegisterViewer
    {
        LocalizedString StateLabel;
        LocalizedString RateLabel;
        LocalizedString PositionLabel;
        LocalizedString OutputLabel;
        LocalizedString PlayingOption;
        LocalizedString IdleOption;

        public Mxm1RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.Mxm1)
        {
            InterpreterLabels = new string[Mxm1Chip.NumVoices];
            InterpreterIcons = new string[Mxm1Chip.NumVoices];
            Localization.Localize(this);

            var state = r.Mxm1State;
            RegisterRows = new RegisterViewerRow[Mxm1Chip.NumVoices];
            InterpeterRows = new RegisterViewerRow[Mxm1Chip.NumVoices][];

            for (int j = 0; j < Mxm1Chip.NumVoices; j++)
            {
                var o = j * Mxm1Apu.NumStateValues;

                RegisterRows[j] = new RegisterViewerRow($"$42{j:X}0", () => $"${state[o + 1] & 0xff:X2} ${state[o + 1] >> 8:X2} ${state[o + 2]:X2}", true);
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.Mxm1Pcm1 + j];
                InterpreterIcons[j] = "InstrumentMXM1";
                InterpeterRows[j] = new[]
                {
                    new RegisterViewerRow(StateLabel,    () => state[o] == 0 ? IdleOption : PlayingOption, false),
                    new RegisterViewerRow(RateLabel,     () => state[o + 6] > 0 ? $"{state[o + 6]} {HzLabel}" : "-", true),
                    new RegisterViewerRow(VolumeLabel,   () => state[o + 2].ToString("00"), true),
                    new RegisterViewerRow(PositionLabel, () => state[o] == 0 ? "-" : $"{state[o + 4]:00000} / {state[o + 5]:00000}", true),
                    new RegisterViewerRow(OutputLabel,   () => state[o + 3].ToString("+000;-000"), true)
                };
            }
        }
    }

    // FamicloneStudio : DPCM polyphony. There are no registers, these are the variables of the mixer.
    public class PolyDpcmRegisterViewer : RegisterViewer
    {
        LocalizedString WaveLabel;
        LocalizedString OutputLabel;
        LocalizedString DacLabel;
        LocalizedString SampleLabel;
        LocalizedString IdleOption;

        const int FirstWaveRow = 2;

        private readonly NesApu.NesRegisterValues registers;

        public override int GetNumInterpreterRows(Project p) => p.PolyDpcmVoices;
        public override RegisterViewerRow[] GetRegisterRows(Project p) => RegisterRows[..(FirstWaveRow + p.PolyDpcmVoices)];

        public PolyDpcmRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.PolyDpcm)
        {
            registers = r;
            InterpreterLabels = new string[PolyDpcmMixer.MaxVoices];
            InterpreterIcons = new string[PolyDpcmMixer.MaxVoices];
            Localization.Localize(this);

            var state = r.PolyDpcmState;
            var o = PolyDpcmMixer.MaxVoices * PolyDpcmStream.NumStateValues;

            RegisterRows = new RegisterViewerRow[FirstWaveRow + PolyDpcmMixer.MaxVoices];
            RegisterRows[0] = new RegisterViewerRow(DacLabel, () => $"{state[o]:000}", true);
            RegisterRows[1] = new RegisterViewerRow(SampleLabel, () => state[o + 1] != 0 ? $"{state[o + 2]:00000} / {state[o + 3]:00000}" : IdleOption, true);

            InterpeterRows = new RegisterViewerRow[PolyDpcmMixer.MaxVoices][];

            for (int j = 0; j < PolyDpcmMixer.MaxVoices; j++)
            {
                var voice = j; // Important, need to make a copy for the lambda.
                RegisterRows[FirstWaveRow + j] = new RegisterViewerRow($"{WaveLabel} {j + 1}", (c, res, rect, video) => DrawWave(c, rect, voice, video), 32);

                var v = j * PolyDpcmStream.NumStateValues;

                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.PolyDpcm1 + j];
                InterpreterIcons[j] = IconWaveTable;
                InterpeterRows[j] = new[]
                {
                    new RegisterViewerRow(PitchLabel,  () => GetPitchString(state[v], state[v] * PolyDpcmMixer.GetSampleRate(r.Pal) / 65536.0), true),
                    new RegisterViewerRow(VolumeLabel, () => state[v + 1].ToString("00"), true),
                    new RegisterViewerRow(OutputLabel, () => state[v + 2].ToString("+00;-00"), true)
                };
            }
        }

        private void DrawWave(CommandList c, Rectangle rect, int voice, bool video)
        {
            const int Length = PolyDpcmMixer.WaveLength;

            var sx = rect.Width / Length;
            var h = rect.Height;
            var color = registers.InstrumentColors[ChannelType.PolyDpcm1 + voice];

            if (color.A == 0)
                color = Theme.LightGreyColor2;

            for (int x = 0; x < Length; x++)
                c.FillRectangle(x * sx, h - registers.PolyDpcmWaves[voice * Length + x] * h / (float)PolyDpcmMixer.MaxValue, (x + 1) * sx, h, color);

            if (!video)
            {
                c.FillRectangle(Length * sx, 0, Length * sx, h, Theme.DarkGreyColor3);
                c.DrawLine(Length * sx, 0, Length * sx, h, Theme.BlackColor);
            }
        }
    }

    public class N163RegisterViewer : RegisterViewer
    {
        LocalizedString WavePosLabel;
        LocalizedString WaveSizeLabel;
        N163RegisterIntepreter i;

        public override int GetNumInterpreterRows(Project p) => p.ExpansionNumN163Channels;

        public N163RegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.N163)
        {
            InterpreterLabels = new string[8];
            InterpreterIcons = new string[8];
            Localization.Localize(this);
            i = new N163RegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$00", 0x4800, 0x00, 0x07 ),
                new RegisterViewerRow("$08", 0x4800, 0x08, 0x0f ),
                new RegisterViewerRow("$10", 0x4800, 0x10, 0x17 ),
                new RegisterViewerRow("$18", 0x4800, 0x18, 0x1f ),
                new RegisterViewerRow("$20", 0x4800, 0x20, 0x27 ),
                new RegisterViewerRow("$28", 0x4800, 0x28, 0x2f ),
                new RegisterViewerRow("$30", 0x4800, 0x30, 0x37 ),
                new RegisterViewerRow("$38", 0x4800, 0x38, 0x3f ),
                new RegisterViewerRow("$40", 0x4800, 0x40, 0x47 ),
                new RegisterViewerRow("$48", 0x4800, 0x48, 0x4f ),
                new RegisterViewerRow("$50", 0x4800, 0x50, 0x57 ),
                new RegisterViewerRow("$58", 0x4800, 0x58, 0x5f ),
                new RegisterViewerRow("$60", 0x4800, 0x60, 0x67 ),
                new RegisterViewerRow("$68", 0x4800, 0x68, 0x6f ),
                new RegisterViewerRow("$70", 0x4800, 0x70, 0x77 ),
                new RegisterViewerRow("$78", 0x4800, 0x78, 0x7f ),
                new RegisterViewerRow("RAM", DrawRamMap, 32),
            };
            InterpeterRows = new RegisterViewerRow[8][];
            for (int j = 0; j < 8; j++)
            {
                var c = j; // Important, need to make a copy for the lambda.
                InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.N163Wave1+j];
                InterpreterIcons[j] = IconWaveTable;
                InterpeterRows[c] = new[]
                {
                    new RegisterViewerRow(PitchLabel,    () => GetPitchString(i.GetPeriod(c), i.GetFrequency(c)), true),
                    new RegisterViewerRow(VolumeLabel,   () => i.GetVolume(c).ToString("00"), true),
                    new RegisterViewerRow(WavePosLabel,  () => i.GetWavePos(c).ToString()),
                    new RegisterViewerRow(WaveSizeLabel, () => i.GetWaveSize(c).ToString())
                };
            }
        }

        unsafe void DrawRamMap(CommandList c, Fonts res, Rectangle rect, bool video)
        {
            var ramSize   = 128 - i.NumActiveChannels * 8;
            var numValues = ramSize * 2;

            var sx = Math.Max(1, rect.Width  / numValues);
            var sy = rect.Height / 15.0f;
            var h  = rect.Height;
            var instColors = stackalloc Color[8];
            var instIds = stackalloc int[8];
            var textY = 0;
            var overlapTextShown = false;
            var wrongInstrumentTextShown = false;

            for (var x = 0; x < ramSize; x++)
            {
                var val = i.Registers.GetRegisterValue(ExpansionType.N163, NesApu.N163_DATA, x);
                var lo = ((val >> 0) & 0xf) * sy;
                var hi = ((val >> 4) & 0xf) * sy;

                // Look at the list of ranges and use the color of the channel that last wrote to that location.
                var mostRecentUpdate = -1;
                var mostRecentInstrumentId = 0;
                var wrongInstrument = false;

                var instCount = 0;
                instColors[0] = Theme.LightGreyColor2;

                // Find the instrument that last wrote to that RAM location.
                for (var j = 0; j < i.NumActiveChannels; j++)
                {
                    var range = i.Registers.N163InstrumentRanges[j];

                    if (x >= range.Pos && x < range.Pos + range.Size)
                    {
                        if (range.LastUpdate > mostRecentUpdate)
                        {
                            mostRecentInstrumentId = range.InstrumentId;
                            mostRecentUpdate = range.LastUpdate;
                        }
                    }
                }

                for (var j = 0; j < i.NumActiveChannels; j++)
                {
                    var range = i.Registers.N163InstrumentRanges[j];
                    var instrumentId = i.Registers.N163InstrumentRanges[j].InstrumentId;

                    if (range.AnyNotePlaying && x >= range.Pos && x < range.Pos + range.Size && instrumentId != 0)
                    {
                        // Dont show conflicts in video export.
                        if (!video)
                        {
                            var alreadySeenInstrument = false;
                            for (var k = 0; k < instCount; k++)
                            {
                                if (instIds[k] == instrumentId)
                                {
                                    alreadySeenInstrument = true;
                                    break;
                                }
                            }

                            if (!alreadySeenInstrument)
                            {
                                instIds[instCount] = instrumentId;
                                instColors[instCount] = i.Registers.InstrumentColors[ChannelType.N163Wave1 + j];
                                instCount++;

                                // Check if another instrument corrupted our RAM earlier in the song.
                                if (instrumentId != mostRecentInstrumentId)
                                    wrongInstrument = true;
                            }
                        }

                        if (range.AnyNotePlaying && range.LastUpdate == mostRecentUpdate && video)
                        {
                            instColors[0] = i.Registers.InstrumentColors[ChannelType.N163Wave1 + j];
                        }
                    }
                }

                // Blink all conflicting colors if there is a conflict.
                var colorIndex = video || instCount == 0 ? 0 : (int)(Platform.TimeSeconds() * 15) % instCount;
                var color = instColors[colorIndex];

                if (instCount > 1)
                {
                    if (!overlapTextShown)
                    {
                        c.DrawText(WaveOverlap, res.FontSmall, 0, textY, Theme.LightRedColor, TextFlags.TopLeft | TextFlags.DropShadow);
                        textY += res.FontSmall.LineHeight;
                        overlapTextShown = true;
                    }
                }
                else if (wrongInstrument)
                {
                    if (!wrongInstrumentTextShown)
                    {
                        c.DrawText(WaveWrongPlaying, res.FontSmall, 0, textY, Theme.LightRedColor, TextFlags.TopLeft | TextFlags.DropShadow);
                        textY += res.FontSmall.LineHeight;
                        wrongInstrumentTextShown = true;
                    }
                }

                c.FillRectangle((x * 2 + 0) * sx, h - lo, (x * 2 + 1) * sx, h, color);
                c.FillRectangle((x * 2 + 1) * sx, h - hi, (x * 2 + 2) * sx, h, color);
            }

            if (!video)
            {
                c.FillRectangle(numValues * sx, 0, 256 * sx, rect.Height, Theme.DarkGreyColor3); 
                c.DrawLine(256 * sx, 0, 256 * sx, rect.Height, Theme.BlackColor);
            }
        }
    }

    public class YMRegisterViewer : RegisterViewer
    {
        protected LocalizedString ToneLabel;
        protected LocalizedString ToneEnabledLabel;
        protected LocalizedString ToneDisabledLabel;
        protected LocalizedString NoiseLabel;
        protected LocalizedString NoiseEnabledLabel;
        protected LocalizedString NoiseDisabledLabel;
        protected LocalizedString EnvelopeLabel;
        protected LocalizedString EnvelopeEnabledLabel;
        protected LocalizedString EnvelopeDisabledLabel;
        protected LocalizedString EnvelopeShapeLabel;

        public YMRegisterViewer(int exp) : base (exp) 
        { 
        }

        
        protected void DrawEnvelopeInternal(CommandList c, Fonts res, Rectangle rect, int shape, bool video)
        {
            if ((shape & 0b1100) == 0b0000) shape = 0b1001;         // Shape: \___
            else if ((shape & 0b1100) == 0b0100) shape = 0b1111;    // Shape: /___

            var bmp = c.Graphics.GetTextureAtlasRef($"S5BEnvelope{shape:X1}");
            c.DrawTextureAtlas(bmp, 0, 0, 1, Theme.LightGreyColor1);

            if (!video)
            {
                c.FillRectangle(rect.Width, 0, rect.Width, rect.Height, Theme.DarkGreyColor3); 
                c.DrawLine(rect.Width, 0, rect.Width, rect.Height, Theme.BlackColor);
            }
        }
    }

    public class S5BRegisterViewer : YMRegisterViewer
    {
        S5BRegisterIntepreter i;

        public S5BRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.S5B)
        {
            InterpreterLabels = new string[]
            {
                ChannelType.LocalizedNames[ChannelType.S5BSquare1],
                ChannelType.LocalizedNames[ChannelType.S5BSquare2],
                ChannelType.LocalizedNames[ChannelType.S5BSquare3],
                null, null
            };
            InterpreterIcons = new string[]{ IconSquare, IconSquare, IconSquare, IconNoise, IconSaw }; //TODO: ACTUAL ENVELOPE ICON
            Localization.Localize(this); 
            InterpreterLabels[3] = NoiseLabel.ToString();
            InterpreterLabels[4] = EnvelopeLabel.ToString();
            i = new S5BRegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$00", 0xF000, 0x00, 0x01),
                new RegisterViewerRow("$02", 0xF000, 0x02, 0x03),
                new RegisterViewerRow("$04", 0xF000, 0x04, 0x05),
                new RegisterViewerRow("$06", 0xF000, 0x06, 0x07),
                new RegisterViewerRow("$08", 0xF000, 0x08, 0x0a),
                new RegisterViewerRow("$0B", 0xF000, 0x0B, 0x0D),
            };
            InterpeterRows = new RegisterViewerRow[5][];
            for (int j = 0; j < 3; j++)
            {
                var c = j; // Important, need to make a copy for the lambda.
                InterpeterRows[c] = new[]
                {
                    new RegisterViewerRow(ToneLabel, () => i.GetMixerSetting(c) ? ToneEnabledLabel : ToneDisabledLabel, true),
                    new RegisterViewerRow(NoiseLabel, () => i.GetMixerSetting(c+3) ? NoiseEnabledLabel : NoiseDisabledLabel, true),
                    new RegisterViewerRow(EnvelopeLabel, () => i.GetEnvelopeEnabled(c) ? EnvelopeEnabledLabel : EnvelopeDisabledLabel, true),
                    new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetPeriod(c), i.GetFrequency(c)), true),
                    new RegisterViewerRow(VolumeLabel, () => i.GetVolume(c).ToString("00"), true),
                };
            }
            InterpeterRows[3] = new[]
            {
                new RegisterViewerRow(PitchLabel, () => i.GetNoiseFrequency().ToString("00"), true)
            };
            InterpeterRows[4] = new[]
            {
                new RegisterViewerRow(PitchLabel, () => $"{i.GetEnvelopePeriod(),-5} ({i.GetEnvelopeFrequency(),7:0.00}{HzLabel}, {GetPitchString(i.GetEnvelopePeriod(), i.GetEnvelopeFrequency())[..6]})", true),
                new RegisterViewerRow(EnvelopeShapeLabel, DrawEnvelope, 16),
            };
        }

        void DrawEnvelope (CommandList c, Fonts res, Rectangle rect, bool video){
            DrawEnvelopeInternal(c, res, rect, i.GetEnvelopeShape(), video);
        }
    }

    public class EpsmRegisterViewer : YMRegisterViewer
    {
        LocalizedString StereoLabel;
        LocalizedString VolOP1Label;
        LocalizedString VolOP2Label;
        LocalizedString VolOP3Label;
        LocalizedString VolOP4Label;
        EpsmRegisterIntepreter i;

        public EpsmRegisterViewer(NesApu.NesRegisterValues r) : base(ExpansionType.EPSM)
        {
            InterpreterLabels = new string[17];
            InterpreterIcons = new string[17];
            Localization.Localize(this);
            i = new EpsmRegisterIntepreter(r);
            RegisterRows = new[]
            {
                new RegisterViewerRow("$00", 0x401d, 0x00, 0x01),
                new RegisterViewerRow("$02", 0x401d, 0x02, 0x03),
                new RegisterViewerRow("$04", 0x401d, 0x04, 0x05),
                new RegisterViewerRow("$06", 0x401d, 0x06, 0x07),
                new RegisterViewerRow("$08", 0x401d, 0x08, 0x0a),
                new RegisterViewerRow("$0B", 0x401d, 0x0B, 0x0D),
                new RegisterViewerRow("$10", 0x401d, 0x10, 0x12),
                new RegisterViewerRow("$18", 0x401d, 0x18, 0x1d),
                new RegisterViewerRow("$22", 0x401d, 0x22, 0x22),
                new RegisterViewerRow("$28", 0x401d, 0x28, 0x28),
                new RegisterViewerRow("$30 A0", 0x401d, 0x30, 0x37),
                new RegisterViewerRow("$38 A0", 0x401d, 0x38, 0x3f),
                new RegisterViewerRow("$40 A0", 0x401d, 0x40, 0x47),
                new RegisterViewerRow("$48 A0", 0x401d, 0x48, 0x4f),
                new RegisterViewerRow("$50 A0", 0x401d, 0x50, 0x57),
                new RegisterViewerRow("$58 A0", 0x401d, 0x58, 0x5f),
                new RegisterViewerRow("$60 A0", 0x401d, 0x60, 0x67),
                new RegisterViewerRow("$68 A0", 0x401d, 0x68, 0x6f),
                new RegisterViewerRow("$70 A0", 0x401d, 0x70, 0x77),
                new RegisterViewerRow("$78 A0", 0x401d, 0x78, 0x7f),
                new RegisterViewerRow("$80 A0", 0x401d, 0x80, 0x87),
                new RegisterViewerRow("$88 A0", 0x401d, 0x88, 0x8f),
                new RegisterViewerRow("$90 A0", 0x401d, 0x90, 0x97),
                new RegisterViewerRow("$98 A0", 0x401d, 0x98, 0x9f),
                new RegisterViewerRow("$A0 A0", 0x401d, 0xa0, 0xa7),
                new RegisterViewerRow("$B0 A0", 0x401d, 0xb0, 0xb7),
                new RegisterViewerRow("$30 A1", 0x401f, 0x30, 0x37),
                new RegisterViewerRow("$38 A1", 0x401f, 0x38, 0x3f),
                new RegisterViewerRow("$40 A1", 0x401f, 0x40, 0x47),
                new RegisterViewerRow("$48 A1", 0x401f, 0x48, 0x4f),
                new RegisterViewerRow("$50 A1", 0x401f, 0x50, 0x57),
                new RegisterViewerRow("$58 A1", 0x401f, 0x58, 0x5f),
                new RegisterViewerRow("$60 A1", 0x401f, 0x60, 0x67),
                new RegisterViewerRow("$68 A1", 0x401f, 0x68, 0x6f),
                new RegisterViewerRow("$70 A1", 0x401f, 0x70, 0x77),
                new RegisterViewerRow("$78 A1", 0x401f, 0x78, 0x7f),
                new RegisterViewerRow("$80 A1", 0x401f, 0x80, 0x87),
                new RegisterViewerRow("$88 A1", 0x401f, 0x88, 0x8f),
                new RegisterViewerRow("$90 A1", 0x401f, 0x90, 0x97),
                new RegisterViewerRow("$98 A1", 0x401f, 0x98, 0x9f),
                new RegisterViewerRow("$A0 A1", 0x401f, 0xa0, 0xa7),
                new RegisterViewerRow("$B0 A1", 0x401f, 0xb0, 0xb7),
            };
            InterpeterRows = new RegisterViewerRow[17][];
            for (int j = 0; j < 17; j++)
            {
                if (j < 3)
                {
                    var c = j; // Important, need to make a copy for the lambda.

                    InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.EPSMSquare1+j];
                    InterpreterIcons[j] = IconSquare;
                    InterpeterRows[c] = new[]
                    {
                        new RegisterViewerRow(ToneLabel, () => i.GetMixerSetting(c) ? ToneEnabledLabel : ToneDisabledLabel, true),
                        new RegisterViewerRow(NoiseLabel, () => i.GetMixerSetting(c+3) ? NoiseEnabledLabel : NoiseDisabledLabel, true),
                        new RegisterViewerRow(EnvelopeLabel, () => i.GetEnvelopeEnabled(c) ? EnvelopeEnabledLabel : EnvelopeDisabledLabel, true),
                        new RegisterViewerRow(PitchLabel, () => GetPitchString(i.GetPeriod(c), i.GetFrequency(c)), true),
                        new RegisterViewerRow(VolumeLabel, () => i.GetVolume(c).ToString("00"), true),
                    };
                }
                if (j >= 5 && j < 11)
                {
                    var c = j-2; // Important, need to make a copy for the lambda.

                    InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.EPSMSquare1+c];
                    InterpreterIcons[j] = IconFM;
                    InterpeterRows[j] = new[]
                    {
                        new RegisterViewerRow(PitchLabel,  () => GetPitchString(i.GetPeriod(c), i.GetFrequency(c)), true),
                        new RegisterViewerRow(StereoLabel, () => i.GetStereo(c), true),
                        new RegisterViewerRow(VolOP1Label, () => i.GetVolume(c,0).ToString("00"), true),
                        new RegisterViewerRow(VolOP2Label, () => i.GetVolume(c,2).ToString("00"), true),
                        new RegisterViewerRow(VolOP3Label, () => i.GetVolume(c,1).ToString("00"), true),
                        new RegisterViewerRow(VolOP4Label, () => i.GetVolume(c,3).ToString("00"), true),
                    };
                }
                if (j >= 11)
                {
                    var c = j-2; // Important, need to make a copy for the lambda.

                    InterpreterLabels[j] = ChannelType.LocalizedNames[ChannelType.EPSMSquare1+c];
                    InterpreterIcons[j] = IconRhythm;
                    InterpeterRows[j] = new[]
                    {
                        new RegisterViewerRow(StereoLabel, () => i.GetStereo(c), true),
                        new RegisterViewerRow(VolumeLabel, () => i.GetVolume(c).ToString("00"), true),
                    };
                }
            }
            InterpreterLabels[3] = NoiseLabel.ToString();
            InterpreterIcons[3] = IconNoise;
            InterpeterRows[3] = new[]
            {
                new RegisterViewerRow(PitchLabel, () => i.GetNoiseFrequency().ToString("00"), true)
            };
            InterpreterLabels[4] = EnvelopeLabel.ToString();
            InterpreterIcons[4] = IconSaw;  //TODO: ACTUAL ENVELOPE ICON
            InterpeterRows[4] = new[]
            {
                new RegisterViewerRow(PitchLabel, () => $"{i.GetEnvelopePeriod(),-5} ({i.GetEnvelopeFrequency(),7:0.00}{HzLabel}, {GetPitchString(i.GetEnvelopePeriod(), i.GetEnvelopeFrequency())[..6]})", true),
                new RegisterViewerRow(EnvelopeShapeLabel, DrawEnvelope, 16),
            };
        }

        void DrawEnvelope (CommandList c, Fonts res, Rectangle rect, bool video){
            DrawEnvelopeInternal(c, res, rect, i.GetEnvelopeShape(), video);
        }
    }

    public class RegisterViewerRow
    {
        public string Label;
        public int CustomHeight;
        public int AddStart;
        public int AddEnd;
        public int SubStart;
        public int SubEnd;
        public bool Monospace;
        public RegisterViewer.GetRegisterValueDelegate GetValue;
        public RegisterViewer.DrawRegisterDelegate CustomDraw;

        // Address range.
        public RegisterViewerRow(string label, int addStart, int addEnd)
        {
            Label = label;
            AddStart = addStart;
            AddEnd = addEnd;
        }

        // Address range (for internal registers)
        public RegisterViewerRow(string label,int address, int subStart, int subEnd)
        {
            Label = label;
            AddStart = address;
            AddEnd = address;
            SubStart = subStart;
            SubEnd = subEnd;
        }

        // Text label.
        public RegisterViewerRow(string label, RegisterViewer.GetRegisterValueDelegate value, bool mono = false)
        {
            Label = label;
            GetValue = value;
            Monospace = mono;
        }

        // Custom draw.
        public RegisterViewerRow(string label, RegisterViewer.DrawRegisterDelegate draw, int height)
        {
            Label = label;
            CustomHeight = height;
            CustomDraw = draw;
        }
    };
}
