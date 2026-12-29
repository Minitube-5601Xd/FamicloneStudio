using System;
using System.Collections.Generic;
using System.Linq;

namespace FamiStudio
{
    // FamicloneStudio : an instrument for the wave voices of the DPCM polyphony, from a sound of the sample synth.
    //
    // There are no samples in it. It has up to 16 waves of one cycle, how long each one lasts, and the envelopes of the volume, the
    // arpeggio (for the sounds that drop) and the pitch (for the vibrato), so it plays every note and it can be edited like any other.
    //
    // The synth gives one wave per frame. The ones that look alike are joined until they fit. What keeps moving in a held note, like two
    // waves that aren't in tune or the noise, is a loop of waves.
    public class PolyWaveSet
    {
        public const string Tag = "synth:waves";

        public const int MaxWaves = 16;

        private const int    MaxRepeat   = 63;
        private const int    MaxMoving   = 180; // Frames until the sound stops changing.
        private const int    MaxHold     = 192;
        private const double SameWave    = 0.0005; // Less than what is lost by having only 32 levels.
        private const double DecayFrames = 3.5;
        private const double VibratoRate = 5.5;

        public static readonly SampleOnChips.Way Way = new SampleOnChips.Way(ExpansionType.PolyDpcm, ChannelType.PolyDpcm1, false);

        // What goes in the instrument.
        public readonly List<byte[]> Waves  = new List<byte[]>();
        public readonly List<int>    Frames = new List<int>();
        public int   LoopWave { get; private set; } = -1;
        public int   HoldFrame { get; private set; } = -1; // Of the volume. -1 if the sound plays once.
        public int[] Volumes { get; private set; }
        public int[] Arpeggio { get; private set; }
        public int[] Pitches { get; private set; }

        public bool   Held => HoldFrame >= 0;
        public double Seconds => Volumes.Length / fps;
        public int    Size => Waves.Count * PolyDpcmMixer.WaveLength;

        private readonly SynthPatch  patch;
        private readonly SampleSynth synth;
        private readonly double      fps;
        private readonly double      freq;
        private readonly double[]    harmonics;

        // The waves are the same in every note, so the range decides how bright they are : the mixer can't play anything over 2 kHz.
        public PolyWaveSet(SynthPatch p, int firstNote, int numNotes, bool held, int tuning, bool pal)
        {
            patch = p.Clone();
            synth = new SampleSynth(patch);
            fps   = pal ? NesApu.FpsPAL : NesApu.FpsNTSC;

            var lastNote = Math.Min(firstNote + numNotes - 1, Note.MusicalNoteMax);
            freq = GetFrequency((firstNote + lastNote) / 2, tuning);
            harmonics = GetHarmonicLevels(GetFrequency(firstNote, tuning), GetFrequency(lastNote, tuning), PolyDpcmMixer.GetSampleRate(pal));

            MakeWaves(held);
            MakePitches(pal);
        }

        // One octave below the squares, like the triangle.
        public static double GetFrequency(int note, int tuning) => SampleSet.GetNoteFrequency(note, tuning) * 0.5;

        // All the harmonics that fit in the highest note, and then less and less until the ones that only fit in the lowest one.
        private static double[] GetHarmonicLevels(double lowest, double highest, double rate)
        {
            var max  = PolyDpcmMixer.WaveLength / 2 - 1;
            var all  = Utils.Clamp((int)(rate * 0.48 / highest), 1, max);
            var some = Utils.Clamp((int)(rate * 0.48 / lowest), all, max);

            return Enumerable.Range(0, some + 1).Select(k => k <= all ? 1.0 : (some + 1.0 - k) / (some + 1.0 - all)).ToArray();
        }

        private static double GetRms(double[] wave) => Math.Sqrt(wave.Average(x => x * x));
        private static double GetPeak(double[] wave) => Math.Max(1e-9, wave.Max(x => Math.Abs(x)));

        private class Piece
        {
            public double[] Shape;  // With all the waves at the same volume.
            public double   Weight; // How much it's heard.
            public int      Count;
        }

        private void MakeWaves(bool held)
        {
            var detune   = synth.GetBeatFrequency(freq);
            var hasNoise = patch[SynthParam.Noise] > 0;
            var hiss     = hasNoise && patch[SynthParam.NoiseDecay] == 0; // It's there until the end.
            var decay    = synth.GetLongestDecay();
            var duration = synth.GetDuration(freq);
            var envelope = synth.GetFrameEnvelope(fps, out var sustainFrame);
            var total    = held ? int.MaxValue : Utils.Clamp((int)Math.Ceiling(duration * fps), 1, 254);
            var moving   = decay > 0.0 ? Utils.Clamp((int)Math.Ceiling(decay * DecayFrames * fps), 1, MaxMoving) : 0;

            // The noise is a different wave in each frame, joining them would take it away.
            if (hiss)
                moving = Math.Min(moving, MaxWaves / 2);

            moving = Math.Min(moving, total);

            double GetLevel(int i) => held ? envelope[Math.Min(i, sustainFrame)] : synth.GetEnvelope((i + 0.5) / fps, total / fps);

            var random   = new Random(1);
            var loopLen  = moving >= total ? 0 : hiss || detune > 0.0 ? (moving > 0 ? MaxWaves / 2 : MaxWaves) : 1;
            var repeat   = hiss || detune <= 0.0 ? 1 : Utils.Clamp((int)Math.Round(fps / detune / loopLen), 1, MaxRepeat);
            var pieces   = new List<Piece>();
            var levels   = new List<double>(); // Of each frame.

            for (int i = 0; i < moving + (loopLen == 1 ? 1 : 0); i++)
            {
                var wave = GetWave(i, i, held, random, out var level);
                var rms  = Math.Max(1e-9, GetRms(wave));

                levels.Add(level);
                pieces.Add(new Piece() { Shape = Array.ConvertAll(wave, x => x / rms), Weight = Math.Max(1e-6, level * GetLevel(i)), Count = 1 });
            }

            Join(pieces, loopLen > 1 ? MaxWaves - loopLen : MaxWaves);

            // The volume has to make up for the waves that had to be louder to use the 32 levels, and for what they lost over 2 kHz : without
            // that, a bell would start quieter than it ends.
            var gains = new List<double>();
            foreach (var p in pieces)
            {
                var peak = GetPeak(p.Shape);
                var rms  = Math.Max(1e-9, GetRms(p.Shape));

                for (int i = 0; i < p.Count; i++)
                    gains.Add(levels[gains.Count] * peak / rms);

                Waves.Add(Quantize(p.Shape, peak));
                Frames.Add(Math.Min(p.Count, MaxRepeat));
            }

            if (loopLen > 1)
            {
                // They keep the volume between them, that's how two waves that aren't in tune sound.
                var loop = new double[loopLen][];
                var full = 0.0;

                for (int i = 0; i < loopLen; i++)
                {
                    loop[i] = GetWave(moving, moving + (!hiss ? i * repeat : detune > 0.0 ? i * fps / detune / loopLen : 0), held, random, out var level);
                    full += level * level;
                }

                var peak = loop.Max(w => GetPeak(w));
                var rms  = Math.Max(1e-9, Math.Sqrt(loop.Sum(w => GetRms(w) * GetRms(w))));

                LoopWave = Waves.Count;
                Waves.AddRange(loop.Select(w => Quantize(w, peak)));
                Frames.AddRange(Enumerable.Repeat(repeat, loopLen));
                gains.Add(peak * Math.Sqrt(full) / rms);
            }

            double GetGain(int i) => gains[Math.Min(i, gains.Count - 1)];

            var volumes = new List<double>();

            if (held)
            {
                HoldFrame = Math.Min(Math.Max(sustainFrame, moving), MaxHold);

                for (int i = 0; i < HoldFrame; i++)
                    volumes.Add(GetLevel(i) * GetGain(i));

                var sustain = envelope[sustainFrame] * gains[gains.Count - 1];
                var release = Math.Min(envelope.Length - 1 - sustainFrame, 255 - HoldFrame);

                volumes.Add(sustain);
                for (int i = 1; i <= release; i++)
                    volumes.Add(sustain * (release - i) / release);
            }
            else
            {
                for (int i = 0; i < total; i++)
                    volumes.Add(GetLevel(i) * GetGain(i));
                volumes.Add(0.0);
            }

            var highest = Math.Max(1e-9, volumes.Max());
            Volumes = volumes.Select(v => Utils.Clamp((int)Math.Round(v / highest * Note.VolumeMax), 0, Note.VolumeMax)).ToArray();

            // Too short for a frame, but it's there.
            if (Volumes.Max() == 0)
                Volumes[0] = Note.VolumeMax;
        }

        // Two clocks : one for what decays, and the other one for the waves that aren't in tune.
        private double[] GetWave(double decayFrame, double detuneFrame, bool held, Random random, out double level)
        {
            return synth.RenderCycle((decayFrame + 0.5) / fps, detuneFrame / fps, freq, harmonics, PolyDpcmMixer.WaveLength, held, random, out level);
        }

        // Joins the two neighbours that are missed the least, until there are few enough.
        private static void Join(List<Piece> pieces, int max)
        {
            while (pieces.Count > 1)
            {
                var best = -1;
                var bestCost = double.MaxValue;
                var bestDiff = 0.0;

                for (int i = 0; i < pieces.Count - 1; i++)
                {
                    var a = pieces[i];
                    var b = pieces[i + 1];
                    var diff = 0.0;

                    for (int j = 0; j < a.Shape.Length; j++)
                        diff += (a.Shape[j] - b.Shape[j]) * (a.Shape[j] - b.Shape[j]);

                    diff /= a.Shape.Length;

                    var cost = diff * a.Weight * b.Weight / (a.Weight + b.Weight);
                    if (cost < bestCost)
                        (best, bestCost, bestDiff) = (i, cost, diff);
                }

                if (pieces.Count <= max && bestDiff > SameWave)
                    break;

                var p0 = pieces[best];
                var p1 = pieces[best + 1];
                var sum = p0.Weight + p1.Weight;

                for (int j = 0; j < p0.Shape.Length; j++)
                    p0.Shape[j] = (p0.Shape[j] * p0.Weight + p1.Shape[j] * p1.Weight) / sum;

                p0.Weight = sum;
                p0.Count += p1.Count;
                pieces.RemoveAt(best + 1);
            }
        }

        private static byte[] Quantize(double[] wave, double peak)
        {
            return Array.ConvertAll(wave, x => (byte)Utils.Clamp((int)Math.Round(PolyDpcmMixer.MidValue + x / peak * (PolyDpcmMixer.MaxValue - PolyDpcmMixer.MidValue)), 0, PolyDpcmMixer.MaxValue));
        }

        private void MakePitches(bool pal)
        {
            var arpeggio = new List<int>();
            var drop     = patch[SynthParam.PitchDrop];
            var speed    = Math.Max(0.002, patch.GetSeconds(SynthParam.PitchDecay));

            for (int i = 0; i < 255 && drop > 0; i++)
            {
                var semitones = (int)Math.Round(drop * Math.Exp(-(i + 0.5) / fps / speed));
                if (semitones == 0)
                    break;
                arpeggio.Add(semitones);
            }

            if (arpeggio.Count > 0)
                arpeggio.Add(0);

            Arpeggio = arpeggio.ToArray();
            Pitches  = new int[0];

            // The pitch envelope is the same distance in every note, not the same interval : it's right in the middle of the range.
            if (patch[SynthParam.Vibrato] > 0)
            {
                var depth  = PolyDpcmMixer.GetPhaseStep(freq, pal) * (Math.Pow(2.0, patch[SynthParam.Vibrato] / 1200.0) - 1.0);
                var length = (int)Math.Round(fps / VibratoRate);

                Pitches = Enumerable.Range(0, length).Select(i => Utils.Clamp((int)Math.Round(depth * Math.Sin(2.0 * Math.PI * i / length)), -64, 63)).ToArray();
            }
        }

        // To draw them.
        public double[] GetPicture()
        {
            var once = Waves.Count == 1 ? 8 : 1;
            return Enumerable.Repeat(Waves, once).SelectMany(w => w).SelectMany(w => w).Select(x => (x - PolyDpcmMixer.MidValue) / 16.0).ToArray();
        }

        // "tag" is how the synth can open it again. An instrument that already exists keeps its name, color and folder.
        public Instrument AddToProject(Project project, string name, string tag, Instrument instrument = null)
        {
            if (instrument == null)
                instrument = project.CreateInstrument(ExpansionType.PolyDpcm, project.IsInstrumentNameUnique(name) ? name : project.GenerateUniqueInstrumentName(name));

            var waves = instrument.FdsWaveformEnvelope;

            instrument.DeleteFdsResampleWavData();
            waves.SetLoopReleaseUnsafe(-1, -1);
            instrument.FdsWavePreset = WavePresetType.Custom;
            instrument.FdsWaveCount  = (byte)Waves.Count;

            for (int i = 0; i < Waves.Count; i++)
            {
                for (int j = 0; j < PolyDpcmMixer.WaveLength; j++)
                    waves.Values[i * PolyDpcmMixer.WaveLength + j] = (sbyte)Waves[i][j];
                instrument.WaveformRepeatEnvelope.Values[i] = (sbyte)Frames[i];
            }

            waves.Loop = LoopWave >= 0 ? LoopWave * PolyDpcmMixer.WaveLength : -1;
            instrument.UpdateFdsWaveEnvelope(); // The loop of the times comes from the one of the waves.

            SetEnvelope(instrument.VolumeEnvelope, EnvelopeType.Volume, Volumes);
            SetEnvelope(instrument.ArpeggioEnvelope, EnvelopeType.Arpeggio, Arpeggio);
            SetEnvelope(instrument.PitchEnvelope, EnvelopeType.Pitch, Pitches);

            if (Held)
            {
                instrument.VolumeEnvelope.Loop    = HoldFrame;
                instrument.VolumeEnvelope.Release = HoldFrame + 1;
            }

            if (Pitches.Length > 0)
                instrument.PitchEnvelope.Loop = 0;

            instrument.SynthTag = Tag + "|" + tag;
            return instrument;
        }

        private static void SetEnvelope(Envelope env, int type, int[] values)
        {
            env.ResetToDefault(type);
            env.Relative = false;

            if (values.Length == 0)
                return;

            env.Length = values.Length;
            for (int i = 0; i < values.Length; i++)
                env.Values[i] = (sbyte)values[i];
        }
    }
}
