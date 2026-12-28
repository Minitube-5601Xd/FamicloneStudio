using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using FamiStudio;

// The things people asked for in FamiStudio, done in FamicloneStudio 1.6.0.
partial class Program
{
    static Project LoadDemo(string file) => new ProjectFile().Load(file);
    static string[] DemoFiles() => Directory.GetFiles(Demos, "*.fms", SearchOption.AllDirectories).Where(f => !f.Contains("Tapeworms")).OrderBy(f => f).ToArray();

    static short[] PlayPreview(Song song, int[] pan, int frames, bool stereoPreview = true, int start = 0, bool accurate = false, long mask = -1, Action<SongPlayer, int> each = null)
    {
        var p = song.Project; var st = new FakeStream(); var pl = new SongPlayer(st, p.PalMode, 44100, p.OutputsStereoAudio, 0, stereoPreview) { AccurateSeek = accurate, Loop = LoopMode.Song, ChannelMask = mask };
        pl.SetPanning(pan); pl.PlayPosition = start; pl.Start(song); while (pl.IsSeeking) { pl.StartIfSeekComplete(); Thread.Sleep(1); }
        var o = new List<short>(); for (int f = 0; f < frames; f++) { each?.Invoke(pl, f); var s = st.Fill(out var done); if (done) break; o.AddRange(s); } pl.Stop(); pl.Shutdown(); return o.ToArray();
    }

    static short[] ExportStereo(Song song, int[] pan, int seconds, long mask = -1)
    {
        short[] o = null; Action<short[], int, string> cb = (s, c, f) => { if (c != 2) throw new Exception("not stereo"); o = s; }; Asm.GetType("FamiStudio.AudioExportUtils").GetMethod("Save").Invoke(null, new object[] { song, "x.wav", 44100, -1, seconds, mask & ((1L << song.Channels.Length) - 1), false, false, true, pan.Select(v => v / 100f).ToArray(), 0, false, false, cb }); return o;
    }

    static string Diff(short[] a, short[] b)
    {
        int n = Math.Min(a.Length, b.Length), max = 0; double e = 0, s = 0; for (int i = 0; i < n; i++) { var d = a[i] - b[i]; max = Math.Max(max, Math.Abs(d)); e += (double)d * d; s += (double)b[i] * b[i]; }
        return $"{n / 2} samples, max difference {max}, {(e == 0 ? "identical" : $"{10 * Math.Log10(s / e):0.0} dB below")}";
    }

    static void StereoTest(string part)
    {
        var rnd = new Random(160);
        foreach (var f in DemoFiles().Where((x, i) => i % 3 == int.Parse(part) && x.Contains(Environment.GetEnvironmentVariable("ONLY") ?? "")))
        {
            var p = LoadDemo(f); var song = p.Songs[0]; var n = song.Channels.Length; var name = Path.GetFileNameWithoutExtension(f); var center = Enumerable.Repeat(50, n).ToArray();
            var four = Enumerable.Range(0, n).Select(_ => new[] { 0, 30, 50, 100 }[rnd.Next(4)]).ToArray(); var many = Enumerable.Range(0, n).Select(_ => rnd.Next(101)).ToArray();
            var exp = ExportStereo(song, four, 8); var pre = PlayPreview(song, four, 480); Console.WriteLine($"  {name} ({n} channels)"); Console.WriteLine($"    4 positions, app against export : {Diff(pre, exp)}");
            // Everything in the center: the same as without the option, in both ears.
            var mono = PlayPreview(song, center, 300, false); var c = PlayPreview(song, center, 300); if (!p.OutputsStereoAudio) mono = mono.SelectMany(v => new[] { v, v }).ToArray(); Console.WriteLine($"    center against the option off : {Diff(c, mono)}");
            // Muted channels, and changes in the middle of the song.
            var mask = 0L; for (int i = 0; i < n; i++) if (rnd.Next(2) == 0) mask |= 1L << i; if (mask == 0) mask = 1; Console.WriteLine($"    some channels muted : {Diff(PlayPreview(song, four, 300, mask: mask), ExportStereo(song, four, 5, mask))}");
            Console.WriteLine($"    more than 8 positions : {many.Distinct().Count()} different, peak {PlayPreview(song, many, 120).Max(v => Math.Abs((int)v))}");
            var half = song.GetPatternStartAbsoluteNoteIndex(song.Length / 2); foreach (var acc in new[] { false, true }) { var a = PlayPreview(song, four, 120, start: half, accurate: acc); Console.WriteLine($"    from the middle{(acc ? ", accurate" : "")} : {a.Length / 2} samples, peak {a.Max(v => Math.Abs((int)v))}"); }
        }
    }

    // The exports of 1 channel don't emulate the chips that aren't heard. It must sound the same as with all of them.
    class FullPlayer : BasePlayer
    {
        public readonly List<short> Got = new(); public FullPlayer(Project p, long mask) : base(NesApu.APU_WAV_EXPORT, p.PalMode, p.OutputsStereoAudio, 44100) { channelMask = mask; tndMode = NesApu.TND_MODE_SEPARATE; }
        protected override short[] EndFrame() { Got.AddRange(base.EndFrame()); return null; }
    }

    static void OneChip(string part)
    {
        foreach (var f in DemoFiles().Where((x, i) => i % 4 == int.Parse(part)))
        {
            var p = LoadDemo(f); var song = p.Songs[0]; int n = song.Channels.Length, bad = 0; double t1 = 0, t2 = 0; var worst = 0;
            for (int c = 0; c < n; c++)
            {
                var sw = Stopwatch.StartNew(); var full = new FullPlayer(p, 1L << c); full.BeginPlaySong(song); for (int k = 0; k < 480; k++) full.PlaySongFrame(); t1 += sw.Elapsed.TotalSeconds; sw.Restart();
                var w = Asm.GetType("FamiStudio.WavPlayer"); var o = (short[])w.GetMethod("GetSongSamples").Invoke(Activator.CreateInstance(w, new object[] { 44100, p.PalMode, p.OutputsStereoAudio, -1, 1L << c, 0, NesApu.TND_MODE_SEPARATE }), new object[] { song, 7, false, false }); t2 += sw.Elapsed.TotalSeconds;
                var d = o.Zip(full.Got, (a, b) => Math.Abs(a - b)).Max(); worst = Math.Max(worst, d); if (d > 0) bad++;
            }
            Console.WriteLine($"  {Path.GetFileNameWithoutExtension(f)} : {n} channels alone, {bad} different (max {worst})"); Console.Error.WriteLine($"{t1:0.00} s with all the chips, {t2:0.00} s now ms)");
        }
    }

    // Time that each frame takes, with and without the panning.
    static void StereoSpeed()
    {
        foreach (var f in DemoFiles())
        {
            var p = LoadDemo(f); var song = p.Songs[0]; var n = song.Channels.Length; var line = $"  {Path.GetFileNameWithoutExtension(f),-46} {n,2} channels, ms per frame (there are 16.6) :"; PlayPreview(song, Enumerable.Repeat(50, n).ToArray(), 60);
            foreach (var k in new[] { 0, 1, 3, 8 }) { var pan = Enumerable.Range(0, n).Select(i => k == 0 ? 50 : (i % k) * 100 / k).ToArray(); var sw = new Stopwatch(); PlayPreview(song, pan, 600, k > 0, each: (pl, i) => { if (i == 0) sw.Start(); }); line += $" {(k == 0 ? "off" : k + " pos.")} {sw.Elapsed.TotalMilliseconds / 600:0.00}"; }
            Console.WriteLine(line);
        }
    }

    // Many songs to files at once, from the command line too.
    static void ManySongs()
    {
        var dir = Path.Combine(Out, "songs"); if (Directory.Exists(dir)) foreach (var x in Directory.GetFiles(dir)) File.Delete(x); Directory.CreateDirectory(dir);
        var p = NewProject(ExpansionType.Vrc6Mask, out var s0, 1); s0.Name = "Title"; var names = new[] { "Boss?", "Boss*", "a/b: c", "title " }; var inst = p.CreateInstrument(ExpansionType.None, "I"); var notes = new[] { "C3", "E3", "G3", "B3", "D4" };
        foreach (var nm in names) { var s = p.CreateSong(nm); s.SetLength(1); }
        for (int i = 0; i < p.Songs.Count; i++) { var s = p.Songs[i]; var pat = s.Channels[0].CreatePattern(); s.Channels[0].PatternInstances[0] = pat; var nt = pat.GetOrCreateNoteAt(0); nt.Value = (byte)Note.FromFriendlyName(notes[i]); nt.Instrument = inst; nt.Duration = 60; p.AudioExportConfig.SetPanning(s, Enumerable.Repeat(i * 25, s.Channels.Length).ToArray()); }
        p.ValidateIntegrity(); var fms = Path.Combine(dir, "five.fms"); new ProjectFile().Save(p, fms);
        void Cmd(string t, params string[] a) { foreach (var x in Directory.GetFiles(dir, "*.wav").Concat(Directory.GetFiles(dir, "*.ogg"))) File.Delete(x); var so = Console.Out; Console.SetOut(new StringWriter()); try { var t0 = Asm.GetType("FamiStudio.CommandLineInterface"); t0.GetMethod("Run").Invoke(Activator.CreateInstance(t0, new object[] { new[] { fms }.Concat(a).ToArray() }), null); } finally { Console.SetOut(so); } Localization.Localize(typeof(ChannelType)); Console.WriteLine($"  {t} : " + string.Join(", ", Directory.GetFiles(dir).Where(x => !x.EndsWith(".fms")).OrderBy(x => x, StringComparer.Ordinal).Select(x => { if (x.EndsWith("ogg")) return Path.GetFileName(x); var w = WaveFile.Load(x, out var r); var bytes = File.ReadAllBytes(x); var ch = bytes[22]; if (ch == 2) { var q = bytes.Skip(44).ToArray(); double l = 0, ri = 0; for (int i = 0; i + 3 < q.Length; i += 4) { l += Math.Abs((int)BitConverter.ToInt16(q, i)); ri += Math.Abs((int)BitConverter.ToInt16(q, i + 2)); } return $"{Path.GetFileName(x)} (stereo, right / left {ri / Math.Max(1, l):0.00})"; } return $"{Path.GetFileName(x)} ({Freq(w, 4000, 30000):0} Hz)"; }))); }
        var o = Path.Combine(dir, "g.wav"); Cmd("nothing said", "wav-export", o); Cmd("song 2", "wav-export", o, "-export-songs:2"); Cmd("0, 3 and 4", "wav-export", o, "-export-songs:0,3,4"); Cmd("all", "wav-export", o, "-export-songs:all"); Cmd("one that doesn't exist", "wav-export", o, "-export-songs:0,9"); Cmd("all, stereo", "wav-export", o, "-export-songs:all", "-wav-export-stereo"); Cmd("ogg", "ogg-export", Path.Combine(dir, "g.ogg"), "-export-songs:1,2");
        var q2 = new ProjectFile().Load(fms); Console.WriteLine("  the panning is saved : " + string.Join(" ", q2.Songs.Select(s => q2.AudioExportConfig.GetPanning(s)[0])));
    }

    // Play and stop as fast as possible, with the emulation in its own thread and a stream that asks for data in another one.
    class ThreadStream : IAudioStream
    {
        Thread t; volatile bool stop; public int Got; public bool IsPlaying => t != null; public bool Stereo => true; public bool RecreateOnDeviceChanged => false; public int ImmediatePlayPosition => -1;
        public void Start(GetBufferDataCallback f, StreamStartingCallback s) { Stop(); stop = false; t = new Thread(() => { s(); while (!stop) { var d = f(out var done); if (done) break; if (d != null) Got++; else Thread.Sleep(0); } }); t.Start(); }
        public void Stop() { stop = true; t?.Join(); t = null; } public void PlayImmediate(short[] d, int r, float v, int c = 0) { } public void Dispose() { }
    }

    static void PlayStop(string part)
    {
        foreach (var f in DemoFiles().Where((x, i) => i % 6 == int.Parse(part)))
        {
            var p = LoadDemo(f); var song = p.Songs[0]; var rnd = new Random(1); var st = new ThreadStream(); int n = 0; var len = song.GetPatternStartAbsoluteNoteIndex(song.Length); var sw = Stopwatch.StartNew();
            var pl = new SongPlayer(st, p.PalMode, 44100, p.OutputsStereoAudio, 2, true) { Loop = LoopMode.Song };
            pl.Start(song); pl.Stop(); sw.Restart(); // The first time, all the samples are converted.
            while (sw.ElapsedMilliseconds < 4000) { pl.SetPanning(Enumerable.Range(0, song.Channels.Length).Select(_ => rnd.Next(3) * 50).ToArray()); pl.PlayPosition = rnd.Next(len); pl.Start(song); if (rnd.Next(2) == 0) Thread.Sleep(rnd.Next(4)); pl.Stop(); n++; }
            pl.Shutdown(); Console.WriteLine($"  {Path.GetFileNameWithoutExtension(f)} : OK"); Console.Error.WriteLine($"{n} times, {st.Got} frames");
        }
    }

    // Several songs of a NSF at once : each one must sound the same as when it's imported alone.
    static void NsfSongs(string part)
    {
        const string AppDir = "../../FamiStudio-master/FamiStudio-master/"; var dir = Path.Combine(Path.GetTempPath(), "nsfsongs" + part); Directory.CreateDirectory(dir); var files = new List<string>(); if (part == "0") files.Add("n163 channels.nsf");
        foreach (var f in Directory.GetFiles(AppDir + "Setup/Demo Songs", "*.fms").OrderBy(f => f).Where((x, i) => i % 3 == int.Parse(part)))
        {
            var p = LoadDemo(f); if (p == null || p.Songs.Count < 2) continue; var ids = p.Songs.Take(5).Select(s => s.Id).ToArray(); var o = Path.Combine(dir, Path.GetFileNameWithoutExtension(f) + (p.ExpansionAudioMask == 0 ? ".nsf" : ".nsfe"));
            var log = new ListLog(); Log.SetLogOutput(log); var saved = new NsfFile().Save(p, FamiToneKernel.FamiStudio, o, ids, p.Name, p.Author, p.Copyright, p.PalMode ? 1 : 0, o.EndsWith("nsfe")); Log.ClearLogOutput(); if (saved) files.Add(o); else Console.WriteLine($"  {Path.GetFileName(f)} : can't be a NSF: {string.Join(" / ", log.Lines.TakeLast(2))}");
        }
        foreach (var f in files)
        {
            var names = NsfFile.GetSongNamesAndDurations(f, out var known); var n = names.Length; var dur = Enumerable.Range(0, n).Select(i => 15 + i).ToArray(); var all = Enumerable.Range(0, n).ToArray();
            Project Load(int[] s) => new NsfFile().Load(f, s, s.Select(i => i < n ? dur[i] : 10).ToArray(), 256, 0, true, false, false, true);
            var alone = all.Select(i => new NsfFile().Load(f, i, dur[i], 256, 0, true, false, false, true)).ToArray(); var p = Load(all); int same = 0, worst = 0; p.ValidateIntegrity();
            for (int i = 0; i < n; i++) { short[] a = RenderAll(alone[i].Songs[0], 15), b = RenderAll(p.Songs[i], 15); var d = a.Length == b.Length ? a.Zip(b, (x, y) => Math.Abs(x - y)).Max() : 99999; worst = Math.Max(worst, d); if (d == 0) same++; if (d > 0) Console.WriteLine($"      {names[i]} : different (it used {alone[i].ExpansionNumN163Channels} N163 channels), {Pitch(a):0.0} Hz alone and {Pitch(b):0.0} Hz with the others, {Diff(a, b)}{(f.StartsWith("n163") ? "" : ". By channel: " + string.Join(", ", alone[i].Songs[0].Channels.Select(c => { var other = p.Songs[i].Channels.First(x => x.Type == c.Type); short[] ca = RenderAll(alone[i].Songs[0], 6, 1L << c.Index), cb = RenderAll(p.Songs[i], 6, 1L << other.Index); return ca.SequenceEqual(cb) ? null : c.Name + " " + Diff(ca, cb); }).Where(x => x != null)))}"); }
            Console.WriteLine($"  {Path.GetFileName(f)} : {n} songs, {same} sound the same as alone (max difference {worst}). Same order: {p.Songs.Select(s => s.Name).SequenceEqual(names)}. Instruments {p.Instruments.Count} instead of {alone.Sum(x => x.Instruments.Count)}, samples {p.Samples.Count} instead of {alone.Sum(x => x.Samples.Count)}{(p.UsesN163Expansion ? $", N163 channels {string.Join(" ", alone.Select(x => x.ExpansionNumN163Channels))} -> {p.ExpansionNumN163Channels}" : "")}");
            var few = Load(new[] { n - 1, 0 }); var twice = Load(new[] { 0, 0 }); Console.WriteLine($"      the last and the first: {string.Join(", ", few.Songs.Select(s => s.Name)) == names[n - 1] + ", " + names[0]}; the same one twice: \"{twice.Songs[1].Name}\"; one that doesn't exist: {(Load(new[] { 0, n }) == null ? "nothing" : "BAD")}; none: {(Load(new int[0]) == null ? "nothing" : "BAD")}");
            var file = Path.Combine(dir, "x.fms"); Console.WriteLine($"      saved and opened again: {new ProjectFile().Save(p, file) && LoadDemo(file).Songs.Select(s => s.Name).SequenceEqual(names)}");
        }
    }

    class ListLog : ILogOutput { public readonly List<string> Lines = new(); public void LogMessage(string msg) => Lines.Add(msg); public void ReportProgress(float p) { } public bool AbortOperation => false; }

    // Autocorrelation of the second 5.
    static double Pitch(short[] w)
    {
        var x = w.Skip(5 * 44100).Take(8192).Select(v => (double)v).ToArray(); var m = x.Average(); double Cor(int l) { double c = 0; for (int i = 0; i + l < 6000 + l && i < 6000; i++) c += (x[i] - m) * (x[i + l] - m); return c; }
        var cs = Enumerable.Range(0, 1000).Select(Cor).ToArray(); int k = 20; while (k < 999 && cs[k] > 0) k++; var top = cs.Skip(k).Max(); var best = k; while (cs[best] < top * 0.98) best++; while (best < 998 && cs[best + 1] > cs[best]) best++;
        return 44100.0 / (best + 0.5 * (cs[best - 1] - cs[best + 1]) / (cs[best - 1] - 2 * cs[best] + cs[best + 1]));
    }

    // The same drum at 3 levels, and the last one twice : the 4 notes must start at the right level.
    static void NsfDmcLevel()
    {
        var p = new Project(); var song = p.CreateSong("Song"); song.ChangeFamiStudioTempoGroove(new[] { 1 }, false); song.SetDefaultPatternLength(128); song.SetLength(1); var rnd = new Random(3); var data = new byte[129]; rnd.NextBytes(data); var smp = p.CreateDPCMSampleFromDmcData("Drum", data); var inst = p.CreateInstrument(ExpansionType.None, "Drums"); inst.MapDPCMSample(37, smp, 15, false);
        var ch = song.Channels[ChannelType.Dpcm]; var pat = ch.CreatePattern(); ch.PatternInstances[0] = pat; var want = new[] { 20, 64, 64, 40 }; for (int i = 0; i < 4; i++) { var n = pat.GetOrCreateNoteAt(4 + i * 24); n.Value = 37; n.Instrument = inst; n.Duration = 12; n.DeltaCounter = (byte)want[i]; } ch.InvalidateCumulativePatternCache(); song.UpdatePatternStartNotes();
        var f = Path.Combine(Path.GetTempPath(), "dmc level.nsf"); var ok = new NsfFile().Save(p, FamiToneKernel.FamiStudio, f, new[] { song.Id }, "a", "b", "c", 0, false); var q = new NsfFile().Load(f, 0, 2, 128, 0, true, false, false, true); var c2 = q.Songs[0].Channels[ChannelType.Dpcm];
        var got = c2.PatternInstances.Where(x => x != null).SelectMany(x => x.Notes.Values).Where(n => n.IsMusical).Select(n => n.HasDeltaCounter ? n.DeltaCounter : n.Instrument.GetDPCMMapping(n.Value).Sample.DmcInitialValueDiv2 * 2).ToArray(); Console.WriteLine($"  saved {ok}; the drums start at {string.Join(" ", got)}, they must at {string.Join(" ", want)} : {(got.SequenceEqual(want) ? "OK" : "BAD")}");
    }

    static short[] RenderAll(Song song, int seconds, long mask = -1) { var p = song.Project; var w = Asm.GetType("FamiStudio.WavPlayer"); return (short[])w.GetMethod("GetSongSamples").Invoke(Activator.CreateInstance(w, new object[] { 44100, p.PalMode, p.OutputsStereoAudio, 1, mask, 0, NesApu.TND_MODE_SINGLE }), new object[] { song, seconds, false, false }); }

    // An instrument saved in a file, and imported in another project.
    static void SaveInstrument()
    {
        var file = Path.Combine(Path.GetTempPath(), "instrument.fms"); int total = 0, good = 0;
        foreach (var f in DemoFiles())
        {
            var p = LoadDemo(f); var before = p.Instruments.Select(i => i.ComputeCRC()).ToArray(); int ok = 0; long max = 0; var songs = p.Songs.Count;
            foreach (var inst in p.Instruments)
            {
                var saved = new ProjectFile().Save(p.CloneWithSingleInstrument(inst), file); var q = LoadDemo(file); max = Math.Max(max, new FileInfo(file).Length); var other = new Project(); other.SetExpansionAudioMask(p.ExpansionAudioMask, p.ExpansionNumN163Channels); other.CreateSong(); var count = q.Songs.Count == 1 && q.Instruments.Count == 1 && q.Arpeggios.Count == 0;
                q.DeleteAllSongs(); q.DeleteAllArpeggios(); q.DeleteAllInstrumentBut(new[] { q.Instruments[0].Id }); q.DeleteUnmappedSamples(); var merged = other.MergeProject(q); var r = other.GetInstrument(inst.Name);
                var maps = r != null && (inst.SamplesMapping?.Count ?? 0) == (r.SamplesMapping?.Count ?? 0) && (inst.SamplesMapping == null || inst.SamplesMapping.All(kv => r.SamplesMapping.TryGetValue(kv.Key, out var m) && m.Sample.Name == kv.Value.Sample.Name && m.Sample.ProcessedData.SequenceEqual(kv.Value.Sample.ProcessedData) && m.Pitch == kv.Value.Pitch && m.Loop == kv.Value.Loop));
                if (saved && count && merged && maps && r.Expansion == inst.Expansion && InstrumentText(r) == InstrumentText(inst)) ok++; else Console.WriteLine($"      {inst.NameWithExpansion} : BAD (saved {saved}, alone {count}, merged {merged}, samples {maps})");
            }
            total += p.Instruments.Count; good += ok; Console.WriteLine($"  {Path.GetFileNameWithoutExtension(f)} : {ok} of {p.Instruments.Count} instruments the same; the project didn't change: {p.Songs.Count == songs && before.SequenceEqual(p.Instruments.Select(i => i.ComputeCRC()))}; biggest file {max / 1024} KB");
        }
        Console.WriteLine($"  {good} of {total}");
    }

    // Every row of the register viewer, before playing anything and after. None can be empty.
    static void RegisterRows()
    {
        var t = Asm.GetType("FamiStudio.RegisterViewer"); var regs = new NesApu.NesRegisterValues(); int rows = 0, bad = 0;
        for (int i = 0; i < ExpansionType.Count; i++)
        {
            var v = t.GetMethod("CreateForExpansion").Invoke(null, new object[] { i, regs }) as RegisterViewer; if (v == null) { Console.WriteLine($"  {ExpansionType.InternalNames[i]} : no viewer"); continue; }
            foreach (var f in Enumerable.Range(0, 2)) foreach (var r in (v.InterpeterRows ?? new RegisterViewerRow[0][]).SelectMany(x => x)) { rows++; string text = null; try { text = r.GetValue != null ? r.GetValue()?.ToString() : "drawn"; } catch (Exception ex) { text = null; Console.WriteLine($"    {ex.GetType().Name}"); } if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(r.Label?.ToString())) { bad++; Console.WriteLine($"  {ExpansionType.InternalNames[i]} : \"{r.Label}\" = \"{text}\" BAD"); } }
        }
        Console.WriteLine($"  {ExpansionType.Count} viewers, {rows} rows, {bad} empty");
    }

    static string InstrumentText(Instrument i) => string.Join("|", typeof(Instrument).GetProperties().Where(x => x.GetIndexParameters().Length == 0 && (x.PropertyType.IsPrimitive || x.PropertyType == typeof(string) || x.PropertyType == typeof(byte[])) && x.Name != "Id").Select(x => { object v; try { v = x.GetValue(i); } catch { v = "-"; } return x.Name + "=" + (v is byte[] b ? Convert.ToHexString(b) : v); })) + string.Join("|", i.Envelopes.Select(e => e == null ? "" : $"{e.Length},{e.Loop},{e.Release},{e.Relative}:{string.Join(",", e.Values.Take(e.Length))}"));
}

// 1.6.0 : the update check, with the real answer of GitHub in a file ("curl https://api.github.com/repos/<owner>/<repo>/releases/latest").
static class UpdateCheck
{
    public static void Run(string[] files)
    {
        var m = typeof(FamiStudio.FamiStudio).GetMethod("IsNewRelease", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        foreach (var f in files) foreach (var cur in new[] { "1.5.3", "1.5.4", "1.6.0", "1.10.0" }) foreach (var p in new[] { "win", "macos" })
        {
            var a = new object[] { System.IO.File.ReadAllText(f), cur, p, null, null };
            Console.WriteLine($"  {System.IO.Path.GetFileName(f)}, I have {cur}, {p} : {(((bool)m.Invoke(null, a)) ? "update to " + a[3] + ", " + a[4] : "nothing new")}");
        }
        var lt = typeof(FamiStudio.FamiStudio).Assembly.GetType("FamiStudio.MultiMediaNotificationListener"); var li = (IDisposable)Activator.CreateInstance(lt, true); li.Dispose(); Console.WriteLine("  the listener of the sound cards of Windows starts and stops");
        var names = FamiStudio.TextToSpeech.GetVoiceNames(); Console.WriteLine($"  Windows voices : {names.Length} ({string.Join(", ", names)})");
        var w = FamiStudio.TextToSpeech.Speak("hello there", 0, 0, 0); Console.WriteLine($"  \"hello there\" : {(w == null ? "NOTHING" : (w.Length / (double)FamiStudio.TextToSpeech.SampleRate).ToString("0.00") + " s")}");
    }
}
