using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : turns a voice into speech frames, for the chips that make a voice from scratch : the
    // Mitsubishi M50805, the TMS5220 and the TSP50C04. What is different in each chip is in its own class, see M50805Encoder.cs,
    // Tms5220Encoder.cs and Tsp50C04Encoder.cs.
    //
    // This is the job that was done with special equipment in the 80s. For each frame of 20 or 25 ms :
    // - Pitch : autocorrelation, then the most likely path from the first frame to the last (dynamic
    //   programming), which also decides which frames are voiced.
    // - K1 to K8 or K10 : linear prediction. The K are picked directly among the values of the chip, with a
    //   beam search, because the best K2 depends on what was lost by rounding K1, and so on.
    // - Energy : from the prediction error. The phrase is made as loud as the chip can play it, like the
    //   phrases of the real ROM : the chips round a lot, and quiet voices are hard to understand. The
    //   emulated chip plays it to find the limit.
    // ------------------------------------------------------------------------------------
    public abstract class SpeechEncoder
    {
        // ------------------------------------------------------------------------
        // The chip.
        // ------------------------------------------------------------------------

        protected abstract int     Rate            { get; }
        protected abstract double  FrameSamples    { get; }
        protected abstract int     FrameCenter     { get; } // When the chip has the exact values of a frame, in samples. Then it goes towards the next one.
        protected abstract int[][] KTables         { get; }
        protected abstract double  KScale          { get; } // K = 1.0.
        protected abstract int[]   EnergyTable     { get; }
        protected abstract int     FirstEnergyCode { get; }
        protected abstract int     LastEnergyCode  { get; }
        protected abstract int[]   PitchTable      { get; }
        protected virtual int      PitchOffset     => 0; // Period - value of the table.
        protected virtual int      PitchScale      => 1; // Units of the table per sample. More than 1 if the chip has fractions.
        protected abstract double  MaxOutput       { get; }
        protected abstract double  MaxBoostVoiced  { get; } // How much the filter can boost a constant input.
        protected abstract double  MaxBoostUnvoiced { get; }
        protected abstract int     MinPeriod       { get; }
        protected abstract int     MaxPeriod       { get; }

        protected virtual int      NumKUnvoiced    => NumK;
        protected virtual double   MaxClipping     => 0.01; // Of the samples. The phrases of the real ROM of the M50805 go from 1.5% to 18%.

        // Energy that the chip needs so that its pulses or its noise are like this residual.
        protected abstract double GetEnergy(double period, double residual);

        // Takes the color of the pulse of the chip out of the voice, so that the filter doesn't add it twice.
        protected virtual double[] RemovePulseColor(double[] x) => x;

        // Plays the phrase, returns how many samples are over the limit of the output, from 0 to 1.
        protected abstract double GetClipping(Frame[] frames);

        protected abstract void WriteFrame(BitWriter writer, Frame frame);
        protected abstract void WriteEnd(BitWriter writer);

        // ------------------------------------------------------------------------

        private const int LevelWindow = 300;

        // As a part of the maximum output.
        private const double LoudestFrame  = 30.0 / 63.0;  // RMS. The voice is amplified to this level first.
        private const double SilenceLevel  = 0.17 / 63.0;  // RMS, -45 dB.

        private const double MaxGain       = 16.0;
        private const double RepeatPenalty = 1.05;  // Repeats the K if the prediction error is less than 0.2 dB worse.
        private const double LowCut        = 60.0;  // Hz, twice.

        protected int NumK => KTables.Length;

        protected class Frame
        {
            public bool   Silent;
            public double Period; // In samples, 0 = unvoiced.
            public int[]  KCodes;
            public bool   Repeat;
            public double Energy;
            public double Residual; // RMS of what the filter can't predict.
        }

        protected class BitWriter
        {
            private readonly bool lowBitFirst; // In each byte.
            private readonly List<byte> bytes = new List<byte>();
            private int numBits;

            public BitWriter(bool lowBitFirst)
            {
                this.lowBitFirst = lowBitFirst;
            }

            public void Write(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--, numBits++)
                {
                    if ((numBits & 7) == 0)
                        bytes.Add(0);
                    bytes[numBits >> 3] |= (byte)(((value >> i) & 1) << (lowBitFirst ? numBits & 7 : 7 - (numBits & 7)));
                }
            }

            public byte[] ToArray() => bytes.ToArray();
        }

        protected virtual bool LowBitFirst => false;

        // "wave" is meant to be heard at "waveRate".
        protected byte[] EncodeWave(short[] wave, float waveRate)
        {
            var x = PrepareInput(wave, waveRate);
            var frames = new Frame[(int)Math.Ceiling(x.Length / FrameSamples)];

            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = new Frame() { Silent = GetLevel(x, i) < SilenceLevel * MaxOutput };
            }

            FindPitch(x, frames);
            FindK(x, frames);
            FindEnergy(frames);

            return WriteBits(frames);
        }

        private double[] PrepareInput(short[] wave, float waveRate)
        {
            var prepared = AdpcmEncoder.Prepare(wave, waveRate, Rate, 0.002f);
            var x = new double[prepared.Length];

            for (int i = 0; i < x.Length; i++)
                x[i] = prepared[i] * (MaxOutput / 32768.0);

            // The chips can't play anything very low.
            x = HighPass(HighPass(x, LowCut), LowCut);

            var level = 0.0;
            for (int i = 0; i * FrameSamples < x.Length; i++)
                level = Math.Max(level, GetLevel(x, i));

            var gain = Math.Min(LoudestFrame * MaxOutput / Math.Max(level, 1e-3), MaxGain);
            for (int i = 0; i < x.Length; i++)
                x[i] *= gain;

            return x;
        }

        private double[] HighPass(double[] x, double cutoff)
        {
            var y = new double[x.Length];
            var a = 1.0 - Math.Exp(-2.0 * Math.PI * cutoff / Rate);
            var low = 0.0;

            for (int i = 0; i < x.Length; i++)
            {
                low += (x[i] - low) * a;
                y[i] = x[i] - low;
            }

            return y;
        }

        private double Hann(int i, int size) => 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (i + 0.5) / size);

        private double GetLevel(double[] x, int frame)
        {
            var start = (int)(frame * FrameSamples) + FrameCenter - LevelWindow / 2;
            var sum = 0.0;
            var total = 0.0;

            for (int i = 0; i < LevelWindow; i++)
            {
                var idx = start + i;
                if (idx >= 0 && idx < x.Length)
                {
                    var w = Hann(i, LevelWindow);
                    sum   += w * x[idx] * x[idx];
                    total += w;
                }
            }

            return total > 0.0 ? Math.Sqrt(sum / total) : 0.0;
        }

        // ------------------------------------------------------------------------
        // Pitch.
        // ------------------------------------------------------------------------

        private const int    PitchWindow     = 240;
        private const int    PitchCandidates = 8;
        private const double LongPeriodCost  = 0.15; // So that it doesn't pick 2 periods instead of 1.
        private const double PeriodChange    = 0.6;  // Per octave.
        private const double VoicingChange   = 0.12;

        private void FindPitch(double[] x, Frame[] frames)
        {
            var low = LowPass(x, 900.0);

            var candidates = new List<(double period, double cost)>[frames.Length];
            for (int f = 0; f < frames.Length; f++)
                candidates[f] = GetPitchCandidates(low, f, frames[f].Silent);

            var costs = new double[frames.Length][];
            var from  = new int[frames.Length][];

            for (int f = 0; f < frames.Length; f++)
            {
                costs[f] = new double[candidates[f].Count];
                from[f]  = new int[candidates[f].Count];

                for (int c = 0; c < candidates[f].Count; c++)
                {
                    var best = f == 0 ? 0.0 : double.MaxValue;

                    for (int p = 0; f > 0 && p < candidates[f - 1].Count; p++)
                    {
                        var a = candidates[f - 1][p].period;
                        var b = candidates[f][c].period;
                        var change = (a == 0) != (b == 0) ? VoicingChange : a == 0 ? 0.0 : PeriodChange * Math.Abs(Math.Log2(a / b));

                        if (costs[f - 1][p] + change < best)
                        {
                            best = costs[f - 1][p] + change;
                            from[f][c] = p;
                        }
                    }

                    costs[f][c] = best + candidates[f][c].cost;
                }
            }

            if (frames.Length == 0)
                return;

            var idx = 0;
            var last = frames.Length - 1;
            for (int c = 1; c < costs[last].Length; c++)
            {
                if (costs[last][c] < costs[last][idx])
                    idx = c;
            }

            for (int f = last; f >= 0; f--)
            {
                frames[f].Period = candidates[f][idx].period;
                idx = from[f][idx];
            }
        }

        // The first one is always unvoiced.
        private List<(double period, double cost)> GetPitchCandidates(double[] x, int frame, bool silent)
        {
            var result = new List<(double, double)>();

            if (silent)
            {
                result.Add((0, 0.0));
                return result;
            }

            var center = (int)(frame * FrameSamples) + FrameCenter;
            var corr = new double[MaxPeriod + 2];
            var floor = MaxOutput * MaxOutput / (63.0 * 63.0);

            for (int t = MinPeriod - 1; t <= MaxPeriod + 1; t++)
            {
                var start = center - (PitchWindow + t) / 2;
                double ab = 0.0, aa = 0.0, bb = 0.0;

                for (int i = Math.Max(start, 0); i < start + PitchWindow && i + t < x.Length; i++)
                {
                    ab += x[i] * x[i + t];
                    aa += x[i] * x[i];
                    bb += x[i + t] * x[i + t];
                }

                // The small constant is for the parts that are almost silent.
                corr[t] = ab / Math.Sqrt((aa + floor) * (bb + floor)) * (1.0 - LongPeriodCost * t / MaxPeriod);
            }

            var peaks = new List<(double period, double cost)>();
            var best = 0.0;

            for (int t = MinPeriod; t <= MaxPeriod; t++)
            {
                if (corr[t] > 0.0 && corr[t] >= corr[t - 1] && corr[t] > corr[t + 1])
                {
                    // Between 2 samples, the top of the parabola that goes through the 3 points.
                    var fraction = PitchScale > 1 ? 0.5 * (corr[t - 1] - corr[t + 1]) / (corr[t - 1] - 2.0 * corr[t] + corr[t + 1]) : 0.0;
                    peaks.Add((t + fraction, 1.0 - corr[t]));
                    best = Math.Max(best, corr[t]);
                }
            }

            peaks.Sort((a, b) => a.cost.CompareTo(b.cost));
            result.Add((0, best));
            for (int i = 0; i < Math.Min(peaks.Count, PitchCandidates); i++)
                result.Add(peaks[i]);

            return result;
        }

        // Windowed sinc, no delay.
        private double[] LowPass(double[] x, double cutoff)
        {
            const int Half = 32;

            var h = new double[Half + 1];
            var sum = 0.0;
            for (int i = 0; i <= Half; i++)
            {
                var a = 2.0 * cutoff / Rate;
                h[i] = (i == 0 ? a : Math.Sin(Math.PI * a * i) / (Math.PI * i)) * (0.54 + 0.46 * Math.Cos(Math.PI * i / (Half + 1)));
                sum += i == 0 ? h[i] : h[i] * 2.0;
            }

            var y = new double[x.Length];
            for (int i = 0; i < x.Length; i++)
            {
                var v = x[i] * h[0];
                for (int j = 1; j <= Half; j++)
                {
                    if (i - j >= 0) v += x[i - j] * h[j];
                    if (i + j < x.Length) v += x[i + j] * h[j];
                }
                y[i] = v / sum;
            }

            return y;
        }

        // ------------------------------------------------------------------------
        // K1 to K8 or K10.
        // ------------------------------------------------------------------------

        private const int KBeam = 48;

        private class KPath
        {
            public double[] A; // Prediction filter.
            public int[] Codes;
            public double Error;

            public KPath(int numK)
            {
                A = new double[numK + 1];
                Codes = new int[numK];
            }

            public double Boost // At 0 Hz.
            {
                get
                {
                    var sum = 0.0;
                    foreach (var a in A)
                        sum += a;
                    return 1.0 / Math.Max(sum, 1e-6);
                }
            }
        }

        private void FindK(double[] x, Frame[] frames)
        {
            var prev = (int[])null;
            var prevVoiced = false;
            var voice = RemovePulseColor(x);

            for (int f = 0; f < frames.Length; f++)
            {
                if (frames[f].Silent)
                    continue;

                var voiced = frames[f].Period != 0;
                var numK = voiced ? NumK : NumKUnvoiced;
                var maxBoost = voiced ? MaxBoostVoiced : MaxBoostUnvoiced;
                var r = GetAutocorrelation(voiced ? voice : x, f, frames[f].Period);
                var best = SearchK(r, numK, maxBoost);

                var prevError = prev != null && (prevVoiced == voiced || numK == prev.Length) ? GetError(r, prev) : double.MaxValue;

                frames[f].Repeat = prevError <= best.Error * RepeatPenalty;
                frames[f].KCodes = frames[f].Repeat ? prev : best.Codes;
                frames[f].Residual = Math.Sqrt(Math.Max(frames[f].Repeat ? prevError : best.Error, 0.0));
                prev = frames[f].KCodes;
                prevVoiced = voiced;
            }
        }

        private double[] GetAutocorrelation(double[] x, int frame, double period)
        {
            var size = Utils.Clamp((int)(period * 2.5), 240, 400);
            var start = (int)(frame * FrameSamples) + FrameCenter - size / 2;
            var w = new double[size];
            var total = 0.0;

            for (int i = 0; i < size; i++)
            {
                var h = Hann(i, size);
                total += h * h;

                if (start + i >= 0 && start + i < x.Length)
                    w[i] = x[start + i] * h;
            }

            var r = new double[NumK + 1];
            for (int j = 0; j <= NumK; j++)
            {
                for (int i = j; i < size; i++)
                    r[j] += w[i] * w[i - j] / total;

                // Makes the peaks a bit wider (30 Hz), they get too sharp when the pitch is high.
                var g = 2.0 * Math.PI * 30.0 / Rate * j;
                r[j] *= Math.Exp(-0.5 * g * g);
            }

            r[0] = r[0] * 1.0001 + 1e-6;

            return r;
        }

        // Error of the filter "a" (of order "order") times the same filter backwards.
        private double GetForwardBackward(double[] r, double[] a, int order)
        {
            var sum = 0.0;
            for (int i = 0; i <= order; i++)
            {
                for (int j = 0; j <= order; j++)
                    sum += a[i] * a[j] * r[Math.Abs(order + 1 - i - j)];
            }
            return sum;
        }

        private void AddStage(double[] a, int order, double k, double[] result)
        {
            for (int i = 0; i <= order + 1; i++)
                result[i] = (i <= order ? a[i] : 0.0) + k * (i > 0 ? a[order + 1 - i] : 0.0);
        }

        private KPath SearchK(double[] r, int numK, double maxBoost)
        {
            var first = new KPath(numK) { Error = r[0] };
            first.A[0] = 1.0;

            var paths = new List<KPath>() { first };
            var tries = new List<(double error, int code, KPath path)>();

            for (int s = 0; s < numK; s++)
            {
                var table = KTables[s];
                tries.Clear();

                foreach (var p in paths)
                {
                    var c = GetForwardBackward(r, p.A, s);
                    for (int i = 0; i < table.Length; i++)
                    {
                        var k = table[i] / KScale;
                        tries.Add((p.Error * (1.0 + k * k) + 2.0 * k * c, i, p));
                    }
                }

                tries.Sort((a, b) => a.error.CompareTo(b.error));

                var newPaths = new List<KPath>();
                for (int i = 0; i < Math.Min(tries.Count, KBeam); i++)
                {
                    var t = tries[i];
                    var p = new KPath(numK) { Error = t.error, Codes = (int[])t.path.Codes.Clone() };
                    AddStage(t.path.A, s, table[t.code] / KScale, p.A);
                    p.Codes[s] = t.code;
                    newPaths.Add(p);
                }

                paths = newPaths;
            }

            var best = paths[0];
            foreach (var p in paths)
            {
                if (p.Boost <= maxBoost)
                    return p;
                if (p.Boost < best.Boost)
                    best = p;
            }

            return best;
        }

        private double GetError(double[] r, int[] codes)
        {
            var numK = codes.Length;
            var a = new double[numK + 1];
            a[0] = 1.0;

            for (int s = 0; s < numK; s++)
            {
                var b = new double[numK + 1];
                AddStage(a, s, KTables[s][codes[s]] / KScale, b);
                a = b;
            }

            var error = 0.0;
            for (int i = 0; i <= numK; i++)
            {
                for (int j = 0; j <= numK; j++)
                    error += a[i] * a[j] * r[Math.Abs(i - j)];
            }

            return error;
        }

        // ------------------------------------------------------------------------
        // Energy.
        // ------------------------------------------------------------------------

        protected int GetClosestEnergyCode(double energy)
        {
            var best = FirstEnergyCode;
            for (int i = FirstEnergyCode; i <= LastEnergyCode; i++)
            {
                if (Math.Abs(Math.Log(energy / EnergyTable[i])) < Math.Abs(Math.Log(energy / EnergyTable[best])))
                    best = i;
            }
            return best;
        }

        private double GetPeriod(int code) => (PitchTable[code] + PitchOffset) / (double)PitchScale;

        protected int GetClosestPitchCode(double period)
        {
            if (period == 0)
                return 0;

            var best = 1;
            for (int i = 2; i < PitchTable.Length; i++)
            {
                if (Math.Abs(Math.Log(GetPeriod(i) / period)) < Math.Abs(Math.Log(GetPeriod(best) / period)))
                    best = i;
            }
            return best;
        }

        // The energy comes from the prediction error, which is what the filter needs as its input. Matching
        // the loudness of the output instead makes everything follow the bass, and the voice can't be understood.
        private void FindEnergy(Frame[] frames)
        {
            var maxEnergy = EnergyTable[LastEnergyCode];
            var energies  = new double[frames.Length];

            for (int f = 0; f < frames.Length; f++)
            {
                if (!frames[f].Silent)
                    energies[f] = GetEnergy(frames[f].Period, frames[f].Residual);
            }

            // The waves of the chips have higher peaks than a real voice, turn it down until it fits.
            for (var volume = 2.5; volume > 0.1; volume *= 0.89) // -1 dB.
            {
                for (int f = 0; f < frames.Length; f++)
                    frames[f].Energy = Utils.Clamp(energies[f] * volume, 1.0, maxEnergy);

                if (GetClipping(frames) <= MaxClipping)
                    break;
            }
        }

        // ------------------------------------------------------------------------
        // Bits.
        // ------------------------------------------------------------------------

        protected byte[] WriteBits(Frame[] frames)
        {
            var count = frames.Length;
            while (count > 0 && frames[count - 1].Silent)
                count--;

            if (count == 0)
                return null;

            var writer = new BitWriter(LowBitFirst);

            for (int i = 0; i < count; i++)
                WriteFrame(writer, frames[i]);

            WriteEnd(writer);

            return writer.ToArray();
        }
    }
}
