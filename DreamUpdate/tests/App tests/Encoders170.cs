using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Cryptography;
using FamiStudio;

// Is what the converters give still the same, byte by byte, after making them faster? "encoders <list.txt> <song.fms>..." writes a line for each
// chip and sample. Run it with the app before and after the change, and compare the two lists. PART=i/n does one part of the work.
partial class Program
{
    static void EncodersTest(string[] args)
    {
        Init.InitializeBaseSystems(true);
        var field = typeof(DPCMSample).GetField("processedPcm16Data", BindingFlags.NonPublic | BindingFlags.Instance);
        var sounds = new List<(string name, short[] data)>(); var seen = new HashSet<string>();
        void Add(string n, short[] d) { if (seen.Add(Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(d.AsSpan()))))) sounds.Add((n, d)); }
        var r = new Random(7);
        foreach (var len in new[] { 1, 2, 3, 47, 48, 49, 200, 4000 }) { Add("silence " + len, new short[len]); Add("noise " + len, Enumerable.Range(0, len).Select(i => (short)r.Next(-32768, 32768)).ToArray()); }
        Add("square", Enumerable.Range(0, 5000).Select(i => (i / 40 & 1) != 0 ? short.MaxValue : short.MinValue).ToArray());
        Add("sine", Enumerable.Range(0, 5000).Select(i => (short)(Math.Sin(i * i * 0.00005) * 32767)).ToArray()); Add("quiet sine", Enumerable.Range(0, 5000).Select(i => (short)(Math.Sin(i * 0.05) * 300)).ToArray());
        foreach (var f in args.Skip(1)) foreach (var s in new ProjectFile().Load(f).Samples) { var d = (short[])field.GetValue(s); if (d.Length > 0) Add(Path.GetFileNameWithoutExtension(f) + " - " + s.Name, d.Length > 60000 ? d.Take(60000).ToArray() : d); }

        var ntsc = DPCMSampleRate.Frequencies[0, 15]; var low = DPCMSampleRate.Frequencies[0, 8];
        var encoders = new List<(string name, Func<short[], byte[]> f)>
        {
            ("uPD7756", d => AdpcmEncoder.EncodeUpd7756Rom(d, ntsc, out _)), ("uPD7756 low", d => AdpcmEncoder.EncodeUpd7756Rom(d, low, out _)), ("MSM6585", d => AdpcmEncoder.EncodeMsm6585(d, ntsc, out _)), ("MSM6585 low", d => AdpcmEncoder.EncodeMsm6585(d, low, out _)),
            ("VT32", d => AdpcmEncoder.EncodeVt32Adpcm(d, ntsc, (float)Vt32Apu.GetSampleRate(0, 0, false))), ("VT32 low", d => AdpcmEncoder.EncodeVt32Adpcm(d, low, (float)Vt32Apu.GetSampleRate(1, 1, false))),
            ("VT369", d => AdpcmEncoder.EncodeVt369(d, ntsc, (float)Vt369Apu.GetSampleRate(0, false))), ("VT369 loop", d => AdpcmEncoder.EncodeVt369(d, low, (float)Vt369Apu.GetSampleRate(1, false), true)),
            ("3 bits", d => AdpcmEncoder.EncodeAdpcm3Bit(d, ntsc, (float)Adpcm3BitApu.GetSampleRate(0))), ("WR550400", d => AdpcmEncoder.EncodeWr550400Rom(d, ntsc, (float)Wr550400Apu.GetSampleRate(0))),
            ("UM5100", d => AdpcmEncoder.EncodeUm5100(d, ntsc, out _)), ("M50805", d => M50805Encoder.Encode(d, ntsc)), ("TMS5220", d => Tms5220Encoder.Encode(d, ntsc)), ("LPC-D6", d => Tsp50C04Encoder.Encode(d, ntsc)),
            ("Asder", d => { var x = AsderEncoder.Encode(d, ntsc); return x == null ? null : MemoryMarshal.AsBytes(x.AsSpan()).ToArray(); }),
        };

        var part = (Environment.GetEnvironmentVariable("PART") ?? "0/1").Split('/').Select(int.Parse).ToArray(); var only = Environment.GetEnvironmentVariable("ONLY"); var lines = new List<string>(); var k = 0;
        foreach (var e in encoders.Where(e => only == null || e.name.StartsWith(only)))
        {
            var sw = Stopwatch.StartNew(); double sec = 0;
            foreach (var s in sounds) { if (k++ % part[1] != part[0]) continue; string h; try { var o = e.f(s.data); h = o == null ? "nothing" : o.Length + " " + Convert.ToHexString(SHA256.HashData(o)).Substring(0, 24); } catch (Exception x) { h = "ERROR " + x.GetType().Name; } sec += s.data.Length / ntsc; lines.Add($"{e.name} | {s.name} | {h}"); }
            Console.WriteLine($"  {e.name,-12} {sec,6:F1} s of sound, {sw.ElapsedMilliseconds,6} ms, {sw.ElapsedMilliseconds / Math.Max(sec, 0.001),6:F0} ms per second");
        }
        File.WriteAllLines(args[0], lines); Console.WriteLine($"  {sounds.Count} sounds, {lines.Count} conversions");
    }
}
