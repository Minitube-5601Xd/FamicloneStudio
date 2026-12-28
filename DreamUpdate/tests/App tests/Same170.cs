using System; using System.IO; using System.Linq;
using FamiStudio;

// Does a song always sound the same? Each channel is played, stopped in 4 other places, and played again. "same <part of the name>".
partial class Program
{
    static void SameTwice(string which)
    {
        if (Environment.GetEnvironmentVariable("BEFORE") is string before) // Songs that are played before, "Basement,Daisy".
        {
            var q = LoadDemo(File.Exists(which) ? which : DemoFiles().First(f => Path.GetFileName(f).Contains(which))); var s = q.Songs[0]; var mid = Enumerable.Repeat(50, s.Channels.Length).ToArray(); var clean = PlayPreview(s, mid, 300);
            foreach (var other in before.Split(','))
            {
                if (other == "export") { ExportStereo(s, mid.Select((v, i) => i % 2 * 100).ToArray(), 2); for (int i = 0; i < 3; i++) Console.WriteLine($"  after an export, time {i + 1} : {Diff(clean, PlayPreview(s, mid, 300))}"); continue; }
                var o = LoadDemo(DemoFiles().First(f => Path.GetFileName(f).Contains(other))); var os = o.Songs[0]; PlayPreview(os, Enumerable.Repeat(50, os.Channels.Length).ToArray(), 200);
                for (int i = 0; i < 3; i++) Console.WriteLine($"  after {other}, time {i + 1} : {Diff(clean, PlayPreview(s, mid, 300))}");
                for (int c = 0; c < s.Channels.Length; c++) { PlayPreview(os, Enumerable.Repeat(50, os.Channels.Length).ToArray(), 200); var x = PlayPreview(s, mid, 300, mask: 1L << c); var y = PlayPreview(s, mid, 300, mask: 1L << c); Console.WriteLine($"    {ChannelType.InternalNames[s.Channels[c].Type],-14} first and second : {Diff(x, y)}"); }
            }
            return;
        }

        if (Environment.GetEnvironmentVariable("STEPS") is string steps) // e : export, o : option off, c : center, f : 4 places.
        {
            var q = LoadDemo(File.Exists(which) ? which : DemoFiles().First(f => Path.GetFileName(f).Contains(which))); var s = q.Songs[0]; var mid = Enumerable.Repeat(50, s.Channels.Length).ToArray(); var rnd = new Random(160); var four = mid.Select(_ => new[] { 0, 30, 50, 100 }[rnd.Next(4)]).ToArray(); var mask = long.Parse(Environment.GetEnvironmentVariable("MASK") ?? "-1"); short[] clean = null;
            foreach (var x in steps)
            {
                if (x == 'e') { ExportStereo(s, four, 8, mask); continue; }
                if (x == 'f') { PlayPreview(s, four, 480, mask: mask); continue; }
                var a = PlayPreview(s, mid, 300, x == 'c', mask: mask); if (x == 'o') a = a.SelectMany(v => new[] { v, v }).ToArray(); clean ??= a; var first = Enumerable.Range(0, a.Length).FirstOrDefault(i => a[i] != clean[i], -1); Console.WriteLine($"  {steps} {x} {mask,3} : {Diff(clean, a)}" + (first < 0 ? "" : $", from frame {first / 2 / 733.75:0.0}"));
            }
            return;
        }

        var p = LoadDemo(File.Exists(which) ? which : DemoFiles().First(f => Path.GetFileName(f).Contains(which))); var song = p.Songs[0]; var n = song.Channels.Length; var center = Enumerable.Repeat(50, n).ToArray();
        Console.WriteLine($"  {which} : " + string.Join(" ", song.Channels.Select(c => ChannelType.InternalNames[c.Type])));
        void Try(string name, long mask)
        {
            foreach (var k in n > 64 ? new[] { 133 } : new[] { 7, 60, 133, 301 })
            {
            var a = PlayPreview(song, center, n > 64 ? 120 : 300, mask: mask); PlayPreview(song, center, k, mask: mask, start: k); var b = PlayPreview(song, center, n > 64 ? 120 : 300, mask: mask); var first = Enumerable.Range(0, Math.Min(a.Length, b.Length)).FirstOrDefault(i => a[i] != b[i], -1);
            Console.WriteLine($"  {name,-16} {k,3} : {Diff(a, b)}" + (first < 0 ? "" : $", from {first / 2 / 44100.0:0.000} s (frame {first / 2 / 733.75:0.0})"));
            }
        }
        // "PART=1/4" : only a part of the channels, to run several at once.
        var part = (Environment.GetEnvironmentVariable("PART") ?? "0/1").Split('/').Select(int.Parse).ToArray(); if (part[0] == 0) Try("everything", -1);
        for (int c = 0; c < n; c++) if (c % part[1] == part[0]) Try(ChannelType.InternalNames[song.Channels[c].Type], c < 63 ? 1L << c : 0);
    }
}
