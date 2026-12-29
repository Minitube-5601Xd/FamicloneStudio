using System;

namespace FamiStudio
{
    // FamicloneStudio : a sample that already exists, played at other notes.
    public class RecordedSound : ISampleSource
    {
        private const double LowestNote  = 40.0;
        private const double HighestNote = 1400.0;

        private readonly double[] wave;
        private readonly double   rate;
        private readonly double   root;
        private readonly bool     sameLength;

        // "rootFreq" is the note that it has now. With "keepLength" the high notes don't get shorter, nor the low ones longer.
        public RecordedSound(short[] samples, double sampleRate, double rootFreq, bool keepLength)
        {
            wave = Array.ConvertAll(samples, s => s / 32768.0);
            rate = sampleRate;
            root = rootFreq;
            sameLength = keepLength;
        }

        public double MinLoopDuration => 0.25;

        public double GetDuration(double freq) => wave.Length / rate * (sameLength ? 1.0 : root / freq);

        public double[] Render(double freq, double outRate, int length, double maxFreq = 0.0)
        {
            var ratio  = freq / root;
            var source = sameLength ? Stretch(ratio) : wave;
            var step   = ratio * rate / outRate;
            var output = new double[length];

            for (int i = 0; i < length; i++)
                output[i] = Resampling.GetValue(source, i * step, step, false);

            // In case it doesn't fit.
            var fade = Math.Min(length, (int)(outRate * 0.004));
            for (int i = 0; i < fade; i++)
                output[length - 1 - i] *= (double)i / fade;

            Resampling.Normalize(output);
            return output;
        }

        // The part of the sound that repeats the best, with its end mixed into what was before its start.
        public double[] RenderLoop(double outRate, int cycles, int length, double maxFreq = 0.0)
        {
            var period = rate / root;
            var size   = cycles * period;
            var fade   = Math.Min(size * 0.5, rate * 0.05);
            var step   = size / length;
            var start  = FindLoopStart(size, fade);
            var output = new double[length];
            var fadeOut = (int)(fade / step);

            for (int i = 0; i < length; i++)
            {
                output[i] = Resampling.GetValue(wave, start + i * step, step, false);

                var left = length - i;
                if (left <= fadeOut)
                {
                    var w = 1.0 - (double)left / fadeOut;
                    output[i] += (Resampling.GetValue(wave, start - left * step, step, false) - output[i]) * w;
                }
            }

            Resampling.Normalize(output);
            return Resampling.StartAtZero(output);
        }

        private double FindLoopStart(double size, double fade)
        {
            var last = wave.Length - size - 1;
            if (last <= fade)
                return Math.Max(0, Math.Min(fade, last));

            var window = Math.Max(16, (int)Math.Min(rate / root * 2.0, rate * 0.05));
            var best   = fade;
            var bestScore = double.MinValue;
            var peak   = 1e-9;

            foreach (var w in wave)
                peak = Math.Max(peak, Math.Abs(w));

            for (int i = 0; i < 200; i++)
            {
                var a = (int)(fade + (last - fade) * i / 200.0);
                var b = (int)Math.Round(a + size);
                var sab = 0.0;
                var saa = 1e-9;
                var sbb = 1e-9;

                for (int j = 0; j < window && b + j < wave.Length; j++)
                {
                    sab += wave[a + j] * wave[b + j];
                    saa += wave[a + j] * wave[a + j];
                    sbb += wave[b + j] * wave[b + j];
                }

                // The same shape, the same volume, and not the quiet end.
                var level = Math.Sqrt(saa / window) / peak;
                var score = sab / Math.Sqrt(saa * sbb) - Math.Abs(Math.Log2(saa / sbb)) * 0.15 + Math.Min(level, 0.3) * 1.5;
                if (score > bestScore)
                    (bestScore, best) = (score, a);
            }

            return best;
        }

        // Makes it longer or shorter with the same note, by moving small pieces around (WSOLA).
        private double[] Stretch(double ratio)
        {
            if (Math.Abs(ratio - 1.0) < 1e-3)
                return wave;

            var period = rate / root;
            var hop    = (int)Math.Max(rate * 0.012, period);
            var search = (int)Math.Max(rate * 0.004, period * 0.6);
            var output = new double[(int)(wave.Length * ratio) + hop];
            var pos    = 0;

            for (int n = 0; n * hop < output.Length; n++)
            {
                if (n > 0)
                {
                    // It has to continue what is already there.
                    var wanted = pos + hop;
                    var center = (int)(n * hop / ratio);
                    var best   = center;
                    var bestScore = double.MinValue;

                    for (int s = center - search; s <= center + search; s += 1)
                    {
                        var sum  = 0.0;
                        var norm = 1e-9;
                        for (int j = 0; j < hop; j += 2)
                        {
                            var y = At(s + j);
                            sum += At(wanted + j) * y;
                            norm += y * y;
                        }
                        var score = sum / Math.Sqrt(norm);
                        if (score > bestScore)
                            (bestScore, best) = (score, s);
                    }

                    pos = best;
                }

                for (int j = 0; j < hop * 2; j++)
                {
                    var o = n * hop + j;
                    if (o >= output.Length)
                        break;
                    var w = n == 0 && j < hop ? 1.0 : 0.5 - 0.5 * Math.Cos(Math.PI * j / hop);
                    output[o] += At(pos + j) * w;
                }
            }

            return output;

            double At(int i) => i >= 0 && i < wave.Length ? wave[i] : 0.0;
        }

        // The note of a sound, 0 if it doesn't have a clear one. It looks for how long the wave takes to repeat (McLeod's method).
        public static double FindNote(short[] samples, double sampleRate)
        {
            const int Size = 4096;

            if (samples.Length < 512)
                return 0.0;

            // The loudest part. Not the very start, there's often a hit.
            var size  = Math.Min(Size, samples.Length / 2);
            var start = 0;
            var loudest = -1.0;
            for (int s = Math.Min(samples.Length - size * 2, (int)(sampleRate * 0.03)); s + size * 2 <= samples.Length; s += size / 2)
            {
                var sum = 0.0;
                for (int i = 0; i < size * 2; i++)
                    sum += (double)samples[s + i] * samples[s + i];
                if (sum > loudest)
                    (loudest, start) = (sum, s);
            }

            var maxLag = Math.Min(size - 1, (int)(sampleRate / LowestNote));
            var minLag = Math.Max(2, (int)(sampleRate / HighestNote));
            var nsdf   = new double[maxLag + 1];

            for (int lag = 0; lag <= maxLag; lag++)
            {
                var ac = 0.0;
                var m  = 1e-9;
                for (int i = 0; i < size; i++)
                {
                    double a = samples[start + i];
                    double b = samples[start + i + lag];
                    ac += a * b;
                    m  += a * a + b * b;
                }
                nsdf[lag] = 2.0 * ac / m;
            }

            // The first peak that is almost as good as the best one, so that it isn't an octave lower.
            var best = 0.0;
            var lags = new System.Collections.Generic.List<int>();
            for (int lag = 1; lag < maxLag && nsdf[lag] > 0.0; lag++)
                minLag = Math.Max(minLag, lag + 1);
            for (int lag = minLag; lag < maxLag; lag++)
            {
                if (nsdf[lag] > 0.0 && nsdf[lag] >= nsdf[lag - 1] && nsdf[lag] > nsdf[lag + 1])
                {
                    lags.Add(lag);
                    best = Math.Max(best, nsdf[lag]);
                }
            }

            if (best < 0.5)
                return 0.0;

            var peak = lags.Find(l => nsdf[l] >= best * 0.9);
            var (y0, y1, y2) = (nsdf[peak - 1], nsdf[peak], nsdf[peak + 1]);
            var shift = Math.Abs(y0 - 2.0 * y1 + y2) > 1e-12 ? 0.5 * (y0 - y2) / (y0 - 2.0 * y1 + y2) : 0.0;

            return sampleRate / (peak + shift);
        }
    }
}
