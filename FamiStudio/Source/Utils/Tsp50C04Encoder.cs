using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // FamiStudio: Dream Update : turns a voice into speech frames for the TSP50C04 (LPC-D6). The work is in SpeechEncoder.cs and in TiSpeechEncoder.
    public class Tsp50C04Encoder : TiSpeechEncoder
    {
        protected override int     Rate            => Tsp50C04Synth.SampleRateHz;
        protected override double  FrameSamples    => Tsp50C04Synth.FrameSamples;
        protected override int     FrameCenter     => 40; // It has the exact values at the first pulse of the frame, or a bit later.
        protected override int     EnergyBits      => Tsp50C04Synth.EnergyBits;
        protected override int     PitchBits       => Tsp50C04Synth.PitchBits;
        protected override int[]   KBits           => Tsp50C04Synth.KBits;
        protected override int[][] KTables         => Tsp50C04Synth.KTables;
        protected override double  KScale          => Tsp50C04Synth.KScale;
        protected override int[]   EnergyTable     => Tsp50C04Synth.EnergyTable;
        protected override int[]   PitchTable      => Tsp50C04Synth.PitchTable;
        protected override int     PitchScale      => Tsp50C04Synth.PitchScale;
        protected override double  MaxOutput       => Tsp50C04Synth.MaxOutput;
        protected override double  MaxBoostVoiced  => 40.0;
        protected override double  MaxBoostUnvoiced => 40.0;
        protected override int     NumKUnvoiced    => Tsp50C04Synth.NumKUnvoiced;
        protected override double  MaxClipping     => 0.001; // The phrases of the Subor V never clip, and here it hurts more than in the other chips.
        protected override int     MinPeriod       => 16;
        protected override int     MaxPeriod       => 160;

        private Tsp50C04Encoder() : base(Tsp50C04Synth.PulseTable, Tsp50C04Synth.PitchScale, 2)
        {
        }

        // "wave" is meant to be heard at "waveRate".
        public static byte[] Encode(short[] wave, float waveRate) => new Tsp50C04Encoder().EncodeWave(wave, waveRate);

        // The input of the filter is energy / 128 times the pulse, once per period, or times the noise.
        protected override double GetEnergy(double period, double residual)
        {
            const double Scale = 1 << Tsp50C04Synth.EnergyShift;
            return Scale * residual * (period != 0 ? Math.Sqrt(period / PulseEnergy) : 1.0 / Tsp50C04Synth.NoiseLevel);
        }

        protected override IEnumerable<double> Play(byte[] data)
        {
            var synth = new Tsp50C04Synth(data);

            while (!synth.Done)
                yield return synth.Clock();
        }
    }
}
