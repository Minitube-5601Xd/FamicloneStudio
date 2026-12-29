using System;

namespace FamiStudio
{
    // FamicloneStudio : the best DPCM for a wave, for the samples that the app makes by itself.
    //
    // Each bit moves the DAC 2 steps up or down, so what matters isn't how close each step is, but the average of a few of them. This
    // tries all the 64 values of the DAC with all the possible last bits (Viterbi), so there is no better answer for this way to measure.
    // WaveToDpcm, the one that the imported samples use, decides one bit at a time.
    public static class DpcmEncoder
    {
        private const int NumLevels = 64;
        private const int NumStates = NumLevels * 4; // The value, plus the last 2 bits.

        // "target" is in halves of the values of the DAC, the middle is 32. It starts and ends at "start", so a loop doesn't move away
        // (or anywhere, with "endAtStart" = false).
        // The length has to be a multiple of 8. "error" is the average of the squares.
        public static byte[] Encode(double[] target, int start, out double error, bool endAtStart = true)
        {
            var length = target.Length & ~7;
            var from   = new byte[length * NumStates]; // Bit that was forgotten when going into this state.
            var cost   = new double[NumStates];
            var next   = new double[NumStates];

            Array.Fill(cost, double.MaxValue);

            // Before the start it was going up and down around the first value.
            cost[start * 4 + 1] = 0.0;
            cost[start * 4 + 2] = 0.0;

            for (int i = 0; i < length; i++)
            {
                var t0 = target[i];
                var t1 = target[i > 0 ? i - 1 : 0];
                var t2 = target[i > 1 ? i - 2 : 0];
                var middle = (t0 + 2.0 * t1 + t2) * 0.25;

                Array.Fill(next, double.MaxValue);

                for (int s = 0; s < NumStates; s++)
                {
                    var c = cost[s];
                    if (c == double.MaxValue)
                        continue;

                    var v1   = s >> 2;
                    var last = s & 1;        // Last bit.
                    var old  = (s >> 1) & 1; // The one before.
                    var v2   = v1 - (last != 0 ? 1 : -1);

                    for (int bit = 0; bit < 2; bit++)
                    {
                        var v0 = v1 + (bit != 0 ? 1 : -1);
                        if ((uint)v0 >= NumLevels)
                            continue;

                        var e  = (v0 + 2 * v1 + v2) * 0.25 - middle;
                        var d  = v0 - t0;
                        var c2 = c + e * e + d * d * 0.01;
                        var s2 = (v0 << 2) | (last << 1) | bit;

                        if (c2 < next[s2])
                        {
                            next[s2] = c2;
                            from[i * NumStates + s2] = (byte)old;
                        }
                    }
                }

                (cost, next) = (next, cost);
            }

            var best = start * 4;
            for (int s = best; s < start * 4 + 4; s++)
            {
                if (cost[s] < cost[best])
                    best = s;
            }

            // The end can be too far away (it never is with the samples of the synth).
            if (cost[best] == double.MaxValue || !endAtStart)
                best = Array.IndexOf(cost, System.Linq.Enumerable.Min(cost));

            error = cost[best] / Math.Max(1, length);

            var data = new byte[length / 8];

            for (int i = length - 1; i >= 0; i--)
            {
                var bit  = best & 1;
                var last = (best >> 1) & 1;
                var v1   = (best >> 2) - (bit != 0 ? 1 : -1);

                data[i / 8] |= (byte)(bit << (i & 7));
                best = (v1 << 2) | (from[i * NumStates + best] << 1) | last;
            }

            return data;
        }

        // How loud the wave (between -1 and 1) can be. Too much and the DAC can't follow it, too little and only the noise is left.
        public static double FindGain(double[] wave)
        {
            const int    MaxLength = 4096;
            const double Loudest   = 30.0;

            // The loudest part is enough.
            var part = wave;
            if (wave.Length > MaxLength)
            {
                var bestStart = 0;
                var bestSum   = -1.0;
                for (int s = 0; s + MaxLength <= wave.Length; s += MaxLength / 4)
                {
                    var sum = 0.0;
                    for (int i = 0; i < MaxLength; i++)
                        sum += wave[s + i] * wave[s + i];
                    if (sum > bestSum)
                        (bestSum, bestStart) = (sum, s);
                }
                part = wave.AsSpan(bestStart, MaxLength).ToArray();
            }

            var power = 0.0;
            foreach (var w in part)
                power += w * w;
            power /= Math.Max(1, part.Length);

            var bestGain  = Loudest;
            var bestScore = double.MinValue;

            // From loud to quiet, 3 dB at a time, and then 1.5 dB around the best one.
            for (var gain = Loudest; gain > 3.0; gain *= 0.708)
                Try(gain);

            var middle = bestGain;
            Try(middle * 0.841);
            if (middle < Loudest)
                Try(middle * 1.189);

            return bestGain;

            void Try(double gain)
            {
                Encode(ToDac(part, gain), 32, out var error);
                var score = 10.0 * Math.Log10(power * gain * gain / (error + 1e-9)) + 6.0 * Math.Log10(gain); // A bit louder is better than a bit cleaner.
                if (score > bestScore)
                    (bestScore, bestGain) = (score, gain);
            }
        }

        public static double[] ToDac(double[] wave, double gain)
        {
            var target = new double[wave.Length];
            for (int i = 0; i < wave.Length; i++)
                target[i] = 32.0 + wave[i] * gain;
            return target;
        }
    }
}
