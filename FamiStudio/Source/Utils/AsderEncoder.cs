using System;
using System.Collections.Generic;
using System.Linq;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : turns a sample into the words of the Asder PC-95 speech chip, see AsderApu.cs.
    //
    // This is the job that was done on a computer for the cartridge. It's "analysis by synthesis" : it plays the candidates
    // through the emulated chip, and keeps the ones that sound the closest to the sample.
    //
    // - Mouth : linear prediction around the end of each frame, where the chip has the exact shape. The 10 frequencies are
    //   picked together, because they must stay in order.
    // - Each subframe : the best periods, then for each one the best 2 pulses, signs and volumes. The error is weighted like
    //   in the phones : it can be bigger where the voice is loud, because the ear doesn't hear it there.
    // - The next subframes depend on what was picked, so the best few paths are kept until the end.
    // ------------------------------------------------------------------------------------
    public static class AsderEncoder
    {
        private const int NumLsp   = AsderSynth.NumLsp;
        private const int SubSize  = AsderSynth.SubframeSamples;
        private const int NumSubs  = AsderSynth.NumSubframes;
        private const int History  = AsderSynth.History;

        private const int NumPaths       = 6;
        private const int NumLags        = 10; // Periods tried per path, of 256 or 32.
        private const int NumPulses      = 5;  // Pairs of pulses that get their volumes tried, per period.
        private const int NumFinalists   = 6;  // Played by the emulated chip, per path.

        private const double LoudestFrame = 0.30;  // RMS, 1.0 = the limit of the output. The voice is amplified to this level.
        private const double LoudestPeak  = 0.85;
        private const double MaxGain      = 16.0;
        private const double LowCut       = 60.0;  // Hz, twice.
        private const double WeightZeros  = 0.92;
        private const double WeightPoles  = 0.6;
        private const int    WindowSize   = 280;
        private const double MinLspGap    = 40.0;

        private class Path
        {
            public double[] Excitation = new double[History + SubSize]; // In internal steps of the chip.
            public double[] Memory     = new double[NumLsp];            // Last samples played, the newest first.
            public double[] Errors     = new double[NumLsp];            // Same, sample - chip.
            public double[] Weighted   = new double[NumLsp];            // Same, after the weighting filter.
            public int      Lag;
            public double   Cost;
            public AsderSynth.Subframe Sub;
            public Path     Previous;
        }

        private struct Candidate
        {
            public double Error;
            public int Lag, Pair, Odd, Sign1, Sign2, PeriodVolume, PulseVolume;
        }

        public static ushort[] Encode(short[] wave, float waveRate)
        {
            var x = PrepareInput(wave, waveRate);
            return x.Length == 0 ? null : EncodeSamples(x);
        }

        // The sample as the chip should play it, at its rate and in its units. The tests compare with this.
        public static double[] PrepareInput(short[] wave, float waveRate)
        {
            var prepared = AdpcmEncoder.Prepare(wave, waveRate, (float)AsderSynth.SampleRateHz, 0.002f);
            var x = new double[(prepared.Length + SubSize + AsderSynth.FrameSamples - 1) / AsderSynth.FrameSamples * AsderSynth.FrameSamples]; // At least 1 subframe to fade out.

            for (int i = 0; i < prepared.Length; i++)
                x[i] = prepared[i] / 32768.0;

            HighPass(x);
            HighPass(x);

            var loudest = 1e-6;
            for (int i = 0; i + AsderSynth.FrameSamples <= x.Length; i += SubSize)
            {
                var sum = 0.0;
                for (int j = 0; j < AsderSynth.FrameSamples; j++)
                    sum += x[i + j] * x[i + j];
                loudest = Math.Max(loudest, Math.Sqrt(sum / AsderSynth.FrameSamples));
            }

            var peak = Math.Max(x.Max(v => Math.Abs(v)), 1e-6);
            var gain = Math.Min(Math.Min(LoudestFrame / loudest, LoudestPeak / peak), MaxGain) * AsderSynth.MaxOutput;

            for (int i = 0; i < x.Length; i++)
                x[i] *= gain;

            return x;
        }

        private static void HighPass(double[] x)
        {
            var c = Math.Exp(-2.0 * Math.PI * LowCut / AsderSynth.SampleRateHz);
            var last = 0.0;
            var y = 0.0;

            for (int i = 0; i < x.Length; i++)
            {
                y = c * (y + x[i] - last);
                last = x[i];
                x[i] = y;
            }
        }

        // ------------------------------------------------------------------------
        // The mouth.
        // ------------------------------------------------------------------------

        // Line spectral frequencies of the sample around "center", false if there is nothing to find.
        private static bool FindLsp(double[] x, int center, double[] lsp)
        {
            Span<double> w = stackalloc double[WindowSize];
            Span<double> r = stackalloc double[NumLsp + 1];
            Span<double> a = stackalloc double[NumLsp + 1];
            Span<double> b = stackalloc double[NumLsp + 1];

            for (int i = 0; i < WindowSize; i++)
            {
                var j = center - WindowSize / 2 + i;
                w[i] = j >= 0 && j < x.Length ? x[j] * (0.54 - 0.46 * Math.Cos(2.0 * Math.PI * (i + 0.5) / WindowSize)) : 0.0;
            }

            for (int i = 0; i <= NumLsp; i++)
            {
                for (int j = i; j < WindowSize; j++)
                    r[i] += w[j] * w[j - i];

                var t = 2.0 * Math.PI * 40.0 * i / AsderSynth.SampleRateHz; // Avoids mouths that whistle.
                r[i] *= Math.Exp(-0.5 * t * t);
            }

            if (r[0] < WindowSize * 0.05)
                return false;

            r[0] *= 1.0002;
            a[0] = 1.0;
            var error = r[0];

            for (int i = 1; i <= NumLsp; i++)
            {
                var k = r[i];
                for (int j = 1; j < i; j++)
                    k += a[j] * r[i - j];
                k = -k / error;
                a.CopyTo(b);
                for (int j = 1; j < i; j++)
                    a[j] = b[j] + k * b[i - j];
                a[i] = k;
                error *= 1.0 - k * k;
            }

            // P and Q change sign at each frequency, one after the other.
            Span<double> p = stackalloc double[NumLsp / 2 + 1];
            Span<double> q = stackalloc double[NumLsp / 2 + 1];
            p[0] = q[0] = 1.0;
            for (int i = 1; i <= NumLsp / 2; i++)
            {
                p[i] = a[i] + a[NumLsp + 1 - i] - p[i - 1];
                q[i] = a[i] - a[NumLsp + 1 - i] + q[i - 1];
            }

            const int GridSize = 400;
            var found = 0;
            var lastValue = Evaluate(p, 0.0);

            for (int i = 1; i <= GridSize && found < NumLsp; i++)
            {
                var w1 = Math.PI * i / GridSize;
                var v1 = Evaluate((found & 1) == 0 ? p : q, w1);

                if (v1 * lastValue <= 0.0)
                {
                    var lo = Math.PI * (i - 1) / GridSize;
                    var hi = w1;

                    for (int j = 0; j < 20; j++)
                    {
                        var mid = (lo + hi) * 0.5;
                        if (Evaluate((found & 1) == 0 ? p : q, mid) * lastValue <= 0.0) hi = mid; else lo = mid;
                    }

                    lsp[found++] = (lo + hi) * 0.5 / (2.0 * Math.PI) * AsderSynth.LspRate;

                    if (found < NumLsp)
                    {
                        lastValue = Evaluate((found & 1) == 0 ? p : q, lsp[found - 1] / AsderSynth.LspRate * 2.0 * Math.PI);
                        i--; // The next one can be in the same step.
                        if (Evaluate((found & 1) == 0 ? p : q, w1) * lastValue > 0.0)
                            i++;
                    }
                }
                else
                {
                    lastValue = v1;
                }
            }

            return found == NumLsp;
        }

        private static double Evaluate(Span<double> c, double w)
        {
            var sum = 0.5 * c[NumLsp / 2];
            for (int i = 0; i < NumLsp / 2; i++)
                sum += c[i] * Math.Cos((NumLsp / 2 - i) * w);
            return sum;
        }

        // The values of the chip that are the closest, in order. The frequencies that are close to each other matter more.
        private static int[] PickLsp(double[] lsp)
        {
            var best = new double[NumLsp][];
            var from = new int[NumLsp][];

            for (int i = 0; i < NumLsp; i++)
            {
                var before = lsp[i] - (i > 0 ? lsp[i - 1] : 0.0);
                var after  = (i < NumLsp - 1 ? lsp[i + 1] : AsderSynth.LspRate / 2) - lsp[i];
                var weight = 1.0 / Math.Max(before, 20.0) + 1.0 / Math.Max(after, 20.0);
                var table  = AsderSynth.LspTable[i];

                best[i] = new double[table.Length];
                from[i] = new int[table.Length];

                for (int c = 0; c < table.Length; c++)
                {
                    var low = i == 0 ? 0.0 : double.MaxValue;

                    for (int d = 0; i > 0 && d < best[i - 1].Length; d++)
                    {
                        if (AsderSynth.LspTable[i - 1][d] + MinLspGap <= table[c] && best[i - 1][d] < low)
                        {
                            low = best[i - 1][d];
                            from[i][c] = d;
                        }
                    }

                    best[i][c] = low == double.MaxValue ? low : low + weight * (table[c] - lsp[i]) * (table[c] - lsp[i]);
                }
            }

            var codes = new int[NumLsp];
            codes[NumLsp - 1] = Array.IndexOf(best[NumLsp - 1], best[NumLsp - 1].Min());
            for (int i = NumLsp - 1; i > 0; i--)
                codes[i - 1] = from[i][codes[i]];
            return codes;
        }

        // ------------------------------------------------------------------------
        // The rest.
        // ------------------------------------------------------------------------

        private static ushort[] EncodeSamples(double[] x)
        {
            var numFrames = x.Length / AsderSynth.FrameSamples;
            var words = new ushort[numFrames * AsderSynth.WordsPerFrame];
            var codes = new int[numFrames][];
            var mouths = new double[numFrames * NumSubs][]; // What the chip will use.
            var exact  = new double[numFrames * NumSubs][]; // From the sample.

            var last      = new double[] { 240, 400, 720, 1040, 1520, 1840, 2320, 2640, 3120, 3520 }; // Same as AsderSynth.FirstLsp.
            var lastExact = (double[])last.Clone();

            for (int f = 0; f < numFrames; f++)
            {
                var lsp = new double[NumLsp];
                if (!FindLsp(x, f * AsderSynth.FrameSamples + AsderSynth.FrameSamples - SubSize / 2, lsp))
                    Array.Copy(lastExact, lsp, NumLsp);

                codes[f] = PickLsp(lsp);
                var picked = new double[NumLsp];
                for (int i = 0; i < NumLsp; i++)
                    picked[i] = AsderSynth.LspTable[i][codes[f][i]];

                for (int s = 0; s < NumSubs; s++)
                {
                    mouths[f * NumSubs + s] = GetLpc(last, picked, s);
                    exact [f * NumSubs + s] = GetLpc(lastExact, lsp, s);
                }

                last = picked;
                lastExact = lsp;
            }

            var paths = new List<Path>() { new Path() };

            for (int s = 0; s < mouths.Length; s++)
            {
                var results = paths.ConvertAll(p => EncodeSubframe(x, s, mouths[s], exact[s], p));

                // The same choices from 2 paths end up sounding the same, so only the different ones are useful.
                paths.Clear();
                foreach (var path in results.SelectMany(r => r).OrderBy(r => r.Cost))
                {
                    if (!paths.Exists(o => o.Previous != path.Previous && SameSound(o, path)))
                        paths.Add(path);
                    if (paths.Count == NumPaths)
                        break;
                }
            }

            var subs = new AsderSynth.Subframe[mouths.Length];
            for (var (path, s) = (paths[0], mouths.Length - 1); s >= 0; path = path.Previous, s--)
                subs[s] = path.Sub;

            for (int f = 0; f < numFrames; f++)
            {
                var frame = new AsderSynth.Frame() { Lsp = codes[f] };
                Array.Copy(subs, f * NumSubs, frame.Subframes, 0, NumSubs);
                AsderSynth.WriteFrame(frame, words, f * AsderSynth.WordsPerFrame);
            }

            return words;
        }

        private static double[] GetLpc(double[] from, double[] to, int sub)
        {
            var lsp = new double[NumLsp];
            var lpc = new double[NumLsp + 1];
            for (int i = 0; i < NumLsp; i++)
                lsp[i] = from[i] + (to[i] - from[i]) * (sub + 1) / NumSubs;
            AsderSynth.LspToLpc(lsp, lpc);
            return lpc;
        }

        private static bool SameSound(Path a, Path b)
        {
            for (int i = History - SubSize; i < History; i++)
            {
                if (a.Excitation[i] != b.Excitation[i])
                    return false;
            }
            return true;
        }

        private static List<Path> EncodeSubframe(double[] x, int s, double[] mouth, double[] exact, Path path)
        {
            var start = s * SubSize;

            // Weighting filter.
            Span<double> zeros = stackalloc double[NumLsp + 1];
            Span<double> poles = stackalloc double[NumLsp + 1];
            for (int i = 0; i <= NumLsp; i++)
            {
                zeros[i] = exact[i] * Math.Pow(WeightZeros, i);
                poles[i] = exact[i] * Math.Pow(WeightPoles, i);
            }

            // What the filter does to a single pulse.
            Span<double> h = stackalloc double[SubSize];
            {
                Span<double> y = stackalloc double[SubSize];
                for (int i = 0; i < SubSize; i++)
                {
                    var v = i == 0 ? AsderSynth.InternalStep : 0.0;
                    for (int j = 1; j <= Math.Min(i, NumLsp); j++) v -= mouth[j] * y[i - j];
                    y[i] = v;
                    for (int j = 1; j <= Math.Min(i, NumLsp); j++) v += zeros[j] * y[i - j] - poles[j] * h[i - j];
                    h[i] = v;
                }
            }

            // What is left to do, after the ringing of the last subframes.
            Span<double> target = stackalloc double[SubSize];
            {
                Span<double> ringing = stackalloc double[SubSize];
                Span<double> errors  = stackalloc double[SubSize];
                for (int i = 0; i < SubSize; i++)
                {
                    var r = 0.0;
                    for (int j = 1; j <= NumLsp; j++) r -= mouth[j] * (i >= j ? ringing[i - j] : path.Memory[j - i - 1]);
                    ringing[i] = r;
                    errors[i] = x[start + i] - r;
                    var v = errors[i];
                    for (int j = 1; j <= NumLsp; j++)
                        v += zeros[j] * (i >= j ? errors[i - j] : path.Errors[j - i - 1]) - poles[j] * (i >= j ? target[i - j] : path.Weighted[j - i - 1]);
                    target[i] = v;
                }
            }

            Span<double> backward = stackalloc double[SubSize];
            var energy = 0.0;
            for (int i = 0; i < SubSize; i++)
            {
                for (int j = i; j < SubSize; j++) backward[i] += target[j] * h[j - i];
                energy += target[i] * target[i];
            }

            // The best periods.
            var e = new double[History + SubSize];
            Array.Copy(path.Excitation, e, History);
            var minLag = (s & 1) == 0 || path.Previous == null ? AsderSynth.MinLag : Math.Max(AsderSynth.MinLag, path.Lag - AsderSynth.LagStep);
            var maxLag = (s & 1) == 0 || path.Previous == null ? AsderSynth.MaxLag : Math.Min(AsderSynth.MaxLag, path.Lag + AsderSynth.LagStep - 1);
            Span<double> lagScores = stackalloc double[NumLags];
            Span<int>    lags      = stackalloc int[NumLags];
            var numLags = 0;

            for (int lag = minLag; lag <= maxLag; lag++)
            {
                AsderSynth.RepeatPeriod(e, lag, false);
                double dot = 0.0, power = 1e-3;
                for (int i = 0; i < SubSize; i++)
                {
                    dot += e[History + i] * backward[i];
                    power += e[History + i] * e[History + i];
                }

                var score = dot > 0.0 ? dot * dot / power : 0.0;
                var at = numLags;
                while (at > 0 && score > lagScores[at - 1]) at--;
                if (at >= NumLags) continue;
                numLags = Math.Min(numLags + 1, NumLags);
                for (int i = numLags - 1; i > at; i--) { lagScores[i] = lagScores[i - 1]; lags[i] = lags[i - 1]; }
                lagScores[at] = score;
                lags[at] = lag;
            }

            // The pulses for each one.
            var candidates = new List<Candidate>(NumLags * NumPulses * 2);
            var filtered = new double[SubSize * SubSize]; // Place, sample.
            Span<double> period  = stackalloc double[SubSize];
            Span<double> dots    = stackalloc double[SubSize];
            Span<double> crosses = stackalloc double[SubSize];
            Span<double> powers  = stackalloc double[SubSize];
            var lastWhole = -1;

            for (int l = 0; l < numLags; l++)
            {
                var lag = lags[l];
                var whole = Math.Min(lag / 3, SubSize);

                AsderSynth.RepeatPeriod(e, lag, false);
                double periodDot = 0.0, periodPower = 0.0;
                for (int i = 0; i < SubSize; i++)
                {
                    var v = 0.0;
                    for (int j = 0; j <= i; j++) v += e[History + j] * h[i - j];
                    period[i] = v;
                    periodDot += v * target[i];
                    periodPower += v * v;
                }

                if (whole != lastWhole)
                {
                    lastWhole = whole;
                    Array.Clear(filtered, 0, filtered.Length);
                    for (int p = 0; p < SubSize; p++)
                    {
                        for (int q = p; q < SubSize; q += whole)
                            for (int i = q; i < SubSize; i++) filtered[p * SubSize + i] += h[i - q];

                        dots[p] = powers[p] = 0.0;
                        for (int i = p; i < SubSize; i++)
                        {
                            var v = filtered[p * SubSize + i];
                            dots[p] += v * target[i];
                            powers[p] += v * v;
                        }
                    }
                }

                for (int p = 0; p < SubSize; p++)
                {
                    crosses[p] = 0.0;
                    for (int i = p; i < SubSize; i++) crosses[p] += filtered[p * SubSize + i] * period[i];
                }

                AddPulses(candidates, lag, energy, periodDot, periodPower, filtered, dots, powers, crosses);
            }

            candidates.Sort((a, b) => a.Error.CompareTo(b.Error));

            // The chip plays the best ones.
            var level = 0.0;
            for (int i = 0; i < SubSize; i++) level += x[start + i] * x[start + i];
            var scale = 1.0 / (level + SubSize * 4.0);

            var results = new List<Path>(NumFinalists);
            var output = new double[SubSize];

            for (int i = 0; i < Math.Min(candidates.Count, NumFinalists); i++)
            {
                var c = candidates[i];
                var next = new Path() { Previous = path, Lag = c.Lag, Cost = path.Cost };
                next.Sub = new AsderSynth.Subframe() { Lag = c.Lag, Pair = c.Pair, Odd = c.Odd, Sign1 = c.Sign1, Sign2 = c.Sign2, PeriodVolume = c.PeriodVolume, PulseVolume = c.PulseVolume };
                Array.Copy(path.Excitation, next.Excitation, History);
                Array.Copy(path.Memory, next.Memory, NumLsp);
                Array.Copy(path.Errors, next.Errors, NumLsp);
                Array.Copy(path.Weighted, next.Weighted, NumLsp);
                AsderSynth.PlaySubframe(next.Excitation, mouth, next.Memory, next.Sub, output, 0);

                var sum = 0.0;
                for (int j = 0; j < SubSize; j++)
                {
                    var err = x[start + j] - output[j];
                    var v = err;
                    for (int k = 1; k <= NumLsp; k++) v += zeros[k] * next.Errors[k - 1] - poles[k] * next.Weighted[k - 1];
                    for (int k = NumLsp - 1; k > 0; k--) { next.Errors[k] = next.Errors[k - 1]; next.Weighted[k] = next.Weighted[k - 1]; }
                    next.Errors[0] = err;
                    next.Weighted[0] = v;
                    sum += v * v;
                }

                next.Cost += sum * scale;
                results.Add(next);
            }

            return results;
        }

        private static void AddPulses(List<Candidate> candidates, int lag, double energy, double periodDot, double periodPower, double[] filtered, Span<double> dots, Span<double> powers, Span<double> crosses)
        {
            Span<double> gains = stackalloc double[NumPulses];
            Span<int>    picks = stackalloc int[NumPulses]; // First place, second place, sign of the second one.
            var numPicks = 0;

            for (int p = 0; p < SubSize; p++)
            {
                for (int q = p + 2; q < SubSize; q += 2)
                {
                    var shared = 0.0;
                    for (int i = q; i < SubSize; i++) shared += filtered[p * SubSize + i] * filtered[q * SubSize + i];

                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        // The best volumes for both parts, without rounding. The sign of the pair is the one that needs a positive volume.
                        var dot   = dots[p] + sign * dots[q];
                        var cross = crosses[p] + sign * crosses[q];
                        var power = powers[p] + powers[q] + 2.0 * sign * shared;
                        var det   = periodPower * power - cross * cross;
                        double gain;

                        if (det > periodPower * power * 1e-6 && periodDot * power - dot * cross > 0.0)
                            gain = (periodPower * dot * dot - 2.0 * cross * dot * periodDot + power * periodDot * periodDot) / det;
                        else
                            gain = dot * dot / (power + 1e-9);

                        if (numPicks == NumPulses && gain <= gains[NumPulses - 1])
                            continue;

                        var at = Math.Min(numPicks, NumPulses - 1);
                        numPicks = Math.Min(numPicks + 1, NumPulses);
                        for (; at > 0 && gain > gains[at - 1]; at--) { gains[at] = gains[at - 1]; picks[at] = picks[at - 1]; }
                        gains[at] = gain;
                        picks[at] = (p << 16) | (q << 8) | (sign > 0 ? 1 : 0);
                    }
                }
            }

            for (int i = 0; i < numPicks; i++)
            {
                var p     = picks[i] >> 16;
                var q     = (picks[i] >> 8) & 0xff;
                var sign  = (picks[i] & 1) != 0 ? 1 : -1;
                var dot   = dots[p] + sign * dots[q];
                var cross = crosses[p] + sign * crosses[q];
                var power = powers[p] + powers[q];
                for (int j = q; j < SubSize; j++) power += 2.0 * sign * filtered[p * SubSize + j] * filtered[q * SubSize + j];

                var best = new Candidate() { Error = double.MaxValue };

                for (int flip = -1; flip <= 1; flip += 2)
                {
                    for (int g = 0; g < 16; g++)
                    {
                        var a = g * AsderSynth.PeriodVolumeStep;
                        var error1 = energy - 2.0 * a * periodDot + a * a * periodPower;

                        for (int c = 0; c <= AsderSynth.MaxPulseVolumeMeasured; c++)
                        {
                            var b = flip * AsderSynth.PulseVolumes[c] / AsderSynth.InternalStep;
                            var error = error1 - 2.0 * b * dot + b * b * power + 2.0 * a * b * cross;

                            if (error < best.Error)
                                best = new Candidate() { Error = error, Lag = lag, Sign1 = flip, Sign2 = flip * sign, PeriodVolume = g, PulseVolume = c };
                        }
                    }
                }

                var first  = p >> 1;
                var second = q >> 1;
                best.Odd  = p & 1;
                best.Pair = second - first - 1;
                for (int j = 0; j < first; j++) best.Pair += 29 - j;
                candidates.Add(best);
            }
        }
    }
}
