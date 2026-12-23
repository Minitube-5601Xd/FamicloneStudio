using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FamiStudio;

// Tests of version 1.5.0 : 3-bit ADPCM, sound circuit of the M50805 cartridge, options, separate channels export.
partial class Program
{
    // The source of Furbtendulator, read as text : its table of 84 values and the changes of the step, to compare with the formula of the app.
    static (int[][], int[]) Adpcm3Tables()
    {
        var s = File.ReadAllText(Path.Combine(Research, "3-bit ADPCM chip research", "s_ADPCM3Bit.cpp")); int[] Nums(string x) => Regex.Matches(x, @"-?\d+").Select(m => int.Parse(m.Value)).ToArray();
        var t = Regex.Match(s, @"stepTable \[4\]\[21\] =\{(.*?)\};", RegexOptions.Singleline).Groups[1].Value; var rows = Regex.Matches(t, @"\{([^}]*)\}").Select(m => Nums(m.Groups[1].Value)).ToArray();
        var add = Nums(Regex.Match(s, @"indexStep\s+\[4\] =\{(.*?)\}").Groups[1].Value); return (rows, add.Concat(Nums(Regex.Match(s, @"indexTable\s+\[26\] =\{(.*?)\}").Groups[1].Value)).ToArray());
    }

    // The chip and the program that feeds it, byte by byte, written from the rules (not from the code of the app). Returns the value after each sample.
    static List<int> Adpcm3Reference(byte[] data, int count, bool loop)
    {
        var (tab, idx) = Adpcm3Tables(); var res = new List<int>(); var fifo = new List<ulong>(); int pos = 0, output = 0, index = 0, k = 0; ulong cur = 0; bool playing = false;
        void Feed() { while (fifo.Count < 12 && pos < data.Length) { ulong f = 0; for (int i = 7; i >= 0; i--) f = (f << 8) | data[pos + i]; fifo.Add((f >> 63) != 0 ? 0 : f); pos += 8; if (loop && pos >= data.Length) pos = 0; } }
        Feed();
        while (res.Count < count)
        {
            if (k == 0) { playing = fifo.Count > 0; if (playing) { cur = fifo[0]; fifo.RemoveAt(0); Feed(); } }
            if (playing) { int c = (int)(cur & 7); cur >>= 3; int d = tab[c & 3][index]; output = Math.Max(-128, Math.Min(127, (c & 4) != 0 ? output - d : output + d)); index = idx[4 + index + idx[c & 3]]; k = (k + 1) % 21; }
            res.Add(output);
        }
        return res;
    }

    static void Adpcm3()
    {
        // 1) Table.
        var (tab, idx) = Adpcm3Tables(); int bad = 0, n = 0;
        for (int v = -128; v < 128; v++) for (int s = 0; s < 21; s++) for (int c = 0; c < 8; c++) { Adpcm3BitApu.Decode(v, s, c, out var nv, out var ns); var e = Math.Clamp(v + ((c & 4) != 0 ? -1 : 1) * tab[c & 3][s], -128, 127); n++; if (nv != e || ns != idx[4 + s + idx[c & 3]]) bad++; }
        Console.WriteLine($"  formula against the table of the emulator : {n} cases, {bad} different");
        // 2) The chip of the app : random frames (some of them ignored), loops, stops, all the periods.
        var rnd = new Random(7); int runs = 0, badRuns = 0; long compared = 0; var st = new int[Adpcm3BitApu.NumStateValues];
        for (int r = 0; r < 200; r++)
        {
            var d = new byte[8 * rnd.Next(1, 60)]; rnd.NextBytes(d); for (int i = 7; i < d.Length; i += 8) if (rnd.Next(6) != 0) d[i] &= 0x7f; else d[i] |= 0x80; var loop = r % 3 == 0; var pal = r % 5 == 0; var period = r % 4 == 3 ? rnd.Next(100, 3000) : Adpcm3BitApu.Periods[r % 3];
            var apu = new Adpcm3BitApu(pal, 44100, 16, 0, 14000); int start = rnd.Next(1, 90); var samples = Math.Min(3000, d.Length / 8 * 21 * (loop ? 3 : 1) + 50); var refs = Adpcm3Reference(d, samples, loop); var clk = pal ? 1662607.0 : 1789772.7; var stop = r % 7 == 6 ? samples / 2 : -1; var ok = true; long t = 0; var len = samples * period / Adpcm3BitApu.ClockHz * clk; var stopT = stop < 0 ? long.MaxValue : (long)(start + (stop + 0.5) * period / Adpcm3BitApu.ClockHz * clk);
            while (t < len) { var frame = 101; if (start > t && start <= t + frame) apu.Start((int)(start - t), d, period, loop); if (stopT > t && stopT <= t + frame) apu.Stop((int)(stopT - t)); apu.EndFrame(frame, 0, true); t += frame; apu.GetState(st); if (t <= start) continue; var x = (t - start) / clk * Adpcm3BitApu.ClockHz / period; if (Math.Abs(x - Math.Round(x)) < 0.02) continue; var k = (int)x - 1; var e = t >= stopT || k < 0 ? 0 : k < refs.Count ? refs[k] : refs[^1]; compared++; if (st[5] != e) { if (ok) Console.WriteLine($"  DIFF run {r} t {t} sample {k} : {st[5]}, expected {e}"); ok = false; } }
            runs++; if (!ok) badRuns++;
        }
        Console.WriteLine($"  chip against the rules of the emulator : {runs} random runs, {compared} values compared, {badRuns} runs with a difference");
        // 3) Encoder.
        var tests = new (string, short[], int)[] { ("speech 10 kHz", speech, speechRate), ("sine 440 Hz", Sine(33144, 440, 1, 0.9), 33144), ("sine 2 kHz", Sine(33144, 2000, 1, 0.9), 33144), ("quiet sine -30 dB", Sine(33144, 440, 1, 0.03), 33144), ("loud square", Enumerable.Range(0, 33144).Select(i => (short)(i % 3000 < 1500 ? -30000 : 30000)).ToArray(), 33144), ("1 sample", new short[] { 9000 }, 33144), ("empty", new short[0], 33144) };
        foreach (var (name, w, r) in tests)
        {
            var line = $"  {name,-18}:";
            for (int q = 0; q < Adpcm3BitApu.Periods.Length; q++)
            {
                var rate = (float)Adpcm3BitApu.GetSampleRate(q); var sw = Stopwatch.StartNew(); var data = AdpcmEncoder.EncodeAdpcm3Bit(w, r, rate); var ms = sw.ElapsedMilliseconds; if (data == null || data.Length == 0) { line += " nothing"; continue; }
                var prep = AdpcmEncoder.Prepare(w, r, rate, 0.004f); var dec = Adpcm3Reference(data, data.Length / 8 * 21, false); int v = 0, s = 0; for (int i = 0; i < data.Length; i += 8) { var f = BitConverter.ToUInt64(data, i); if (f >> 63 != 0) line += " IGNORED FRAME"; for (int j = 0; j < 21; j++, f >>= 3) Adpcm3BitApu.Decode(v, s, (int)(f & 7), out v, out s); }
                line += $" | {rate:0} Hz {Snr(prep.Select(x => x / 256.0).ToArray(), Enumerable.Range(0, prep.Length).Select(i => (double)dec[i]).ToArray()):0.0} dB, {data.Length} bytes, {ms} ms, ends at {v}/{s}";
            }
            Console.WriteLine(line);
        }
        // 4) In a song : pitch, loop, stop.
        foreach (var pal in new[] { false, true })
            for (int q = 0; q < Adpcm3BitApu.Periods.Length; q++)
            {
                var p = NewProject(ExpansionType.Adpcm3BitMask, out var song, 3); p.PalMode = pal; p.Adpcm3BitRate = q; var L = song.PatternLength; var r = DPCMSampleRate.Frequencies[pal ? 1 : 0, 15];
                var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144); var lp = p.CreateDPCMSampleFromWavData("Loop", Sine(33144, 331.44, 0.1, 0.5), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); inst.MapDPCMSample(C4 + 2, lp, 15, true);
                Put(song, ChannelType.Adpcm3BitSample, 0, 0, "C4", inst, L); Put(song, ChannelType.Adpcm3BitSample, 2, 0, "D4", inst, L - 20); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / (pal ? 50.007 : 60.0988); var f0 = 440 * r / 33144;
                double Rms(double a, double b) => Math.Sqrt(w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).Average(v => (double)v * v));
                Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} period {Adpcm3BitApu.Periods[q]} ({Adpcm3BitApu.GetSampleRate(q):0} Hz) : {1200 * Math.Log2(Freq(w, (int)(6 * fl), 24000) / f0):+0.00;-0.00} cents, loop {Rms(2 * L + 60, 2 * L + 80):0} RMS, stopped {Rms(3 * L - 14, 3 * L - 2):0.0}, peak {w.Max(v => Math.Abs((int)v))}"); if (!pal && q == 0) Wav("adpcm3.wav", w);
            }
        // 5) Speech.
        { var p = NewProject(ExpansionType.Adpcm3BitMask, out var song, 8); var s0 = p.CreateDPCMSampleFromWavData("Speech", speech, speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); Put(song, ChannelType.Adpcm3BitSample, 0, 0, "C4", inst, song.PatternLength * 8); song.InvalidateCumulativePatternCache(); Wav("adpcm3_speech.wav", Render(song)); }
    }

    static double Corr(double[] a, double[] b, out double gain) { double ab = 0, aa = 0, bb = 0, ma = a.Average(), mb = b.Average(); for (int i = 0; i < a.Length; i++) { var x = a[i] - ma; var y = b[i] - mb; ab += x * y; aa += x * x; bb += y * y; } gain = ab / bb; return ab / Math.Sqrt(aa * bb); }

    // One phrase of the dump of the cartridge through the class of the app, at 160 kHz.
    static double[] RunCircuit(double[] samples, int tail = 0) { var c = new M50805Circuit(); var o = new double[(samples.Length + tail) * 16]; for (int i = 0; i < samples.Length + tail; i++) for (int k = 0; k < 16; k++) { c.Step(i < samples.Length ? (int)samples[i] : 0, k); o[i * 16 + k] = c.Output; } return o; }

    static void M50805CircuitTest()
    {
        var phrases = RomPhrases();
        // 1) The class of the app against the complete simulation, with the pulses recorded from the real chip.
        foreach (var k in new[] { 0, 3 })
        {
            var wav = Path.Combine(Dl, $"aerobics{k}.wav"); var f = Path.Combine(Out, $"circuit{k}.f32"); if (!File.Exists(f)) Circuit.Main(new[] { "500", "0.2", wav, f });
            var b = File.ReadAllBytes(f); var full = Enumerable.Range(0, b.Length / 4).Select(i => (double)BitConverter.ToSingle(b, i * 4)).ToArray(); var pulses = WaveFile.Load(wav, out _).Select(v => Math.Round(v / 512.0)).ToArray(); var fast = RunCircuit(pulses); var m = Math.Min(full.Length, fast.Length);
            var c = Corr(full[..m], fast[..m], out var g); Console.WriteLine($"  phrase {k} : app against the complete simulation, correlation {c:0.0000}, gain {g:0.000}");
        }
        // 2) Volts : nothing happens at rest, and the loud parts are limited.
        { var c = new M50805Circuit(); for (int i = 0; i < 160000; i++) c.Step(0, i & 15); double lo = 9, hi = -9; foreach (var amp in new[] { 63, -63 }) for (int i = 0; i < 1600; i++) { c.Step(amp, i & 15); lo = Math.Min(lo, c.Output); hi = Math.Max(hi, c.Output); } var c2 = new M50805Circuit(); for (int i = 0; i < 160000; i++) c2.Step(0, i & 15); Console.WriteLine($"  after 1 s of silence {c2.Output * 1000:0.000} mV, Q4 at rest {M50805Circuit.RestVoltage:0.00} V, longest pulses {lo + M50805Circuit.RestVoltage:0.00} to {hi + M50805Circuit.RestVoltage:0.00} V"); }
        // 3) In a song : same waves as the class, and the volume next to the triangle.
        foreach (var pal in new[] { false, true })
        {
            var p = NewProject(ExpansionType.M50805Mask, out var song, 4); p.PalMode = pal; var L = song.PatternLength; var smp = p.CreateDPCMSampleFromWavData("Speech", speech.Take(speechRate * 2).ToArray(), speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, smp, 15); Put(song, ChannelType.M50805Speech, 0, 0, "C4", inst, L * 3); song.InvalidateCumulativePatternCache(); p.OverrideBassCutoffHz = true; p.BassCutoffHz = 2; p.ExpansionMixerSettings[ExpansionType.M50805].Override = true; p.ExpansionMixerSettings[ExpansionType.M50805].TrebleDb = 0;
            var w = Render(song); Wav($"m50805_circuit{(pal ? "_pal" : "")}.wav", w); var volts = RunCircuit(Play50805(smp.GetM50805Data(15, pal)), 300); double best = -2, at = 0, gain = 0;
            for (int d = 0; d < 1600; d += 1) { var cnt = 0; var a = new double[9000]; var b = new double[9000]; for (int i = 0; i < 9000; i++) { var s = 2000 + i * 7; if (s + d >= w.Length) break; var x = s * 160000 / 44100.0; if (x < 4 || x + 4 >= volts.Length) break; double q = 0; for (int z = -1; z <= 2; z++) q += volts[(int)x + z]; a[i] = w[s + d] / 32768.0; b[i] = q / 4; cnt++; } if (cnt < 1000) break; var c = Corr(a[..cnt], b[..cnt], out var g); if (c > best) { best = c; at = d; gain = g; } }
            var t = NewProject(0, out var ts, 1); t.PalMode = pal; var ti = t.CreateInstrument(ExpansionType.None, "T"); Put(ts, ChannelType.Triangle, 0, 0, "A3", ti, ts.PatternLength); ts.InvalidateCumulativePatternCache(); t.OverrideBassCutoffHz = true; t.BassCutoffHz = 2; var tw = Render(ts); var fr = Freq(tw, 8000, 32768); double re = 0, im = 0, nn = 0; for (int i = 0; i < 65536; i++) { var h = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / 65536); var y = tw[8000 + i] / 32768.0; re += h * y * Math.Cos(2 * Math.PI * fr * i / 44100); im += h * y * Math.Sin(2 * Math.PI * fr * i / 44100); nn += h; } var tri = 2 * Math.Sqrt(re * re + im * im) / nn;
            Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} in a song : correlation {best:0.0000} with the circuit, {at / 44.1:0.0} ms after the start, {Math.Abs(gain):0.000} per volt, triangle {tri:0.0000} : 1 V = {Math.Abs(gain) / tri:0.00} triangles (real cartridge : 2.50), peak {w.Max(v => Math.Abs((int)v)) / 32768.0:0.00}");
        }
        // 4) A loop, a new phrase in the middle of another, stop, and the time after the end.
        {
            var p = NewProject(ExpansionType.M50805Mask, out var song, 2); var L = song.PatternLength; var smp = p.CreateDPCMSampleFromWavData("S", speech.Take(speechRate / 4).ToArray(), speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, smp, 15, true); Put(song, ChannelType.M50805Speech, 0, 0, "C4", inst, 60); Put(song, ChannelType.M50805Speech, 0, 60, "C4", inst, 40); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / 60.0988; double Rms(double a, double b) => Math.Sqrt(w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).Average(v => (double)v * v));
            Console.WriteLine($"  loop {Rms(30, 58):0} RMS, second note {Rms(70, 98):0}, stopped {Rms(108, 126):0.0}"); }
        // 5) Speed.
        { var c = new M50805Circuit(); double q = 0; var sw = Stopwatch.StartNew(); for (int s = 0; s < 300000; s++) for (int k = 0; k < 16; k++) { c.Step(s * 37 % 127 - 63, k); q += c.Output; } Console.WriteLine($"  speed : {30 / sw.Elapsed.TotalSeconds:0} times faster than real time ({(q > 0 ? "+" : "-")})"); }
    }

    static bool SaveText(Project p, string f) => (bool)Asm.GetType("FamiStudio.FamistudioTextFile").GetMethod("Save").Invoke(Activator.CreateInstance(Asm.GetType("FamiStudio.FamistudioTextFile")), new object[] { p, f, p.Songs.Select(s => s.Id).ToArray(), false, FamiStudioTextFlags.None });
    static Project LoadText(string f) => (Project)Asm.GetType("FamiStudio.FamistudioTextFile").GetMethod("Load").Invoke(Activator.CreateInstance(Asm.GetType("FamiStudio.FamistudioTextFile")), new object[] { f });

    static void Options()
    {
        // The options of this version, saved and loaded in the 2 formats.
        var fms = Path.Combine(Out, "o.fms"); var txt = Path.Combine(Out, "o.txt");
        foreach (var (mask, circuit, rate) in new[] { (ExpansionType.M50805Mask, true, 0), (ExpansionType.M50805Mask, false, 0), (ExpansionType.Adpcm3BitMask, true, 0), (ExpansionType.Adpcm3BitMask, true, 2), (ExpansionType.Adpcm3BitMask | ExpansionType.M50805Mask, false, 1), (0, true, 0) })
        {
            var p = NewProject(mask, out _); p.M50805Circuit = circuit; p.Adpcm3BitRate = rate; new ProjectFile().Save(p, fms); var v = BitConverter.ToInt32(File.ReadAllBytes(fms), 4); var q = new ProjectFile().Load(fms); SaveText(p, txt); var t = LoadText(txt); var c = p.DeepClone();
            string S(Project x) => x == null ? "FAILED" : $"{(x.UsesM50805Expansion ? x.M50805Circuit ? "circuit" : "chip alone" : "-")}/{(x.UsesAdpcm3BitExpansion ? Adpcm3BitApu.Periods[x.Adpcm3BitRate].ToString() : "-")}"; var ok = S(p) == S(q) && S(p) == S(t) && S(p) == S(c); Console.WriteLine($"  {(mask == 0 ? "2A03" : ExpansionType.GetStringForMask(mask, true))} {S(p)} : version {v}, file {S(q)}, text {S(t)}, copy {S(c)} {(ok ? "OK" : "WRONG")}");
        }
        Console.WriteLine($"  new project : M50805 with circuit {new Project().M50805Circuit}, 3-bit ADPCM period {Adpcm3BitApu.Periods[new Project().Adpcm3BitRate]}");
        // The demos of the older versions must sound the same as the audio that was exported with them.
        foreach (var f in Directory.GetFiles(Demos, "*.fms", SearchOption.AllDirectories)) { var wav = Path.ChangeExtension(f, ".wav"); var p = new ProjectFile().Load(f); if (p == null) { Console.WriteLine($"  {Path.GetFileName(f)} : DOES NOT LOAD"); continue; } var v = BitConverter.ToInt32(File.ReadAllBytes(f), 4); if (!File.Exists(wav)) { Console.WriteLine($"  {Path.GetFileName(f)} : version {v}, loads (no WAV to compare)"); continue; } var a = WaveFile.Load(wav, out _); var b = Render(p.Songs[0]); var diff = a.Length != b.Length ? -1 : a.Zip(b, (x, y) => Math.Abs(x - y)).Count(x => x != 0); Console.WriteLine($"  {Path.GetFileName(f)} : version {v}{(p.UsesM50805Expansion ? ", circuit " + p.M50805Circuit : "")}, against its WAV : {(diff == 0 ? "identical" : diff < 0 ? $"other length {a.Length} {b.Length}" : $"{diff} samples different")}"); }
    }

    // The option of Bleu that was never connected : SeparateChannelsExportTndMode.
    static void TndMode()
    {
        var p = NewProject(0, out var song, 1); var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); var L = song.PatternLength; Put(song, ChannelType.Dpcm, 0, 0, "C4", inst, L); Put(song, ChannelType.Triangle, 0, 10, "A3", inst, L - 20); Put(song, ChannelType.Square1, 0, 0, "A3", inst, L - 20); song.InvalidateCumulativePatternCache(); var fld = Asm.GetType("FamiStudio.Settings").GetField("SeparateChannelsExportTndMode"); var res = new Dictionary<int, Dictionary<string, short[]>>();
        foreach (var m in new[] { 0, 1, 2 }) { fld.SetValue(null, m); var o = res[m] = new Dictionary<string, short[]>(); Action<short[], int, string> cb = (smp, nc, fn) => o[fn] = smp; Asm.GetType("FamiStudio.AudioExportUtils").GetMethod("Save").Invoke(null, new object[] { song, "x.wav", 44100, 1, 0, -1L, true, false, false, null, 0, false, false, cb }); }
        fld.SetValue(null, 0); foreach (var k in res[0].Keys) { double D(int m) => Math.Sqrt(res[0][k].Zip(res[m][k], (a, b) => (double)(a - b) * (a - b)).Average()); var w = res[0][k]; double re(short[] x, double f) { double r = 0, i = 0; for (int n = 20000; n < 64100; n++) { r += x[n] * Math.Cos(2 * Math.PI * f * n / 44100); i += x[n] * Math.Sin(2 * Math.PI * f * n / 44100); } return 2 * Math.Sqrt(r * r + i * i) / 44100; } Console.WriteLine($"  {k,-16} difference with the default : option 1 {D(1):0.00}, option 2 {D(2):0.00} RMS ; triangle (220 Hz) in this file : {re(w, 220):0.0} -> option 2 {re(res[2][k], 220):0.0}"); }
    }

    // The demo of the 3-bit ADPCM (drums and hits, on its only channel) and of the M50805 with the circuit of the cartridge (voice). Everything is made here.
    static void Demo3()
    {
        const int R = 33144, S = 6; var p = NewProject(ExpansionType.Adpcm3BitMask | ExpansionType.M50805Mask, out var song, 10); p.Name = "3-bit ADPCM and M50805 demo"; p.Author = "Dream Update"; song.Name = "New chips demo 3"; p.Adpcm3BitRate = 0;
        song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache(); var rnd = new Random(4); p.ExpansionMixerSettings[ExpansionType.M50805].Override = true; p.ExpansionMixerSettings[ExpansionType.M50805].VolumeDb = -7;
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray(); DPCMSample Smp(string n, short[] w, int r = R) => p.CreateDPCMSampleFromWavData(n, w, r);
        double ph = 0; var kick = Smp("Kick", Gen(0.26, t => { ph += 2 * Math.PI * (52 + 210 * Math.Exp(-t * 34)) / R; return Math.Sin(ph) * Math.Exp(-t * 11) * 1.15; }));
        double lo = 0; double Low(double c) { lo += ((rnd.NextDouble() * 2 - 1) - lo) * c; return lo; } var snare = Smp("Snare", Gen(0.22, t => 1.1 * Low(0.45) * Math.Exp(-t * 15) + 0.55 * Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 24)));
        double Saw(double f, double t) { double y = 0; for (int h = 1; h * f < 3400; h++) y += Math.Sin(2 * Math.PI * f * h * t) / h; return y * 0.5; } double Hz(string n) => 440 * Math.Pow(2, (Note.FromFriendlyName(n) - Note.FromFriendlyName("A4")) / 12.0);
        string[][] chords = { new[] { "A3", "C4", "E4" }, new[] { "F3", "A3", "C4" }, new[] { "G3", "B3", "D4" }, new[] { "E3", "G#3", "B3" } }; var hits = chords.Select((c, i) => Smp("Hit " + "AFGE"[i], Gen(0.42, t => c.Sum(n => Saw(Hz(n), t) + Saw(Hz(n) * 1.006, t)) * 0.17 * Math.Exp(-t * 4.5) * Math.Min(1, t * 500) * Math.Min(1, (0.42 - t) * 40)))).ToArray();
        var kit = p.CreateInstrument(ExpansionType.None, "3-bit drums and hits"); var names = new Dictionary<DPCMSample, string>(); int k = 0; foreach (var s in new[] { kick, snare }.Concat(hits)) { kit.MapDPCMSample(C4 + k, s, 15); names[s] = Note.GetFriendlyName(C4 + k); k++; }
        var voice = p.CreateInstrument(ExpansionType.None, "M50805 voice"); string[] vn = { "famistudio", "dream", "bailar" }; for (int i = 0; i < vn.Length; i++) { var w = WaveFile.Load(Path.Combine(Voices, $"demo-{vn[i]}.wav"), out var r); var a = Array.FindIndex(w, v => Math.Abs((int)v) > 700); var b = Array.FindLastIndex(w, v => Math.Abs((int)v) > 700); voice.MapDPCMSample(C4 + i, Smp("Voice " + vn[i], w[a..Math.Min(w.Length, b)], r), 15); }
        Instrument Sq(string n, int len, int from, int to, int duty) { var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len; for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1)); var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i; }
        var lead = Sq("Lead", 26, 11, 4, 2); var arp = Sq("Arp", 7, 6, 1, 1); var hat = Sq("Hat", 4, 7, 1, 0); var bass = p.CreateInstrument(ExpansionType.None, "Bass"); void N(int type, int pat, int step, string n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, n, i, Math.Max(1, len * S - 1), vol);
        string[] root = { "A2", "F2", "G2", "E2" }; (int, string, int)[][] tune = { new[] { (0, "E5", 3), (3, "C5", 3), (6, "A4", 4), (10, "B4", 2), (12, "C5", 4) }, new[] { (0, "C5", 3), (3, "A4", 3), (6, "F4", 6), (12, "A4", 4) }, new[] { (0, "B4", 3), (3, "D5", 3), (6, "G5", 4), (10, "F5", 2), (12, "D5", 4) }, new[] { (0, "E5", 6), (6, "D5", 2), (8, "B4", 4), (12, "G#4", 4) } };
        foreach (var (b, i) in new[] { (0, 0), (1, 1), (5, 2), (9, 1) }) N(ChannelType.M50805Speech, b, 0, Note.GetFriendlyName(C4 + i), voice, 16, 15);
        for (int b = 0; b < 10; b++)
        {
            var c = b == 9 ? 0 : b % 4; if (b == 9) { N(ChannelType.Adpcm3BitSample, b, 0, names[hits[0]], kit, 8, 15); N(ChannelType.Triangle, b, 0, "A2", bass, 8, 15); continue; }
            foreach (var (s, x) in b < 2 ? new[] { (0, hits[c]), (8, hits[c]) } : new[] { (0, kick), (2, hits[c]), (4, snare), (7, kick), (8, kick), (10, hits[c]), (12, snare), (b % 4 == 1 ? 15 : 14, b % 4 == 1 ? snare : kick) }) N(ChannelType.Adpcm3BitSample, b, s, names[x], kit, b < 2 ? 6 : s == 14 ? 2 : s == 15 || s == 7 ? 1 : 2, 15);
            if (b < 2) { N(ChannelType.Triangle, b, 0, root[c], bass, 6, 15); N(ChannelType.Triangle, b, 8, root[c], bass, 6, 15); continue; } foreach (var s in new[] { 0, 3, 6, 8, 10, 13 }) N(ChannelType.Triangle, b, s, s is 6 or 13 ? root[c].Replace("2", "3") : root[c], bass, 2, 15);
            for (int s = 0; s < 16; s += 2) N(ChannelType.Noise, b, s, "C5", hat, 1, 8); for (int s = 0; s < 16; s++) N(ChannelType.Square2, b, s, chords[c][new[] { 0, 1, 2, 1 }[s % 4]], arp, 1, 8); if (b != 5) foreach (var (s, n, l) in tune[c]) N(ChannelType.Square1, b, s, Down(n), lead, l, 11);
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var dir = Path.Combine(Demos, "3-bit ADPCM and M50805 Demo"); Directory.CreateDirectory(dir); var f = Path.Combine(dir, "3-bit ADPCM and M50805 demo"); new ProjectFile().Save(p, f + ".fms"); long M(params int[] t) => song.Channels.Select((c, i) => t.Contains(c.Type) ? 1L << i : 0).Aggregate((a, b) => a | b);
        void Exp(string n, long m) { var w = Render(song, m); WaveFile.Save(w, f + n + ".wav", 44100, 1); Console.WriteLine($"  {(n == "" ? "all" : n),-38} {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"); }
        Exp("", -1L); Exp(" - 3-bit ADPCM only", M(ChannelType.Adpcm3BitSample)); Exp(" - M50805 only, with the circuit", M(ChannelType.M50805Speech)); p.M50805Circuit = false; Exp(" - M50805 only, chip alone", M(ChannelType.M50805Speech)); p.M50805Circuit = true;
        var back = new ProjectFile().Load(f + ".fms"); Console.WriteLine($"  loaded again : same sound {Render(back.Songs[0]).SequenceEqual(WaveFile.Load(f + ".wav", out _))}");
    }
}
