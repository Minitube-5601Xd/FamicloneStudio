using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for FamiStudio: Dream Update, round 4 (VT32, M50805, sample rates of the VT369).
partial class Program
{
    static readonly System.Reflection.BindingFlags AnyStatic = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
    static string Voices => Path.Combine(Root, "Tests and tools", "App tests", "voices");

    // ---------------------------------------------------------------- VT32

    // The rules of Furbtendulator (OneBus_VT32.cpp), one CPU cycle at a time, written apart from the code of the app.
    static (List<(long, int)>, long) Vt32Reference(byte[] rom, bool adpcm, int period)
    {
        var res = new List<(long, int)>(); int[] ix = { -1, -1, -1, -1, 1, 2, 4, 6 }; var st = Vt32Apu.StepTable; int count = 0, address = 0, pred = 0, si = 0, sample = 0; bool second = false; long cycle = 0;
        while (true)
        {
            while (count <= 0)
            {
                count += period;
                if (adpcm)
                {
                    if (rom[address] == 0 && rom[address + 1] == 0 && rom[address + 2] == 0xff) return (res, cycle);
                    int n = rom[address]; if (second) { n &= 15; address++; } else n >>= 4; second = !second;
                    int s = st[si], d = 0; if ((n & 4) != 0) d += s; if ((n & 2) != 0) d += s >> 1; if ((n & 1) != 0) d += s >> 2; d += s >> 3; if ((n & 8) != 0) d = -d;
                    pred = Math.Min(2047, Math.Max(-2048, pred + d)); sample = pred; si = Math.Min(56, Math.Max(0, si + ix[n & 7]));
                }
                else { int v = rom[address++]; if (v == 0xff) return (res, cycle); sample = (v - 0x80) << 4; }
                res.Add((cycle, sample));
            }
            count--; cycle++;
        }
    }

    static void Vt32()
    {
        // 1) The table is the start of the standard IMA one : each step is 1.1 times the previous one.
        var st = Vt32Apu.StepTable; Console.WriteLine($"  step table : {st.Length} steps, {st[0]} to {st[^1]}, ratio {Enumerable.Range(20, 36).Average(i => st[i + 1] / (double)st[i]):0.0000}");
        // 2) Encoder and decoder.
        var tests = new (string, short[], int)[] { ("speech 10 kHz", speech, speechRate), ("sine 440 Hz", Sine(33144, 440, 1, 0.9), 33144), ("sine 3 kHz", Sine(33144, 3000, 1, 0.9), 33144), ("quiet sine -30 dB", Sine(33144, 440, 1, 0.03), 33144), ("loud clicks", Enumerable.Range(0, 33144).Select(i => (short)(i % 3000 < 1500 ? -30000 : 30000)).ToArray(), 33144) };
        foreach (var (name, w, r) in tests)
        {
            var line = $"  {name,-18}:";
            for (int q = 0; q < Vt32Apu.Periods.Length; q++)
                foreach (var pcm in new[] { false, true })
                {
                    var rate = (float)Vt32Apu.GetSampleRate(q & 1, q, false); var data = pcm ? AdpcmEncoder.EncodeVt32Pcm(w, r, rate) : AdpcmEncoder.EncodeVt32Adpcm(w, r, rate);
                    var (seq, end) = Vt32Reference(data, !pcm, Vt32Apu.GetCyclesPerSample(q & 1, q)); var prep = AdpcmEncoder.Prepare(w, r, rate, 0.004f);
                    var early = seq.Count < prep.Length ? $" STOPS EARLY {seq.Count}/{prep.Length}" : "";
                    line += $" {(pcm ? "PCM" : $"| {rate:0} Hz ADPCM")} {Snr(prep.Select(v => v / 16.0).ToArray(), seq.Select(v => (double)v.Item2).Take(prep.Length).ToArray()):0.0} dB{early}";
                }
            Console.WriteLine(line);
        }
        // 3) The chip of the app against the reference : random data, both formats, both voices at once, with ends in the middle.
        var rnd = new Random(5); int runs = 0, badRuns = 0; long compared = 0;
        for (int k = 0; k < 60; k++)
        {
            var pcm = k % 2 == 1; var period = Enumerable.Range(0, 2).Select(v => k < 8 ? Vt32Apu.GetCyclesPerSample(v, k / 2) : rnd.Next(20, 256)).ToArray(); /* each voice has its own */ var roms = new byte[2][];
            for (int v = 0; v < 2; v++) { var d = new byte[rnd.Next(500, 6000)]; rnd.NextBytes(d); if (pcm) for (int i = 0; i < d.Length; i++) d[i] = (byte)Math.Min((int)d[i], 0xfe); if (!pcm) d[^3] = 0; d[^2] = 0; d[^1] = 0xff; if (!pcm) for (int i = 0; i < d.Length - 3; i++) if (d[i] == 0 && d[i + 1] == 0 && d[i + 2] == 0xff) d[i] = 1; roms[v] = d; }
            var apu = new Vt32Apu(false, 44100, 16, 0, 14000); for (int v = 0; v < 2; v++) apu.SetCyclesPerSample(v, period[v]); var start = new[] { rnd.Next(1, 5000), rnd.Next(1, 5000) };
            var refs = roms.Select((d, v) => Vt32Reference(d, !pcm, period[v])).ToArray(); var pos = new int[2]; var state = new int[Vt32Apu.NumVoices * Vt32Apu.NumStateValues]; long t = 0; var ok = true; var len = refs.Select((x, v) => x.Item2 + start[v]).Max() + 30000;
            while (t < len)
            {
                var frame = 97 + (int)(t % 13); for (int v = 0; v < 2; v++) if (start[v] > t && start[v] <= t + frame) apu.StartVoice((int)(start[v] - t), v, roms[v], pcm, false);
                apu.EndFrame(frame, 0, true); t += frame; apu.GetState(state); // Very short frames, to look at the outputs often.
                for (int v = 0; v < 2; v++)
                {
                    var seq = refs[v].Item1; while (pos[v] < seq.Count && seq[pos[v]].Item1 + start[v] <= t) pos[v]++; // Last value written at or before t.
                    var ended = refs[v].Item2 + start[v] <= t; var expect = pos[v] == 0 || ended ? 0 : seq[pos[v] - 1].Item2; compared++;
                    if (state[3 + v * 7] != expect || (state[v * 7] != 0) != (t >= start[v] && !ended)) { if (ok && badRuns < 3) Console.WriteLine($"  DIFF run {k} pcm {pcm} t {t} voice {v} : {state[3 + v * 7]} expected {expect}"); ok = false; }
                }
            }
            runs++; if (!ok) badRuns++;
        }
        Console.WriteLine($"  chip against the same rules, written apart : {runs} random runs, {compared} values compared, {badRuns} runs with a difference");
        // 4) In a song : pitch at each rate, NTSC and PAL, both formats, both voices.
        foreach (var pal in new[] { false, true })
            for (int q = 0; q < Vt32Apu.Periods.Length; q++)
            {
                var line = $"  {(pal ? "PAL " : "NTSC")} {Vt32Apu.GetCyclesPerSample(0, q),3} / {Vt32Apu.GetCyclesPerSample(1, q),3} cycles ({Vt32Apu.GetSampleRate(0, q, pal):0} / {Vt32Apu.GetSampleRate(1, q, pal):0} Hz) :";
                foreach (var pcm in new[] { false, true })
                {
                    var p = NewProject(ExpansionType.Vt32Mask, out var song, 3); p.PalMode = pal; p.Vt32Rate = q; p.Vt32Pcm = pcm; var L = song.PatternLength;
                    var r = DPCMSampleRate.Frequencies[pal ? 1 : 0, 15]; var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144); var lp = p.CreateDPCMSampleFromWavData("Loop", Sine(33144, 331.44, 0.1, 0.5), 33144);
                    var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); inst.MapDPCMSample(C4 + 2, lp, 15, true);
                    Put(song, ChannelType.Vt32Sample1, 0, 0, "C4", inst, L); Put(song, ChannelType.Vt32Sample2, 1, 0, "C4", inst, L); Put(song, ChannelType.Vt32Sample1, 2, 0, "D4", inst, L - 20); song.InvalidateCumulativePatternCache();
                    var w = Render(song); var fps = pal ? 50.007 : 60.0988; var fl = 44100 / fps; var f0 = 440 * r / 33144;
                    double F(int pat) => Freq(w, (int)((pat * L + 6) * fl), 24000); double Rms(double a, double b) => Math.Sqrt(w.Skip((int)(a * fl)).Take((int)((b - a) * fl)).Average(v => (double)v * v));
                    line += $" {(pcm ? "PCM" : "ADPCM")} {1200 * Math.Log2(F(0) / f0):+0.00;-0.00} / {1200 * Math.Log2(F(1) / f0):+0.00;-0.00} cents, loop {Rms(2 * L + 60, 2 * L + 80):0}, stopped {Rms(3 * L - 14, 3 * L - 2):0.0};";
                    if (!pal && q == 2) Wav($"vt32_{(pcm ? "pcm" : "adpcm")}.wav", w);
                }
                Console.WriteLine(line);
            }
    }

    // ---------------------------------------------------------------- VT369 sample rates

    static void Vt369Rates()
    {
        for (int q = 0; q < Vt369Apu.TimerDividers.Length; q++)
        {
            var rate = (float)Vt369Apu.GetSampleRate(q, false); var data = AdpcmEncoder.EncodeVt369(speech, speechRate, rate); var dec = AdpcmEncoder.DecodeVt369(data); var prep = AdpcmEncoder.Prepare(speech, speechRate, rate, 0.004f);
            var line = $"  timer {Vt369Apu.TimerDividers[q],4} ({rate:0} Hz) : {data.Length} bytes, SNR {Snr(prep.Select(v => v / 256.0).ToArray(), dec.Select(v => (double)v).Take(prep.Length).ToArray()):0.0} dB,";
            foreach (var pal in new[] { false, true })
            {
                var p = NewProject(ExpansionType.Vt369Mask, out var song, 4); p.Vt369Rate = q; p.PalMode = pal; var r = DPCMSampleRate.Frequencies[pal ? 1 : 0, 15];
                var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); var L = song.PatternLength;
                for (int v = 0; v < 4; v++) Put(song, ChannelType.Vt369Adpcm1 + v, v, 0, "C4", inst, L); song.InvalidateCumulativePatternCache(); var w = Render(song); var fl = 44100 / (pal ? 50.007 : 60.0988);
                line += $" {(pal ? "PAL" : "NTSC")} {string.Join(" / ", Enumerable.Range(0, 4).Select(v => $"{1200 * Math.Log2(Freq(w, (int)((v * L + 6) * fl), 24000) / (440 * r / 33144)):+0.00;-0.00}"))} cents";
            }
            Console.WriteLine(line);
        }
    }

    // ---------------------------------------------------------------- VT369 drivers

    // The interrupt of the 2 known sound drivers, written from their disassembly, instruction by instruction where the
    // sum is made. It works with the RAM of the sound CPU, like the original, and shares nothing with Vt369Apu.cs
    // except the decoder (which has its own test, "vt369dec").
    class Vt369Driver
    {
        public readonly byte[] Ram = new byte[0x2000]; public readonly byte[][] Rom = new byte[4][]; readonly int[] cur = new int[4]; readonly bool zuma; int x;
        readonly bool wide; public Vt369Driver(bool zuma, bool wide = false) { this.wide = wide;  this.zuma = zuma; }

        // Main CPU : what the "play", "stop" and "volume" functions write.
        public void Play(int v, byte[] rom, bool loop) { Rom[v] = rom; cur[v] = 0; Ram[0x1803 + v * 8] = Ram[0x1804 + v * 8] = 0; Ram[0x1805 + v * 8] = 0x30; Ram[0x18fc + v] = (byte)(loop ? 1 : 0); Ram[0x184d] |= (byte)(1 << v); Ram[0x184e] &= (byte)~(1 << v); }
        public void Stop(int v) { Ram[0x18fc + v] = 0; Ram[0x184e] |= (byte)(1 << v); }
        public void Volume(int v, int vol) { Ram[0x1802 + v * 8] = (byte)vol; }

        // $2400 / $2401 : decodes one code, result in $2402 / $2403.
        int Unit(int a)
        {
            int lead = Ram[a], pos = Ram[a + 5] % 48, code = (pos & 1) != 0 ? Ram[a + 1] >> 4 : Ram[a + 1] & 15, row = Vt369Apu.GetRow(lead, pos / 24);
            int y = Vt369Apu.Decode((lead >> 4) & 3, Vt369Apu.StepTable[row, code], (sbyte)Ram[a + 4], (sbyte)Ram[a + 3]);
            Ram[a + 3] = Ram[a + 4]; Ram[a + 4] = (byte)y; Ram[a + 5] = (byte)(pos + 1); return (y * Ram[a + 2]) & 0xffff;
        }

        public short Interrupt()
        {
            x = 0; var again = 0; if (wide) Array.Clear(Ram, 0x1820, 8);
            for (int v = 0; v < 4; v++)
            {
                int a = 0x1800 + v * 8, bit = 1 << v; if ((Ram[0x184d] & bit) == 0) continue;
                var end = (Ram[0x184e] & bit) != 0;
                if (!end && Ram[a + 5] == 0x30) { x = Rom[v][cur[v]]; if (x == 0xff) end = true; else { Ram[a] = (byte)x; Ram[a + 1] = Rom[v][cur[v] + 1]; cur[v] += 2; } }
                else if (!end && (Ram[a + 5] & 1) == 0) { x = Rom[v][cur[v]++]; Ram[a + 1] = (byte)x; }
                if (end)
                {
                    // 240-in-1 : reloads the address here. Zuma : its main loop does it after the interrupt.
                    if ((Ram[0x18fc + v] & 1) != 0) { if (zuma) { Ram[0x184d] &= (byte)~bit; again |= bit; } else cur[v] = 0; } else Ram[0x184d] &= (byte)~bit;
                    continue;
                }
                var o = Unit(a); Ram[0x1821 + v * 2] = (byte)(o >> 8); Ram[0x1820 + v * 2] = (byte)o;
            }
            var dac = wide ? MixWide() : zuma ? MixZuma() : Mix240();
            for (int v = 0; v < 4; v++) if ((again & (1 << v)) != 0) { cur[v] = 0; Ram[0x184d] |= (byte)(1 << v); }
            Ram[0x184e] = 0; return dac;
        }

        static bool Asl(ref int m) { var c = (m & 0x80) != 0; m = (m << 1) & 0xff; return c; }
        static bool Rol(ref int m, bool c) { var o = (m & 0x80) != 0; m = ((m << 1) & 0xff) | (c ? 1 : 0); return o; }
        static bool Ror(ref int m, bool c) { var o = (m & 1) != 0; m = (m >> 1) | (c ? 0x80 : 0); return o; }

        // The program of 114 games of "240in1ar" : 24 bits, the sign is turned into an offset.
        public short MixWide()
        {
            int e0 = 0, e2 = 0, e4 = 0;
            for (int y = 0; y < 8; y += 2) { var s = Ram[0x1820 + y] + e4; e4 = s & 0xff; s = (Ram[0x1821 + y] ^ 0x80) + e2 + (s >> 8); e2 = s & 0xff; if (s > 0xff) e0++; }
            Rol(ref e0, Rol(ref e2, Asl(ref e4))); var a = e2; Rol(ref e0, Asl(ref a));
            if ((e0 & 8) == 0) return (e0 & 7) == 7 ? (short)(e2 << 8 | e4) : (short)-0x8000;
            return (e0 & 7) == 0 ? (short)(e2 << 8 | e4) : (short)0x7fff;
        }

        public short MixZuma()
        {
            int m0 = 0, m1 = 0, m2 = 0;
            for (int y = 1; y < 8; y += 2) { var s = (Ram[0x1820 + y] ^ 0x80) + m1; m1 = s & 0xff; if (s > 0xff) m0++; }
            for (int i = 0; i < 2; i++) { var c = Ror(ref m0, false); c = Ror(ref m1, c); Ror(ref m2, c); }
            m1 ^= 0x80; int hi, lo;
            if ((m1 & 0x80) != 0)
            {
                Rol(ref m1, Asl(ref m2)); if ((m1 & 0x80) == 0) { hi = 0x80; lo = 0; }
                else { Rol(ref m1, Asl(ref m2)); if ((m1 & 0x80) == 0) { hi = 0x80; lo = 0; } else { hi = m1; lo = m2; } }
            }
            else
            {
                Rol(ref m1, Asl(ref m2)); if ((m1 & 0x80) != 0) { hi = 0x7f; lo = 0xff; }
                else { Rol(ref m1, Asl(ref m2)); if ((m1 & 0x80) != 0) { hi = 0x7f; lo = 0xff; } else { hi = m1; lo = m2; } }
            }
            return (short)(hi << 8 | lo);
        }

        public short Mix240()
        {
            var sum = 0; for (int v = 0; v < 4; v++) sum = (sum + (Ram[0x1820 + v * 2] | Ram[0x1821 + v * 2] << 8)) & 0xffff; // Adder of the chip.
            int hi = sum >> 8, lo = sum & 0xff, a; var c = Rol(ref lo, false);
            if ((hi & 0x80) != 0) { Rol(ref hi, c); a = (hi & 0x80) != 0 ? hi : 0x80; } else { Rol(ref hi, c); a = (hi & 0x80) == 0 ? hi : 0x7f; }
            return (short)(a << 8 | x);
        }
    }

    static void Vt369Drivers()
    {
        var rnd = new Random(9); var clips = new byte[16][]; // Encoding is slow, the same speech clips are used many times.
        var cuts = clips.Select((_, i) => (rnd.Next(speech.Length - 3000), 200 + i * 90)).ToArray();
        System.Threading.Tasks.Parallel.For(0, clips.Length, new System.Threading.Tasks.ParallelOptions() { MaxDegreeOfParallelism = 4 }, i => clips[i] = AdpcmEncoder.EncodeVt369(speech.Skip(cuts[i].Item1).Take(cuts[i].Item2).ToArray(), speechRate, 8002, true));
        foreach (var mix in new[] { Vt369Apu.Mix8Bits, Vt369Apu.Mix8BitsX2, Vt369Apu.Mix16BitsX2 })
        {
            long ticks = 0, bad = 0, clipped = 0, held = 0, loops = 0;
            for (int run = 0; run < 40; run++)
            {
                var apu = new Vt369Apu(run % 2 == 1, 44100, 16, 0, 14000); apu.Mix = mix; apu.TimerDivider = Vt369Apu.TimerDividers[run % 4]; apu.SetVolume(1); var drv = new Vt369Driver(mix == Vt369Apu.Mix8Bits, mix == Vt369Apu.Mix16BitsX2);
                double period = (run % 2 == 1 ? 1662607 : 1789773) * (double)apu.TimerDivider / (run % 2 == 1 ? Vt369Apu.MasterClockPAL : Vt369Apu.MasterClockNTSC), next = 0;
                for (int v = 0; v < 4; v++) { apu.SetVoiceVolume(0, v, 127); drv.Volume(v, 127); }
                var loud = run % 3 == 0; // Random codes make noise, real speech in the others.
                for (int k = 0; k < 6000; k++)
                {
                    if (k > 0 && rnd.Next(60) == 0)
                    {
                        var v = rnd.Next(4);
                        switch (rnd.Next(4))
                        {
                            case 0: case 1:
                                byte[] d;
                                if (loud) { var n = rnd.Next(1, 5); d = new byte[n * 25 + 1]; rnd.NextBytes(d); for (int i = 0; i < n; i++) if (d[i * 25] == 0xff) d[i * 25] = 0x12; d[^1] = 0xff; }
                                else d = clips[rnd.Next(clips.Length)];
                                var loop = rnd.Next(2) == 0; if (loop) loops++; apu.StartVoice(0, v, d, loop); drv.Play(v, d, loop); break;
                            case 2: apu.StopVoice(0, v); drv.Stop(v); break;
                            case 3: var vol = rnd.Next(3) == 0 ? 127 : rnd.Next(128); apu.SetVoiceVolume(0, v, vol); drv.Volume(v, vol); break;
                        }
                    }
                    // One frame per interrupt, that ends half way to the next one.
                    var len = (int)(next + period / 2); apu.EndFrame(len, 0, true); next += period - len;
                    var r = drv.Interrupt(); ticks++; if (apu.DacValue != r) { if (bad++ == 0) Console.WriteLine($"  first difference : run {run}, tick {k}, app {apu.DacValue}, driver {r}"); }
                    if (r >> 8 == 127 || r >> 8 == -128) clipped++; if (drv.Ram[0x184d] != 15 && r != 0) held++;
                }
            }
            // Every possible sum.
            long sums = 0, badSums = 0; var m = new Vt369Driver(true);
            if (mix == Vt369Apu.Mix8Bits) for (int s = -512; s <= 508; s++) { var left = s; for (int v = 0; v < 4; v++) { var h = Math.Clamp(left / (4 - v), -128, 127); left -= h; m.Ram[0x1821 + v * 2] = (byte)h; } if (left != 0) throw new Exception(); sums++; if (Vt369Apu.MixVoices(mix, s, 0) != m.MixZuma()) badSums++; }
            else if (mix == Vt369Apu.Mix16BitsX2) for (int s = -131072; s <= 131068; s++) { var left = s; for (int v = 0; v < 4; v++) { var h = Math.Clamp(left / (4 - v), -32768, 32767); left -= h; m.Ram[0x1820 + v * 2] = (byte)h; m.Ram[0x1821 + v * 2] = (byte)(h >> 8); } sums++; if (Vt369Apu.MixVoices(mix, s, 0) != m.MixWide()) badSums++; }
            else for (int s = -65024; s <= 65024; s++) { m.Ram[0x1820] = (byte)s; m.Ram[0x1821] = (byte)(s >> 8); sums++; if (Vt369Apu.MixVoices(mix, s, 0) != m.Mix240()) badSums++; }
            Console.WriteLine($"  {(mix == Vt369Apu.Mix8Bits ? "8 bits (Zuma)        " : mix == Vt369Apu.Mix16BitsX2 ? "16 bits, x2 (240in1ar)" : "8 bits, x2 (240-in-1)")} : {ticks} interrupts, {bad} different ({loops} loops, {clipped} at the limit, {held} with a voice that ended or stopped) ; all the {sums} sums, {badSums} different");
        }

        // What it does to the sound : speech alone, and 4 voices at once.
        foreach (var n in new[] { 1, 4 })
        {
            var p = NewProject(ExpansionType.Vt369Mask, out var song, 3); var inst = p.CreateInstrument(ExpansionType.None, "S"); var L = song.PatternLength; var notes = new List<Note>(); // One project, so that the speech is only encoded once.
            for (int v = 0; v < n; v++) { inst.MapDPCMSample(C4 + v, p.CreateDPCMSampleFromWavData("S" + v, speech.Skip(v * 5000).Take(30000).ToArray(), speechRate), 15); var nt = Put(song, ChannelType.Vt369Adpcm1 + v, 0, 0, "C4", inst, L * 3 - 1, 15); nt.Value = (byte)(C4 + v); notes.Add(nt); }
            foreach (var vol in new[] { 15, 7 })
            {
                foreach (var nt in notes) nt.Volume = (byte)vol; song.InvalidateCumulativePatternCache(); var line = $"  {n} voice(s), volume {vol,2} :"; short[] clean = null;
                foreach (var mix in new[] { Vt369Apu.Mix16Bits, Vt369Apu.Mix8Bits, Vt369Apu.Mix8BitsX2, Vt369Apu.Mix16BitsX2 })
                {
                    p.Vt369Mix = mix; var w = Render(song); clean ??= w; var len = Math.Min(w.Length, clean.Length); double g = 0, e = 0; for (int i = 0; i < len; i++) { g += (double)w[i] * clean[i]; e += (double)clean[i] * clean[i]; } g /= e;
                    line += mix == Vt369Apu.Mix16Bits ? $" 16 bits peak {w.Max(z => Math.Abs((int)z))}" : $", {(mix == Vt369Apu.Mix8Bits ? "8 bits" : mix == Vt369Apu.Mix8BitsX2 ? "x2" : "16 bits x2")} level x{g:0.00}, {Snr(clean.Take(len).Select(z => z * g).ToArray(), w.Take(len).Select(z => (double)z).ToArray()):0.0} dB";
                }
                Console.WriteLine(line);
            }
        }
    }

    // ---------------------------------------------------------------- M50805

    static byte[] Pack(string bits) { var b = new byte[(bits.Length + 7) / 8]; for (int i = 0; i < bits.Length; i++) if (bits[i] == '1') b[i >> 3] |= (byte)(0x80 >> (i & 7)); return b; }

    static Dictionary<int, string> RomPhrases()
    {
        var d = new Dictionary<int, string>();
        foreach (var l in File.ReadAllLines(Path.Combine(Research, "M50805 research", "m50805data.txt"))) { var c = l.Split(','); if (c.Length > 3 && int.TryParse(c[0], out var s)) d[s] = d.GetValueOrDefault(s, "") + c[2].Trim('"'); }
        return d;
    }

    static double[] Play50805(byte[] data) { var s = new M50805Synth(M50805Synth.DecodeFrames(data, out _)); var o = new double[s.NumSamples]; for (int i = 0; i < o.Length; i++) o[i] = s.Clock(out _); return o; }

    // Smoothed spectrum (24 mel bands, dB) every 10 ms.
    static double[][] Mel(double[] x)
    {
        const int N = 512, B = 24; double M(double f) => 2595 * Math.Log10(1 + f / 700); double I(double m) => 700 * (Math.Pow(10, m / 2595) - 1);
        var ed = Enumerable.Range(0, B + 2).Select(i => I(M(100) + (M(4800) - M(100)) * i / (B + 1)) * N / 10000).ToArray(); var res = new List<double[]>();
        for (int s = 0; s < x.Length; s += 100)
        {
            var re = new double[N]; var im = new double[N]; for (int i = 0; i < 300; i++) if (s - 150 + i >= 0 && s - 150 + i < x.Length) re[i] = x[s - 150 + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / 300));
            for (int i = 1, j = 0; i < N; i++) { int b = N >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) (re[i], re[j]) = (re[j], re[i]); }
            for (int l = 2; l <= N; l <<= 1) for (int i = 0; i < N; i += l) for (int k = 0; k < l / 2; k++) { double a = -2 * Math.PI * k / l, c = Math.Cos(a), n = Math.Sin(a); int u = i + k, v = u + l / 2; var tr = re[v] * c - im[v] * n; var ti = re[v] * n + im[v] * c; re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti; }
            var o = new double[B]; for (int b = 0; b < B; b++) { double e = 0, w = 0; for (int k = 1; k < N / 2; k++) { var g = k <= ed[b + 1] ? (k - ed[b]) / (ed[b + 1] - ed[b]) : (ed[b + 2] - k) / (ed[b + 2] - ed[b + 1]); if (g > 0) { e += g * (re[k] * re[k] + im[k] * im[k]); w += g; } } o[b] = 10 * Math.Log10(e / Math.Max(w, 1e-9) + 30); }
            res.Add(o);
        }
        return res.ToArray();
    }

    // Mean difference of the spectrum in dB, on the frames that aren't silent : all, and after removing the difference in loudness.
    static (double, double) MelDist(double[] a, double[] b)
    {
        var x = Mel(a); var y = Mel(b); double s = 0, t = 0; int n = 0;
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++) { if (x[i].Max() < 30) continue; var d = x[i].Zip(y[i], (p, q) => p - q).ToArray(); var m = d.Average(); s += Math.Sqrt(d.Average(v => v * v)); t += Math.Sqrt(d.Average(v => (v - m) * (v - m))); n++; }
        return (s / Math.Max(n, 1), t / Math.Max(n, 1));
    }

    // Converts every WAV of a folder : <name>.out.wav (what the chip plays) and <name>.frames.txt. The gain is in the variable GAIN.
    static void Convert50805()
    {
        var dir = Environment.GetEnvironmentVariable("DIR"); var gain = double.Parse(Environment.GetEnvironmentVariable("GAIN") ?? "1", System.Globalization.CultureInfo.InvariantCulture); Directory.CreateDirectory(Path.Combine(dir, "out"));
        foreach (var f in Directory.GetFiles(dir, "*.wav"))
        {
            var w = WaveFile.Load(f, out var r).Select(v => (short)Math.Clamp(v * gain, -32767, 32767)).ToArray(); var enc = M50805Encoder.Encode(w, r); var fr = M50805Synth.DecodeFrames(enc, out var bits); var o = Play50805(enc); double lo = 0, a = 1 - Math.Exp(-2 * Math.PI * 60 / 10000.0);
            WaveFile.Save(o.Select(v => { lo += (v - lo) * a; return (short)Math.Clamp((v - lo) * 400, -32767, 32767); }).ToArray(), Path.Combine(dir, "out", Path.GetFileName(f)), 10000, 1);
            File.WriteAllLines(Path.Combine(dir, "out", Path.GetFileNameWithoutExtension(f) + ".txt"), fr.Select(v => string.Join(" ", v))); Console.WriteLine($"  {Path.GetFileName(f)} x{gain}: {fr.Count} frames, {bits} bits, clipped {100.0 * o.Count(v => Math.Abs(v) >= 63) / o.Length:0.0}%");
        }
    }

    // The demo of the VT32 (drums), VT369 (chords of 4 voices) and M50805 (voice), with the 2A03 for the bass and the melody.
    static void Demo2()
    {
        const int R = 33144, S = 7; var p = NewProject(ExpansionType.Vt32Mask | ExpansionType.Vt369Mask | ExpansionType.M50805Mask, out var song, 10); p.Name = "VT32, VT369 and M50805 demo"; p.Author = "Dream Update"; song.Name = "New chips demo 2"; p.Vt32Rate = 3; p.Vt369Rate = 3; p.ExpansionMixerSettings[ExpansionType.M50805].Override = true; p.ExpansionMixerSettings[ExpansionType.M50805].VolumeDb = -7;
        song.ChangeFamiStudioTempoGroove(new[] { S }, false); song.SetDefaultPatternLength(16 * S); song.InvalidateCumulativePatternCache(); var rnd = new Random(2);
        short[] Gen(double sec, Func<double, double> f) => Enumerable.Range(0, (int)(sec * R)).Select(i => (short)(Math.Clamp(f(i / (double)R), -1, 1) * 30000)).ToArray();
        DPCMSample Smp(string n, short[] w, int r = R) { var s = p.CreateDPCMSampleFromWavData(n, w, r); return s; }
        double ph = 0; var kick = Smp("Kick", Gen(0.28, t => { ph += 2 * Math.PI * (48 + 190 * Math.Exp(-t * 32)) / R; return Math.Sin(ph) * Math.Exp(-t * 11) * 1.1; }));
        double sl = 0; var snare = Smp("Snare", Gen(0.24, t => { var n = rnd.NextDouble() * 2 - 1; var h = n - sl; sl = n; return (0.42 * h + 0.25 * n) * Math.Exp(-t * 17) + 0.6 * Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t * 26); }));
        double hl = 0; double Hat(double t, double d) { var n = rnd.NextDouble() * 2 - 1; var h = n - hl; hl = n; return 0.42 * h * Math.Exp(-t * d); }
        var hat = Smp("Closed hat", Gen(0.07, t => Hat(t, 60))); var open = Smp("Open hat", Gen(0.3, t => Hat(t, 11))); var crash = Smp("Crash", Gen(1.3, t => Hat(t, 3.2) * 1.2));
        var kit = p.CreateInstrument(ExpansionType.None, "VT32 drums"); int k = 0; var dn = new Dictionary<DPCMSample, string>(); foreach (var s in new[] { kick, snare, hat, open, crash }) { kit.MapDPCMSample(C4 + k, s, 15); dn[s] = Note.GetFriendlyName(C4 + k); k++; }
        var keys = p.CreateInstrument(ExpansionType.None, "VT369 keys"); string[][] chords = { new[] { "E3", "G3", "B3", "D4" }, new[] { "C3", "E3", "G3", "B3" }, new[] { "G3", "B3", "D4", "F#4" }, new[] { "D3", "F#3", "A3", "C4" } };
        foreach (var n in chords.SelectMany(c => c).Distinct().ToArray())
        {
            var v = Note.FromFriendlyName(n); var f = 440 * Math.Pow(2, (v - Note.FromFriendlyName("A4")) / 12.0);
            keys.MapDPCMSample(v, Smp("Key " + n.Replace("#", "s"), Gen(1.0, t => (Math.Sin(2 * Math.PI * f * t + 1.6 * Math.Exp(-t * 5) * Math.Sin(2 * Math.PI * f * t)) * 0.75 + 0.15 * Math.Sin(2 * Math.PI * f * 4 * t) * Math.Exp(-t * 12)) * Math.Exp(-t * 1.9) * Math.Min(1, t * 300) * Math.Min(1, (1.0 - t) * 20))), 15);
        }
        var voice = p.CreateInstrument(ExpansionType.None, "M50805 voice"); string[] vn = { "famistudio", "dream", "bailar" };
        for (int i = 0; i < vn.Length; i++) { var w = WaveFile.Load(Path.Combine(Voices, $"demo-{vn[i]}.wav"), out var r); var a = Array.FindIndex(w, v => Math.Abs((int)v) > 700); var b = Array.FindLastIndex(w, v => Math.Abs((int)v) > 700); voice.MapDPCMSample(C4 + i, Smp("Voice " + vn[i], w[a..Math.Min(w.Length, b)], r), 15); }
        Instrument Sq(string n, int len, int from, int to, int duty) { var i = p.CreateInstrument(ExpansionType.None, n); var e = i.Envelopes[EnvelopeType.Volume]; e.Length = len; for (int j = 0; j < len; j++) e.Values[j] = (sbyte)Math.Round(from + (to - from) * j / (double)(len - 1)); var d = i.Envelopes[EnvelopeType.DutyCycle]; d.Length = 1; d.Values[0] = (sbyte)duty; return i; }
        var lead = Sq("Lead", 24, 12, 5, 1); var arp = Sq("Arp", 8, 7, 1, 2); var bass = p.CreateInstrument(ExpansionType.None, "Bass");
        void N(int type, int pat, int step, string n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, n, i, Math.Max(1, len * S - 1), vol);
        string[] roots = { "E2", "C2", "G2", "D2" }; string[] fifths = { "B2", "G2", "D3", "A2" };
        (int, string, int)[][] tune = { new[] { (0, "B4", 3), (3, "G4", 3), (6, "E4", 2), (8, "F#4", 2), (10, "G4", 4), (14, "A4", 2) }, new[] { (0, "G4", 6), (6, "E4", 2), (8, "G4", 4), (12, "B4", 4) }, new[] { (0, "D5", 3), (3, "B4", 3), (6, "G4", 4), (10, "A4", 2), (12, "B4", 4) }, new[] { (0, "A4", 6), (6, "F#4", 2), (8, "D4", 4), (12, "F#4", 2), (14, "A4", 2) } };
        N(ChannelType.M50805Speech, 0, 0, "C4", voice, 12, 15); N(ChannelType.M50805Speech, 1, 0, Note.GetFriendlyName(C4 + 1), voice, 12, 15); N(ChannelType.M50805Speech, 1 + 4, 0, Note.GetFriendlyName(C4 + 2), voice, 16, 15); N(ChannelType.M50805Speech, 9, 0, Note.GetFriendlyName(C4 + 1), voice, 16, 15);
        for (int b = 0; b < 10; b++)
        {
            var c = b % 4; if (b == 9) c = 0;
            foreach (var s in b == 9 ? new[] { 0 } : b < 2 ? new[] { 0, 8 } : new[] { 0, 3, 6, 10 }) for (int v = 0; v < 4; v++) N(ChannelType.Vt369Adpcm1 + v, b, s, chords[c][v], keys, b == 9 ? 9 : b < 2 ? 8 : 3 + (s == 10 ? 3 : 0), 5);
            if (b < 2 || b == 9) { if (b == 9) { N(ChannelType.Vt32Sample1, b, 0, dn[kick], kit, 3, 15); N(ChannelType.Vt32Sample2, b, 0, dn[crash], kit, 14, 15); N(ChannelType.Triangle, b, 0, "E2", bass, 9, 15); } continue; }
            foreach (var s in new[] { 0, 3, 6, 8, 11, 14 }) N(ChannelType.Triangle, b, s, s == 6 || s == 14 ? fifths[c] : roots[c], bass, 2, 15);
            foreach (var s in new[] { 0, 7, 10 }) N(ChannelType.Vt32Sample1, b, s, dn[kick], kit, 2, 15); foreach (var s in b == 8 ? new[] { 4, 12, 13, 14, 15 } : new[] { 4, 12 }) N(ChannelType.Vt32Sample1, b, s, dn[snare], kit, b == 8 && s > 11 ? 1 : 2, 15);
            for (int s = b == 2 || b == 6 ? 8 : 0; s < 16; s += 2) N(ChannelType.Vt32Sample2, b, s, dn[s == 14 ? open : hat], kit, 2, 15); if (b == 2 || b == 6) N(ChannelType.Vt32Sample2, b, 0, dn[crash], kit, 8, 15);
            if (b >= 4 && b != 5) foreach (var (s, n, l) in tune[c]) N(ChannelType.Square1, b, s, Down(n), lead, l, 12);
            if (b >= 6) for (int s = 0; s < 16; s += 1) N(ChannelType.Square2, b, s, chords[c][new[] { 0, 1, 2, 3, 2, 1, 3, 2 }[s % 8]], arp, 1, 9);
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var dir = Path.Combine(Demos, "VT32, VT369 and M50805 Demo"); Directory.CreateDirectory(dir); new ProjectFile().Save(p, Path.Combine(dir, "VT32, VT369 and M50805 demo.fms"));
        long M(params int[] t) => song.Channels.Select((c, i) => t.Contains(c.Type) ? 1L << i : 0).Aggregate((a, b) => a | b);
        foreach (var (n, m) in new[] { ("", -1L), (" - VT32 only", M(ChannelType.Vt32Sample1, ChannelType.Vt32Sample2)), (" - VT369 only", M(ChannelType.Vt369Adpcm1, ChannelType.Vt369Adpcm1 + 1, ChannelType.Vt369Adpcm1 + 2, ChannelType.Vt369Adpcm1 + 3)), (" - M50805 only", M(ChannelType.M50805Speech)) })
        { var w = Render(song, m); WaveFile.Save(w, Path.Combine(dir, $"VT32, VT369 and M50805 demo{n}.wav"), 44100, 1); Console.WriteLine($"  {(n == "" ? "all" : n),-15} {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}, at the limit {w.Count(v => Math.Abs((int)v) > 32700)}"); }
        PlayFrames(song, 5, (f, pl) => { if (f == 4) { var g = new NesApu.NesRegisterValues(); pl.GetRegisterValues(g); Console.WriteLine("  M50805 : " + string.Join(" ", g.M50805State.Take(6)) + " (max 7680 bits)"); } });
    }

    class FakeStream : IAudioStream
    {
        public GetBufferDataCallback Fill; public bool IsPlaying { get; private set; } public bool Stereo => false; public bool RecreateOnDeviceChanged => false; public int ImmediatePlayPosition => -1;
        public void Start(GetBufferDataCallback f, StreamStartingCallback s) { Fill = f; IsPlaying = true; s(); } public void Stop() => IsPlaying = false; public void PlayImmediate(short[] d, int r, float v, int c = 0) { } public void Dispose() { }
    }

    // The preview of a note (keyboard, piano roll) goes through another player than the songs : the pitch must be the same.
    static void Preview()
    {
        foreach (var pal in new[] { false, true })
        {
            var line = $"  {(pal ? "PAL " : "NTSC")} :";
            foreach (var (chip, mask, type, n) in new[] { ("VT32", ExpansionType.Vt32Mask, ChannelType.Vt32Sample2, 4), ("VT369", ExpansionType.Vt369Mask, ChannelType.Vt369Adpcm1 + 3, 4), ("VT02", ExpansionType.VT02Mask, ChannelType.Vt02Pcm, 1), ("MSM6585", ExpansionType.Msm6585Mask, ChannelType.Msm6585Adpcm, 1), ("uPD", ExpansionType.Upd7756Mask, ChannelType.Upd7756Adpcm, 1), ("3-bit", ExpansionType.Adpcm3BitMask, ChannelType.Adpcm3BitSample, 3), ("WR550400", ExpansionType.Wr550400Mask, ChannelType.Wr550400Adpcm, 2), ("2A03", 0, ChannelType.Dpcm, 1) })
                for (int q = 0; q < n; q++)
                {
                    var p = NewProject(mask, out var song, 1); p.PalMode = pal; if (chip == "VT32") p.Vt32Rate = q; if (chip == "VT369") p.Vt369Rate = q; if (chip == "3-bit") p.Adpcm3BitRate = q; if (chip == "WR550400") p.Wr550400Rate = q; var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.5, 0.9), 33144); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s0, 15); foreach (var s in p.Samples) s.Process();
                    var st = new FakeStream(); var pl = new InstrumentPlayer(st, pal, 44100, false, 0); pl.Start(p, pal); pl.PlayNote(song.Channels.First(c => c.Type == type).Index, new Note(C4) { Instrument = inst }); var o = new List<short>(); while (o.Count < 40000) o.AddRange(st.Fill(out _)); pl.Stop(); pl.Shutdown();
                    var w = o.ToArray(); line += $" {chip}{(n > 1 ? "/" + q : "")} {1200 * Math.Log2(Freq(w, 6000, 24000) / (440 * DPCMSampleRate.Frequencies[pal ? 1 : 0, 15] / 33144)):+0.0;-0.0}";
                }
            Console.WriteLine(line + " cents");
        }
    }

    static short[] Noise(int n) { var r = new Random(1); return Enumerable.Range(0, n).Select(i => (short)r.Next(-20000, 20000)).ToArray(); }

    static void M50805()
    {
        // 1) The phrases of the real ROM, against the Python model (which is compared with the recordings).
        int total = 0, same = 0; var skip = new Dictionary<int, int> { [0] = 12, [3] = 10, [6] = 12 }; var phrases = RomPhrases();
        foreach (var (s, bits) in phrases)
        {
            var o = Play50805(Pack(bits)); var m = WaveFile.Load(Path.Combine(Research, "M50805 research", "model vs real chip", $"sound{s}_model.wav"), out _); var k = skip.GetValueOrDefault(s);
            for (int i = 0; i < Math.Min(m.Length, o.Length - k); i++) { total++; if (m[i] == (int)o[i + k] * 512) same++; }
        }
        Console.WriteLine($"  C# against the Python model : {same} of {total} samples identical ({phrases.Count} phrases, {phrases.Values.Sum(b => b.Length)} bits)");
        // 2) Converter : the recordings of the real chip, back to frames. Compared with the frames that were really in the ROM.
        double e1 = 0; int voicedOk = 0, voicedN = 0; var pd = new List<double>(); double refBits = 0, encBits = 0, secs = 0; double md = 0, ml = 0;
        foreach (var (s, bits) in phrases)
        {
            var w = WaveFile.Load(Path.Combine(Dl, $"aerobics{s}.wav"), out var r); var sw = Stopwatch.StartNew(); var enc = M50805Encoder.Encode(w, r); e1 += sw.Elapsed.TotalMilliseconds;
            var a = M50805Synth.DecodeFrames(Pack(bits), out var b0); var b = M50805Synth.DecodeFrames(enc, out var b1); refBits += b0; encBits += b1; secs += w.Length / (double)r;
            for (int f = 0; f < Math.Min(a.Count, b.Count); f++) if (a[f][0] > 5 && b[f][0] > 0) { voicedN++; if ((a[f][1] > 0) == (b[f][1] > 0)) voicedOk++; if (a[f][1] > 0 && b[f][1] > 0) pd.Add(Math.Abs(12 * Math.Log2((b[f][1] + 1.0) / (a[f][1] + 1.0)))); }
            var (d, l) = MelDist(w.Select(v => v / 512.0).ToArray(), Play50805(enc)); md += d; ml += l;
            if (Environment.GetEnvironmentVariable("PITCH") != null) Console.WriteLine($"    {s} ROM / converter : " + string.Join(" ", Enumerable.Range(0, Math.Min(a.Count, b.Count)).Select(f => $"{a[f][0]}:{(a[f][1] > 0 ? a[f][1] + 1 : 0)}/{b[f][0]}:{(b[f][1] > 0 ? b[f][1] + 1 : 0)}")));
        }
        pd.Sort(); Console.WriteLine($"  converter on the real recordings : {secs:0.0} s in {e1:0} ms, {encBits / secs:0} bits/s (Bandai's ROM {refBits / secs:0}), voiced / unvoiced right {100.0 * voicedOk / voicedN:0.0}%, pitch error median {pd[pd.Count / 2]:0.00} semitones, over 1 semitone {100.0 * pd.Count(v => v > 1) / pd.Count:0.0}%, spectrum {md / 8:0.0} dB (shape {ml / 8:0.0} dB)");
        // 3) Other voices.
        foreach (var f in Directory.GetFiles(Voices, "*.wav").OrderBy(x => x))
        {
            var w = Norm(WaveFile.Load(f, out var r), 0.9); var sw = Stopwatch.StartNew(); var enc = M50805Encoder.Encode(w, r); var ms = sw.ElapsedMilliseconds; var o = Play50805(enc); var fr = M50805Synth.DecodeFrames(enc, out var n);
            var prep = AdpcmEncoder.Prepare(w, r, 10000, 0.002f).Select(v => v * 63 / 32768.0).ToArray(); var (d, l) = MelDist(prep, o); double R(double[] x) { double lo = 0, e = 0; foreach (var v in x) { lo += (v - lo) * 0.031; e += (v - lo) * (v - lo); } return Math.Sqrt(e / x.Length); }
            WaveFile.Save(o.Select(v => (short)(v * 512)).ToArray(), Path.Combine(Out, "m50805_" + Path.GetFileName(f)), 10000, 1); WaveFile.Save(prep.Select(v => (short)(v * 512)).ToArray(), Path.Combine(Out, "m50805_in_" + Path.GetFileName(f)), 10000, 1);
            Console.WriteLine($"  {Path.GetFileName(f)} : {w.Length / (double)r:0.0} s in {ms} ms, {n} bits, {100.0 * fr.Count(v => v[0] > 0 && v[1] > 0) / fr.Count:0}% voiced, pitch {fr.Where(v => v[0] > 0 && v[1] > 0).Select(v => 10000.0 / (v[1] + 1)).DefaultIfEmpty().Average():0} Hz, spectrum {d:0.0} dB (shape {l:0.0}), RMS {R(prep):0.0} -> {R(o):0.0}, clipped {100.0 * o.Count(v => Math.Abs(v) >= 63) / o.Length:0.00}%, constant part {o.Average():0.0}");
        }
        // 4) In a song : the output of the app against the output of the synthesizer, start time and speed included.
        {
            var p = NewProject(ExpansionType.M50805Mask, out var song, 4); p.M50805Circuit = false; /* the chip alone, see "m5circuit" */ var s1 = p.CreateDPCMSampleFromWavData("Speech", speech.Take(speechRate * 2).ToArray(), speechRate); var inst = p.CreateInstrument(ExpansionType.None, "S"); inst.MapDPCMSample(C4, s1, 15); Put(song, ChannelType.M50805Speech, 0, 0, "C4", inst, song.PatternLength * 3); song.InvalidateCumulativePatternCache();
            p.OverrideBassCutoffHz = true; p.BassCutoffHz = 2; var w = Render(song); Wav("m50805_song.wav", w); var o = Play50805(s1.GetM50805Data(15, false)); double best = -2, at = 0;
            var a = new double[40000]; for (int d = 0; d < 1600; d++) { double ab = 0, aa = 0, bb = 0; for (int i = 2000; i < 60000 && i + d < w.Length; i += 3) { var j = (int)(i * 10000 / 44100.0); if (j >= o.Length) break; ab += w[i + d] * o[j]; aa += (double)w[i + d] * w[i + d]; bb += o[j] * o[j]; } var c = ab / Math.Sqrt(aa * bb + 1e-9); if (c > best) { best = c; at = d; } }
            Console.WriteLine($"  in a song : correlation {best:0.0000} with the synthesizer, {at / 44.1:0.0} ms after the start of the song, peak {w.Max(v => Math.Abs((int)v))}");
            int[] st = null; var log = new List<string>(); PlayFrames(song, 60, (f, pl) => { var g = new NesApu.NesRegisterValues(); pl.GetRegisterValues(g); if (f % 20 == 10) log.Add($"frame {f}: {string.Join(" ", g.M50805State)}"); st = g.M50805State; }); foreach (var l in log) Console.WriteLine("    " + l);
        }
        foreach (var (nm, w) in new[] { ("silence", new short[5000]), ("1 sample", new short[] { 1000 }), ("empty", new short[0]), ("noise", Noise(30000)), ("sine 200 Hz", Sine(10000, 200, 1, 0.9)), ("sine 60 Hz", Sine(10000, 60, 1, 0.9)), ("sine 1.2 kHz", Sine(10000, 1200, 1, 0.9)) })
        { var e = M50805Encoder.Encode(w, 10000); var n = 0; var fr = e != null ? M50805Synth.DecodeFrames(e, out n) : null; Console.Write($"  {nm}: {(e == null ? "nothing" : $"{fr.Count} frames, {n} bits, {100 * fr.Count(v => v[1] > 0 && v[0] > 0) / fr.Count}% voiced, RMS {Math.Sqrt(w.Average(v => (double)v * v)) * 63 / 32768:0.0} -> {Math.Sqrt(Play50805(e).Average(v => v * v)):0.0}")};"); }
        Console.WriteLine();
    }
}
