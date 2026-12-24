using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FamiStudio;

// The interface of the new things of 1.6.0, in a window that is never on the screen : "ui160 <song.fms> <songs.nsf>".
partial class Program
{
    static void Ui160(string song, string nsf)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        System.Reflection.FieldInfo Fi(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f; } throw new Exception(n); }
        object Get(object o, string n) => Fi(o, n).GetValue(o);
        object Call(object o, string n, params object[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) { var m = t.GetMethods(BF).FirstOrDefault(x => x.Name == n && x.GetParameters().Length == a.Length); if (m != null) return m.Invoke(o, a); } throw new Exception(n); }
        object New(string type, params object[] a) => Asm.GetType("FamiStudio." + type).GetConstructors(BF).First(c => c.GetParameters().Length >= a.Length).Invoke(a.Concat(Asm.GetType("FamiStudio." + type).GetConstructors(BF).First(c => c.GetParameters().Length >= a.Length).GetParameters().Skip(a.Length).Select(p => p.DefaultValue is DBNull ? null : p.DefaultValue)).ToArray());
        Init.InitializeBaseSystems(false); var set = Asm.GetType("FamiStudio.Settings"); foreach (var n in new[] { "ShowTutorial", "CheckUpdates" }) set.GetField(n).SetValue(null, false);
        var fs = new FamiStudio.FamiStudio(); GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Get(win, "window"), 1920, 1057); fs.Initialize(win, song);
        var g = (Graphics)Get(win, "graphics"); var c = (FamiStudioContainer)Get(win, "container"); var dir = Path.Combine(Out, "ui"); Directory.CreateDirectory(dir); var ex = win.ProjectExplorer; var sq = Get(c, "sequencer");
        unsafe void Shot(string name)
        {
            for (int i = 0; i < 40; i++) win.RunEventLoop(true); var w = win.Width; var h = win.Height; g.BeginDrawFrame(new Rectangle(0, 0, w, h), true, Theme.DarkGreyColor2); c.Render(g); g.EndDrawFrame(); var px = new byte[w * h * 4]; fixed (byte* p = px) GL.ReadPixels(0, 0, w, h, GL.Rgba, GL.UnsignedByte, new IntPtr(p));
            using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, "v160_" + name + ".rgba")))) { bw.Write(w); bw.Write(h); bw.Write(px); } win.MarkDirty(); Console.WriteLine($"  picture {name}");
        }
        void Close() { while (win.TopDialog != null) win.PopDialog(win.TopDialog); }
        PropertyPage Props(object dlg) => (PropertyPage)((PropertyDialog)Get(dlg, "dialog")).Properties;
        object Click(int button) { var ctx = typeof(PointerEventArgs); return Activator.CreateInstance(ctx, ctx.GetConstructors()[0].GetParameters().Select((q, i) => i == 0 ? button : i < 3 ? 300 : q.HasDefaultValue ? q.DefaultValue : Activator.CreateInstance(q.ParameterType)).ToArray()); }
        try
        {
            // Stretching a selection : 4 notes of a beat with a release, a volume and a stop note, over the border of 2 patterns.
            {
                var pr = Get(c, "pianoRoll"); var sg = fs.SelectedSong; Channel Ch() => fs.SelectedSong.Channels[0]; var inst = fs.Project.Instruments.First(i => Ch().SupportsInstrument(i)); var B = sg.BeatLength; var L = sg.GetPatternLength(0); if (sg.Length < 4) sg.SetLength(4); for (int i = 0; i < sg.Length; i++) Ch().PatternInstances[i] = null;
                int at = L - 2 * B; void Put(int t, Action<Note> f) { var loc = sg.AbsoluteNoteIndexToNoteLocation(t); var pt = Ch().PatternInstances[loc.PatternIndex] ?? Ch().CreatePatternAndInstance(loc.PatternIndex); f(pt.GetOrCreateNoteAt(loc.NoteIndex)); }
                for (int i = 0; i < 4; i++) { var k = i; Put(at + i * B, n => { n.Value = (byte)(49 + k); n.Instrument = inst; n.Duration = B; n.Release = B / 2; if (k == 2) n.Volume = 7; }); } Ch().InvalidateCumulativePatternCache(); sg.UpdatePatternStartNotes();
                string Notes() { var o = new List<string>(); for (int t = 0; t < sg.GetPatternStartAbsoluteNoteIndex(sg.Length); t++) { var loc = fs.SelectedSong.AbsoluteNoteIndexToNoteLocation(t); if (Ch().PatternInstances[loc.PatternIndex] is Pattern q && q.Notes.TryGetValue(loc.NoteIndex, out var n) && !n.IsEmpty) o.Add($"{(t - at) / (double)B:0.##}:{n.Value - 48}({n.Duration / (double)B:0.##},{n.Release / (double)B:0.##}{(n.HasVolume ? ",v" + n.Volume : "")})"); } return string.Join(" ", o); }
                Call(pr, "StartEditChannel", 0, 0); var before = Notes(); Console.WriteLine($"  beat of {B}: {before}");
                void Try(int num, int den, int beats, string want) { Call(pr, "SetSelection", at, at + beats * B - 1); Call(pr, "StretchSelection", num, den); var got = Notes(); var sel = $"{((int)Get(pr, "selectionMin") - at) / (double)B:0.##} to {((int)Get(pr, "selectionMax") + 1 - at) / (double)B:0.##}"; fs.UndoRedoManager.Undo(); Console.WriteLine($"  x {num}/{den}, {beats} beats selected : {got}, selected {sel} : {(got == want ? "OK" : "WRONG, it should be " + want)}, undo {(Notes() == before ? "OK" : "WRONG " + Notes())}"); }
                Try(1, 2, 4, "0:1(0.5,0.25) 0.5:2(0.5,0.25) 1:3(0.5,0.25,v7) 1.5:4(0.5,0.25)".Replace('.', System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator[0]));
                Try(2, 1, 4, "0:1(2,1) 2:2(2,1) 4:3(2,1,v7) 6:4(2,1)"); Try(2, 1, 2, "0:1(2,1) 2:2(2,1)"); Try(1, 4, 1, "0:1(0.25,0.13) 1:2(1,0.5) 2:3(1,0.5,v7) 3:4(1,0.5)".Replace('.', System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator[0]));
                { Call(pr, "SetSelection", at, at + 4 * B - 1); Call(pr, "StretchSelection", 4, 1); Console.WriteLine($"  x 4 : {Notes()} (the song ends at {(sg.GetPatternStartAbsoluteNoteIndex(sg.Length) - at) / (double)B:0.##})"); fs.UndoRedoManager.Undo(); }
                foreach (var hidden in new[] { "ClearSelection" }) Call(pr, hidden); Put(at, n => { n.Value = 96; n.Volume = 9; n.FinePitch = 5; n.VibratoDepth = 3; n.VibratoSpeed = 4; }); Ch().InvalidateCumulativePatternCache(); Fi(pr, "scrollY").SetValue(pr, 0); Fi(pr, "scrollX").SetValue(pr, 0); Call(pr, "ClampScroll"); Shot("top"); foreach (var y in new[] { 30, 60, 75, 90 }) { var a = new object[] { 200, (int)Get(pr, "headerAndEffectSizeY") + y, null, null, false }; pr.GetType().GetMethods(BF).First(m => m.Name == "GetLocationForCoord").Invoke(pr, a); Console.WriteLine($"  {y} pixels under the header : note {a[3]}, margin {Call(pr, "IsInTopMargin", a[1])}"); }
            }
            Call(ex, "Instrument_PointerUp", Click(PointerEventArgs.ButtonRight), fs.Project.Instruments[0], -1); Shot("menu_instrument"); win.HideContextMenu();
            { bool shown = false; for (int y = 0; y < 400 && !shown; y += 6) shown = (bool)Call(sq, "HandleContextMenuChannelName", 40, y); Console.WriteLine($"  menu of a channel : {shown}"); Shot("menu_channel"); win.HideContextMenu(); }
            { var d = New("PanningDialog", win, fs.SelectedSong); Call(d, "ShowDialogAsync"); Shot("panning"); Close(); }
            fs.Project.DuplicateSong(fs.SelectedSong); { var d = New("ExportDialog", win); Call(d, "ShowDialogAsync"); Shot("export"); var page = ((MultiPropertyDialog)Get(d, "dialog")).GetPropertyPage(0); page.SetDropDownListIndex(0, fs.Project.Songs.Count); for (int i = 0; i < 3; i++) win.RunEventLoop(true); Console.WriteLine($"  export, songs : {page.GetPropertyValue<string>(0)}"); Shot("export_all"); Close(); }
            {
                Project got = null; bool done = false; Action<Project> cb = p => { got = p; done = true; }; var names = NsfFile.GetSongNamesAndDurations(nsf, out var dur); var d = New("NsfImportDialog", win, nsf); Call(d, "ShowDialogAsync", win, cb); var pg = Props(d); Shot("nsf_one");
                var one = pg.GetPropertyValue<int>(1); pg.UpdateCheckBoxList(0, names.Select((x, i) => i < 2).ToArray()); Call(d, "UpdateSongDuration"); Shot("nsf_two"); var dlg = win.TopDialog; Console.WriteLine($"  import, duration of the first song {one} s, it is {dur[0]} s"); Call(dlg, "Close", DialogResult.OK); for (int i = 0; i < 5; i++) win.RunEventLoop(true);
                Console.WriteLine($"  import of 2 songs : done {done}, {(got == null ? "nothing" : string.Join(", ", got.Songs.Select(s => $"{s.Name} ({s.Length} patterns)")))}"); Close();
            }
            Call(ex, "EditProjectProperties"); { var d = (MultiPropertyDialog)win.TopDialog; Call(d, "SetSelectedTab", 1); Shot("expansion"); } Close();
            { var f = Fi(ex, "selectedTab"); f.SetValue(ex, Enum.ToObject(f.FieldType, 1)); Call(ex, "RecreateAllControls"); var mc = (Container)Get(ex, "mainContainer"); for (int i = 0; i < 5; i++) win.RunEventLoop(true); mc.ScrollY = mc.Controls.Max(q => q.Bottom) - mc.Height; Shot("registers_end"); }
        }
        catch (Exception e) { Console.WriteLine(e); }
        Console.Out.Flush(); Environment.Exit(0); // On purpose, to never save the settings of the user.
    }
}
