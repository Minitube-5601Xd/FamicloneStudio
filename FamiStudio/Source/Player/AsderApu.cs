using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : the speech chip of the Asder / LittleCom PC-95, an English course for Korean children
    // (mapper 531). It's a black blob : its name and its maker are unknown.
    //
    // Everything here was measured in krzysiobal's capture of the pins of a real chip while it says "apple"
    // (https://forums.nesdev.org/viewtopic.php?t=18077). It's a CELP decoder, like the phones of the 90s :
    //
    // - Each frame is 240 samples and 15 words of 16 bits. The low 3 bits of a word are the register, always in the order
    //   0, 4, 2, then 6, 1, 5 for each of the 4 subframes.
    // - Registers 0, 4 and 2 : the shape of the mouth, 10 line spectral frequencies (34 bits). The tables are the ones of
    //   FS-1016, a public standard of the US government. They glide from frame to frame, 1/4 per subframe.
    // - Register 6 : period of the voice in 1/3 of a sample, 13 to 98 samples (subframes 1 and 3), or a step from the last
    //   one (subframes 2 and 4).
    // - Register 1 : the places of 2 pulses, among the 30 even or the 30 odd places of the subframe.
    // - Register 5 : the volume of the period, the volume of the pulses, and their 2 signs.
    // - The products are truncated, so the chip works with integers. The offset that this leaves is in the capture.
    // - The output is a pair of PWM pins, 5 times faster than the voice, with a FIR filter of 15 taps in between.
    //
    // Running alone from the bits, this is 23.5 dB from the real chip. Then it was checked with the whole ROM of the cartridge : its
    // 1074 words (27730 frames) are all in this format, without a single wrong frame, and 4 more words match a recording
    // of the console. The program of the game has a bug : it replaces the lowest bit of the places of the pulses of the subframe 2 with a
    // bit of the step of the period. So the ROM isn't exactly what the chip gets.
    //
    // Not known : the volumes 14 and 15 of the pulses (the ROM uses them 306 times of 110920, but not in the word of the
    // capture. AsderEncoder never does), and the loudness.
    //
    // The board, an option of the project : krzysiobal's schematic has a low-pass before the amplifier (10K and 1K to a capacitor of 100 nF, 1751
    // Hz), and another capacitor of 100 nF after it, that takes bass away. How much depends on the console. With 3 words of a recording of the
    // console ("board_filter2.py" in the tests), it is 1279 Hz, and the difference from them goes from 3.0 dB to 1.1 dB. The recording can't tell
    // the low-pass, it has nothing useful above 1800 Hz, so that one comes from the schematic only.
    // ------------------------------------------------------------------------------------
    public class AsderSynth : ISpeechSynth
    {
        public const int NumLsp          = 10;
        public const int NumSubframes    = 4;
        public const int SubframeSamples = 60;
        public const int FrameSamples    = NumSubframes * SubframeSamples;
        public const int WordsPerFrame   = 15;
        public const int BytesPerFrame   = 18; // In the ROM of the game. 140 bits are used.

        public const double PwmRateHz    = 24000000.0 / 684.6; // The capture is at 24 MHz.
        public const int    Oversampling = 5;
        public const double SampleRateHz = PwmRateHz / Oversampling;

        // The unit of the levels is one tick of the capture, a PWM period is 684.6.
        public const double MaxOutput    = 684.6;
        public const double PwmStep      = 0.891;
        public const double InternalStep = 0.28;

        public const int MinLag     = 39;  // In 1/3 of a sample.
        public const int MaxLag     = MinLag + 255;
        public const int LagStep    = 16;  // Subframes 2 and 4 : code - 16.
        public const int NumPairs   = 435; // 2 different places out of 30.
        public const int History    = 128; // Longest period + the interpolation.
        public const int MaxPulseVolumeMeasured = 13;

        public static readonly int[][] LspTable =
        {
            new[] {  100,  170,  225,  250,  280,  340,  420,  500 },
            new[] {  210,  235,  265,  295,  325,  360,  400,  440,  480,  520,  560,  610,  670,  740,  810,  880 },
            new[] {  420,  460,  500,  540,  585,  640,  705,  775,  850,  950, 1050, 1150, 1250, 1350, 1450, 1550 },
            new[] {  620,  660,  720,  795,  880,  970, 1080, 1170, 1270, 1370, 1470, 1570, 1670, 1770, 1870, 1970 },
            new[] { 1000, 1050, 1130, 1210, 1285, 1350, 1430, 1510, 1590, 1670, 1750, 1850, 1950, 2050, 2150, 2250 },
            new[] { 1470, 1570, 1690, 1830, 2000, 2200, 2400, 2600 },
            new[] { 1800, 1880, 1960, 2100, 2300, 2480, 2700, 2900 },
            new[] { 2225, 2400, 2525, 2650, 2800, 2950, 3150, 3350 },
            new[] { 2760, 2880, 3000, 3100, 3200, 3310, 3430, 3550 },
            new[] { 3190, 3270, 3350, 3420, 3490, 3590, 3710, 3830 }
        };

        public const double LspRate = 8000.0; // The tables are for a voice of 8000 Hz. The chip runs slower, and everything goes down with it.

        // What the chip has before the first frame.
        private static readonly double[] FirstLsp = { 240, 400, 720, 1040, 1520, 1840, 2320, 2640, 3120, 3520 };

        public const double PeriodVolumeStep = 0.0753; // Volume of the period : code * step.
        public static readonly double[] PulseVolumes = { 0.0, 0.28, 0.65, 3.47, 9.34, 17.1, 25.7, 36.9, 47.2, 60.4, 75.0, 90.8, 107.2, 139.9, 171.0, 212.0 };

        private const int TapsBefore = 4;
        private const int NumTaps    = 8;
        private static readonly double[][] FractionTaps = new double[3][];

        // From 5 PWM periods per sample. The sum is 5.
        private static readonly double[] OutputFilter = { -0.1024, -0.1427, -0.1305, 0.0219, 0.3429, 0.7601, 1.1195, 1.2623, 1.1195, 0.7601, 0.3429, 0.0219, -0.1305, -0.1427, -0.1024 };

        public class Subframe
        {
            public int Lag;        // In 1/3 of a sample.
            public int Pair;       // 0 to 434.
            public int Odd;        // 0 or 1.
            public int PeriodVolume;
            public int PulseVolume;
            public int Sign1 = 1;
            public int Sign2 = 1;
        }

        public class Frame
        {
            public int[]      Lsp = new int[NumLsp];
            public Subframe[] Subframes = { new Subframe(), new Subframe(), new Subframe(), new Subframe() };
        }

        private readonly ushort[] words;
        private readonly double[] excitation = new double[History + SubframeSamples];
        private readonly double[] memory = new double[NumLsp];
        private readonly double[] lpc = new double[NumLsp + 1];
        private readonly double[] samples = new double[FrameSamples];
        private readonly double[] lsp = new double[NumLsp];
        private readonly double[] filterMemory = new double[3];
        private int frameIdx;
        private int sampleIdx;
        private int phase;

        public int   FrameIndex => frameIdx;
        public int   NumFrames  => words.Length / WordsPerFrame;
        public bool  Done => frameIdx >= NumFrames;
        public Frame Current { get; private set; } = new Frame();
        public Subframe CurrentSubframe => Current.Subframes[Math.Min(sampleIdx / SubframeSamples, NumSubframes - 1)];

        static AsderSynth()
        {
            // Sinc with a Hann window, 4 samples on each side.
            for (int f = 0; f < 3; f++)
            {
                FractionTaps[f] = new double[NumTaps];
                for (int i = 0; i < NumTaps; i++)
                {
                    var t = i - TapsBefore + f / 3.0;
                    FractionTaps[f][i] = (t == 0.0 ? 1.0 : Math.Sin(Math.PI * t) / (Math.PI * t)) * (0.5 + 0.5 * Math.Cos(Math.PI * t / 4.0));
                }
            }
        }

        public AsderSynth(ushort[] words)
        {
            this.words = words;
            Restart();
        }

        public void Restart()
        {
            Array.Clear(excitation, 0, excitation.Length);
            Array.Clear(memory, 0, memory.Length);
            Array.Clear(filterMemory, 0, filterMemory.Length);
            Array.Copy(FirstLsp, lsp, NumLsp);
            frameIdx = 0;
            sampleIdx = 0;
            phase = 0;

            if (!Done)
                PlayFrame();
        }

        // ------------------------------------------------------------------------
        // The words.
        // ------------------------------------------------------------------------

        private static int ReverseBits(int value, int count)
        {
            var result = 0;
            for (int i = 0; i < count; i++)
                result |= ((value >> i) & 1) << (count - 1 - i);
            return result;
        }

        // The number of the pair of places, and back.
        public static void PairToPlaces(int pair, out int first, out int second)
        {
            first = 0;
            for (int left = 29; pair >= left; pair -= left, left--)
                first++;
            second = first + 1 + pair;
        }

        public static Frame ReadFrame(ushort[] words, int offset, int lastLag)
        {
            var frame = new Frame();

            var a = ReverseBits((words[offset + 0] >> 4) & 0x7ff, 11);
            var b = ReverseBits((words[offset + 1] >> 4) & 0x7ff, 11);
            var c = ReverseBits((words[offset + 2] >> 3) & 0xfff, 12);

            frame.Lsp[0] = a & 7;
            frame.Lsp[1] = (a >> 3) & 15;
            frame.Lsp[2] = (a >> 7) & 15;
            frame.Lsp[3] = b & 15;
            frame.Lsp[4] = (b >> 4) & 15;
            frame.Lsp[5] = (b >> 8) & 7;

            for (int i = 0; i < 4; i++)
                frame.Lsp[6 + i] = (c >> (i * 3)) & 7;

            for (int i = 0; i < NumSubframes; i++)
            {
                var sub    = frame.Subframes[i];
                var lag    = ReverseBits((words[offset + 3 + i * 3] >> 7) & 0xff,  8);
                var places = ReverseBits((words[offset + 4 + i * 3] >> 5) & 0x3ff, 10);
                var levels = ReverseBits((words[offset + 5 + i * 3] >> 5) & 0x3ff, 10);

                lastLag = Utils.Clamp((i & 1) == 0 ? MinLag + lag : lastLag + lag - LagStep, MinLag, MaxLag);

                sub.Lag          = lastLag;
                sub.Pair         = Math.Min(places & 0x1ff, NumPairs - 1);
                sub.Odd          = places >> 9;
                sub.PeriodVolume = levels & 15;
                sub.PulseVolume  = (levels >> 4) & 15;
                sub.Sign1        = (levels >> 9) != 0 ? 1 : -1;
                sub.Sign2        = ((levels >> 8) & 1) != 0 ? 1 : -1;
            }

            return frame;
        }

        public static void WriteFrame(Frame frame, ushort[] words, int offset)
        {
            var a = frame.Lsp[0] | (frame.Lsp[1] << 3) | (frame.Lsp[2] << 7);
            var b = frame.Lsp[3] | (frame.Lsp[4] << 4) | (frame.Lsp[5] << 8);
            var c = frame.Lsp[6] | (frame.Lsp[7] << 3) | (frame.Lsp[8] << 6) | (frame.Lsp[9] << 9);

            words[offset + 0] = (ushort)((ReverseBits(a, 11) << 4) | 0);
            words[offset + 1] = (ushort)((ReverseBits(b, 11) << 4) | 4);
            words[offset + 2] = (ushort)((ReverseBits(c, 12) << 3) | 2);

            for (int i = 0; i < NumSubframes; i++)
            {
                var sub    = frame.Subframes[i];
                var lag    = (i & 1) == 0 ? sub.Lag - MinLag : sub.Lag - frame.Subframes[i - 1].Lag + LagStep;
                var places = sub.Pair | (sub.Odd << 9);
                var levels = sub.PeriodVolume | (sub.PulseVolume << 4) | (sub.Sign2 > 0 ? 0x100 : 0) | (sub.Sign1 > 0 ? 0x200 : 0);

                words[offset + 3 + i * 3] = (ushort)((ReverseBits(lag,     8) << 7) | 6);
                words[offset + 4 + i * 3] = (ushort)((ReverseBits(places, 10) << 5) | 1);
                words[offset + 5 + i * 3] = (ushort)((ReverseBits(levels, 10) << 5) | 5);
            }
        }

        // ------------------------------------------------------------------------
        // The decoder. AsderEncoder uses the same functions, to hear what the chip will do.
        // ------------------------------------------------------------------------

        // Line spectral frequencies to the filter of the mouth.
        public static void LspToLpc(double[] f, double[] a)
        {
            Span<double> p = stackalloc double[13];
            Span<double> q = stackalloc double[13];
            p[0] = 1.0; p[1] =  1.0;
            q[0] = 1.0; q[1] = -1.0;

            for (int i = 0, n = 2; i < NumLsp; i += 2, n += 2)
            {
                MultiplyPolynomial(p, n, -2.0 * Math.Cos(2.0 * Math.PI * f[i + 0] / LspRate));
                MultiplyPolynomial(q, n, -2.0 * Math.Cos(2.0 * Math.PI * f[i + 1] / LspRate));
            }

            for (int i = 0; i <= NumLsp; i++)
                a[i] = (p[i] + q[i]) * 0.5;
        }

        // times 1 + c * z^-1 + z^-2.
        private static void MultiplyPolynomial(Span<double> p, int count, double c)
        {
            for (int i = count + 1; i >= 0; i--)
                p[i] = p[i] + (i >= 1 ? c * p[i - 1] : 0.0) + (i >= 2 ? p[i - 2] : 0.0);
        }

        private static double Round(double x) => Math.Ceiling(x - 1e-9); // The pins are upside down, for the chip this is truncating.

        // The voice that repeats itself. "e" has "History" samples of the past, then the subframe. Values in internal steps.
        public static void RepeatPeriod(double[] e, int lag, bool exact)
        {
            var whole = lag / 3;
            var taps  = FractionTaps[lag % 3];

            for (int i = History; i < History + SubframeSamples; i++)
            {
                var from = i - whole;

                if (taps[TapsBefore] == 1.0)
                {
                    e[i] = e[from];
                    continue;
                }

                var sum = 0.0;
                from -= TapsBefore;

                if (exact)
                {
                    for (int t = 0; t < NumTaps; t++)
                        sum += Round(e[from + t] * taps[t]);
                }
                else
                {
                    for (int t = 0; t < NumTaps; t++)
                        sum += e[from + t] * taps[t];
                }

                e[i] = sum;
            }
        }

        // Plays a subframe. "mem" has the last samples of the output, the newest first.
        public static void PlaySubframe(double[] e, double[] a, double[] mem, Subframe sub, double[] output, int offset)
        {
            RepeatPeriod(e, sub.Lag, true);
            PairToPlaces(sub.Pair, out var place1, out var place2);

            var whole        = sub.Lag / 3;
            var periodVolume = sub.PeriodVolume * PeriodVolumeStep;
            var pulseVolume  = PulseVolumes[sub.PulseVolume] / InternalStep;

            place1 = place1 * 2 + sub.Odd;
            place2 = place2 * 2 + sub.Odd;

            for (int i = 0; i < SubframeSamples; i++)
            {
                // The pulses also repeat with the period, at the same volume.
                var pulses = 0;
                if (i >= place1 && (i - place1) % whole == 0) pulses += sub.Sign1;
                if (i >= place2 && (i - place2) % whole == 0) pulses += sub.Sign2;

                e[History + i] = Round(Round(e[History + i] * periodVolume) + pulses * pulseVolume);
            }

            for (int i = 0; i < SubframeSamples; i++)
            {
                var x = e[History + i] * InternalStep;
                for (int j = 0; j < NumLsp; j++)
                    x -= a[j + 1] * mem[j];
                for (int j = NumLsp - 1; j > 0; j--)
                    mem[j] = mem[j - 1];
                mem[0] = x;
                output[offset + i] = x;
            }

            Array.Copy(e, SubframeSamples, e, 0, History);
        }

        private void PlayFrame()
        {
            Current = ReadFrame(words, frameIdx * WordsPerFrame, Current.Subframes[NumSubframes - 1].Lag);

            var mouth = new double[NumLsp];

            for (int i = 0; i < NumSubframes; i++)
            {
                var x = (i + 1) / (double)NumSubframes;
                for (int j = 0; j < NumLsp; j++)
                    mouth[j] = lsp[j] + (LspTable[j][Current.Lsp[j]] - lsp[j]) * x;

                LspToLpc(mouth, lpc);
                PlaySubframe(excitation, lpc, memory, Current.Subframes[i], samples, i * SubframeSamples);
            }

            Array.Copy(mouth, lsp, NumLsp);
        }

        // Next sample, before the filter of the output. For the tests.
        public double NextSample()
        {
            if (Done)
                return 0.0;

            var sample = samples[sampleIdx++];

            if (sampleIdx == FrameSamples)
            {
                sampleIdx = 0;
                frameIdx++;
                if (!Done)
                    PlayFrame();
            }

            return sample;
        }

        // Next period of the PWM. "PwmRateHz" of them per second.
        public double Clock()
        {
            if (phase == 0)
            {
                filterMemory[2] = filterMemory[1];
                filterMemory[1] = filterMemory[0];
                filterMemory[0] = NextSample();
            }

            var x = filterMemory[0] * OutputFilter[phase] + filterMemory[1] * OutputFilter[phase + Oversampling] + filterMemory[2] * OutputFilter[phase + Oversampling * 2];
            phase = (phase + 1) % Oversampling;

            return Utils.Clamp(Math.Round(x / PwmStep) * PwmStep, -MaxOutput, MaxOutput);
        }

        // Memory that the phrase needs in the cartridge.
        public static int GetRomSize(ushort[] words) => words.Length / WordsPerFrame * BytesPerFrame;
    }

    public class AsderApu : SpeechApu<AsderSynth>
    {
        // Playing, frame, number of frames, output, period in 1/3 of a sample, volume of the period, volume of the pulses, bytes, then the 10 frequencies.
        public const int NumStateValues = 8 + AsderSynth.NumLsp;

        // From the first command to the first sample, in the capture. The chip waits for a whole frame.
        public const double StartDelay = 0.0432;

        private const double OutputScale = DmcFullScaleLevel / (AsderSynth.MaxOutput * 2.0); // Same swing as the 2A03 DMC going from 0 to 127.

        // The board, see above.
        public const double BoardLowPassHz  = 1751.0;
        public const double BoardHighPassHz = 1279.0;
        public const double BoardGain       = (BoardLowPassHz + BoardHighPassHz) / BoardLowPassHz; // Same level as the bare chip in the middle, 1500 Hz.

        private readonly double lowPassAlpha;
        private readonly double highPassAlpha;

        private int    numBytes;
        private bool   boardEnabled;
        private double lowPassState;
        private double highPassState;

        public AsderApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz, AsderSynth.PwmRateHz)
        {
            lowPassAlpha  = 1.0 - Math.Exp(-2.0 * Math.PI * BoardLowPassHz  / sampleRate);
            highPassAlpha = 1.0 - Math.Exp(-2.0 * Math.PI * BoardHighPassHz / sampleRate);
        }

        // Set once, before anything plays.
        public void SetBoardEnabled(bool enable)
        {
            boardEnabled = enable;
        }

        protected override double Filter(double x)
        {
            if (!boardEnabled)
                return x;

            lowPassState  += (x - lowPassState) * lowPassAlpha;
            var bass = highPassState;
            highPassState += (lowPassState - highPassState) * highPassAlpha;
            return (lowPassState - (bass + highPassState) * 0.5) * BoardGain;
        }

        protected override void SettleFilter(double x)
        {
            lowPassState  = x;
            highPassState = x;
        }

        // Register viewer.
        public void GetState(int[] state)
        {
            var sub = synth?.CurrentSubframe;

            state[0] = synth != null ? 1 : 0;
            state[1] = synth != null ? synth.FrameIndex : 0;
            state[2] = synth != null ? synth.NumFrames : 0;
            state[3] = (int)Math.Round(output);
            state[4] = sub != null ? sub.Lag : 0;
            state[5] = sub != null ? sub.PeriodVolume : 0;
            state[6] = sub != null ? sub.PulseVolume : 0;
            state[7] = numBytes;

            for (int i = 0; i < AsderSynth.NumLsp; i++)
                state[8 + i] = synth != null ? (int)Math.Round(AsderSynth.LspTable[i][synth.Current.Lsp[i]] * AsderSynth.SampleRateHz / AsderSynth.LspRate) : 0;
        }

        protected override double Level => output * OutputScale;

        protected override void ResetChip()
        {
            base.ResetChip();
            numBytes = 0;
        }

        protected override AsderSynth CreateSynth(object phrase)
        {
            var words = (ushort[])phrase;
            if (words.Length < AsderSynth.WordsPerFrame)
                return null;

            numBytes = AsderSynth.GetRomSize(words);
            return new AsderSynth(words);
        }

        protected override void StartSample(int time, object phrase, int param)
        {
            base.StartSample(time, phrase, param);
            nextTick += StartDelay * cpuClockRate;
        }

        protected override double ClockSynth() => synth.Clock();
    }
}
