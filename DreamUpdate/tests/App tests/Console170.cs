using System;
using System.IO;
using System.Linq;
using FamiStudio;

// Sound of the famiclones (1.7.0) : "console".
partial class Program
{
    static void ConsoleSounds()
    {
        Project Make(int console, bool swapped, bool reversed, out Song song)
        {
            var p = NewProject(ExpansionType.NoneMask, out song, 2); p.ConsoleSound = console;
            for (int d = 0; d < 4; d++)
            {
                var i = p.CreateInstrument(ExpansionType.None, $"Duty{d}"); var v = swapped && (d == 1 || d == 2) ? 3 - d : d; var e = i.Envelopes[EnvelopeType.DutyCycle]; e.Length = 1; e.Values[0] = (sbyte)v;
                Put(song, ChannelType.Square1, 0, d * 40, "A2", i, 36, 15); Put(song, ChannelType.Square2, 1, d * 40, "E3", i, 36, 15);
            }
            var kit = p.CreateInstrument(ExpansionType.None, "Kit"); var s = p.CreateDPCMSampleFromWavData("Sweep", Enumerable.Range(0, 12000).Select(i => (short)(20000 * Math.Sin(2 * Math.PI * (200 + i * 0.05) * i / 22050))).ToArray(), 22050);
            var data = s.ProcessedData.ToArray(); if (reversed) data = data.Select(b => { var r = 0; for (int k = 0; k < 8; k++) r |= ((b >> k) & 1) << (7 - k); return (byte)r; }).ToArray();
            var dmc = p.CreateDPCMSampleFromDmcData("Dmc", data); kit.MapDPCMSample(Note.FromFriendlyName("C4"), dmc, 15); Put(song, ChannelType.Dpcm, 0, 0, "C4", kit, 150); song.InvalidateCumulativePatternCache(); return p;
        }
        short[] R(int console, bool sw, bool rev) { Make(console, sw, rev, out var song); return Render(song); }
        string Same(short[] a, short[] b) => a.Length == b.Length && a.SequenceEqual(b) ? "identical" : $"different ({a.Zip(b, (x, y) => Math.Abs(x - y)).Max()} at most)";
        var normal = R(0, false, false); Console.WriteLine($"  the same song twice : {Same(normal, R(0, false, false))}, peak {normal.Max(v => Math.Abs((int)v))}");
        Console.WriteLine($"  UA6527P against a 2A03 with the duties swapped by hand : {Same(R(1, false, false), R(0, true, false))} ; against the normal one : {Same(R(1, false, false), normal)}");
        var fl = 44100 / 60.0988; for (int c = 0; c < 3; c++) { var w = R(c, false, false); Console.WriteLine($"  {ConsoleSoundType.InternalNames[c],-8} second harmonic / first, duty 12.5, 25, 50, 75% : {string.Join("  ", Enumerable.Range(0, 4).Select(d => { var o = (int)((160 + d * 40 + 4) * fl); return $"{Mag(w, o, 20000, 329.6 * 2) / Mag(w, o, 20000, 329.6):0.00}"; }))}"); }
        // Files.
        foreach (var c in new[] { 0, 1, 2 })
        {
            var p = Make(c, false, false, out _); var f = $"console{c}"; new ProjectFile().Save(p, f + ".fms"); var version = BitConverter.ToInt32(File.ReadAllBytes(f + ".fms"), 4); var q = new ProjectFile().Load(f + ".fms"); new FamistudioTextFile().Save(p, f + ".txt", new[] { p.Songs[0].Id }, false); var t = new FamistudioTextFile().Load(f + ".txt");
            Console.WriteLine($"  file of {ConsoleSoundType.InternalNames[c],-8}: version {version}, loaded {q.ConsoleSound}, copy {p.DeepClone().ConsoleSound}, text {t.ConsoleSound}, sound after loading {Same(Render(q.Songs[0]), Render(p.Songs[0]))}");
            // What a real famiclone needs is the file without changes.
            new NsfFile().Save(p, FamiToneKernel.FamiStudio, f + ".nsf", new[] { p.Songs[0].Id }, "Test", "", "", MachineType.NTSC, false);
        }
        Console.WriteLine($"  NSF : UA6527P {(File.ReadAllBytes("console0.nsf").SequenceEqual(File.ReadAllBytes("console1.nsf")) ? "same file as the 2A03" : "different file")}, UM6561 {(File.ReadAllBytes("console0.nsf").SequenceEqual(File.ReadAllBytes("console2.nsf")) ? "same file as the 2A03" : "different file")}");
    }

    // Plays from a pattern, the way the app does it when the song starts in the middle.
    class SeekPlayer : BasePlayer
    {
        public System.Collections.Generic.List<short> All = new System.Collections.Generic.List<short>(); public SeekPlayer(Project p, bool accurate) : base(NesApu.APU_WAV_EXPORT, p.PalMode, false, 44100) { loopMode = LoopMode.None; accurateSeek = accurate; }
        protected override short[] EndFrame() { var s = base.EndFrame(); All.AddRange(s); return s; }
    }

    static short[] RenderFrom(Song song, int pattern, bool accurate) { var p = new SeekPlayer(song.Project, accurate); p.BeginPlaySong(song); while (p.SeekTo(song.GetPatternStartAbsoluteNoteIndex(pattern))) { } while (p.PlaySongFrame()) { } return p.All.ToArray(); }

    // The UM6561 : its channels against the ones of NesSndEmu (one sample later, like for all the chips in C#), and how they are mixed : "um6561".
    static void Um6561Test()
    {
        byte Rev(byte b) { var r = 0; for (int k = 0; k < 8; k++) r |= ((b >> k) & 1) << (7 - k); return (byte)r; }
        Project Make(int console, bool pal, out Song song)
        {
            var p = NewProject(ExpansionType.NoneMask, out song, 3); p.ConsoleSound = console; if (pal) p.PalMode = true; string[] n = { "A2", "C3", "E3", "A3", "D4", "G4", "A4", "C5" };
            for (int d = 0; d < 4; d++) { var i = p.CreateInstrument(ExpansionType.None, $"Duty{d}"); var e = i.Envelopes[EnvelopeType.DutyCycle]; e.Length = 1; e.Values[0] = (sbyte)d; for (int k = 0; k < 4; k++) { Put(song, ChannelType.Square1, 0, d * 40 + k * 10, n[d + k], i, 8, 15 - k * 4); Put(song, ChannelType.Square2, 1, d * 40 + k * 10, n[7 - d - k], i, 10, 15 - k); } }
            var t = p.CreateInstrument(ExpansionType.None, "T"); for (int k = 0; k < 16; k++) { Put(song, ChannelType.Triangle, k / 8, (k & 7) * 20, n[k & 7], t, 10 + (k & 3) * 3); Put(song, ChannelType.Noise, k / 8, (k & 7) * 20 + 5, new[] { "C2", "E2", "A2", "D3" }[k & 3], t, 12, 15 - k / 2); }
            var kit = p.CreateInstrument(ExpansionType.None, "Kit"); var s = p.CreateDPCMSampleFromWavData("Sweep", Enumerable.Range(0, 12000).Select(i => (short)(20000 * Math.Sin(2 * Math.PI * (200 + i * 0.05) * i / 22050))).ToArray(), 22050); var data = s.ProcessedData.ToArray(); if (console == 0) data = data.Select(Rev).ToArray();
            kit.MapDPCMSample(Note.FromFriendlyName("C4"), p.CreateDPCMSampleFromDmcData("Dmc", data), 15); for (int k = 0; k < 5; k++) Put(song, ChannelType.Dpcm, k / 2, (k & 1) * 80 + 3, "C4", kit, 20 + k * 12); song.InvalidateCumulativePatternCache(); return p;
        }
        string[] names = { "square 1", "square 2", "triangle", "noise", "DPCM" };
        foreach (var pal in new[] { false, true })
        {
            Make(2, pal, out var clone); Make(0, pal, out var nes); var solo = new short[5][]; var line = "";
            for (int c = 0; c < 5; c++)
            {
                var a = solo[c] = RenderAll(clone, 0, 1L << c); var b = RenderAll(nes, 0, 1L << c); double ab = 0, aa = 0, bb = 0; for (int i = 0; i < Math.Min(a.Length, b.Length) - 1; i++) { ab += (double)a[i] * b[i + 1]; aa += (double)a[i] * a[i]; bb += (double)b[i] * b[i]; }
                line += $"{names[c]} {ab / Math.Sqrt(aa * bb):0.0000} ({20 * Math.Log10(Math.Sqrt(aa / bb)):+0.0;-0.0} dB, {a.Length - b.Length} samples)  ";
            }
            var all = RenderAll(clone, 0); var chip = NesApu.GetUm6561Apu(NesApu.APU_WAV_EXPORT); var worst = 0; for (int i = 0; i < all.Length; i++) worst = Math.Max(worst, Math.Abs(all[i] - solo.Sum(w => w[i])));
            Console.WriteLine($"  {(pal ? "PAL" : "NTSC")}, as alike as the 2A03 : {line}\n    all together against the sum of the 5 : {worst} at most, peak {all.Max(v => Math.Abs((int)v))} (2A03 {RenderAll(nes, 0).Max(v => Math.Abs((int)v))}), DPCM bytes waiting {chip.PendingDmcBytes}, missing {chip.MissingDmcBytes}");
        }
        // One step of each channel : long low notes, half of the swing.
        foreach (var console in new[] { 0, 2 })
        {
            // High notes, for the bass filter to do nothing : the flat parts of the squares and the noise, the ends of the triangle.
            double Swing(int type, string note, int vol, double cut) { var p = NewProject(ExpansionType.NoneMask, out var song, 1); p.ConsoleSound = console; var i = p.CreateInstrument(ExpansionType.None, "I"); var e = i.Envelopes[EnvelopeType.DutyCycle]; e.Length = 1; e.Values[0] = 2; Put(song, type, 0, 0, note, i, 100, vol); song.InvalidateCumulativePatternCache(); var w = RenderAll(song, 0); var o = w.Skip(20000).Take(40000).Select(v => (double)v).OrderBy(v => v).ToArray(); return o[(int)(o.Length * (1 - cut))] - o[(int)(o.Length * cut)]; }
            var tri = Swing(ChannelType.Triangle, "A4", 15, 0.02) / 15; string Step(int type, string note, int vol) => $"{Swing(type, note, vol, 0.2) / vol / tri:0.00}";
            Console.WriteLine($"  {ConsoleSoundType.InternalNames[console],-8} step against the triangle : square at 15 {Step(ChannelType.Square1, "A4", 15)}, at 8 {Step(ChannelType.Square1, "A4", 8)}, at 2 {Step(ChannelType.Square1, "A4", 2)} ; noise at 15 {Step(ChannelType.Noise, "A2", 15)}, at 4 {Step(ChannelType.Noise, "A2", 4)}");
        }
        // The end of a note of the triangle : the jump, in steps, and where it lands. Without the bass filter, that is undone here.
        foreach (var console in new[] { 0, 2 })
        {
            var p = NewProject(ExpansionType.NoneMask, out var song, 2); p.ConsoleSound = console; var t = p.CreateInstrument(ExpansionType.None, "T"); for (int k = 0; k < 16; k++) Put(song, ChannelType.Triangle, k / 8, (k & 7) * 20, new[] { "A1", "C2", "D2", "F2" }[k & 3], t, 8 + (k & 3)); song.InvalidateCumulativePatternCache();
            var w = RenderAll(song, 0); var leak = BandLimitedKernel.GetBassLeak(44100, (int)Asm.GetType("FamiStudio.Settings").GetField("BassCutoffHz").GetValue(null)); var y = new double[w.Length]; double sum = 0; for (int i = 1; i < w.Length; i++) { sum += w[i] - w[i - 1] + leak * w[i - 1]; y[i] = sum; }
            var fl = 44100 / 60.0988; var ends = ""; for (int k = 0; k < 16; k++) { int a = (int)((k * 20 + 2) * fl), b = (int)((k * 20 + 8 + (k & 3) - 1) * fl), c = (int)((k * 20 + 14) * fl); var seg = y.Skip(a).Take(b - a).OrderBy(v => v).ToArray(); double lo = seg[seg.Length / 100], hi = seg[seg.Length * 99 / 100]; ends += $"{(y[c] - lo) / (hi - lo) * 15:0.0} "; }
            Console.WriteLine($"  {ConsoleSoundType.InternalNames[console],-8} level where the triangle stays after 16 notes, 0 to 15 : {ends}");
        }
        // Starting in the middle has to sound like getting there. The triangle and the squares keep their own phase, so only the levels.
        Make(2, false, out var s2); var full = RenderAll(s2, 0); foreach (var accurate in new[] { false, true }) { var from = RenderFrom(s2, 1, accurate); var at = full.Length - from.Length; double Rms(short[] w, int o, int n) => Math.Sqrt(w.Skip(o).Take(n).Average(v => (double)v * v));
        Console.WriteLine($"  from the second pattern{(accurate ? ", accurate seek" : "")} : {from.Length} samples of {full.Length}, level by thirds {string.Join("  ", Enumerable.Range(0, 3).Select(k => { var n = from.Length / 3; return $"{Rms(from, k * n, n):0}/{Rms(full, at + k * n, n):0}"; }))}, DPCM bytes missing {NesApu.GetUm6561Apu(NesApu.APU_WAV_EXPORT).MissingDmcBytes}"); }
    }

    // Volume of the uPD7756C against the triangle : "updlevel".
    static void UpdLevel()
    {
        var fl = 44100 / 60.0988; double Swing(short[] w, double a, double b) { var s = w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).Select(v => (double)v).OrderBy(v => v).ToArray(); return s[(int)(s.Length * 0.998)] - s[(int)(s.Length * 0.002)]; }
        Project Make(bool cart, out Song song)
        {
            var p = NewProject(ExpansionType.Upd7756Mask, out song, 2); p.Upd7756CartridgeLevel = cart; var tri = p.CreateInstrument(ExpansionType.None, "T"); Put(song, ChannelType.Triangle, 0, 0, "A3", tri, 120);
            var s = p.CreateDPCMSampleFromWavData("Loud", Enumerable.Range(0, 13000).Select(i => (short)(32000 * Math.Sin(2 * Math.PI * 200 * i / 6160.0))).ToArray(), 6160); var kit = p.CreateInstrument(ExpansionType.None, "K"); kit.MapDPCMSample(Note.FromFriendlyName("C4"), s, 15); Put(song, ChannelType.Upd7756Adpcm, 1, 0, "C4", kit, 110); song.InvalidateCumulativePatternCache(); return p;
        }
        foreach (var cart in new[] { true, false })
        {
            var p = Make(cart, out var song); var w = Render(song); var t = Swing(w, 10, 110); var v = Swing(w, 160 + 10, 160 + 90); var f = Path.Combine(Out, "updlevel"); new ProjectFile().Save(p, f + ".fms"); var version = BitConverter.ToInt32(File.ReadAllBytes(f + ".fms"), 4); var q = new ProjectFile().Load(f + ".fms"); new FamistudioTextFile().Save(p, f + ".txt", new[] { song.Id }, false); var x = new FamistudioTextFile().Load(f + ".txt");
            Console.WriteLine($"  {(cart ? "like the cartridges" : "easy to mix")} : voice {v:0}, triangle {t:0}, {v / t:0.00} triangles, peak {w.Max(a => Math.Abs((int)a))}, version {version}, loaded {q.Upd7756CartridgeLevel}, text {x.Upd7756CartridgeLevel}, copy {p.DeepClone().Upd7756CartridgeLevel}");
        }
    }

    // The board of the Asder PC-95 : the filters against the schematic, and the files.
    static void AsderBoardTest()
    {
        Project Make(bool board, out Song song)
        {
            var p = NewProject(ExpansionType.AsderMask, out song, 2); p.AsderBoard = board; var w = LoadVoice(Path.Combine(Root, "Tests and tools", "App tests", "demo songs", "samples", "daisy", "asder 3a.wav"), out var r);
            var kit = p.CreateInstrument(ExpansionType.None, "K"); kit.MapDPCMSample(Note.FromFriendlyName("C4"), p.CreateDPCMSampleFromWavData("Voice", w, r), 15); Put(song, ChannelType.AsderSpeech, 0, 0, "C4", kit, 300); song.InvalidateCumulativePatternCache(); return p;
        }
        var chip = Make(false, out var s0); var brd = Make(true, out var s1); var a = Render(s0); var b = Render(s1); var line = ""; double worst = 0, sum = 0, n = 0; double lp = AsderApu.BoardLowPassHz, hp = AsderApu.BoardHighPassHz; var N = 65536;
        for (double f = 150; f < 3400; f *= 1.18)
        {
            double pa = 0, pb = 0; for (double g = f; g < f * 1.05; g += 3) { var x = Mag(a, 2000, N, g); var y = Mag(b, 2000, N, g); pa += x * x; pb += y * y; }
            var got = 10 * Math.Log10(pb / pa); var fm = f * 1.025; var want = 20 * Math.Log10(AsderApu.BoardGain / Math.Sqrt((1 + fm * fm / lp / lp) * (1 + hp * hp / fm / fm))); worst = Math.Max(worst, Math.Abs(got - want)); sum += Math.Abs(got - want); n++; line += $"{fm:0}:{got:0.0}/{want:0.0} ";
        }
        Console.WriteLine($"  Hz:dB/schematic {line}\n  error {sum / n:0.00} dB, worst {worst:0.00}. Peak {a.Max(v => Math.Abs((int)v))} chip, {b.Max(v => Math.Abs((int)v))} console, RMS {Math.Sqrt(a.Average(v => (double)v * v)):0} and {Math.Sqrt(b.Average(v => (double)v * v)):0}");
        foreach (var (p, song) in new[] { (chip, s0), (brd, s1) }) { var f = Path.Combine(Out, "asderboard"); new ProjectFile().Save(p, f + ".fms"); var version = BitConverter.ToInt32(File.ReadAllBytes(f + ".fms"), 4); var q = new ProjectFile().Load(f + ".fms"); new FamistudioTextFile().Save(p, f + ".txt", new[] { song.Id }, false); var x = new FamistudioTextFile().Load(f + ".txt"); Console.WriteLine($"  board {p.AsderBoard} : version {version}, loaded {q.AsderBoard}, text {x.AsderBoard}, copy {p.DeepClone().AsderBoard}, same sound {Render(q.Songs[0]).SequenceEqual(p.AsderBoard ? b : a)}"); }
    }
}
