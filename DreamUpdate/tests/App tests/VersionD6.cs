using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.6.0 : the TSP50C04, the Mandarin voice of the Subor V and of the SB-97 (LPC-D6).
partial class Program
{
    static double[] SayD6(byte[] data) { var s = new Tsp50C04Synth(data); var o = new List<double>(); while (!s.Done && o.Count < 4000000) o.Add(s.Clock()); return o.ToArray(); }

    // From one rate to another, for the 10 kHz of MelDist, in 1/63 of the limit of the chip.
    static double[] To10k(IEnumerable<double> x, double rate, double limit)
    {
        var a = x.Select(v => (short)Math.Clamp(v / limit * 32767, -32767, 32767)).ToArray(); return AdpcmEncoder.Prepare(a, (float)rate, 10000, 0.0f).Select(v => v * 63 / 32768.0).ToArray();
    }

    // The samples of a real VT32 ROM (samples.bin of "VT32 vs a real console/adpcm_rules.py"), played by the chip of the app : they have to end at 0.
    static void Vt32Rom(string samples)
    {
        if (samples == null || !File.Exists(samples)) { Console.WriteLine("  (no samples)"); return; }
        using var rd = new BinaryReader(File.OpenRead(samples)); int n = rd.ReadInt32(), good = 0, whole = 0; var st = new int[Vt32Apu.NumVoices * Vt32Apu.NumStateValues]; var show = new List<short>();
        for (int i = 0; i < n; i++)
        {
            var d = rd.ReadBytes(rd.ReadInt32()); var a = new Vt32Apu(false, 44100, 16, 0, 14000); a.SetCyclesPerSample(0, 107); a.StartVoice(1, 0, d, false, false); int last = 0, address = 0;
            for (int t = 0; ; t++) { a.EndFrame(107, 0, true); a.GetState(st); if (t > 1 && st[0] == 0) break; if (st[0] != 0) { last = st[3]; address = st[2]; if (i % 60 == 20) show.Add((short)(last * 12)); } }
            if (Math.Abs(last) <= 30) good++; if (address >= d.Length - 3 - 40) whole++;
        }
        Wav("vt32 rom samples (private).wav", show.ToArray()); Console.WriteLine($"  {n} samples of the ROM in the chip of the app : {whole} play until the end, {good} end within 30 of 0");
    }

    static void LpcD6(string messages)
    {
        // 1) All the messages of the ROM. "Subor V speech (LPC-D6)/compare.py" plays them too, on its own, and compares both, and also with the captures of a real SB-97.
        if (messages != null && File.Exists(messages))
        {
            using var rd = new BinaryReader(File.OpenRead(messages)); using var wr = new BinaryWriter(File.Create(Path.Combine(Out, "d6 messages.f32"))); var n = rd.ReadInt32(); var peaks = new List<double>(); long total = 0;
            for (int i = 0; i < n; i++) { var o = SayD6(rd.ReadBytes(rd.ReadInt32())); wr.Write(o.Length); foreach (var v in o) wr.Write((float)v); peaks.Add(o.Length > 0 ? o.Max(Math.Abs) : 0); total += o.Length; }
            peaks.Sort(); Console.WriteLine($"  {n} messages of the ROM, {total / (double)Tsp50C04Synth.SampleRateHz:0} s, loudest point {peaks[n / 2]:0} of {Tsp50C04Synth.MaxOutput} (median), {peaks[n - 1]:0} at most");
        }

        // 2) The converter, with the voices of the exam. The same voices with the TMS5220, to compare.
        var dir = Path.Combine(Out, "d6 voices"); Directory.CreateDirectory(dir); double sec = 0, time = 0, over = 0; double[] dist = new double[4], size = new double[2]; var files = VoiceFiles().Where((_, i) => i % 3 == 0).ToArray();
        foreach (var f in files)
        {
            var w = LoadVoice(f, out var r); var sw = Stopwatch.StartNew(); var d = Tsp50C04Encoder.Encode(w, r); time += sw.Elapsed.TotalSeconds; sec += w.Length / (double)r; var o = SayD6(d); size[0] += d.Length; over += o.Count(v => Math.Abs(v) > Tsp50C04Synth.MaxOutput) / (double)o.Length;
            var want = To10k(w.Select(v => (double)v), r, 32768); var t = Tms5220Encoder.Encode(w, r); size[1] += t.Length; var (a, b) = MelDist(want, To10k(o, Tsp50C04Synth.SampleRateHz, Tsp50C04Synth.MaxOutput)); var (c, e) = MelDist(want, To10k(Say5220(t).Skip(Tms5220Synth.FrameSamples).Select(v => (double)v), Tms5220Synth.SampleRateHz, 128)); dist[0] += a; dist[1] += b; dist[2] += c; dist[3] += e;
            WaveFile.Save(o.Select(v => (short)Math.Clamp(v * 8, -32767, 32767)).ToArray(), Path.Combine(dir, Path.GetFileName(f)), Tsp50C04Synth.SampleRateHz, 1);
        }
        for (int i = 0; i < 4; i++) dist[i] /= files.Length;
        Console.WriteLine($"  converter : {files.Length} voices, {size[0] / sec:0} bytes per second, shape of the spectrum {dist[1]:0.0} dB from the original, {100 * over / files.Length:0.00}% of the samples over the limit. TMS5220 : {size[1] / sec:0} bytes per second, {dist[3]:0.0} dB"); Console.WriteLine($"  time : {time / sec:0.00} s per second of voice ({time * 1000:0} ms)");
        foreach (var hz in new[] { 80.0, 130.0, 217.3, 400.0 })
        {
            // A buzz with 3 formants, almost a vowel : does the voice have the same pitch ?
            var w = new short[10150]; double[] y1 = new double[3], y2 = new double[3]; for (int i = 0; i < w.Length; i++) { double x = (int)(i * hz / 10150) != (int)((i - 1) * hz / 10150) ? 1 : 0, s = 0; for (int k = 0; k < 3; k++) { var q = Math.Exp(-Math.PI * 90 / 10150); var y = x + 2 * q * Math.Cos(2 * Math.PI * new[] { 700, 1220, 2600 }[k] / 10150) * y1[k] - q * q * y2[k]; y2[k] = y1[k]; y1[k] = y; s += y; } w[i] = (short)(s * 2500); }
            var d = Tsp50C04Encoder.Encode(w, 10150); var c = new Tsp50C04Synth(d); var ps = new List<double>(); var v = 0; for (int i = 0; !c.Done; i++) { c.Clock(); if (i % 200 == 100) { ps.Add(c.Pitch / 16.0); if (c.Voiced) v++; } } ps.Sort(); Console.Write($"  {hz} Hz -> {10150 / ps[ps.Count / 2]:0.0} Hz, voiced {100 * v / ps.Count}%;");
        }
        Console.WriteLine();
        foreach (var (nm, w) in new[] { ("silence", new short[5000]), ("1 sample", new short[] { 1000 }), ("empty", new short[0]), ("noise", Noise(30000)), ("sine 60 Hz", Sine(10000, 60, 1, 0.9)), ("sine 1.2 kHz", Sine(10000, 1200, 1, 0.9)) }) { var e = Tsp50C04Encoder.Encode(w, 10000); Console.Write($"  {nm} : {(e == null ? "nothing" : $"{e.Length} bytes, {SayD6(e).Length} samples, loudest {SayD6(e).DefaultIfEmpty().Max(Math.Abs):0}")};"); }
        Console.WriteLine();

        // 3) In a song, against the synthesizer alone : when it starts, its speed, its volume, where it stops. NTSC and PAL, loop, mute.
        foreach (var pal in new[] { false, true })
        {
            var p = NewProject(ExpansionType.Tsp50C04Mask, out var song, 4); p.PalMode = pal; p.OverrideBassCutoffHz = true; p.BassCutoffHz = 2; var smp = p.CreateDPCMSampleFromWavData("Speech", speech.Take(speechRate * 2).ToArray(), speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, smp, 15); Put(song, ChannelType.Tsp50C04Speech, 0, 32, "C4", inst, 60); song.InvalidateCumulativePatternCache();
            var w = Render(song); var ch = song.GetChannelByType(ChannelType.Tsp50C04Speech); var o = SayD6(smp.GetTsp50C04Data(15, pal)); var fr = pal ? 1 / 50.007 : 1 / 60.0988; double best = -2, at = 0, gain = 0; var t0 = (int)(32 * fr * 44100); var end = (int)(27 * fr * 44100);
            for (int d = -200; d < 1200; d++) { double ab = 0, aa = 0, bb = 0; for (int i = 500; i < end; i += 3) { var x = i * 10150 / 44100.0; var j = (int)x; if (j + 1 >= o.Length) break; var v = Math.Clamp(o[j] + (o[j + 1] - o[j]) * (x - j), -3840, 3840); ab += w[t0 + i + d] * v; aa += (double)w[t0 + i + d] * w[t0 + i + d]; bb += v * v; } var c = ab / Math.Sqrt(aa * bb + 1e-9); if (c > best) { best = c; at = d; gain = ab / bb; } }
            var last = Enumerable.Range(1, w.Length - 1).Last(i => Math.Abs(w[i] - w[i - 1]) > 60) / 44100.0; Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} : correlation {best:0.0000} with the synthesizer, {at / 44.1:0.0} ms after the note, volume {gain * 7680 / 65536:0.000}, note until {92 * fr:0.000} s, sound until {last:0.000} s, {ch.NameWithExpansion}, muted {Render(song, ~(1L << ch.Index)).Max(v => Math.Abs((int)v))}"); if (!pal) Wav("d6_speech.wav", w);
            if (!pal) { var regs = new NesApu.NesRegisterValues(); PlayFrames(song, 60, (f, pl) => { if (f != 50) return; regs.ReadRegisterValues(NesApu.APU_WAV_EXPORT); var v = RegisterViewer.CreateForExpansion(ExpansionType.Tsp50C04, regs); Console.WriteLine($"  registers : " + string.Join(", ", v.InterpeterRows[0].Select(r => $"{r.Label} {r.GetValue()}"))); }); }
        }
        {
            var p = NewProject(ExpansionType.Tsp50C04Mask, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", speech.Take(speechRate / 3).ToArray(), speechRate), 15, true); Put(song, ChannelType.Tsp50C04Speech, 0, 0, "C4", inst, 120); song.InvalidateCumulativePatternCache(); var w = Render(song); Console.WriteLine($"  loop of 0.33 s : it still sounds after 1.5 s {w.Skip(66150).Take(8000).Max(v => Math.Abs((int)v)) > 2000}");
        }
    }
}
