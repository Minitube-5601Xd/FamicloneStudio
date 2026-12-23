using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : "4-bit DAC", the 4-bit DAC of the cartridge of City Fighter IV (bootleg, 1993, NES 2.0
    // mapper 266). CF4 is for City Fighter 4, and for its 4 bits. The part has no name of its own : it's a PAL (AMI 18CV8) that
    // keeps the last 4 bits written at $980C, and 6 resistors.
    //
    // The CPU writes every sample by itself, from the interrupt of a clone of the VRC4.
    //
    // From the schematic of the original board, traced by krzysiobal (forums.nesdev.org, topic 21522) :
    //
    //   D3 --- 510 ---+
    //   D2 --- 1K  ---+                          The 4 resistors aren't exactly 8:4:2:1, so the steps aren't all the
    //   D1 --- 2K  ---+---+--- 1K ---+--- out    same size : the one in the middle (7 to 8) is the smallest one.
    //   D0 --- 3.9K --+   |          |
    //                    C1         10K          C1 has no value in the schematic, and in the photo it can't be read.
    //                     |          |
    //                    GND     console
    //
    // Measured for FamiStudio: Dream Update in recordings of a real cartridge in 2 consoles (Famicom and AV Famicom, video by 8bitSRMD) :
    //
    // - Speed : 3598 to 3616 samples per second, 3605 on average, one every 496.5 cycles. Which is 4 lines of the timer of the VRC4 (454.7
    //   cycles) and 42 more, about what the interrupt takes until it starts the timer again. A picture of an
    //   oscilloscope of krzysiobal gives 3608.
    // - C1 : the corners of the steps are round, like with a filter of 1.6 to 2.4 kHz, so C1 is about 0.33 uF (1837 Hz). It could be
    //   from 0.22 to 0.47 uF.
    // - Volume : the voices are as loud as the loudest music of a normal cartridge. But the 10K resistor turns
    //   down everything else, to 3% to 5% of its normal volume, and that's why the voices of this game are so loud. FamiStudio doesn't turn
    //   down the rest of the song, for that there is the mixer of the project (2A03 at -28 dB).
    //
    // The other speeds aren't used by the game, but the timer can do them (without starting it again each time).
    // ------------------------------------------------------------------------------------
    public class Cf4DacApu : ManagedExpansionApu
    {
        public const int NumLevels   = 16;
        public const int MiddleCode  = 8;
        public const int DefaultRate = 0;
        public const int NumStateValues = 4;

        public static readonly double[] CyclesPerSample = { 496.5, 341.0, 224.0, 160.0, 112.0 };

        private static readonly double[] ResistorsOhm = { 3900.0, 2000.0, 1000.0, 510.0 }; // D0 to D3.
        private const double OutputOhm    = 1000.0;
        private const double ConsoleOhm   = 10000.0;
        private const double CapacitorF   = 0.33e-6; // Measured, see above.

        public static readonly double[] Levels = ComputeLevels(); // 0 to 1.
        public static readonly double FilterHz = ComputeFilterHz();

        private static double[] ComputeLevels()
        {
            var levels = new double[NumLevels];
            var total = 0.0;

            foreach (var r in ResistorsOhm)
                total += 1.0 / r;

            for (int i = 0; i < NumLevels; i++)
            {
                for (int j = 0; j < ResistorsOhm.Length; j++)
                {
                    if ((i & (1 << j)) != 0)
                        levels[i] += 1.0 / ResistorsOhm[j] / total;
                }
            }

            return levels;
        }

        private static double ComputeFilterHz()
        {
            var total = 1.0 / (OutputOhm + ConsoleOhm);

            foreach (var r in ResistorsOhm)
                total += 1.0 / r;

            return total / (2.0 * Math.PI * CapacitorF);
        }

        public static double GetSampleRate(int rateIdx, bool pal) => (pal ? ClockRatePAL : ClockRateNTSC) / CyclesPerSample[rateIdx];

        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;

        private byte[] data;
        private int    position;
        private bool   loop;
        private bool   playing;
        private int    code = MiddleCode;
        private int    rate;
        private double nextSample;
        private bool   enabled = true;
        private bool   filterEnabled = true;
        private double filterState;
        private double filterAlpha;

        public Cf4DacApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            filterAlpha = 1.0 - Math.Exp(-2.0 * Math.PI * FilterHz / sampleRate);
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false; // $980C is in the ROM area, FamiStudio plays its own samples.

        protected override double CurrentLevel => enabled ? (Levels[code] - Levels[MiddleCode]) * DmcFullScaleLevel : 0.0;

        // Both are set once, before anything plays.
        public void SetRate(int rateIdx)
        {
            rate = rateIdx;
        }

        public void SetFilterEnabled(bool enable)
        {
            filterEnabled = enable;
        }

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = playing ? 1 : 0;
            state[1] = (int)Math.Round(GetSampleRate(rate, pal));
            state[2] = code;
            state[3] = (int)Math.Round(Levels[code] * 1000.0);
        }

        // One sample per byte.
        public void Start(int time, byte[] samples, bool loop)
        {
            PostEvent(time, EventStart, loop ? 1 : 0, samples);
        }

        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        protected override void ResetChip()
        {
            data = null;
            playing = false;
            code = MiddleCode;
            nextSample = 0;
        }

        protected override void ApplyEvent(int time, int addr, int eventData, object obj)
        {
            playing = false;
            code = MiddleCode;

            if (addr == EventStart && obj is byte[] bytes && bytes.Length > 0)
            {
                data = bytes;
                position = 0;
                loop = eventData != 0;
                playing = true;
                nextSample = time;
            }
        }

        protected override void RunUntil(int time)
        {
            while (playing && nextSample <= time)
            {
                if (position >= data.Length)
                {
                    if (!loop)
                    {
                        playing = false;
                        code = MiddleCode;
                        SetOutput((int)nextSample, CurrentLevel);
                        break;
                    }

                    position = 0;
                }

                code = data[position++] & (NumLevels - 1);
                SetOutput((int)nextSample, CurrentLevel);
                nextSample += CyclesPerSample[rate];
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextSample -= frameCycles;
        }

        protected override double Filter(double x)
        {
            if (!filterEnabled)
                return x;

            filterState += (x - filterState) * filterAlpha;
            return filterState;
        }

        protected override void SettleFilter(double x)
        {
            filterState = x;
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }
    }
}
