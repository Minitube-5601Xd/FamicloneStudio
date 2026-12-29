using System;
using System.IO;
using System.Linq;
using FamiStudio;

// "integrity <folder or .fms>..." : opens songs and looks for envelopes with values that the app doesn't allow. The self-checks
// of a debug build stop at the first one, this lists all of them.
partial class Program
{
    // "allchips <out.fms>" : one instrument for each chip, one note of it in each channel, random envelopes and waves. For the robot of Fuzz170.cs.
    static void AllChips(string file)
    {
        Init.InitializeBaseSystems(true); var rnd = new Random(7); var p = new Project(); p.SetExpansionAudioMask(int.TryParse(Environment.GetEnvironmentVariable("CHIPS"), out var chips) ? chips : ExpansionType.AllMask, 8); var song = p.CreateSong("Test"); song.SetLength(4);
        var smp = p.CreateDPCMSampleFromWavData("Tone", Enumerable.Range(0, 8000).Select(i => (short)(Math.Sin(i * i * 0.00002) * 20000)).ToArray(), 16000); var arp = p.CreateArpeggio("Arp"); arp.Envelope.Length = 3; arp.Envelope.Values[1] = 4; arp.Envelope.Values[2] = 7;
        for (int e = 0; e < ExpansionType.Count; e++)
        {
            if (!ExpansionType.NeedsExpansionInstrument(e) && e != ExpansionType.None) continue; Instrument inst; try { inst = p.CreateInstrument(e, "Inst " + ExpansionType.InternalNames[e]); } catch (Exception x) { Console.WriteLine($"  {ExpansionType.InternalNames[e]}: {x.Message}"); continue; } if (inst == null) continue;
            if (e == ExpansionType.None) for (int n = 25; n < 61; n += 5) inst.MapDPCMSample(n, smp, n % 16, n % 2 == 0);
            if (inst.IsN163) { inst.N163WaveSize = 32; inst.N163WaveCount = 3; inst.N163WavePreset = WavePresetType.Custom; } if (inst.IsFds || inst.IsPolyDpcm) { inst.FdsWaveCount = 4; inst.FdsWavePreset = WavePresetType.Custom; if (inst.IsFds) inst.FdsModPreset = WavePresetType.Custom; }
            for (int t = 0; t < EnvelopeType.Count; t++) if (inst.Envelopes[t] is Envelope v && v.CanResize && t != EnvelopeType.WaveformRepeat) { bool wave = t == EnvelopeType.N163Waveform || t == EnvelopeType.FdsWaveform || t == EnvelopeType.FdsModulation; if (!wave) v.Length = 8; Envelope.GetMinMaxValueForType(inst, t, out var min, out var max); for (int i = 0; i < v.Length; i++) v.Values[i] = (sbyte)(t == EnvelopeType.Pitch ? 0 : wave ? rnd.Next(min, max + 1) : rnd.Next(Math.Max(min, -12), Math.Min(max, 12) + 1)); if (t == EnvelopeType.Volume) { v.Loop = 2; v.Release = 5; } }
            foreach (var c in song.Channels.Where(c => c.SupportsInstrument(inst))) for (int k = 0; k < 4; k += 1 + rnd.Next(2)) { if (c.PatternInstances[k] != null) continue; var pat = c.CreatePattern(); c.PatternInstances[k] = pat; for (int n = 0; n + 20 <= song.PatternLength; n += 30) { var note = pat.GetOrCreateNoteAt(n); note.Value = (byte)(25 + rnd.Next(36)); note.Instrument = inst; note.Duration = 20; note.Release = rnd.Next(2) * 10; if (rnd.Next(3) == 0) note.Volume = (byte)rnd.Next(16); if (rnd.Next(6) == 0 && c.SupportsArpeggios) note.Arpeggio = arp; if (rnd.Next(6) == 0 && c.SupportsSlideNotes) note.SlideNoteTarget = (byte)(note.Value + 5); } }
        }
        foreach (var c in song.Channels) foreach (var pat in c.Patterns) { pat.RemoveUnsupportedChannelFeatures(); pat.DeleteEmptyNotes(); }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); Console.WriteLine($"  {song.Channels.Length} channels, {p.Instruments.Count} instruments, saved: {new ProjectFile().Save(p, file)}");
    }

    static void Integrity(string[] paths)
    {
        Init.InitializeBaseSystems(true);
        foreach (var f in paths.SelectMany(p => Directory.Exists(p) ? Directory.GetFiles(p, "*.fms", SearchOption.AllDirectories) : new[] { p }))
        {
            Project p = null; try { p = new ProjectFile().Load(f); } catch (Exception e) { Console.WriteLine($"{Path.GetFileName(f)}: {e.Message}"); }
            if (p == null) { Console.WriteLine($"{Path.GetFileName(f)}: can't be opened"); continue; } int bad = 0;
            foreach (var i in p.Instruments) for (int t = 0; t < EnvelopeType.Count; t++) { var e = i.Envelopes[t]; if (e == null) { if (i.IsEnvelopeActive(t)) { bad++; Console.WriteLine($"    {i.Name}: no {EnvelopeType.InternalNames[t]}"); } continue; } Envelope.GetMinMaxValueForType(i, t, out var min, out var max); var v = e.Values.Take(e.Length).ToArray(); if (v.Any(x => x < min || x > max)) { bad++; Console.WriteLine($"    {i.Name} ({ExpansionType.InternalNames[i.Expansion]}): {EnvelopeType.InternalNames[t]} {v.Min()}..{v.Max()}, allowed {min}..{max}"); } }
            var data = ProjectFile.SerializeProject(p, out _); var sw = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 5; k++) ProjectFile.SerializeProject(p, out _); var ms = sw.Elapsed.TotalMilliseconds / 5;
            Console.WriteLine($"{(bad == 0 ? "ok " : "BAD")} {Path.GetFileName(f)}: {data.Length} bytes {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))[..12]}"); Console.Error.WriteLine($"{ms,8:F1} ms {Path.GetFileName(f)}");
        }
    }
}
