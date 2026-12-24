using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.6.0 : the UM5100, the 1-bit chip of a bootleg of Moero!! Pro Yakyuu.
partial class Program
{
    // The chip alone, at one value per bit, with the filter of the board.
    static double[] SayUm5100(byte[] data, int rateCode)
    {
        double rate = Um5100Apu.RatesHz[rateCode], x = 1 / (rate * Um5100Apu.FilterSeconds), d = Math.Exp(-x), y1 = 0, y2 = 0, speed = Um5100Apu.GetStepSpeed(rate); var c = new Um5100Apu.Decoder(); var o = new double[data.Length * 8];
        for (int i = 0; i < o.Length; i++) { var v = c.Clock(data[i >> 3] >> (7 - (i & 7)) & 1, speed); var a = y1 - v; var b = y2 - v; y1 = v + a * d; y2 = v + b * d + a * x * d; o[i] = y2; }
        return o;
    }

    static void Um5100(string rom)
    {
        // 1) The 16 sounds of the cartridge. "UM5100 vs its voice ROM/reference.py" decodes them too, on its own, and compares both.
        var dir = Path.Combine(Out, "um5100"); Directory.CreateDirectory(dir);
        if (rom != null && File.Exists(rom))
        {
            var all = File.ReadAllBytes(rom); double peak = 0;
            for (int k = 0; k < 16; k++) { var v = SayUm5100(all.Skip(k * 2048).Take(2048).ToArray(), 1); peak = Math.Max(peak, v.Max(Math.Abs)); var r = new byte[v.Length * 8]; Buffer.BlockCopy(v, 0, r, 0, r.Length); File.WriteAllBytes(Path.Combine(dir, $"sound {k}.f64"), r); }
            Console.WriteLine($"  the 16 sounds of the cartridge : decoded, loudest point {peak:0.000} of 1");
        }

        // 2) The converter, with the voices of the exam, at both speeds. The chip is 3 bits late.
        foreach (var fast in new[] { 1, 0 })
        {
            var snr = new List<double>(); double sec = 0, time = 0; long bytes = 0;
            foreach (var f in VoiceFiles().Where((_, i) => i % 6 == 0))
            {
                var w = LoadVoice(f, out var r); var t = Stopwatch.StartNew(); var wave = fast == 1 ? w : w; var ratio = Um5100Apu.RatesHz[fast] / (float)r;
                var res = new short[(int)(w.Length * ratio)]; var src = (short[])w.Clone(); WaveUtils.LowPassFilter(ref src, Math.Min(0.45f, 0.45f * ratio), 0.05f, 127); WaveUtils.Resample(src, 0, src.Length, res);
                t.Restart(); var d = AdpcmEncoder.EncodeUm5100(res, Um5100Apu.RatesHz[fast], out var code); time += t.Elapsed.TotalSeconds; if (code != fast) Console.WriteLine("  WRONG SPEED"); sec += w.Length / (double)r; bytes += d.Length;
                var o = SayUm5100(d, fast); double s = 0, e = 0; for (int i = 3; i < res.Length; i++) { var x = res[i - 3] / 32768.0; s += x * x; e += (x - o[i]) * (x - o[i]); } snr.Add(10 * Math.Log10(s / e));
                if (snr.Count == 1) WaveFile.Save(o.Select(v => (short)Math.Clamp(v * 32767, -32767, 32767)).ToArray(), Path.Combine(dir, $"voice {fast}.wav"), Um5100Apu.RatesHz[fast], 1);
            }
            Console.WriteLine($"  {Um5100Apu.RatesHz[fast]} bits per second : {snr.Count} voices, SNR {snr.Average():0.0} dB ({snr.Min():0.0} to {snr.Max():0.0}), {bytes / sec:0} bytes per second, {time / sec:0.00} s of work per second of voice");
        }
        var quiet = AdpcmEncoder.EncodeUm5100(new short[4000], 20000, out _); Console.WriteLine($"  silence : loudest point {SayUm5100(quiet, 1).Max(Math.Abs):0.0000}. A sample that is too long : {AdpcmEncoder.EncodeUm5100(Sine(20276, 200, 15, 0.5), 20276, out _).Length} bytes");
        Console.WriteLine($"  speeds of the 16 notes of the DPCM : {string.Join("", Enumerable.Range(0, 16).Select(i => AdpcmEncoder.GetUm5100RateCode(DPCMSampleRate.Frequencies[0, i])))}");

        // 3) In a song : pitch, level, where it starts and stops, loops, mute, NTSC and PAL.
        foreach (var pal in new[] { false, true })
        {
            var p = NewProject(ExpansionType.Um5100Mask, out var song, 2); p.PalMode = pal; var inst = p.CreateInstrument(ExpansionType.None, "S"); var fr = pal ? 1 / 50.007 : 1 / 60.0988;
            inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", Sine(33144, 400, 1.5, 0.7), 33144), 15); Put(song, ChannelType.Um5100Sample, 0, 32, "C4", inst, 60); song.InvalidateCumulativePatternCache(); var w = Render(song); var ch = song.GetChannelByType(ChannelType.Um5100Sample);
            var first = Array.FindIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var last = Array.FindLastIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var a = (int)((32 * fr + 0.1) * 44100); var gain = 0.7 / (1 + Math.Pow(400 * 2 * Math.PI * Um5100Apu.FilterSeconds, 2));
            Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} : note from {32 * fr:0.000} to {92 * fr:0.000} s, sound from {first:0.000} to {last:0.000} s, {Freq(w, a, a + 30000):0.00} Hz (400{(pal ? ", the sample is made for the NTSC speed" : "")}), {ch.NameWithExpansion}, peak {w.Max(v => Math.Abs((int)v))}, muted {Render(song, ~(1L << ch.Index)).Max(v => Math.Abs((int)v))}");
            if (!pal) Wav("um5100_sine.wav", w);
        }
        {
            var p = NewProject(ExpansionType.Um5100Mask, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", Sine(33144, 400, 0.1, 0.7), 33144), 15, true); Put(song, ChannelType.Um5100Sample, 0, 0, "C4", inst, 120); song.InvalidateCumulativePatternCache(); var w = Render(song); Console.WriteLine($"  loop of 0.1 s : it still sounds after 1.5 s {w.Skip(66150).Take(8000).Max(v => Math.Abs((int)v)) > 2000}");
            var q = NewProject(ExpansionType.Um5100Mask, out song, 2); inst = q.CreateInstrument(ExpansionType.None, "V"); inst.MapDPCMSample(C4, q.CreateDPCMSampleFromWavData("V", speech, speechRate), 15); Put(song, ChannelType.Um5100Sample, 0, 0, "C4", inst, 200); song.InvalidateCumulativePatternCache(); Wav("um5100_speech.wav", Render(song));
            var regs = new NesApu.NesRegisterValues(); PlayFrames(song, 40, (f, pl) => { if (f != 30) return; regs.ReadRegisterValues(NesApu.APU_WAV_EXPORT); var v = RegisterViewer.CreateForExpansion(ExpansionType.Um5100, regs); Console.WriteLine($"  registers : {v.RegisterRows[0].Label} {v.RegisterRows[0].GetValue()}, " + string.Join(", ", v.InterpeterRows[0].Select(r => $"{r.Label} {r.GetValue()}"))); });
        }

        // 4) Files.
        {
            var p = Everything(); p.SetExpansionAudioMask(ExpansionType.AllMask & ~ExpansionType.EPSMMask); var song = p.Songs[0]; var inst = p.Instruments.First(i => i.Name == "Samples"); Put(song, ChannelType.Um5100Sample, 1, 0, "C4", inst, 100); song.InvalidateCumulativePatternCache();
            string O(string n) => Path.Combine(Out, n); int V(string f) => BitConverter.ToInt32(File.ReadAllBytes(f), 4); new ProjectFile().Save(p, O("all160.fms")); var q = new ProjectFile().Load(O("all160.fms")); SaveText(p, O("all160a.txt")); SaveText(q, O("all160b.txt")); var r = LoadText(O("all160a.txt")); SaveText(r, O("all160c.txt")); string X(string f) => File.ReadAllText(O(f));
            Console.WriteLine($"  all the chips : {song.Channels.Length} channels, version {V(O("all160.fms"))}, same text {X("all160a.txt") == X("all160b.txt")} {X("all160a.txt") == X("all160c.txt")}, same sound {Render(song).SequenceEqual(Render(q.Songs[0]))}, the text has the chip {X("all160a.txt").Contains("UM5100")}");
            var bad = 0; var seen = new List<string>(); for (int i = 0; i < ExpansionType.Count; i++) { var one = NewProject(i == 0 ? 0 : ExpansionType.GetMaskFromValue(i), out _, 1); new ProjectFile().Save(one, O("one160.fms")); seen.Add($"{ExpansionType.InternalNames[i]} {V(O("one160.fms"))}"); var l = new ProjectFile().Load(O("one160.fms")); if (l == null || l.ExpansionAudioMask != one.ExpansionAudioMask) bad++; } Console.WriteLine($"  each chip alone, saved and loaded : {bad} problems. {string.Join(", ", seen)}");
        }
    }

    // The sound of every demo, to compare 2 versions of the app.
    static void DemoHashes(string dir)
    {
        foreach (var f in Directory.GetFiles(dir ?? Demos, "*.fms", SearchOption.AllDirectories).OrderBy(f => f)) { var p = new ProjectFile().Load(f); if (p == null) { Console.WriteLine($"  {Path.GetFileName(f)} : can't be read"); continue; } Console.WriteLine($"  {Path.GetFileName(f)} : version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}, {Hash(System.Runtime.InteropServices.MemoryMarshal.AsBytes<short>(Render(p.Songs[0])).ToArray())}"); }
    }
}
