using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for version 1.5.2 : the corrections that come from the manuals of NEC and OKI, and the new functions of the piano roll and the sequencer.
partial class Program
{
    static void Changes152()
    {
        // 1) MSM6585 : the filter against the curve printed by OKI (databook of 1994, page 55, read with "okifilter.py").
        var oki = new (double, double)[] { (500, 0), (1000, 0), (2000, 0), (2500, -0.0), (2800, -0.2), (3000, -0.7), (3200, -1.3), (3500, -3.3), (3900, -9.1), (4500, -16.3), (4800, -19.6), (5500, -26.5), (6000, -31.4), (6500, -36.0), (7000, -41.8), (7500, -47.8) };
        var sec = (double[,])typeof(Msm6585Apu).GetField("FilterSections", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        foreach (var sr in new[] { 44100, 48000 })
            foreach (var rate in Msm6585Apu.RatesHz)
            {
                var k = rate / 8000.0; double worst = 0, at = 0; var row = "";
                foreach (var (hz, db) in oki)
                {
                    var f = hz * k; if (f > 14000) continue; var a = Biquad.LowPassNotch(sr, sec[0, 0] * k, sec[0, 1], sec[0, 2] * k); var b = Biquad.LowPassNotch(sr, sec[1, 0] * k, sec[1, 1], sec[1, 2] * k);
                    double re = 0, im = 0; for (int i = 0; i < 8192; i++) { var y = b.Process(a.Process(i == 0 ? 1.0 : 0.0)); re += y * Math.Cos(2 * Math.PI * f * i / sr); im -= y * Math.Sin(2 * Math.PI * f * i / sr); }
                    var m = 10 * Math.Log10(re * re + im * im); row += $" {f:0}:{m:0.0}/{db:0.0}"; if (Math.Abs(m - db) > Math.Abs(worst)) { worst = m - db; at = f; }
                }
                { var a = Biquad.LowPassNotch(sr, sec[0, 0] * k, sec[0, 1], sec[0, 2] * k); a.Settle(0.37); var y = a.Process(0.37); if (Math.Abs(y - 0.37) > 1e-9) row += $" SETTLE {y}"; }
                Console.WriteLine($"  MSM6585 filter, {rate} Hz at {sr} : biggest difference with the curve of OKI {worst:+0.0;-0.0} dB at {at:0} Hz{(rate == 8000 && sr == 44100 ? " ; Hz:ours/OKI" + row : "")}");
            }

        // 2) uPD7756C : from /START to the first sound, 2.1 to 2.2 ms (NEC, 1985, table 3-2).
        foreach (var pal in new[] { false, true })
            foreach (var start in new[] { 0, 777, 5000 })
            {
                var rom = new byte[64]; new byte[] { 0, 0x5A, 0xA5, 0x69, 0x55, 0, 8, 0, 0, 0x40 | 24 }.CopyTo(rom, 0); for (int i = 10; i < rom.Length; i++) rom[i] = 0x77; var apu = new Upd7756Apu(pal, 44100, 16, 0, 14000); var clk = pal ? NesApu.FreqPal : (double)NesApu.FreqNtsc; long t = 0; const int Step = 100;
                while (apu.DacValue == 0 && t < 100000) { if (start >= t && start < t + Step) apu.StartSample((int)(start - t), rom, 0, false); apu.EndFrame(Step, 0, true); t += Step; }
                var ms0 = (t - Step - start) / clk * 1000; var ms1 = (t - start) / clk * 1000; Console.WriteLine($"  uPD7756C {(pal ? "PAL " : "NTSC")} start at {start} : first sound between {ms0:0.00} and {ms1:0.00} ms {(ms0 <= 2.2 && ms1 >= 2.1 ? "OK" : "WRONG")}");
            }

        // 3) Lists of values, like the ones that people paste.
        var parse = Asm.GetType("FamiStudio.PianoRoll").GetMethod("ParseEffectValues"); string P(string s) => string.Join(" ", (List<int>)parse.Invoke(null, new object[] { s }));
        var bad = 0; foreach (var (a, b) in new[] { ("0 1 2 3", "0 1 2 3"), ("0,1,2", "0 1 2"), ("12\r\n13\r\n14\r\n", "12 13 14"), ("$3F $40", "63 64"), ("0x10, -5; +7", "16 -5 7"), ("-$10", "-16"), ("  \t ", ""), ("", ""), (null, ""), ("hello 3", ""), ("1 2 x", ""), ("99999999999", ""), ("$", ""), ("-", ""), ("1.5", ""), ("5 | 6", "5 6"), ("--5", ""), ("0xFFFFFFFFF", ""), ("- 5", ""), ("$-5", ""), ("1,,2", "1 2") }) if (P(a) != b) { bad++; Console.WriteLine($"  \"{a}\" gives \"{P(a)}\", expected \"{b}\""); }
        Console.WriteLine($"  lists of values : 21 texts, {bad} wrong");

        // 4) Sizes of the video : the 3 lists agree.
        var vr = Asm.GetType("FamiStudio.VideoResolution"); var names = (LocalizedString[])vr.GetField("LocalizedNames").GetValue(null); var xs = (int[])vr.GetField("ResolutionX").GetValue(null); var ys = (int[])vr.GetField("ResolutionY").GetValue(null);
        Console.WriteLine($"  video sizes : {string.Join(", ", names.Select((n, i) => $"{n.Value} = {xs[i]}x{ys[i]}"))} {(names.Length == xs.Length && xs.Length == ys.Length ? "OK" : "WRONG")}");
    }

    // The functions that need the window : it's never on the screen, and the clipboard of the user is never touched.
    static void Ui152(string song)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; const System.Reflection.BindingFlags ST = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
        System.Reflection.FieldInfo Fi(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f; } throw new Exception(n); }
        object Call(object o, string n, params object[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) { var m = t.GetMethods(BF).FirstOrDefault(x => x.Name == n && x.GetParameters().Length == a.Length); if (m != null) return m.Invoke(o, a); } throw new Exception(n); }
        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var n in new[] { "ShowTutorial", "CheckUpdates" }) set.GetField(n).SetValue(null, false);
        var fs = new FamiStudio.FamiStudio(); GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Fi(win, "window").GetValue(win), 1920, 1057); fs.Initialize(win, song);
        var g = (Graphics)Fi(win, "graphics").GetValue(win); var c = (FamiStudioContainer)Fi(win, "container").GetValue(win); var dir = Path.Combine(Out, "ui"); Directory.CreateDirectory(dir);
        unsafe void Shot(string name)
        {
            for (int i = 0; i < 40; i++) win.RunEventLoop(true); var w = win.Width; var h = win.Height; g.BeginDrawFrame(new Rectangle(0, 0, w, h), true, Theme.DarkGreyColor2); c.Render(g); g.EndDrawFrame(); var px = new byte[w * h * 4]; fixed (byte* p = px) GL.ReadPixels(0, 0, w, h, GL.Rgba, GL.UnsignedByte, new IntPtr(p));
            using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "v152_" + name + ".rgba")))) { bw.Write(w); bw.Write(h); bw.Write(px); } win.MarkDirty();
        }
        try
        {
            // The two settings : what is saved is what is loaded.
            var pr = Fi(c, "pianoRoll").GetValue(c); var sq = Fi(c, "sequencer").GetValue(c); int wrong = 0;
            foreach (var fx in new[] { false, true }) foreach (var on in new[] { false, true }) foreach (var fo in new[] { false, true }) { set.GetField("SnapEffects").SetValue(null, fx); set.GetField("SnapEnabled").SetValue(null, on); set.GetField("SnapFollowNote").SetValue(null, fo); Call(pr, "ApplySettings"); set.GetField("SnapEffects").SetValue(null, !fx); set.GetField("SnapFollowNote").SetValue(null, !fo); Call(pr, "SaveSettings"); if ((bool)set.GetField("SnapEffects").GetValue(null) != fx || (bool)set.GetField("SnapFollowNote").GetValue(null) != fo) wrong++; }
            Console.WriteLine($"  snapping settings : 8 combinations, {wrong} not kept");

            // A song of its own, to know what to expect.
            var s = fs.SelectedSong; var ch = s.Channels[0]; var inst = fs.Project.Instruments.First(i => ch.SupportsInstrument(i)); var pat = ch.CreatePattern(); for (int i = 0; i < s.Length; i++) ch.PatternInstances[i] = null; ch.PatternInstances[1] = pat; ch.InvalidateCumulativePatternCache(); var beat = s.GetPatternBeatLength(1); var at = s.GetPatternStartAbsoluteNoteIndex(1);
            Call(pr, "StartEditChannel", 0, 1); Fi(pr, "snap").SetValue(pr, false); Fi(pr, "snapFollowNote").SetValue(pr, true); Fi(pr, "zoom").SetValue(pr, 2.0f); var getX = pr.GetType().GetMethods(BF).First(x => x.Name == "GetPixelXForAbsoluteNoteIndex" && x.GetParameters().Length == 2); int X(int n, bool scroll) => (int)getX.Invoke(pr, new object[] { n, scroll }) + (scroll ? (int)Fi(pr, "pianoSizeX").GetValue(pr) : 0);
            // Resizes a note with the same functions as the mouse, and looks at the snapping.
            var opT = pr.GetType().GetNestedType("CaptureOperation", BF); var res = "";
            foreach (var (len, want) in new[] { (beat, "1"), (beat / 2, "1/2"), (beat * 2, "2"), (beat * 3, "3"), (beat * 4, "4"), (beat * 6, "4"), (beat / 4, "1/4"), (beat + 1, "2"), (1, null) })
                foreach (var follow in new[] { true, false })
                {
                    pat.DeleteAllNotes(); var n = pat.GetOrCreateNoteAt(0); n.Value = (byte)C4; n.Instrument = inst; n.Duration = 7; ch.InvalidateCumulativePatternCache(); Fi(pr, "snapFollowNote").SetValue(pr, follow); Fi(pr, "snapResolution").SetValue(pr, 9); Fi(pr, "scrollX").SetValue(pr, Math.Max(0, X(at, false) - 300)); var x0 = X(at + 7, true); var x1 = X(at + len, true); var y = 600;
                    Call(pr, "StartNoteResizeEnd", x0, y, Enum.Parse(opT, "ResizeNoteEnd"), new NoteLocation(1, 0), 0); Call(pr, "UpdateCaptureOperation", x1 + 1, y, 1.0f, true); Call(pr, "EndCaptureOperation", x1 + 1, y); var d = pat.Notes.TryGetValue(0, out var nn) ? nn.Duration : -1; var got = SnapResolutionType.Names[(int)Fi(pr, "snapResolution").GetValue(pr)]; var exp = follow ? (want ?? SnapResolutionType.Names[Enumerable.Range(0, 11).First(i => SnapResolutionType.Factors[i] >= d / (double)beat - 1e-6)]) : "3";
                    if (d < len || d > len + 1 || got != exp) res += $" [note of {len} : got {d}, snapping {got}, expected {exp}, follow {follow}]";
                }
            Console.WriteLine($"  snapping after 18 resizes, beat of {beat} : {(res == "" ? "OK" : res)}");

            // Effect values.
            ch.PatternInstances[3] = pat; ch.InvalidateCumulativePatternCache();
            void Paste(int start, params int[] v) => Call(pr, "PasteEffectValues", v.ToList(), start); string Fx(int p, int a, int b) => string.Join(" ", Enumerable.Range(a, b - a).Select(i => ch.PatternInstances[p]?.Notes.TryGetValue(i, out var q) == true && q.HasValidEffectValue(Note.EffectVolume) ? q.Volume.ToString() : "."));
            pat.DeleteAllNotes(); { var n = pat.GetOrCreateNoteAt(0); n.Value = (byte)C4; n.Instrument = inst; n.Duration = 30; } Fi(pr, "selectedEffectIdx").SetValue(pr, Note.EffectVolume); Fi(pr, "showEffectsPanel").SetValue(pr, true); Call(pr, "UpdateRenderCoords");
            Paste(at, 15, 14, 14, 14, 3, 99, -4, 8); var r1 = Fx(1, 0, 9); var keep = pat.Notes[0].Value == C4 && pat.Notes[0].Duration == 30 && pat.Notes[0].Instrument == inst; fs.UndoRedoManager.Undo(); ch = fs.SelectedSong.Channels[0]; pat = ch.PatternInstances[1]; s = fs.SelectedSong; var r2 = Fx(1, 0, 9); fs.UndoRedoManager.Redo(); ch = fs.SelectedSong.Channels[0]; pat = ch.PatternInstances[1]; s = fs.SelectedSong; var r3 = Fx(1, 0, 9);
            Console.WriteLine($"  paste volumes : {r1} {(r1 == "15 14 . . 3 15 0 8 ." ? "OK" : "WRONG")}, note kept {keep}, undo {r2} {(r2 == ". . . . . . . . ." ? "OK" : "WRONG")}, redo {(r3 == r1 ? "OK" : "WRONG " + r3)}, linked pattern {(Fx(3, 0, 9) == r1 ? "OK" : "WRONG")}");
            // Over the end of a pattern, on an empty place, and over the end of the song.
            var L = s.GetPatternLength(1); ch.PatternInstances[2] = null; ch.InvalidateCumulativePatternCache(); Paste(at + L - 2, 1, 2, 3, 4); Console.WriteLine($"  over the end of a pattern : {Fx(1, L - 2, L)} | {Fx(2, 0, 3)} {(Fx(1, L - 2, L) == "1 2" && Fx(2, 0, 3) == "3 4 ." ? "OK" : "WRONG")}");
            var end = s.GetPatternStartAbsoluteNoteIndex(s.Length); Paste(end - 2, 5, 6, 7, 8, 9); var last = s.Length - 1; var LL = s.GetPatternLength(last); Console.WriteLine($"  over the end of the song : {Fx(last, LL - 2, LL)} {(Fx(last, LL - 2, LL) == "5 6" ? "OK" : "WRONG")}"); Paste(at); fs.Project.ValidateIntegrity();
            Shot("effects");

            // The 2 menus with something new.
            (int, int) Find(string f) { var h = (int)Call(pr, "get_Height"); for (int y = 0; y < h; y += 4) for (int x = 0; x < 600; x += 4) if ((bool)Call(pr, f, x, y)) return (x, y); throw new Exception(f); }
            var (sx, sy) = Find("IsPointOnSnapButton"); var ctx = typeof(ContextMenuOption).Assembly.GetType("FamiStudio.PointerEventArgs"); var pe = Activator.CreateInstance(ctx, ctx.GetConstructors()[0].GetParameters().Select((q, i) => i == 0 ? PointerEventArgs.ButtonRight : i == 1 ? sx : i == 2 ? sy : q.HasDefaultValue ? q.DefaultValue : Activator.CreateInstance(q.ParameterType)).ToArray());
            Console.WriteLine($"  menu of the snapping : {Call(pr, "HandleMouseUpSnapResolution", pe)}"); Shot("menu_snap");
            var (ex, ey) = Find("IsPointInEffectPanel"); Console.WriteLine($"  menu of the effects : {Call(pr, "HandleContextMenuEffectPanel", ex + 60, ey + 60)}"); Shot("menu_effects"); win.HideContextMenu();

            // The copies of the pattern under the mouse.
            Fi(sq, "hoverRow").SetValue(sq, 0); foreach (var (hp, want) in new[] { (1, true), (3, true), (2, false), (-1, false), (100000, false) }) { Fi(sq, "hoverPattern").SetValue(sq, hp); var q = Call(sq, "GetHoverPatternInstance"); if (q != null != want) Console.WriteLine($"  copies of pattern {hp} : WRONG"); }
            Fi(sq, "hoverPattern").SetValue(sq, 1); var before = Fi(sq, "hoverPattern").GetValue(sq); Shot("copies"); Console.WriteLine($"  copies of a pattern : done (hover {before} -> {Fi(sq, "hoverPattern").GetValue(sq)})");
        }
        catch (Exception e) { Console.WriteLine(e); }
        Console.Out.Flush(); Environment.Exit(0); // On purpose, to never save the settings of the user.
    }
}
partial class Program
{
    // Makes a real video of each new size with FFmpeg : "uivideo <song.fms> <ffmpeg.exe>".
    static void UiVideo(string song, string ffmpeg)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        object Fld(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f.GetValue(o); } throw new Exception(n); }
        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var n in new[] { "ShowTutorial", "CheckUpdates" }) set.GetField(n).SetValue(null, false); set.GetField("FFmpegExecutablePath").SetValue(null, ffmpeg);
        var fs = new FamiStudio.FamiStudio(); GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Fld(win, "window"), 1920, 1057); fs.Initialize(win, song);
        try
        {
            var type = Asm.GetType("FamiStudio.ExportDialog"); var ctor = type.GetConstructors(BF)[0]; var d = ctor.Invoke(new object[] { win }.Concat(ctor.GetParameters().Skip(1).Select(p => p.DefaultValue is DBNull ? null : p.DefaultValue)).ToArray()); var page = ((MultiPropertyDialog)Fld(d, "dialog")).GetPropertyPage(1);
            foreach (var mode in new[] { 0, 1, 2 }) foreach (var res in new[] { 6, 7 })
            {
                page.SetDropDownListIndex(0, mode); page.SetDropDownListIndex(2, res); page.SetDropDownListIndex(3, 1); var f = Path.Combine(Out, "ui", $"video{mode}{res}.mp4"); var sw = Stopwatch.StartNew(); var ok = type.GetMethod("LaunchVideoEncoding", BF).Invoke(d, new object[] { f, false, null }); Console.WriteLine($"  mode {mode}, size {res} : {ok}, {(File.Exists(f) ? new FileInfo(f).Length : 0)} bytes, {sw.ElapsedMilliseconds} ms");
            }
        }
        catch (Exception e) { Console.WriteLine(e); }
        Console.Out.Flush(); Environment.Exit(0);
    }
}
