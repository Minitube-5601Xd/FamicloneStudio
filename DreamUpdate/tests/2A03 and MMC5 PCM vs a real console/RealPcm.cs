// Plays the test bytes of rainwarrior's mmc5_test_2 through the sound engine of FamicloneStudio, and saves one WAV per sound.
using System; using System.IO; using System.Linq; using System.Collections.Generic; using System.Globalization; using System.Text.RegularExpressions; using FamiStudio;
unsafe class P
{
    static void Wav(string fn, List<short> s) { using var b = new BinaryWriter(File.Create(fn)); int n = s.Count * 2; b.Write("RIFF"u8); b.Write(36 + n); b.Write("WAVEfmt "u8); b.Write(16); b.Write((short)1); b.Write((short)1); b.Write(44100); b.Write(88200); b.Write((short)2); b.Write((short)16); b.Write("data"u8); b.Write(n); foreach (var v in s) b.Write(v); }
    static int Dmc(IntPtr d, int a) => 0;
    static NesApu.DmcReadDelegate cb = Dmc;
    static void Run(string fn, Action<int> start, bool tri15 = true)
    {
        const int apu = NesApu.APU_WAV_EXPORT; var mix = new ExpansionMixer[ExpansionType.Count];
        for (int i = 0; i < mix.Length; i++) mix[i] = new ExpansionMixer(0, 0, 20000, 16);   // Everything at 0 dB and open filters.
        NesApu.InitAndReset(apu, 44100, -10f, 16, mix, false, false, NesApu.TND_MODE_SINGLE, NesApu.APU_EXPANSION_MASK_MMC5, 0, cb);
        var o = new List<short>(); var buf = new short[8192];
        for (int f = 0; f < 110; f++)
        {
            if (f == 4) start(apu);
            NesApu.EndFrame(apu); int n = NesApu.SamplesAvailable(apu);
            fixed (short* p = buf) NesApu.ReadSamples(apu, new IntPtr(p), n);
            o.AddRange(buf.Take(n));
        }
        Wav(fn, o); Console.WriteLine($"{Path.GetFileName(fn)} {o.Count} samples, {o.Skip(8000).Min()}..{o.Skip(8000).Max()}");
    }
    static void Main(string[] a)
    {
        var src = File.ReadAllText(a[0]); var from = src.IndexOf("256 bytes of sample data"); src = src[from..src.IndexOf(".ifdef NSF", from)];
        var d = src.Split('\n').Where(l => l.StartsWith(".byte")).SelectMany(l => Regex.Matches(l, @"\$([0-9A-F]{2})").Select(m => byte.Parse(m.Groups[1].Value, NumberStyles.HexNumber))).ToArray();
        if (d.Length != 256) throw new Exception("bytes " + d.Length);
        Directory.CreateDirectory(a[1]); string F(string n) => Path.Combine(a[1], n + ".wav");
        Run(F("4011"), i => NesApu.StartPcm(i, d.Select(x => (byte)(x >> 1)).ToArray(), 289, true));
        Run(F("5011"), i => NesApu.Mmc5StartPcm(i, d, 289, true));
        void W(int i, int r, int v) => NesApu.WriteRegister(i, r, v);
        Run(F("sq2a03"), i => { W(i, 0x4015, 1); W(i, 0x4000, 0x7f); W(i, 0x4002, 15); W(i, 0x4003, 0); });
        Run(F("sqmmc5"), i => { W(i, 0x5015, 1); W(i, 0x5000, 0x7f); W(i, 0x5002, 15); W(i, 0x5003, 0); });
    }
}
