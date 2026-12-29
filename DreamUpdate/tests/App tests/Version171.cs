using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection; using System.Threading; using FamiStudio;

partial class Program
{
    // "Hear it on every chip" : each way must give exactly what a song with the same note gives, and the project must not change.
    static void OnChips()
    {
        var p = NewProject(0, out _); p.Vt369Mix = 3; p.Vt32Rate = 1; p.DripGameRate = 1; var cut = speech.Take(speechRate * 3 / 2).ToArray(); var s = p.CreateDPCMSampleFromWavData("Voice", cut, speechRate);
        var before = CrcOf(p); long bad = 0;
        foreach (var pal in new[] { false, true })
        {
            p.PalMode = pal;
            foreach (var way in SampleOnChips.Ways)
            {
                var t = Stopwatch.StartNew(); var w = new SampleOnChips(p, s, way); var size = w.Convert(); var conv = t.ElapsedMilliseconds; t.Restart(); var res = w.Play(); var play = t.ElapsedMilliseconds;
                var q = NewProject(ExpansionType.GetMaskFromValue(way.Expansion), out var song, 4); q.PalMode = pal; q.Vt369Mix = 3; q.Vt32Rate = 1; q.DripGameRate = 1; var qs = q.CreateDPCMSampleFromWavData("Voice", cut, speechRate); var kit = q.CreateInstrument(ExpansionType.None, "K"); kit.MapDPCMSample(C4, qs, 15).Pcm = way.Pcm;
                Put(song, way.ChannelType, 0, 0, "C4", kit, 400); song.InvalidateCumulativePatternCache(); var want = Render(song); var n = Math.Min(res.Length, want.Length); var diff = 0; for (int i = 0; i < n; i++) if (res[i] != want[i]) diff++; if (diff > 0 || res.Length < cut.Length * 44100L / speechRate) bad++;
                Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} {(way.Expansion == 0 ? way.Pcm ? "NES PCM" : "NES DPCM" : ExpansionType.GetLocalizedName(way.Expansion)),-34} {size,6} bytes, converted in {conv,5} ms, played in {play,3} ms, peak {res.Max(x => Math.Abs((int)x)),5}, {diff} of {n} samples different from a song");
            }
        }
        p.PalMode = false; Console.WriteLine($"  {bad} bad ; project {(CrcOf(p) == before ? "unchanged" : "CHANGED")}");
    }

    static uint CrcOf(Project p) { var b = new ProjectSaveBuffer(p); p.Serialize(b); var h = 2166136261u; foreach (var x in b.GetBuffer()) h = (h ^ x) * 16777619; return h; }
}

partial class Program
{
    // The score of "Hear it on every chip" with a voice, a drum, a cymbal and a chord, and with copies of the original that have something wrong.
    static void Closeness(string dir)
    {
        var rnd = new Random(1); const int R = 44100; short[] Make(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(R * sec)).Select(i => (short)Math.Round(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray();
        var ph = 0.0; var hp = 0.0; var last = 0.0; double Noise() { var x = rnd.NextDouble() * 2 - 1; hp = 0.6 * (hp + x - last); last = x; return hp; }
        var sounds = new List<(string, short[], int)> { ("voice", speech.Take(speechRate * 2).ToArray(), speechRate), ("kick", Make(0.35, t => { ph += 2 * Math.PI * (45 + 180 * Math.Exp(-t * 30)) / R; return Math.Sin(ph) * Math.Exp(-t * 9); }), R), ("snare", Make(0.3, t => 0.6 * Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 22) + 0.8 * Noise() * Math.Exp(-t * 16)), R), ("hat", Make(0.12, t => Noise() * Math.Exp(-t * 45)), R), ("chord", Make(1.0, t => 0.3 * Math.Exp(-t * 2) * new[] { 220.0, 277.2, 329.6, 440 }.Sum(f => Math.Sin(2 * Math.PI * f * t) + 0.3 * Math.Sin(4 * Math.PI * f * t))), R) };
        var p = NewProject(0, out _); var samples = sounds.Select(s => p.CreateDPCMSampleFromWavData(s.Item1, s.Item2, s.Item3)).ToArray(); foreach (var s in samples) s.Process();
        Console.WriteLine($"  {"",-34}{string.Join("", sounds.Select(s => $"{s.Item1,8}"))}"); var refs = samples.Select(s => SampleOnChips.GetOriginal(p, s)).ToArray(); var sw = Stopwatch.StartNew(); var ms = 0L;
        foreach (var way in SampleOnChips.Ways)
        {
            var scores = samples.Select((s, i) => { var w = new SampleOnChips(p, s, way); w.Convert(); var x = w.Play(); sw.Restart(); var r = refs[i].GetScore(x, 44100); ms += sw.ElapsedMilliseconds; return r; }).ToArray();
            Console.WriteLine($"  {(way.Expansion == 0 ? way.Pcm ? "NES PCM" : "NES DPCM" : ExpansionType.GetLocalizedName(way.Expansion)),-34}{string.Join("", scores.Select(s => $"{s,8:0}"))}");
        }
        void Same(string n, Func<short[], short[]> f) => Console.WriteLine($"  {n,-34}{string.Join("", samples.Select((s, i) => $"{refs[i].GetScore(f(s.ProcessedPcm16Data), s.ProcessedSampleRate),8:0}"))}");
        Same("the original itself", x => x); Same("half the volume", x => x.Select(y => (short)(y / 2)).ToArray()); Same("40 ms late", x => new short[1325].Concat(x).ToArray()); Same("upside down", x => x.Select(y => (short)-y).ToArray()); Same("backwards", x => x.Reverse().ToArray()); Same("noise", x => Enumerable.Range(0, x.Length).Select(_ => (short)rnd.Next(-9000, 9000)).ToArray()); Same("silence", x => new short[x.Length]);
        Console.WriteLine($"  time of the score : {ms / (double)(samples.Length * SampleOnChips.Ways.Length):0} ms each");
    }
}
