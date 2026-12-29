using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FamiStudio;

// The ROM of the DPCM polyphony : "polyrom [song.fms]". Writes the ROM and the bytes that the DPCM channel has to play, to compare them with an emulator ("../DPCM polyphony in a ROM").
partial class Program
{
    static Project PolyTestSong()
    {
        var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 4); p.Name = "Test ROM"; p.Author = "FamicloneStudio"; song.Name = "Every command"; song.SetLoopPoint(1);
        var tri = PolyInst(p, "Tri", WavePresetType.Triangle); var saw = PolyInst(p, "Saw", WavePresetType.Sawtooth); var sq = PolyInst(p, "Sq", WavePresetType.Square50); var dec = saw.Envelopes[EnvelopeType.Volume]; dec.Length = 30; for (int i = 0; i < 30; i++) dec.Values[i] = (sbyte)(15 - i / 2);
        var kit = p.CreateInstrument(ExpansionType.None, "Kit"); kit.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Long", Sine(22050, 180, 3.5, 0.9), 22050), 15); kit.MapDPCMSample(C4 + 1, p.CreateDPCMSampleFromWavData("Loop", Sine(22050, 300, 0.05, 0.9), 22050), 15, true); kit.MapDPCMSample(C4 + 2, p.CreateDPCMSampleFromWavData("Short", Sine(22050, 90, 0.1, 0.9), 22050), 15);
        var lead = p.CreateInstrument(ExpansionType.None, "Lead"); var L = song.PatternLength; string[] ns = { "A2", "C3", "E3", "G3", "A3", "D3", "F3", "C4" };
        for (int b = 0; b < 4; b++)
        {
            for (int i = 0; i < 8; i++) { Put(song, ChannelType.PolyDpcm1, b, i * L / 8, ns[(i + b) % 8], i % 3 == 0 ? saw : tri, L / 8 - 2, 15 - i % 4); if (i % 2 == 0) Put(song, ChannelType.PolyDpcm2, b, i * L / 8 + 3, ns[(i * 3 + b) % 8], sq, L / 4 - 5, 8 + b); Put(song, ChannelType.Square1, b, i * L / 8, ns[(i * 5) % 8], lead, L / 8 - 3, 10); }
            var n = Put(song, ChannelType.PolyDpcm3, b, 0, "A1", saw, L - 10, 15); n.SlideNoteTarget = (byte)Note.FromFriendlyName("A2"); var vib = Put(song, ChannelType.Square2, b, 0, "A2", lead, L - 4, 6); vib.VibratoSpeed = 5; vib.VibratoDepth = 6; Put(song, ChannelType.Triangle, b, 0, "A2", lead, L / 2); Put(song, ChannelType.Noise, b, L / 4, "A5", lead, 5, 9);
            Put(song, ChannelType.Dpcm, b, 0, b == 0 ? "C4" : b == 1 ? "C#4" : "D4", kit, b == 0 ? L - 1 : 60);
        }
        Put(song, ChannelType.Dpcm, 2, L / 2, "C4", kit, L); song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); return p;
    }

    // Several songs, and the first one ends : "polysongs", then "polyrom polysongs.fms".
    static void PolySongs()
    {
        var p = PolyTestSong(); p.Name = "Three songs"; var end = p.CreateSong("The one that ends"); end.SetLength(2); end.SetLoopPoint(-1); var inst = p.Instruments.First(i => i.IsPolyDpcm); var L = end.PatternLength;
        for (int c = 0; c < 3; c++) for (int i = 0; i < 4; i++) Put(end, ChannelType.PolyDpcm1 + c, i / 2, i % 2 * L / 2, new[] { "D2", "A2", "D3" }[c], inst, L / 2 - 4, 15); Put(end, ChannelType.Triangle, 0, 0, "D2", inst: p.Instruments.First(i => i.Name == "Lead"), L, 15); end.InvalidateCumulativePatternCache();
        var last = p.CreateSong("A name that is much longer than the screen of a NES"); last.SetLength(1); last.SetLoopPoint(0); Put(last, ChannelType.PolyDpcm2, 0, 0, "A2", inst, L - 10, 15); last.InvalidateCumulativePatternCache(); p.MoveSong(end, null); p.ValidateIntegrity();
        new ProjectFile().Save(p, "polysongs.fms"); var q = new ProjectFile().Load("polysongs.fms"); Console.WriteLine("  songs : " + string.Join(" / ", q.Songs.Select(s => s.Name + (s.LoopPoint < 0 ? " (ends)" : ""))));
    }

    static void PolyRom(string file)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var p = file != null ? new ProjectFile().Load(file) : PolyTestSong(); if (file == null) new ProjectFile().Save(p, "polyrom.fms"); 
        foreach (var pal in new[] { false, true })
        {
            var sfx = pal ? "_pal" : "_ntsc"; var sw = System.Diagnostics.Stopwatch.StartNew(); var ok = new RomFile().Save(p, "polyrom" + sfx + ".nes", p.Songs.Select(s => s.Id).ToArray(), p.Name, p.Author, pal); Console.WriteLine($"  ROM{sfx} : {ok}, {new FileInfo("polyrom" + sfx + ".nes").Length} bytes, {sw.ElapsedMilliseconds} ms");
            var fp = Asm.GetType("FamiStudio.PolyDpcmRomFile").GetNestedType("FramePlayer", BF); var pl = Activator.CreateInstance(fp, pal, p.OutputsStereoAudio); var a = new object[] { p.Songs[0], 0 }; var frames = ((IEnumerable)fp.GetMethod("GetFrames").Invoke(pl, a)).Cast<object>().ToArray(); var loop = (int)a[1]; var ev = frames[0].GetType().GetField("Events");
            foreach (var dendy in pal ? new[] { false } : new[] { false, true }) { if (dendy) { sfx = "_dendy"; var rom = File.ReadAllBytes("polyrom_ntsc.nes"); rom[12] = 3; File.WriteAllBytes("polyrom_dendy.nes", rom); }
            var m = new PolyDpcmMixer(p.PolyDpcmVoices); var o = new List<byte>(); int acc = 0, min = pal ? 83 : dendy ? 82 : 68, add = pal ? 95 : dendy ? 80 : 809, per = pal ? 800 : 864; int N() { acc += add; if (acc >= per) { acc -= per; return min + 1; } return min; } for (int i = 0; i < 3; i++) o.Add(0x55); for (int i = N(); i > 0; i--) o.Add(m.NextByte());
            for (int f = 0, k = 0; k < 3600; k++, f++)
            {
                if (f == frames.Length) { if (loop < 0) { for (int v = 0; v < m.NumVoices; v++) m.SetVoice(v, 0, 0, null); m.StartSample(null, false); f--; } else f = loop; }
                if (f < frames.Length && (loop >= 0 || k < frames.Length)) foreach (var e in (List<PolyDpcmStream.Event>)ev.GetValue(frames[f])) { if (e.Voice == PolyDpcmMixer.SampleVoice) m.StartSample(e.Data, e.Flag); else if (e.Volume < 0) m.ResetPhase(e.Voice); else m.SetVoice(e.Voice, e.Step, e.Volume, e.Data); }
                for (int i = N(); i > 0; i--) o.Add(m.NextByte());
            }
            File.WriteAllBytes("polyrom" + sfx + ".bin", o.ToArray()); Console.WriteLine($"  expected : {o.Count} bytes, {frames.Length} frames, loop at {loop}"); }
        }
    }
}
