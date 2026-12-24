using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // FamiStudio: Dream Update : what the speech chips of Texas Instruments have in common. The work is in SpeechEncoder.cs.
    public abstract class TiSpeechEncoder : SpeechEncoder
    {
        protected abstract int   EnergyBits { get; }
        protected abstract int   PitchBits  { get; }
        protected abstract int[] KBits      { get; }

        // Every sample of the phrase, before the limit of the output.
        protected abstract IEnumerable<double> Play(byte[] data);

        protected override int  FirstEnergyCode => 1;
        protected override int  LastEnergyCode  => EnergyTable.Length - 2; // 0 is silence, the last one is the end.
        protected override bool LowBitFirst     => true;

        // The pulse isn't flat, it has a lot more bass than treble. This is the filter that is the closest to it, and
        // the energy of what is left of the pulse without it.
        private readonly double[] pulseFilter;
        protected readonly double PulseEnergy;

        protected TiSpeechEncoder(int[] pulse, int pointsPerSample, int poles)
        {
            var r = new double[poles + 1];
            for (int j = 0; j <= poles; j++)
            {
                for (int i = j * pointsPerSample; i < pulse.Length; i++)
                    r[j] += pulse[i] * pulse[i - j * pointsPerSample];
                r[j] /= pointsPerSample;
            }

            // Levinson-Durbin.
            PulseEnergy = r[0];
            pulseFilter = new double[poles + 1];
            pulseFilter[0] = 1.0;
            for (int s = 1; s <= poles; s++)
            {
                var sum = 0.0;
                for (int i = 0; i < s; i++)
                    sum += pulseFilter[i] * r[s - i];

                var k = -sum / PulseEnergy;
                var old = (double[])pulseFilter.Clone();
                for (int i = 1; i <= s; i++)
                    pulseFilter[i] = old[i] + k * old[s - i];
                PulseEnergy *= 1.0 - k * k;
            }
        }

        protected override double[] RemovePulseColor(double[] x)
        {
            var y = new double[x.Length];

            for (int i = 0; i < x.Length; i++)
            {
                for (int j = 0; j <= Math.Min(pulseFilter.Length - 1, i); j++)
                    y[i] += pulseFilter[j] * x[i - j];
            }

            return y;
        }

        protected override double GetClipping(Frame[] frames)
        {
            var data = WriteBits(frames);

            if (data == null)
                return 0.0;

            var clipped = 0;
            var total = 0;

            foreach (var value in Play(data))
            {
                if (Math.Abs(value) > MaxOutput)
                    clipped++;
                total++;
            }

            return (double)clipped / total;
        }

        protected override void WriteFrame(BitWriter writer, Frame frame)
        {
            if (frame.Silent)
            {
                writer.Write(0, EnergyBits);
                return;
            }

            writer.Write(GetClosestEnergyCode(frame.Energy), EnergyBits);
            writer.Write(frame.Repeat ? 1 : 0, 1);
            writer.Write(GetClosestPitchCode(frame.Period), PitchBits);

            if (!frame.Repeat)
            {
                for (int i = 0; i < frame.KCodes.Length; i++)
                    writer.Write(frame.KCodes[i], KBits[i]);
            }
        }

        protected override void WriteEnd(BitWriter writer)
        {
            writer.Write(EnergyTable.Length - 1, EnergyBits);
        }
    }

    // TMS5220 (LPC-PE).
    public class Tms5220Encoder : TiSpeechEncoder
    {
        protected override int     Rate            => Tms5220Synth.SampleRateHz;
        protected override double  FrameSamples    => Tms5220Synth.FrameSamples;
        protected override int     FrameCenter     => 12; // Plus one whole frame, that the chip needs to get there. It always starts 28 ms late.
        protected override int     EnergyBits      => Tms5220Synth.EnergyBits;
        protected override int     PitchBits       => Tms5220Synth.PitchBits;
        protected override int[]   KBits           => Tms5220Synth.KBits;
        protected override int[][] KTables         => Tms5220Synth.KTables;
        protected override double  KScale          => 512.0;
        protected override int[]   EnergyTable     => Tms5220Synth.EnergyTable;
        protected override int[]   PitchTable      => Tms5220Synth.PitchTable;
        protected override double  MaxOutput       => Tms5220Synth.MaxOutput;
        protected override double  MaxBoostVoiced  => 40.0;
        protected override double  MaxBoostUnvoiced => 40.0;
        protected override int     NumKUnvoiced    => Tms5220Synth.NumKUnvoiced;
        protected override int     MinPeriod       => 15;
        protected override int     MaxPeriod       => 159;

        private Tms5220Encoder() : base(Tms5220Synth.ChirpTable, 1, 2)
        {
        }

        // "wave" is meant to be heard at "waveRate".
        public static byte[] Encode(short[] wave, float waveRate) => new Tms5220Encoder().EncodeWave(wave, waveRate);

        // The input of the filter is energy / 8 times the pulse, once per period, or times 64 for the noise.
        protected override double GetEnergy(double period, double residual)
        {
            return period != 0 ? 8.0 * Math.Sqrt(period / PulseEnergy) * residual : residual / 8.0;
        }

        protected override IEnumerable<double> Play(byte[] data)
        {
            var synth = new Tms5220Synth(data);

            while (!synth.Done)
            {
                synth.Clock(out var value);
                yield return value;
            }
        }
    }
}
