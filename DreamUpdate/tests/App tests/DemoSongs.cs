using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using FamiStudio;

// The demo songs of 1.5.4 are written in Python ("demo songs/songs.py") : each one is a text file with samples, instruments and notes.
// This makes the FamiStudio project from it, with the code of the app, and exports it.
partial class Program
{
    static int Const(Type t, string n) => (int)(t.GetField(n) ?? throw new Exception($"{t.Name}.{n} ?")).GetValue(null);
    static string DbText(short[] w) { var m = w.Max(v => Math.Abs((int)v)); return $"{w.Length / 44100.0,6:0.0} s, peak {m,5}, RMS {Math.Sqrt(w.Average(v => (double)v * v)),5:0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"; }

    static Project BuildSong(string file, out Dictionary<string, string> opt)
    {
        var dir = Path.GetDirectoryName(file); var p = new Project(); Song song = null; var ins = new Dictionary<string, Instrument>(); var smp = new Dictionary<string, DPCMSample>(); var arp = new Dictionary<string, Arpeggio>(); opt = new Dictionary<string, string>(); var inv = CultureInfo.InvariantCulture; int per = 0;
        foreach (var line in File.ReadAllLines(file))
        {
            var t = line.Split('\t'); if (line.Length == 0 || line[0] == '#') continue;
            switch (t[0])
            {
                case "out": opt["out"] = t[1]; break;
                case "rompoly": opt["rompoly"] = t[1]; break; // Only the ROM, the one of the DPCM polyphony.
                case "rom": opt["rom"] = t[1]; break; // Also makes the NSF and the ROM.
                case "solo": opt["solo " + t[1]] = t[2]; break; // solo <name> <channel types>.
                case "project": p.Name = t[1]; p.Author = t[2]; p.Copyright = t[3]; break;
                case "expansions": p.SetExpansionAudioMask(t.Skip(1).Aggregate(0, (m, n) => m | Const(typeof(ExpansionType), n + "Mask"))); break;
                case "set": { var pi = typeof(Project).GetProperty(t[1]); pi.SetValue(p, Convert.ChangeType(t[2], pi.PropertyType, inv)); break; }
                case "mixer": { ref var m = ref p.ExpansionMixerSettings[Const(typeof(ExpansionType), t[1])]; m.Override = true; m.VolumeDb = float.Parse(t[2], inv); if (t.Length > 3) m.TrebleDb = float.Parse(t[3], inv); break; }
                case "song": // name, frames per step, steps per bar, steps per beat, bars, bar of the loop (-1 = none).
                    song = p.CreateSong(t[1]); song.SetLength(int.Parse(t[5])); song.ChangeFamiStudioTempoGroove(new[] { int.Parse(t[2]) }, false); per = int.Parse(t[2]) * int.Parse(t[3]); song.SetBeatLength(int.Parse(t[2]) * int.Parse(t[4])); song.SetDefaultPatternLength(per); song.InvalidateCumulativePatternCache(); if (int.Parse(t[6]) >= 0) song.SetLoopPoint(int.Parse(t[6])); break;
                case "inst": ins[t[1]] = p.CreateInstrument(Const(typeof(ExpansionType), t[2]), t[3]); break;
                case "patch": ins[t[1]].Vrc7Patch = byte.Parse(t[2]); break;
                case "env": // instrument, envelope, loop, release, values.
                    { var e = ins[t[1]].Envelopes[Const(typeof(EnvelopeType), t[2])]; var v = t[5].Split(' ').Select(int.Parse).ToArray(); e.Length = v.Length; for (int i = 0; i < v.Length; i++) e.Values[i] = (sbyte)v[i]; e.Loop = int.Parse(t[3]); e.Release = int.Parse(t[4]); break; }
                case "wave": // instrument, frames of each wave, values of all of them (64 each).
                    { var i = ins[t[1]]; var rep = t[2].Split(' ').Select(int.Parse).ToArray(); var v = t[3].Split(' ').Select(int.Parse).ToArray(); i.FdsWavePreset = WavePresetType.Custom; i.FdsWaveCount = (byte)rep.Length; for (int k = 0; k < v.Length; k++) i.FdsWaveformEnvelope.Values[k] = (sbyte)v[k]; for (int k = 0; k < rep.Length; k++) i.WaveformRepeatEnvelope.Values[k] = (sbyte)rep[k]; break; }
                case "arp": { var a = p.CreateArpeggio(t[1]); arp[t[1]] = a; var v = t[2].Split(' ').Select(int.Parse).ToArray(); a.Envelope.Length = v.Length; for (int i = 0; i < v.Length; i++) a.Envelope.Values[i] = (sbyte)v[i]; a.Envelope.Loop = 0; break; }
                case "sample": { var w = WaveFile.Load(Path.Combine(dir, t[2]), out var r); smp[t[1]] = p.CreateDPCMSampleFromWavData(t[1], w, r) ?? throw new Exception("sample " + t[1]); if (t.Length > 3) foreach (var kv in t.Skip(3).Select(x => x.Split('='))) { var pi = typeof(DPCMSample).GetProperty(kv[0]); pi.SetValue(smp[t[1]], Convert.ChangeType(kv[1], pi.PropertyType, inv)); } smp[t[1]].Process(); break; }
                case "map": ins[t[1]].MapDPCMSample(Note.FromFriendlyName(t[2]), smp[t[3]], 15); break;
                case "n": // channel, frame, note, instrument, frames, volume, effects.
                {
                    var ch = song.GetChannelByType(Const(typeof(ChannelType), t[1])); var f = int.Parse(t[2]); var pat = f / per; var pt = ch.PatternInstances[pat] ?? ch.CreatePatternAndInstance(pat); var n = pt.GetOrCreateNoteAt(f % per);
                    if (t[3] == "stop") { n.Value = Note.NoteStop; n.Duration = 1; break; }
                    if (t[3] != "") { n.Value = (byte)Note.FromFriendlyName(t[3]); n.Instrument = ins[t[4]]; n.Duration = int.Parse(t[5]); } if (t[6] != "") n.Volume = byte.Parse(t[6]);
                    foreach (var kv in t.Skip(7).Select(x => x.Split('=')))
                        switch (kv[0]) { case "vib": { var v = kv[1].Split(','); n.VibratoSpeed = byte.Parse(v[0]); n.VibratoDepth = byte.Parse(v[1]); break; } case "slide": n.SlideNoteTarget = (byte)Note.FromFriendlyName(kv[1]); break; case "vs": n.VolumeSlideTarget = byte.Parse(kv[1]); break; case "rel": n.Release = int.Parse(kv[1]); break; case "arp": n.Arpeggio = arp[kv[1]]; break; case "fine": n.FinePitch = sbyte.Parse(kv[1]); break; case "attack": n.HasAttack = kv[1] == "1"; break; default: throw new Exception(kv[0]); }
                    break;
                }
                default: throw new Exception(line);
            }
        }
        foreach (var c in song.Channels) { c.MergeIdenticalPatterns(); int k = 1; foreach (var pt in c.Patterns.ToArray()) c.RenamePattern(pt, "~" + k++); k = 1; foreach (var pt in c.Patterns.ToArray()) c.RenamePattern(pt, k++.ToString("00")); }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); return p;
    }

    // songs <text file> : makes the project and the WAV.
    // songs <text file> <part> <of> : only some of the channels, each one alone, to look at the mix, in "out/stems". The parts can run at the same time.
    static void DemoStems(string file, int part, int of)
    {
        var p = BuildSong(file, out var opt); var song = p.Songs[0]; var d = Path.Combine(Out, "stems", Path.GetFileNameWithoutExtension(file)); Directory.CreateDirectory(d); var used = song.Channels.Where(c => c.Patterns.Count > 0).ToArray();
        for (int i = part; i < used.Length; i += of) { var s = Render(song, 1L << used[i].Index); WaveFile.Save(s, Path.Combine(d, ChannelType.InternalNames[used[i].Type] + ".wav"), 44100, 1); var act = s.Chunk(4410).Select(c => Math.Sqrt(c.Average(v => (double)v * v))).ToArray(); var lim = act.Max() / 8; Console.WriteLine($"  {used[i].NameWithExpansion,-28} {DbText(s)}, RMS when it plays {act.Where(a => a > lim).DefaultIfEmpty(0).Average():0}"); }
    }

    static void DemoSong(string file)
    {
        var p = BuildSong(file, out var opt); var song = p.Songs[0]; var f = Path.Combine(Demos, opt["out"]); Directory.CreateDirectory(Path.GetDirectoryName(f)); new ProjectFile().Save(p, f + ".fms"); var w = Render(song); WaveFile.Save(w, f + ".wav", 44100, 1); Console.WriteLine($"  {"all",-20} {DbText(w)}");
        foreach (var kv in opt.Where(o => o.Key.StartsWith("solo "))) { var ty = kv.Value.Split(' ').Select(n => Const(typeof(ChannelType), n)).ToArray(); var m = song.Channels.Select((c, i) => ty.Contains(c.Type) ? 1L << i : 0).Aggregate((a, b) => a | b); var s = Render(song, m); WaveFile.Save(s, f + " - " + kv.Key[5..] + ".wav", 44100, 1); Console.WriteLine($"  {kv.Key[5..],-20} {DbText(s)}"); }
        if (opt.ContainsKey("rom")) ExportNes(p, f);
        if (opt.ContainsKey("rompoly")) Console.WriteLine($"  ROM {new RomFile().Save(p, f + ".nes", new[] { song.Id }, p.Name, p.Author, false)}, {new FileInfo(f + ".nes").Length / 1024} KB");
        var back = new ProjectFile().Load(f + ".fms"); Console.WriteLine($"  loaded again : same sound {Render(back.Songs[0]).SequenceEqual(w)}, {new FileInfo(f + ".fms").Length / 1024} KB");
    }

    static void ExportNes(Project p, string f) { var ids = p.Songs.Select(s => s.Id).ToArray(); var a = new NsfFile().Save(p, FamiToneKernel.FamiStudio, f + ".nsf", ids, p.Name, p.Author, p.Copyright, MachineType.NTSC, false); var b = new RomFile().Save(p, f + ".nes", ids, p.Name, p.Author, false); Console.WriteLine($"  NSF {a}, ROM {b}"); }

    // lower : the first 2 demos were made by hand, here their melodies go down an octave. Only once : it checks that they are still high.
    static void LowerFirstDemos()
    {
        foreach (var (file, types, rom) in new[] { ("PCM Demo/7-bit PCM demo", new[] { ChannelType.Square1 }, true), ("VT02 Demo/VT02 demo", new[] { ChannelType.Square1, ChannelType.Vt02Square1, ChannelType.Vt02Square2 }, false) })
        {
            var f = Path.Combine(Demos, file); var p = new ProjectFile().Load(f + ".fms"); var s = p.Songs[0]; var c5 = Note.FromFriendlyName("C5"); if (s.GetChannelByType(types[0]).Patterns.SelectMany(x => x.Notes.Values).Where(n => n.IsMusical).Min(n => n.Value) < c5) { Console.WriteLine($"  {file} : already low"); continue; }
            foreach (var t in types) foreach (var n in s.GetChannelByType(t).Patterns.SelectMany(x => x.Notes.Values).Where(n => n.IsMusical)) { n.Value -= 12; if (n.IsSlideNote) n.SlideNoteTarget -= 12; }
            p.ValidateIntegrity(); new ProjectFile().Save(p, f + ".fms"); var w = Render(s); Wav(Path.GetFileName(f) + ".wav", w); Console.WriteLine($"  {file} : {DbText(w)}"); if (rom) ExportNes(p, f);
        }
    }

    // ranges : notes used by each channel of each demo.
    static void DemoRanges()
    {
        foreach (var f in Directory.GetFiles(Demos, "*.fms", SearchOption.AllDirectories).OrderBy(f => f)) { var p = new ProjectFile().Load(f); foreach (var s in p.Songs) { Console.WriteLine($"  {Path.GetFileName(f)} / {s.Name}, {s.Length} patterns"); foreach (var c in s.Channels) { var n = c.Patterns.SelectMany(x => x.Notes.Values).Where(x => x.IsMusical).ToArray(); if (n.Length > 0) Console.WriteLine($"      {c.Type,3} {c.NameWithExpansion,-26} {n.Length,4} notes, {Note.GetFriendlyName(n.Min(x => x.Value)),-4} to {Note.GetFriendlyName(n.Max(x => x.Value)),-4} {string.Join(", ", n.Select(x => x.Instrument?.Name).Distinct())}"); } } }
    }
}
