using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.5.1 : WR550400 / WR550402, the output pin of the MSM6585, and the PAL clock of the VT369.
partial class Program
{
    static readonly string WrRoms = Path.Combine(Root, "Tests and tools", "App tests", "out", "wr"); // Made by "roms.py", see "WR550400 and WR550402 vs the real chips". Not kept, it is the audio of the game.

    // Another reader of the ROM format, written apart from the one of the app. Returns the blocks of a voice : (address, codes).
    static List<(int, int[])> WrBlocks(byte[] rom, int sound, out string problems)
    {
        problems = ""; long Bits(long a, int n) { long v = 0; for (int i = n - 1; i >= 0; i--) v = v * 2 + ((a + i) / 8 < rom.Length ? rom[(a + i) / 8] >> (int)((a + i) % 8) & 1 : 0); return v; }
        var l = new List<(int, int[])>(); var e = Bits(sound * 20, 20);
        while (true) { var w = Bits(e, 40); if (w == 0) break; var n = (int)(w >> 4 & 0xffff) + 1; var a = (int)(w >> 20); if ((w & 15) != 15) problems += " FLAGS"; if (n % 4 != 0) problems += " SIZE"; if (n > 65536) problems += " LONG"; if (a % 8 != 0) problems += " NOT A WHOLE BYTE"; if (a < 0xf0000 && a + n > rom.Length * 8) problems += " OUT OF THE ROM"; l.Add((a, Enumerable.Range(0, n / 4).Select(i => (int)Bits(a + i * 4, 4)).ToArray())); e += 40; if (l.Count > 100) { problems += " NO END"; break; } }
        return l;
    }

    // The ADPCM, written apart too : from the formula of OKI, not from a table.
    static void WrStep(ref int v, ref int s, int c) { var S = (int)(16 * Math.Pow(1.1, s)); var d = S / 8 + ((c & 4) != 0 ? S : 0) + ((c & 2) != 0 ? S / 2 : 0) + ((c & 1) != 0 ? S / 4 : 0); v += (c & 8) != 0 ? -d : d; s = Math.Clamp(s + new[] { -1, -1, -1, -1, 2, 4, 6, 8 }[c & 7], 0, 48); }

    // Value of the output after each step of 16 clocks. The pauses are the ones of the captures.
    static List<int> WrLine(List<(int, int[])> blocks, out List<int> ends, out int min, out int max)
    {
        var l = Enumerable.Repeat(0, 31).ToList(); int v = 0, s = 0; ends = new List<int>(); min = 9999; max = -9999;
        foreach (var (a, q) in blocks) { if (ends.Count > 0) l.AddRange(Enumerable.Repeat(v, 20)); foreach (var c in q) { if (a < 0xf0000) WrStep(ref v, ref s, c); l.Add(v); min = Math.Min(min, v); max = Math.Max(max, v); } ends.Add(v * 100 + s); }
        return l;
    }

    // Plays a voice of a ROM with the chip of the app, in pieces of random size, and compares every value.
    static (int, int) WrPlay(byte[] rom, int sound, List<int> line, int rate, bool pal, int seed, bool loop = false)
    {
        var rnd = new Random(seed); var apu = new Wr550400Apu(pal, 44100, 16, 0, 14000); apu.SetRate(rate); var clk = pal ? NesApu.FreqPal : (double)NesApu.FreqNtsc; var cyc = clk * 16 / Wr550400Apu.ClocksHz[rate]; int start = rnd.Next(1, 300), n = 0, bad = 0; long t = 0; var st = new int[Wr550400Apu.NumStateValues]; var len = start + (line.Count * (loop ? 2 : 1) + 40) * cyc;
        while (t < len) { var f = rnd.Next(120, 340); if (start > t && start <= t + f) apu.Start((int)(start - t), rom, sound, loop); apu.EndFrame(f, 0, true); t += f; if (t <= start) continue; apu.GetState(st); var x = (t - start) / cyc; if (Math.Abs(x - Math.Round(x)) < 0.02) continue; var k = (int)x - 1; var e = k < 0 ? 0 : k < line.Count ? line[k] : loop ? line[(k - line.Count) % line.Count] : line[^1]; n++; if (st[5] != e) { bad++; if (bad == 1 || (bad & (bad - 1)) == 0) Console.WriteLine($"    value {k} of {line.Count} (seed {seed}) : {st[5]}, expected {e}, address {st[3]:X}"); } }
        return (n, bad);
    }

    static void Wr550400()
    {
        // 1) The real ROMs, rebuilt from the pins of the 2 chips, against the decoder in Python that was compared with the recordings.
        foreach (var name in new[] { "WR550400", "WR550402" })
        {
            var f = Path.Combine(WrRoms, name + ".rom"); if (!File.Exists(f)) { Console.WriteLine($"  {name} : no ROM (see roms.py)"); continue; }
            var rom = File.ReadAllBytes(f); int values = 0, wrong = 0, played = 0, playedBad = 0, sounds = 0; var notes = ""; var secs = 0.0;
            foreach (var row in File.ReadAllLines(Path.ChangeExtension(f, ".txt")))
            {
                var parts = row.Split('|'); var k = int.Parse(parts[0]); var py = parts.Skip(1).Select(x => x.Split(' ').Select(int.Parse).ToArray()).ToArray(); var blocks = WrBlocks(rom, k, out var problems); notes += problems; sounds++;
                if (blocks.Count != py.Length) { notes += $" BLOCKS {k}"; continue; } var line = WrLine(blocks, out var ends, out var min, out var max); var pyl = Enumerable.Repeat(0, 31).ToList(); for (int i = 0; i < py.Length; i++) { if (i > 0) pyl.AddRange(Enumerable.Repeat(pyl[^1], 20)); pyl.AddRange(py[i]); }
                values += pyl.Count; wrong += pyl.Zip(line, (a, b) => a == b ? 0 : 1).Sum() + Math.Abs(pyl.Count - line.Count); if (min < 0 || max > 4095) notes += $" OUT {min}..{max}"; if (ends[0] != 204800 || ends[^3] != 204800 || ends[^2] / 100 != 0) notes += $" ENDS {string.Join(",", ends)}"; secs += line.Count / Wr550400Apu.GetSampleRate(name == "WR550400" ? 0 : 1);
                foreach (var (r, pal) in new[] { (0, false), (1, false), (0, true), (1, true) }) { var (n, b) = WrPlay(rom, k, pyl, r, pal, k * 4 + r); played += n; playedBad += b; }
            }
            Console.WriteLine($"  {name} : {sounds} voices of the real ROM ({secs:0.0} s), {values} values, {wrong} different from the Python decoder ; chip of the app : {played} values compared (2 speeds, NTSC and PAL), {playedBad} different{(notes == "" ? "" : " ;" + notes)}");
        }
        // 2) The tables, over all the values that a voice can use.
        { int bad = 0, n = 0; for (int v = 0; v < 4096; v++) for (int s = 0; s < 49; s++) for (int c = 0; c < 16; c++) { int a = v, b = s; WrStep(ref a, ref b, c); if (a < 0 || a > 4095) continue; Wr550400Apu.Decode(v, s, c, out var x, out var y); n++; if (x != a || y != b) bad++; } Console.WriteLine($"  formula against the tables : {n} cases, {bad} different"); }
        // 3) Encoder : the ROMs it makes, read with the other reader.
        var tests = new (string, short[], int)[] { ("speech 10 kHz", speech, speechRate), ("sine 440 Hz", Sine(33144, 440, 1, 0.9), 33144), ("sine 1.5 kHz", Sine(33144, 1500, 1, 0.9), 33144), ("sine full scale", Sine(33144, 440, 1, 1), 33144), ("quiet sine -30 dB", Sine(33144, 440, 1, 0.03), 33144), ("loud square", Enumerable.Range(0, 33144).Select(i => (short)(i % 3000 < 1500 ? -32768 : 32767)).ToArray(), 33144), ("white noise", Noise(33144).Select(v => (short)Math.Clamp(v * 1.6, -32768, 32767)).ToArray(), 33144), ("1 sample", new short[] { 9000 }, 33144), ("empty", new short[0], 33144), ("60 s", Enumerable.Range(0, 60).SelectMany(i => Sine(8000, 200 + i * 20, 1, 0.8)).ToArray(), 8000) };
        foreach (var (name, w, r) in tests)
        {
            var o = $"  {name,-18}:";
            for (int q = 0; q < 2; q++)
            {
                var rate = (float)Wr550400Apu.GetSampleRate(q); var sw = Stopwatch.StartNew(); var rom = AdpcmEncoder.EncodeWr550400Rom(w, r, rate); var ms = sw.ElapsedMilliseconds; var bl = WrBlocks(rom, q * 7, out var problems); var line = WrLine(bl, out var ends, out var min, out var max); var prep = AdpcmEncoder.Prepare(w, r, rate, 0.004f); if (min < 0 || max > 4095) problems += " OUT OF 12 BITS"; if (ends[0] != 204800) problems += " RAMP UP"; if (ends[^2] != 204800) problems += " VOICE END " + ends[^2]; if (ends[^1] != 0) problems += " RAMP DOWN " + ends[^1]; if (bl.Any(b => b.Item2.Length > 16384)) problems += " BLOCK"; var (n, bad) = WrPlay(rom, q * 7, line, q, false, 5); if (bad > 0) problems += $" APP {bad} OF {n}";
                var dec = bl.Skip(1).Take(bl.Count - 2); int v = 2048, s = 0; var x = new List<double>(); foreach (var (_, c) in dec) foreach (var z in c) { WrStep(ref v, ref s, z); x.Add(v - 2048); } var m = Math.Min(prep.Length, x.Count);
                o += $" | {rate:0} Hz {(m > 100 ? Snr(prep.Take(m).Select(z => z / 16.0).ToArray(), x.Take(m).ToArray()).ToString("0.0") + " dB, " : "")}{x.Count - prep.Length} codes added, {bl.Count - 2} block(s), {rom.Length} bytes, {ms} ms{problems}";
            }
            Console.WriteLine(o);
        }
        // 4) In a song : pitch, loop, stop, a second note that cuts the first.
        foreach (var pal in new[] { false, true })
            for (int q = 0; q < 2; q++)
            {
                var p = NewProject(ExpansionType.Wr550400Mask, out var song, 3); p.PalMode = pal; p.Wr550400Rate = q; var L = song.PatternLength; var r = DPCMSampleRate.Frequencies[pal ? 1 : 0, 15];
                var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144); var lp = p.CreateDPCMSampleFromWavData("Loop", Sine(33144, 331.44, 0.1, 0.5), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); inst.MapDPCMSample(C4 + 2, lp, 15, true);
                Put(song, ChannelType.Wr550400Adpcm, 0, 0, "C4", inst, L); Put(song, ChannelType.Wr550400Adpcm, 2, 0, "D4", inst, L - 20); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / (pal ? 50.007 : 60.0988); var f0 = 440 * r / 33144;
                double Rms(double a, double b) { var x = w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).ToArray(); var m = x.Average(v => (double)v); return Math.Sqrt(x.Average(v => (v - m) * (v - m))); }
                Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} {Wr550400Apu.GetSampleRate(q):0.0} Hz : {1200 * Math.Log2(Freq(w, (int)(6 * fl), 24000) / f0):+0.00;-0.00} cents, loop {Rms(2 * L + 60, 2 * L + 80):0} RMS, stopped {Rms(3 * L - 12, 3 * L - 2):0.0}, peak {w.Max(v => Math.Abs((int)v))}"); if (!pal && q == 0) Wav("wr550400.wav", w);
            }
        // 5) Speech.
        { var p = NewProject(ExpansionType.Wr550400Mask, out var song, 8); var s0 = p.CreateDPCMSampleFromWavData("Speech", speech, speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); Put(song, ChannelType.Wr550400Adpcm, 0, 0, "C4", inst, song.PatternLength * 8); song.InvalidateCumulativePatternCache(); Wav("wr550400_speech.wav", Render(song)); }
    }

    static double Level(short[] w, double f, int from, int n) { double re = 0, im = 0, k = 0; for (int i = 0; i < n; i++) { var h = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n); re += h * w[from + i] * Math.Cos(2 * Math.PI * f * i / 44100); im += h * w[from + i] * Math.Sin(2 * Math.PI * f * i / 44100); k += h; } return 2 * Math.Sqrt(re * re + im * im) / k; }

    // The rest of what changed in 1.5.1.
    static void Changes151()
    {
        // 1) MSM6585 : the raw pin (DAO, the one of the Rinco Talkman) and the one with the filter (AOUT). A tone of 1 kHz at 8 kHz leaves images at 7 and 9 kHz.
        foreach (var filter in new[] { false, true })
        {
            var p = NewProject(ExpansionType.Msm6585Mask, out var song, 2); p.Msm6585Filter = filter; p.ExpansionMixerSettings[ExpansionType.Msm6585].Override = true; p.ExpansionMixerSettings[ExpansionType.Msm6585].TrebleDb = 0; var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 1000 * 33144 / DPCMSampleRate.Frequencies[0, 6], 1.5, 0.8), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 6); Put(song, ChannelType.Msm6585Adpcm, 0, 0, "C4", inst, song.PatternLength * 2); song.InvalidateCumulativePatternCache(); var w = Render(song); var f = Freq(w, 8000, 24000); var a = Level(w, f, 8000, 32768); double Db(double z) => 20 * Math.Log10(Level(w, z, 8000, 32768) / a); double Hold(double z) => 20 * Math.Log10(f / z);
            Console.WriteLine($"  MSM6585 {(filter ? "AOUT, with filter" : "DAO, no filter   ")} : tone {f:0.0} Hz, images at {8000 - f:0} Hz {Db(8000 - f):0.0} dB (a DAC alone {Hold(8000 - f):0.0}), at {8000 + f:0} Hz {Db(8000 + f):0.0} dB (a DAC alone {Hold(8000 + f):0.0}), peak {w.Max(v => Math.Abs((int)v))}");
        }
        // Music through the voice chips, to measure how bright each one is with the same script as the real recordings (filt.py, in "Other recordings (1.5.1)").
        foreach (var (name, mask, type, pitch) in new[] { ("vt32", ExpansionType.Vt32Mask, ChannelType.Vt32Sample1, 15), ("msm6585", ExpansionType.Msm6585Mask, ChannelType.Msm6585Adpcm, 6), ("upd7756", ExpansionType.Upd7756Mask, ChannelType.Upd7756Adpcm, 4), ("wr550400", ExpansionType.Wr550400Mask, ChannelType.Wr550400Adpcm, 15) })
        {
            var p = NewProject(mask, out var song, 5); var k = DPCMSampleRate.Frequencies[0, pitch] / 33144.0; var notes = new[] { 262, 330, 392, 523, 294, 349, 440, 587 }; var tune = Enumerable.Range(0, (int)(33144 * 8 * k)).Select(i => { var t = i / (33144 * k); var n = notes[(int)(t * 2) % 8]; double y = 0; for (int h = 1; h * n < 2300; h += 2) y += Math.Sin(2 * Math.PI * h * n * t) / h; return (short)(16000 * y * Math.Exp(-(t % 0.5) * 2) * Math.Min(1, t % 0.5 * 100)); }).ToArray();
            var s0 = p.CreateDPCMSampleFromWavData("Tune", tune, (int)Math.Round(33144 * k)); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); Put(song, type, 0, 0, "C4", inst, song.PatternLength * 5); song.InvalidateCumulativePatternCache(); 
            if (pitch != 15) { inst.UnmapDPCMSample(C4); inst.MapDPCMSample(C4, s0, pitch); } Wav($"bright_{name}.wav", Render(song, -1L, 48000), 48000);
        }
        // 2) VT369 : the speeds in PAL come from the PAL clock.
        for (int q = 0; q < Vt369Apu.TimerDividers.Length; q++) Console.WriteLine($"  VT369 timer {Vt369Apu.TimerDividers[q]} : NTSC {Vt369Apu.GetSampleRate(q, false):0.00} Hz, PAL {Vt369Apu.GetSampleRate(q, true):0.00} Hz");
        // 3) The options, saved and loaded in the 2 formats, and what the files of older versions get.
        var fms = Path.Combine(Out, "o151.fms"); var txt = Path.Combine(Out, "o151.txt");
        foreach (var (mask, filter, rate) in new[] { (ExpansionType.Msm6585Mask, false, 0), (ExpansionType.Msm6585Mask, true, 0), (ExpansionType.Wr550400Mask, false, 0), (ExpansionType.Wr550400Mask, false, 1), (ExpansionType.Wr550400Mask | ExpansionType.Msm6585Mask, true, 1), (ExpansionType.AllMask & ~ExpansionType.Ym2413Mask & ~ExpansionType.Mxm1Mask, false, 1), (0, false, 0) })
        {
            var p = NewProject(mask, out _); p.Msm6585Filter = filter; p.Wr550400Rate = rate; new ProjectFile().Save(p, fms); var v = BitConverter.ToInt32(File.ReadAllBytes(fms), 4); var q = new ProjectFile().Load(fms); SaveText(p, txt); var t = LoadText(txt); var c = p.DeepClone();
            string S(Project x) => x == null ? "FAILED" : $"{(x.UsesMsm6585Expansion ? x.Msm6585Filter ? "filter" : "no filter" : "-")}/{(x.UsesWr550400Expansion ? Wr550400Apu.ClocksHz[x.Wr550400Rate].ToString() : "-")}/{x.ExpansionAudioMask:X}"; var ok = S(p) == S(q) && S(p) == S(t) && S(p) == S(c); Console.WriteLine($"  {S(p)} : version {v}, file {S(q)}, text {S(t)}, copy {S(c)} {(ok ? "OK" : "WRONG")}");
        }
        { var p = NewProject(ExpansionType.Msm6585Mask, out _); p.Msm6585Filter = false; SaveText(p, txt); var old = File.ReadAllText(txt); var cut = System.Text.RegularExpressions.Regex.Replace(old, " MSM6585Filter=\"[^\"]*\"", ""); File.WriteAllText(txt, cut); Console.WriteLine($"  text file of an older version (no attribute, {old.Length - cut.Length} letters less) : filter {LoadText(txt).Msm6585Filter}"); }
    }

    // The demo of the WR550400 : voices and toms on its only channel, the rest on the 2A03. Everything is made here, nothing comes from the game.
    static void Demo4()
    {
        const int R = 33144, S = 6; var p = NewProject(ExpansionType.Wr550400Mask, out var song, 10); p.Name = "WR550400 demo"; p.Author = "Dream Update"; song.Name = "WR550400 demo"; p.Wr550400Rate = 0; p.ExpansionMixerSettings[ExpansionType.Wr550400].Override = true; p.ExpansionMixerSettings[ExpansionType.Wr550400].VolumeDb = -2;
        song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache(); var rnd = new Random(4);
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray(); DPCMSample Smp(string n, short[] w, int r = R) => p.CreateDPCMSampleFromWavData(n, w, r);
        double ph = 0; var kick = Smp("Kick", Gen(0.24, t => { ph += 2 * Math.PI * (50 + 220 * Math.Exp(-t * 36)) / R; return Math.Sin(ph) * Math.Exp(-t * 12) * 0.8; }));
        double lo = 0; double Low(double c) { lo += ((rnd.NextDouble() * 2 - 1) - lo) * c; return lo; } var snare = Smp("Snare", Gen(0.2, t => 1.1 * Low(0.45) * Math.Exp(-t * 16) + 0.55 * Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t * 24)));
        DPCMSample Tom(string n, double f) { double a = 0; return Smp(n, Gen(0.3, t => { a += 2 * Math.PI * f * (1 + 0.6 * Math.Exp(-t * 22)) / R; return (Math.Sin(a) + 0.25 * Math.Sin(2 * a)) * Math.Exp(-t * 9) * Math.Min(1, t * 800); })); }
        var kit = p.CreateInstrument(ExpansionType.None, "Drums (DPCM)"); kit.MapDPCMSample(C4, kick, 15); kit.MapDPCMSample(C4 + 1, snare, 15); var wr = p.CreateInstrument(ExpansionType.None, "WR550400 voices and toms"); string[] vn = { "famistudio", "dream", "bailar" };
        for (int i = 0; i < vn.Length; i++) { var w = WaveFile.Load(Path.Combine(Voices, $"demo-{vn[i]}.wav"), out var r); var a = Array.FindIndex(w, v => Math.Abs((int)v) > 700); var b = Array.FindLastIndex(w, v => Math.Abs((int)v) > 700); wr.MapDPCMSample(C4 + i, Smp("Voice " + vn[i], Norm(w[a..Math.Min(w.Length, b)], 0.95), r), 15); }
        wr.MapDPCMSample(C4 + 4, Tom("Tom high", 196), 15); wr.MapDPCMSample(C4 + 5, Tom("Tom mid", 147), 15); wr.MapDPCMSample(C4 + 6, Tom("Tom low", 110), 15);
        Instrument Sq(string n, int len, int from, int to, int duty) { var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len; for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1)); var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i; }
        var lead = Sq("Lead", 24, 12, 4, 1); var arp = Sq("Arp", 8, 6, 1, 2); var hat = Sq("Hat", 4, 7, 1, 0); var bass = p.CreateInstrument(ExpansionType.None, "Bass"); void N(int type, int pat, int step, int n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, Note.GetFriendlyName(n), i, Math.Max(1, len * S - 1), vol); int K(string n) => Note.FromFriendlyName(n);
        string[] root = { "D2", "A#2", "F2", "C3" }; string[][] chords = { new[] { "D4", "F4", "A4" }, new[] { "D4", "F4", "A#4" }, new[] { "C4", "F4", "A4" }, new[] { "C4", "E4", "G4" } };
        (int, string, int)[][] tune = { new[] { (0, "D5", 2), (2, "F5", 2), (4, "A5", 4), (8, "G5", 2), (10, "F5", 2), (12, "E5", 4) }, new[] { (0, "F5", 6), (6, "D5", 2), (8, "A#4", 4), (12, "D5", 4) }, new[] { (0, "C5", 2), (2, "D5", 2), (4, "F5", 4), (8, "A5", 6), (14, "G5", 2) }, new[] { (0, "G5", 6), (6, "E5", 2), (8, "C5", 4), (12, "E5", 4) } };
        for (int b = 0; b < 10; b++)
        {
            var c = b == 9 ? 0 : b % 4; if (b is 0 or 5) N(ChannelType.Wr550400Adpcm, b, 0, C4 + (b == 0 ? 0 : 1), wr, 14, 15); if (b is 1 or 7) N(ChannelType.Wr550400Adpcm, b, 0, C4 + (b == 1 ? 1 : 2), wr, 10, 15); if (b is 3 or 8) foreach (var (s, n) in new[] { (8, 4), (10, 4), (11, 5), (12, 5), (14, 6) }) N(ChannelType.Wr550400Adpcm, b, s, C4 + n, wr, s is 10 or 11 ? 1 : 2, 15); if (b is 2 or 4 or 6) foreach (var (s, n) in new[] { (6, 5), (14, 6) }) N(ChannelType.Wr550400Adpcm, b, s, C4 + n, wr, 2, 15);
            if (b == 9) { N(ChannelType.Wr550400Adpcm, b, 0, C4, wr, 14, 15); N(ChannelType.Dpcm, b, 0, C4, kit, 4, 15); N(ChannelType.Triangle, b, 0, K("D2"), bass, 10, 15); N(ChannelType.Square1, b, 0, K("D4"), lead, 10, 10); N(ChannelType.Square2, b, 0, K("A3"), lead, 10, 8); continue; }
            if (b >= 2) foreach (var (s, x) in new[] { (0, 0), (3, 0), (4, 1), (8, 0), (10, 0), (12, 1) }) N(ChannelType.Dpcm, b, s, C4 + x, kit, s == 3 ? 1 : 2, 15); foreach (var s in b < 2 ? new[] { 0, 8 } : new[] { 0, 2, 3, 6, 8, 10, 11, 14 }) N(ChannelType.Triangle, b, s, K(root[c]) + (b >= 2 && s is 3 or 11 or 14 ? 12 : 0), bass, b < 2 ? 6 : 1, 15);
            for (int s = 0; s < 16; s += b < 2 ? 4 : 2) N(ChannelType.Noise, b, s, K("C5"), hat, 1, 8); for (int s = 0; s < 16; s++) N(ChannelType.Square2, b, s, K(chords[c][new[] { 0, 1, 2, 1 }[s % 4]]) - (s % 8 >= 4 ? 0 : 12), arp, 1, b < 2 ? 6 : 8); if (b >= 2) foreach (var (s, n, l) in tune[c]) N(ChannelType.Square1, b, s, K(n) - 12, lead, l, 11);
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var dir = Path.Combine(Demos, "WR550400 Demo"); Directory.CreateDirectory(dir); var f = Path.Combine(dir, "WR550400 demo"); new ProjectFile().Save(p, f + ".fms"); long M(params int[] t) => song.Channels.Select((c, i) => t.Contains(c.Type) ? 1L << i : 0).Aggregate((a, b) => a | b);
        void Exp(string n, long m) { var w = Render(song, m); WaveFile.Save(w, f + n + ".wav", 44100, 1); Console.WriteLine($"  {(n == "" ? "all" : n),-18} {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"); }
        Exp("", -1L); Exp(" - WR550400 only", M(ChannelType.Wr550400Adpcm)); var back = new ProjectFile().Load(f + ".fms"); Console.WriteLine($"  loaded again : same sound {Render(back.Songs[0]).SequenceEqual(WaveFile.Load(f + ".wav", out _))}");
    }
}
