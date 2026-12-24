using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FamiStudio;

// The demo of the UM5100 : a baseball game, like the cartridge. The voices are made with "Voice from text", nothing comes from the game.
partial class Program
{
    static void Demo6()
    {
        const int R = 33144, S = 6; var p = NewProject(ExpansionType.Um5100Mask, out var song, 14); p.Name = "UM5100 demo"; p.Author = "FamicloneStudio"; song.Name = "Ninth inning"; var mix = p.ExpansionMixerSettings; mix[ExpansionType.Um5100].Override = true; mix[ExpansionType.Um5100].VolumeDb = 3.5f; mix[ExpansionType.None].Override = true; mix[ExpansionType.None].VolumeDb = -3.0f; song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache(); var rnd = new Random(16);
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray(); int K(string n) => Note.FromFriendlyName(n);
        // Voices.
        var names = TextToSpeech.GetVoiceNames(); var en = Math.Max(0, Array.FindIndex(names, n => n.Contains("English"))); string[] vn = { "Play ball", "Strike one", "Strike two", "Out", "Home run" }, vt = { "Play ball!", "Strike one!", "Strike two!", "Strike three! You're out!", "It's a home run!" }; var voices = p.CreateInstrument(ExpansionType.None, "Umpire (UM5100)"); var secs = new double[5];
        for (int i = 0; i < 5; i++)
        {
            var f = Path.Combine(Voices, $"demo6-{i}.wav"); if (!File.Exists(f)) WaveFile.Save(TextToSpeech.Speak(vt[i], en, 0, 0), f, 22050, 1);
            var w = WaveFile.Load(f, out var r); var a = Math.Max(0, Array.FindIndex(w, v => Math.Abs((int)v) > 500) - 200); var b = Math.Min(w.Length - 1, Array.FindLastIndex(w, v => Math.Abs((int)v) > 500) + 1200); w = w[a..b];
            // A bit more treble and an even loudness : the board has a dark filter.
            var o = new double[w.Length]; double env = 0; for (int k = 1; k < w.Length; k++) { var x = w[k] + 0.8 * (w[k] - w[k - 1]) * (r / 8000.0); env = Math.Max(Math.Abs(x), env * Math.Exp(-1.0 / (0.05 * r))); o[k] = x / Math.Pow(env + 1500, 0.5); } var top = o.Max(Math.Abs); w = o.Select(v => (short)(v / top * 31000)).ToArray(); secs[i] = w.Length / (double)r;
            voices.MapDPCMSample(C4 + i, p.CreateDPCMSampleFromWavData(vn[i], w, r), 15);
        }
        double ph = 0; var kick = Gen(0.2, t => { ph += 2 * Math.PI * (50 + 230 * Math.Exp(-t * 38)) / R; return Math.Sin(ph) * Math.Exp(-t * 12); }); double lo = 0; double Low(double c) { lo += ((rnd.NextDouble() * 2 - 1) - lo) * c; return lo; } var snare = Gen(0.17, t => 1.3 * Low(0.4) * Math.Exp(-t * 17) + 0.5 * Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 24)); double tp = 0; var tom = Gen(0.24, t => { tp += 2 * Math.PI * (95 + 90 * Math.Exp(-t * 18)) / R; return Math.Sin(tp) * Math.Exp(-t * 10); });
        var kit = p.CreateInstrument(ExpansionType.None, "Drums"); kit.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Kick", kick, R), 15); kit.MapDPCMSample(C4 + 1, p.CreateDPCMSampleFromWavData("Snare", snare, R), 15); kit.MapDPCMSample(C4 + 2, p.CreateDPCMSampleFromWavData("Tom", tom, R), 15);
        Instrument Sq(string n, int len, int from, int to, int duty) { var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len; for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1)); var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i; }
        var organ = Sq("Organ", 30, 12, 8, 2); var stab = Sq("Stab", 10, 8, 1, 1); var hat = Sq("Hat", 4, 7, 1, 0); var bass = p.CreateInstrument(ExpansionType.None, "Bass"); void N(int type, int pat, int step, int n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, Note.GetFriendlyName(n), i, Math.Max(1, len * S - 1), vol);
        void Say(int bar, int step, int v) { var ch = song.GetChannelByType(ChannelType.Um5100Sample); var pt = ch.PatternInstances[bar] ?? ch.CreatePatternAndInstance(bar); var nt = pt.GetOrCreateNoteAt(step * S); nt.Value = (byte)(C4 + v); nt.Instrument = voices; nt.Duration = (int)(secs[v] * 60.0988 + 4); }
        string[] root = { "C3", "A2", "D3", "G2" }; string[][] chords = { new[] { "E3", "G3", "C4" }, new[] { "E3", "G3", "C#4" }, new[] { "F3", "A3", "D4" }, new[] { "F3", "G3", "B3" } };
        (int, string, int)[][] tuneA = { new[] { (0, "E4", 3), (3, "G4", 3), (6, "E4", 2), (8, "C4", 4), (12, "D4", 2), (14, "E4", 2) }, new[] { (0, "C#4", 3), (3, "E4", 3), (6, "G4", 4), (10, "F4", 2), (12, "E4", 4) }, new[] { (0, "F4", 3), (3, "A4", 3), (6, "F4", 2), (8, "D4", 4), (12, "E4", 2), (14, "F4", 2) }, new[] { (0, "D4", 3), (3, "B3", 3), (6, "G3", 4), (10, "A3", 2), (12, "B3", 4) } };
        (int, string, int)[][] tuneB = { new[] { (0, "G4", 6), (6, "E4", 2), (8, "G4", 2), (10, "A4", 2), (12, "G4", 4) }, new[] { (0, "A4", 6), (6, "G4", 2), (8, "E4", 2), (10, "C#4", 2), (12, "E4", 4) }, new[] { (0, "F4", 6), (6, "D4", 2), (8, "F4", 2), (10, "A4", 2), (12, "F4", 4) }, new[] { (0, "G4", 4), (4, "F4", 4), (8, "D4", 4), (12, "B3", 4) } };
        Say(0, 0, 0); Say(3, 8, 1); Say(5, 8, 2); Say(7, 8, 3); Say(12, 4, 4);
        for (int b = 0; b < 14; b++)
        {
            if (b == 0) { N(ChannelType.Square2, b, 8, K("G3"), organ, 4, 8); N(ChannelType.Triangle, b, 8, K("G2"), bass, 4, 15); N(ChannelType.Square2, b, 12, K("B3"), organ, 4, 8); N(ChannelType.Triangle, b, 12, K("G2"), bass, 4, 15); continue; }
            if (b == 13) { N(ChannelType.Dpcm, b, 0, C4, kit, 4, 15); N(ChannelType.Triangle, b, 0, K("C3"), bass, 10, 15); N(ChannelType.Square1, b, 0, K("C4"), organ, 10, 11); N(ChannelType.Square2, b, 0, K("E3"), organ, 10, 8); continue; }
            var c = (b - 1) % 4; var solo = b is 9 or 10; // Bars 9 and 10 : the UM5100 plays the drums.
            foreach (var (s, x) in solo ? new[] { (0, 0), (2, 0), (4, 1), (7, 0), (8, 0), (10, 2), (12, 1), (14, 2), (15, 2) } : new[] { (0, 0), (4, 1), (8, 0), (10, 0), (12, 1) }) N(solo ? ChannelType.Um5100Sample : ChannelType.Dpcm, b, s, C4 + x, kit, 1, 15);
            foreach (var s in new[] { 0, 4, 8, 12 }) N(ChannelType.Triangle, b, s, K(root[c]) + (s is 4 or 12 ? 7 : 0), bass, 2, 15); for (int s = 2; s < 16; s += 4) N(ChannelType.Noise, b, s, K("C5"), hat, 1, 8);
            foreach (var s in new[] { 2, 6, 10, 14 }) N(ChannelType.Square2, b, s, K(chords[c][s / 4 % 3]), stab, 2, 7); if (!solo) foreach (var (s, n, l) in b < 9 ? tuneA[c] : tuneB[c]) if (!((b is 3 or 5 or 7) && s >= 8) && b != 8 && !(b == 12 && s >= 4)) N(ChannelType.Square1, b, s, K(n), organ, l, 11);
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var dir = Path.Combine(Demos, "UM5100 Demo"); Directory.CreateDirectory(dir); var file = Path.Combine(dir, "UM5100 demo"); new ProjectFile().Save(p, file + ".fms"); var ix = song.GetChannelByType(ChannelType.Um5100Sample).Index;
        void Exp(string n, long m) { var w = Render(song, m); WaveFile.Save(w, file + n + ".wav", 44100, 1); Console.WriteLine($"  {(n == "" ? "all" : n),-16} {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"); }
        Exp("", -1L); Exp(" - UM5100 only", 1L << ix); var back = new ProjectFile().Load(file + ".fms"); Console.WriteLine($"  loaded again : same sound {Render(back.Songs[0]).SequenceEqual(WaveFile.Load(file + ".wav", out _))}, voices {string.Join(", ", secs.Select(s => $"{s:0.00} s"))} (a bar is {16 * S / 60.0988:0.00} s)");
        double Rms(short[] w, double a, double b) { var q = w.Skip((int)(a * 44100)).Take((int)((b - a) * 44100)).ToArray(); return Math.Sqrt(q.Average(v => (double)v * v)); } var bar = 16 * S / 60.0988; var um = Render(song, 1L << ix); var rest = Render(song, ~(1L << ix)); foreach (var (n, bb, st, v) in new[] { ("strike one", 3, 8, 1), ("out", 7, 8, 3), ("home run", 12, 4, 4) }) { var t = (bb + st / 16.0) * bar; Console.WriteLine($"  {n} : voice {20 * Math.Log10(Rms(um, t, t + secs[v]) / Rms(rest, t, t + secs[v])):+0.0;-0.0} dB against the music"); }
    }
}
