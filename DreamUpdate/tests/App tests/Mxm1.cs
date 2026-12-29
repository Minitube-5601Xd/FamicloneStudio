using System; using System.Collections.Generic; using System.IO; using System.Linq; using FamiStudio;

// MXM-1. The results come from the version of the chip that follows MesenMXM ("MXM-1 vs its emulator").
partial class Program
{
    static void Mxm1Test()
    {
        var dir = Path.Combine(Environment.GetEnvironmentVariable("FAMICLONE_ROOT"), "Tests and tools", "MXM-1 vs its emulator");
        Dictionary<string, string>[] Rows(string f) { var l = File.ReadAllLines(Path.Combine(dir, f)); var h = l[0].Split('\t'); return l.Skip(1).Where(x => x.Length > 0).Select(x => x.Split('\t').Zip(h).ToDictionary(z => z.Second, z => z.First)).ToArray(); }
        Mxm1Chip Chip(int v, int step, int ctrl, int enable, int master, int mask, int k, byte[] mem)
        {
            var c = new Mxm1Chip(); c.Kernel[k] = 127; foreach (var x in c.Voices) { x.Memory = mem; x.End = x.LoopLength = 4096; }
            var b = 0x4200 + v * 16; foreach (var (r, d) in new[] { (b, step & 255), (b + 1, step >> 8), (b + 2, ctrl), (0x42f0, mask), (0x42f1, mask), (0x42f2, 0), (0x42f3, 1), (0x42f4, 32), (0x42f5, 32), (0x42f6, 0), (0x42f7, 1), (0x42f8, 32), (0x42f9, 32), (0x42fe, master), (0x42ff, enable) }) c.Write(r, d); return c;
        }
        int bad = 0, n = 0;
        foreach (var g in Rows("mxm-tests.tsv").GroupBy(r => (r["test"], r["voice"])))
        {
            int I(string s) => int.Parse(g.First()[s]); var mem = Enumerable.Repeat((byte)(I("mask_dec") == 0 ? I("byte_signed") : 0), 4096).ToArray(); if (I("mask_dec") != 0) mem[1] = (byte)I("byte_signed");
            var c = Chip(I("voice"), I("step_dec"), I("control_dec"), I("enable_dec"), I("master_dec"), I("mask_dec"), I("kernel_index"), mem); var f = 0;
            foreach (var r in g)
            {
                while (f < int.Parse(r["frame"])) { c.Step(); f++; }
                var got = (c.Voices[I("voice")].Position, c.Output, (int)(sbyte)c.Echoes[0].Memory[0], (int)(sbyte)c.Echoes[1].Memory[0]); var want = (int.Parse(r["z_index"]), int.Parse(r["z_pre_apu_i16"]), int.Parse(r["z_A_slot0"]), int.Parse(r["z_B_slot0"])); n++;
                if (got != want) { bad++; if (bad < 12) Console.WriteLine($"  {g.Key} frame {f} : {got}, should be {want}"); }
            }
        }
        Console.WriteLine($"  {n} results of position, output and both echoes : {bad} different"); bad = 0; var m2 = Enumerable.Repeat((byte)32, 4096).ToArray();
        foreach (var r in Rows("mxm-kernel.tsv")) { var c = Chip(0, 0x1010, 191, 128, 112, 0, int.Parse(r["kernel_offset"]), m2); var z = 0; for (int i = 1; i <= 544; i++) { c.Step(); if (i > 32 && c.Output != 0) z++; } if (z != int.Parse(r["z_nonzero_frames"])) { bad++; if (bad < 5) Console.WriteLine($"  filter {r["kernel_offset"]} : {z}, should be {r["z_nonzero_frames"]}"); } }
        Console.WriteLine($"  1024 positions of the filter : {bad} different");

        // In the app.
        foreach (var pal in new[] { false, true })
        {
            var p = NewProject(ExpansionType.Mxm1Mask, out var song, 2); p.PalMode = pal; var s = p.CreateDPCMSampleFromWavData("Sine", Sine(22050, 440, 1.0, 0.95), 22050); s.Process(); var inst = p.CreateInstrument(ExpansionType.None, "K"); var map = inst.MapDPCMSample(C4, s, 15); var text = "";
            for (int v = 0; v < 8; v++) { for (int w = 0; w < 8; w++) foreach (var pt in song.GetChannelByType(ChannelType.Mxm1Pcm1 + w).PatternInstances) pt?.DeleteAllNotes(); Put(song, ChannelType.Mxm1Pcm1 + v, 0, 0, "C4", inst, 60); song.InvalidateCumulativePatternCache(); var x = Render(song); text += $" {Freq(x, 4000, 20000):0.0} Hz {Level(x, Freq(x, 4000, 20000), 4000, 16384):0}"; }
            Console.WriteLine($"  {(pal ? "PAL" : "NTSC")}, frequency and level of a sine in each voice :{text}");
        }
        {
            var p = NewProject(ExpansionType.Mxm1Mask, out var song, 4); var s = p.CreateDPCMSampleFromWavData("Sine", Sine(22050, 440, 0.25, 0.95), 22050); var inst = p.CreateInstrument(ExpansionType.None, "K"); inst.MapDPCMSample(C4, s, 15);
            var note = Put(song, ChannelType.Mxm1Pcm5, 0, 0, "C4", inst, 10); song.InvalidateCumulativePatternCache(); double Rms(short[] w, double a, double b) { var q = w.Skip((int)(a * 44100)).Take((int)((b - a) * 44100)).ToArray(); return Math.Sqrt(q.Average(y => (double)y * y)); }
            short[] Go(int echo, int time) { p.Mxm1Echo = echo; p.Mxm1EchoTime = time; return Render(song); }
            var full = Rms(Go(0, 2), 0.02, 0.1); for (int e = 0; e < 4; e++) { var w = Go(e, 2); Console.WriteLine($"  echo {e}, 186 ms : " + string.Join(" ", Enumerable.Range(0, 6).Select(i => $"{20 * Math.Log10(Math.Max(1e-5, Rms(w, 0.02 + i * 0.18576, 0.1 + i * 0.18576) / full)):0.0}")) + " dB"); }
            var d = Go(2, 0); var first = Array.FindIndex(d, 9000, y => Math.Abs((int)y) > 200); Console.WriteLine($"  echo of 46 ms : sound until {Array.FindLastIndex(d, y => Math.Abs((int)y) > 60) / 44100.0:0.000} s");
            p.Mxm1Echo = 0; note.Volume = 7; Console.WriteLine($"  volume 7 : {Rms(Render(song), 0.02, 0.1) / full:0.0000} ({Math.Round(63 * 7 / 15.0) / 63:0.0000})"); note.Volume = 15;
            var f2 = Path.Combine(Out, "mxm.fms"); p.Mxm1Echo = 3; p.Mxm1EchoTime = 1; new ProjectFile().Save(p, f2); var q2 = new ProjectFile().Load(f2); var ft = Path.Combine(Out, "mxm.txt"); new FamistudioTextFile().Save(p, ft, new[] { song.Id }, false); var r2 = new FamistudioTextFile().Load(ft);
            Console.WriteLine($"  file : version {BitConverter.ToInt32(File.ReadAllBytes(f2), 4)}, {q2.Songs[0].Channels.Length} channels, echo {q2.Mxm1Echo} {q2.Mxm1EchoTime}, text echo {r2.Mxm1Echo} {r2.Mxm1EchoTime}, same sound {Render(p.Songs[0]).SequenceEqual(Render(q2.Songs[0]))} {Render(p.Songs[0]).SequenceEqual(Render(r2.Songs[0]))}");
        }
        foreach (var (mask, type) in new[] { (ExpansionType.Mxm1Mask, ChannelType.Mxm1Pcm5), (ExpansionType.DripGameMask, ChannelType.DripGamePcm1) })
            foreach (var pitch in new[] { 15, 12 })
            {
                var p = NewProject(mask, out var song, 4); var s = p.CreateDPCMSampleFromWavData("Sine", Sine(22050, 440, 0.25, 0.95), 22050); var inst = p.CreateInstrument(ExpansionType.None, "K"); inst.MapDPCMSample(C4, s, pitch); Put(song, type, 0, 0, "C4", inst, 10); song.InvalidateCumulativePatternCache();
                var ft = Path.Combine(Out, "mxm2.txt"); new FamistudioTextFile().Save(p, ft, new[] { song.Id }, false); var r = new FamistudioTextFile().Load(ft); var a = Render(song); var b = Render(r.Songs[0]); Console.WriteLine($"  text file, {ExpansionType.GetStringForMask(mask)}, pitch {pitch} : {a.Zip(b).Count(z => z.First != z.Second)} of {a.Length} different, peak {a.Max()} {b.Max()}, sample {s.ProcessedData.Length} {r.Samples[0].ProcessedData.Length} bytes, wav {r.Samples[0].SourceDataIsWav}");
            }
        {
            var p = NewProject(ExpansionType.Mxm1Mask, out var song, 2); var s = p.CreateDPCMSampleFromWavData("Voice", speech.Take(speechRate).ToArray(), speechRate); var inst = p.CreateInstrument(ExpansionType.None, "K"); inst.MapDPCMSample(C4, s, 15); var t = "";
            for (int k = 1; k <= 8; k++) { Put(song, ChannelType.Mxm1Pcm1 + k - 1, 0, 0, "C4", inst, 60, 15); song.InvalidateCumulativePatternCache(); var w = Render(song); t += $" {k}: {w.Max(y => Math.Abs((int)y))}"; }
            Console.WriteLine($"  the same voice in 1 to 8 channels, peak :{t}"); var sw = System.Diagnostics.Stopwatch.StartNew(); var len = Render(song).Length; Console.WriteLine($"  8 voices : {len / 44100.0 / sw.Elapsed.TotalSeconds:0} times real time"); Wav("mxm1 voice.wav", Render(song, 1L << 5));
        }
        {
            // With almost all the other chips too, close to the 64 channels.
            var p = Everything(); p.SetExpansionAudioMask(ExpansionType.AllMask & ~ExpansionType.EPSMMask & ~ExpansionType.Ym2413Mask); p.Mxm1Echo = 2; p.Mxm1EchoTime = 1; var song = p.Songs[0]; var inst = p.Instruments.First(i => i.Name == "Samples");
            for (int v = 0; v < 8; v++) Put(song, ChannelType.Mxm1Pcm1 + v, 0, v * 4, "C4", inst, 40); song.InvalidateCumulativePatternCache(); var f = Path.Combine(Out, "mxmall.fms"); var t = Path.Combine(Out, "mxmall.txt");
            new ProjectFile().Save(p, f); var q = new ProjectFile().Load(f); SaveText(p, t); var r = LoadText(t); var a = Render(song);
            Console.WriteLine($"  with the others, {song.Channels.Length} channels : version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}, options {q.Mxm1Echo} {q.Mxm1EchoTime}, from text {r?.Mxm1Echo} {r?.Mxm1EchoTime}, same sound {a.SequenceEqual(Render(q.Songs[0]))} {r != null && a.SequenceEqual(Render(r.Songs[0]))}");
        }
    }
}
