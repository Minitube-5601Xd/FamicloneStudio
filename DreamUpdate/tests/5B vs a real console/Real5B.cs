// Sends the writes of rainwarrior's 5b_test (from its source) to the Sunsoft 5B of FamicloneStudio, and saves what it plays. For compare.py.
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Globalization; using System.Text.RegularExpressions; using FamiStudio;
unsafe class P
{
    static int Dmc(IntPtr d, int a) => 0;
    static NesApu.DmcReadDelegate cb = Dmc;
    static int Num(string s) => s.StartsWith('$') ? int.Parse(s[1..], NumberStyles.HexNumber) : s.StartsWith('%') ? Convert.ToInt32(s[1..], 2) : int.Parse(s);
    static void Main(string[] a)
    {
        var src = File.ReadAllText(a[0]); src = src[src.IndexOf("song_ay_test:")..src.IndexOf(".segment \"VECTORS\"")];
        var d = src.Split('\n').Select(l => l.Split(';')[0].Trim()).Where(l => l.StartsWith(".byte")).SelectMany(l => l[5..].Split(',').Select(x => Num(x.Trim()))).ToArray();
        const int apu = NesApu.APU_WAV_EXPORT; var mix = new ExpansionMixer[ExpansionType.Count]; for (int i = 0; i < mix.Length; i++) mix[i] = new ExpansionMixer(0, 0, 20000, 16); // Everything at 0 dB and open filters.
        NesApu.InitAndReset(apu, 44100, -6f, 16, mix, false, false, NesApu.TND_MODE_SINGLE, NesApu.APU_EXPANSION_MASK_SUNSOFT, 0, cb);
        var o = new List<short>(); var buf = new short[8192]; int p = 0, skip = 0, frame = 0; var log = new List<string>(); var first = true;
        while (p < d.Length)
        {
            if (skip > 0) skip--;
            else
            {
                while (d[p] != 0xff && d[p] != 0xfe)
                {
                    if (d[p] < 0x10) { NesApu.WriteRegister(apu, NesApu.S5B_ADDR, d[p]); NesApu.WriteRegister(apu, NesApu.S5B_DATA, d[p + 1]); log.Add($"{frame} {d[p]:X2} {d[p + 1]:X2}"); p += 2; }
                    else { NesApu.WriteRegister(apu, d[p] << 8 | d[p + 1], d[p + 2]); log.Add($"{frame} {d[p]:X2}{d[p + 1]:X2} {d[p + 2]:X2}"); p += 3; }
                }
                if (d[p] == 0xfe) break;
                skip = d[p + 1]; p += 2;
            }
            NesApu.EndFrame(apu); int n = NesApu.SamplesAvailable(apu); fixed (short* q = buf) NesApu.ReadSamples(apu, new IntPtr(q), n); if (first) { Console.WriteLine($"first frame {n} samples"); first = false; }
            o.AddRange(buf.Take(n)); frame++;
        }
        using (var b = new BinaryWriter(File.Create(a[1] + ".s16"))) foreach (var s in o) b.Write(s);
        File.WriteAllLines(a[1] + ".log", log); Console.WriteLine($"{frame} frames, {o.Count} samples, {o.Min()}..{o.Max()}");
    }
}
