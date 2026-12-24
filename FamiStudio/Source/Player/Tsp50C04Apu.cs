using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : Texas Instruments TSP50C04 speech synthesizer, playing "LPC-D6".
    //
    // The Mandarin voice of the Subor V and of the Subor SB-97, a Famiclone with a keyboard and a disk drive (NES 2.0
    // mapper 518, $5300). The same chip also takes the frames of the TMS5220 (LPC-PE) for English, FamiStudio has them in
    // Tms5220Apu.cs. It's a small computer with a speech synthesizer inside, D6 is the format of the program that TI gave
    // with it. Its parent is the TMS5220, but with more values for everything, more samples per second and a rounder voice.
    //
    // Frame, first bit in the LSB of the first byte, each field starts with its high bit :
    //   energy (4 bits) : 0 is silence and 15 is the end, these frames have nothing else.
    //   repeat (1 bit)  : 1, the frame keeps the K of the previous one and ends after the pitch.
    //   pitch  (7 bits) : 0 is unvoiced, and only K1 to K4 follow.
    //   K1 to K10 (6, 6, 5, 5, 4, 4, 4, 3, 3 and 3 bits).
    //
    // The tables, the pulse and how the frames blend come from the manual of the chip, that has the whole program printed
    // (TI, "TSP50C0x/1x Family Speech Synthesizer Design Manual", SPSS011D, appendix B). What is different from the TMS5220 :
    //
    // - The pitch has fractions of a sample, and the pulse has 160 points, 16 per sample, so that the fraction can be heard.
    // - The frames don't blend at fixed times, but once per period of the voice, after its pulse.
    // - The DAC (pulse width, 480 steps each way) runs at twice the speed, and the values in between are the average.
    //
    // It was checked with the captures that krzysiobal made of a real SB-97 (forums.nesdev.org, topic 18248). It is saying a
    // digit. Out of the 1272 phrases in D6 of the ROM, the one that fits is the "2" of the list that goes from "0" to
    // "9". The widths of its pulses are the ones of this class, with a correlation of 0.99 in the logic analyzer and 0.94 to 0.99
    // in the oscilloscope. The speed comes from there too : 49.25 us between pulses, so 10150 samples per second. The manual says 10000.
    //
    // Not known : the noise of the chip (here, it's another random generator), how it rounds inside of the filter (here, it doesn't), and how
    // loud it is next to the APU. The manual also has two constants for a filter in the output. With them, the captures fit
    // worse (0.97 instead of 0.99), so they aren't here.
    // ------------------------------------------------------------------------------------
    public class Tsp50C04Synth : ISpeechSynth
    {
        public const int SampleRateHz = 10150;
        public const int NumK         = 10;
        public const int NumKUnvoiced = 4;
        public const int EnergyBits   = 4;
        public const int EnergyEnd    = 15;
        public const int PitchBits    = 7;
        public const int PitchScale   = 16;   // Units of the pitch per sample.
        public const int KScale       = 2048; // K = 1.0.
        public const int MaxDacStep   = 480;
        public const int OutputPerStep = 8;
        public const int MaxOutput    = MaxDacStep * OutputPerStep;

        // The timer of the chip goes down 256 times per frame, one every 47 instructions. There are 60 instructions per sample.
        private const int TimerTicks    = 256;
        private const int CyclesPerTick = 47;
        private const int CyclesPerSample = 60;
        public const double FrameSamples = TimerTicks * CyclesPerTick / (double)CyclesPerSample; // 200.53

        public static readonly int[] KBits = { 6, 6, 5, 5, 4, 4, 4, 3, 3, 3 };

        public static readonly int[] EnergyTable = { 0, 1, 2, 3, 4, 5, 7, 11, 17, 26, 41, 63, 85, 112, 127, 0 };

        public static readonly int[] PitchTable = // In 1/16 of a sample. The first one is for the unvoiced frames, it's only how often they blend.
        {
            192, 256, 260, 264, 272, 276, 280, 284, 292, 296, 300, 308, 312, 320, 324, 332,
            336, 344, 348, 356, 364, 368, 376, 384, 388, 396, 404, 412, 420, 428, 436, 444,
            452, 460, 468, 476, 484, 496, 504, 512, 524, 532, 540, 552, 560, 572, 584, 592,
            604, 616, 628, 640, 652, 664, 676, 688, 700, 712, 724, 740, 752, 768, 780, 796,
            808, 824, 840, 856, 872, 888, 904, 920, 936, 956, 972, 988, 1008, 1028, 1044, 1064,
            1084, 1104, 1124, 1144, 1168, 1188, 1212, 1232, 1256, 1280, 1300, 1324, 1352, 1376, 1400, 1428,
            1452, 1480, 1508, 1536, 1564, 1592, 1620, 1652, 1680, 1712, 1744, 1776, 1808, 1844, 1876, 1912,
            1948, 1984, 2020, 2056, 2092, 2132, 2172, 2212, 2252, 2296, 2336, 2380, 2424, 2468, 2512, 2560
        };

        public static readonly int[][] KTables =
        {
            new int[]
            {
                -2032, -2012, -1996, -1976, -1956, -1936, -1916, -1892, -1868, -1844, -1820, -1792, -1764, -1736, -1704, -1676,
                -1640, -1608, -1576, -1540, -1504, -1468, -1428, -1388, -1352, -1312, -1268, -1224, -1180, -1136, -1088, -1036,
                -988, -936, -884, -828, -772, -712, -648, -588, -524, -456, -388, -320, -252, -180, -100, -20,
                68, 156, 244, 344, 456, 568, 684, 808, 936, 1068, 1208, 1344, 1476, 1616, 1760, 1928
            },
            new int[]
            {
                -1888, -1664, -1476, -1316, -1208, -1112, -1024, -944, -868, -796, -724, -660, -596, -536, -480, -420,
                -364, -308, -256, -204, -152, -100, -48, 0, 52, 100, 148, 196, 244, 296, 344, 392,
                440, 488, 536, 588, 636, 684, 732, 780, 832, 880, 932, 976, 1024, 1072, 1120, 1168,
                1216, 1268, 1316, 1364, 1412, 1460, 1504, 1552, 1596, 1640, 1684, 1728, 1776, 1824, 1892, 1984
            },
            new int[]
            {
                -1872, -1632, -1504, -1392, -1296, -1200, -1104, -1024, -944, -864, -784, -704, -624, -544, -480, -400,
                -320, -240, -160, -80, 16, 112, 208, 320, 416, 544, 656, 800, 944, 1104, 1328, 1744
            },
            new int[]
            {
                -1728, -1280, -992, -848, -720, -624, -528, -432, -352, -272, -192, -112, -32, 48, 112, 192,
                272, 336, 416, 496, 576, 656, 736, 816, 896, 992, 1088, 1200, 1328, 1440, 1600, 1856
            },
            new int[]
            {
                -1488, -944, -704, -512, -352, -208, -64, 64, 192, 336, 480, 624, 784, 976, 1216, 1632
            },
            new int[]
            {
                -1376, -656, -400, -224, -64, 80, 208, 320, 448, 576, 720, 864, 1024, 1184, 1360, 1696
            },
            new int[]
            {
                -1488, -896, -656, -464, -304, -176, -48, 80, 208, 320, 464, 608, 784, 960, 1200, 1648
            },
            new int[]
            {
                -944, -448, -160, 80, 320, 624, 992, 1408
            },
            new int[]
            {
                -1136, -576, -320, -112, 64, 256, 496, 1104
            },
            new int[]
            {
                -976, -416, -208, -48, 96, 272, 480, 1072
            }
        };

        // The pulse of the voice, the second half is the same backwards.
        public static readonly int[] PulseTable = MirrorPulse(new int[]
        {
            162, 175, 186, 194, 199, 201, 202, 198, 194, 188, 181, 173, 165, 158, 154, 149,
            149, 152, 159, 168, 184, 202, 227, 254, 287, 321, 361, 401, 445, 488, 534, 576,
            620, 658, 697, 729, 760, 783, 805, 818, 831, 835, 839, 837, 837, 831, 829, 826,
            829, 833, 846, 863, 891, 928, 978, 1037, 1111, 1197, 1297, 1410, 1536, 1674, 1823, 1981,
            2148, 2321, 2497, 2676, 2854, 3029, 3199, 3360, 3511, 3648, 3771, 3876, 3962, 4028, 4073, 4095
        });

        private static int[] MirrorPulse(int[] half)
        {
            var pulse = new int[half.Length * 2];
            for (int i = 0; i < pulse.Length; i++)
                pulse[i] = half[Math.Min(i, pulse.Length - 1 - i)];
            return pulse;
        }

        public const int NoiseLevel   = 1408;
        public const int EnergyShift  = 7; // The input of the filter is pulse * energy / 128.

        private const int PeriodUnits = 32; // Units of the pitch counter per sample. 2 per point of the pulse.
        private const int BlendBelow  = 0x200;

        private class Frame
        {
            public bool  End;
            public bool  Silent;
            public bool  Unvoiced;
            public int   Energy;
            public int   Pitch = PitchTable[0];
            public int[] K = new int[NumK];
        }

        private readonly byte[] data;
        private int   bitPosition;
        private Frame current;
        private Frame next;
        private bool  keepValues; // The frame doesn't blend with the next one.
        private long  sampleIndex;
        private int   frameTicks;

        // What the chip is playing, between "current" and "next".
        private bool   unvoiced;
        private int    energy;
        private int    pitch;
        private int[]  k = new int[NumK];
        private int    pitchCounter;
        private bool   counterIsLow;
        private int    noise;
        private double[] delay = new double[NumK + 1];

        public bool  Done => current.End;
        public int   FrameIndex { get; private set; }
        public bool  Voiced => !unvoiced;
        public int   Energy => energy;
        public int   Pitch => pitch; // 1/16 of a sample.
        public int[] K => k;

        public Tsp50C04Synth(byte[] data)
        {
            this.data = data;
            Restart();
        }

        public void Restart()
        {
            bitPosition = 0;
            sampleIndex = 0;
            FrameIndex = 0;
            pitchCounter = 0;
            counterIsLow = true;
            noise = 0xace1;
            Array.Clear(delay, 0, delay.Length);
            current = ReadFrame(new Frame());
            next = current.End ? current : ReadFrame(current);
            StartFrame();
            Blend();
        }

        private int ReadBits(int count)
        {
            var value = 0;

            for (int i = 0; i < count; i++, bitPosition++)
                value = (value << 1) | ((bitPosition >> 3) < data.Length ? (data[bitPosition >> 3] >> (bitPosition & 7)) & 1 : 1); // Past the end, only 1s : energy 15.

            return value;
        }

        private Frame ReadFrame(Frame previous)
        {
            var frame = new Frame() { Pitch = previous.Pitch };
            var code = ReadBits(EnergyBits);

            frame.End = code == EnergyEnd;
            frame.Silent = code == 0 || frame.End;

            if (frame.Silent)
                return frame;

            var repeat = ReadBits(1) != 0;
            var pitchCode = ReadBits(PitchBits);

            frame.Energy = EnergyTable[code];
            frame.Pitch = PitchTable[pitchCode];
            frame.Unvoiced = pitchCode == 0;

            if (repeat)
            {
                frame.K = previous.K;
                return frame;
            }

            for (int i = 0; i < (frame.Unvoiced ? NumKUnvoiced : NumK); i++)
                frame.K[i] = KTables[i][ReadBits(KBits[i])];

            return frame;
        }

        // The values jump at the end of the frame when the voice changes too much.
        private void StartFrame()
        {
            keepValues = next.Silent || current.Unvoiced != next.Unvoiced;
            frameTicks = 0;
        }

        private void Blend()
        {
            var scale = keepValues ? 127 : (TimerTicks - 1 - frameTicks) >> 1; // 127 to 0 along the frame.

            unvoiced = current.Unvoiced;
            energy = Blend(current.Energy << 4, next.Energy << 4, scale);
            pitch  = Blend(current.Pitch, next.Pitch, scale);
            for (int i = 0; i < NumK; i++)
                k[i] = Blend(current.K[i], next.K[i], scale);
        }

        private static int Blend(int from, int to, int scale) => to + (((from - to) * scale) >> 7);

        // Next sample, not clamped (the DAC takes up to MaxOutput).
        public double Clock()
        {
            var ticks = sampleIndex++ * CyclesPerSample / CyclesPerTick;

            if (ticks / TimerTicks != FrameIndex)
            {
                FrameIndex++;
                current = next;
                if (current.End)
                    return 0.0;
                next = ReadFrame(current);
                StartFrame();
            }

            frameTicks = (int)(ticks % TimerTicks);

            // A new pulse each time that the counter runs out.
            pitchCounter -= PeriodUnits;
            var newPeriod = pitchCounter < 0;
            if (newPeriod)
                pitchCounter += pitch * 2;

            var excitation = 0;
            if (unvoiced)
            {
                noise = (noise >> 1) ^ (-(noise & 1) & 0xb400);
                excitation = (noise & 1) != 0 ? NoiseLevel : -NoiseLevel;
            }
            else if (pitchCounter < PulseTable.Length * 2)
            {
                excitation = PulseTable[Math.Max(pitchCounter, 0) >> 1];
            }

            // Lattice filter.
            var y = excitation * energy / (double)(16 << EnergyShift);
            for (int i = NumK - 1; i >= 0; i--)
            {
                var c = k[i] / (double)KScale;
                y -= c * delay[i];
                delay[i + 1] = delay[i] + c * y;
            }
            delay[0] = y;

            // Right after the pulse, or at the start of the period if it's a short one.
            var wasLow = counterIsLow;
            counterIsLow = pitchCounter < BlendBelow;
            if (counterIsLow && (!wasLow || newPeriod))
                Blend();

            return y;
        }
    }

    public class Tsp50C04Apu : SpeechApu<Tsp50C04Synth>
    {
        // Playing, frame, bytes of the phrase, output, voiced, then the energy, the pitch and K1 to K10.
        public const int NumStateValues = 7 + Tsp50C04Synth.NumK;

        private const double OutputScale = DmcFullScaleLevel / (2 * Tsp50C04Synth.MaxDacStep); // Same swing as the 2A03 DMC going from 0 to 127.

        private int    numBytes;
        private double sample;
        private double lastSample;
        private bool   half;

        public Tsp50C04Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz, Tsp50C04Synth.SampleRateHz * 2)
        {
        }

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = synth != null ? 1 : 0;
            state[1] = synth != null ? synth.FrameIndex : 0;
            state[2] = numBytes;
            state[3] = (int)output;
            state[4] = synth != null && synth.Voiced ? 1 : 0;
            state[5] = synth != null ? synth.Energy >> 4 : 0;
            state[6] = synth != null ? synth.Pitch : 0;

            for (int i = 0; i < Tsp50C04Synth.NumK; i++)
                state[7 + i] = synth != null ? synth.K[i] : 0;
        }

        protected override double Level => output * OutputScale;

        protected override void ResetChip()
        {
            base.ResetChip();
            numBytes = 0;
        }

        protected override void StopSample()
        {
            base.StopSample();
            sample = 0.0;
            half = false;
        }

        protected override Tsp50C04Synth CreateSynth(object phrase)
        {
            var data = (byte[])phrase;
            numBytes = data.Length;
            return data.Length > 0 ? new Tsp50C04Synth(data) : null;
        }

        // Runs at twice the speed of the synthesizer.
        protected override double ClockSynth()
        {
            half = !half;

            if (half)
            {
                lastSample = sample;
                sample = synth.Clock();
            }

            var value = half ? (lastSample + sample) * 0.5 : sample;
            return Utils.Clamp((int)Math.Round(value / Tsp50C04Synth.OutputPerStep), -Tsp50C04Synth.MaxDacStep, Tsp50C04Synth.MaxDacStep);
        }
    }
}
