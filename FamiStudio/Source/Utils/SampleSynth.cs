using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace FamiStudio
{
    public enum SynthParam
    {
        Wave,           // See SynthWave.
        Wave2,
        Mix2,           // How much of the second wave, in %.
        Interval2,      // In semitones.
        Detune2,        // In cents.
        FmAmount,
        FmRatio,        // The modulator goes this many times faster.
        FmDecay,        // The times go from 0 to 100, see "GetMilliseconds".
        Noise,
        NoiseDecay,     // 0 = it stays.
        Cutoff,         // 100 = no filter.
        Resonance,
        FilterEnvelope,
        FilterDecay,
        Drive,
        PitchDrop,      // In semitones.
        PitchDecay,
        Vibrato,        // In cents.
        Attack,
        Decay,
        Sustain,
        Release,
        Length,
        LowCut,         // 0 = no filter.
        Count
    }

    public enum SynthWave
    {
        Sine,
        Triangle,
        Saw,
        Square,
        Pulse25,
        Pulse12,
        Organ,
        Drawn,
        Count
    }

    // FamicloneStudio : where the notes of a set of samples come from, see SampleSet.cs. Everything is between -1 and 1.
    public interface ISampleSource
    {
        // Of a note that isn't held. Lower notes can be longer.
        double GetDuration(double freq);

        // Shorter loops than this don't sound right (there's something slow moving in there).
        double MinLoopDuration { get; }

        // "maxFreq" is the highest frequency that the chip can play, 0 if there's no limit.
        double[] Render(double freq, double rate, int length, double maxFreq = 0.0);

        // Exactly "cycles" cycles in "length" samples. The end continues at the start.
        double[] RenderLoop(double rate, int cycles, int length, double maxFreq = 0.0);
    }

    // FamicloneStudio : all the settings of a sound of the sample synth.
    public class SynthPatch
    {
        public readonly record struct ParamInfo(string Key, int Min, int Max, int Default);

        public const int WaveLength = 32;
        public const int WaveMax    = 15;

        private const int MaxMilliseconds = 3000;

        // In the order of SynthParam. The keys are saved in the samples, so they can't change.
        private static readonly ParamInfo[] Infos =
        {
            new ParamInfo("w1",  0, (int)SynthWave.Count - 1, 0),
            new ParamInfo("w2",  0, (int)SynthWave.Count - 1, 0),
            new ParamInfo("mix", 0, 100, 0),
            new ParamInfo("int", -24, 24, 0),
            new ParamInfo("det", 0, 50, 0),
            new ParamInfo("fm",  0, 100, 0),
            new ParamInfo("fmr", 1, 16, 1),
            new ParamInfo("fmd", 0, 100, 0),
            new ParamInfo("noi", 0, 100, 0),
            new ParamInfo("nod", 0, 100, 0),
            new ParamInfo("cut", 0, 100, 100),
            new ParamInfo("res", 0, 100, 0),
            new ParamInfo("fen", -100, 100, 0),
            new ParamInfo("fde", 0, 100, 50),
            new ParamInfo("drv", 0, 100, 0),
            new ParamInfo("pdr", 0, 48, 0),
            new ParamInfo("pde", 0, 100, 30),
            new ParamInfo("vib", 0, 100, 0),
            new ParamInfo("att", 0, 100, 0),
            new ParamInfo("dec", 0, 100, 60),
            new ParamInfo("sus", 0, 100, 0),
            new ParamInfo("rel", 0, 100, 20),
            new ParamInfo("len", 10, 100, 60),
            new ParamInfo("low", 0, 100, 0),
        };

        private readonly int[] values = Infos.Select(i => i.Default).ToArray();

        // One cycle, as drawn by the user.
        public readonly int[] Drawing = Enumerable.Range(0, WaveLength).Select(i => (int)Math.Round((Math.Sin((i + 0.5) * 2.0 * Math.PI / WaveLength) + 1.0) * 7.5)).ToArray();

        public int this[SynthParam p]
        {
            get => values[(int)p];
            set => values[(int)p] = Utils.Clamp(value, Infos[(int)p].Min, Infos[(int)p].Max);
        }

        public static ParamInfo GetInfo(SynthParam p) => Infos[(int)p];

        // Short times need more precision than the long ones.
        public static int GetMilliseconds(int value) => (int)Math.Round(MaxMilliseconds * Math.Pow(value / 100.0, 2.5));

        public double GetSeconds(SynthParam p) => GetMilliseconds(this[p]) / 1000.0;

        public SynthPatch Set(params (SynthParam param, int value)[] list)
        {
            foreach (var (param, value) in list)
                this[param] = value;
            return this;
        }

        public SynthPatch Clone() => Parse(ToString());

        // Only what isn't at its default. "w1=2;cut=50;drw=0123..."
        public override string ToString()
        {
            var parts = new List<string>();

            for (int i = 0; i < Infos.Length; i++)
            {
                if (values[i] != Infos[i].Default)
                    parts.Add($"{Infos[i].Key}={values[i].ToString(CultureInfo.InvariantCulture)}");
            }

            if (this[SynthParam.Wave] == (int)SynthWave.Drawn || this[SynthParam.Wave2] == (int)SynthWave.Drawn)
                parts.Add("drw=" + string.Concat(Drawing.Select(d => d.ToString("x1"))));

            return string.Join(";", parts);
        }

        // Anything that it doesn't know is ignored.
        public static SynthPatch Parse(string text)
        {
            var patch = new SynthPatch();

            foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var equal = part.IndexOf('=');
                if (equal < 0)
                    continue;

                var key   = part.Substring(0, equal);
                var value = part.Substring(equal + 1);
                var idx   = Array.FindIndex(Infos, i => i.Key == key);

                if (idx >= 0 && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                {
                    patch[(SynthParam)idx] = number;
                }
                else if (key == "drw" && value.Length == WaveLength && value.All(Uri.IsHexDigit))
                {
                    for (int i = 0; i < WaveLength; i++)
                        patch.Drawing[i] = Convert.ToInt32(value.Substring(i, 1), 16);
                }
            }

            return patch;
        }
    }

    // FamicloneStudio : turns a patch into samples. Two waves, FM, noise, a filter and the usual envelopes, all of it at 4 times the
    // rate of the sample, so that the FM and the distortion don't add wrong notes.
    public class SampleSynth : ISampleSource
    {
        private const int    Oversampling = 4;
        private const int    TableBits    = 12;
        private const int    TableSize    = 1 << TableBits;
        private const double VibratoRate  = 5.5;
        private const double MiddleC      = 261.63;
        private const double EndFade      = 0.003;

        private readonly SynthPatch patch;

        private static readonly double[] SineTable = Enumerable.Range(0, TableSize).Select(i => Math.Sin(i * 2.0 * Math.PI / TableSize)).ToArray();

        public SampleSynth(SynthPatch p)
        {
            patch = p.Clone();
        }

        public double GetDuration(double freq) => Math.Max(0.02, patch.GetSeconds(SynthParam.Length));

        public double MinLoopDuration
        {
            get
            {
                if (patch[SynthParam.Noise] > 0)
                    return 0.4;
                if (patch[SynthParam.Mix2] > 0 && patch[SynthParam.Detune2] > 0)
                    return 0.3;
                if (patch[SynthParam.Vibrato] > 0)
                    return 0.95 / VibratoRate;
                return 0.0;
            }
        }

        // ------------------------------------------------------------------------
        // The waves. They are made of sines, and only the ones that fit under half the sample rate.
        // ------------------------------------------------------------------------

        // Cosine and sine of the harmonic "k".
        private void GetHarmonic(SynthWave wave, int k, out double a, out double b)
        {
            var w = Math.PI * k;

            a = 0.0;
            b = 0.0;

            switch (wave)
            {
                case SynthWave.Sine:
                    b = k == 1 ? 1.0 : 0.0;
                    break;
                case SynthWave.Triangle:
                    b = (k & 1) != 0 ? 8.0 / (w * w) * ((k & 2) != 0 ? -1.0 : 1.0) : 0.0;
                    break;
                case SynthWave.Saw:
                    b = 2.0 / w * ((k & 1) != 0 ? 1.0 : -1.0);
                    break;
                case SynthWave.Square:
                case SynthWave.Pulse25:
                case SynthWave.Pulse12:
                    var duty = wave == SynthWave.Square ? 0.5 : wave == SynthWave.Pulse25 ? 0.25 : 0.125;
                    a = Math.Sin(2.0 * w * duty) * 2.0 / w;
                    b = (1.0 - Math.Cos(2.0 * w * duty)) * 2.0 / w;
                    break;
                case SynthWave.Organ:
                    b = k switch { 1 => 0.50, 2 => 0.40, 3 => 0.30, 4 => 0.20, 6 => 0.12, 8 => 0.10, _ => 0.0 };
                    break;
                case SynthWave.Drawn:
                    for (int i = 0; i < SynthPatch.WaveLength; i++)
                    {
                        var level = patch.Drawing[i] / 7.5 - 1.0;
                        var t0 = 2.0 * w * i / SynthPatch.WaveLength;
                        var t1 = 2.0 * w * (i + 1) / SynthPatch.WaveLength;
                        a += level * (Math.Sin(t1) - Math.Sin(t0)) / w;
                        b += level * (Math.Cos(t0) - Math.Cos(t1)) / w;
                    }
                    break;
            }
        }

        // One cycle, plus one more value for the interpolation.
        public double[] GetTable(SynthWave wave, int numHarmonics)
        {
            var table = new double[TableSize + 1];

            for (int k = 1; k <= Math.Min(numHarmonics, TableSize / 4); k++)
            {
                GetHarmonic(wave, k, out var a, out var b);
                if (a == 0.0 && b == 0.0)
                    continue;

                for (int i = 0; i < TableSize; i++)
                {
                    var phase = k * i;
                    table[i] += a * SineTable[(phase + TableSize / 4) & (TableSize - 1)] + b * SineTable[phase & (TableSize - 1)];
                }
            }

            table[TableSize] = table[0];
            return table;
        }

        private static double Lookup(double[] table, double phase)
        {
            var pos = (phase - Math.Floor(phase)) * TableSize;
            var idx = Math.Min((int)pos, TableSize - 1);
            return table[idx] + (table[idx + 1] - table[idx]) * (pos - idx);
        }

        // ------------------------------------------------------------------------
        // The synth.
        // ------------------------------------------------------------------------

        public double[] Render(double freq, double rate, int length, double maxFreq = 0.0) => RenderInternal(freq, rate, length, 0, maxFreq);

        public double[] RenderLoop(double rate, int cycles, int length, double maxFreq = 0.0) => RenderInternal(cycles * rate / length, rate, length, cycles, maxFreq);

        private double[] RenderInternal(double freq, double rate, int length, int cycles, double maxFreq)
        {
            var p     = patch;
            var loop  = cycles > 0;
            var fast  = rate * Oversampling;
            var margin = loop ? 0 : Resampling.HalfTaps * Oversampling;
            var count = length * Oversampling + margin;

            // The second wave and the modulator of a loop also need to have whole cycles.
            var ratio2  = Math.Pow(2.0, p[SynthParam.Interval2] / 12.0 + p[SynthParam.Detune2] / 1200.0);
            var ratioFm = (double)p[SynthParam.FmRatio];
            var mix2    = p[SynthParam.Mix2] / 100.0;

            if (loop)
            {
                var plain   = Math.Max(1.0, Math.Round(cycles * Math.Pow(2.0, p[SynthParam.Interval2] / 12.0)));
                var detuned = Math.Max(1.0, Math.Round(cycles * ratio2));
                if (p[SynthParam.Detune2] > 0 && detuned == plain && length / rate > 0.1)
                    detuned++;
                ratio2 = detuned / cycles;
            }

            var table1 = GetTable((SynthWave)p[SynthParam.Wave], Math.Max(1, (int)(0.45 * rate / freq)));
            var table2 = mix2 > 0.0 ? GetTable((SynthWave)p[SynthParam.Wave2], Math.Max(1, (int)(0.45 * rate / (freq * ratio2)))) : null;

            var fmIndex   = 9.0 * Math.Pow(p[SynthParam.FmAmount] / 100.0, 1.7) / (2.0 * Math.PI);
            var fmDecay   = p.GetSeconds(SynthParam.FmDecay);
            var noise     = 1.6 * p[SynthParam.Noise] / 100.0;
            var noiseDecay = p.GetSeconds(SynthParam.NoiseDecay);
            var tone      = noise > 0.0 ? 1.0 - p[SynthParam.Noise] / 100.0 : 1.0;
            var drop      = loop ? 0.0 : p[SynthParam.PitchDrop] / 12.0;
            var dropDecay = Math.Max(0.002, p.GetSeconds(SynthParam.PitchDecay));
            var drive     = 1.0 + 15.0 * Math.Pow(p[SynthParam.Drive] / 100.0, 2.0);
            var driveGain = 1.0 / Math.Tanh(drive);

            // The held note is what's left when everything has decayed.
            if (loop && fmDecay > 0.0)
                fmIndex *= 0.3;

            var vibratoCycles = loop ? Math.Round(VibratoRate * length / rate) : VibratoRate * count / fast;
            var vibratoPhase  = vibratoCycles / count;
            var vibratoDepth  = vibratoCycles > 0.0 ? (Math.Pow(2.0, p[SynthParam.Vibrato] / 1200.0) - 1.0) * freq / fast / (2.0 * Math.PI * vibratoPhase) : 0.0;

            var useFilter   = p[SynthParam.Cutoff] < 100 || (!loop && p[SynthParam.FilterEnvelope] < 0);
            var cutoff      = 40.0 * Math.Pow(500.0, p[SynthParam.Cutoff] / 100.0) * Math.Sqrt(freq / MiddleC);
            var filterEnv   = loop ? 0.0 : p[SynthParam.FilterEnvelope] * 0.06;
            var filterDecay = Math.Max(0.002, p.GetSeconds(SynthParam.FilterDecay));
            var damping     = 2.0 - 1.85 * p[SynthParam.Resonance] / 100.0;

            // From 40 Hz to 16 kHz. In a chip that only goes up to 4 kHz, a hi-hat has to be lower or there's nothing left of it.
            var useLowCut = p[SynthParam.LowCut] > 0;
            var lowCut    = Math.Min(40.0 * Math.Pow(400.0, p[SynthParam.LowCut] / 100.0), maxFreq > 0.0 ? maxFreq * 0.5 : fast * 0.2);
            var gLow      = Math.Tan(Math.PI * lowCut / fast);
            var aLow      = 1.0 / (1.0 + gLow * (gLow + 1.4));
            var low1      = 0.0;
            var low2      = 0.0;

            var random = 0x2545f491u;
            var noises = new double[noise > 0.0 ? count : 0];
            for (int i = 0; i < noises.Length; i++)
            {
                random ^= random << 13;
                random ^= random >> 17;
                random ^= random << 5;
                noises[i] = random / 2147483648.0 - 1.0;
            }

            // The filter needs some time to forget how it started, so a loop goes around a few times first.
            var warmUp = loop && (useFilter || useLowCut) ? Utils.DivideAndRoundUp((int)(fast * 0.06), count) * count : 0;
            var output = new double[count];
            var phase  = 0.0;
            var ic1    = 0.0;
            var ic2    = 0.0;
            var g      = 0.0;

            for (int n = -warmUp; n < count; n++)
            {
                var i = n < 0 ? (n + warmUp) % count : n;
                var t = i / fast;

                if (loop)
                    phase = (double)cycles * i / count;

                var ph = phase + (vibratoDepth > 0.0 ? vibratoDepth * (1.0 - Math.Cos(2.0 * Math.PI * vibratoPhase * i)) : 0.0);
                var x  = 0.0;

                if (tone > 0.0)
                {
                    var fm = fmIndex > 0.0 ? fmIndex * (fmDecay > 0.0 && !loop ? Math.Exp(-t / fmDecay) : 1.0) * Lookup(SineTableEx, ph * ratioFm) : 0.0;
                    x = Lookup(table1, ph + fm);
                    if (table2 != null)
                        x = x * (1.0 - mix2 * 0.5) + Lookup(table2, ph * ratio2) * mix2 * 0.5 * (1.0 + mix2);
                    x *= tone;
                }

                if (noise > 0.0)
                    x += noise * noises[i] * (noiseDecay > 0.0 && !loop ? Math.Exp(-t / noiseDecay) : 1.0);

                if (useFilter)
                {
                    if (filterEnv != 0.0 ? (i & 7) == 0 : g == 0.0)
                    {
                        var fc = cutoff * Math.Pow(2.0, filterEnv * (filterEnv > 0.0 ? Math.Exp(-t / filterDecay) : 1.0 - Math.Exp(-t / filterDecay)));
                        g = Math.Tan(Math.PI * Utils.Clamp(fc, 20.0, fast * 0.2) / fast);
                    }

                    var a1 = 1.0 / (1.0 + g * (g + damping));
                    var v3 = x - ic2;
                    var v1 = a1 * (ic1 + g * v3);
                    var v2 = ic2 + g * v1;
                    ic1 = 2.0 * v1 - ic1;
                    ic2 = 2.0 * v2 - ic2;
                    x = v2;
                }

                if (useLowCut)
                {
                    var v3 = x - low2;
                    var v1 = aLow * (low1 + gLow * v3);
                    var v2 = low2 + gLow * v1;
                    low1 = 2.0 * v1 - low1;
                    low2 = 2.0 * v2 - low2;
                    x -= 1.4 * v1 + v2;
                }

                if (p[SynthParam.Drive] > 0)
                    x = Math.Tanh(x * drive) * driveGain;

                if (n >= 0)
                    output[i] = loop ? x : x * GetEnvelope(t, length / rate);

                if (!loop)
                    phase += freq / fast * (drop > 0.0 ? Math.Pow(2.0, drop * Math.Exp(-t / dropDecay)) : 1.0);
            }

            var result = Resampling.Decimate(output, Oversampling, length, loop);
            RemoveDC(result, rate, loop);
            Resampling.Normalize(result);

            return loop ? Resampling.StartAtZero(result) : result;
        }

        private static readonly double[] SineTableEx = SineTable.Append(0.0).ToArray();

        // ------------------------------------------------------------------------
        // One cycle, for the chips that play waves instead of samples. See PolyWaveSet.cs.
        // ------------------------------------------------------------------------

        private const int CycleLength    = 256;
        private const int CycleHarmonics = 64;

        private double[] cycleTable1;
        private double[] cycleTable2;

        // How many times the second wave fits in one cycle. When it doesn't, like a fifth, it goes to the first octave where it does.
        private int GetCycleRatio()
        {
            var ratio = Math.Pow(2.0, patch[SynthParam.Interval2] / 12.0);

            for (int octave = 1; octave <= 4; octave *= 2)
            {
                var whole = Math.Round(ratio * octave);
                if (whole >= 1.0 && Math.Abs(1200.0 * Math.Log2(ratio * octave / whole)) < 25.0)
                    return (int)whole;
            }

            return Math.Max(1, (int)Math.Round(ratio));
        }

        // How fast two waves that aren't in tune move, 0 if there's nothing like that.
        public double GetBeatFrequency(double freq)
        {
            return patch[SynthParam.Mix2] > 0 && patch[SynthParam.Detune2] > 0 ? freq * GetCycleRatio() * (Math.Pow(2.0, patch[SynthParam.Detune2] / 1200.0) - 1.0) : 0.0;
        }

        // In seconds, of what changes the wave and not only its volume. 0 if it's always the same.
        public double GetLongestDecay()
        {
            var time = 0.0;

            if (patch[SynthParam.FmAmount] > 0)
                time = Math.Max(time, patch.GetSeconds(SynthParam.FmDecay));
            if (patch[SynthParam.Noise] > 0)
                time = Math.Max(time, patch.GetSeconds(SynthParam.NoiseDecay));
            if (patch[SynthParam.FilterEnvelope] < 0 || (patch[SynthParam.FilterEnvelope] > 0 && patch[SynthParam.Cutoff] < 100))
                time = Math.Max(time, patch.GetSeconds(SynthParam.FilterDecay));

            return time;
        }

        // The same sound as "Render", stopped at a given moment. The filters are done on the harmonics, so there's nothing to wait for.
        // "levels" has the volume of each harmonic, starting with the constant part (that isn't used). "rms" is how loud it was with all of them.
        public double[] RenderCycle(double decayTime, double detuneTime, double freq, double[] levels, int length, bool held, Random random, out double rms)
        {
            var p         = patch;
            var mix2      = p[SynthParam.Mix2] / 100.0;
            var ratio2    = GetCycleRatio();
            var offset2   = GetBeatFrequency(freq) * detuneTime;
            var fmDecay   = p.GetSeconds(SynthParam.FmDecay);
            var fmIndex   = 9.0 * Math.Pow(p[SynthParam.FmAmount] / 100.0, 1.7) / (2.0 * Math.PI) * (fmDecay > 0.0 ? Math.Max(Math.Exp(-decayTime / fmDecay), held ? 0.3 : 0.0) : 1.0);
            var noiseTime = p.GetSeconds(SynthParam.NoiseDecay);
            var noise     = 1.6 * p[SynthParam.Noise] / 100.0 * (noiseTime > 0.0 ? Math.Exp(-decayTime / noiseTime) : 1.0);
            var tone      = 1.0 - p[SynthParam.Noise] / 100.0;
            var wave      = new double[CycleLength];

            cycleTable1 ??= GetTable((SynthWave)p[SynthParam.Wave],  CycleHarmonics / 2);
            cycleTable2 ??= GetTable((SynthWave)p[SynthParam.Wave2], CycleHarmonics / 2);

            for (int i = 0; i < CycleLength; i++)
            {
                var phase = (double)i / CycleLength;
                var x = Lookup(cycleTable1, phase + fmIndex * Lookup(SineTableEx, phase * p[SynthParam.FmRatio]));
                if (mix2 > 0.0)
                    x = x * (1.0 - mix2 * 0.5) + Lookup(cycleTable2, phase * ratio2 + offset2) * mix2 * 0.5 * (1.0 + mix2);
                wave[i] = x * tone;
            }

            GetHarmonics(wave, CycleHarmonics, out var a, out var b);

            if (noise > 0.0)
            {
                var level = 0.29 * noise * Math.Sqrt(2.0 / (levels.Length - 1));
                for (int k = 1; k < levels.Length; k++)
                {
                    var angle = random.NextDouble() * 2.0 * Math.PI;
                    a[k] += level * Math.Cos(angle);
                    b[k] += level * Math.Sin(angle);
                }
            }

            var filterEnv = p[SynthParam.FilterEnvelope] * 0.06;
            var closed    = Math.Exp(-decayTime / Math.Max(0.002, p.GetSeconds(SynthParam.FilterDecay)));
            var cutoff    = p[SynthParam.Cutoff] < 100 || filterEnv < 0.0 ? 40.0 * Math.Pow(500.0, p[SynthParam.Cutoff] / 100.0) * Math.Sqrt(freq / MiddleC) * Math.Pow(2.0, filterEnv * (filterEnv > 0.0 ? closed : 1.0 - closed)) : 0.0;
            var lowCut    = p[SynthParam.LowCut] > 0 ? Math.Min(40.0 * Math.Pow(400.0, p[SynthParam.LowCut] / 100.0), freq * (levels.Length - 1) * 0.5) : 0.0;
            var damping   = 2.0 - 1.85 * p[SynthParam.Resonance] / 100.0;

            for (int k = 1; k <= CycleHarmonics; k++)
            {
                var h = new Complex(a[k], -b[k]);

                if (cutoff > 0.0)
                {
                    var s = new Complex(0.0, k * freq / Math.Max(20.0, cutoff));
                    h /= s * s + damping * s + 1.0;
                }

                if (lowCut > 0.0)
                {
                    var s = new Complex(0.0, k * freq / lowCut);
                    h *= s * s / (s * s + 1.4 * s + 1.0);
                }

                a[k] = h.Real;
                b[k] = -h.Imaginary;
            }

            if (p[SynthParam.Drive] > 0)
            {
                var drive = 1.0 + 15.0 * Math.Pow(p[SynthParam.Drive] / 100.0, 2.0);
                var gain  = 1.0 / Math.Tanh(drive);

                wave = FromHarmonics(a, b, CycleHarmonics, CycleLength);
                for (int i = 0; i < CycleLength; i++)
                    wave[i] = Math.Tanh(wave[i] * drive) * gain;
                GetHarmonics(wave, CycleHarmonics, out a, out b);
            }

            rms = Math.Sqrt(Enumerable.Range(1, CycleHarmonics).Sum(k => a[k] * a[k] + b[k] * b[k]) * 0.5);

            for (int k = 1; k < levels.Length; k++)
            {
                a[k] *= levels[k];
                b[k] *= levels[k];
            }

            return FromHarmonics(a, b, levels.Length - 1, length);
        }

        private static void GetHarmonics(double[] wave, int count, out double[] a, out double[] b)
        {
            a = new double[count + 1];
            b = new double[count + 1];

            for (int k = 1; k <= count; k++)
            {
                for (int i = 0; i < wave.Length; i++)
                {
                    var phase = k * i * (TableSize / wave.Length);
                    a[k] += wave[i] * SineTable[(phase + TableSize / 4) & (TableSize - 1)];
                    b[k] += wave[i] * SineTable[phase & (TableSize - 1)];
                }

                a[k] *= 2.0 / wave.Length;
                b[k] *= 2.0 / wave.Length;
            }
        }

        private static double[] FromHarmonics(double[] a, double[] b, int count, int length)
        {
            var wave = new double[length];

            for (int k = 1; k <= count; k++)
            {
                for (int i = 0; i < length; i++)
                {
                    var phase = k * i * (TableSize / length);
                    wave[i] += a[k] * SineTable[(phase + TableSize / 4) & (TableSize - 1)] + b[k] * SineTable[phase & (TableSize - 1)];
                }
            }

            return wave;
        }

        // The volume of a sound that plays once.
        public double GetEnvelope(double t, double duration)
        {
            var attack  = patch.GetSeconds(SynthParam.Attack);
            var decay   = patch.GetSeconds(SynthParam.Decay);
            var sustain = patch[SynthParam.Sustain] / 100.0;
            var release = Math.Min(Math.Max(EndFade, patch.GetSeconds(SynthParam.Release)), duration * 0.9);
            var level   = t < attack ? t / attack : sustain + (1.0 - sustain) * Math.Exp(-(t - attack) * 3.0 / Math.Max(0.002, decay));
            var left    = (duration - t) / release;

            return level * Utils.Clamp(left, 0.0, 1.0);
        }

        // The same envelope for the chips with a volume, one value per frame from 0 to 1. The note is held at "sustainFrame".
        public double[] GetFrameEnvelope(double fps, out int sustainFrame)
        {
            var sustain = patch[SynthParam.Sustain] / 100.0;
            var attack  = patch.GetSeconds(SynthParam.Attack);
            var decay   = patch.GetSeconds(SynthParam.Decay);
            var release = patch.GetSeconds(SynthParam.Release);
            var values  = new List<double>();
            var held    = (int)Math.Ceiling((attack + (sustain < 1.0 ? decay * 1.4 : 0.0)) * fps);

            for (int i = 0; i < held; i++)
            {
                var t = (i + 0.5) / fps;
                values.Add(t < attack ? t / attack : sustain + (1.0 - sustain) * Math.Exp(-(t - attack) * 3.0 / Math.Max(0.002, decay)));
            }

            sustainFrame = values.Count;
            values.Add(sustain);

            var numRelease = Math.Max(1, (int)Math.Round(release * fps));
            for (int i = 1; i <= numRelease; i++)
                values.Add(sustain * (numRelease - i) / numRelease);

            return values.ToArray();
        }

        private static void RemoveDC(double[] wave, double rate, bool loop)
        {
            if (loop)
            {
                var mean = wave.Average();
                for (int i = 0; i < wave.Length; i++)
                    wave[i] -= mean;
                return;
            }

            var pole = Math.Exp(-2.0 * Math.PI * 12.0 / rate);
            var last = 0.0;
            var y    = 0.0;

            for (int i = 0; i < wave.Length; i++)
            {
                var x = wave[i];
                y = x - last + pole * y;
                last = x;
                wave[i] = y;
            }
        }

        // ------------------------------------------------------------------------
        // Presets.
        // ------------------------------------------------------------------------

        // "Held" : it makes sense to hold it, so the notes are loops when the chip can do it. The note is the first one of the set.
        public readonly record struct Preset(string Name, bool Held, int FirstNote, int NumNotes, SynthPatch Patch);

        private static SynthPatch Make(SynthWave wave, params (SynthParam, int)[] list) => new SynthPatch().Set(list).Set((SynthParam.Wave, (int)wave));

        private const int C0 = Note.MusicalNoteMin;

        public static readonly Preset[] Presets =
        {
            new Preset("Deep Bass", true, C0 + 12, 24, Make(SynthWave.Triangle, (SynthParam.Wave2, (int)SynthWave.Square), (SynthParam.Mix2, 35), (SynthParam.Cutoff, 52), (SynthParam.Drive, 25), (SynthParam.Decay, 70), (SynthParam.Sustain, 75), (SynthParam.Length, 58))),
            new Preset("Slap Bass", false, C0 + 12, 24, Make(SynthWave.Saw, (SynthParam.FmAmount, 38), (SynthParam.FmDecay, 28), (SynthParam.Cutoff, 42), (SynthParam.Resonance, 35), (SynthParam.FilterEnvelope, 60), (SynthParam.FilterDecay, 32), (SynthParam.Decay, 62), (SynthParam.Sustain, 15), (SynthParam.Length, 58))),
            new Preset("Acid Bass", false, C0 + 12, 24, Make(SynthWave.Saw, (SynthParam.Cutoff, 34), (SynthParam.Resonance, 82), (SynthParam.FilterEnvelope, 66), (SynthParam.FilterDecay, 42), (SynthParam.Drive, 45), (SynthParam.Decay, 70), (SynthParam.Sustain, 40), (SynthParam.Length, 55))),
            new Preset("Reese Bass", true, C0 + 12, 24, Make(SynthWave.Saw, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 100), (SynthParam.Detune2, 28), (SynthParam.Cutoff, 50), (SynthParam.Drive, 30), (SynthParam.Sustain, 100), (SynthParam.Length, 65))),
            new Preset("Organ", true, C0 + 24, 24, Make(SynthWave.Organ, (SynthParam.Sustain, 100), (SynthParam.Length, 60))),
            new Preset("E-Piano", false, C0 + 24, 24, Make(SynthWave.Sine, (SynthParam.FmAmount, 45), (SynthParam.FmRatio, 1), (SynthParam.FmDecay, 52), (SynthParam.Wave2, (int)SynthWave.Sine), (SynthParam.Mix2, 22), (SynthParam.Interval2, 24), (SynthParam.Decay, 84), (SynthParam.Length, 65))),
            new Preset("Piano", false, C0 + 24, 24, Make(SynthWave.Saw, (SynthParam.Wave2, (int)SynthWave.Triangle), (SynthParam.Mix2, 60), (SynthParam.Detune2, 3), (SynthParam.Noise, 4), (SynthParam.NoiseDecay, 14), (SynthParam.Cutoff, 46), (SynthParam.FilterEnvelope, 42), (SynthParam.FilterDecay, 48), (SynthParam.Decay, 82), (SynthParam.Length, 65))),
            new Preset("Bell", false, C0 + 36, 24, Make(SynthWave.Sine, (SynthParam.FmAmount, 40), (SynthParam.FmRatio, 7), (SynthParam.FmDecay, 60), (SynthParam.Wave2, (int)SynthWave.Sine), (SynthParam.Mix2, 40), (SynthParam.Interval2, 19), (SynthParam.Detune2, 6), (SynthParam.Decay, 88), (SynthParam.Length, 70))),
            new Preset("Marimba", false, C0 + 24, 24, Make(SynthWave.Sine, (SynthParam.Wave2, (int)SynthWave.Sine), (SynthParam.Mix2, 30), (SynthParam.Interval2, 24), (SynthParam.FmAmount, 24), (SynthParam.FmRatio, 10), (SynthParam.FmDecay, 14), (SynthParam.Decay, 58), (SynthParam.Length, 52))),
            new Preset("Strings", true, C0 + 24, 24, Make(SynthWave.Saw, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 100), (SynthParam.Detune2, 12), (SynthParam.Vibrato, 6), (SynthParam.Cutoff, 66), (SynthParam.Attack, 42), (SynthParam.Sustain, 90), (SynthParam.Release, 45), (SynthParam.Length, 68))),
            new Preset("Brass", true, C0 + 24, 24, Make(SynthWave.Saw, (SynthParam.FmAmount, 14), (SynthParam.Cutoff, 62), (SynthParam.FilterEnvelope, -30), (SynthParam.FilterDecay, 34), (SynthParam.Drive, 20), (SynthParam.Attack, 26), (SynthParam.Sustain, 85), (SynthParam.Length, 60))),
            new Preset("Flute", true, C0 + 36, 24, Make(SynthWave.Triangle, (SynthParam.Noise, 7), (SynthParam.Vibrato, 14), (SynthParam.Cutoff, 60), (SynthParam.Attack, 32), (SynthParam.Sustain, 95), (SynthParam.Length, 64))),
            new Preset("Choir", true, C0 + 24, 24, Make(SynthWave.Pulse25, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 80), (SynthParam.Detune2, 16), (SynthParam.Vibrato, 12), (SynthParam.Cutoff, 44), (SynthParam.Resonance, 55), (SynthParam.Attack, 46), (SynthParam.Sustain, 95), (SynthParam.Release, 45), (SynthParam.Length, 70))),
            new Preset("Guitar", false, C0 + 12, 36, Make(SynthWave.Pulse12, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 50), (SynthParam.Detune2, 4), (SynthParam.Noise, 5), (SynthParam.NoiseDecay, 12), (SynthParam.Cutoff, 40), (SynthParam.FilterEnvelope, 50), (SynthParam.FilterDecay, 46), (SynthParam.Decay, 78), (SynthParam.Length, 64))),
            new Preset("Power Guitar", true, C0 + 12, 24, Make(SynthWave.Saw, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 90), (SynthParam.Interval2, 7), (SynthParam.Detune2, 5), (SynthParam.Drive, 88), (SynthParam.Cutoff, 72), (SynthParam.Decay, 90), (SynthParam.Sustain, 70), (SynthParam.Length, 72))),
            new Preset("Lead", true, C0 + 24, 24, Make(SynthWave.Square, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 60), (SynthParam.Detune2, 9), (SynthParam.Vibrato, 10), (SynthParam.Cutoff, 80), (SynthParam.Sustain, 90), (SynthParam.Length, 60))),
            new Preset("Orchestra Hit", false, C0 + 24, 12, Make(SynthWave.Saw, (SynthParam.Wave2, (int)SynthWave.Saw), (SynthParam.Mix2, 100), (SynthParam.Interval2, 12), (SynthParam.Detune2, 18), (SynthParam.Noise, 20), (SynthParam.NoiseDecay, 26), (SynthParam.Cutoff, 66), (SynthParam.FilterEnvelope, 30), (SynthParam.Drive, 40), (SynthParam.Decay, 62), (SynthParam.Length, 55))),
            new Preset("Kick", false, C0 + 12, 1, Make(SynthWave.Sine, (SynthParam.PitchDrop, 40), (SynthParam.PitchDecay, 19), (SynthParam.Noise, 6), (SynthParam.NoiseDecay, 9), (SynthParam.Drive, 42), (SynthParam.Decay, 54), (SynthParam.Length, 45))),
            new Preset("Snare", false, C0 + 26, 1, Make(SynthWave.Triangle, (SynthParam.PitchDrop, 14), (SynthParam.PitchDecay, 16), (SynthParam.Noise, 58), (SynthParam.Cutoff, 88), (SynthParam.Drive, 35), (SynthParam.Decay, 46), (SynthParam.Length, 42))),
            new Preset("Clap", false, C0 + 28, 1, Make(SynthWave.Sine, (SynthParam.Noise, 100), (SynthParam.Cutoff, 60), (SynthParam.Resonance, 60), (SynthParam.LowCut, 50), (SynthParam.Decay, 44), (SynthParam.Length, 42))),
            new Preset("Tom", false, C0 + 21, 12, Make(SynthWave.Sine, (SynthParam.PitchDrop, 12), (SynthParam.PitchDecay, 34), (SynthParam.Noise, 8), (SynthParam.NoiseDecay, 12), (SynthParam.Drive, 25), (SynthParam.Decay, 56), (SynthParam.Length, 50))),
            new Preset("Hi-Hat", false, C0 + 42, 1, Make(SynthWave.Square, (SynthParam.FmAmount, 80), (SynthParam.FmRatio, 11), (SynthParam.Noise, 78), (SynthParam.LowCut, 88), (SynthParam.Decay, 24), (SynthParam.Length, 30))),
            new Preset("Crash", false, C0 + 43, 1, Make(SynthWave.Square, (SynthParam.FmAmount, 90), (SynthParam.FmRatio, 13), (SynthParam.Noise, 74), (SynthParam.LowCut, 80), (SynthParam.Decay, 80), (SynthParam.Length, 65))),
            new Preset("Timpani", false, C0 + 12, 12, Make(SynthWave.Sine, (SynthParam.Wave2, (int)SynthWave.Sine), (SynthParam.Mix2, 45), (SynthParam.Interval2, 7), (SynthParam.Detune2, 4), (SynthParam.PitchDrop, 3), (SynthParam.PitchDecay, 26), (SynthParam.Noise, 6), (SynthParam.NoiseDecay, 16), (SynthParam.Drive, 20), (SynthParam.Decay, 76), (SynthParam.Length, 62))),
            new Preset("Zap", false, C0 + 24, 12, Make(SynthWave.Pulse25, (SynthParam.PitchDrop, 48), (SynthParam.PitchDecay, 38), (SynthParam.Resonance, 40), (SynthParam.Cutoff, 84), (SynthParam.Decay, 52), (SynthParam.Length, 45))),
        };

        // A sound that nobody asked for. It starts from a random preset, so most of them are useful.
        public static SynthPatch GetRandom(Random random, out Preset preset)
        {
            preset = Presets[random.Next(Presets.Length)];

            var patch = preset.Patch.Clone();
            var other = Presets[random.Next(Presets.Length)].Patch;

            for (var p = SynthParam.Wave; p < SynthParam.Count; p++)
            {
                var info = SynthPatch.GetInfo(p);
                var dice = random.Next(10);

                if (dice < 3)
                    patch[p] = other[p];
                else if (dice < 6 && p != SynthParam.Wave && p != SynthParam.Wave2 && p != SynthParam.Interval2 && patch[p] != info.Default)
                    patch[p] += (int)((random.NextDouble() - 0.5) * 0.5 * (info.Max - info.Min));
            }

            // These three make it silent, or out of tune.
            patch[SynthParam.Length]    = Math.Max(patch[SynthParam.Length], 30);
            patch[SynthParam.Decay]     = Math.Max(patch[SynthParam.Decay], 25);
            patch[SynthParam.Interval2] = new[] { -12, 0, 0, 0, 7, 12, 19, 24 }[random.Next(8)];

            if (random.Next(4) == 0)
            {
                var step = 0.0;
                for (int i = 0; i < SynthPatch.WaveLength; i++)
                {
                    step += (random.NextDouble() - 0.5) * 9.0;
                    step *= 0.86;
                    patch.Drawing[i] = Utils.Clamp((int)Math.Round(7.5 + step), 0, SynthPatch.WaveMax);
                }
                patch[SynthParam.Wave] = (int)SynthWave.Drawn;
            }

            return patch;
        }
    }

    // FamicloneStudio : whole drum kits, with each drum in the key where the MIDI files have it.
    public static class DrumKits
    {
        public const int FirstMidiNote = 36;
        public const int NumDrums      = 16;

        public static readonly string[] DrumNames =
        {
            "Kick", "Side Stick", "Snare", "Clap", "Snare 2", "Tom 1", "Closed Hat", "Tom 2",
            "Pedal Hat", "Tom 3", "Open Hat", "Tom 4", "Tom 5", "Crash", "Tom 6", "Ride"
        };

        private const string RockTom = "pdr=9;pde=32;noi=14;nod=16;drv=30;dec=57;len=50;";
        private const string ElecTom = "pdr=24;pde=34;drv=15;dec=60;len=52;";
        private const string GameTom = "w1=3;pdr=30;pde=40;dec=48;len=44;";

        // One line per kit : the frequency of each drum, and its patch.
        private static readonly (double freq, string patch)[][] Kits =
        {
            // Rock.
            new[]
            {
                (52.0,  "pdr=34;pde=17;noi=12;nod=12;drv=46;dec=52;len=45"),
                (420.0, "w1=1;w2=0;mix=60;int=9;noi=30;nod=10;low=45;drv=30;dec=24;len=30"),
                (185.0, "w1=1;w2=1;mix=40;int=8;pdr=8;pde=16;noi=56;low=20;drv=40;dec=45;len=43"),
                (900.0, "noi=100;cut=66;res=55;low=55;dec=42;len=42"),
                (215.0, "w1=1;pdr=10;pde=15;noi=66;low=30;drv=55;dec=40;len=40"),
                (82.0,  RockTom),
                (3100.0, "w1=3;fm=75;fmr=11;noi=70;low=88;dec=22;len=30"),
                (98.0,  RockTom),
                (2700.0, "w1=3;fm=75;fmr=11;noi=66;low=86;dec=16;len=26"),
                (117.0, RockTom),
                (3100.0, "w1=3;fm=75;fmr=11;noi=70;low=86;dec=58;len=50"),
                (139.0, RockTom),
                (165.0, RockTom),
                (2900.0, "w1=3;fm=90;fmr=13;noi=74;low=76;dec=82;len=66"),
                (196.0, RockTom),
                (3500.0, "w1=3;fm=62;fmr=7;w2=0;mix=40;int=5;noi=40;low=84;dec=76;len=62"),
            },
            // Electro.
            new[]
            {
                (46.0,  "pdr=36;pde=20;drv=22;noi=3;nod=6;dec=66;len=57"),
                (1700.0, "w1=1;w2=0;mix=70;int=-9;dec=16;len=26"),
                (180.0, "w1=0;w2=0;mix=70;int=7;pdr=5;pde=12;noi=48;low=36;dec=38;len=40"),
                (1000.0, "noi=100;cut=62;res=72;low=58;dec=46;len=46"),
                (240.0, "w1=0;pdr=12;pde=12;noi=60;low=48;dec=34;len=36"),
                (70.0,  ElecTom),
                (4200.0, "w1=3;fm=45;fmr=3;noi=45;low=92;dec=18;len=28"),
                (88.0,  ElecTom),
                (3600.0, "w1=3;fm=45;fmr=3;noi=45;low=90;dec=13;len=24"),
                (110.0, ElecTom),
                (4200.0, "w1=3;fm=45;fmr=3;noi=45;low=90;dec=60;len=52"),
                (139.0, ElecTom),
                (165.0, ElecTom),
                (3800.0, "w1=3;fm=60;fmr=5;noi=66;low=82;dec=84;len=66"),
                (208.0, ElecTom),
                (587.0, "w1=3;w2=3;mix=100;int=7;det=30;cut=72;res=20;low=52;dec=52;len=48"), // The cowbell of these machines, there's no ride like it.
            },
            // Arcade.
            new[]
            {
                (60.0,  "w1=1;pdr=48;pde=16;drv=60;dec=40;len=36"),
                (760.0, "w1=4;dec=12;len=22"),
                (240.0, "w1=3;pdr=18;pde=14;noi=70;dec=34;len=36"),
                (700.0, "noi=100;cut=70;res=30;low=40;dec=30;len=34"),
                (330.0, "w1=4;pdr=30;pde=18;noi=60;dec=32;len=36"),
                (98.0,  GameTom),
                (2400.0, "w1=5;noi=88;low=78;dec=14;len=24"),
                (123.0, GameTom),
                (2100.0, "w1=5;noi=88;low=76;dec=10;len=20"),
                (147.0, GameTom),
                (2400.0, "w1=5;noi=88;low=76;dec=44;len=42"),
                (185.0, GameTom),
                (220.0, GameTom),
                (1500.0, "w1=5;fm=60;fmr=9;noi=82;low=60;dec=66;len=56"),
                (262.0, GameTom),
                (1100.0, "w1=4;w2=4;mix=100;int=6;fm=40;fmr=5;noi=25;low=70;dec=56;len=50"),
            },
        };

        public static int Count => Kits.Length;

        public static (string name, ISampleSource source, double freq)[] Get(int kit)
        {
            return Kits[kit].Select((d, i) => (DrumNames[i], (ISampleSource)new SampleSynth(SynthPatch.Parse(d.patch)), d.freq)).ToArray();
        }
    }

    // FamicloneStudio : resampling with a windowed sinc, better (and slower) than the one in WaveUtils. Loops can go around.
    public static class Resampling
    {
        public const int HalfTaps = 24;

        private static double Kernel(double x, double cutoff, double radius)
        {
            if (Math.Abs(x) >= radius)
                return 0.0;

            var w = 0.42 + 0.5 * Math.Cos(Math.PI * x / radius) + 0.08 * Math.Cos(2.0 * Math.PI * x / radius);
            var s = Math.Abs(x) < 1e-9 ? 1.0 : Math.Sin(Math.PI * cutoff * x) / (Math.PI * cutoff * x);
            return w * s * cutoff;
        }

        // The value at a position between two samples. "step" is the distance to the next one : more than 1 needs a filter.
        public static double GetValue(double[] wave, double position, double step, bool loop)
        {
            var cutoff = 0.94 * Math.Min(1.0, 1.0 / step);
            var radius = HalfTaps * Math.Max(1.0, step);
            var start  = (int)Math.Ceiling(position - radius);
            var end    = (int)Math.Floor(position + radius);
            var sum    = 0.0;

            for (int i = start; i <= end; i++)
            {
                if (loop)
                    sum += wave[((i % wave.Length) + wave.Length) % wave.Length] * Kernel(i - position, cutoff, radius);
                else if (i >= 0 && i < wave.Length)
                    sum += wave[i] * Kernel(i - position, cutoff, radius);
            }

            return sum;
        }

        public static double[] Decimate(double[] wave, int factor, int length, bool loop)
        {
            var kernel = new double[HalfTaps * factor * 2 + 1];
            for (int i = 0; i < kernel.Length; i++)
                kernel[i] = Kernel(i - HalfTaps * factor, 0.92 / factor, HalfTaps * factor);

            var output = new double[length];

            for (int n = 0; n < length; n++)
            {
                var sum = 0.0;
                var pos = n * factor - HalfTaps * factor;

                for (int i = 0; i < kernel.Length; i++, pos++)
                {
                    if (loop)
                        sum += wave[((pos % wave.Length) + wave.Length) % wave.Length] * kernel[i];
                    else if (pos >= 0 && pos < wave.Length)
                        sum += wave[pos] * kernel[i];
                }

                output[n] = sum;
            }

            return output;
        }

        // Takes away what a chip with a lower rate can't play.
        public static double[] LowPass(double[] wave, double step, bool loop)
        {
            var radius = (int)(HalfTaps * step);
            var kernel = new double[radius * 2 + 1];
            for (int i = 0; i < kernel.Length; i++)
                kernel[i] = Kernel(i - radius, 0.94 / step, HalfTaps * step);

            var output = new double[wave.Length];

            for (int n = 0; n < wave.Length; n++)
            {
                var sum = 0.0;

                for (int i = 0, pos = n - radius; i < kernel.Length; i++, pos++)
                {
                    if (loop)
                        sum += wave[((pos % wave.Length) + wave.Length) % wave.Length] * kernel[i];
                    else if (pos >= 0 && pos < wave.Length)
                        sum += wave[pos] * kernel[i];
                }

                output[n] = sum;
            }

            return output;
        }

        // "wave" goes "times" times into "length" samples.
        public static double[] ResampleLoop(double[] wave, int times, int length)
        {
            var step   = (double)wave.Length * times / length;
            var output = new double[length];

            for (int i = 0; i < length; i++)
                output[i] = GetValue(wave, i * step, step, true);

            return output;
        }

        public static void Normalize(double[] wave)
        {
            var peak = 0.0;
            foreach (var w in wave)
                peak = Math.Max(peak, Math.Abs(w));

            if (peak < 1e-6)
                return;

            for (int i = 0; i < wave.Length; i++)
                wave[i] /= peak;
        }

        // The same loop, but it starts where the wave goes up through the middle. No click when the note starts.
        public static double[] StartAtZero(double[] wave)
        {
            var best  = 0;
            var error = double.MaxValue;

            for (int i = 0; i < wave.Length; i++)
            {
                var last = wave[(i + wave.Length - 1) % wave.Length];
                if (last <= 0.0 && wave[i] >= 0.0 && Math.Max(-last, wave[i]) < error)
                {
                    error = Math.Max(-last, wave[i]);
                    best  = i;
                }
            }

            return wave.Skip(best).Concat(wave.Take(best)).ToArray();
        }
    }
}
