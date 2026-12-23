using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : what all the chips in C# need to sound like the ones of the native emulator.
    //
    // The same as Blip_Buffer, the library of NesSndEmu : a change of level is added as a step without aliasing, with the
    // same treble EQ, and the sum of all the steps is the sound.
    // ------------------------------------------------------------------------------------
    public sealed class BandLimitedKernel
    {
        public const int NumPhases = 64;  // Same as blip_res.
        public const int Width     = 16;  // Same as blip_high_quality.

        public readonly int NumTaps;

        private readonly float[][] taps;

        // All the chips use the same few settings, so each kernel is only computed once.
        private static readonly Dictionary<(int, float, int), BandLimitedKernel> kernels = new Dictionary<(int, float, int), BandLimitedKernel>();

        public static BandLimitedKernel Get(int sampleRate, float trebleDb, int rolloffFreq)
        {
            lock (kernels)
            {
                var key = (sampleRate, trebleDb, rolloffFreq);

                if (!kernels.TryGetValue(key, out var kernel))
                {
                    // The mixer has a slider for the treble, don't keep every position of it.
                    if (kernels.Count >= 64)
                        kernels.Clear();

                    kernel = new BandLimitedKernel(sampleRate, trebleDb, rolloffFreq);
                    kernels.Add(key, kernel);
                }

                return kernel;
            }
        }

        // Same as Blip_Synth::treble_eq (blip_eq_t + gen_sinc + half hamming window).
        private BandLimitedKernel(int sampleRate, float trebleDb, int rolloffFreq)
        {
            var halfSize = NumPhases / 2 * (Width - 1);
            var half = new double[halfSize];

            var oversample = NumPhases * 2.25 / halfSize + 0.85;
            var halfRate = sampleRate * 0.5;
            var cutoff = rolloffFreq * oversample / halfRate;

            GenSinc(half, halfSize, NumPhases * oversample, trebleDb, cutoff);

            var toFraction = Math.PI / (halfSize - 1);
            for (int i = 0; i < halfSize; i++)
                half[i] *= 0.54 - 0.46 * Math.Cos(i * toFraction);

            // Full symmetric impulse, 64 points per output sample.
            var full = new double[halfSize * 2];
            for (int i = 0; i < halfSize; i++)
            {
                full[i] = half[i];
                full[halfSize * 2 - 1 - i] = half[i];
            }

            var total = 0.0;
            for (int i = 0; i < full.Length; i++)
                total += full[i];

            // Integrate the impulse over each output sample, for each of the 64 phases.
            NumTaps = full.Length / NumPhases + 1;
            taps = new float[NumPhases][];
            for (int p = 0; p < NumPhases; p++)
            {
                var k = new float[NumTaps];
                for (int t = 0; t < NumTaps; t++)
                {
                    var sum = 0.0;
                    for (int j = t * NumPhases - p; j < t * NumPhases - p + NumPhases; j++)
                    {
                        if (j >= 0 && j < full.Length)
                            sum += full[j];
                    }
                    k[t] = (float)(sum / total);
                }
                taps[p] = k;
            }
        }

        private static void GenSinc(double[] output, int count, double oversample, double treble, double cutoff)
        {
            cutoff = Math.Min(cutoff, 0.999);
            treble = Utils.Clamp(treble, -300.0, 5.0);

            const double maxh = 4096.0;
            var rolloff = Math.Pow(10.0, 1.0 / (maxh * 20.0) * treble / (1.0 - cutoff));
            var powAN = Math.Pow(rolloff, maxh - maxh * cutoff);
            var toAngle = Math.PI / 2 / maxh / oversample;

            for (int i = 0; i < count; i++)
            {
                var angle = ((i - count) * 2 + 1) * toAngle;
                var c = rolloff * Math.Cos((maxh - 1.0) * angle) - Math.Cos(maxh * angle);
                var cosNcAngle = Math.Cos(maxh * cutoff * angle);
                var cosNc1Angle = Math.Cos((maxh * cutoff - 1.0) * angle);
                var cosAngle = Math.Cos(angle);

                c = c * powAN - rolloff * cosNc1Angle + cosNcAngle;
                var d = 1.0 + rolloff * (rolloff - cosAngle - cosAngle);
                var b = 2.0 - cosAngle - cosAngle;
                var a = 1.0 - cosAngle - cosNcAngle + cosNc1Angle;

                output[i] = (a * d + c * b) / (b * d);
            }
        }

        // Adds a step to a buffer of level changes. "position" is in samples.
        public void AddStep(float[] buffer, double position, float delta)
        {
            position = Math.Max(position, 0.0);

            var idx = (int)position;
            var phase = Math.Min((int)((position - idx) * NumPhases), NumPhases - 1);
            var k = taps[phase];

            idx = Math.Min(idx, buffer.Length - NumTaps);

            for (int i = 0; i < k.Length; i++)
                buffer[idx + i] += delta * k[i];
        }

        // After a frame of "numSamples", moves what is left of its last steps to the start of the next one.
        public void NextFrame(float[] buffer, int numSamples)
        {
            var tail = NumTaps + 1;
            Array.Copy(buffer, numSamples, buffer, 0, tail);
            Array.Clear(buffer, tail, buffer.Length - tail);
        }

        // How much of the output is lost in each sample, same as Blip_Buffer::bass_freq.
        public static double GetBassLeak(int sampleRate, int freq)
        {
            if (freq <= 0)
                return 0.0;

            var shift = 13;
            long f = ((long)freq << 16) / sampleRate;
            while ((f >>= 1) != 0 && --shift != 0) { }

            return 1.0 / (1L << shift);
        }
    }

    // The samples of a chip, that wait until they are mixed with the ones of the native emulator.
    public class SampleFifo
    {
        private short[] samples = new short[4096];
        private int count;

        public void Clear()
        {
            count = 0;
        }

        public void Reserve(int numSamples)
        {
            if (count + numSamples > samples.Length)
                Array.Resize(ref samples, Math.Max(samples.Length * 2, count + numSamples));
        }

        public void Add(double value)
        {
            samples[count++] = Saturate((int)Math.Round(value));
        }

        public unsafe void MixInto(short* output, int numSamples, bool stereo)
        {
            var n = Math.Min(numSamples, count);

            if (stereo)
            {
                for (int i = 0; i < n; i++)
                {
                    output[i * 2 + 0] = Saturate(output[i * 2 + 0] + samples[i]);
                    output[i * 2 + 1] = Saturate(output[i * 2 + 1] + samples[i]);
                }
            }
            else
            {
                for (int i = 0; i < n; i++)
                    output[i] = Saturate(output[i] + samples[i]);
            }

            Discard(numSamples);
        }

        public void Discard(int numSamples)
        {
            var n = Math.Min(numSamples, count);
            if (n <= 0)
                return;

            count -= n;
            if (count > 0)
                Array.Copy(samples, n, samples, 0, count);
        }

        private static short Saturate(int value) => (short)Utils.Clamp(value, short.MinValue, short.MaxValue);
    }
}
