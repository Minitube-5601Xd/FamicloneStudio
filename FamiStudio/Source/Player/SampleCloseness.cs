using System;

namespace FamiStudio
{
    // FamicloneStudio : how close a sample sounds to the original after going through a chip, from 0 to 100.
    //
    // It splits both sounds in moments of 5 ms and 30 bands of frequency, spaced like the ear does it, and gets how loud each one is. The
    // score is how much the 2 pictures have in common : what is in both, divided by what is in any of them. So it's 100 for the same sound
    // and 0 for silence. The volume of the chip and its delay don't count. It's a measurement, not an opinion : a speech chip that is
    // easy to understand can have a low score, because it makes a voice of its own.
    public class SampleCloseness
    {
        private const int    NumBands   = 30;
        private const int    FftBits    = 11;
        private const int    FftSize    = 1 << FftBits;
        private const double Window     = 0.032;
        private const double Hop        = 0.005;
        private const double LowestHz   = 80.0;
        private const double HighestHz  = 14000.0;
        private const double LoudnessPower = 0.3; // 10 dB more is twice as loud.
        private const double RangeDb   = 45.0;    // What is quieter than this next to the loudest part can't be heard behind it.
        private const int    MaxLag     = 30;     // In moments. The slowest chip starts 37 ms after the note.
        private const int    MinLag     = -4;
        private const int    TailLength = 10;

        private readonly float[][] original;

        public SampleCloseness(short[] wave, double rate)
        {
            original = GetBands(wave, rate);
        }

        public float GetScore(short[] wave, double rate)
        {
            var bands = GetBands(wave, rate);
            var best = 0.0;

            for (int lag = MinLag; lag <= MaxLag; lag++)
                best = Math.Max(best, GetOverlap(bands, lag));

            return (float)(100.0 * best);
        }

        private double GetOverlap(float[][] bands, int lag)
        {
            var silence = new float[NumBands];

            float[] Get(float[][] frames, int i) => i >= 0 && i < frames.Length ? frames[i] : silence;

            // The same loudness for both.
            var sumX = 0.0;
            var sumY = 0.0;
            for (int i = 0; i < original.Length + TailLength; i++)
            {
                var x = Get(original, i);
                var y = Get(bands, i + lag);
                for (int b = 0; b < NumBands; b++)
                {
                    sumX += x[b];
                    sumY += y[b];
                }
            }

            if (sumX <= 0.0 || sumY <= 0.0)
                return 0.0;

            var gain   = sumX / sumY;
            var common = 0.0;
            var all    = 0.0;
            for (int i = 0; i < original.Length + TailLength; i++)
            {
                var x = Get(original, i);
                var y = Get(bands, i + lag);
                for (int b = 0; b < NumBands; b++)
                {
                    common += Math.Min(x[b], y[b] * gain);
                    all    += Math.Max(x[b], y[b] * gain);
                }
            }

            return common / all;
        }

        private static float[][] GetBands(short[] wave, double rate)
        {
            var size   = Math.Min(FftSize, (int)(Window * rate));
            var window = new double[size];
            var power  = 0.0;
            for (int i = 0; i < size; i++)
            {
                window[i] = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * (i + 0.5) / size);
                power += window[i] * window[i];
            }

            static double ToMel(double hz) => Math.Log(1.0 + hz / 700.0);
            static double ToHz(double mel) => (Math.Exp(mel) - 1.0) * 700.0;

            var edges = new int[NumBands + 1];
            for (int i = 0; i <= NumBands; i++)
                edges[i] = Math.Min(FftSize / 2, (int)Math.Round(ToHz(Utils.Lerp((float)ToMel(LowestHz), (float)ToMel(HighestHz), i / (float)NumBands)) * FftSize / rate));

            var frames = new float[(int)(wave.Length / (Hop * rate)) + 1][];
            var loudest = 0.0f;
            var re = new double[FftSize];
            var im = new double[FftSize];

            for (int f = 0; f < frames.Length; f++)
            {
                var start = (int)Math.Round(f * Hop * rate) - size / 2;
                Array.Clear(re);
                Array.Clear(im);
                for (int i = 0; i < size; i++)
                    re[i] = start + i >= 0 && start + i < wave.Length ? wave[start + i] / 32768.0 * window[i] : 0.0;

                Fft(re, im);

                frames[f] = new float[NumBands];
                for (int b = 0; b < NumBands; b++)
                {
                    var sum = 0.0;
                    for (int i = edges[b]; i < Math.Max(edges[b] + 1, edges[b + 1]); i++)
                        sum += re[i] * re[i] + im[i] * im[i];
                    frames[f][b] = (float)Math.Pow(sum / (power * rate), LoudnessPower);
                    loudest = Math.Max(loudest, frames[f][b]);
                }
            }

            var floor = loudest * (float)Math.Pow(10.0, -RangeDb / 10.0 * LoudnessPower);
            foreach (var frame in frames)
            {
                for (int b = 0; b < NumBands; b++)
                    frame[b] = Math.Max(0.0f, frame[b] - floor);
            }

            return frames;
        }

        private static readonly double[] cosTable = CreateTable(Math.Cos);
        private static readonly double[] sinTable = CreateTable(Math.Sin);

        private static double[] CreateTable(Func<double, double> func)
        {
            var table = new double[FftSize / 2];
            for (int i = 0; i < table.Length; i++)
                table[i] = func(2.0 * Math.PI * i / FftSize);
            return table;
        }

        private static void Fft(double[] re, double[] im)
        {
            for (int i = 1, j = 0; i < FftSize; i++)
            {
                var bit = FftSize >> 1;
                for (; (j & bit) != 0; bit >>= 1)
                    j ^= bit;
                j ^= bit;

                if (i < j)
                {
                    (re[i], re[j]) = (re[j], re[i]);
                    (im[i], im[j]) = (im[j], im[i]);
                }
            }

            for (int len = 2; len <= FftSize; len <<= 1)
            {
                var half = len / 2;
                var step = FftSize / len;

                for (int i = 0; i < FftSize; i += len)
                {
                    for (int k = 0; k < half; k++)
                    {
                        var c = cosTable[k * step];
                        var s = sinTable[k * step];
                        var a = i + k;
                        var b = a + half;
                        var x = re[b] * c + im[b] * s;
                        var y = im[b] * c - re[b] * s;
                        re[b] = re[a] - x;
                        im[b] = im[a] - y;
                        re[a] += x;
                        im[a] += y;
                    }
                }
            }
        }
    }
}
