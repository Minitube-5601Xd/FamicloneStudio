using System;

namespace FamiStudio
{
    // FamicloneStudio : a sample through each one of the chips that can play samples. It makes a small song with
    // a single note and plays it with the same code as any other song, so what you hear is what a song would do.
    public class SampleOnChips
    {
        public readonly record struct Way(int Expansion, int ChannelType, bool Pcm);

        // From the console itself to the speech chips.
        public static readonly Way[] Ways =
        {
            new Way(ExpansionType.None,       ChannelType.Dpcm,            false),
            new Way(ExpansionType.None,       ChannelType.Dpcm,            true),
            new Way(ExpansionType.PolyDpcm,   ChannelType.Dpcm,            false),
            new Way(ExpansionType.Mmc5,       ChannelType.Mmc5Dpcm,        false),
            new Way(ExpansionType.VT02,       ChannelType.Vt02Pcm,         false),
            new Way(ExpansionType.Vt32,       ChannelType.Vt32Sample1,     false),
            new Way(ExpansionType.Vt369,      ChannelType.Vt369Adpcm1,     false),
            new Way(ExpansionType.DripGame,   ChannelType.DripGamePcm1,    false),
            new Way(ExpansionType.Mxm1,       ChannelType.Mxm1Pcm5,        false),
            new Way(ExpansionType.Cf4Dac,     ChannelType.Cf4DacSample,    false),
            new Way(ExpansionType.Upd7756,    ChannelType.Upd7756Adpcm,    false),
            new Way(ExpansionType.Msm6585,    ChannelType.Msm6585Adpcm,    false),
            new Way(ExpansionType.Wr550400,   ChannelType.Wr550400Adpcm,   false),
            new Way(ExpansionType.Adpcm3Bit,  ChannelType.Adpcm3BitSample, false),
            new Way(ExpansionType.Um5100,     ChannelType.Um5100Sample,    false),
            new Way(ExpansionType.Tsp50C04,   ChannelType.Tsp50C04Speech,  false),
            new Way(ExpansionType.Tms5220,    ChannelType.Tms5220Speech,   false),
            new Way(ExpansionType.Asder,      ChannelType.AsderSpeech,     false),
            new Way(ExpansionType.M50805,     ChannelType.M50805Speech,    false),
        };

        public const int SampleRate = 44100;
        private const int MaxSeconds = 60;

        private readonly Song song;
        private readonly DPCMSample sample;
        private readonly Way way;
        private readonly WavPlayer player;
        private readonly int seconds;
        private readonly int pitch;

        // The options of the chips (rate, filters...) are the ones of the project of the sample.
        public SampleOnChips(Project source, DPCMSample sourceSample, Way w)
        {
            way = w;
            pitch = sourceSample.PreviewRate;

            var project = new Project();
            project.SetExpansionAudioMask(ExpansionType.GetMaskFromValue(way.Expansion), 1, true, source.PolyDpcmVoices);
            project.PalMode = source.PalMode;
            project.CopyChipOptionsFrom(source);

            sample = CopySample(source, sourceSample, project);

            var instrument = project.CreateInstrument(ExpansionType.None, "Kit");
            var mapping = instrument.MapDPCMSample(Note.MusicalNoteC4, sample, pitch);
            mapping.Pcm = way.Pcm;

            seconds = Utils.Clamp((int)Math.Ceiling(sample.GetPlaybackDuration(project.PalMode) + 0.25f), 1, MaxSeconds);

            song = project.CreateSong();
            var numFrames = (seconds + 1) * 61;
            song.SetLength(Utils.Clamp(Utils.DivideAndRoundUp(numFrames, song.PatternLength), 1, Song.MaxLength));

            var note = song.GetChannelByType(way.ChannelType).CreatePatternAndInstance(0).GetOrCreateNoteAt(0);
            note.Value = Note.MusicalNoteC4;
            note.Instrument = instrument;
            note.Duration = numFrames;
            song.InvalidateCumulativePatternCache();

            player = new WavPlayer(SampleRate, project.PalMode, false, 1, -1);
        }

        // What the chips are compared to : the sample with its edits (volume, trimming...), as good as it gets.
        public static SampleCloseness GetOriginal(Project source, DPCMSample sourceSample)
        {
            var pcm = GetOriginalPcm(source, sourceSample, out var rate);
            return new SampleCloseness(pcm, rate);
        }

        public static short[] GetOriginalPcm(Project source, DPCMSample sourceSample, out float rate)
        {
            var project = new Project();
            var copy = CopySample(source, sourceSample, project);
            var speed = DPCMSampleRate.Frequencies[source.PalMode ? 1 : 0, copy.PreviewRate] / copy.ProcessedSampleRate;

            copy.SampleRate = 15;
            copy.Process();
            rate = copy.ProcessedSampleRate * speed;
            return copy.ProcessedPcm16Data;
        }

        private static DPCMSample CopySample(Project source, DPCMSample sourceSample, Project project)
        {
            var save = new ProjectSaveBuffer(source);
            sourceSample.Serialize(save);
            var copy = project.CreateDPCMSample(sourceSample.Name);
            var load = new ProjectLoadBuffer(project, save.GetBuffer(), Project.Version);
            load.RemapId(sourceSample.Id, copy.Id);
            copy.Serialize(load);
            return copy;
        }

        // The slow part. It doesn't touch the emulation, so it can run in another thread. Returns the size of the data in bytes.
        public int Convert()
        {
            if (ChannelType.IsAdpcmChannel(way.ChannelType))
            {
                var data = player.ConvertSample(song.Project, way.ChannelType, sample, pitch) as Array;
                return data != null ? Buffer.ByteLength(data) : 0;
            }
            if (way.Expansion == ExpansionType.PolyDpcm)
                return sample.GetPolyDpcmData(pitch, song.Project.PalMode, false, song.Project.PolyDpcmVoices)?.Length ?? 0;
            if (way.Expansion == ExpansionType.None && !way.Pcm)
                return sample.ProcessedData?.Length ?? 0;
            return sample.ProcessedPcmData?.Length ?? 0;
        }

        // The DPCM of the console can't be longer than 4081 bytes, so the end is missing.
        public bool IsCut => way.Expansion == ExpansionType.None && !way.Pcm && sample.ProcessedData.Length == DPCMSample.MaxSampleSize && sample.ProcessedPcmLength / 8 > DPCMSample.MaxSampleSize;

        // Main thread only.
        public short[] Play()
        {
            return player.GetSongSamples(song, seconds);
        }
    }
}
