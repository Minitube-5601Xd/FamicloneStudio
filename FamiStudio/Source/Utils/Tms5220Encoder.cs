using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : turns a voice into speech frames for the TMS5220 (LPC-PE). The work is in SpeechEncoder.cs.
    public class Tms5220Encoder : SpeechEncoder
    {
        protected override int     Rate            => Tms5220Synth.SampleRateHz;
        protected override int     FrameSamples    => Tms5220Synth.FrameSamples;
        protected override int     FrameCenter     => 12; // Plus one whole frame, that the chip needs to get there. It always starts 28 ms late.
        protected override int[][] KTables         => Tms5220Synth.KTables;
        protected override double  KScale          => 512.0;
        protected override int[]   EnergyTable     => Tms5220Synth.EnergyTable;
        protected override int     FirstEnergyCode => 1;
        protected override int     LastEnergyCode  => Tms5220Synth.EnergyEnd - 1;
        protected override int[]   PitchTable      => Tms5220Synth.PitchTable;
        protected override int     PitchOffset     => 0;
        protected override double  MaxOutput       => Tms5220Synth.MaxOutput;
        protected override double  MaxBoostVoiced  => 40.0;
        protected override double  MaxBoostUnvoiced => 40.0;
        protected override int     NumKUnvoiced    => Tms5220Synth.NumKUnvoiced;
        protected override int     MinPeriod       => 15;
        protected override int     MaxPeriod       => 159;
        protected override bool    LowBitFirst     => true;

        // The pulse isn't flat, it has a lot more bass than treble. This is the filter (2 poles) that is the closest to it, and
        // the energy of what is left of the pulse without it.
        private const int PulsePoles = 2;
        private static readonly double[] PulseFilter = new double[PulsePoles + 1];
        private static readonly double PulseEnergy = ComputePulseFilter();

        private static double ComputePulseFilter()
        {
            var r = new double[PulsePoles + 1];
            for (int j = 0; j <= PulsePoles; j++)
            {
                for (int i = j; i < Tms5220Synth.ChirpTable.Length; i++)
                    r[j] += Tms5220Synth.ChirpTable[i] * Tms5220Synth.ChirpTable[i - j];
            }

            // Levinson-Durbin.
            var error = r[0];
            PulseFilter[0] = 1.0;
            for (int s = 1; s <= PulsePoles; s++)
            {
                var sum = 0.0;
                for (int i = 0; i < s; i++)
                    sum += PulseFilter[i] * r[s - i];

                var k = -sum / error;
                var old = (double[])PulseFilter.Clone();
                for (int i = 1; i <= s; i++)
                    PulseFilter[i] = old[i] + k * old[s - i];
                error *= 1.0 - k * k;
            }

            return error;
        }

        // "wave" is meant to be heard at "waveRate".
        public static byte[] Encode(short[] wave, float waveRate) => new Tms5220Encoder().EncodeWave(wave, waveRate);

        protected override double[] RemovePulseColor(double[] x)
        {
            var y = new double[x.Length];

            for (int i = 0; i < x.Length; i++)
            {
                for (int j = 0; j <= Math.Min(PulsePoles, i); j++)
                    y[i] += PulseFilter[j] * x[i - j];
            }

            return y;
        }

        // The input of the filter is energy / 8 times the pulse, once per period, or times 64 for the noise.
        protected override double GetEnergy(int period, double residual)
        {
            return period != 0 ? 8.0 * Math.Sqrt(period / PulseEnergy) * residual : residual / 8.0;
        }

        protected override double GetClipping(Frame[] frames)
        {
            var data = WriteBits(frames);

            if (data == null)
                return 0.0;

            var synth = new Tms5220Synth(data);
            var clipped = 0;
            var total = 0;

            for (; !synth.Done; total++)
            {
                synth.Clock(out var unclamped);
                if (Math.Abs(unclamped) > Tms5220Synth.MaxOutput)
                    clipped++;
            }

            return (double)clipped / total;
        }

        protected override void WriteFrame(BitWriter writer, Frame frame)
        {
            if (frame.Silent)
            {
                writer.Write(0, Tms5220Synth.EnergyBits);
                return;
            }

            writer.Write(GetClosestEnergyCode(frame.Energy), Tms5220Synth.EnergyBits);
            writer.Write(frame.Repeat ? 1 : 0, 1);
            writer.Write(GetClosestPitchCode(frame.Period), Tms5220Synth.PitchBits);

            if (!frame.Repeat)
            {
                for (int i = 0; i < frame.KCodes.Length; i++)
                    writer.Write(frame.KCodes[i], Tms5220Synth.KBits[i]);
            }
        }

        protected override void WriteEnd(BitWriter writer)
        {
            writer.Write(Tms5220Synth.EnergyEnd, Tms5220Synth.EnergyBits);
        }
    }
}
