using System;
using System.IO;
using System.Linq;
using FamiStudio;

// The interface of the new things of 1.7.0, in a window that is never on the screen : "ui170 <song.fms>".
partial class Program
{
    static void Ui170(string song)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        System.Reflection.FieldInfo Fi(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f; } throw new Exception(n); }
        object Get(object o, string n) => Fi(o, n).GetValue(o);
        object Call(object o, string n, params object[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) { var m = t.GetMethods(BF).FirstOrDefault(x => x.Name == n && x.GetParameters().Length == a.Length); if (m != null) return m.Invoke(o, a); } throw new Exception(n); }
        object New(string type, params object[] a) { var c0 = Asm.GetType("FamiStudio." + type).GetConstructors(BF).First(c => c.GetParameters().Length >= a.Length); return c0.Invoke(a.Concat(c0.GetParameters().Skip(a.Length).Select(p => p.DefaultValue is DBNull ? null : p.DefaultValue)).ToArray()); }
        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var n in new[] { "ShowTutorial", "CheckUpdates" }) set.GetField(n).SetValue(null, false);
        var fs = new FamiStudio.FamiStudio(); GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Get(win, "window"), 1920, 1057); fs.Initialize(win, song);
        var g = (Graphics)Get(win, "graphics"); var c = (FamiStudioContainer)Get(win, "container"); var dir = Path.GetFullPath("ui"); Directory.CreateDirectory(dir); var ex = win.ProjectExplorer;
        unsafe void Shot(string name)
        {
            for (int i = 0; i < 40; i++) win.RunEventLoop(true); var w = win.Width; var h = win.Height; g.BeginDrawFrame(new Rectangle(0, 0, w, h), true, Theme.DarkGreyColor2); c.Render(g); g.EndDrawFrame(); var px = new byte[w * h * 4]; fixed (byte* p = px) GL.ReadPixels(0, 0, w, h, GL.Rgba, GL.UnsignedByte, new IntPtr(p));
            using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, name + ".rgba")))) { bw.Write(w); bw.Write(h); bw.Write(px); } win.MarkDirty(); Console.WriteLine($"  picture {name}");
        }
        void Close() { while (win.TopDialog != null) win.PopDialog(win.TopDialog); }
        void Tab(int t) { var f = Fi(ex, "selectedTab"); f.SetValue(ex, Enum.ToObject(f.FieldType, t)); Call(ex, "RecreateAllControls"); }
        try
        {
            var inst = fs.Project.Instruments.FirstOrDefault(i => i.IsPolyDpcm);
            if (inst != null) { fs.StartEditInstrument(inst, EnvelopeType.FdsWaveform); Shot("wave"); fs.StartEditInstrument(inst, EnvelopeType.WaveformRepeat); Shot("repeat"); }
            Call(Get(c, "pianoRoll"), "StartEditChannel", fs.Project.UsesPolyDpcmExpansion ? fs.SelectedSong.GetChannelByType(ChannelType.PolyDpcm1).Index : 0, 0); Shot("notes");
            for (int i = 0; i < 25 && fs.Project.UsesPolyDpcmExpansion; i++) { if (i == 0) fs.PlaySong(); System.Threading.Thread.Sleep(20); win.RunEventLoop(true); }
            Tab(1); Shot("registers"); var mc = (Container)Get(ex, "mainContainer"); mc.ScrollY = 700; Shot("registers2"); fs.StopSong(); Tab(0);
            Call(ex, "EditProjectProperties"); { var d = (MultiPropertyDialog)win.TopDialog; Shot("info"); Call(d, "SetSelectedTab", 1); Shot("expansion"); var pg = d.GetPropertyPage(1); var grid = Get(((System.Collections.IList)Get(pg, "properties"))[0], "control") as Grid; grid.ScrollToRow(ExpansionType.DisplayOrder.ToList().IndexOf(ExpansionType.PolyDpcm)); Shot("expansion2"); Call(d, "SetSelectedTab", 2); Shot("mixer"); } Close();
            { var d = New("ExportDialog", win); Call(d, "ShowDialogAsync"); Call(Get(d, "dialog"), "SetSelectedTab", 3); Shot("export_rom"); Close(); }
            { var ab = New("AboutDialog", win); Call(ab, "ShowDialogAsync"); Shot("about"); Close(); }
        }
        catch (Exception e) { Console.WriteLine(e); }
        Console.Out.Flush(); Environment.Exit(0); // On purpose, to never save the settings of the user.
    }
}
