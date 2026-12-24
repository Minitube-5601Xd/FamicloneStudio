using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : UMC UM5100, the voice chip of a bootleg of "Moero!! Pro Yakyuu" (NES 2.0 mapper 86,
    // it takes the place of the NEC chip of the original cartridge).
    //
    // A 1-bit delta chip (CVSD). There are no levels in the data, only directions : 1 goes up and 0 goes down. When the
    // last bits are all equal, the wave is moving fast, and the steps grow. When they alternate, the steps shrink.
    // Half of that is analog, so the sound depends on the parts of the board. From the datasheet of UMC and the
    // schematic that krzysiobal drew (forums.nesdev.org, topic 762) :
    //
    // - The pin FILTER is on while the last bits are equal. 1K and 1 uF turn it into a voltage, the size of the step.
    // - The pins ANG and /ANG give that voltage, up or down. An op-amp subtracts them.
    // - A filter with 2 x 47K and 2 x 2.2 nF, 1539 Hz twice. It is also what adds up the steps.
    // - The clock is 2.2 nF with 62K, or with 39K more in parallel through a diode. The game chooses with the bit 7 of $5000.
    // - 15 address lines, so a voice has up to 32 KB. The game has 16 sounds of 2 KB.
    //
    // Where the rest comes from : the voice ROM of the cartridge, against a recording of the original game (same voices).
    //
    // - The high bit of each byte goes first.
    // - 8 of the 16 sounds are voices of the original, all of them at 20260 to 20288 bits per second.
    // - 4 equal bits explain those voices better than 3 (in 95% of 4000 random resamples of the data), and than 2 or 5 (always).
    //
    // Not known : the exact speeds of the cartridge (nobody has measured its clock. The fast one is the speed of the voices, the slow one
    // comes from the resistors), if the steps have a minimum size (here, none), how loud it is next to the APU,
    // and there is no recording of the cartridge to compare with. So this isn't as well proven as the other chips.
    // ------------------------------------------------------------------------------------
    public class Um5100Apu : SingleVoiceApu
    {
        public static readonly int[] RatesHz = { 9897, 20276 }; // Bits per second.

        public const int    MaxDataSize    = 32768;
        public const int    EqualBits      = 4;
        public const double StepSeconds    = 1000.0 * 1e-6;   // 1K x 1 uF.
        public const double FilterSeconds  = 47000.0 * 2.2e-9; // 47K x 2.2 nF, two times.
        public const int    NumStateValues = 5;

        // The state of the decoder, shared with the encoder.
        public struct Decoder
        {
            public int    LastBit;
            public int    Run;  // How many equal bits in a row.
            public double Step; // 0 to 1.

            // Returns the level at the output of the chip, -1 to 1.
            public double Clock(int bit, double stepSpeed)
            {
                Run = bit == LastBit ? Math.Min(Run + 1, EqualBits) : 1;
                LastBit = bit;
                Step += ((Run >= EqualBits ? 1.0 : 0.0) - Step) * stepSpeed;
                return bit != 0 ? Step : -Step;
            }
        }

        public static double GetStepSpeed(double rate) => 1.0 - Math.Exp(-1.0 / (rate * StepSeconds));

        private byte[]  data;
        private int     rateCode;
        private bool    playing;
        private int     position; // In bits.
        private Decoder decoder;
        private double  level;
        private double  cyclesPerBit;
        private double  stepSpeed;

        private readonly double filterDecay;
        private readonly double filterCross;
        private double filter1;
        private double filter2;

        public Um5100Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            var x = 1.0 / (sampleRate * FilterSeconds);
            filterDecay = Math.Exp(-x);
            filterCross = x * filterDecay;
            Reset();
        }

        protected override double Level => level * (DmcFullScaleLevel * 0.5);

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = playing ? 1 : 0;
            state[1] = RatesHz[rateCode];
            state[2] = playing ? position >> 3 : 0;
            state[3] = (int)Math.Round(decoder.Step * 1000.0);
            state[4] = decoder.LastBit;
        }

        protected override void ResetChip()
        {
            data = null;
            nextTick = 0.0;
            StopSample();
        }

        // The game always resets the chip before a voice (bit 5 of $7000).
        protected override void StopSample()
        {
            playing = false;
            position = 0;
            decoder = new Decoder();
            level = 0.0;
        }

        protected override void StartSample(int time, object sample, int param)
        {
            data = (byte[])sample;
            rateCode = param;
            cyclesPerBit = cpuClockRate / RatesHz[rateCode];
            stepSpeed = GetStepSpeed(RatesHz[rateCode]);
            nextTick = time + cyclesPerBit;
            playing = data.Length > 0;
        }

        protected override void RunUntil(int time)
        {
            while (playing && nextTick <= time)
            {
                level = decoder.Clock((data[position >> 3] >> (7 - (position & 7))) & 1, stepSpeed);

                if (++position >= data.Length * 8)
                {
                    position = 0;

                    if (!loop)
                    {
                        playing = false;
                        level = 0.0;
                    }
                }

                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerBit;
            }
        }

        protected override double Filter(double x)
        {
            // Two equal RC filters in a row, exact for a constant input.
            var d1 = filter1 - x;
            var d2 = filter2 - x;
            filter1 = x + d1 * filterDecay;
            filter2 = x + d2 * filterDecay + d1 * filterCross;
            return filter2;
        }

        protected override void SettleFilter(double x)
        {
            filter1 = x;
            filter2 = x;
        }
    }
}
