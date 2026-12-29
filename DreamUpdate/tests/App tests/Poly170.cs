using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FamiStudio;

// DPCM polyphony (1.7.0) : "poly".
partial class Program
{
    static double Mag(short[] w, int start, int count, double f, double rate = 44100)
    {
        double re = 0, im = 0; for (int i = 0; i < count; i++) { var win = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / count); re += w[start + i] * win * Math.Cos(2 * Math.PI * f * i / rate); im += w[start + i] * win * Math.Sin(2 * Math.PI * f * i / rate); }
        return 4 * Math.Sqrt(re * re + im * im) / count;
    }

    static Instrument PolyInst(Project p, string name, byte preset) { var i = p.CreateInstrument(ExpansionType.PolyDpcm, name); i.FdsWavePreset = preset; return i; }

    static void PolyDebug()
    {
        foreach (var mask in new[] { ExpansionType.NoneMask, ExpansionType.PolyDpcmMask }) foreach (var at in new[] { 0, 1 })
        {
            var p = NewProject(mask, out var song, 2); var sq = p.CreateInstrument(ExpansionType.None, "Sq"); Put(song, ChannelType.Square1, at, 0, "A2", sq, 60, 15); Put(song, ChannelType.Triangle, at, 80, "A2", sq, 60); Put(song, ChannelType.Square2, at, 80, "A3", sq, 60, 15); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / 60.0988; var L = at * song.PatternLength;
            Console.WriteLine($"  mask {mask:X} pattern {at} : square 110 Hz {Mag(w, (int)((L + 5) * fl), 30000, 110):0}, triangle {Mag(w, (int)((L + 85) * fl), 30000, 110):0}, square 2 {Mag(w, (int)((L + 85) * fl), 30000, 220):0}, square {Freq(w, (int)((L + 5) * fl), 30000):0.0} Hz {Mag(w, (int)((L + 5) * fl), 30000, 220):0}");
        }
        foreach (var mask in new[] { ExpansionType.NoneMask, ExpansionType.PolyDpcmMask }) { var p = NewProject(mask, out var song, 1); var kit = p.CreateInstrument(ExpansionType.None, "Kit"); var s = p.CreateDPCMSampleFromWavData("Loop", Sine(22050, 300, 0.05, 0.9), 22050); kit.MapDPCMSample(C4, s, 15, true); Put(song, ChannelType.Dpcm, 0, 0, "C4", kit, 100); song.InvalidateCumulativePatternCache(); var w = Render(song); Console.WriteLine($"  loop, mask {mask:X} : {Freq(w, 5000, 40000):0.0} Hz, {s.ProcessedData.Length} bytes of DPCM, {s.GetPolyDpcmData(15, false, true, 3).Length} values, last {string.Join(" ", s.GetPolyDpcmData(15, false, true, 3).TakeLast(12))}"); }
    }

    static void Poly()
    {
        // The tables and the encoder.
        Console.WriteLine($"  bits for -16 to +16 : {string.Join(" ", new[] { -16, -12, -8, -4, 0, 4, 8, 12, 16 }.Select(d => $"{PolyDpcmMixer.BitsTable[(byte)d]:X2}"))}, silence stays at {PolyDpcmMixer.InitialLevel} with {PolyDpcmMixer.BitsTable[0]:X2}");
        {
            var m = new PolyDpcmMixer(3); var rnd = new Random(5); var dac = PolyDpcmMixer.InitialLevel; int lo = 127, hi = 0, wrong = 0, ignored = 0, n = 400000; var square = Enumerable.Range(0, 64).Select(i => (byte)(i < 32 ? 0 : 31)).ToArray(); var smp = Enumerable.Range(0, 5000).Select(i => (byte)(rnd.Next(2) * 31)).ToArray();
            for (int i = 0; i < n; i++)
            {
                if (i % 69 == 0) for (int v = 0; v < 3; v++) m.SetVoice(v, (ushort)rnd.Next(65536), rnd.Next(4) == 0 ? rnd.Next(16) : 15, square); if (i % 5000 == 0) m.StartSample(smp, false);
                var b = m.NextByte(); for (int k = 0; k < 8; k++) { var d = dac + ((b >> k & 1) != 0 ? 2 : -2); if (d < 0 || d > 127) ignored++; else dac = d; lo = Math.Min(lo, dac); hi = Math.Max(hi, dac); }
                if (dac != m.Level) wrong++;
            }
            Console.WriteLine($"  {n} bytes at full volume : DAC from {lo} to {hi}, {ignored} steps ignored by the DAC, {wrong} times the CPU was wrong about the DAC");
        }
        // Tuning, NTSC and PAL.
        foreach (var pal in new[] { false, true })
        {
            string[] notes = { "A1", "D2", "A2", "E3", "A3", "C4", "A4", "E5", "A5" }; var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 3); p.PalMode = pal; var inst = PolyInst(p, "Sine", WavePresetType.Sine); var L = song.PatternLength; double worst = 0; var fl = 44100 / (pal ? 50.007 : 60.0988);
            for (int c = 0; c < 3; c++) for (int n = 0; n < notes.Length; n++) Put(song, ChannelType.PolyDpcm1 + c, c, n * (L / 9), notes[n], inst, L / 9 - 2); song.InvalidateCumulativePatternCache(); var w = Render(song); var line = "";
            for (int c = 0; c < 3; c++) for (int n = 0; n < notes.Length; n++) { var f = Freq(w, (int)((c * L + n * (L / 9) + 2) * fl), (int)(fl * (L / 9 - 5))); var target = 440.0 * Math.Pow(2, (Note.FromFriendlyName(notes[n]) - Note.FromFriendlyName("A4")) / 12.0); var cents = 1200 * Math.Log2(f / target); worst = Math.Max(worst, Math.Abs(cents)); if (c == 0) line += $"{notes[n]} {cents:+0.0;-0.0}c  "; }
            Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} {line} worst of the 3 voices {worst:0.0} cents");
        }
        // The sound that comes out of the emulated DPCM channel against our own DAC, moved by the bytes of the mixer.
        {
            var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 2); var a = PolyInst(p, "Saw", WavePresetType.Sawtooth); var b = PolyInst(p, "Tri", WavePresetType.Triangle); Put(song, ChannelType.PolyDpcm1, 0, 0, "A2", a, 150, 12); Put(song, ChannelType.PolyDpcm2, 0, 0, "E3", b, 150, 9); Put(song, ChannelType.PolyDpcm3, 0, 0, "C#4", b, 150, 15); song.InvalidateCumulativePatternCache(); var w = Render(song);
            var m = new PolyDpcmMixer(3); var tab = NesApu.GetNoteTableForChannelType(ChannelType.PolyDpcm1, false, 1); void V(int v, string n, int vol, Instrument i) => m.SetVoice(v, tab[Note.FromFriendlyName(n)], vol, i.FdsWaveformEnvelope.GetChunk(0)); V(0, "A2", 12, a); V(1, "E3", 9, b); V(2, "C#4", 15, b);
            static double Out(int d) => 159.79 / (22638.0 / d + 100); var N = 60000; var sim = new double[N]; double t = 0, acc = 0; int dac = 64, bit = 8, cur = 0; double hold = 0; double cps = 1789773.0 / 44100; for (int i = 0; i < N; i++) { acc = 0; var end = (i + 1) * cps; var pos = i * cps; while (t < end) { acc += Out(dac) * (t - pos); pos = t; if (bit == 8) { cur = m.NextByte(); bit = 0; } dac += (cur >> bit & 1) != 0 ? 2 : -2; bit++; t += 54; } acc += Out(dac) * (end - pos); sim[i] = acc / cps; hold += sim[i]; }
            double best = -1; int lag = 0; for (int d = 0; d < 3000; d++) { double sxy = 0, sx = 0, sy = 0, sxx = 0, syy = 0; int n = 12000, o = 20000; for (int i = 0; i < n; i++) { var x = w[o + i + d - 1500]; var y = sim[o + i]; sx += x; sy += y; sxy += x * y; sxx += (double)x * x; syy += y * y; } var r = (n * sxy - sx * sy) / Math.Sqrt((n * sxx - sx * sx) * (n * syy - sy * sy)); if (r > best) { best = r; lag = d - 1500; } }
            var harm = new[] { 110.0, 164.8, 220, 277.2, 330, 440, 554.4 }; Console.WriteLine($"  the DPCM channel against a DAC of our own : correlation {best:0.00000} (delay {lag} samples), tones {string.Join(" ", harm.Select(f => $"{f:0} Hz {Mag(w, 20000, 20000, f):0}"))}");
        }
        // No click at the start, silence, the level of a voice against a square, mute and separate channels.
        {
            var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 2); song.InvalidateCumulativePatternCache(); var w = Render(song); Console.WriteLine($"  empty song : peak {w.Max(v => Math.Abs((int)v))} of 32767, first 50 ms {w.Take(2205).Max(v => Math.Abs((int)v))}, last second {w.TakeLast(44100).Max(v => Math.Abs((int)v))}");
            if (Environment.GetEnvironmentVariable("DUMP") != null) { Console.WriteLine(string.Join(" ", w.Take(60))); Console.WriteLine(string.Join(" ", w.Where((v, i) => i % 100 == 0).Take(60))); }
            var inst = PolyInst(p, "Square", WavePresetType.Square50); var sq = p.CreateInstrument(ExpansionType.None, "Sq"); sq.Envelopes[EnvelopeType.DutyCycle].Length = 1; sq.Envelopes[EnvelopeType.DutyCycle].Values[0] = 2;
            var L = song.PatternLength; Put(song, ChannelType.PolyDpcm1, 0, 0, "A2", inst, 60, 15); Put(song, ChannelType.PolyDpcm2, 0, 70, "A2", inst, 60, 15); Put(song, ChannelType.Square1, 1, 0, "A1", sq, 60, 15); song.InvalidateCumulativePatternCache(); w = Render(song); var fl = 44100 / 60.0988; double At(short[] x, double fr) => Mag(x, (int)(fr * fl), 30000, 110);
            var i1 = song.GetChannelByType(ChannelType.PolyDpcm1).Index; var i2 = song.GetChannelByType(ChannelType.PolyDpcm2).Index; var o1 = Render(song, 1L << i1); var o2 = Render(song, 1L << i2); var none = Render(song, 1L << 2);
            Console.WriteLine($"  a voice against a square of the 2A03 : {20 * Math.Log10(At(w, 5) / At(w, L + 5)):+0.0;-0.0} dB. Only voice 1 : {At(o1, 5) / At(w, 5):0.000} and voice 2 in it {At(o1, 75) / At(w, 75):0.0000}. Only voice 2 : {At(o2, 75) / At(w, 75):0.000} and {At(o2, 5) / At(w, 5):0.0000}. All muted {none.Max(v => Math.Abs((int)v))}");
        }
        // The samples of the DPCM channel, with a loop, and the volumes.
        {
            var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 2); var kit = p.CreateInstrument(ExpansionType.None, "Kit"); var s = p.CreateDPCMSampleFromWavData("Tone", Sine(22050, 300, 0.5, 0.9), 22050); kit.MapDPCMSample(C4, s, 15); kit.MapDPCMSample(C4 + 1, p.CreateDPCMSampleFromWavData("Loop", Sine(22050, 300, 0.05, 0.9), 22050), 15, true); Put(song, ChannelType.Dpcm, 0, 0, "C4", kit, 100); Put(song, ChannelType.Dpcm, 1, 0, "C#4", kit, 100); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / 60.0988; var L = song.PatternLength; double R(double a, double b) { var q = w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).ToArray(); return Math.Sqrt(q.Average(v => (double)v * v)); }
            Console.WriteLine($"  sample of 0.5 s : {Freq(w, 2000, 16000):0.0} Hz, level {R(5, 25):0}, after it {R(35, 90):0}. Loop : {Freq(w, (int)((L + 5) * fl), 40000):0.0} Hz, level {R(L + 5, L + 95):0}, after the note {R(L + 105, L + 150):0}");
            var pv = NewProject(ExpansionType.PolyDpcmMask, out var sv, 1); var tri = PolyInst(pv, "Tri", WavePresetType.Triangle); for (int v = 0; v < 8; v++) Put(sv, ChannelType.PolyDpcm3, 0, v * 20, "A3", tri, 18, 1 + v * 2); sv.InvalidateCumulativePatternCache(); var wv = Render(sv); var top = Mag(wv, (int)(142 * fl), 10000, 220); Console.WriteLine($"  volumes 1 to 15 (want 0.07 0.20 0.33 0.47 0.60 0.73 0.87 1.00) : {string.Join(" ", Enumerable.Range(0, 8).Select(v => $"{Mag(wv, (int)((v * 20 + 2) * fl), 10000, 220) / top:0.00}"))}");
        }
        // Files, both formats, and other instruments turned into this one.
        {
            var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 2); var inst = PolyInst(p, "Two waves", WavePresetType.Triangle); inst.FdsWaveCount = 2; inst.FdsWavePreset = WavePresetType.Custom; for (int i = 0; i < 64; i++) inst.FdsWaveformEnvelope.Values[64 + i] = (sbyte)(i < 20 ? 31 : 3); inst.WaveformRepeatEnvelope.Values[0] = 6; inst.WaveformRepeatEnvelope.Values[1] = 4; inst.NotifyEnvelopeChanged(EnvelopeType.FdsWaveform, true); Put(song, ChannelType.PolyDpcm2, 0, 3, "G2", inst, 100, 13); var kit = p.CreateInstrument(ExpansionType.None, "Kit"); kit.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Tone", Sine(22050, 300, 0.2, 0.9), 22050), 15); Put(song, ChannelType.Dpcm, 0, 40, "C4", kit, 30); song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var w = Render(song);
            var f = Path.Combine(Out, "poly.fms"); new ProjectFile().Save(p, f); var ver = BitConverter.ToInt32(File.ReadAllBytes(f), 4); var q = new ProjectFile().Load(f); Console.WriteLine($"  saved as version {ver}, loaded again : same sound {Render(q.Songs[0]).SequenceEqual(w)}, {q.Songs[0].Channels.Length} channels, 2nd wave {q.Instruments.First(i => i.IsPolyDpcm).FdsWaveCount == 2}");
            var g = Path.Combine(Out, "poly.txt"); new FamistudioTextFile().Save(q, g, q.Songs.Select(s => s.Id).ToArray(), false); var r = new FamistudioTextFile().Load(g); var wr = Render(r.Songs[0]); var ri = r.Instruments.First(i => i.IsPolyDpcm); Console.WriteLine($"  text file : waves {ri.FdsWaveformEnvelope.Values.Take(128).SequenceEqual(inst.FdsWaveformEnvelope.Values.Take(128))}, repeat {ri.WaveformRepeatEnvelope.Values.Take(2).SequenceEqual(new sbyte[] { 6, 4 })}, notes {wr.Length == w.Length}");
            var c = NewProject(ExpansionType.PolyDpcmMask | ExpansionType.FdsMask | ExpansionType.N163Mask, out _); foreach (var e in new[] { ExpansionType.Fds, ExpansionType.N163 }) { var src = c.CreateInstrument(e, "Src" + e); if (e == ExpansionType.Fds) src.FdsWavePreset = WavePresetType.Sawtooth; else { src.N163WaveSize = 32; src.N163WavePreset = WavePresetType.Sawtooth; } var d = c.DuplicateConvertInstrument(src, ExpansionType.PolyDpcm); var back = c.DuplicateConvertInstrument(d, e); Console.WriteLine($"  {ExpansionType.InternalNames[e]} to this and back : {string.Join(",", d.FdsWaveformEnvelope.Values.Take(64).Where((v, i) => i % 9 == 0))} / {string.Join(",", (e == ExpansionType.Fds ? back.FdsWaveformEnvelope : back.N163WaveformEnvelope).Values.Take(64).Where((v, i) => i % 9 == 0))}"); } c.ValidateIntegrity();
        }
        // Playing from the middle, like the editor does.
        {
            var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 4); var inst = PolyInst(p, "Tri", WavePresetType.Triangle); for (int b = 0; b < 4; b++) Put(song, ChannelType.PolyDpcm1, b, 0, "A3", inst, 150, 15); song.InvalidateCumulativePatternCache(); var t = Asm.GetType("FamiStudio.RegisterPlayer"); var rp = (BasePlayer)Activator.CreateInstance(t, new object[] { false, false }); var a = new object[] { song, 0 }; t.GetMethods().First(x => x.Name == "GetRegisterValues" && x.GetParameters().Length == 2).Invoke(rp, a); var poly = NesApu.GetPolyDpcm(NesApu.APU_WAV_EXPORT); var m0 = poly.Mixer.GetPhase(0); Console.WriteLine($"  seeking through {a[1]} frames : voice 1 moves {m0 != 0}, volume {poly.Mixer.GetVolume(0)}, DAC {poly.Mixer.Level}");
        }
    }
}
