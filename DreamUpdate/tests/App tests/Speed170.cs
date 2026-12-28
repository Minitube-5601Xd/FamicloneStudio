using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection;
using FamiStudio;

// How long do the usual things take in a big song? "slow <song.fms>".
partial class Program
{
    static void SlowThings(string song)
    {
        var sw = Stopwatch.StartNew(); StartApp(song, DialogResult.No); Console.WriteLine($"  start and open      {sw.ElapsedMilliseconds,6} ms"); RunFor(1);
        void Time(string name, Action a, int times = 5) { var t = new double[times]; for (int i = 0; i < times; i++) { sw.Restart(); a(); t[i] = sw.Elapsed.TotalMilliseconds; } Console.WriteLine($"  {name,-19} {t.OrderBy(v => v).ElementAt(times / 2),8:F1} ms, worst {t.Max():F1}"); }
        if (Environment.GetEnvironmentVariable("SAMPLES") != null)
        {
            // Every sample as each channel needs it, one by one.
            var pl = new SongPlayer(new SilentStream(false), false, 44100, false, 0); var load = typeof(BasePlayer).GetMethod("LoadChipOptions", BindingFlags.NonPublic | BindingFlags.Instance); load.Invoke(pl, new object[] { app.Project });
            var done = new System.Collections.Generic.HashSet<(int, DPCMSample, int, bool)>(); foreach (var g in app.SelectedSong.Channels.Where(c => c.IsAdpcmChannel).GroupBy(c => c.IsVt369Channel ? ChannelType.Vt369Adpcm1 : c.IsDripGameChannel ? ChannelType.DripGamePcm1 : c.Type))
            {
                int k = 0; double sec = 0, ms = 0; foreach (var c in g) foreach (var pt in c.Patterns) foreach (var nt in pt.Notes.Values) { var m = nt.IsMusical && nt.Instrument != null ? nt.Instrument.GetDPCMMapping(nt.Value) : null; if (m?.Sample == null || !done.Add((g.Key, m.Sample, m.Pitch, m.Loop))) continue; sw.Restart(); pl.GetChipSample(g.Key, m.Sample, m.Pitch, m.Loop, out _); ms += sw.Elapsed.TotalMilliseconds; k++; sec += ((short[])typeof(DPCMSample).GetField("processedPcm16Data", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(m.Sample)).Length / 33143.9; }
                Console.WriteLine($"  {ChannelType.InternalNames[g.Key],-16} {k,4} conversions, {sec,6:F1} s of sound at full speed, {ms,8:F0} ms, {ms / Math.Max(sec, 0.01),6:F0} ms per second");
            }
            return;
        }
        Time("first play", () => { app.PlaySong(); app.StopSong(); }, 1);
        var u = app.UndoRedoManager; var s = app.SelectedSong; var n = 0;
        Time("load the file", () => new ProjectFile().Load(song), 3); Time("copy the project", () => app.Project.DeepClone(), 3);
        Time("change a note", () => { var p = s.Channels[0].PatternInstances[0]; if (p == null) return; u.BeginTransaction(TransactionScope.Pattern, p.Id); var note = p.GetOrCreateNoteAt(n++ % 16); note.Volume = (byte)(n % 15); u.EndTransaction(); });
        Time("undo a note", () => u.Undo(), 3); Time("redo a note", () => u.Redo(), 3);
        Time("change the project", () => { u.BeginTransaction(TransactionScope.ProjectNoDPCMSamples); app.Project.Author = "a" + n++; u.EndTransaction(); });
        Time("undo the project", () => u.Undo(), 3); Time("redo the project", () => u.Redo(), 3);
        Time("change everything", () => { u.BeginTransaction(TransactionScope.Project); app.Project.Author = "a" + n++; u.EndTransaction(); });
        Time("undo everything", () => u.Undo(), 3); Time("redo everything", () => u.Redo(), 3);
        Time("draw", () => RunFor(0.0), 5); Time("play", () => { app.PlaySong(); app.StopSong(); }, 5); Time("save", () => ProjectFile.SerializeProject(app.Project, out _), 5);
    }
}
