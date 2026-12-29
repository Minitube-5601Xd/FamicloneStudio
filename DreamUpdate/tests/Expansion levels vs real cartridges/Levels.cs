// The level tests of rainwarrior (nes-audio-tests, db_*.s) with the sound engine of FamicloneStudio and its default mixer :
// an APU square at 440 Hz, then "the same" sound on the expansion. What counts is the difference between the RMS of both, in dB.
using System; using System.Linq; using System.Collections.Generic; using FamiStudio;
unsafe class P
{
    static int Dmc(IntPtr d, int a) => 0;
    static NesApu.DmcReadDelegate cb = Dmc;
    const int apu = NesApu.APU_WAV_EXPORT;
    static void W(int r, int v) => NesApu.WriteRegister(apu, r, v);
    static double Rms(List<short> s) { var x = s.Skip(s.Count / 4).Take(s.Count / 2).Select(v => (double)v).ToArray(); var m = x.Average(); return Math.Sqrt(x.Average(v => (v - m) * (v - m))); }
    static double Test(int exp, int n163, Action init, Action start, ExpansionMixer[] mix, bool namcoMix = false)
    {
        NesApu.InitAndReset(apu, 44100, -10f, 16, mix, false, namcoMix, NesApu.TND_MODE_SINGLE, exp == 0 ? 0 : 1 << (exp - 1), n163, cb);
        var buf = new short[8192]; double res = 0;
        List<short> Play(int frames) { var o = new List<short>(); for (int f = 0; f < frames; f++) { NesApu.EndFrame(apu); int n = NesApu.SamplesAvailable(apu); fixed (short* p = buf) NesApu.ReadSamples(apu, new IntPtr(p), n); o.AddRange(buf.Take(n)); } return o; }
        init(); Play(20); W(0x4000, 0xbf); W(0x4002, 253); W(0x4003, 0xf0); res = Rms(Play(120)); W(0x4000, 0x30); Play(30); start(); return 20 * Math.Log10(Rms(Play(120)) / res);
    }
    static void Main()
    {
        var mix = (ExpansionMixer[])ExpansionMixer.DefaultExpansionMixerSettings.Clone();
        void S5(int r, int v) { W(NesApu.S5B_ADDR, r); W(NesApu.S5B_DATA, v); }
        void V7(int r, int v) { NesApu.WriteRegister(apu, NesApu.VRC7_REG_SEL, r); NesApu.WriteRegister(apu, NesApu.VRC7_REG_WRITE, v); }
        void N(int r, int v) { W(NesApu.N163_ADDR, r); W(NesApu.N163_DATA, v); }
        void Say(string n, double db, string real) => Console.WriteLine($"  {n,-8} {db,6:0.00} dB   real : {real}");
        foreach (var real in new[] { false, true })
        {
        if (real) foreach (var (e, v) in ExpansionMixer.RealCartridgeVolumesDb) mix[e].VolumeDb += v;
        Console.WriteLine(real ? "With the volumes of real cartridges :" : "With the default volumes :");
        Say("triangle", Test(0, 1, () => { }, () => { W(0x4008, 0xff); W(0x400a, 126); W(0x400b, 0xf0); }, mix), "-0.3, 0.1, -0.03, 0.3");
        Say("VRC6", Test(ExpansionType.Vrc6, 1, () => { }, () => { W(0x9000, 0x7f); W(0x9001, 253); W(0x9002, 0x80); }, mix), "0.2, -1.11");
        Say("VRC7", Test(ExpansionType.Vrc7, 1, () => { }, () => { foreach (var (r, v) in new[] { (0, 0x22), (1, 0x21), (2, 0x20), (3, 7), (4, 0xf0), (5, 0xf0), (6, 0x0f), (7, 0x0f), (0x30, 0), (0x10, 290 & 255), (0x20, 290 >> 8 | 4 << 1 | 1 << 4) }) V7(r, v); }, mix), "11.3, 10.88");
        Say("FDS", Test(ExpansionType.Fds, 1, () => { W(0x4023, 0); W(0x4023, 0x83); W(0x4080, 0x80); W(0x408a, 0xea); }, () => { W(0x4089, 0x80); for (int i = 0; i < 64; i++) W(0x4040 + i, i < 32 ? 63 : 0); W(0x4089, 0); W(0x4080, 0xff); W(0x4082, 1031 & 255); W(0x4083, 1031 >> 8 | 0x40); }, mix), "6.6");
        Say("MMC5", Test(ExpansionType.Mmc5, 1, () => W(0x5015, 3), () => { W(0x5000, 0xbf); W(0x5002, 253); W(0x5003, 0xf0); }, mix), "1.0, 1.0, 0.05");
        foreach (var b in new[] { false, true }) Say(b ? "N163 mix" : "N163", Test(ExpansionType.N163, 1, () => { W(0xe000, 0); }, () => { W(NesApu.N163_ADDR, 0x80); for (int i = 0; i < 8; i++) W(NesApu.N163_DATA, i < 4 ? 0xff : 0); N(0x78, 3867 & 255); N(0x7a, 3867 >> 8); N(0x7c, 256 - 16); N(0x7e, 0); N(0x7f, 0x0f); }, mix, b), "11.2 to 19.5, it depends on the cartridge");
        Say("5B", Test(ExpansionType.S5B, 1, () => { for (int i = 0; i < 16; i++) S5(i, i == 7 ? 0x3f : 0); }, () => { S5(0, 127); S5(1, 0); S5(8, 12); S5(7, 0x3e); }, mix), "-1.3");
        }
        // The slider : what it says against what it does. Every 0.5 dB from -10 to 10.
        foreach (var (e, n) in new[] { (ExpansionType.Vrc6, "VRC6"), (ExpansionType.Fds, "FDS"), (ExpansionType.Vrc7, "VRC7"), (ExpansionType.S5B, "5B") })
        {
            double Level(float v) { var m = (ExpansionMixer[])ExpansionMixer.DefaultExpansionMixerSettings.Clone(); m[e].VolumeDb = v; return e == ExpansionType.Vrc6 ? Test(e, 1, () => { }, () => { W(0x9000, 0x7f); W(0x9001, 253); W(0x9002, 0x80); }, m) : e == ExpansionType.Fds ? Test(e, 1, () => { W(0x4023, 0x83); W(0x4080, 0x80); }, () => { W(0x4089, 0x80); for (int i = 0; i < 64; i++) W(0x4040 + i, i < 32 ? 63 : 0); W(0x4089, 0); W(0x4080, 0xff); W(0x4082, 1031 & 255); W(0x4083, 1031 >> 8 | 0x40); }, m) : e == ExpansionType.Vrc7 ? Test(e, 1, () => { }, () => { foreach (var (r, x) in new[] { (0, 0x22), (1, 0x21), (2, 0x20), (3, 7), (4, 0xf0), (5, 0xf0), (6, 0x0f), (7, 0x0f), (0x30, 0), (0x10, 290 & 255), (0x20, 290 >> 8 | 4 << 1 | 1 << 4) }) V7(r, x); }, m) : Test(e, 1, () => { for (int i = 0; i < 16; i++) S5(i, i == 7 ? 0x3f : 0); }, () => { S5(0, 127); S5(1, 0); S5(8, 12); S5(7, 0x3e); }, m); }
            var at = Enumerable.Range(-20, 41).Where(k => k != 0 && (e != ExpansionType.Vrc7 || k < 0)).Select(k => (k / 2.0, Level(k / 2f))).ToArray(); var mid = at.Average(x => x.Item2 - x.Item1); // The VRC7 clips above 0 dB.
            Console.WriteLine($"  {n,-5} slider : worst error {at.Max(x => Math.Abs(x.Item2 - x.Item1 - mid)):0.00} dB, biggest jump for 0.5 dB {at.Zip(at.Skip(1), (x, y) => y.Item1 - x.Item1 > .6 ? 0 : y.Item2 - x.Item2).Max():0.00} dB");
        }
        Environment.Exit(0);
    }
}
