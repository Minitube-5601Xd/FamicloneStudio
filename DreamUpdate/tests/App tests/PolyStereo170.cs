using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using FamiStudio;

// The voices of the DPCM polyphony in stereo : "polystereo".
partial class Program
{
    static void PolyStereo()
    {
        var p = LoadDemo(DemoFiles().First(f => f.Contains("Basement"))); var song = p.Songs[0]; var n = song.Channels.Length; Console.WriteLine("  " + string.Join(" ", song.Channels.Select(c => ChannelType.InternalNames[c.Type])));
        void Try(string name, int[] pan, long mask = -1)
        {
            var a = PlayPreview(song, pan, 300, mask: mask); var b = ExportStereo(song, pan, 5, mask); Console.WriteLine($"  {name,-34} {string.Join(",", pan)} : {Diff(a, b)}, peak {a.Max(v => Math.Abs((int)v))} and {b.Max(v => Math.Abs((int)v))}");
            if (Environment.GetEnvironmentVariable("PSDUMP") is string d) { File.WriteAllBytes($"{d}/{name}.app.raw", MemoryMarshal.AsBytes(a.AsSpan()).ToArray()); File.WriteAllBytes($"{d}/{name}.exp.raw", MemoryMarshal.AsBytes(b.AsSpan()).ToArray()); }
        }
        int[] Pan(Func<int, int> f) => Enumerable.Range(0, n).Select(f).ToArray(); bool Poly(int i) => song.Channels[i].Type == ChannelType.Dpcm || song.Channels[i].Type >= ChannelType.PolyDpcm1 && song.Channels[i].Type <= ChannelType.PolyDpcm1 + 2;
        Try("polyphony left, rest right", Pan(i => Poly(i) ? 0 : 100)); Try("only the polyphony, one place", Pan(i => Poly(i) ? 0 : 100), Enumerable.Range(0, n).Where(Poly).Sum(i => 1L << i)); Try("only the rest, one place", Pan(i => Poly(i) ? 0 : 100), Enumerable.Range(0, n).Where(i => !Poly(i)).Sum(i => 1L << i));
        Try("each voice in its place", Pan(i => Poly(i) ? i * 12 : 50)); for (int c = 0; c < n; c++) Try("alone " + ChannelType.InternalNames[song.Channels[c].Type], Pan(i => i == c ? 0 : 100), 1L << c);
    }

    // Where does the difference between the app and the export come from in the other songs? "stereotnd <part of the name>".
    static void StereoTnd(string which)
    {
        var p = LoadDemo(DemoFiles().First(f => f.Contains(which))); var song = p.Songs[0]; var n = song.Channels.Length; Console.WriteLine($"  {which} : " + string.Join(" ", song.Channels.Select(c => ChannelType.InternalNames[c.Type])));
        void Try(string name, int[] pan, long mask = -1) => Console.WriteLine($"  {name,-44} : {Diff(PlayPreview(song, pan, 480, mask: mask), ExportStereo(song, pan, 8, mask))}");
        int[] Pan(Func<int, int> f) => Enumerable.Range(0, n).Select(f).ToArray();
        Try("2 places, even and odd", Pan(i => i % 2 * 100)); Try("triangle, noise and DPCM apart", Pan(i => i < 2 ? 50 : i < 5 ? new[] { 0, 30, 100 }[i - 2] : 50)); Try("triangle, noise and DPCM together, rest away", Pan(i => i >= 2 && i < 5 ? 0 : 100));
        Try("triangle and noise together", Pan(i => i == 2 || i == 3 ? 0 : i == 4 ? 30 : 100)); Try("triangle and DPCM together", Pan(i => i == 2 || i == 4 ? 0 : i == 3 ? 30 : 100)); Try("noise and DPCM together", Pan(i => i == 3 || i == 4 ? 0 : i == 2 ? 30 : 100));
        for (int c = 0; c < n; c++) Try("alone " + ChannelType.InternalNames[song.Channels[c].Type], Pan(i => i == c ? 0 : 100), 1L << c);
    }
}
