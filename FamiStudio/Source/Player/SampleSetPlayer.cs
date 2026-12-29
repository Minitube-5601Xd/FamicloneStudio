using System;

namespace FamiStudio
{
    // FamicloneStudio : a note of a set of samples through its chip, before it's added to the project. Like in SampleOnChips, it makes a small
    // song and plays it like any other, so this is what it will sound like.
    public class SampleSetPlayer
    {
        public const int SampleRate = 44100;

        private const double HeldSeconds = 1.3;
        private const double RestSeconds = 0.5;

        private readonly SampleSet   set;
        private readonly PolyWaveSet waves; // One or the other.
        private readonly Song       song;
        private readonly Instrument instrument;
        private readonly WavPlayer  player;

        public SampleSetPlayer(Project source, SampleSet sampleSet, double[] volumes, int sustainFrame)
        {
            set = sampleSet;

            var project = CreateProject(source, set.Settings.Way);
            instrument = set.AddToProject(project, "Synth", "", null, volumes, sustainFrame);
            song = project.CreateSong();
            player = new WavPlayer(SampleRate, project.PalMode, false, 1, -1);
        }

        public SampleSetPlayer(Project source, PolyWaveSet waveSet)
        {
            waves = waveSet;

            var project = CreateProject(source, PolyWaveSet.Way);
            instrument = waves.AddToProject(project, "Synth", "");
            song = project.CreateSong();
            player = new WavPlayer(SampleRate, project.PalMode, false, 1, -1);
        }

        private static Project CreateProject(Project source, SampleOnChips.Way way)
        {
            var project = new Project();

            project.SetExpansionAudioMask(ExpansionType.GetMaskFromValue(way.Expansion), 1, true, source.PolyDpcmVoices);
            project.PalMode = source.PalMode;
            project.CopyChipOptionsFrom(source);

            return project;
        }

        // The slow part, it can run in another thread.
        public void Convert(int note)
        {
            var mapping = set != null ? instrument.GetDPCMMapping(note) : null;
            if (mapping != null && ChannelType.IsAdpcmChannel(set.Settings.Way.ChannelType))
                player.ConvertSample(song.Project, set.Settings.Way.ChannelType, mapping.Sample, mapping.Pitch, mapping.Loop);
        }

        // Main thread only.
        public short[] Play(int note)
        {
            var mapping = set != null ? instrument.GetDPCMMapping(note) : null;
            if (mapping == null && waves == null)
                return new short[0];

            var fps     = song.Project.PalMode ? NesApu.FpsPAL : NesApu.FpsNTSC;
            var held    = waves != null ? waves.Held : mapping.Loop;
            var seconds = held ? HeldSeconds : waves != null ? waves.Seconds : mapping.Sample.ProcessedPcmLength / DPCMSampleRate.Frequencies[song.Project.PalMode ? 1 : 0, mapping.Pitch];
            var frames  = (int)Math.Ceiling(seconds * fps);
            var total   = seconds + (held ? RestSeconds : 0.1);

            song.SetLength(Utils.Clamp(Utils.DivideAndRoundUp((int)(total * fps) + 10, song.PatternLength), 1, Song.MaxLength));

            var channel = song.GetChannelByType(waves != null ? PolyWaveSet.Way.ChannelType : set.Settings.Way.ChannelType);
            var pattern = channel.PatternInstances[0] ?? channel.CreatePatternAndInstance(0);
            pattern.DeleteAllNotes();

            var n = pattern.GetOrCreateNoteAt(0);
            n.Value = (byte)note;
            n.Instrument = instrument;
            n.Duration = held ? frames : frames * 2;

            // The volume envelope can fade it away after this.
            if (held && instrument.VolumeEnvelope.Release >= 0)
                n.Release = Math.Max(1, frames * 3 / 4);

            song.InvalidateCumulativePatternCache();

            var samples = player.GetSongSamples(song, (int)Math.Ceiling(total));
            var length  = Math.Min(samples.Length, (int)(total * SampleRate));
            Array.Resize(ref samples, length);
            return samples;
        }
    }
}
