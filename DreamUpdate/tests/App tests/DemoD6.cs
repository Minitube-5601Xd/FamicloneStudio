using System;
using System.IO;
using System.Linq;
using FamiStudio;

// The demo of the LPC-D6 : a typing lesson, like the ones of the learning computers that had the chip. The voices are made with
// "Voice from text", nothing comes from a cartridge. The letters are also the tune : A, S (Es, E flat in German), D and F.
partial class Program
{
    static void Demo7()
    {
        const int R = 33144, S = 7, Bars = 20;
        var p = NewProject(ExpansionType.Tsp50C04Mask, out var song, Bars); p.Name = "LPC-D6 demo"; p.Author = "FamicloneStudio"; song.Name = "Typing lesson";
        var mix = p.ExpansionMixerSettings;
        mix[ExpansionType.Tsp50C04].Override = true; mix[ExpansionType.Tsp50C04].VolumeDb = 2.0f;
        mix[ExpansionType.None].Override = true; mix[ExpansionType.None].VolumeDb = -6.0f;
        song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache();

        // Voices.
        string[] texts = { "A.", "S.", "D.", "F.", "Welcome to your typing lesson.", "Very good!", "Now, faster!", "Lesson complete!" };
        string[] sampleNames = { "A", "S", "D", "F", "Welcome", "Very good", "Now faster", "Lesson complete" };
        var english = Math.Max(0, Array.FindIndex(TextToSpeech.GetVoiceNames(), n => n.Contains("English")));
        var teacher = p.CreateInstrument(ExpansionType.None, "Teacher (LPC-D6)"); var secs = new double[texts.Length];
        for (int i = 0; i < texts.Length; i++)
        {
            var f = Path.Combine(Voices, $"demo7-{i}.wav"); if (!File.Exists(f)) WaveFile.Save(TextToSpeech.Speak(texts[i], english, i < 4 ? 2 : 0, 0), f, 22050, 1);
            var w = WaveFile.Load(f, out var r); secs[i] = w.Length / (double)r;
            teacher.MapDPCMSample(C4 + i, p.CreateDPCMSampleFromWavData(sampleNames[i], w, r), 15);
        }

        // Drums and instruments.
        var rnd = new Random(7); double ph = 0, lo = 0;
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray();
        double Low(double c) { lo += (rnd.NextDouble() * 2 - 1 - lo) * c; return lo; }
        var kick  = Gen(0.18, t => { ph += 2 * Math.PI * (48 + 210 * Math.Exp(-t * 40)) / R; return Math.Sin(ph) * Math.Exp(-t * 13); });
        var snare = Gen(0.16, t => 1.2 * Low(0.35) * Math.Exp(-t * 19) + 0.5 * Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t * 26));
        var kit = p.CreateInstrument(ExpansionType.None, "Drums"); kit.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Kick", kick, R), 15); kit.MapDPCMSample(C4 + 1, p.CreateDPCMSampleFromWavData("Snare", snare, R), 15);
        Instrument Square(string n, int len, int from, int to, int duty)
        {
            var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len;
            for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1));
            var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i;
        }
        var lead = Square("Lead", 40, 12, 6, 2); var keys = Square("Keys", 14, 8, 1, 1); var hat = Square("Hat", 4, 6, 1, 0); var bass = p.CreateInstrument(ExpansionType.None, "Bass");

        int K(string n) => Note.FromFriendlyName(n);
        void N(int type, int bar, int step, int n, Instrument i, int len, int vol) => Put(song, type, bar, step * S, Note.GetFriendlyName(n), i, Math.Max(1, len * S - 1), vol);
        void Say(int bar, int step, int v)
        {
            var ch = song.GetChannelByType(ChannelType.Tsp50C04Speech); var pt = ch.PatternInstances[bar] ?? ch.CreatePatternAndInstance(bar); var nt = pt.GetOrCreateNoteAt(step * S);
            nt.Value = (byte)(C4 + v); nt.Instrument = teacher; nt.Duration = (int)(secs[v] * 60.0988 + 4);
        }

        // Bars with the letters : F7, then B flat. The rest answers.
        (string root, string[] chord)[] ch0 = { ("A#2", new[] { "D3", "F3", "A#3" }), ("G2", new[] { "D3", "G3", "A#3" }), ("D#3", new[] { "D#3", "G3", "A#3" }), ("C3", new[] { "D#3", "G3", "C4" }), ("F2", new[] { "D#3", "A3", "C4" }), ("D3", new[] { "F3", "A3", "D4" }) };
        const int Bb = 0, Gm = 1, Eb = 2, Cm = 3, F7 = 4, Dm = 5;
        int[] chords = { Bb, F7, -1, Gm, -1, Eb, -1, Cm, -1, F7, Eb, F7, Dm, Gm, Cm, F7, -1, Bb, Bb, Bb };
        (int, string, int)[] letters = { (0, "A3", 4), (4, "D#4", 4), (8, "D4", 4), (12, "F4", 4) };
        var tune = new (int, string, int)[Bars][];
        for (int b = 0; b < Bars; b++) tune[b] = chords[b] < 0 ? letters : new (int, string, int)[0];
        tune[3]  = new[] { (0, "D4", 2), (2, "C4", 2), (4, "A#3", 4), (8, "G3", 4), (12, "A#3", 4) };
        tune[5]  = new[] { (0, "G3", 2), (2, "A#3", 2), (4, "C4", 4), (8, "A#3", 4), (12, "G3", 4) };
        tune[7]  = new[] { (0, "C4", 3), (3, "D4", 3), (6, "D#4", 4), (10, "D4", 2), (12, "C4", 4) };
        tune[9]  = new[] { (0, "C4", 4), (4, "A3", 4) };
        tune[10] = new[] { (0, "A#3", 4), (4, "D#4", 4), (8, "G4", 6), (14, "F4", 2) };
        tune[11] = new[] { (0, "F4", 4), (4, "C4", 4), (8, "A3", 6), (14, "C4", 2) };
        tune[12] = new[] { (0, "D4", 4), (4, "F4", 4), (8, "A3", 6), (14, "D4", 2) };
        tune[13] = new[] { (0, "D4", 6), (6, "A#3", 2) };
        tune[14] = new[] { (0, "C4", 4), (4, "D#4", 4), (8, "G4", 4), (12, "D#4", 4) };
        tune[15] = new[] { (0, "F4", 4), (4, "D#4", 4), (8, "C4", 4), (12, "A3", 4) };
        tune[17] = new[] { (0, "A#3", 12) };
        tune[19] = new[] { (0, "A#3", 12) };

        Say(0, 2, 4); Say(9, 8, 5); Say(13, 8, 6); Say(18, 0, 7);
        for (int b = 0; b < Bars; b++)
        {
            if (chords[b] < 0) for (int i = 0; i < 4; i++) Say(b, i * 4, i);
            foreach (var (s, n, l) in tune[b]) N(ChannelType.Square1, b, s, K(n), lead, l, chords[b] < 0 ? 8 : 11); // Quieter under the letters.

            var full = b >= 2 && b < 18; var big = b >= 10 && b < 18;
            for (int s = 0; s < 16; s += 2)
            {
                var (root, chord) = ch0[chords[b] >= 0 ? chords[b] : s < 8 ? F7 : Bb];
                if (b == 19 && s > 0) break;
                if (b == 19) { N(ChannelType.Triangle, b, 0, K("A#2"), bass, 12, 15); N(ChannelType.Square2, b, 0, K("D3"), lead, 12, 8); N(ChannelType.Dpcm, b, 0, C4, kit, 4, 15); break; }
                if (full || s % 8 == 0) N(ChannelType.Triangle, b, s, K(root) + (full && s % 8 == 6 ? 12 : 0), bass, full ? 2 : 7, 15);
                if (!full) N(ChannelType.Square2, b, s, K(chord[s / 2 % 3]), keys, 2, 7);
                else if (s % 4 == 2 || big) N(ChannelType.Square2, b, s, K(chord[s / 2 % 3]), keys, 2, 7);
                if (full) N(ChannelType.Noise, b, s, K("C5"), hat, 1, s % 4 == 2 ? 8 : 5);
            }
            if (full) foreach (var (s, x) in big ? new[] { (0, 0), (4, 1), (6, 0), (10, 0), (12, 1) } : new[] { (0, 0), (4, 1), (8, 0), (12, 1) }) N(ChannelType.Dpcm, b, s, C4 + x, kit, 1, 15);
        }

        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity();
        var dir = Path.Combine(Demos, "LPC-D6 Demo"); Directory.CreateDirectory(dir); var file = Path.Combine(dir, "LPC-D6 demo"); new ProjectFile().Save(p, file + ".fms");
        var ix = song.GetChannelByType(ChannelType.Tsp50C04Speech).Index; var all = Render(song); var voice = Render(song, 1L << ix); var rest = Render(song, ~(1L << ix));
        WaveFile.Save(all, file + ".wav", 44100, 1); WaveFile.Save(voice, file + " - LPC-D6 only.wav", 44100, 1);
        Console.WriteLine($"  {all.Length / 44100.0:0.0} s, peak {all.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(all.Average(v => (double)v * v)):0}, at the limit {all.Count(v => Math.Abs((int)v) > 32700)}; voice alone, peak {voice.Max(v => Math.Abs((int)v))}");
        Console.WriteLine($"  loaded again : same sound {Render(new ProjectFile().Load(file + ".fms").Songs[0]).SequenceEqual(all)}, voices {string.Join(", ", secs.Select(s => $"{s:0.00} s"))} (a bar is {16 * S / 60.0988:0.00} s, a beat {4 * S / 60.0988:0.00} s)");
        double Rms(short[] w, double a, double b) { var q = w.Skip((int)(a * 44100)).Take((int)((b - a) * 44100)).ToArray(); return Math.Sqrt(q.Average(v => (double)v * v)); }
        var bar = 16 * S / 60.0988;
        foreach (var (b, st, v) in new[] { (0, 2, 4), (2, 0, 0), (2, 4, 1), (2, 8, 2), (2, 12, 3), (9, 8, 5), (13, 8, 6), (18, 0, 7) }) { var t = (b + st / 16.0) * bar; var l = Math.Min(secs[v], v < 4 ? bar / 4 : 9); Console.WriteLine($"  {sampleNames[v],-16} {20 * Math.Log10(Rms(voice, t, t + l) / Rms(rest, t, t + l)):+0.0;-0.0} dB against the music"); }
    }
}
