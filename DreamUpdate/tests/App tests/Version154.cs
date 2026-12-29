using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.5.4 : the speech chip of the Asder PC-95, the DRIPGAME, and the tables of expansions.
partial class Program
{
    static double[] SayAsder(ushort[] words) { var s = new AsderSynth(words); var o = new List<double>(); while (!s.Done && o.Count < 4000000) o.Add(s.NextSample()); return o.ToArray(); }

    // Plays the words of the real capture. "Asder PC-95 speech chip/decode_apple.py" writes them, and compares the result with the real chip.
    static void AsderApple(string dir)
    {
        dir ??= Path.Combine(Out, "asder"); var file = Path.Combine(dir, "apple words.bin");
        if (!File.Exists(file)) { Console.WriteLine("  run decode_apple.py first, it needs the capture of krzysiobal"); return; }
        var b = File.ReadAllBytes(file); var words = new ushort[b.Length / 2]; Buffer.BlockCopy(b, 0, words, 0, b.Length);
        void Save(string n, double[] v) { var r = new byte[v.Length * 8]; Buffer.BlockCopy(v, 0, r, 0, r.Length); File.WriteAllBytes(Path.Combine(dir, n), r); }
        Save("apple app.bin", SayAsder(words)); var s = new AsderSynth(words); var p = new List<double>(); while (!s.Done) p.Add(s.Clock()); Save("apple app pwm.bin", p.ToArray());
        // The words, read and written again.
        var again = new ushort[words.Length]; var lag = 0; for (int i = 0; i + 15 <= words.Length; i += 15) { var f = AsderSynth.ReadFrame(words, i, lag); lag = f.Subframes[3].Lag; AsderSynth.WriteFrame(f, again, i); }
        Console.WriteLine($"  {words.Length} words, {words.Length / 15} frames, read and written again : {words.Zip(again).Count(z => z.First != z.Second)} different");
    }

    // The voices of the exam (see "M50805 voice test"), every "of" files starting at "part".
    static void AsderVoices(int part, int of)
    {
        var dir = Path.Combine(Out, "asder digits"); Directory.CreateDirectory(dir); double sec = 0, time = 0; long bytes = 0; var snr = new List<double>(); var over = 0; var n = 0;
        foreach (var f in VoiceFiles().Where((_, i) => i % of == part))
        {
            var w = LoadVoice(f, out var r); var t = Stopwatch.StartNew(); var d = AsderEncoder.Encode(w, r); time += t.Elapsed.TotalSeconds; var o = SayAsder(d); var x = AsderEncoder.PrepareInput(w, r); n++;
            bytes += AsderSynth.GetRomSize(d); sec += w.Length / (double)r; over += o.Count(v => Math.Abs(v) > AsderSynth.MaxOutput);
            double s = 0, e = 0; for (int i = 0; i < x.Length; i++) { s += x[i] * x[i]; e += (x[i] - o[i]) * (x[i] - o[i]); } snr.Add(10 * Math.Log10(s / e));
            WaveFile.Save(o.Select(v => (short)Math.Clamp(v * 40, -32767, 32767)).ToArray(), Path.Combine(dir, Path.GetFileName(f)), 7011, 1);
        }
        Console.WriteLine($"  {n} voices, {bytes / sec:0} bytes per second, SNR {snr.Average():0.0} dB ({snr.Min():0.0} to {snr.Max():0.0}), {over} samples over the limit, {time / sec:0.0} s of work per second of voice");
    }

    // The DRIPGAME, against the document of its designer.
    static void DripGame()
    {
        // 1) Rate and volume. A sample with 8 values, 4 low and 4 high : its frequency is 1/8 of the rate. The volume v has to be (v + 1) / 16.
        double Lvl(int period, int vol, bool pal, out double hz, int voices = 1)
        {
            var a = new DripGameApu(pal, 48000, 16, -5, 14000); var wave = new byte[] { 0x40, 0x40, 0x40, 0x40, 0xc0, 0xc0, 0xc0, 0xc0 }; var clk = pal ? NesApu.FreqPal : (double)NesApu.FreqNtsc; for (int v = 0; v < voices; v++) { a.SetVoiceVolume(0, v, vol); a.Start(100, v, wave, period, true); }
            var o = new List<short>(); var buf = new short[2000]; double pos = 0; const int Fr = 29781; for (int k = 0; k < 90; k++) { pos += Fr * 48000 / clk; var n = (int)pos; pos -= n; a.EndFrame(Fr, n, false); Array.Clear(buf); unsafe { fixed (short* p = buf) a.MixInto(p, n, false); } o.AddRange(buf.Take(n)); }
            var s = o.ToArray(); hz = Freq(s, 8000, 48000, 48000) * 8; return Level(s, hz / 8 * 44100 / 48000, 8000, 48000);
        }
        var bad = 0; foreach (var pal in new[] { false, true }) foreach (var per in new[] { 117, 200, 428, 1000 }) { Lvl(per, 15, pal, out var hz); var want = (pal ? NesApu.FreqPal : NesApu.FreqNtsc) / (double)per; if (Math.Abs(hz / want - 1) > 1e-3) { bad++; Console.WriteLine($"    period {per} pal {pal} : {hz:0.0} Hz, should be {want:0.0}"); } }
        var full = Lvl(428, 15, false, out _); var worst = Enumerable.Range(0, 16).Max(v => Math.Abs(Lvl(428, v, false, out _) / full - (v + 1) / 16.0)); var want0 = 0.548 * 65535 / 2 * 0.5 * 4 / Math.PI;
        Console.WriteLine($"  DRIPGAME : wrong rates {bad} of 8, volumes against (v + 1) / 16 : biggest error {worst:0.0000}, full level {20 * Math.Log10(full / want0):+0.00;-0.00} dB from the calculation, 2 channels {20 * Math.Log10(Lvl(428, 15, false, out _, 2) / full):0.00} dB");

        // 2) Samples : the bytes are the wave, the middle is $80.
        var enc = AdpcmEncoder.EncodePcm8(Sine(8000, 200, 0.5, 0.9), 8000, 8000); var back = enc.Take(4000).Select((b, i) => (b - 128) * 256.0 - Math.Sin(2 * Math.PI * 200 * i / 8000) * 0.9 * 32767).ToArray(); Console.WriteLine($"  8-bit PCM : from {enc.Min()} to {enc.Max()}, biggest error {back.Skip(20).Take(3900).Max(Math.Abs) / 256:0.00} steps, silence gives {string.Join(",", AdpcmEncoder.EncodePcm8(new short[4000], 8000, 5000).Distinct())}");

        // 3) In a song : starts, stops, loops, volume track, volume envelope, both options.
        var p1 = NewProject(ExpansionType.DripGameMask, out var song, 2); var inst = p1.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, p1.CreateDPCMSampleFromWavData("S", Sine(33144, 400, 1.5, 0.9), 33144), 15); var fr = 1 / 60.0988;
        Put(song, ChannelType.DripGamePcm1, 0, 32, "C4", inst, 60, 15); song.InvalidateCumulativePatternCache(); short[] Go() { song.InvalidateCumulativePatternCache(); return Render(song); } var w = Go(); var first = Array.FindIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var last = Array.FindLastIndex(w, v => Math.Abs((int)v) > 200) / 44100.0;
        Console.WriteLine($"  song : note from {32 * fr:0.000} to {92 * fr:0.000} s, sound from {first:0.000} to {last:0.000} s, {song.GetChannelByType(ChannelType.DripGamePcm1).NameWithExpansion}, muted {Render(song, ~(1L << song.GetChannelByType(ChannelType.DripGamePcm1).Index)).Max(v => Math.Abs((int)v))}");
        var l15 = Level(w, 400, 26000, 30000); var note = song.GetChannelByType(ChannelType.DripGamePcm1).PatternInstances[0].Notes[32]; note.Volume = 7; var l7 = Level(Go(), 400, 26000, 30000); note.Volume = 15; var env = inst.Envelopes[EnvelopeType.Volume]; env.Length = 1; env.Values[0] = 3; var l3 = Level(Go(), 400, 26000, 30000); env.Values[0] = 15;
        p1.DripGameRate = DripGameApu.RateAnyPeriod; var w2 = Go(); Console.WriteLine($"  volume track 7 : {l7 / l15:0.0000} (0.5000), volume envelope 3 : {l3 / l15:0.0000} (0.2500), pitch {Freq(w, 26000, 30000):0.00} and {Freq(w2, 26000, 30000):0.00} Hz (400), the option changes the sound {!w.SequenceEqual(w2)}");
        Console.WriteLine($"  periods at pitch 15 : {DripGameApu.GetPeriod(15, false, 0)} and {DripGameApu.GetPeriod(15, false, 1)}, longest {Enumerable.Range(0, 16).Max(i => DripGameApu.GetPeriod(i, false, 0))} of {DripGameApu.MaxPeriod}, samples per frame {29780.5 / DripGameApu.GetPeriod(15, false, 0):0.0}");
    }

    // The tables that replace the long lists of "if" : against the app of the version 1.5.3, if it's there.
    static void Tables154(string old)
    {
        var rnd = new Random(154); var bad = 0; var n = 0;
        for (int k = 0; k < 20000; k++)
        {
            var mask = rnd.Next(ExpansionType.AllMask + 1) & rnd.Next(ExpansionType.AllMask + 1); var n163 = rnd.Next(1, 9); var list = Channel.GetChannelsForExpansionMask(mask, n163); n++;
            if (list.Length != Channel.GetChannelCountForExpansionMask(mask, n163) || list.Where((t, i) => Channel.ChannelTypeToIndex(t, mask, n163) != i).Any() || list.Distinct().Count() != list.Length) bad++;
        }
        Console.WriteLine($"  {n} mixes of chips : {bad} with a channel in the wrong place"); if (old == null || !File.Exists(old)) { Console.WriteLine("  (no older app to compare with)"); return; }
        var ctx = new System.Runtime.Loader.AssemblyLoadContext("old"); ctx.Resolving += (c, a) => { var f = Path.Combine(Path.GetDirectoryName(old), a.Name + ".dll"); return File.Exists(f) ? c.LoadFromAssemblyPath(f) : null; }; var asm = ctx.LoadFromAssemblyPath(Path.GetFullPath(old)); var ch = asm.GetType("FamiStudio.Channel"); var all = (int)asm.GetType("FamiStudio.ExpansionType").GetField("AllMask").GetValue(null);
        var ver = asm.GetType("FamiStudio.AboutDialog").GetField("ProductVersion").GetValue(null); var gc = ch.GetMethod("GetChannelsForExpansionMask"); var gi = ch.GetMethod("ChannelTypeToIndex"); var cnt = ch.GetMethod("GetChannelCountForExpansionMask"); bad = 0; n = 0;
        try { for (int k = 0; k < 20000; k++) { var mask = k < 18 ? 1 << k : rnd.Next(all + 1) & (k % 2 == 0 ? -1 : rnd.Next(all + 1)); var n163 = rnd.Next(1, 9); var a = (int[])gc.Invoke(null, new object[] { mask, n163 }); var b = Channel.GetChannelsForExpansionMask(mask, n163); n++; if (!a.SequenceEqual(b) || (int)cnt.Invoke(null, new object[] { mask, n163 }) != b.Length || b.Where((t, i) => (int)gi.Invoke(null, new object[] { t, mask, n163 }) != i).Any()) bad++; } Console.WriteLine($"  against version {ver} : {n} mixes, {bad} different"); }
        catch (Exception e) { Console.WriteLine($"  the older app can't run here : {(e.InnerException ?? e).GetBaseException().Message}"); }
    }

    static void Chips154(string old)
    {
        Tables154(old);
        DripGame();
        // The Asder in a song : where it starts and stops. The chip needs 43.2 ms.
        {
            var p = NewProject(ExpansionType.AsderMask, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", speech, speechRate), 15); Put(song, ChannelType.AsderSpeech, 0, 32, "C4", inst, 60); song.InvalidateCumulativePatternCache();
            var w = Render(song); var first = Array.FindIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var last = Array.FindLastIndex(w, v => Math.Abs((int)v) > 200) / 44100.0; var fr = 1 / 60.0988; Wav("asder.wav", w);
            Console.WriteLine($"  Asder : note from {32 * fr:0.000} to {92 * fr:0.000} s, sound from {first:0.000} to {last:0.000} s, peak {w.Max(v => Math.Abs((int)v))}, {song.GetChannelByType(ChannelType.AsderSpeech).NameWithExpansion}, muted {Render(song, ~(1L << song.GetChannelByType(ChannelType.AsderSpeech).Index)).Max(v => Math.Abs((int)v))}");
        }
        // Files : versions, options, text, and all the chips at once.
        {
            var p = Everything(); p.SetExpansionAudioMask(ExpansionType.AllMask & ~ExpansionType.EPSMMask & ~ExpansionType.Mxm1Mask); p.DripGameRate = 1; var song = p.Songs[0]; var inst = p.Instruments.First(i => i.Name == "Samples"); foreach (var t in new[] { ChannelType.AsderSpeech, ChannelType.DripGamePcm1, ChannelType.DripGamePcm2 }) Put(song, t, 1, 0, "C4", inst, 100); song.InvalidateCumulativePatternCache();
            string O(string n) => Path.Combine(Out, n); new ProjectFile().Save(p, O("all154.fms")); var q = new ProjectFile().Load(O("all154.fms")); SaveText(p, O("all154a.txt")); SaveText(q, O("all154b.txt")); var r = LoadText(O("all154a.txt")); SaveText(r, O("all154c.txt")); int V(string f) => BitConverter.ToInt32(File.ReadAllBytes(f), 4); string X(string f) => File.ReadAllText(O(f));
            Console.WriteLine($"  all the chips : {song.Channels.Length} channels, version {V(O("all154.fms"))}, option {q.DripGameRate}, from text {r.DripGameRate}, same text {X("all154a.txt") == X("all154b.txt")} {X("all154a.txt") == X("all154c.txt")}, same sound {Render(song).SequenceEqual(Render(q.Songs[0]))}");
            // The command line only exported the first 24 channels (also in the original FamiStudio).
            { var cli = Asm.GetType("FamiStudio.CommandLineInterface"); foreach (var m in new[] { "", "-wav-export-channels:" + (1L << (song.Channels.Length - 1)).ToString("x") }) { var c = Activator.CreateInstance(cli, new object[] { new[] { O("all154.fms"), "wav-export", O("all154.wav"), m }.Where(x => x != "").ToArray() }); cli.GetMethod("Run").Invoke(c, null); Console.WriteLine($"  command line {m} : same as the app {WaveFile.Load(O("all154.wav"), out _).SequenceEqual(Render(q.Songs[0], m == "" ? -1L : 1L << (song.Channels.Length - 1)))}"); } }
            var bad = 0; var seen = new List<string>(); for (int i = 0; i < ExpansionType.Count; i++) { var one = NewProject(i == 0 ? 0 : ExpansionType.GetMaskFromValue(i), out _, 1); new ProjectFile().Save(one, O("one154.fms")); seen.Add($"{ExpansionType.InternalNames[i]} {V(O("one154.fms"))}"); var l = new ProjectFile().Load(O("one154.fms")); if (l == null || l.ExpansionAudioMask != one.ExpansionAudioMask) bad++; } Console.WriteLine($"  each chip alone, saved and loaded : {bad} problems. {string.Join(", ", seen)}");
        }
        // The registers while a song plays, of every chip.
        {
            var p = NewProject(ExpansionType.AsderMask | ExpansionType.DripGameMask, out var song, 2); var inst = p.CreateInstrument(ExpansionType.None, "Voices"); inst.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Voice", speech, speechRate), 15); foreach (var t in new[] { ChannelType.AsderSpeech, ChannelType.DripGamePcm2 }) Put(song, t, 0, 0, "C4", inst, 150, 9); song.InvalidateCumulativePatternCache();
            var regs = new NesApu.NesRegisterValues(); PlayFrames(song, 60, (f, pl) => { if (f != 24 && f != 59) return; regs.ReadRegisterValues(NesApu.APU_WAV_EXPORT); foreach (var v in new[] { RegisterViewer.CreateForExpansion(ExpansionType.Asder, regs), RegisterViewer.CreateForExpansion(ExpansionType.DripGame, regs) }) Console.WriteLine($"  frame {f} : " + string.Join(", ", v.InterpeterRows.Last().Select(r => $"{r.Label} {r.GetValue()}"))); });
        }
        foreach (var f in Directory.GetFiles(Demos, "*.fms", SearchOption.AllDirectories).OrderBy(f => f)) { var p = new ProjectFile().Load(f); Console.WriteLine($"  {Path.GetFileName(f)} : version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}, {Hash(System.Runtime.InteropServices.MemoryMarshal.AsBytes<short>(Render(p.Songs[0])).ToArray())}"); }
    }

    // How much of one processor core each chip needs : a project with only that chip and 20 seconds of notes, against the 2A03 alone.
    static void Speed()
    {
        double Cost(int mask, out double load)
        {
            var p = NewProject(mask, out var song, 8); song.SetDefaultPatternLength(150); var smp = p.CreateInstrument(ExpansionType.None, "S"); smp.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("S", speech.Take(speechRate * 2).ToArray(), speechRate), 15); var inst = new Dictionary<int, Instrument>();
            foreach (var c in song.Channels) { if (mask != 0 && c.Expansion != ExpansionType.GetValueFromMask(mask)) continue; var e = c.Expansion; if (!c.IsSampleChannel && !inst.ContainsKey(e)) inst[e] = p.CreateInstrument(ExpansionType.NeedsExpansionInstrument(e) ? e : ExpansionType.None, "I" + e); for (int k = 0; k < 8; k++) Put(song, c.Type, k, 0, "C4", c.IsSampleChannel ? smp : inst[e], 150); }
            song.InvalidateCumulativePatternCache(); var w = Render(song); var best = 1e9; var first = 0.0; for (int k = 0; k < 4; k++) { var s = Stopwatch.StartNew(); Render(song); if (k == 0) first = s.Elapsed.TotalMilliseconds; best = Math.Min(best, s.Elapsed.TotalMilliseconds); } load = best / (w.Length / 44100.0) / 10; return best;
        }
        Cost(0, out var none); Console.WriteLine($"  2A03 alone : {none:0.00}% of a core"); for (int i = 1; i < ExpansionType.Count; i++) { Cost(ExpansionType.GetMaskFromValue(ExpansionType.DisplayOrder[i]), out var l); Console.Write($"  {ExpansionType.InternalNames[ExpansionType.DisplayOrder[i]]} +{l - none:0.00}%"); } Console.WriteLine();
    }

    // Voice from text : every voice of Windows, and how long each chip takes to convert 8 seconds.
    static void VoiceFromText()
    {
        var names = TextToSpeech.GetVoiceNames();
        for (int i = 0; i < names.Length; i++)
        {
            var text = names[i].Contains("Spanish") ? "Hola, soy <la voz> de FamiStudio & amigos." : "Hello, I am <the voice> of FamiStudio & friends.";
            var w = TextToSpeech.Speak(text, i, 0, 0); var slow = TextToSpeech.Speak(text, i, -5, -10); var empty = TextToSpeech.Speak("...", i, 0, 0);
            Console.WriteLine($"  {names[i]} : {w.Length / 22050.0:0.00} s, slow {slow.Length / 22050.0:0.00} s, peak {w.Max(x => Math.Abs((int)x))}, only periods : {(empty == null ? "nothing" : empty.Length + " samples")}");
            Wav($"voice{i}.wav", w, 22050);
        }
        var longText = string.Join(" ", Enumerable.Repeat("This is a very long text to find out how much time each chip needs.", 6));
        var wave = TextToSpeech.Speak(longText, Math.Max(0, Array.FindIndex(names, n => n.Contains("English"))), 0, 0); Array.Resize(ref wave, 22050 * DPCMSample.MaxWavSeconds);
        var project = new Project(); var t = System.Diagnostics.Stopwatch.StartNew(); var s = project.CreateDPCMSampleFromWavData("Long", wave, 22050); Console.WriteLine($"  processing {wave.Length / 22050.0:0.0} s : {t.ElapsedMilliseconds} ms, DPCM {s.ProcessedData.Length} bytes");
        void Time(string n, Func<int> f) { t.Restart(); var size = f(); Console.WriteLine($"  {n,-12} {t.ElapsedMilliseconds,6} ms, {size} bytes"); }
        Time("uPD7756",   () => s.GetUpd7756Rom(15, false)?.Length ?? -1); Time("MSM6585", () => s.GetMsm6585Data(15, false, out _)?.Length ?? -1); Time("VT369", () => s.GetVt369Data(15, false, 0, false)?.Length ?? -1);
        Time("VT32",      () => s.GetVt32Data(15, false, 0, 0, false)?.Length ?? -1); Time("3-bit", () => s.GetAdpcm3BitData(15, false, 0)?.Length ?? -1); Time("WR550400", () => s.GetWr550400Rom(15, false, 0)?.Length ?? -1);
        Time("M50805",    () => s.GetM50805Data(15, false)?.Length ?? -1); Time("TMS5220", () => s.GetTms5220Data(15, false)?.Length ?? -1); Time("Asder", () => (s.GetAsderData(15, false)?.Length ?? -1) * 2);
        Time("DRIPGAME",  () => s.GetDripGameData(15, false, 0)?.Length ?? -1); Time("4-bit DAC", () => s.GetCf4DacData(15, false, 0)?.Length ?? -1);
    }
}
