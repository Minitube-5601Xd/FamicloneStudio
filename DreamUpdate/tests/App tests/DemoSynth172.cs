using System; using System.Collections.Generic; using System.IO; using System.Linq; using FamiStudio;

// "Night Bus Home", the demo of 1.7.2 : MXM-1, and every sound comes from the sample synth. No samples of anything.
partial class Program
{
    static void DemoSynth(string folder)
    {
        const string name = "Night Bus Home"; var p = new Project(); p.Name = name; p.Author = "FamicloneStudio"; p.SetExpansionAudioMask(ExpansionType.Mxm1Mask); p.Mxm1Echo = 2; p.Mxm1EchoTime = 3; var song = p.CreateSong(name); song.ChangeFamiStudioTempoGroove(new[] { 11 }, false); song.SetDefaultPatternLength(16 * song.NoteLength); song.SetBeatLength(4 * song.NoteLength);
        var way = SampleOnChips.Ways.First(w => w.Expansion == ExpansionType.Mxm1); var fps = NesApu.FpsNTSC;
        Instrument Make(string preset, int first, int count, bool held, params (SynthParam, int)[] changes)
        {
            var i = Array.FindIndex(SampleSynth.Presets, q => q.Name == preset); var pt = SampleSynth.Presets[i].Patch.Clone().Set(changes); var syn = new SampleSynth(pt); var set = new SampleSet(syn, new SampleSet.Options() { Way = way, FirstNote = first, NumNotes = count, Loop = held, Share = !held }, p.Tuning, false); set.Render(); var env = syn.GetFrameEnvelope(fps, out var hold);
            Console.WriteLine($"  {preset,-10} {set.Samples.Count,2} samples, {set.GetSize(p) / 1024.0,6:0.0} KB"); return set.AddToProject(p, preset, $"kind=Synth;chip={Array.IndexOf(SampleOnChips.Ways, way)};key={first};num={count};hold={(held ? 1 : 0)};share={(held ? 0 : 1)};name={Uri.EscapeDataString(preset)};pre={i};{pt}", null, env, hold);
        }
        int N(string s) { var names = new[] { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" }; return Array.IndexOf(names, s[..^1]) + 12 * (s[^1] - '0') + 1; }
        var bass  = Make("Reese Bass", N("A0"), 24, true, (SynthParam.Cutoff, 44), (SynthParam.Decay, 62), (SynthParam.Sustain, 70), (SynthParam.Release, 22));
        var pad   = Make("Strings", N("F#1"), 24, true, (SynthParam.Cutoff, 58), (SynthParam.Attack, 55), (SynthParam.Release, 66));
        var lead  = Make("Lead", N("G#2"), 18, true, (SynthParam.Cutoff, 68), (SynthParam.Attack, 14), (SynthParam.Decay, 66), (SynthParam.Sustain, 70), (SynthParam.Release, 48));
        var keys  = Make("E-Piano", N("F#2"), 25, false, (SynthParam.Length, 62));
        var kitSet = new SampleSet(DrumKits.Get(1), new SampleSet.Options() { Way = way, FirstNote = N("C2") }, p.Tuning, false); kitSet.Render(); var kit = kitSet.AddToProject(p, "Electro Kit", $"kind=DrumKit;chip={Array.IndexOf(SampleOnChips.Ways, way)};key={N("C2")};num=24;hold=0;share=0;name=Electro%20Kit;kit=1"); Console.WriteLine($"  the kit    16 samples, {kitSet.GetSize(p) / 1024.0,6:0.0} KB");

        // Bars : the chord, its bass, and where the arpeggio goes.
        var chords = new Dictionary<string, (string bass, string[] pad, string[] arp)>
        {
            ["Em"] = ("E1", new[] { "G2", "B2", "E2" }, new[] { "E3", "B2", "G3", "B3" }), ["C"] = ("C1", new[] { "G2", "B2", "E2" }, new[] { "E3", "G2", "B3", "G3" }), ["G"] = ("G1", new[] { "G2", "B2", "D2" }, new[] { "D3", "B2", "G3", "B3" }),
            ["D"] = ("D1", new[] { "F#2", "A2", "D2" }, new[] { "D3", "A2", "F#3", "A3" }), ["Am"] = ("A1", new[] { "G2", "C3", "E2" }, new[] { "E3", "C3", "G3", "C4" }), ["Bm"] = ("B0", new[] { "F#2", "B2", "D2" }, new[] { "D3", "B2", "F#3", "B3" }),
        };
        var verse  = new[] { "Em|B2:3 D3:3 E3:6 .:2 D3:2", "C|E3:3 D3:3 B2:8 .:2", "G|B2:3 D3:3 G3:4 F#3:2 D3:4", "D|F#3:6 E3:2 D3:4 A2:4", "Em|B2:3 D3:3 E3:6 .:2 F#3:2", "C|G3:3 F#3:3 E3:6 D3:4", "Am|C3:4 E3:4 A3:4 G3:4", "D|F#3:6 D3:2 E3:2 F#3:6" };
        var chorus = new[] { "C|G3:6 E3:2 G3:4 A3:4", "D|A3:3 F#3:3 D3:6 .:2 D3:2", "Em|B3:6 A3:2 G3:4 E3:4", "G|D3:3 G3:3 B2:8 .:2", "C|G3:6 E3:2 G3:4 B3:4", "D|A3:3 B3:3 A3:4 F#3:6", "Em|E3:12 .:2 D3:2", "Bm|D3:4 B2:4 D3:4 F#3:4" };
        var plain  = new[] { "Em|", "C|", "G|", "D|" }; var bridge = new[] { "Am|E3:8 G3:8", "Em|B2:12 .:4", "Am|C3:4 E3:4 G3:8", "D|F#3:14 .:2" }; var end = new[] { "C|G3:6 E3:2 G3:8", "D|F#3:6 D3:2 A2:8", "Em|E3:16", "Em|" };
        var bars = new List<(string bar, char part, int idx, int of)>(); void Part(char c, string[] b) { for (int i = 0; i < b.Length; i++) bars.Add((b[i], c, i, b.Length)); }
        Part('i', plain); Part('v', verse); Part('c', chorus); Part('b', bridge); Part('c', chorus); Part('e', end); song.SetLength(bars.Count);

        var ch = Enumerable.Range(0, 8).Select(i => song.GetChannelByType(ChannelType.Mxm1Pcm1 + i)).ToArray(); var L = song.NoteLength;
        void Put(int c, int bar, double step, double len, int note, Instrument inst, int vol, double release = 0) { var pat = ch[c].PatternInstances[bar] ?? ch[c].CreatePatternAndInstance(bar); var n = pat.GetOrCreateNoteAt((int)(step * L)); n.Value = (byte)note; n.Instrument = inst; n.Duration = (int)(len * L); n.Volume = (byte)Math.Max(1, Math.Round(vol * 0.72)); if (release > 0) n.Release = (int)(release * L); }
        // A held note goes on through its release, so it can start right before the next one.
        for (int b = 0; b < bars.Count; b++)
        {
            var (text, part, idx, of) = bars[b]; var cut = text.IndexOf('|'); var chord = chords[text[..cut]]; var last = idx == of - 1; var loud = part == 'c';
            // Drums.
            void Drum(int c, double step, string note, int vol) => Put(c, b, step, 4, N(note), kit, vol);
            if (part == 'v' || part == 'c')
            {
                foreach (var s in loud ? new[] { 0, 6, 8 } : idx % 2 == 0 ? new[] { 0, 8 } : new[] { 0, 7, 10 }) Drum(0, s, "C2", 15);
                if (!last) foreach (var s in new[] { 4, 12 }) Drum(0, s, loud ? "D#2" : "D2", loud ? 14 : 12); else { Drum(0, 4, "D2", 13); var fill = new[] { "A2", "A2", "G2", "F2" }; for (int k = 0; k < 4; k++) Drum(0, 12 + k, fill[k], 12 + k); }
                for (int s = 0; s < 16; s += 2) if (!(idx == 0 && s == 0)) Drum(1, s, s == 14 ? "A#2" : "F#2", s % 4 == 0 ? 7 : loud ? 9 : 6);
                if (idx == 0) Drum(1, 0, "C#3", 9);
            }
            else if (part == 'b') { Drum(0, 0, "C2", 13); Drum(0, 10, "C2", 9); if (last) for (int k = 0; k < 8; k++) Drum(0, 8 + k, "D2", 5 + k); else Drum(1, 8, "D#3", 6); }
            else if (part == 'e' && idx == 0) Drum(1, 0, "C#3", 9);
            // Bass.
            var root = N(chord.bass);
            if (part == 'v') { Put(2, b, 0, 3, root, bass, 13, 2.6); Put(2, b, 3, 5, root, bass, 11, 4); Put(2, b, 10, 2, root, bass, 11, 1.6); Put(2, b, 12, 4, root + (root + 12 < N("A2") ? 12 : 0), bass, 9, 3); }
            if (loud) for (int s = 0; s < 16; s += 2) Put(2, b, s, 2, root + (s == 6 || s == 14 ? 12 : 0), bass, s % 4 == 0 ? 14 : 11, 1.7);
            if (part == 'b' || part == 'e') Put(2, b, 0, 16, root, bass, 11, 14);
            // Pads.
            for (int k = 0; k < 3; k++) Put(3 + k, b, 0, 16, N(chord.pad[k]), pad, loud ? 9 : part == 'v' ? 7 : 10, 14.5);
            // Keys.
            var order = new[] { 0, 1, 2, 3, 2, 1, 3, 2 };
            if (part != 'e' || idx < 2) for (int k = 0; k < 8; k++) Put(6, b, k * 2, 2, N(chord.arp[order[k]]), keys, (k % 4 == 0 ? 11 : 8) - (part == 'v' ? 2 : 0));
            else Put(6, b, 0, 16, N(idx == 2 ? "E3" : "B2"), keys, 11);
            // Lead.
            double at = 0; foreach (var t in text[(cut + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)) { var q = t.Split(':'); var len = double.Parse(q[1]); if (q[0] != ".") Put(7, b, at, len, N(q[0]), lead, loud ? 13 : 11, len > 3 ? len - 1 : len * 0.8); at += len; }
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity();
        var x = Render(song); int Peak(short[] w) => w.Max(v => Math.Abs((int)v)); Console.WriteLine($"  {bars.Count} bars, {DbText(x)}");
        // The chip wraps around instead of clipping. If it did, the voices one by one would add up to something else.
        p.Mxm1Echo = 0; var full = Render(song); var sum = new int[full.Length]; var line = ""; for (int c = 0; c < 8; c++) { var idx = Array.IndexOf(song.Channels, ch[c]); var w = Render(song, 1L << idx); line += $" {Peak(w)}"; for (int i = 0; i < Math.Min(sum.Length, w.Length); i++) sum[i] += w[i]; }
        p.Mxm1Echo = 2; Console.WriteLine($"  peak of each voice{line} ; the mix without echo {Peak(full)}, far from the sum of the voices {Enumerable.Range(0, full.Length).Max(i => Math.Abs(full[i] - sum[i]))}");
        Directory.CreateDirectory(folder); new ProjectFile().Save(p, Path.Combine(folder, name + ".fms")); WaveFile.Save(x, Path.Combine(folder, name + ".wav"), 44100, 1); Console.WriteLine($"  {new FileInfo(Path.Combine(folder, name + ".fms")).Length / 1024} KB, {p.Samples.Count} samples, {p.Instruments.Count} instruments");
        var q2 = new ProjectFile().Load(Path.Combine(folder, name + ".fms")); Console.WriteLine($"  loaded again : {(Render(q2.Songs[0]).SequenceEqual(x) ? "the same" : "DIFFERENT")}");
    }
}
