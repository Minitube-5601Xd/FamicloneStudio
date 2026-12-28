using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using FamiStudio;

// Uses the app like somebody who clicks everywhere : "fuzz <song.fms> <seed> <seconds> [view]". The window is never on the
// screen, the clicks and the keys are real Windows messages sent only to it, and there is no sound, no clipboard and no real
// file dialog (Unattended). An error is written with the last things that were done. Every now and then : is the project still
// valid (save, load, save : the same), and does undoing everything give the original back?
partial class Program
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] s);
    [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] s);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, TimerFn f);
    delegate void TimerFn(IntPtr h, int m, IntPtr id, int t);

    // Asks for the audio like a sound card, but faster and without sound.
    class SilentStream : IAudioStream
    {
        Thread th; volatile bool stop; readonly bool stereo; public SilentStream(bool s) { stereo = s; }
        public bool IsPlaying { get; private set; } public bool Stereo => stereo; public bool RecreateOnDeviceChanged => false; public int ImmediatePlayPosition => -1;
        public void Start(GetBufferDataCallback f, StreamStartingCallback s) { Stop(); s(); stop = false; IsPlaying = true; th = new Thread(() => { while (!stop) { f(out var done); if (done) break; Thread.Sleep(3); } }) { IsBackground = true }; th.Start(); }
        public void Stop() { stop = true; if (th != null && th != Thread.CurrentThread) th.Join(); th = null; IsPlaying = false; }
        public void PlayImmediate(short[] d, int r, float v, int c = 0) { } public void Dispose() => Stop();
    }

    class ThrowOnAssert : System.Diagnostics.TraceListener
    {
        public override void Write(string m) { } public override void WriteLine(string m) { }
        public override void Fail(string m, string d) => throw new Exception("ASSERT " + m + " " + d);
    }

    static void Fuzz(string song, int seed, int seconds, string only)
    {
        const BindingFlags BF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        object Get(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f.GetValue(o); } throw new Exception(n); }
        var rnd = new Random(seed); int R(int a, int b) => rnd.Next(a, Math.Max(a + 1, b)); bool P(int percent) => rnd.Next(100) < percent;
        var history = new Queue<string>(); void H(string s) { history.Enqueue(s); if (history.Count > 14) history.Dequeue(); }
        var found = new Dictionary<string, int>(); int total = 0, actions = 0, checks = 0, undone = 0;
        System.Diagnostics.Trace.Listeners.Clear(); System.Diagnostics.Trace.Listeners.Add(new ThrowOnAssert());

        var folder = Path.GetFullPath("fuzz files " + seed); Directory.CreateDirectory(folder); var songCopy = Path.Combine(folder, "song.fms"); File.Copy(song, songCopy, true);
        var testFiles = Directory.GetFiles(folder, "in *").ToList();
        Unattended.Enabled = true; Unattended.CreateAudioStream = (r, s) => new SilentStream(s); Unattended.AnswerMessage = (t, b) => b == MessageBoxButtons.OK ? DialogResult.OK : P(50) ? DialogResult.Yes : DialogResult.No;
        Unattended.AnswerFile = (title, ext, save) => { H($"file dialog \"{title}\""); if (P(50)) return null; if (ext == null) return new[] { folder }; if (save) { var e = ext.Substring(ext.LastIndexOf('.')).TrimEnd(')'); return new[] { Path.Combine(folder, "out" + e) }; } return new[] { songCopy }; };

        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var (n, v) in new (string, object)[] { ("ShowTutorial", false), ("CheckUpdates", false), ("OpenLastProjectOnStart", false), ("FFmpegExecutablePath", "") }) set.GetField(n).SetValue(null, v);
        GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); var fs = new FamiStudio.FamiStudio(); var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Get(win, "window"), 1600, 900); fs.Initialize(win, songCopy); GLFWDotNet.GLFW.glfwSwapInterval(0);
        var hwnd = win.Handle; var recent = (Queue<DateTime>)typeof(CrashGuard).GetField("recentErrors", BF).GetValue(null); CrashGuard.Enabled = true;
        CrashGuard.ErrorReported += e => { if ((e.StackTrace ?? "").Contains("ExportDialog_Exporting") && e.Message.StartsWith("ASSERT")) return; total++; recent.Clear(); var st = (e.StackTrace ?? "").Split('\n').Where(l => !l.Contains("ThrowOnAssert") && !l.Contains("System.Diagnostics")).ToArray(); var key = e.GetType().Name + " " + e.Message.Split('\n')[0] + "\n" + string.Join("\n", st.Take(9)).TrimEnd(); var id = e.GetType().Name + string.Concat(st.Take(3)); if (found.TryGetValue(id, out var c)) { found[id] = c + 1; return; } found[id] = 1; Console.WriteLine($"*** {key}\n    after: {string.Join(" | ", history)}"); Console.Out.Flush(); };

        // If something waits for the user inside of an action (the export window, for example), somebody has to close it.
        var actionStart = DateTime.MaxValue; TimerFn timer = (h, m, id, t) => { if ((DateTime.UtcNow - actionStart).TotalSeconds > 0.7) { if (win.TopDialog != null) win.TopDialog.Close(DialogResult.Cancel); } }; SetTimer(hwnd, (IntPtr)77, 100, timer);

        IntPtr XY(int x, int y) => (IntPtr)((y << 16) | (x & 0xffff)); int mx = 0, my = 0;
        void Send(int m, long w, IntPtr l) { actionStart = DateTime.UtcNow; SendMessage(hwnd, m, (IntPtr)w, l); actionStart = DateTime.MaxValue; }
        void Pump(int n = 1) { for (int i = 0; i < n; i++) win.RunEventLoop(false); }
        void Move(int x, int y) { mx = x; my = y; Send(0x200, 0, XY(x, y)); }
        void Button(int b, bool down) { Send(b == 0 ? (down ? 0x201 : 0x202) : b == 1 ? (down ? 0x204 : 0x205) : (down ? 0x207 : 0x208), 0, XY(mx, my)); }
        var ks = new byte[256]; void Mod(int vk, bool down) { ks[vk] = (byte)(down ? 0x80 : 0); SetKeyboardState(ks); var side = vk == 0x11 ? 0x1d : vk == 0x10 ? 0x2a : 0x38; Send(down ? 0x100 : 0x101, vk, (IntPtr)((side << 16) | (down ? 0 : unchecked((int)0xC0000001)))); }
        void Mods(int m, bool down) { if ((m & 1) != 0) Mod(0x10, down); if ((m & 2) != 0) Mod(0x11, down); if ((m & 4) != 0) Mod(0x12, down); }
        void Key(Keys k, int mods) { var sc = Platform.GetKeyScancode(k); if (sc <= 0) return; Mods(mods, true); Send(0x100, 0, (IntPtr)(((long)sc << 16) | 1)); Send(0x101, 0, (IntPtr)(((long)sc << 16) | 0xC0000001)); Mods(mods, false); }
        Rectangle Rect(Control c) { var p = c.WindowPosition; return new Rectangle(p.X, p.Y, c.Width, c.Height); }
        string View() { var pr = win.PianoRoll; return Get(pr, "editMode") + (pr.IsEditingInstrument ? " " + EnvelopeType.InternalNames[(int)Get(pr, "editEnvelope")] + " " + "exp " + ((Instrument)Get(pr, "editInstrument")).Expansion : ""); }

        var views = new List<(string, Action)>();
        var button = typeof(ProjectExplorer).GetMethod("FindInstrumentEnvelopeButton", BF); // Only what can be opened with the mouse.
        bool HasButton(Instrument i, int t) { try { return button.Invoke(win.ProjectExplorer, new object[] { i, t }) != null; } catch { return t != EnvelopeType.WaveformRepeat; } }
        void BuildViews()
        {
            views.Clear(); var p = fs.Project; if (p == null) return;
            foreach (var i in p.Instruments) { foreach (var t in Enumerable.Range(0, EnvelopeType.Count)) if (i.IsEnvelopeActive(t) && i.Envelopes[t] != null && HasButton(i, t)) views.Add(($"envelope {EnvelopeType.InternalNames[t]}", () => fs.StartEditInstrument(i, t))); if (i.HasAnyMappedSamples || i.Expansion == ExpansionType.None) views.Add(("mapping", () => fs.StartEditDPCMMapping(i))); }
            foreach (var a in p.Arpeggios) views.Add(("arpeggio", () => fs.StartEditArpeggio(a))); foreach (var s in p.Samples) views.Add(("sample", () => fs.StartEditDPCMSample(s)));
            for (int n = 0; n < 6; n++) views.Add(("notes", () => { var c = R(0, fs.SelectedSong.Channels.Length); fs.SelectedChannelIndex = c; fs.StartEditChannel(c, R(0, fs.SelectedSong.Length)); }));
            if (only != null && only != "undo") views.RemoveAll(v => !v.Item1.Contains(only, StringComparison.OrdinalIgnoreCase));
        }
        void Change() { if (win.IsContextMenuActive) win.HideContextMenu(); BuildViews(); if (views.Count == 0) return; var kinds = views.Select(v => v.Item1).Distinct().ToList(); var kind = kinds[R(0, kinds.Count)]; var same = views.Where(v => v.Item1 == kind).ToList(); H("open " + kind); try { same[R(0, same.Count)].Item2(); } catch (Exception e) { fs.RecoverFromError(e, true); } }
        Rectangle Area(out string name)
        {
            if (win.TopDialog != null) { name = win.TopDialog.GetType().Name; return Rect(win.TopDialog); }
            if (win.IsContextMenuActive) { name = "menu"; return Rect(win.ContextMenu); }
            var r = R(0, 100); Control c = r < 62 ? win.PianoRoll : r < 76 ? win.Sequencer : r < 94 ? win.ProjectExplorer : win.ToolBar; name = c == win.PianoRoll ? "piano roll " + View() : c.GetType().Name; return Rect(c);
        }
        void Differences(Project a, Project b)
        {
            string[] Text(Project p, string n) { var f = Path.Combine(folder, n); if (p.Songs.Count == 0) return new string[0]; new FamistudioTextFile().Save(p, f, p.Songs.Select(x => x.Id).ToArray(), false); return File.ReadAllLines(f); }
            var x = Text(a, "a.txt"); var y = Text(b, "b.txt"); int shown = 0; for (int i = 0; i < Math.Max(x.Length, y.Length) && shown < 3; i++) if (i >= x.Length || i >= y.Length || x[i] != y[i]) { Console.WriteLine($"      line {i}: [{(i < x.Length ? x[i].Trim()[..Math.Min(150, x[i].Trim().Length)] : "")}] -> [{(i < y.Length ? y[i].Trim()[..Math.Min(150, y[i].Trim().Length)] : "")}]"); shown++; } if (shown == 0) Console.WriteLine("      the text is the same: " + (Deep(a, b, "", new HashSet<object>(ReferenceEqualityComparer.Instance)) ?? "only the options of the last export, " + DeepExport(a, b)));
        }
        // Where two objects are different, field by field.
        bool withExport = false;
        string DeepExport(Project a, Project b) { withExport = true; var r = Deep(a, b, "", new HashSet<object>(ReferenceEqualityComparer.Instance)); withExport = false; return r ?? "nothing"; }
        string Deep(object a, object b, string path, HashSet<object> seen)
        {
            if (a == null || b == null) return a == b ? null : $"{path}: {a ?? "null"} -> {b ?? "null"}"; var t = a.GetType(); if (t != b.GetType()) return $"{path}: {t.Name} -> {b.GetType().Name}";
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Color)) return a.Equals(b) ? null : $"{path}: {a} -> {b}"; if (typeof(Delegate).IsAssignableFrom(t) || path.Length > 400) return null; if (!t.IsValueType && !seen.Add(a)) return null;
            if (a is System.Collections.IEnumerable e1 && t.Namespace.StartsWith("System")) { var l1 = e1.Cast<object>().ToList(); var l2 = ((System.Collections.IEnumerable)b).Cast<object>().ToList(); if (l1.Count != l2.Count) return $"{path}: {l1.Count} -> {l2.Count} items"; for (int i = 0; i < l1.Count; i++) { var r = Deep(l1[i], l2[i], $"{path}[{i}]", seen); if (r != null) return r; } return null; }
            for (var c = t; c != null && c != typeof(object); c = c.BaseType) foreach (var f in c.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)) { if (f.Name.Contains("umulative") || f.Name.Contains("ache") || f.Name == "filename" || f.Name == "nextUniqueId" || !withExport && f.Name.EndsWith("ExportConfig")) continue; var r = Deep(f.GetValue(a), f.GetValue(b), $"{path}.{f.Name}{(a is Instrument ii ? "(" + ii.Name + ")" : a is Pattern pp ? "(" + pp.Name + ")" : "")}", seen); if (r != null) return r; }
            return null;
        }
        Project FromBytes(byte[] b) { ProjectFile.SerializeProject(fs.Project, out var v); var f = Path.Combine(folder, "tmp.fms"); ProjectFile.WriteProject(f, b, v); return new ProjectFile().Load(f); }
        byte[] Bytes() => ProjectFile.SerializeProject(fs.Project, out _);
        void Load() { H("load the song"); var u = fs.UndoRedoManager; Unattended.AnswerMessage = (t, b) => b == MessageBoxButtons.OK ? DialogResult.OK : DialogResult.No; fs.OpenProject(songCopy); Unattended.AnswerMessage = (t, b) => b == MessageBoxButtons.OK ? DialogResult.OK : P(50) ? DialogResult.Yes : DialogResult.No; }
        void Clean() { for (int i = 0; i < 20 && win.TopDialog != null; i++) win.TopDialog.Close(DialogResult.Cancel); if (win.IsContextMenuActive) win.HideContextMenu(); fs.StopSong(); Pump(); }

        var shortcuts = ((List<Shortcut>)set.GetField("AllShortcuts").GetValue(null)).SelectMany(s => new[] { 0, 1 }.Where(i => s.KeyValues[i] != Keys.Unknown).Select(i => (s.ConfigName, Key: s.KeyValues[i], Mods: s.Modifiers[i].Value))).ToList();
        Load(); var original = Bytes(); var end = DateTime.UtcNow.AddSeconds(seconds); Change(); int errorsAtLoad = 0; var lastName = ""; var project = fs.Project; byte[] stable = null; int stableIndex = 0, openBefore = 0, countBefore = 0; bool cleared = false; // Saving clears the undo history (it's an option).
        UndoRedoManager managerBefore = null;

        while (DateTime.UtcNow < end)
        {
            actions++;
            try
            {
                if (P(3) && win.TopDialog == null) Change();
                if (win.TopDialog != null && P(6)) { H("close dialog"); var d = win.TopDialog; if (P(50)) Key(Keys.Escape, 0); else Key(Keys.Enter, 0); }
                var rc = Area(out var name); lastName = name; if (rc.Width < 2 || rc.Height < 2) continue;
                int X() => rc.X + R(0, rc.Width); int Y() => rc.Y + R(0, rc.Height); int mods = P(75) ? 0 : R(1, 8); int kind = R(0, 100);
                if (name == "menu") { if (P(80)) { var x = X(); var y = Y(); H($"menu click"); Move(x, y); Pump(); Button(0, true); Button(0, false); } else { H("menu escape"); Key(Keys.Escape, 0); } }
                else if (kind < 26) { var b = P(60) ? 0 : P(80) ? 1 : 2; var x = X(); var y = Y(); H($"click {b} {name} ({x - rc.X},{y - rc.Y}) mods {mods}"); Mods(mods, true); Move(x, y); Button(b, true); if (P(30)) Pump(R(1, 4)); Button(b, false); Mods(mods, false); }
                else if (kind < 31) { var x = X(); var y = Y(); H($"double click {name} ({x - rc.X},{y - rc.Y})"); Move(x, y); for (int i = 0; i < 2; i++) { Button(0, true); Button(0, false); } }
                else if (kind < 60) { var b = P(60) ? 0 : P(85) ? 1 : 2; int x = X(), y = Y(); H($"drag {b} {name} ({x - rc.X},{y - rc.Y}) mods {mods}"); Mods(mods, true); Move(x, y); Button(b, true); var far = P(40); for (int i = R(1, 9); i > 0; i--) { if (P(12)) { x = R(-50, 1650); y = R(-50, 950); } else if (far) { x = X(); y = Y(); } else { x += R(-25, 26); y += R(-25, 26); } Move(Math.Clamp(x, -200, 1800), Math.Clamp(y, -200, 1100)); if (P(25)) Pump(); if (P(4)) { H("key in the drag"); var s = shortcuts[R(0, shortcuts.Count)]; if (!s.ConfigName.Contains("File")) Key(s.Key, s.Mods); } } Button(b, false); Mods(mods, false); }
                else if (kind < 66 && win.TopDialog == null) { // Selects something with the right button and then opens the menu inside of it.
                    int x0 = X(), y0 = Y(), x1 = X(), y1 = Y(); H($"select and menu in {name} ({x0 - rc.X},{y0 - rc.Y})-({x1 - rc.X},{y1 - rc.Y})"); Move(x0, y0); Button(1, true); Move((x0 + x1) / 2, (y0 + y1) / 2); Move(x1, y1); Button(1, false); Pump(); Move((x0 * 2 + x1) / 3, (y0 + y1) / 2); Button(1, true); Button(1, false); Pump(); if (win.IsContextMenuActive) { rc = Rect(win.ContextMenu); Move(X(), Y()); Pump(2); Button(0, true); Button(0, false); if (win.IsContextMenuActive) { rc = Rect(win.ContextMenu); Move(X(), Y()); Button(0, true); Button(0, false); } } }
                else if (kind < 76) { var x = X(); var y = Y(); H($"wheel {name} mods {mods}"); Mods(mods, true); Move(x, y); for (int i = R(1, 5); i > 0; i--) Send(P(80) ? 0x20a : 0x20e, (long)(short)(P(50) ? 120 : -120) << 16, XY(x, y)); Mods(mods, false); }
                else if (kind < 92) { var s = shortcuts[R(0, shortcuts.Count)]; if (s.ConfigName.Contains("File") && P(80)) continue; H($"key {s.ConfigName}"); Key(s.Key, s.Mods); if (s.ConfigName.Contains("Play")) { Pump(R(1, 10)); if (P(70)) fs.StopSong(); } }
                else if (kind < 96) { var k = (Keys)R(32, 97); H($"type {k}"); Key(k, 0); Send(0x102, R(32, 127), IntPtr.Zero); }
                else if (kind < 98) { var n = R(1, 12); var undo = P(60); H(undo ? "undo" : "redo"); for (int i = 0; i < n; i++) if (win.TopDialog == null) { if (undo) fs.UndoRedoManager.Undo(); else fs.UndoRedoManager.Redo(); } }
                else if (win.TopDialog == null) { var n = new[] { 1600, 900, 1000, 600, 420, 320, 1900, 1050 }; var i = R(0, 4) * 2; H($"window {n[i]}x{n[i + 1]}"); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Get(win, "window"), n[i], n[i + 1]); }
                Pump();

                { var tr = ((System.Collections.IEnumerable)Get(fs.UndoRedoManager, "transactions")).Cast<Transaction>().ToList(); var open = tr.Take(Math.Max(0, tr.Count - 1)).Count(t => !t.IsEnded); if (open > openBefore) Console.WriteLine($"*** a change inside of another one ({tr.First(t => !t.IsEnded).Scope})\n    after: {string.Join(" | ", history)}"); openBefore = open; if (tr.Count == 0 && countBefore > 0 && fs.UndoRedoManager == managerBefore) cleared = true; countBefore = tr.Count; managerBefore = fs.UndoRedoManager; }

                if (only == "undo" && win.TopDialog == null && !fs.UndoRedoManager.HasTransactionInProgress && fs.Project == project)
                {
                    var i1 = (int)Get(fs.UndoRedoManager, "index"); var now = Bytes(); if (stable != null && i1 == stableIndex && !now.Skip(4).SequenceEqual(stable.Skip(4)) && !history.Last().StartsWith("undo") && !history.Last().StartsWith("redo")) { if (Deep(FromBytes(stable), FromBytes(now), "", new HashSet<object>(ReferenceEqualityComparer.Instance)) != null) { Console.WriteLine($"*** changed without undo"); Differences(FromBytes(stable), FromBytes(Bytes())); Console.WriteLine($"    after: {string.Join(" | ", history)}"); } }
                    else if (stable != null && i1 > stableIndex) { while ((int)Get(fs.UndoRedoManager, "index") > stableIndex) fs.UndoRedoManager.Undo(); var z = Bytes(); if (!z.Skip(4).SequenceEqual(stable.Skip(4))) { Console.WriteLine($"*** undo doesn't undo it"); Differences(FromBytes(stable), FromBytes(Bytes())); Console.WriteLine($"    after: {string.Join(" | ", history)}"); } while ((int)Get(fs.UndoRedoManager, "index") < i1) fs.UndoRedoManager.Redo(); var y = Bytes(); if (!y.Skip(4).SequenceEqual(now.Skip(4))) { Console.WriteLine($"*** redo doesn't redo it"); Differences(FromBytes(now), FromBytes(Bytes())); Console.WriteLine($"    after: {string.Join(" | ", history)}"); } now = y; }
                    stable = now; stableIndex = i1;
                }
                else if (fs.Project != project) stable = null;

                if (actions % 250 == 0)
                {
                    stable = null; Clean(); if (fs.Project == null || fs.Project != project || fs.UndoRedoManager.HasTransactionInProgress) { if (fs.UndoRedoManager?.HasTransactionInProgress == true) { Console.WriteLine($"*** a change that never ended, after: {string.Join(" | ", history)}"); fs.UndoRedoManager.AbortTransaction(); } Load(); project = fs.Project; original = Bytes(); Change(); continue; }
                    checks++; var a = Bytes(); var f = Path.Combine(folder, "check.fms"); if (!ProjectFileSave(f)) Console.WriteLine("*** the project can't be saved"); var p2 = new ProjectFile().Load(f); if (p2 == null) { Console.WriteLine($"*** the saved project can't be opened, after: {string.Join(" | ", history)}"); File.Copy(f, Path.Combine(folder, $"bad {actions}.fms"), true); } else { var c = ProjectFile.SerializeProject(p2, out _); if (!c.SequenceEqual(a)) { Console.WriteLine($"*** save and load gives something else ({a.Length}, {c.Length} bytes)"); Differences(fs.Project, p2); File.Copy(f, Path.Combine(folder, $"different {actions}.fms"), true); } }
                    if (cleared) { original = Bytes(); cleared = false; while (Undo1()) ; if (true) original = Bytes(); }
                    else if (total == errorsAtLoad) { undone++; for (int i = 0; i < 100000 && Undo1(); i++) ; var z = Bytes(); if (!z.Skip(4).SequenceEqual(original.Skip(4))) { int d = Enumerable.Range(4, Math.Min(z.Length, original.Length) - 4).FirstOrDefault(i => z[i] != original[i], -1); Console.WriteLine($"*** undoing everything isn't the original ({original.Length}, {z.Length} bytes, first difference at {d})"); try { Differences(FromBytes(original), FromBytes(Bytes())); } catch (Exception e) { Console.WriteLine("      " + e.Message); } File.WriteAllBytes(Path.Combine(folder, $"undo {actions}.bin"), z); File.WriteAllBytes(Path.Combine(folder, "original.bin"), original); Load(); project = fs.Project; original = Bytes(); } }
                    if (checks % 6 == 0 || total != errorsAtLoad) { Load(); project = fs.Project; original = Bytes(); cleared = false; } errorsAtLoad = total; Change();
                }
            }
            catch (Exception e) { Console.WriteLine($"*** out of the guard, {lastName}: {e}\n    after: {string.Join(" | ", history)}"); Console.Out.Flush(); Clean(); Load(); project = fs.Project; original = Bytes(); errorsAtLoad = total; }
        }
        bool ProjectFileSave(string f) { var old = fs.Project.Filename; var ok = new ProjectFile().Save(fs.Project, f); fs.Project.Filename = old; return ok; }
        bool Undo1() { var i = (int)Get(fs.UndoRedoManager, "index"); if (i == 0) return false; fs.UndoRedoManager.Undo(); return (int)Get(fs.UndoRedoManager, "index") < i; }
        Console.WriteLine($"  {Path.GetFileNameWithoutExtension(song)}, seed {seed}{(only != null ? ", " + only : "")}: {actions} actions, {total} errors ({found.Count} different), {checks} checks, {undone} times undone to the start"); GC.KeepAlive(timer);
        Console.Out.Flush(); Environment.Exit(0);
    }
}
