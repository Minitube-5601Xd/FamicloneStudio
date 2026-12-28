using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // FamiStudio: Dream Update : turns a voice into speech frames for the Mitsubishi M50805. The work is in SpeechEncoder.cs.
    public class M50805Encoder : SpeechEncoder
    {
        protected override int     Rate            => M50805Synth.SampleRateHz;
        protected override double  FrameSamples    => M50805Synth.FrameSamples;
        protected override int     FrameCenter     => 15;
        protected override int[][] KTables         => M50805Synth.KTables;
        protected override double  KScale          => 128.0;
        protected override int[]   EnergyTable     => M50805Synth.EnergyTable;
        protected override int     FirstEnergyCode => 8;
        protected override int     LastEnergyCode  => M50805Synth.EnergyEnd - 1;
        protected override int[]   PitchTable      => M50805Synth.PitchTable;
        protected override int     PitchOffset     => 1;
        protected override double  MaxOutput       => M50805Synth.MaxOutput;
        protected override int     MinPeriod       => 20;
        protected override int     MaxPeriod       => 200;

        // The pulses and the noise of the chip aren't centered, and its multiplier always rounds down, so with a big boost
        // the output drifts away from 0. The phrases of the real ROM have a median of 2.6 (voiced) and 0.8 (unvoiced).
        protected override double  MaxBoostVoiced   => 15.0;
        protected override double  MaxBoostUnvoiced => 3.0;

        // "wave" is meant to be heard at "waveRate".
        public static byte[] Encode(short[] wave, float waveRate) => new M50805Encoder().EncodeWave(wave, waveRate);

        // The pulses are energy / 2, one per period. The noise goes from energy / 2 to -energy * 3 / 2.
        protected override double GetEnergy(double period, double residual)
        {
            return period != 0 ? 2.0 * Math.Sqrt(period) * residual : residual;
        }

        protected override double GetClipping(Frame[] frames)
        {
            var values = new List<int[]>();
            var prev = new int[M50805Synth.FrameValues];

            foreach (var f in frames)
            {
                var v = (int[])prev.Clone();
                v[0] = f.Silent ? 0 : EnergyTable[GetClosestEnergyCode(f.Energy)];

                if (!f.Silent)
                {
                    v[1] = PitchTable[GetClosestPitchCode(f.Period)];
                    for (int i = 0; i < NumK; i++)
                        v[2 + i] = M50805Synth.KTables[i][f.KCodes[i]];
                }

                values.Add(v);
                prev = v;
            }

            var synth = new M50805Synth(values);
            var clipped = 0;

            for (int i = 0; i < synth.NumSamples; i++)
            {
                synth.Clock(out var unclamped);
                if (Math.Abs(unclamped) > M50805Synth.MaxOutput)
                    clipped++;
            }

            if (synth.Overflowed) // It would sound broken.
                return 1.0;

            return synth.NumSamples > 0 ? (double)clipped / synth.NumSamples : 0.0;
        }

        protected override void WriteFrame(BitWriter writer, Frame frame)
        {
            if (frame.Silent)
            {
                writer.Write(0, M50805Synth.EnergyBits);
                return;
            }

            writer.Write(GetClosestEnergyCode(frame.Energy), M50805Synth.EnergyBits);
            writer.Write(frame.Repeat ? 1 : 0, 1);
            writer.Write(GetClosestPitchCode(frame.Period), M50805Synth.PitchBits);

            if (!frame.Repeat)
            {
                for (int i = 0; i < NumK; i++)
                    writer.Write(frame.KCodes[i], M50805Synth.KBits[i]);
            }
        }

        protected override void WriteEnd(BitWriter writer)
        {
            writer.Write(M50805Synth.EnergyEnd, M50805Synth.EnergyBits);
        }
    }
}
