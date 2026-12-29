using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FamiStudio
{
    // FamicloneStudio : an instrument made of samples, with every note in tune, for any of the chips that play samples.
    //
    // A sample can only change its note by changing its rate, and there are just 16 of them. So each note gets its own sample, or one is
    // shared by the notes that are (almost) at the distance of two rates : 5 and 15 semitones down on a NTSC console.
    //
    // The chips repeat the whole sample, from the first value to the last one. A held note only stays in tune if a whole number of cycles
    // fits exactly in there. That's easy for most of the chips, but the DPCM can only repeat 16, 32, 48... + 1 bytes, so this looks for the
    // shortest one of those where the cycles fit.
    public class SampleSet
    {
        public const string LoopTag = "synth:loop";
        public const string OnceTag = "synth:once";

        public class Options
        {
            public SampleOnChips.Way Way = SampleOnChips.Ways[0];
            public int  FirstNote = Note.MusicalNoteMin + 24;
            public int  NumNotes = 24;
            public bool Loop;
            public bool Share;
            public double ChipRate; // See "GetChipRate".
        }

        public readonly record struct Key(int Note, int Pitch, double Cents); // Cents : how far from the right note it is.

        public class Sample
        {
            public string Name;
            public ISampleSource Source;
            public List<Key> Keys = new List<Key>();
            public int    Pitch;   // Rate of the first key.
            public double Freq;    // At that rate.
            public int    Length;
            public int    Cycles;  // 0 if it isn't a loop.

            public double[] Wave;
            public short[]  Pcm;
            public byte[]   Dpcm;
        }

        public readonly List<Sample> Samples = new List<Sample>();
        public readonly Options Settings;

        private readonly bool   pal;
        private readonly double freqC0;

        private const int    DpcmGrid     = 128; // In samples : 16 bytes...
        private const int    DpcmOffset   = 8;   // ...plus one.
        private const int    MaxDpcmLoop  = DPCMSample.MaxSampleSize * 8;
        private const int    LowestPitch  = 12;  // 16.9 kHz. Slower than that is too noisy with 1 bit.
        private const double MaxCents     = 3.0;
        private const double PcmVolume    = 0.9;

        private bool IsDpcm => IsDpcmWay(Settings.Way);

        private static bool IsDpcmWay(SampleOnChips.Way way) => way.Expansion == ExpansionType.None && !way.Pcm;

        public static bool CanLoop(SampleOnChips.Way way)
        {
            switch (way.Expansion)
            {
                case ExpansionType.None:
                case ExpansionType.PolyDpcm:
                case ExpansionType.Mmc5:
                case ExpansionType.VT02:
                case ExpansionType.Vt32:
                case ExpansionType.Vt369:
                case ExpansionType.DripGame:
                case ExpansionType.Mxm1:
                    return true;
                default:
                    return false;
            }
        }

        // With these the volume envelope of the instrument works, so a held note can have an attack and fade away.
        public static bool HasVolume(SampleOnChips.Way way) => way.Expansion == ExpansionType.Vt369 || way.Expansion == ExpansionType.DripGame || way.Expansion == ExpansionType.Mxm1;

        public double WorstCents => Samples.Count > 0 ? Samples.Max(s => s.Keys.Max(k => Math.Abs(k.Cents))) : 0.0;

        public static double GetNoteFrequency(int note, int tuning) => tuning * NesApu.FreqRatioA4ToC1 * Math.Pow(2.0, (note - Note.MusicalNoteMin) / 12.0);

        private double GetFrequency(int note) => freqC0 * Math.Pow(2.0, (note - Note.MusicalNoteMin) / 12.0);

        private double GetRate(int pitch) => DPCMSampleRate.Frequencies[pal ? 1 : 0, pitch];

        private SampleSet(Options options, int tuning, bool palMode)
        {
            Settings = options;
            pal = palMode;
            freqC0 = GetNoteFrequency(Note.MusicalNoteMin, tuning);
        }

        // ------------------------------------------------------------------------
        // Which samples are needed.
        // ------------------------------------------------------------------------

        public SampleSet(ISampleSource source, Options options, int tuning, bool palMode) : this(options, tuning, palMode)
        {
            var loop  = options.Loop && CanLoop(options.Way);
            var last  = Math.Min(options.FirstNote + options.NumNotes - 1, Note.MusicalNoteMax);
            var notes = new SortedSet<int>(Enumerable.Range(options.FirstNote, Math.Max(0, last - options.FirstNote + 1)));

            // From the highest one, the others are made by playing it slower.
            while (notes.Count > 0)
            {
                var head = notes.Max;
                var best = (Sample)null;

                for (int pitch = 15; pitch >= (IsDpcm ? LowestPitch : 15); pitch--)
                {
                    var keys = new List<(int note, int pitch)>() { (head, pitch) };

                    if (options.Share)
                    {
                        for (int p = pitch - 1; p >= 0 && GetRate(p) > 10000.0; p--)
                        {
                            var distance = 12.0 * Math.Log2(GetRate(p) / GetRate(pitch));
                            var note     = head + (int)Math.Round(distance);
                            if (Math.Abs(distance - Math.Round(distance)) < 0.065 && notes.Contains(note) && keys.TrueForAll(k => k.note != note))
                                keys.Add((note, p));
                        }
                    }

                    var sample = loop ? FindLoop(source, keys) : FindOnce(source, keys);

                    // One rate is enough if it doesn't repeat : the fastest one where all of it fits.
                    if (!loop && IsDpcm && pitch != GetPitchForDuration(source.GetDuration(sample.Freq)))
                        continue;

                    if (best == null || GetCost(sample) < GetCost(best))
                        best = sample;
                }

                foreach (var k in best.Keys)
                    notes.Remove(k.Note);

                Samples.Add(best);
            }
        }

        // A drum kit : each key has a sound of its own. The first key is "FirstNote".
        public SampleSet(IReadOnlyList<(string name, ISampleSource source, double freq)> sounds, Options options, int tuning, bool palMode) : this(options, tuning, palMode)
        {
            for (int i = 0; i < sounds.Count && options.FirstNote + i <= Note.MusicalNoteMax; i++)
            {
                var pitch  = GetPitchForDuration(sounds[i].source.GetDuration(sounds[i].freq));
                var sample = new Sample() { Name = sounds[i].name, Source = sounds[i].source, Freq = sounds[i].freq, Pitch = pitch };
                sample.Length = GetOnceLength(sample.Source.GetDuration(sample.Freq), pitch);
                sample.Keys.Add(new Key(options.FirstNote + i, pitch, 0.0));
                Samples.Add(sample);
            }
        }

        // How much it takes per note, and the rates that sound worse cost a bit more.
        private static double GetCost(Sample s) => (double)s.Length / s.Keys.Count * Math.Pow(1.25, 15 - s.Pitch) * (1.0 + Math.Max(0.0, s.Keys.Max(k => Math.Abs(k.Cents)) - 5.0));

        // The notes don't fit exactly at the distance of the rates, so all of them get a bit of the error.
        private double GetMiddle(List<(int note, int pitch)> keys)
        {
            var values = keys.Select(k => Math.Log2(GetFrequency(k.note) / GetRate(k.pitch)));
            return Math.Pow(2.0, (values.Min() + values.Max()) * 0.5);
        }

        private void SetKeys(Sample sample, List<(int note, int pitch)> keys, double cyclesPerSample)
        {
            sample.Pitch = keys[0].pitch;
            sample.Freq  = cyclesPerSample * GetRate(sample.Pitch);
            sample.Keys  = keys.Select(k => new Key(k.note, k.pitch, 1200.0 * Math.Log2(cyclesPerSample * GetRate(k.pitch) / GetFrequency(k.note)))).ToList();
        }

        private Sample FindLoop(ISampleSource source, List<(int note, int pitch)> keys)
        {
            var wanted = GetMiddle(keys);
            var grid   = IsDpcm ? DpcmGrid : 1;
            var offset = IsDpcm ? DpcmOffset : 0;
            var max    = IsDpcm ? MaxDpcmLoop : (int)GetRate(15) * 2;
            var min    = Math.Max(source.MinLoopDuration * GetRate(keys[0].pitch), Math.Max(0.98 / wanted, 8));
            var limit  = IsDpcm ? MaxCents : 0.7;
            var best   = (length: 0, cycles: 1, cents: double.MaxValue);

            min = Math.Min(min, max * 0.5);

            for (int n = Math.Max(0, (int)Math.Ceiling((min - offset) / grid)); n * grid + offset <= max; n++)
            {
                var length = n * grid + offset;
                var cycles = Math.Max(1, (int)Math.Round(length * wanted));
                var cents  = Math.Abs(1200.0 * Math.Log2(cycles / (length * wanted)));

                if (length > 0 && cents < best.cents)
                    best = (length, cycles, cents);

                // More than a second for the last cent isn't worth it.
                if (best.cents <= limit || (best.cents <= limit * 2.0 && length > GetRate(15)))
                    break;
            }

            var sample = new Sample() { Source = source, Length = best.length, Cycles = best.cycles };
            SetKeys(sample, keys, (double)best.cycles / best.length);
            return sample;
        }

        private Sample FindOnce(ISampleSource source, List<(int note, int pitch)> keys)
        {
            var sample = new Sample() { Source = source };
            SetKeys(sample, keys, GetMiddle(keys));
            sample.Length = GetOnceLength(source.GetDuration(sample.Freq), sample.Pitch);

            return sample;
        }

        // The fastest rate where it fits. The DPCM can't be longer than 4081 bytes.
        private int GetPitchForDuration(double duration)
        {
            var pitch = 15;
            while (IsDpcm && pitch > LowestPitch && duration * GetRate(pitch) > DPCMSample.MaxSampleSize * 8)
                pitch--;
            return pitch;
        }

        private int GetOnceLength(double duration, int pitch)
        {
            var length = (int)(duration * GetRate(pitch));

            if (IsDpcm)
                return Utils.Clamp((length - DpcmOffset + DpcmGrid - 1) / DpcmGrid * DpcmGrid + DpcmOffset, DpcmOffset + DpcmGrid, DPCMSample.MaxSampleSize * 8);

            return Utils.Clamp(length, 64, (int)(GetRate(15) * DPCMSample.MaxWavSeconds) - 64);
        }

        // ------------------------------------------------------------------------
        // Makes them. This is the slow part, it can run in another thread.
        // ------------------------------------------------------------------------

        private void RenderWave(Sample s)
        {
            if (s.Wave != null)
                return;

            var rate = GetRate(s.Pitch);
            var step = Settings.ChipRate > 0.0 ? rate / Settings.ChipRate : 1.0;
            var maxFreq = step > 1.0 ? Settings.ChipRate * 0.45 : 0.0;
            var loop = s.Cycles > 0;

            s.Wave = loop ? s.Source.RenderLoop(rate, s.Cycles, s.Length, maxFreq) : s.Source.Render(s.Freq, rate, s.Length, maxFreq);

            // The chip is going to do this anyway, but here the volume can go up to make up for it.
            if (step > 1.0)
            {
                s.Wave = Resampling.LowPass(s.Wave, step, loop);
                Resampling.Normalize(s.Wave);
                if (loop)
                    s.Wave = Resampling.StartAtZero(s.Wave);
            }

            if (!loop)
                FadeEnd(s.Wave, rate);
        }

        // Of the chips that convert the samples to a rate of their own, with the options of the project. 0 for the others.
        public static double GetChipRate(Project project, SampleOnChips.Way way)
        {
            var pal = project.PalMode;

            switch (way.Expansion)
            {
                case ExpansionType.Vt32:      return Vt32Apu.GetSampleRate(0, project.Vt32Rate, pal);
                case ExpansionType.Vt369:     return Vt369Apu.GetSampleRate(project.Vt369Rate, pal);
                case ExpansionType.DripGame:  return DripGameApu.GetSampleRate(DripGameApu.GetPeriod(15, pal, project.DripGameRate), pal);
                case ExpansionType.Cf4Dac:    return Cf4DacApu.GetSampleRate(project.Cf4DacRate, pal);
                case ExpansionType.Wr550400:  return Wr550400Apu.GetSampleRate(project.Wr550400Rate);
                case ExpansionType.Adpcm3Bit: return Adpcm3BitApu.GetSampleRate(project.Adpcm3BitRate);
                case ExpansionType.Upd7756:   return 8000.0;
                case ExpansionType.Tsp50C04:  return Tsp50C04Synth.SampleRateHz;
                case ExpansionType.Tms5220:   return Tms5220Synth.SampleRateHz;
                case ExpansionType.Asder:     return AsderSynth.SampleRateHz;
                case ExpansionType.M50805:    return M50805Synth.SampleRateHz;
                default:                      return 0.0;
            }
        }

        public Sample GetSample(int note) => Samples.Find(s => s.Keys.Exists(k => k.Note == note));

        // Only the sample of a note, to hear it.
        public void Render(int note)
        {
            var s = GetSample(note);

            if (s == null || s.Pcm != null || s.Dpcm != null)
                return;

            RenderWave(s);

            if (IsDpcm)
                s.Dpcm = DpcmEncoder.Encode(DpcmEncoder.ToDac(s.Wave, DpcmEncoder.FindGain(s.Wave)), NesApu.DACDefaultValueDiv2, out _);
            else
                s.Pcm = ToPcm(s.Wave);
        }

        private static short[] ToPcm(double[] wave) => Array.ConvertAll(wave, w => (short)Math.Round(w * PcmVolume * 32767.0));

        public void Render()
        {
            var options = new ParallelOptions() { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)) };

            Parallel.ForEach(Samples, options, RenderWave);

            if (IsDpcm)
            {
                // The higher the note, the harder it is for the DPCM to follow it. The volume goes down little by little, without jumps
                // from one note to the next one.
                var gains = new double[Samples.Count];
                Parallel.For(0, Samples.Count, options, i => gains[i] = DpcmEncoder.FindGain(Samples[i].Wave));

                var isKit = Samples.Any(s => s.Name != null);

                Parallel.For(0, Samples.Count, options, i =>
                {
                    var gain = gains[i];
                    for (int j = 0; j < gains.Length && !isKit; j++)
                        gain = Math.Min(gain, gains[j] * Math.Pow(2.0, Math.Abs(Math.Log2(Samples[i].Freq / Samples[j].Freq)) * 0.5));
                    Samples[i].Dpcm = DpcmEncoder.Encode(DpcmEncoder.ToDac(Samples[i].Wave, gain), NesApu.DACDefaultValueDiv2, out _);
                });
            }
            else
            {
                foreach (var s in Samples)
                    s.Pcm = ToPcm(s.Wave);
            }
        }

        // So that it doesn't click when it had to be cut.
        private static void FadeEnd(double[] wave, double rate)
        {
            var count = Math.Min(wave.Length, (int)(rate * 0.004));
            for (int i = 0; i < count; i++)
                wave[wave.Length - 1 - i] *= (double)i / count;
        }

        // ------------------------------------------------------------------------
        // Puts them in a project. "tag" is saved in each sample, it's how the synth can open them again.
        // ------------------------------------------------------------------------

        public Instrument AddToProject(Project project, string name, string tag, Instrument instrument = null, double[] volumes = null, int sustainFrame = 0)
        {
            var isNew  = instrument == null;
            var single = Samples.Count == 1 && Samples[0].Keys.Count == 1;
            var loops  = Samples.Any(s => s.Cycles > 0);
            var folder = (string)null;

            if (isNew)
            {
                instrument = project.CreateInstrument(ExpansionType.None, project.IsInstrumentNameUnique(name) ? name : project.GenerateUniqueInstrumentName(name));
            }

            if (loops && volumes != null && HasVolume(Settings.Way))
                SetVolumeEnvelope(instrument.VolumeEnvelope, volumes, sustainFrame);

            if (!single)
            {
                folder = project.FolderExists(FolderType.Sample, instrument.Name) ? project.GenerateUniqueFolderName(FolderType.Sample, instrument.Name) : instrument.Name;
                project.CreateFolder(FolderType.Sample, folder).Expanded = false; // Too many to have them in the way.
            }

            // From the lowest note.
            foreach (var s in Enumerable.Reverse(Samples))
            {
                if (s.Pcm == null && s.Dpcm == null)
                    continue;

                var sampleName = s.Name ?? (single && !isNew ? name : single ? instrument.Name : $"{instrument.Name} {Note.GetFriendlyName(s.Keys[0].Note)}");
                if (project.GetSample(sampleName) != null)
                    sampleName = project.GenerateUniqueDPCMSampleName(sampleName);

                var filename = (s.Cycles > 0 ? LoopTag : OnceTag) + "|" + tag;
                var sample   = s.Dpcm != null ?
                    project.CreateDPCMSampleFromDmcData(sampleName, s.Dpcm, filename) :
                    project.CreateDPCMSampleFromWavData(sampleName, s.Pcm, (int)Math.Round(GetRate(15)), filename);

                sample.PalProcessing = pal;
                sample.PreviewRate = s.Pitch;
                sample.Color = instrument.Color;
                sample.FolderName = folder;
                sample.Process();

                foreach (var k in s.Keys)
                {
                    instrument.UnmapDPCMSample(k.Note);
                    var mapping = instrument.MapDPCMSample(k.Note, sample, k.Pitch, s.Cycles > 0);
                    mapping.Pcm = Settings.Way.Pcm;
                }
            }

            return instrument;
        }

        private static void SetVolumeEnvelope(Envelope env, double[] volumes, int sustainFrame)
        {
            // The attack can't be longer than an envelope.
            var count = Math.Min(volumes.Length, env.MaxLength);
            var hold  = Math.Min(sustainFrame, count - 2);

            if (count < 2 || hold < 0)
                return;

            env.Length = count;
            for (int i = 0; i < count; i++)
                env.Values[i] = (sbyte)Utils.Clamp((int)Math.Round(volumes[i <= hold ? i : i + volumes.Length - count] * Note.VolumeMax), 0, Note.VolumeMax);
            env.Values[count - 1] = 0;
            env.Loop = hold;
            env.Release = hold + 1;
        }

        // Bytes in the cartridge, or close to it for the ADPCM (that depends on the rate of the project).
        public int GetSize(Project project)
        {
            return Samples.Sum(s =>
            {
                var seconds = s.Length / GetRate(s.Pitch);

                switch (Settings.Way.Expansion)
                {
                    case ExpansionType.None when !Settings.Way.Pcm: return s.Length / 8;
                    case ExpansionType.None:
                    case ExpansionType.Mmc5:
                    case ExpansionType.VT02:
                    case ExpansionType.Mxm1:
                    case ExpansionType.DripGame:                    return s.Length;
                    case ExpansionType.PolyDpcm:                    return s.Length / 8;
                    case ExpansionType.Vt369:                       return (int)(seconds * Vt369Apu.GetSampleRate(project.Vt369Rate, pal) * Vt369Apu.FrameBytes / Vt369Apu.FrameCodes);
                    case ExpansionType.Vt32:                        return (int)(seconds * Vt32Apu.GetSampleRate(0, project.Vt32Rate, pal) * (project.Vt32Pcm ? 1.0 : 0.5));
                    default:                                        return 0; // Not known without converting them.
                }
            });
        }
    }
}
