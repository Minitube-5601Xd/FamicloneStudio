using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.5.3 : the 4-bit DAC (City Fighter IV) and the TMS5220 (LPC-PE).
partial class Program
{
    static short[] LoadVoice(string f, out int rate) => WaveFile.Load(f, out rate);
    static string[] VoiceFiles() => Directory.GetFiles(Path.Combine(Root, "Tests and tools", "M50805 voice test", "original"), "*.wav").OrderBy(f => f).ToArray();
    static string Hash(byte[] b) => b == null ? "null" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b)).Substring(0, 16);

    // What the converter of the M50805 gives. The same with the app of any version, to compare them.
    static void SpeechHashes()
    {
        var list = VoiceFiles().Concat(Directory.GetFiles(Dl, "*.wav").OrderBy(f => f)); var all = new List<byte>(); var n = 0;
        foreach (var f in list) foreach (var k in new[] { 1.0f, 0.83f }) { var w = LoadVoice(f, out var r); var e = M50805Encoder.Encode(w, r * k); all.AddRange(e ?? new byte[0]); n++; }
        all.AddRange(M50805Encoder.Encode(Noise(20000), 16000) ?? new byte[0]); all.AddRange(M50805Encoder.Encode(Sine(16000, 300, 1, .5), 16000) ?? new byte[0]);
        Console.WriteLine($"  {n + 2} voices, {all.Count} bytes, {Hash(all.ToArray())}");
    }

    static int[] Say5220(byte[] data) { var s = new Tms5220Synth(data); var o = new List<int>(); while (!s.Done && o.Count < 4000000) o.Add(s.Clock(out _)); return o.ToArray(); }

    // Phrases for the comparison with the code of MAME (see "TMS5220 vs MAME").
    static void Tms5220Dump()
    {
        var dir = Path.Combine(Out, "tms5220"); Directory.CreateDirectory(dir); var i = 0; var rnd = new Random(5220);
        void Add(byte[] d) { File.WriteAllBytes(Path.Combine(dir, $"p{i:000}.bin"), d); File.WriteAllBytes(Path.Combine(dir, $"p{i:000}.raw"), Say5220(d).Select(v => (byte)(sbyte)v).ToArray()); i++; }
        foreach (var f in VoiceFiles().Concat(Directory.GetFiles(Dl, "*.wav"))) { var w = LoadVoice(f, out var r); Add(Tms5220Encoder.Encode(w, r)); }
        var real = i; for (int k = 0; k < 300; k++) { var d = new byte[20 + rnd.Next(400)]; rnd.NextBytes(d); Add(d); }
        Console.WriteLine($"  {real} voices and {i - real} phrases with random bits");
    }

    static void Voices5220()
    {
        var dir = Path.Combine(Out, "tms5220 digits"); Directory.CreateDirectory(dir); double sec = 0; long bytes = 0; var dist = new List<double>();
        foreach (var f in VoiceFiles())
        {
            var w = LoadVoice(f, out var r); var d = Tms5220Encoder.Encode(w, r); var o = Say5220(d); bytes += d.Length; sec += w.Length / (double)r;
            WaveFile.Save(o.Select(v => (short)(v * 250)).ToArray(), Path.Combine(dir, Path.GetFileName(f)), 8000, 1);
            // The same with the 4-bit DAC, 4 times the rate, with its steps and its capacitor.
            var c = AdpcmEncoder.EncodeCf4Dac(w, r, 3605); var c4 = new short[c.Length * 4]; var y = 0.0; var al = 1 - Math.Exp(-2 * Math.PI * Cf4DacApu.FilterHz / (3605 * 4)); for (int i = 0; i < c4.Length; i++) { y += (Cf4DacApu.Levels[c[i / 4]] - Cf4DacApu.Levels[8] - y) * al; c4[i] = (short)(y * 50000); }
            Directory.CreateDirectory(Path.Combine(Out, "cf4 digits")); WaveFile.Save(c4, Path.Combine(Out, "cf4 digits", Path.GetFileName(f)), 14420, 1);
            var unv = 0; var s = new Tms5220Synth(d); while (!s.Done) { s.Clock(out var u); if (Math.Abs(u) > 2047) unv++; } dist.Add(100.0 * unv / o.Length);
        }
        Console.WriteLine($"  {bytes / sec:0} bytes per second, samples over the limit {dist.Average():0.00}% (max {dist.Max():0.00}%)");
    }

    static void Cf4Dac()
    {
        // 1) The levels, against the 4 resistors, by hand : 1/510 + 1/1000 + 1/2000 + 1/3900.
        var g = new[] { 1 / 3900.0, 1 / 2000.0, 1 / 1000.0, 1 / 510.0 }; var worst = 0.0; for (int c = 0; c < 16; c++) { double v = 0; for (int b = 0; b < 4; b++) if ((c >> b & 1) != 0) v += g[b]; worst = Math.Max(worst, Math.Abs(v / g.Sum() - Cf4DacApu.Levels[c])); }
        Console.WriteLine($"  levels : {string.Join(" ", Cf4DacApu.Levels.Select(v => v.ToString("0.000")))}, biggest error {worst:E1}, always going up {Enumerable.Range(1, 15).All(i => Cf4DacApu.Levels[i] > Cf4DacApu.Levels[i - 1])}, filter {Cf4DacApu.FilterHz:0} Hz");

        // 2) Speed, volume and filter in the final sound. A sample with 2 values, one per DAC sample : its frequency is half of the rate.
        for (int r = 0; r < Cf4DacApu.CyclesPerSample.Length; r++) foreach (var filt in new[] { true, false }) foreach (var pal in new[] { false, true })
        {
            var a = new Cf4DacApu(pal, 48000, 16, -5, 14000); a.SetRate(r); a.SetFilterEnabled(filt); var wave = new byte[] { 0, 0, 0, 0, 15, 15, 15, 15 }; var clk = pal ? NesApu.FreqPal : (double)NesApu.FreqNtsc; a.Start(100, wave, 0, true); var o = new List<short>(); var buf = new short[2000]; double pos = 0; const int Fr = 29781;
            for (int k = 0; k < 90; k++) { pos += Fr * 48000 / clk; var n = (int)pos; pos -= n; a.EndFrame(Fr, n, false); Array.Clear(buf); unsafe { fixed (short* p = buf) a.MixInto(p, n, false); } o.AddRange(buf.Take(n)); }
            var s = o.ToArray(); var f = Freq(s, 8000, 48000, 48000); var want = Cf4DacApu.GetSampleRate(r, pal) / 8; var lv = Level(s, f * 44100 / 48000, 8000, 48000);
            var full = 0.548 * 65535 * 4 / Math.PI / 2; var blk = full * Math.Sin(Math.PI / 2) ; var rc = filt ? 1 / Math.Sqrt(1 + Math.Pow(f / Cf4DacApu.FilterHz, 2)) : 1;
            Console.WriteLine($"  rate {r} {(pal ? "PAL " : "NTSC")} {(filt ? "cartridge" : "DAC only ")} : {f * 8:0.0} Hz (should be {want * 8:0.0}), level {20 * Math.Log10(lv / (blk * rc)):+0.00;-0.00} dB from the calculation {(Math.Abs(f / want - 1) < 1e-3 && Math.Abs(20 * Math.Log10(lv / (blk * rc))) < 1.0 ? "OK" : "WRONG")}");
        }

        // 3) The converter : the closest level always, silence gives the middle, and the end too.
        var enc = AdpcmEncoder.EncodeCf4Dac(Norm(speech, 1.0), speechRate, 3605); Console.WriteLine($"  speech uses {enc.Distinct().Count()} of the 16 levels, silence gives {string.Join(",", AdpcmEncoder.EncodeCf4Dac(new short[4000], 8000, 3605).Distinct())}, the last one is {enc.Last()}");
    }

    static void Chips153()
    {
        Cf4Dac();
        // The 2 chips in a song : they play where their note is, stop, and only the 4-bit DAC changes with its options.
        foreach (var (m, t) in new[] { (ExpansionType.Cf4DacMask, ChannelType.Cf4DacSample), (ExpansionType.Tms5220Mask, ChannelType.Tms5220Speech) })
        {
            var p = NewProject(m, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", speech, speechRate), 15);
            Put(song, t, 0, 32, "C4", inst, 60); song.InvalidateCumulativePatternCache(); var w = Render(song); var first = Array.FindIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var last = Array.FindLastIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var fr = 1 / 60.0988;
            Console.WriteLine($"  {ExpansionType.InternalNames[ExpansionType.GetValueFromMask(m)]} : note at {32 * fr:0.000} s, sound from {first:0.000} to {last:0.000} s, peak {w.Max(v => Math.Abs((int)v))}, channel {song.GetChannelByType(t).NameWithExpansion}, muted {Render(song, ~(1L << song.GetChannelByType(t).Index)).Max(v => Math.Abs((int)v))}");
            if (m == ExpansionType.Cf4DacMask) { p.Cf4DacFilter = false; var w2 = Render(song); p.Cf4DacFilter = true; p.Cf4DacRate = 3; var w3 = Render(song); Console.WriteLine($"    the options change the sound : {!w.SequenceEqual(w2)}, {!w.SequenceEqual(w3)}"); Wav("cf4 cartridge.wav", w); Wav("cf4 dac only.wav", w2); p.Cf4DacRate = 0; } else Wav("tms5220.wav", w);
        }
        // Files : version, options, and the channel of every chip in the right place with all of them on.
        {
            var p = Everything(); p.SetExpansionAudioMask(ExpansionType.AllMask & ~ExpansionType.EPSMMask & ~ExpansionType.Mxm1Mask); p.Cf4DacRate = 2; p.Cf4DacFilter = false; var song = p.Songs[0]; var inst = p.Instruments.First(i => i.Name == "Samples"); foreach (var t in new[] { ChannelType.Cf4DacSample, ChannelType.Tms5220Speech }) Put(song, t, 1, 0, "C4", inst, 100); song.InvalidateCumulativePatternCache();
            var bad = song.Channels.Where((c, i) => c.Index != i || Channel.ChannelTypeToIndex(c.Type, p.ExpansionAudioMask, p.ExpansionNumN163Channels) != i).Count(); var f1 = Path.Combine(Out, "all153.fms"); var t1 = Path.Combine(Out, "all153a.txt"); var t2 = Path.Combine(Out, "all153b.txt"); var t3 = Path.Combine(Out, "all153c.txt");
            new ProjectFile().Save(p, f1); var q = new ProjectFile().Load(f1); SaveText(p, t1); SaveText(q, t2); var r = LoadText(t1); SaveText(r, t3); var a = Render(song);
            Console.WriteLine($"  all the chips : {song.Channels.Length} channels, {bad} in the wrong place, version {BitConverter.ToInt32(File.ReadAllBytes(f1), 4)}, options {q.Cf4DacRate} {q.Cf4DacFilter}, from text {r.Cf4DacRate} {r.Cf4DacFilter}, same text {File.ReadAllText(t1) == File.ReadAllText(t2)} {File.ReadAllText(t1) == File.ReadAllText(t3)}, same sound {a.SequenceEqual(Render(q.Songs[0]))}");
            foreach (var m in new[] { ExpansionType.Cf4DacMask, ExpansionType.Tms5220Mask, ExpansionType.Wr550400Mask, ExpansionType.Msm6585Mask, 0 }) { var n = NewProject(m, out _, 1); f1 = Path.Combine(Out, "one153.fms"); new ProjectFile().Save(n, f1); Console.Write($"  {ExpansionType.InternalNames[ExpansionType.GetValueFromMask(m)]} saves as {BitConverter.ToInt32(File.ReadAllBytes(f1), 4)};"); } Console.WriteLine();
        }
        // The registers while a song plays.
        {
            var p = NewProject(ExpansionType.Cf4DacMask | ExpansionType.Tms5220Mask, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "Voices"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Voice", speech, speechRate), 15); foreach (var t in new[] { ChannelType.Cf4DacSample, ChannelType.Tms5220Speech }) Put(song, t, 0, 0, "C4", inst, 150); song.InvalidateCumulativePatternCache(); new ProjectFile().Save(p, Path.Combine(Out, "two153.fms"));
            var regs = new NesApu.NesRegisterValues(); PlayFrames(song, 60, (f, pl) => { if (f != 12 && f != 24 && f != 59) return; regs.ReadRegisterValues(NesApu.APU_WAV_EXPORT); foreach (var v in new RegisterViewer[] { new Cf4DacRegisterViewer(regs), new Tms5220RegisterViewer(regs) }) Console.WriteLine($"  frame {f} : " + string.Join(", ", v.InterpeterRows[0].Select(r => $"{r.Label} {r.GetValue()}"))); });
        }
        // Each chip alone, and all of them : it has to load again.
        {
            var f1 = Path.Combine(Out, "one153.fms"); var bad = 0; var seen = new List<int>(); for (int i = 0; i <= ExpansionType.Count; i++) { var p = NewProject(i == 0 ? 0 : i == ExpansionType.Count ? ExpansionType.AllMask : 1 << (i - 1), out _, 1); foreach (var fl in new[] { true, false }) { p.Msm6585Filter = fl; p.M50805Circuit = fl; p.Vt02PcmDma = fl; new ProjectFile().Save(p, f1); seen.Add(BitConverter.ToInt32(File.ReadAllBytes(f1), 4)); var q = new ProjectFile().Load(f1); if (q == null || q.ExpansionAudioMask != p.ExpansionAudioMask) { bad++; Console.WriteLine($"  DOES NOT LOAD : {i} version {seen.Last()}"); } } }
            Console.WriteLine($"  each chip alone, saved and loaded : {bad} problems, versions {string.Join(" ", seen.Distinct().OrderBy(v => v))}");
        }
        // Projects of 1.5.2 with the other chips open and sound the same.
        foreach (var f in Directory.GetFiles(Demos, "*.fms", SearchOption.AllDirectories).OrderBy(f => f)) { var p = new ProjectFile().Load(f); Console.WriteLine($"  {Path.GetFileName(f)} : version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}, {Hash(System.Runtime.InteropServices.MemoryMarshal.AsBytes<short>(Render(p.Songs[0])).ToArray())}"); }
    }
}
partial class Program
{
    // The demo of the 4-bit DAC (City Fighter IV) and the TMS5220 : one shouts, the other one is a robot. Everything is made here, nothing comes from the games.
    static void Demo5()
    {
        const int R = 33144, S = 5; var p = NewProject(ExpansionType.Cf4DacMask | ExpansionType.Tms5220Mask, out var song, 14); p.Name = "4-bit DAC (City Fighter IV) and TMS5220 demo"; p.Author = "Dream Update"; song.Name = "Round one"; var mix = p.ExpansionMixerSettings; mix[ExpansionType.Tms5220].Override = true; mix[ExpansionType.Tms5220].VolumeDb = -1.5f;
        song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache(); var rnd = new Random(5);
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray(); DPCMSample Smp(string n, short[] w, int r = R) => p.CreateDPCMSampleFromWavData(n, w, r);
        double ph = 0; var kick = Smp("Kick", Gen(0.22, t => { ph += 2 * Math.PI * (48 + 260 * Math.Exp(-t * 40)) / R; return Math.Sin(ph) * Math.Exp(-t * 13) * 0.85; })); double lo = 0; double Low(double c) { lo += ((rnd.NextDouble() * 2 - 1) - lo) * c; return lo; } var snare = Smp("Snare", Gen(0.18, t => 1.2 * Low(0.5) * Math.Exp(-t * 18) + 0.5 * Math.Sin(2 * Math.PI * 200 * t) * Math.Exp(-t * 26)));
        var kit = p.CreateInstrument(ExpansionType.None, "Drums (DPCM)"); kit.MapDPCMSample(C4, kick, 15); kit.MapDPCMSample(C4 + 1, snare, 15);
        var voices = p.CreateInstrument(ExpansionType.None, "Voices"); string[] vn = { "round", "fight", "win", "robot", "version" }; for (int i = 0; i < vn.Length; i++) { var w = WaveFile.Load(Path.Combine(Voices, $"demo5-{vn[i]}.wav"), out var r); var a = Array.FindIndex(w, v => Math.Abs((int)v) > 700); var b = Array.FindLastIndex(w, v => Math.Abs((int)v) > 700); voices.MapDPCMSample(C4 + i, Smp("Voice " + vn[i], Norm(w[Math.Max(0, a - 200)..Math.Min(w.Length, b + 400)], 0.95), r), 15); }
        Instrument Sq(string n, int len, int from, int to, int duty) { var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len; for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1)); var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i; }
        var lead = Sq("Lead", 28, 12, 5, 1); var stab = Sq("Stab", 9, 8, 1, 2); var hat = Sq("Hat", 4, 7, 1, 0); var bass = p.CreateInstrument(ExpansionType.None, "Bass"); void N(int type, int pat, int step, int n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, Note.GetFriendlyName(n), i, Math.Max(1, len * S - 1), vol); int K(string n) => Note.FromFriendlyName(n);
        void Say(int chip, int bar, int voice) { var ch = song.GetChannelByType(chip); var pt = ch.PatternInstances[bar] ?? ch.CreatePatternAndInstance(bar); var nt = pt.GetOrCreateNoteAt(0); nt.Value = (byte)(C4 + voice); nt.Instrument = voices; nt.Duration = Math.Min(16 * S * (voice == 3 ? 4 : 2), (int)(p.Samples.First(s => s.Name == "Voice " + vn[voice]).SourceDuration * 60.0988 + 6)); }
        string[] root = { "E2", "C2", "D2", "B2" }; string[][] chords = { new[] { "E4", "G4", "B4" }, new[] { "E4", "G4", "C5" }, new[] { "D4", "F#4", "A4" }, new[] { "D#4", "F#4", "B4" } };
        (int, string, int)[][] tune = { new[] { (0, "E5", 3), (3, "G5", 3), (6, "B5", 4), (10, "A5", 2), (12, "G5", 2), (14, "F#5", 2) }, new[] { (0, "G5", 6), (6, "E5", 2), (8, "C5", 3), (11, "E5", 3), (14, "G5", 2) }, new[] { (0, "A5", 3), (3, "F#5", 3), (6, "D5", 4), (10, "E5", 2), (12, "F#5", 4) }, new[] { (0, "B5", 4), (4, "A5", 2), (6, "F#5", 2), (8, "D#5", 6), (14, "F#5", 2) } };
        Say(ChannelType.Cf4DacSample, 0, 0); Say(ChannelType.Cf4DacSample, 1, 1); Say(ChannelType.Tms5220Speech, 6, 3); Say(ChannelType.Cf4DacSample, 12, 2); Say(ChannelType.Tms5220Speech, 10, 4);
        for (int b = 0; b < 14; b++)
        {
            var quiet = b is >= 6 and <= 9 || b == 10 || b == 11; var c = b < 2 ? 0 : b == 13 ? 0 : (b - 2) % 4;
            if (b == 0) { N(ChannelType.Triangle, b, 0, K("E2"), bass, 14, 15); N(ChannelType.Square2, b, 0, K("E3"), lead, 14, 7); continue; } if (b == 13) { N(ChannelType.Dpcm, b, 0, C4, kit, 4, 15); N(ChannelType.Triangle, b, 0, K("E2"), bass, 10, 15); N(ChannelType.Square1, b, 0, K("E4"), lead, 10, 11); N(ChannelType.Square2, b, 0, K("B3"), lead, 10, 8); continue; }
            foreach (var (s, x) in b == 1 ? new[] { (8, 1), (10, 1), (12, 1), (13, 1), (14, 1), (15, 1) } : quiet ? new[] { (0, 0), (8, 0) } : new[] { (0, 0), (3, 0), (4, 1), (7, 0), (10, 0), (12, 1), (15, 1) }) N(ChannelType.Dpcm, b, s, C4 + x, kit, 1, 15); if (b == 1) continue;
            foreach (var s in quiet ? new[] { 0, 3, 6, 8, 11, 14 } : new[] { 0, 2, 3, 6, 8, 10, 11, 14 }) N(ChannelType.Triangle, b, s, K(root[c]) + (s is 3 or 11 ? 12 : 0), bass, 1, 15); for (int s = quiet ? 4 : 2; s < 16; s += quiet ? 8 : 4) N(ChannelType.Noise, b, s, K("C5"), hat, 1, 8);
            foreach (var s in new[] { 0, 3, 6, 9, 12, 14 }) N(ChannelType.Square2, b, s, K(chords[c][s / 3 % 3]) - 12, stab, 2, quiet ? 5 : 9); if (!quiet) foreach (var (s, n, l) in tune[c]) N(ChannelType.Square1, b, s, K(n) - 12, lead, l, 11);
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var dir = Path.Combine(Demos, "4-bit DAC (City Fighter IV) and TMS5220 Demo"); Directory.CreateDirectory(dir); var f = Path.Combine(dir, "4-bit DAC (City Fighter IV) and TMS5220 demo"); new ProjectFile().Save(p, f + ".fms"); long M(params int[] t) => song.Channels.Select((c, i) => t.Contains(c.Type) ? 1L << i : 0).Aggregate((a, b) => a | b);
        void Exp(string n, long m) { var w = Render(song, m); WaveFile.Save(w, f + n + ".wav", 44100, 1); Console.WriteLine($"  {(n == "" ? "all" : n),-18} {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"); }
        Exp("", -1L); Exp(" - 4-bit DAC only", M(ChannelType.Cf4DacSample)); Exp(" - TMS5220 only", M(ChannelType.Tms5220Speech)); var back = new ProjectFile().Load(f + ".fms"); Console.WriteLine($"  loaded again : same sound {Render(back.Songs[0]).SequenceEqual(WaveFile.Load(f + ".wav", out _))}");
        // Loop of the voices : how long each one is, in bars.
        Console.WriteLine("  " + string.Join(", ", vn.Select(v => $"{v} {p.Samples.First(s => s.Name == "Voice " + v).SourceDuration * 60.0988 / (16 * S):0.0} bars")));
    }
}
