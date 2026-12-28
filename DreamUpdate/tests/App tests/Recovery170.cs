using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using FamiStudio;

// What happens with the song when the app dies. In a window that is never on the screen, with its own settings folder :
//   recover1 <song.fms>  changes the song, waits for the copy and the process kills itself, without saving
//   recover2 <song.fms>  opens the app again and says yes : the change is there, the file of the song wasn't touched
//   recover3             closes well and opens again : there is nothing to recover
//   lockedfile <song>    exports a WAV over a file that another program has open, and saves the song over one too
//   selectionmenu <song> the menu that made 1.6.0 and 1.6.1 crash, with its picture
partial class Program
{
    static FamiStudio.FamiStudio app; static FamiStudioWindow appWin; static List<string> asked = new(); const BindingFlags AnyField = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static object GetField(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, AnyField); if (f != null) return f.GetValue(o); } throw new Exception(n); }
    static object CallMethod(object o, string n, params object[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) { var m = t.GetMethods(AnyField).FirstOrDefault(x => x.Name == n && x.GetParameters().Length == a.Length); if (m != null) return m.Invoke(o, a); } throw new Exception(n); }
    static string ShortHash(byte[] b) => Convert.ToHexString(SHA256.HashData(b))[..16];
    static string SongHash() => ShortHash(ProjectFile.SerializeProject(app.Project, out _).Skip(4).ToArray());

    static void StartApp(string file, DialogResult yesNo)
    {
        Unattended.Enabled = true; Unattended.CreateAudioStream = (r, s) => new SilentStream(s); Unattended.AnswerMessage = (t, b) => { asked.Add(t.Replace("\n", " ")); return b == MessageBoxButtons.OK ? DialogResult.OK : yesNo; };
        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var (n, v) in new (string, object)[] { ("ShowTutorial", false), ("CheckUpdates", false), ("OpenLastProjectOnStart", false), ("AutoSaveCopy", true) }) set.GetField(n).SetValue(null, v);
        GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); app = new FamiStudio.FamiStudio(); appWin = FamiStudioWindow.CreateWindow(app); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)GetField(appWin, "window"), 1600, 900); app.Initialize(appWin, file); GLFWDotNet.GLFW.glfwSwapInterval(0); CallMethod(app, "InitializeCrashRecovery");
    }
    static void RunFor(double seconds) { var sw = Stopwatch.StartNew(); do { appWin.RunEventLoop(false); Thread.Sleep(5); } while (sw.Elapsed.TotalSeconds < seconds); }
    static string SettingsFolder => Environment.GetEnvironmentVariable("FAMICLONESTUDIO_SETTINGS");
    static string[] Files(string sub) { var d = Path.Combine(SettingsFolder, sub); return Directory.Exists(d) ? Directory.GetFiles(d).Select(Path.GetFileName).ToArray() : new string[0]; }

    static void Recover(int step, string song)
    {
        if (step == 1)
        {
            StartApp(song, DialogResult.No); Console.WriteLine($"  file of the song {ShortHash(File.ReadAllBytes(song))}");
            app.UndoRedoManager.BeginTransaction(TransactionScope.ProjectNoDPCMSamples); app.Project.Author = "Changed before the crash"; app.UndoRedoManager.EndTransaction();
            var sw = Stopwatch.StartNew(); ProjectFile.SerializeProject(app.Project, out _); Console.WriteLine($"  taking the picture of the song : {sw.ElapsedMilliseconds} ms");
            var wait = Stopwatch.StartNew(); while (!Files("Recovery").Any(f => f.EndsWith(".fms")) && wait.Elapsed.TotalSeconds < 20) RunFor(0.1); Console.WriteLine($"  copy after {wait.Elapsed.TotalSeconds:F1} s : {string.Join(", ", Files("Recovery").Select(Path.GetExtension))}"); RunFor(1);
            Console.WriteLine($"  song before dying {SongHash()}"); Console.Out.Flush(); Process.GetCurrentProcess().Kill();
        }
        if (step == 2)
        {
            StartApp("", DialogResult.Yes); RunFor(1); Console.WriteLine($"  asked : {string.Join(" / ", asked)}"); Console.WriteLine($"  song after opening {SongHash()}, author \"{app.Project.Author}\", needs saving {app.UndoRedoManager.NeedsSaving}, same file {app.Project.Filename == song}"); Console.WriteLine($"  file of the song {ShortHash(File.ReadAllBytes(song))}");
            Console.WriteLine($"  kept with the automatic saves : {string.Join(", ", Files("AutoSaves").Where(f => f.StartsWith("Recovered")).Select(f => f[..Math.Min(24, f.Length)] + "..."))}");
            asked.Clear(); Unattended.AnswerMessage = (t, b) => { asked.Add(t); return DialogResult.No; }; bool closed = false; app.TryClosingAsync(() => closed = true); Console.WriteLine($"  closed {closed}, asked about saving {asked.Count == 1}, left in the folder : {Files("Recovery").Length} files");
        }
        if (step == 3) { StartApp("", DialogResult.Yes); RunFor(1); Console.WriteLine($"  asked {asked.Count} times (0 is right), files {string.Join(", ", Files("Recovery").Select(Path.GetExtension))}"); app.TryClosingAsync(() => { }); Console.WriteLine($"  after closing : {Files("Recovery").Length} files"); }
        Console.Out.Flush(); Environment.Exit(0);
    }

    static void LockedFile(string song)
    {
        var copy = Path.GetFullPath("locked song.fms"); File.Copy(song, copy, true); StartApp(copy, DialogResult.No); var wav = Path.GetFullPath("locked.wav"); File.WriteAllText(wav, "x"); string text = null; int closes = 0; var hwnd = appWin.Handle;
        // Reads the text of the export window and closes it.
        TimerFn timer = (h, m, id, t) => { var d = appWin.TopDialog; if (d == null || d.GetType().Name.Contains("Multi")) return; void Look(Container c) { foreach (var k in c.Controls) { if (k is LogTextBox) foreach (var l in (System.Collections.IEnumerable)GetField(k, "lines")) text += l + " / "; if (k is Container kc) Look(kc); } } if (closes++ > 5) { Look(d); d.Close(DialogResult.Cancel); } }; SetTimer(hwnd, (IntPtr)78, 100, timer);
        Unattended.AnswerFile = (title, ext, save) => new[] { wav };
        using (new FileStream(wav, FileMode.Open, FileAccess.Read, FileShare.Read)) { app.Export(); RunFor(0.3); appWin.TopDialog.Close(DialogResult.OK); RunFor(1); } Console.WriteLine($"  exporting a WAV over an open file : {text}, errors caught {CrashGuard.RecentErrors}");
        text = null; closes = 0; app.Export(); RunFor(0.3); appWin.TopDialog.Close(DialogResult.OK); RunFor(1); Console.WriteLine($"  the same with the file closed : {new FileInfo(wav).Length} bytes, {text}");
        var before = ShortHash(File.ReadAllBytes(copy)); app.UndoRedoManager.BeginTransaction(TransactionScope.ProjectNoDPCMSamples); app.Project.Author = "New"; app.UndoRedoManager.EndTransaction();
        using (new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read)) app.SaveProjectAsync(); Console.WriteLine($"  saving over an open file : needs saving {app.UndoRedoManager.NeedsSaving}, the file is the same {ShortHash(File.ReadAllBytes(copy)) == before}, left over {File.Exists(copy + ".saving")}");
        app.SaveProjectAsync(); Console.WriteLine($"  the same with the file closed : needs saving {app.UndoRedoManager.NeedsSaving}, changed {ShortHash(File.ReadAllBytes(copy)) != before}, opens {new ProjectFile().Load(copy)?.Author == "New"}");
        File.SetAttributes(copy, FileAttributes.ReadOnly); app.UndoRedoManager.BeginTransaction(TransactionScope.ProjectNoDPCMSamples); app.Project.Author = "Third"; app.UndoRedoManager.EndTransaction(); app.SaveProjectAsync(); Console.WriteLine($"  read-only file : needs saving {app.UndoRedoManager.NeedsSaving}, author in the file {new ProjectFile().Load(copy)?.Author}"); File.SetAttributes(copy, FileAttributes.Normal);
        Console.Out.Flush(); Environment.Exit(0);
    }

    static unsafe void SelectionMenu(string song)
    {
        StartApp(song, DialogResult.No); IntPtr XY(int x, int y) => (IntPtr)((y << 16) | (x & 0xffff)); void M(int m, int x, int y) => SendMessage(appWin.Handle, m, IntPtr.Zero, XY(x, y));
        app.StartEditChannel(0, 0); RunFor(0.3); var pr = appWin.PianoRoll; var p = pr.WindowPosition; int x0 = p.X + 200, x1 = p.X + 620, y = p.Y + pr.Height / 2;
        M(0x200, x0, y); M(0x204, x0, y); for (int i = 0; i <= 10; i++) M(0x200, x0 + (x1 - x0) * i / 10, y + i); M(0x205, x1, y + 10); RunFor(0.2); M(0x200, (x0 + x1) / 2, y); M(0x204, 0, 0); M(0x204, (x0 + x1) / 2, y); M(0x205, (x0 + x1) / 2, y); RunFor(0.6);
        Console.WriteLine($"  menu open {appWin.IsContextMenuActive}, errors {CrashGuard.RecentErrors}"); var g = (Graphics)GetField(appWin, "graphics"); var c = (FamiStudioContainer)GetField(appWin, "container"); int w = appWin.Width, h = appWin.Height; g.BeginDrawFrame(new Rectangle(0, 0, w, h), true, Theme.DarkGreyColor2); c.Render(g); g.EndDrawFrame(); var px = new byte[w * h * 4]; fixed (byte* q = px) GL.ReadPixels(0, 0, w, h, GL.Rgba, GL.UnsignedByte, new IntPtr(q));
        using (var bw = new BinaryWriter(File.Create("menu.rgba"))) { bw.Write(w); bw.Write(h); bw.Write(px); } Console.Out.Flush(); Environment.Exit(0);
    }
}
