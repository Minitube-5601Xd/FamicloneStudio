using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FamiStudio
{
    // FamicloneStudio : ROMs of the DPCM polyphony. The program is in "Rom/rom_poly.s", there is one for each number of voices.
    //
    // The songs are played here, and what is saved is a list with everything that changes in each frame : one list for the
    // registers of the 2A03 and another one for the mixer. Both end with a jump to where the song loops.
    public class PolyDpcmRomFile : RomFileBase
    {
        const int HeaderSize   = 16;
        const int BankSize     = 0x2000;
        const int MaxBanks     = 128; // 1MB, the limit of the MMC5.
        const int MaxSongs     = 48;
        const int MaxSamples   = 128;
        const int WaveSize     = PolyDpcmMixer.WaveLength;

        // In the bank with the information, see "rom_poly.s".
        const int InfoNumSongs = 0x0400;
        const int InfoSamples  = 0x0500;
        const int InfoSongs    = 0x1000;
        const int SongNameSize = 28;
        const int SongSize     = 64;
        const int NameRow      = 4;
        const int AuthorRow    = 5;

        // In the bank with the program.
        const int TableBits    = 0x0000;
        const int TableMove    = 0x0100;
        const int TableVolume  = 0x0200;
        const int TableSilence = 0x0400; // A page with the silence of the sample.

        // Commands of the mixer. The first ones have one for each voice, so where the rest start depends on how many there are.
        private byte CmdStep       => 0;
        private byte CmdWave       => (byte)(numVoices);
        private byte CmdPhase      => (byte)(numVoices * 2);
        private byte CmdSample     => (byte)(numVoices * 3);
        private byte CmdSampleStop => (byte)(numVoices * 3 + 1);
        private byte CmdBank       => (byte)(numVoices * 3 + 2);
        private byte CmdJump       => (byte)(numVoices * 3 + 3);
        const byte CmdVolume       = 0x20; // + voice * 16 + volume.
        const byte CmdEnd          = 0x80; // + number of frames without changes after this one.

        // Commands of the registers, the rest are $4000 to $4017.
        const byte RegBank       = 0x18;
        const byte RegJump       = 0x19;

        class Frame
        {
            public List<(int reg, int value)> Writes = new List<(int, int)>();
            public List<PolyDpcmStream.Event> Events = new List<PolyDpcmStream.Event>();
        }

        class FramePlayer : BasePlayer
        {
            private Frame frame;

            public FramePlayer(bool pal, bool stereo) : base(NesApu.APU_WAV_EXPORT, pal, stereo)
            {
                loopMode = LoopMode.LoopPoint;
                maxLoopCount = 2;
            }

            // The song until it has looped once, and all of the second time. "loopFrame" is where that starts, or -1.
            public List<Frame> GetFrames(Song song, out int loopFrame)
            {
                var frames = new List<Frame>();
                var stream = (PolyDpcmStream)null;

                loopFrame = -1;
                frame = new Frame();
                BeginPlaySong(song);
                frame = new Frame(); // The program does the same as the initialization.
                stream = NesApu.GetPolyDpcm(apuIndex);
                stream.Recorder = frame.Events;
                StartSeeking();

                while (PlaySongFrameInternal(false))
                {
                    if (loopFrame < 0 && song.LoopPoint >= 0 && numPlayedPatterns > song.Length)
                        loopFrame = frames.Count;

                    frames.Add(frame);
                    frame = new Frame();
                    stream.Recorder = frame.Events;
                }

                StopSeeking();
                stream.Recorder = null;

                return frames;
            }

            public override void NotifyRegisterWrite(int apuIndex, int reg, int data, int metadata = 0)
            {
                if (apuIndex == NesApu.APU_WAV_EXPORT && (reg >= NesApu.APU_PL1_VOL && reg <= NesApu.APU_NOISE_HI || reg == NesApu.APU_FRAME_CNT))
                    frame.Writes.Add((reg & 0x1f, data & 0xff));
            }
        }

        // Commands one after the other, in as many banks as it takes. A command is never cut in two.
        class CommandWriter
        {
            private readonly byte bankCommand;
            private readonly List<List<byte>> banks = new List<List<byte>>() { new List<byte>() };
            private int emptyFrames = -1;

            public CommandWriter(byte cmd)
            {
                bankCommand = cmd;
            }

            public int NumBanks => banks.Count;
            public byte[] GetBank(int i) => banks[i].ToArray();
            public (int bank, int addr) Position => (banks.Count - 1, 0x8000 + banks[^1].Count);

            public void Write(params byte[] cmd)
            {
                if (banks[^1].Count + cmd.Length >= BankSize)
                {
                    banks[^1].Add(bankCommand);
                    banks.Add(new List<byte>());
                }

                banks[^1].AddRange(cmd);
            }

            public void WriteFrame(List<byte[]> commands)
            {
                if (commands.Count == 0 && emptyFrames >= 0 && emptyFrames < 127)
                {
                    emptyFrames++;
                    return;
                }

                EndFrame();
                commands.ForEach(c => Write(c));
                emptyFrames = 0;
            }

            public void EndFrame()
            {
                if (emptyFrames >= 0)
                    Write((byte)(CmdEnd | emptyFrames));
                emptyFrames = -1;
            }
        }

        private readonly List<byte[]> waves = new List<byte[]>();
        private readonly List<(byte[] data, bool loop)> samples = new List<(byte[], bool)>();
        private int firstWaveBank;
        private int numVoices;

        private int GetWaveIndex(byte[] wave)
        {
            var idx = waves.FindIndex(w => ReferenceEquals(w, wave) || w.AsSpan().SequenceEqual(wave));
            if (idx < 0)
            {
                idx = waves.Count;
                waves.Add((byte[])wave.Clone());
            }
            return idx;
        }

        private int GetSampleIndex(byte[] data, bool loop)
        {
            var idx = samples.FindIndex(s => s.loop == loop && (ReferenceEquals(s.data, data) || s.data.AsSpan().SequenceEqual(data)));
            if (idx < 0)
            {
                idx = samples.Count;
                samples.Add((data, loop));
            }
            return idx;
        }

        private static bool AreEqual(Frame a, Frame b)
        {
            if (!a.Writes.SequenceEqual(b.Writes) || a.Events.Count != b.Events.Count)
                return false;

            for (int i = 0; i < a.Events.Count; i++)
            {
                var x = a.Events[i];
                var y = b.Events[i];
                if (x.Voice != y.Voice || x.Step != y.Step || x.Volume != y.Volume || x.Flag != y.Flag || (x.Data == null) != (y.Data == null) || (x.Data != null && !x.Data.AsSpan().SequenceEqual(y.Data)))
                    return false;
            }

            return true;
        }

        private static readonly int[] StateRegisters = { 0x00, 0x01, 0x02, 0x04, 0x05, 0x06, 0x08, 0x0a, 0x0b, 0x0c, 0x0e };

        private static void WriteRegisters(CommandWriter writer, List<Frame> frames, int loopFrame, out (int, int) loopPos)
        {
            var last = new int[0x18];
            var swept = false;

            Array.Fill(last, -1);
            loopPos = default;

            for (int i = 0; i < frames.Count; i++)
            {
                var commands = new List<byte[]>();
                var loop = i == loopFrame;

                if (loop)
                {
                    // Coming back from the end of the song, all the registers have to be like they were here.
                    writer.EndFrame();
                    loopPos = writer.Position;
                    foreach (var reg in StateRegisters)
                    {
                        if (last[reg] >= 0)
                            commands.Add(new[] { (byte)reg, (byte)last[reg] });
                    }
                }

                foreach (var (reg, value) in frames[i].Writes)
                {
                    // The smooth vibrato uses the sweep to change the period, after that we don't know what is in there.
                    swept |= reg == 0x17;

                    // The high bits of the squares restart the wave.
                    var always = reg == 0x03 || reg == 0x07 || reg == 0x17 || (swept && (reg & 0xf8) == 0);

                    if (always || last[reg] != value)
                        commands.Add(new[] { (byte)reg, (byte)value });

                    last[reg] = value;
                }

                writer.WriteFrame(commands);
            }

            writer.EndFrame();
        }

        private void WriteMixer(CommandWriter writer, List<Frame> frames, int loopFrame, out (int, int) loopPos)
        {
            var N = numVoices;

            var steps   = new int[N];
            var volumes = new int[N];
            var waveIdx = new int[N];

            Array.Fill(waveIdx, -1);
            loopPos = default;

            for (int i = 0; i < frames.Count; i++)
            {
                var commands = new List<byte[]>();
                var oldSteps   = (int[])steps.Clone();
                var oldVolumes = (int[])volumes.Clone();
                var oldWaves   = (int[])waveIdx.Clone();

                if (i == loopFrame)
                {
                    writer.EndFrame();
                    loopPos = writer.Position;
                    Array.Fill(oldSteps,   -1);
                    Array.Fill(oldVolumes, -1);
                    Array.Fill(oldWaves,   -1);
                }

                foreach (var e in frames[i].Events)
                {
                    if (e.Voice == PolyDpcmMixer.SampleVoice)
                    {
                        commands.Add(e.Data != null && e.Data.Length > 0 ? new[] { CmdSample, (byte)GetSampleIndex(e.Data, e.Flag) } : new[] { CmdSampleStop });
                    }
                    else if (e.Volume < 0)
                    {
                        commands.Add(new[] { (byte)(CmdPhase + e.Voice) });
                    }
                    else
                    {
                        steps  [e.Voice] = e.Step;
                        volumes[e.Voice] = e.Volume;
                        if (e.Data != null)
                            waveIdx[e.Voice] = GetWaveIndex(e.Data);
                    }
                }

                for (int v = 0; v < N; v++)
                {
                    if (steps[v] != oldSteps[v])
                        commands.Add(new[] { (byte)(CmdStep + v), (byte)steps[v], (byte)(steps[v] >> 8) });
                    if (waveIdx[v] != oldWaves[v] && waveIdx[v] >= 0)
                        commands.Add(new[] { (byte)(CmdWave + v), (byte)(0x80 | (firstWaveBank + waveIdx[v] * WaveSize / BankSize)), (byte)(waveIdx[v] % (BankSize / WaveSize)) });
                    if (volumes[v] != oldVolumes[v])
                        commands.Add(new[] { (byte)(CmdVolume + (v << 4) + volumes[v]) });
                }

                writer.WriteFrame(commands);
            }

            writer.EndFrame();
        }

        public bool Save(Project originalProject, string filename, int[] songIds, string name, string author, bool pal)
        {
            if (songIds.Length == 0)
                return false;

            if (songIds.Length > MaxSongs)
            {
                Log.LogMessage(LogSeverity.Warning, $"Too many songs, only the first {MaxSongs} will be in the ROM.");
                Array.Resize(ref songIds, MaxSongs);
            }

            var project = originalProject.DeepClone();
            project.DeleteAllSongsBut(songIds);
            numVoices = project.PolyDpcmVoices;

            var template = new byte[HeaderSize + BankSize * 4];
            using (var stream = typeof(PolyDpcmRomFile).Assembly.GetManifestResourceStream($"FamiStudio.Rom.rom_poly{numVoices}.nes"))
                stream.ReadExactly(template);

            var header = template[0..HeaderSize];
            var info   = template[HeaderSize..(HeaderSize + BankSize)];
            var screen = template[(HeaderSize + BankSize * 1)..(HeaderSize + BankSize * 2)];
            var code   = template[(HeaderSize + BankSize * 2)..(HeaderSize + BankSize * 3)];
            var chr    = template[(HeaderSize + BankSize * 3)..];

            // Plays the songs.
            var songs = new List<(Song song, List<Frame> frames, int loopFrame)>();

            foreach (var song in project.Songs)
            {
                var frames = new FramePlayer(pal, project.OutputsStereoAudio).GetFrames(song, out var loopFrame);

                if (loopFrame >= 0)
                {
                    // Most of the time the first loop is the same as the second one, then one is enough.
                    var length = frames.Count - loopFrame;
                    if (length > 0 && loopFrame >= length && Enumerable.Range(0, length).All(i => AreEqual(frames[loopFrame - length + i], frames[loopFrame + i])))
                    {
                        frames.RemoveRange(loopFrame, length);
                        loopFrame -= length;
                    }
                }
                else
                {
                    // Silence at the end, forever.
                    var end = new Frame();
                    end.Writes.AddRange(new[] { (0x00, 0x30), (0x04, 0x30), (0x08, 0x80), (0x0c, 0x30) });
                    for (int v = 0; v < numVoices; v++)
                        end.Events.Add(new PolyDpcmStream.Event() { Voice = v });
                    end.Events.Add(new PolyDpcmStream.Event() { Voice = PolyDpcmMixer.SampleVoice });
                    loopFrame = frames.Count;
                    frames.Add(end);
                }

                foreach (var e in frames.SelectMany(f => f.Events))
                {
                    if (e.Data == null || e.Data.Length == 0)
                        continue;
                    if (e.Voice != PolyDpcmMixer.SampleVoice)
                        GetWaveIndex(e.Data);
                    else
                        GetSampleIndex(e.Data, e.Flag);
                }

                songs.Add((song, frames, loopFrame));
            }

            if (samples.Count > MaxSamples)
            {
                Log.LogMessage(LogSeverity.Error, $"There are {samples.Count} different samples or loops, the limit is {MaxSamples}.");
                return false;
            }

            // Bank 0 is the information and bank 1 draws the screen. Then : waves, samples, and both lists.
            firstWaveBank = 2;

            var waveBytes       = waves.SelectMany(w => w).ToArray();
            var sampleBytes     = samples.SelectMany(s => s.data).ToArray();
            var firstSampleBank = firstWaveBank + Utils.DivideAndRoundUp(waveBytes.Length, BankSize);
            var firstMixerBank  = firstSampleBank + Utils.DivideAndRoundUp(sampleBytes.Length, BankSize);
            var mixer           = new CommandWriter(CmdBank);
            var registers       = new CommandWriter(RegBank);
            var starts          = new List<((int bank, int addr) mixer, (int bank, int addr) registers)>();
            var jumps           = new List<Action>();

            // The banks of the registers go after the ones of the mixer, so they aren't known until that one is done.
            foreach (var (song, frames, loopFrame) in songs)
            {
                var start = mixer.Position;
                WriteMixer(mixer, frames, loopFrame, out var loopPos);
                mixer.Write(CmdJump, (byte)(0x80 | (firstMixerBank + loopPos.Item1)), (byte)loopPos.Item2, (byte)(loopPos.Item2 >> 8));
                starts.Add((start, default));
            }

            var firstRegisterBank = firstMixerBank + mixer.NumBanks;

            for (int i = 0; i < songs.Count; i++)
            {
                var start = registers.Position;
                WriteRegisters(registers, songs[i].frames, songs[i].loopFrame, out var loopPos);
                registers.Write(RegJump, (byte)(0x80 | (firstRegisterBank + loopPos.Item1)), (byte)loopPos.Item2, (byte)(loopPos.Item2 >> 8));
                starts[i] = (starts[i].mixer, start);

                Log.LogMessage(LogSeverity.Info, $"Song '{songs[i].song.Name}' : {songs[i].frames.Count} frames.");
            }

            var numBanks = Math.Max(4, Utils.NextPowerOfTwo(firstRegisterBank + registers.NumBanks + 1));

            if (numBanks > MaxBanks)
            {
                Log.LogMessage(LogSeverity.Error, $"The ROM would need {(firstRegisterBank + registers.NumBanks + 1) * BankSize / 1024} KB, and the limit is {MaxBanks * BankSize / 1024} KB. Try exporting fewer songs.");
                return false;
            }

            // Information.
            EncodeAndCenterString(name).CopyTo(info, NameRow * 32 + 2);
            EncodeAndCenterString(author).CopyTo(info, AuthorRow * 32 + 2);
            info[InfoNumSongs] = (byte)(songs.Count - 1);

            var pos = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var o = InfoSamples + i * 8;
                var length = Math.Min(0xffff, samples[i].data.Length);
                if (length != samples[i].data.Length)
                    Log.LogMessage(LogSeverity.Warning, $"A sample is too long, only the first {length / PolyDpcmMixer.GetSampleRate(pal):0} seconds will be played.");
                var addr = 0xa000 + pos % BankSize;
                info[o + 0] = (byte)(0x80 | (firstSampleBank + pos / BankSize));
                info[o + 1] = (byte)addr;
                info[o + 2] = (byte)(addr >> 8);
                info[o + 3] = (byte)length;
                info[o + 4] = (byte)(length >> 8);
                info[o + 5] = (byte)(samples[i].loop ? 1 : 0);
                pos += samples[i].data.Length;
            }

            for (int i = 0; i < songs.Count; i++)
            {
                var o = InfoSongs + i * SongSize;
                EncodeAndCenterString(songs[i].song.Name).CopyTo(info, o);
                info[o + SongNameSize + 0] = (byte)(0x80 | (firstMixerBank + starts[i].mixer.bank));
                info[o + SongNameSize + 1] = (byte)starts[i].mixer.addr;
                info[o + SongNameSize + 2] = (byte)(starts[i].mixer.addr >> 8);
                info[o + SongNameSize + 3] = (byte)(0x80 | (firstRegisterBank + starts[i].registers.bank));
                info[o + SongNameSize + 4] = (byte)starts[i].registers.addr;
                info[o + SongNameSize + 5] = (byte)(starts[i].registers.addr >> 8);
            }

            // The tables of the mixer are the same ones that the app uses.
            PolyDpcmMixer.BitsTable.CopyTo(code, TableBits);
            Buffer.BlockCopy(PolyDpcmMixer.MoveTable, 0, code, TableMove, 256);
            PolyDpcmMixer.GetVolumeTable(numVoices).CopyTo(code, TableVolume);
            Array.Fill(code, (byte)PolyDpcmMixer.GetSampleSilence(numVoices), TableSilence, 256);

            var prg = new byte[numBanks * BankSize];
            info.CopyTo(prg, 0);
            screen.CopyTo(prg, BankSize);
            waveBytes.CopyTo(prg, firstWaveBank * BankSize);
            sampleBytes.CopyTo(prg, firstSampleBank * BankSize);
            for (int i = 0; i < mixer.NumBanks; i++)
                mixer.GetBank(i).CopyTo(prg, (firstMixerBank + i) * BankSize);
            for (int i = 0; i < registers.NumBanks; i++)
                registers.GetBank(i).CopyTo(prg, (firstRegisterBank + i) * BankSize);
            code.CopyTo(prg, (numBanks - 1) * BankSize);

            header[4]  = (byte)(numBanks / 2);
            header[12] = (byte)(pal ? 1 : 0);

            using (var file = File.Create(filename))
            {
                file.Write(header);
                file.Write(prg);
                file.Write(chr);
            }

            Log.LogMessage(LogSeverity.Info, $"{waves.Count} waves, {samples.Count} samples ({sampleBytes.Length} bytes), mixer {mixer.NumBanks * BankSize / 1024} KB, registers {registers.NumBanks * BankSize / 1024} KB.");
            Log.LogMessage(LogSeverity.Info, $"ROM export successful, final file size {HeaderSize + prg.Length + chr.Length} bytes.");

            return true;
        }
    }
}
