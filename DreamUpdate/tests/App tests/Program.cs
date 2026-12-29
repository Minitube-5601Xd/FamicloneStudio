using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FamiStudio;

// Tests for FamiStudio: Dream Update, round 3 (YM2413, VT369, VT02 DMA, uPD7755C).
partial class Program
{
    static readonly string Root  = Environment.GetEnvironmentVariable("FAMICLONE_ROOT") ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../..")); // The "Dream Update" folder.
    static readonly string Research = Path.Combine(Root, "Chip research");
    static readonly string Dl    = Path.Combine(Research, "M50805 research", "aerobics forum wavs");
    static readonly string Out   = Path.Combine(Root, "Tests and tools", "App tests", "out");
    static readonly string Demos = Path.Combine(Root, "Demos (.fms, .wav)");
    static readonly string Opll  = Path.Combine(Out, "opll");

    static short[] speech; static int speechRate; static readonly int C4 = Note.FromFriendlyName("C4");

    // The tests use a copy of the settings, in "out/settings". The windows save the settings, and that must never change the real ones.
    static void OwnSettings()
    {
        var real = Path.Combine(Platform.SettingsDirectory, "FamiStudio.ini"); var dir = Path.GetFullPath("out/settings"); var ini = Path.Combine(dir, "FamiStudio.ini"); Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable("FAMICLONESTUDIO_SETTINGS", dir); if (Platform.SettingsDirectory != dir) throw new Exception("The tests must not use the real settings");
        if (!File.Exists(ini) && File.Exists(real)) try { File.Copy(real, ini); } catch (IOException) { }
    }

    static int Main(string[] args)
    {
        OwnSettings();
        if (args.Length > 1 && args[0] == "ui152") { Ui152(args[1]); return 0; }
        if (args.Length > 2 && args[0] == "ui160") { Ui160(args[1], args[2]); return 0; }
        if (args.Length > 1 && args[0] == "stereotnd") { Init.InitializeBaseSystems(true); StereoTnd(args[1]); return 0; }
        if (args.Length > 1 && args[0] == "same") { Init.InitializeBaseSystems(true); SameTwice(args[1]); return 0; }
        if (args.Length > 1 && args[0] == "ui170") { Ui170(args[1]); return 0; }
        if (args.Length > 2 && args[0] == "uivideo") { UiVideo(args[1], args[2]); return 0; }
        if (args.Length > 0 && args[0] == "ui") { UiShots(args.Skip(1).ToArray()); return 0; }
        Init.InitializeBaseSystems(true);
        var l = new List<short>();
        for (int i = 0; i < 8; i++) { l.AddRange(WaveFile.Load(Path.Combine(Dl, $"aerobics{i}.wav"), out speechRate)); l.AddRange(new short[speechRate / 10]); }
        speech = Norm(l.ToArray(), 0.9);

        foreach (var m in args)
        {
            var sw = Stopwatch.StartNew();
            Console.WriteLine($"##### {m}");
            switch (m)
            {
                case "tuning":   Tuning(); break;
                case "drums":    Drums(); break;
                case "sharing":  Sharing(); break;
                case "vt369enc": Vt369Enc(); break;
                case "vt369":    Vt369(); break;
                case "vt369dec": Vt369Dec(); break;
                case "dma":      Dma(); break;
                case "upd":      Upd(); break;
                case "save":     Save(); break;
                case "regs":     Regs(); break;
                case "limit":    Limit(); break;
                case "opllseq":  OpllSequences(); break;
                case "demo":     Demo(); break;
                case "mmc5eng":  Mmc5Engine(); break;
                case "vt32":     Vt32(); break;
                case "vt369rates": Vt369Rates(); break;
                case "vt369mix": Vt369Drivers(); break;
                case "onchips": OnChips(); break;
                case "m50805":   M50805(); break;
                case "m5conv":   Convert50805(); break;
                case "preview":  Preview(); break;
                case "demo2":    Demo2(); break;
                case "adpcm3":   Adpcm3(); break;
                case "m5circuit": M50805CircuitTest(); break;
                case "options":  Options(); break;
                case "tnd":      TndMode(); break;
                case "demo3":    Demo3(); break;
                case "wr":       Wr550400(); break;
                case "v151":     Changes151(); break;
                case "v152":     Changes152(); break;
                case "v153":     Chips153(); break;
                case "v154":     Chips154(args.Length > 1 ? args[1] : null); break;
                case "demo6":    Demo6(); break;
                case "demo7":    Demo7(); break;
                case "um":       Um5100(args.Length > 1 ? args[1] : null); break;
                case "stereo0": case "stereo1": case "stereo2": StereoTest(m[6..]); break;
                case "onechip0": case "onechip1": case "onechip2": case "onechip3": OneChip(m[7..]); break;
                case "nsfsongs0": case "nsfsongs1": case "nsfsongs2": NsfSongs(m[8..]); break;
                case "saveinst": SaveInstrument(); break;
                case "regrows": RegisterRows(); break;
                case "update": UpdateCheck.Run(args.Skip(1).ToArray()); break;
            case "nsfdmc": NsfDmcLevel(); break;
                case "stereospeed": StereoSpeed(); break;
                case "manysongs": ManySongs(); break;
                case "playstop0": case "playstop1": PlayStop(m[8..]); break;
                case "vt32rom":  Vt32Rom(args.Length > 1 ? args[1] : null); break;
                case "d6":       LpcD6(args.Length > 1 ? args[1] : null); break;
                case "tables":   Tables154(args.Length > 1 ? args[1] : null); break;
                case "demohash": DemoHashes(args.Length > 1 ? args[1] : null); break;
                case "speed":    Speed(); break;
                case "poly":     Poly(); break;
                case "console":  ConsoleSounds(); break;
                case "um6561":   Um6561Test(); break;
                case "polystereo": PolyStereo(); break;
                case "allchips": AllChips(args[1]); break;
                case "recover1": case "recover2": case "recover3": Recover(m[7] - '0', args.Length > 1 ? args[1] : null); break;
                case "lockedfile": LockedFile(args[1]); break;
                case "selectionmenu": SelectionMenu(args[1]); break;
                case "encoders": EncodersTest(args.Skip(1).ToArray()); break;
                case "slow": SlowThings(args[1]); break;
                case "integrity": Integrity(args.Skip(1).ToArray()); break;
                case "fuzz":     Fuzz(args[1], args.Length > 2 ? int.Parse(args[2]) : 1, args.Length > 3 ? int.Parse(args[3]) : 40, args.Length > 4 ? args[4] : null); break;
                case "updlevel": UpdLevel(); break;
                case "asderboard": AsderBoardTest(); break;
                case "mxm1":     Mxm1Test(); break;
                case "closeness": Closeness(null); break;
                case "polydbg":  PolyDebug(); break;
                case "polyrom":  PolyRom(args.Length > 1 ? args[1] : null); return 0;
                case "polysongs": PolySongs(); return 0;
                case "polyvoices": PolyVoices(); break;
                case "polyheavy": PolyHeavy(); return 0;
                case "voice":    VoiceFromText(); break;
                case "synthloops": SynthLoops(args.Length > 1 ? args[1] : null); break;
                case "synthdpcm": SynthDpcm(); break;
                case "synthclicks": SynthClicks(); break;
                case "synthpresets": SynthPresets(args.Length > 1 ? args[1] : null); break;
                case "synthoctaves": SynthOctaves(); break;
                case "synthsave": SynthSave(); break;
                case "synthpoly": SynthPoly(args.Length > 1 ? args[1] : null); break; case "synthpolyrom": SynthPolyRom(); break;
                case "synthkits": SynthKits(args.Length > 1 ? args[1] : null); break;
                case "demosynth": DemoSynth(args[1]); break;
                case "cleandpcm": CleanDpcm(); break;
                case "asder":    AsderApple(args.Length > 1 ? args[1] : null); break;
                case "asdervoices": AsderVoices(args.Length > 1 ? int.Parse(args[1]) : 0, args.Length > 2 ? int.Parse(args[2]) : 1); break;
                case "speechhash": SpeechHashes(); break;
                case "tmsdump":  Tms5220Dump(); break;
                case "tmsvoices": Voices5220(); break;
                case "demo4":    Demo4(); break;
                case "demo5":    Demo5(); break;
                case "songs":    if (args.Length > 3) DemoStems(args[1], int.Parse(args[2]), int.Parse(args[3])); else DemoSong(args[1]); return 0;
                case "lower":    LowerFirstDemos(); break;
                case "ranges":   DemoRanges(); break;
            }
            Console.WriteLine($"      ({sw.ElapsedMilliseconds} ms)");
        }
        return 0;
    }

    static short[] Norm(short[] w, double peak) { var max = Math.Max(1, w.Max(x => Math.Abs((int)x))); return w.Select(x => (short)Math.Round(x * peak * 32767.0 / max)).ToArray(); }
    static short[] Sine(int rate, double f, double s, double a) => Enumerable.Range(0, (int)(rate * s)).Select(i => (short)Math.Round(Math.Sin(2 * Math.PI * f * i / rate) * a * 32767)).ToArray();

    static readonly System.Reflection.Assembly Asm = typeof(Project).Assembly;
    static short[] Render(Song song, long mask = -1L, int rate = 44100)
    {
        short[] res = null;
        Action<short[], int, string> cb = (smp, nc, fn) => res = smp;
        Asm.GetType("FamiStudio.AudioExportUtils").GetMethod("Save").Invoke(null, new object[] { song, "x.wav", rate, 1, 0, mask, false, false, false, null, 0, false, false, cb });
        return res;
    }
    static void Wav(string name, short[] s, int rate = 44100) => WaveFile.Save(s, Path.Combine(Out, name), rate, 1);

    // Plays the song frame by frame, calling "f" after each one.
    static void PlayFrames(Song song, int frames, Action<int, BasePlayer> f)
    {
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var pub = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        var t = Asm.GetType("FamiStudio.WavPlayer");
        var p = Activator.CreateInstance(t, new object[] { 44100, false, false, 1, -1L, 0, NesApu.TND_MODE_SINGLE });
        t.GetField("samples", bf).SetValue(p, new List<short>());
        t.GetMethod("BeginPlaySong", pub).Invoke(p, new object[] { song });
        for (int i = 0; i < frames; i++) { t.GetMethod("PlaySongFrame", pub).Invoke(p, null); f(i, (BasePlayer)p); }
    }

    static double Freq(short[] s, int start, int count, double rate = 44100)
    {
        // Autocorrelation peak with parabolic interpolation, over long lags for precision, then refine with phase.
        var x = new double[count]; double m = 0; for (int i = 0; i < count; i++) m += s[start + i]; m /= count;
        for (int i = 0; i < count; i++) x[i] = (s[start + i] - m) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / count));
        double best = 0, bf = 0;
        double Mag(double f) { double re = 0, im = 0, w = 2 * Math.PI * f / rate; double c = Math.Cos(w), sn = Math.Sin(w), cr = 1, ci = 0; for (int i = 0; i < count; i++) { re += x[i] * cr; im += x[i] * ci; var t = cr * c - ci * sn; ci = cr * sn + ci * c; cr = t; } return re * re + im * im; }
        for (double f = 25; f < 5000; f *= 1.002) { var g = Mag(f); if (g > best) { best = g; bf = f; } }
        for (double st = bf * 0.001; st > bf * 1e-7; st /= 2) { while (true) { var a = Mag(bf + st); var b = Mag(bf - st); if (a > best) { best = a; bf += st; } else if (b > best) { best = b; bf -= st; } else break; } }
        return bf;
    }

    static Note Put(Song song, int type, int pat, int time, string n, Instrument inst, int dur, int vol = -1)
    {
        var ch = song.GetChannelByType(type);
        var p = ch.PatternInstances[pat] ?? ch.CreatePatternAndInstance(pat);
        var note = p.GetOrCreateNoteAt(time);
        note.Value = (byte)Note.FromFriendlyName(n); note.Instrument = inst; note.Duration = dur;
        if (vol >= 0) note.Volume = (byte)vol;
        return note;
    }

    static Project NewProject(int mask, out Song song, int len = 4)
    {
        var p = new Project(); p.SetExpansionAudioMask(mask); song = p.CreateSong("Test"); song.SetLength(len); return p;
    }

    // Tuning of each FM channel over the whole range, with a pure sine carrier.
    static void Tuning()
    {
        var p = NewProject(ExpansionType.Ym2413Mask, out var song, 9);
        var inst = p.CreateInstrument(ExpansionType.Ym2413, "Sine");
        byte[] sine = { 0x20, 0x21, 0x3f, 0x00, 0xf0, 0xf0, 0x0f, 0x0f }; // Modulator silent.
        Array.Copy(sine, inst.Vrc7PatchRegs, 8); inst.Vrc7Patch = 0;
        string[] notes = { "A1", "A2", "A3", "C4", "A4", "C5", "A5", "A6" };
        var L = song.PatternLength;
        for (int c = 0; c < 9; c++)
            for (int n = 0; n < notes.Length; n++)
                Put(song, ChannelType.Ym2413Fm1 + c, c, n * (L / 8), notes[n], inst, L / 8 - 2);
        song.InvalidateCumulativePatternCache();
        var w = Render(song); double worst = 0; var fl = 44100 / 60.0988;
        for (int c = 0; c < 9; c++)
        {
            var line = $"  FM {c + 1}: ";
            for (int n = 0; n < notes.Length; n++)
            {
                var f = Freq(w, (int)((c * L + n * (L / 8) + 3) * fl), 10000);
                var target = 440.0 * Math.Pow(2, (Note.FromFriendlyName(notes[n]) - Note.FromFriendlyName("A4")) / 12.0);
                var cents = 1200 * Math.Log2(f / target); worst = Math.Max(worst, Math.Abs(cents));
                line += $"{notes[n]} {f:0.00} ({cents:+0.0;-0.0}c)  ";
            }
            if (c == 0 || c == 8) Console.WriteLine(line);
        }
        Console.WriteLine($"  worst error {worst:0.00} cents, 9 channels x {notes.Length} notes");
    }

    static readonly string[] DrumNames = { "Bass drum", "Snare", "Tom", "Cymbal", "Hi-hat" };
    static void Drums()
    {
        var p = NewProject(ExpansionType.Ym2413Mask, out var song, 5);
        var inst = p.CreateInstrument(ExpansionType.Ym2413, "Drums");
        for (int d = 0; d < 5; d++)
            for (int i = 0; i < 4; i++)
                Put(song, ChannelType.Ym2413BassDrum + d, d, i * 40, "C4", inst, 30, i == 1 ? 10 : i == 2 ? 5 : 15);
        song.InvalidateCumulativePatternCache();
        var w = Render(song); Wav("ym2413_drums.wav", w);
        var fl = 44100 / 60.0988;
        for (int d = 0; d < 5; d++)
        {
            var peaks = Enumerable.Range(0, 4).Select(i => { var s = (int)((d * song.PatternLength + i * 40) * fl); return w.Skip(s).Take((int)(38 * fl)).Max(v => Math.Abs((int)v)); }).ToArray();
            Console.WriteLine($"  {DrumNames[d],-10} peaks at volume 15/10/5/15 : {string.Join(" ", peaks)}  ({20 * Math.Log10(peaks[1] / (double)peaks[0]):0.0} dB, {20 * Math.Log10(peaks[2] / (double)peaks[0]):0.0} dB; the chip : 3 dB per step = -15, -30)");
        }
        PlayFrames(song, 12, (f, pl) => { if (f == 0) { var a = NesApu.GetYm2413Apu(NesApu.APU_WAV_EXPORT); Console.WriteLine("  regs after first bass drum : $0E=" + a.GetCpuRegister(0x0e).ToString("X2") + " $16-18=" + string.Join(",", new[] { 0x16, 0x17, 0x18 }.Select(r => a.GetCpuRegister(r).ToString("X2"))) + " $26-28=" + string.Join(",", new[] { 0x26, 0x27, 0x28 }.Select(r => a.GetCpuRegister(r).ToString("X2"))) + "  (Yamaha : 20,50,C0 / 05,05,01)"); } });
    }

    static void Sharing()
    {
        var p = NewProject(ExpansionType.Ym2413Mask, out var song, 2);
        var inst = p.CreateInstrument(ExpansionType.Ym2413, "Organ"); inst.Vrc7Patch = 8;
        Put(song, ChannelType.Ym2413Fm1, 0, 0, "C3", inst, 150);
        Put(song, ChannelType.Ym2413Fm7, 0, 0, "C4", inst, 100);
        Put(song, ChannelType.Ym2413Fm8, 0, 0, "E4", inst, 100);
        Put(song, ChannelType.Ym2413BassDrum, 0, 30, "C4", inst, 10);
        Put(song, ChannelType.Ym2413HiHat, 0, 40, "C4", inst, 10);
        Put(song, ChannelType.Ym2413Fm9, 0, 60, "G4", inst, 20);
        Put(song, ChannelType.Ym2413Snare, 0, 90, "C4", inst, 10);
        song.InvalidateCumulativePatternCache();
        string last = "";
        PlayFrames(song, 160, (f, pl) =>
        {
            var a = NesApu.GetYm2413Apu(NesApu.APU_WAV_EXPORT);
            string K(int c) => (a.GetCpuRegister(0x20 + c) & 0x10) != 0 ? "ON " : "off";
            var s = $"rhythm {(a.CpuRhythmMode ? "ON " : "off")} drum keys {a.GetCpuRegister(0x0e) & 31:X2}  FM1 {K(0)} FM7 {K(6)} FM8 {K(7)} FM9 {K(8)}";
            if (s != last) Console.WriteLine($"  frame {f,3}: {s}");
            last = s;
        });
    }

    static double Snr(double[] a, double[] b) { double s = 0, n = 0; for (int i = 0; i < a.Length; i++) { s += a[i] * a[i]; n += (a[i] - b[i]) * (a[i] - b[i]); } return 10 * Math.Log10(s / Math.Max(n, 1e-9)); }

    static void Vt369Enc()
    {
        var rate = (float)Vt369Apu.GetSampleRate(Vt369Apu.DefaultRate, false);
        var sines = new (string, short[], int)[] { ("speech 10 kHz", speech, speechRate), ("sine 440 Hz", Sine(33144, 440, 1, 0.9), 33144), ("sine 2 kHz", Sine(33144, 2000, 1, 0.9), 33144), ("quiet sine -30 dB", Sine(33144, 440, 1, 0.03), 33144) };
        foreach (var (name, w, r) in sines)
        {
            var sw = Stopwatch.StartNew();
            var data = AdpcmEncoder.EncodeVt369(w, r, rate); sw.Stop();
            var dec = AdpcmEncoder.DecodeVt369(data).Select(v => (double)v).ToArray();
            // Reference : what the encoder aims for (resampled wave, 8 bits).
            var prep = AdpcmEncoder.Prepare(w, r, rate, 0.004f);
            var tgt = dec.Select((_, i) => i < prep.Length ? prep[i] / 256.0 : 0).ToArray();
            var pcm8 = tgt.Select(v => Math.Clamp(Math.Round(v), -128, 127)).ToArray();
            var headers = Enumerable.Range(0, data.Length / 25).Select(i => data[i * 25]).ToArray();
            Console.WriteLine($"  {name,-18}: {data.Length} bytes, {w.Length / (double)r:0.00} s in {sw.ElapsedMilliseconds} ms, SNR {Snr(tgt, dec):0.0} dB (8-bit PCM {Snr(tgt, pcm8):0.0}), modes {string.Join("/", Enumerable.Range(0, 4).Select(m => headers.Count(h => ((h >> 4) & 3) == m)))}, $FF headers {headers.Count(h => h == 255)}, last {dec[^1]}");
        }
    }

    // Random data for the C decoder of the emulator, compared byte by byte outside.
    static void Vt369Dec()
    {
        var rnd = new Random(7); var data = new byte[25 * 20000 + 1];
        rnd.NextBytes(data);
        for (int i = 0; i < 20000; i++) if (data[i * 25] == 0xff) data[i * 25] = (byte)rnd.Next(255);
        data[^1] = 0xff;
        File.WriteAllBytes(Path.Combine(Out, "vt369_random.bin"), data);
        File.WriteAllBytes(Path.Combine(Out, "vt369_random_cs.raw"), AdpcmEncoder.DecodeVt369(data).Select(v => (byte)(sbyte)v).ToArray());
        // Same thing with the chip itself, clocked by the voices.
        var apu = new Vt369Apu(false, 44100, 16, 0, 14000); apu.SetVolume(1); apu.StartVoice(0, 0, data, false);
        Console.WriteLine($"  20000 random frames, {20000 * 48} samples written");
    }

    static void Vt369()
    {
        var p = NewProject(ExpansionType.Vt369Mask, out var song, 5); p.Vt369Mix = Vt369Apu.Mix16Bits;
        var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.0, 0.9), 33144);
        var s1 = p.CreateDPCMSampleFromWavData("Speech", speech, speechRate);
        var inst = p.CreateInstrument(ExpansionType.None, "Samples");
        inst.MapDPCMSample(Note.FromFriendlyName("C4"), s0, 15); inst.MapDPCMSample(Note.FromFriendlyName("D4"), s1, 15);
        var L = song.PatternLength;
        Put(song, ChannelType.Vt369Adpcm1, 0, 0, "C4", inst, L);                 // One voice.
        for (int v = 0; v < 4; v++) Put(song, ChannelType.Vt369Adpcm1 + v, 1, 0, "C4", inst, L); // 4 voices in phase : clips.
        Put(song, ChannelType.Vt369Adpcm2, 2, 0, "C4", inst, L, 7);              // Volume 7.
        Put(song, ChannelType.Vt369Adpcm3, 3, 0, "D4", inst, L);
        song.InvalidateCumulativePatternCache();
        var w = Render(song); Wav("vt369_test.wav", w); var fl = 44100 / 60.0988;
        int Pk(int pat) => w.Skip((int)((pat * L + 10) * fl)).Take(20000).Max(v => Math.Abs((int)v));
        Console.WriteLine($"  sine : {Freq(w, (int)(8 * fl), 26000):0.000} Hz (440), peak 1 voice {Pk(0)}, 4 voices in phase {Pk(1)} (x{Pk(1) / (double)Pk(0):0.00}, clips at 2.02), volume 7 {Pk(2)} (x{Pk(2) / (double)Pk(0):0.000}, expected {Math.Round(7 * 127 / 15.0) / 127:0.000})");
    }

    static void Dma()
    {
        foreach (var dma in new[] { false, true })
        {
            var p = NewProject(ExpansionType.VT02Mask, out var song, 3); p.Vt02PcmDma = dma;
            var s0 = p.CreateDPCMSampleFromWavData("Sine", Sine(33144, 440, 1.2, 0.9), 33144);
            var inst = p.CreateInstrument(ExpansionType.None, "Samples");
            inst.MapDPCMSample(Note.FromFriendlyName("C4"), s0, 15);
            var L = song.PatternLength;
            Put(song, ChannelType.Vt02Pcm, 0, 0, "C4", inst, L);
            Put(song, ChannelType.Vt02Pcm, 1, 0, "C4", inst, L);
            Put(song, ChannelType.Dpcm, 1, 30, "C4", inst, 60); // DPCM starts in the middle of the PCM.
            song.InvalidateCumulativePatternCache();
            var all = Render(song); var pcm = Render(song, 1L << song.GetChannelByType(ChannelType.Vt02Pcm).Index); var fl = 44100 / 60.0988;
            Wav($"vt02_pcm_{(dma ? "dma" : "cpu")}.wav", all);
            double Rms(short[] x, double f0, double f1) { var a = x.Skip((int)(f0 * fl)).Take((int)((f1 - f0) * fl)).Select(v => (double)v).ToArray(); return Math.Sqrt(a.Average(v => v * v)); }
            Console.WriteLine($"  {(dma ? "DMA" : "CPU")} : {Freq(pcm, 2000, 26000):0.000} Hz, PCM level before / after the DPCM starts : {Rms(pcm, L + 5, L + 29):0} / {Rms(pcm, L + 32, L + 55):0}");
            var ctrl = new List<string>(); byte last = 0;
            PlayFrames(song, L + 40, (f, pl) => { var r = new NesApu.NesRegisterValues(); pl.GetRegisterValues(r); var v = r.Vt02Regs[0x10]; if (v != last || f == 0) ctrl.Add($"frame {f}: ${v:X2}"); last = v; });
            Console.WriteLine("        $4030 : " + string.Join(", ", ctrl));
        }
        foreach (var n in new[] { 1, 2, 16, 17, 18, 4080, 4081, 4082, 4098, 4099, 10000 }) Console.Write($" {n}->{Vt02Apu.GetDmaLength(n)}");
        Console.WriteLine("  (DMA lengths, transfers of 16 n + 1 bytes, 4081 max)");
    }

    static void Upd()
    {
        foreach (var secs in new[] { 1.0, 3.0, 5.0 })
        {
            var p = NewProject(ExpansionType.Upd7756Mask, out var song, 1);
            var inst = p.CreateInstrument(ExpansionType.None, "Samples");
            var parts = 3; for (int i = 0; i < parts; i++)
            {
                var part = new short[(int)(speechRate * secs / parts)]; for (int j = 0; j < part.Length; j++) part[j] = speech[(j + i * 9000) % speech.Length];
                inst.MapDPCMSample(Note.MusicalNoteC4 + i, p.CreateDPCMSampleFromWavData("S" + i, part, speechRate), 15);
                var nt = Put(song, ChannelType.Upd7756Adpcm, 0, i * 40, "C4", inst, 35); nt.Value = (byte)(Note.MusicalNoteC4 + i);
            }
            song.InvalidateCumulativePatternCache();
            var size = 0; PlayFrames(song, 2, (f, pl) => size = NesApu.GetUpd7756Apu(NesApu.APU_WAV_EXPORT).ProjectRomSize);
            Console.WriteLine($"  {secs} s of speech in {parts} samples : {size} bytes -> {Upd7756RegisterViewer.GetChipString(size)}");
        }
    }

    static Project Everything()
    {
        var p = NewProject(ExpansionType.Ym2413Mask | ExpansionType.Vt369Mask | ExpansionType.VT02Mask | ExpansionType.Upd7756Mask | ExpansionType.Msm6585Mask | ExpansionType.Mmc5Mask | ExpansionType.Vt32Mask | ExpansionType.M50805Mask | ExpansionType.Adpcm3BitMask | ExpansionType.Wr550400Mask, out var song, 2);
        p.Vt02PcmDma = true; p.Wr550400Rate = 1; p.Vt32Rate = 1; p.Vt32Pcm = true; p.Vt369Rate = 2; p.Vt369Mix = Vt369Apu.Mix8BitsX2;
        var s1 = p.CreateDPCMSampleFromWavData("Speech", speech, speechRate);
        var inst = p.CreateInstrument(ExpansionType.None, "Samples"); inst.MapDPCMSample(Note.FromFriendlyName("C4"), s1, 15);
        var fm = p.CreateInstrument(ExpansionType.Ym2413, "Harpsichord"); fm.Vrc7Patch = 11;
        var cu = p.CreateInstrument(ExpansionType.Ym2413, "Mine"); cu.Vrc7PatchRegs[0] = 0x71; cu.Vrc7PatchRegs[1] = 0x23; cu.Vrc7PatchRegs[5] = 0xf4; cu.Vrc7PatchRegs[7] = 0x26; cu.Vrc7Patch = 0; cu.Vrc7OverrideRelease = true;
        for (int c = 0; c < 9; c++) Put(song, ChannelType.Ym2413Fm1 + c, 0, c * 8, "C" + (2 + c % 4), c % 2 == 0 ? fm : cu, 20);
        for (int d = 0; d < 5; d++) Put(song, ChannelType.Ym2413BassDrum + d, 1, d * 12, "C4", fm, 10);
        for (int v = 0; v < 4; v++) Put(song, ChannelType.Vt369Adpcm1 + v, 0, v * 20, "C4", inst, 60, 15 - v * 3);
        foreach (var t in new[] { ChannelType.Vt02Pcm, ChannelType.Upd7756Adpcm, ChannelType.Msm6585Adpcm, ChannelType.Mmc5Dpcm, ChannelType.Dpcm, ChannelType.Vt32Sample1, ChannelType.Vt32Sample2, ChannelType.M50805Speech, ChannelType.Adpcm3BitSample, ChannelType.Wr550400Adpcm }) Put(song, t, 1, 0, "C4", inst, 100);
        song.InvalidateCumulativePatternCache();
        return p;
    }

    static void Save()
    {
        var p = Everything(); var f1 = Path.Combine(Out, "everything.fms"); var t1 = Path.Combine(Out, "everything1.txt"); var t2 = Path.Combine(Out, "everything2.txt");
        Console.WriteLine($"  {p.Songs[0].Channels.Length} channels : " + string.Join(", ", p.Songs[0].Channels.Select(c => c.NameWithExpansion)));
        new ProjectFile().Save(p, f1); var ver = BitConverter.ToInt32(File.ReadAllBytes(f1), 4);
        var q = new ProjectFile().Load(f1);
        var txt = Asm.GetType("FamiStudio.FamistudioTextFile"); 
        bool SaveTxt(Project pr, string fn) => (bool)txt.GetMethod("Save").Invoke(Activator.CreateInstance(txt), new object[] { pr, fn, pr.Songs.Select(s => s.Id).ToArray(), false, FamiStudioTextFlags.None });
        SaveTxt(p, t1); SaveTxt(q, t2);
        Console.WriteLine($"  binary : version {ver}, VT02 DMA {q.Vt02PcmDma}, VT32 PCM {q.Vt32Pcm} rate {q.Vt32Rate}, VT369 rate {q.Vt369Rate} mixing {q.Vt369Mix}, text dump before / after identical : {File.ReadAllText(t1) == File.ReadAllText(t2)}");
        var r = (Project)txt.GetMethod("Load").Invoke(Activator.CreateInstance(txt), new object[] { t1 });
        var t3 = Path.Combine(Out, "everything3.txt"); SaveTxt(r, t3);
        Console.WriteLine($"  text round trip identical : {File.ReadAllText(t1) == File.ReadAllText(t3)}");
        var a = Render(p.Songs[0]); var b = Render(q.Songs[0]); var c = Render(r.Songs[0]);
        Console.WriteLine($"  audio identical after binary {a.SequenceEqual(b)}, after text {a.SequenceEqual(c)}, peak {a.Max(v => Math.Abs((int)v))}"); Wav("everything.wav", a);
        // The text format only keeps the DMC version of the samples (like the original FamiStudio), so compare a song without samples too.
        {
            var fm = NewProject(ExpansionType.Ym2413Mask, out var s, 1); var fi = fm.CreateInstrument(ExpansionType.Ym2413, "Mine"); fi.Vrc7PatchRegs[0] = 0x31; fi.Vrc7PatchRegs[1] = 0x22; fi.Vrc7PatchRegs[5] = 0xd4; fi.Vrc7Patch = 0;
            for (int j = 0; j < 6; j++) Put(s, ChannelType.Ym2413Fm1 + j, 0, j * 6, "E" + (2 + j % 4), fi, 60); for (int k = 0; k < 5; k++) Put(s, ChannelType.Ym2413BassDrum + k, 0, k * 20, "C4", fi, 10);
            s.InvalidateCumulativePatternCache(); var tf = Path.Combine(Out, "fm.txt"); SaveTxt(fm, tf);
            var back = (Project)txt.GetMethod("Load").Invoke(Activator.CreateInstance(txt), new object[] { tf });
            Console.WriteLine($"  FM only song, audio identical after text {Render(s).SequenceEqual(Render(back.Songs[0]))}");
        }
        // Versions : a project only gets the newest version if it needs it.
        foreach (var (m, d, r9) in new[] { (ExpansionType.Vt369Mask, false, -1), (0, false, 0), (ExpansionType.Vrc7Mask, false, 0), (ExpansionType.VT02Mask, false, 0), (ExpansionType.VT02Mask, true, 0), (ExpansionType.Msm6585Mask, false, 0), (ExpansionType.Ym2413Mask, false, 0), (ExpansionType.Vt369Mask, false, 0), (ExpansionType.Vt369Mask, false, 3), (ExpansionType.Vt32Mask, false, 0), (ExpansionType.M50805Mask, false, 0), (ExpansionType.Adpcm3BitMask, false, 0), (ExpansionType.Wr550400Mask, false, 0) })
        {
            var x = NewProject(m, out _); x.Vt02PcmDma = d; x.Vt369Rate = Math.Max(0, r9); if (r9 >= 0) x.Vt369Mix = Vt369Apu.Mix16Bits; var fx = Path.Combine(Out, "v.fms"); new ProjectFile().Save(x, fx);
            Console.Write($"  {(m == 0 ? "2A03" : ExpansionType.GetStringForMask(m, true))}{(d ? "+DMA" : "")}{(r9 > 0 ? "+rate" : r9 < 0 ? "+8 bits" : "")} v{BitConverter.ToInt32(File.ReadAllBytes(fx), 4)}{(new ProjectFile().Load(fx) == null ? " LOAD FAILED" : "")}");
        }
        Console.WriteLine();
    }

    static void Regs()
    {
        var p = Everything(); Asm.GetType("FamiStudio.Settings").GetField("ShowRegisterViewer").SetValue(null, true);
        var regs = new NesApu.NesRegisterValues(); var viewers = p.GetActiveExpansions().Select(e => RegisterViewer.CreateForExpansion(e, regs)).ToArray(); int n = 0, err = 0;
        PlayFrames(p.Songs[0], p.Songs[0].PatternLength * 2, (f, pl) =>
        {
            pl.GetRegisterValues(regs);
            foreach (var v in viewers)
            {
                var lines = new List<string>();
                void Eval(RegisterViewerRow row)
                {
                    try
                    {
                        string val;
                        if (row.CustomDraw != null) val = "(draw)";
                        else if (row.GetValue != null) val = row.GetValue().ToString();
                        else { val = ""; for (var r = row.AddStart; r <= row.AddEnd; r++) for (var s = row.SubStart; s <= row.SubEnd; s++) val += $"${regs.GetRegisterValue(v.Expansion, r, out _, s):X2} "; }
                        n++; lines.Add($"{row.Label}: {val}");
                    }
                    catch (Exception e) { if (err++ < 5) Console.WriteLine($"  EXCEPTION {v.GetType().Name} {row.Label} {e.Message}"); }
                }
                foreach (var row in v.RegisterRows) Eval(row);
                for (int i = 0; i < v.GetNumInterpreterRows(p); i++) { lines.Add($"[{v.InterpreterLabels[i]}]"); foreach (var row in v.InterpeterRows[i]) Eval(row); }
                if ((f == 70 || f == p.Songs[0].PatternLength + 50) && (v is Ym2413RegisterViewer || v is Vt369RegisterViewer || v is Upd7756RegisterViewer || v is Vt02RegisterViewer || v is Vt32RegisterViewer || v is M50805RegisterViewer || v is Adpcm3BitRegisterViewer || v is Wr550400RegisterViewer || v is Msm6585RegisterViewer)) Console.WriteLine($"  frame {f} {v.GetType().Name} : {string.Join(" | ", lines)}");
            }
        });
        Console.WriteLine($"  {n} rows evaluated, {err} exceptions");
    }

    // Runs the register sequences of "YM2413 vs Nuked-OPLL" through the emulator that is in FamiStudio.
    static void OpllSequences()
    {
        Directory.CreateDirectory(Opll); long total = 0; var sw = Stopwatch.StartNew();
        System.Threading.Tasks.Parallel.ForEach(Directory.GetFiles(Opll, "*.len"), f =>
        {
            var b = f.Substring(0, f.Length - 4); var w = File.ReadAllLines(b + ".txt").Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
            int n = int.Parse(File.ReadAllText(f)), p = 0; var o = new FamiStudio.Opll();
            using var s = new BinaryWriter(File.Create(b + ".fs"));
            for (int i = 0; i < n; i++)
            {
                while (p < w.Length && w[p][0] <= i) { o.WriteRegister(w[p][1], w[p][2]); p++; }
                o.Clock(); int m = 0, r = 0; for (int k = 0; k < 9; k++) m += o.Outputs[k]; for (int k = 9; k < 14; k++) r += o.Outputs[k];
                s.Write((short)m); s.Write((short)r);
            }
            System.Threading.Interlocked.Add(ref total, n);
        });
        Console.WriteLine($"  {total} samples, {total / 49716.0:0.0} s of audio in {sw.ElapsedMilliseconds} ms");
    }

    static string Down(string n) => Note.GetFriendlyName(Note.FromFriendlyName(n) - 12); // The melodies of the demos are an octave lower since 1.5.4.

    // The demo song, and the registers that FamiStudio writes to play it.
    static void Demo()
    {
        var p = NewProject(ExpansionType.Ym2413Mask, out var song, 9); p.Name = "YM2413 (OPLL) demo"; p.Author = "Dream Update"; song.Name = "OPLL demo";
        song.ChangeFamiStudioTempoGroove(new[] { 7 }, false); song.SetDefaultPatternLength(16 * 7); song.InvalidateCumulativePatternCache();
        Instrument I(string n, int patch, int decay = 0)
        {
            var i = p.CreateInstrument(ExpansionType.Ym2413, n); i.Vrc7Patch = (byte)patch;
            if (decay > 0) { var e = i.Envelopes[EnvelopeType.Volume]; e.Length = decay; for (int k = 0; k < decay; k++) e.Values[k] = (sbyte)Math.Max(15 - k * 15 / decay, 4); }
            return i;
        }
        var lead = I("Trumpet", 7); var bass = I("Acoustic bass", 14); var keys = I("Electric piano", 3); var vib = I("Vibraphone", 12); var organ = I("Organ", 8); var harp = I("Harpsichord", 11); var kit = I("Drums", 1);
        const int S = 7; // Frames per 16th note.
        void N(int type, int pat, int step, string n, Instrument i, int len, int vol) => Put(song, type, pat, step * S, n, i, Math.Max(1, len * S - 1), vol);
        string[][] chords = { new[] { "D3", "F3", "A3", "C4" }, new[] { "A#2", "D3", "F3", "A3" }, new[] { "G2", "A#2", "D3", "F3" }, new[] { "A2", "C#3", "E3", "G3" } };
        string[] roots = { "D2", "A#1", "G1", "A1" }; string[] fifths = { "A2", "F2", "D2", "E2" };
        (int s, string n, int l)[][] tune =
        {
            new[] { (0, "A4", 3), (3, "F4", 3), (6, "D4", 2), (8, "E4", 2), (10, "F4", 2), (12, "C5", 4) },
            new[] { (0, "A#4", 3), (3, "A4", 3), (6, "F4", 6), (12, "D4", 2), (14, "F4", 2) },
            new[] { (0, "G4", 3), (3, "A4", 3), (6, "A#4", 2), (8, "D5", 4), (12, "C5", 2), (14, "A#4", 2) },
            new[] { (0, "A4", 6), (6, "G4", 2), (8, "E4", 4), (12, "C#4", 4) }
        };
        for (int b = 0; b < 8; b++)
        {
            var c = b % 4;
            foreach (var s in new[] { 0, 3, 6, 8, 11, 14 }) N(ChannelType.Ym2413Fm1, b, s, s == 6 || s == 14 ? fifths[c] : roots[c], bass, 2, 14);
            for (int v = 0; v < 3; v++) { var ch = ChannelType.Ym2413Fm2 + v; foreach (var s in new[] { 0, 6, 10 }) N(ch, b, s, chords[c][v + 1], b < 4 ? keys : organ, s == 0 ? 5 : 3, 9); }
            if (b >= 2) foreach (var (s, n, l) in tune[c]) N(ChannelType.Ym2413Fm5, b, s, Down(n), b < 4 ? vib : lead, l, 13);
            if (b >= 4) for (int s = 0; s < 16; s += 2) N(ChannelType.Ym2413Fm6, b, s, chords[c][(s / 2) % 4].Replace("3", "4").Replace("2", "3"), harp, 2, 7);
            if (b >= 1) { foreach (var s in new[] { 0, 7, 10 }) N(ChannelType.Ym2413BassDrum, b, s, "C4", kit, 2, 14); foreach (var s in new[] { 4, 12 }) N(ChannelType.Ym2413Snare, b, s, "C4", kit, 2, 13); for (int s = 0; s < 16; s += 2) N(ChannelType.Ym2413HiHat, b, s, "C4", kit, 1, s % 4 == 0 ? 11 : 8); }
            if (b == 4 || b == 1) N(ChannelType.Ym2413Cymbal, b, 0, "C4", kit, 12, 11);
            if (b == 3 || b == 7) { N(ChannelType.Ym2413Tom, b, 13, "E4", kit, 1, 13); N(ChannelType.Ym2413Tom, b, 14, "C4", kit, 1, 13); N(ChannelType.Ym2413Tom, b, 15, "G3", kit, 1, 14); }
        }
        // The end : all 9 FM channels in a chord, no drums.
        string[] end = { "D2", "A2", "D3", "F3", "A3", "C4", "E4", "A4", "D5" };
        for (int v = 0; v < 9; v++) N(ChannelType.Ym2413Fm1 + v, 8, 0, end[v], v < 2 ? organ : vib, 14, v == 8 ? 12 : 10);
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity();
        new ProjectFile().Save(p, Path.Combine(Demos, "YM2413 demo.fms"));
        var w = Render(song); WaveFile.Save(w, Path.Combine(Demos, "YM2413 demo.wav"), 44100, 1);
        Console.WriteLine($"  {w.Length / 44100.0:0.0} s, peak {w.Max(v => Math.Abs((int)v))}, RMS {Math.Sqrt(w.Average(v => (double)v * v)):0}");
        // The registers at each frame, in samples of the chip.
        var last = new int[0x40]; var lines = new List<string>(); var t = 0; /* The chip needs some time between 2 writes, 2 samples are enough. */ var frames = song.GetPatternStartAbsoluteNoteIndex(9);
        PlayFrames(song, frames, (f, pl) =>
        {
            var a = NesApu.GetYm2413Apu(NesApu.APU_WAV_EXPORT); t = Math.Max(t, (int)((f + 1) * 49715.9 / 60.0988));
            void W(int r) { var v = a.GetCpuRegister(r); if (v != last[r]) { lines.Add($"{t} {r} {v}"); last[r] = v; t += 2; } }
            for (int r = 0; r < 8; r++) W(r); for (int c = 0; c < 9; c++) { W(0x30 + c); W(0x10 + c); W(0x20 + c); } W(0x0e);
        });
        File.WriteAllLines(Path.Combine(Opll, "app_song.txt"), lines); File.WriteAllText(Path.Combine(Opll, "app_song.len"), ((int)((frames + 30) * 49715.9 / 60.0988)).ToString());
        Console.WriteLine($"  {frames} frames, {lines.Count} register writes");
    }

    // MMC5 PCM in the NSF / ROM drivers : exports songs and writes what should be heard on the channel, for compare.py.
    static void Mmc5Engine()
    {
        var dir = Path.Combine(Out, "mmc5"); Directory.CreateDirectory(dir);
        void Export(string name, Project p, int song, List<string> ev, int seconds, bool dual = true)
        {
            var ids = p.Songs.Select(s => s.Id).ToArray();
            foreach (var pal in new[] { false, true })
            {
                var m = pal ? "pal" : "ntsc"; var q = p.DeepClone(); q.PalMode = pal; foreach (var s in q.Samples) s.Process();
                File.WriteAllLines(Path.Combine(dir, $"{name}_{m}.txt"), new[] { $"{song} {(pal ? seconds * 6 / 5 + 1 : seconds)}" }.Concat(pal && name == "busyft" ? ev.Select(l => { var x = l.Split(' '); x[1] = (int.Parse(x[1]) * 5 / 6).ToString(); return string.Join(" ", x); }) : ev)); // FamiTracker tempo : same speed on PAL.
                foreach (var s in q.Samples) File.WriteAllBytes(Path.Combine(dir, $"{name}_{m}_{s.Name}.raw"), name.StartsWith("dmc") ? s.ProcessedPcmData : s.ProcessedMmc5Data);
                var ok1 = new NsfFile().Save(q, FamiToneKernel.FamiStudio, Path.Combine(dir, $"{name}_{m}.nsf"), ids, name, "a", "c", pal ? MachineType.PAL : MachineType.NTSC, false);
                var ok2 = new RomFile().Save(q, Path.Combine(dir, $"{name}_{m}.nes"), ids, name, "a", pal);
                var ok3 = !dual || new NsfFile().Save(q, FamiToneKernel.FamiStudio, Path.Combine(dir, $"{name}_{m}_dual.nsf"), ids, name, "a", "c", MachineType.Dual, false);
                var t = Asm.GetType("FamiStudio.WavPlayer"); Wavv(q, song, Path.Combine(dir, $"{name}_{m}.app.wav"));
                Console.WriteLine($"  {name} {m}: nsf {ok1} rom {ok2} dual {ok3}, nsf {new FileInfo(Path.Combine(dir, $"{name}_{m}.nsf")).Length} bytes, rom {new FileInfo(Path.Combine(dir, $"{name}_{m}.nes")).Length} bytes");
            }
        }
        void Wavv(Project q, int song, string fn) { var s = q.Songs[song]; WaveFile.Save(Render(s, 1L << Array.FindIndex(s.Channels, c => c.Type == (q.UsesMmc5Expansion ? ChannelType.Mmc5Dpcm : ChannelType.Dpcm))), fn, 44100, 1); }

        // 1) A looping sine at each of the 16 rates, on the MMC5 and on the 2A03 (7-bit PCM).
        foreach (var dmc in new[] { false, true })
        {
            var type = dmc ? ChannelType.Dpcm : ChannelType.Mmc5Dpcm;
            var p = NewProject(dmc ? 0 : ExpansionType.Mmc5Mask, out var song, 8); song.SetLoopPoint(-1); var L = song.PatternLength; var ev = new List<string>();
            var inst = p.CreateInstrument(ExpansionType.None, "S");
            for (int r = 0; r < 16; r++)
            {
                var s = p.CreateDPCMSampleFromWavData($"t{r}", Sine(44100, 300, 0.4, 0.8), 44100); s.SampleRate = r; s.Process();
                var m = inst.MapDPCMSample(C4 + r, s, r, true); m.Pcm = dmc; var pat = r / 2; var at = (r % 2) * (L / 2);
                Put(song, type, pat, at, Note.GetFriendlyName(C4 + r), inst, L / 2 - 6);
                ev.Add($"play {pat * L + at} t{r} {r} 1"); ev.Add($"stop {pat * L + at + L / 2 - 6}");
            }
            song.InvalidateCumulativePatternCache(); Export(dmc ? "dmctones" : "tones", p, 0, ev, (int)Math.Ceiling(8 * L / 60.0));
        }
        // 2) Speech at 33, 21 and 11 kHz, alone.
        foreach (var dmc in new[] { false, true })
        {
            var type = dmc ? ChannelType.Dpcm : ChannelType.Mmc5Dpcm;
            var p = NewProject(dmc ? 0 : ExpansionType.Mmc5Mask, out var song, 3); song.SetLoopPoint(-1); var L = song.PatternLength; var ev = new List<string>();
            var inst = p.CreateInstrument(ExpansionType.None, "S"); var rates = new[] { 15, 13, 8 };
            for (int k = 0; k < 3; k++)
            {
                var s = p.CreateDPCMSampleFromWavData($"v{k}", speech.Skip((int)(k * 1.2 * speechRate)).Take((int)(speechRate * 0.95)).ToArray(), speechRate); s.SampleRate = rates[k]; s.Process();
                inst.MapDPCMSample(C4 + k, s, rates[k]).Pcm = dmc; Put(song, type, k, 0, Note.GetFriendlyName(C4 + k), inst, L - 1); ev.Add($"play {k * L} v{k} {rates[k]} 0"); ev.Add($"stop {k * L + L - 1}");
            }
            song.InvalidateCumulativePatternCache(); Export(dmc ? "dmcspeech" : "speech", p, 0, ev, 8);
        }
        // 3) A busy song (the 2nd one of the project, everything playing, DPCM too), in both tempo modes.
        foreach (var ft in new[] { false, true })
        {
            var p = NewProject(ExpansionType.Mmc5Mask, out var dummy, 2); if (ft) { p = new Project(); p.TempoMode = TempoType.FamiTracker; p.SetExpansionAudioMask(ExpansionType.Mmc5Mask); dummy = p.CreateSong("One"); }
            var song = p.CreateSong("Busy"); if (ft) song.FamitrackerSpeed = 6; song.SetLength(4); song.SetLoopPoint(-1); var L = song.PatternLength; var ev = new List<string>(); var unit = ft ? 6 : 1; var step = L / 16; // FamiTracker tempo : speed 6, tempo 150.
            var inst = p.CreateInstrument(ExpansionType.None, "S");
            var v = p.CreateDPCMSampleFromWavData("v", speech.Skip((int)(1.2 * speechRate)).Take((int)(speechRate * 0.95)).ToArray(), speechRate);
            var d = p.CreateDPCMSampleFromWavData("d", Sine(44100, 120, 0.25, 0.7), 44100); var lp = p.CreateDPCMSampleFromWavData("lp", Sine(44100, 220, 0.1, 0.6), 44100);
            inst.MapDPCMSample(C4, v, 15); inst.MapDPCMSample(C4 + 1, d, 15); inst.MapDPCMSample(C4 + 2, lp, 14, true);
            var a = p.CreateInstrument(ExpansionType.None, "A"); a.Envelopes[EnvelopeType.Volume].Length = 12; for (int k = 0; k < 12; k++) a.Envelopes[EnvelopeType.Volume].Values[k] = (sbyte)(15 - k); a.Envelopes[EnvelopeType.Pitch].Length = 4; a.Envelopes[EnvelopeType.Pitch].Values[2] = 3; a.Envelopes[EnvelopeType.DutyCycle].Length = 3; a.Envelopes[EnvelopeType.DutyCycle].Values[1] = 2;
            var b = p.CreateInstrument(ExpansionType.None, "B");
            var arp = p.CreateArpeggio("maj"); arp.Envelope.Length = 3; arp.Envelope.Values[1] = 4; arp.Envelope.Values[2] = 7;
            var chans = new[] { ChannelType.Square1, ChannelType.Square2, ChannelType.Triangle, ChannelType.Noise, ChannelType.Mmc5Square1, ChannelType.Mmc5Square2 };
            for (int pt = 0; pt < 4; pt++)
                for (int st = 0; st < 16; st++)
                    for (int c = 0; c < chans.Length; c++)
                    {
                        var note = Put(song, chans[c], pt, st * step, Note.GetFriendlyName(C4 + (st * 5 + c * 3 + pt) % 24), (st + c) % 2 == 0 ? a : b, Math.Max(1, step - (ft ? 0 : 1)));
                        if (c != 3) { if (st % 4 == 1) note.Arpeggio = arp; if (st % 4 == 2) { note.VibratoDepth = 3; note.VibratoSpeed = 5; } if (st % 4 == 3) note.VibratoDepth = 0; }
                        if (c != 2) note.Volume = (byte)(15 - (st * 3 + c) % 9);
                    }
            void M(int pt, int st, int n, int dur, string line, int delta = -1) { var note = Put(song, ChannelType.Mmc5Dpcm, pt, st * step, Note.GetFriendlyName(C4 + n), inst, dur * step); if (delta >= 0) note.DeltaCounter = (byte)delta; ev.Add($"play {(pt * L + st * step) * unit} {line}" + (delta >= 0 ? $" {delta}" : "")); ev.Add($"stop {(pt * L + (st + dur) * step) * unit}"); }
            M(0, 0, 0, 10, "v 15 0"); M(0, 12, 2, 3, "lp 14 1"); M(1, 0, 1, 4, "d 15 0", 20); M(1, 6, 2, 5, "lp 14 1"); M(2, 0, 0, 14, "v 15 0"); M(3, 0, 2, 7, "lp 14 1"); M(3, 8, 1, 4, "d 15 0");
            foreach (var pt in new[] { 0, 1, 3 }) for (int st = 0; st < 16; st += 4) Put(song, ChannelType.Dpcm, pt, st * step, Note.GetFriendlyName(C4 + 1), inst, 2 * step);
            song.InvalidateCumulativePatternCache(); dummy.InvalidateCumulativePatternCache(); Export(ft ? "busyft" : "busy", p, 1, ev, (int)Math.Ceiling(4 * L * unit / 50.0));
            // Same song without the MMC5 PCM notes : uses the regular MMC5 driver, the other channels must do exactly the same thing (see others.py).
            foreach (var pat in song.Channels.First(c => c.Type == ChannelType.Mmc5Dpcm).Patterns) pat.Notes.Clear();
            song.InvalidateCumulativePatternCache(); Export(ft ? "nopcmft" : "nopcm", p, 1, new List<string>(), (int)Math.Ceiling(4 * L * unit / 50.0));
        }
    }

    // Opens the real application window, shows each panel and saves a picture of it (no mouse or keyboard needed). ui <file.fms> <prefix>
    static void UiShots(string[] args)
    {
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        object Fld(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BF); if (f != null) return f.GetValue(o); } throw new Exception(n); }
        object Call(object o, string n, params object[] a) { for (var t = o.GetType(); t != null; t = t.BaseType) { var m = t.GetMethods(BF).FirstOrDefault(x => x.Name == n && x.GetParameters().Length == a.Length); if (m != null) return m.Invoke(o, a); } throw new Exception(n); }
        Init.InitializeBaseSystems(false); foreach (var n in new[] { "ShowTutorial", "CheckUpdates" }) Asm.GetType("FamiStudio.Settings").GetField(n).SetValue(null, false);
        var fs = new FamiStudio.FamiStudio(); GLFWDotNet.GLFW.glfwInit(); GLFWDotNet.GLFW.glfwWindowHint(0x20004, 0); /* GLFW_VISIBLE : the window is never on the screen */ var win = FamiStudioWindow.CreateWindow(fs); GLFWDotNet.GLFW.glfwSetWindowSize((IntPtr)Fld(win, "window"), 1920, 1057); fs.Initialize(win, args[0]);
        var g = (Graphics)Fld(win, "graphics"); var c = (FamiStudioContainer)Fld(win, "container"); var ex = win.ProjectExplorer; var dir = Path.Combine(Out, "ui"); Directory.CreateDirectory(dir);
        void Unfold(DPCMSample x) { ex.GetType().GetField("expandedSample", BF).SetValue(ex, x); Call(ex, "RecreateAllControls"); }
        unsafe void Shot(string name)
        {
            for (int i = 0; i < 40; i++) win.RunEventLoop(true);
            if (Environment.GetEnvironmentVariable("NOTIP") != null && win.TopDialog != null) typeof(Dialog).GetField("tooltipTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(win.TopDialog, 0f); // Pictures without tooltips.
            var w = win.Width; var h = win.Height; g.BeginDrawFrame(new Rectangle(0, 0, w, h), true, Theme.DarkGreyColor2); c.Render(g); g.EndDrawFrame();
            var px = new byte[w * h * 4]; fixed (byte* p = px) GL.ReadPixels(0, 0, w, h, GL.Rgba, GL.UnsignedByte, new IntPtr(p));
            using (var bw = new BinaryWriter(File.Create(Path.Combine(dir, args[1] + name + ".rgba")))) { bw.Write(w); bw.Write(h); bw.Write(px); }
            win.MarkDirty(); if (name != "synth_newchip") Console.WriteLine($"  {name} {w}x{h}");
        }
        void Close() { while (win.TopDialog != null) { win.PopDialog(win.TopDialog); } }
        // 1.7.2 : the synth, its three windows, and what they leave in the project.
        void SynthWindow()
        {
            var project = fs.Project;
            var sd = Asm.GetType("FamiStudio.SampleSynthDialog");
            void Open(string kind, DPCMSample s = null, Instrument i = null) => Call(ex, "OpenSampleSynth", Enum.Parse(sd.GetNestedType("Kind"), kind), s, i);
            void Wait(string what)
            {
                var od = win.TopDialog; var time = System.Diagnostics.Stopwatch.StartNew(); var k = 0;
                do { od.Tick(0.016f); System.Threading.Thread.Sleep(5); k++; } while (k < 6000 && ((float)Fld(od, "playTimer") > 0 || (int)Fld(od, "pendingNote") >= 0 || Fld(od, "task") != null || k < 3));
                if (what != null) Console.WriteLine($"  {what} : heard {Fld(od, "taskNote")} after {time.ElapsedMilliseconds} ms ; {((Label)Fld(((System.Collections.IList)Fld(Fld(od, "notesPage"), "properties"))[(int)Fld(od, "infoOption")], "control")).Text.Replace("\n", " / ")}");
            }
            void Press(int note) { win.TopDialog.GetType().GetField("pendingNote", BF).SetValue(win.TopDialog, note); }
            void Set(string page, string option, object value, bool list = false)
            {
                var od = win.TopDialog; var pg = Fld(od, page); var idx = Fld(od, option);
                if (list) Call(pg, "SetDropDownListIndex", idx, value); else Call(pg, "SetPropertyValue", idx, value);
                Call(od, "Page_PropertyChanged", pg, idx, -1, -1, value);
            }
            void Count(string what) => Console.WriteLine($"  {what} : {project.Instruments.Count} instruments, {project.Samples.Count} samples, {project.Samples.Count(x => x.IsFromSynth)} from the synth, folders {string.Join(", ", project.Samples.Where(x => x.IsFromSynth).Select(x => x.FolderName).Distinct())}, chips {project.ExpansionAudioMask:x}");

            // Each chip in a song that doesn't have it yet : the window is drawn after every step, because the new channels have to show up everywhere.
            if (Environment.GetEnvironmentVariable("SYNTH") == "3")
            {
                var bad = 0; var steps = 0; string Pick(string kind, int i) => kind == "Synth" ? i == 2 ? "Poly DPCM waves" : WayName(SampleOnChips.Ways[i]) : WayName(SampleOnChips.Ways[i < 2 ? i : i + 1]);
                void Draw(string what) { try { Shot("synth_newchip"); steps++; } catch (Exception e) { bad++; Console.WriteLine($"  *** {what} : {(e.InnerException ?? e).GetType().Name} {(e.InnerException ?? e).StackTrace.Split('\n')[0].Trim()}"); } }
                for (int way = int.Parse(Environment.GetEnvironmentVariable("PART") ?? "0"); way < SampleOnChips.Ways.Length; way += int.Parse(Environment.GetEnvironmentVariable("PARTS") ?? "1"))
                {
                    foreach (var kind in new[] { "Synth", "DrumKit", "Octaves" })
                    {
                        if (kind != "Synth" && way == 18) continue; // Without the waves, their list is shorter.
                        fs.UndoRedoManager.NotifySaved(); fs.NewProject(); project = fs.Project; var name = kind + " " + Pick(kind, way); Draw(name + ", empty");
                        if (kind == "Octaves") { Open("Synth"); Set("notesPage", "chipOption", 0, true); Set("notesPage", "rangeOption", 0.0); Wait(null); Call(win.TopDialog, "Accept"); project = fs.Project; }
                        var before = project.ExpansionAudioMask; var channels = fs.SelectedSong.Channels.Length;
                        Open(kind, kind == "Octaves" ? project.Samples[0] : null); Set("notesPage", "chipOption", way, true); if (kind != "DrumKit") Set("notesPage", "rangeOption", 1.0); Wait(null); Call(win.TopDialog, "Accept"); if (win.TopDialog != null) { Console.WriteLine("  *** not accepted : " + name); bad++; Close(); }
                        project = fs.Project; var after = fs.SelectedSong.Channels.Length; project.ValidateIntegrity(); Draw(name);
                        fs.PlaySong(); for (int k = 0; k < 10; k++) { fs.Tick(0.016f); System.Threading.Thread.Sleep(8); } Draw(name + ", playing"); fs.StopSong();
                        fs.UndoRedoManager.Undo(); project = fs.Project; Draw(name + ", undo"); if (project.ExpansionAudioMask != before || fs.SelectedSong.Channels.Length != channels) { bad++; Console.WriteLine("  *** undo : " + name); }
                        fs.UndoRedoManager.Redo(); project = fs.Project; Draw(name + ", redo"); if (fs.SelectedSong.Channels.Length != after) { bad++; Console.WriteLine("  *** redo : " + name); }
                        var chn = fs.SelectedSong.Channels[fs.SelectedChannelIndex]; Console.WriteLine($"  {name} : {channels} channels, {after} after, {project.Samples.Count} samples, now in {chn.Name}{(chn.SupportsInstrument(fs.SelectedInstrument) ? "" : " *** that can't play it")}");
                    }
                }
                Console.WriteLine($"  {steps} pictures drawn, {bad} errors"); return;
            }
            if (Environment.GetEnvironmentVariable("SYNTH") == "2")
            {
                fs.NewProject(); project = fs.Project; var rnd = new Random(172); var od0 = (Dialog)null;
                for (int way = 0; way < SampleOnChips.Ways.Length; way++)
                {
                    Open("Synth"); Set("leftPage", "presetOption", rnd.Next(SampleSynth.Presets.Length), true); Set("notesPage", "chipOption", way, true); Set("notesPage", "rangeOption", way % 3 * 1.0); Wait("chip " + way + " " + WayName(SampleOnChips.Ways[way])); Call(win.TopDialog, "Accept"); project = fs.Project; project.ValidateIntegrity();
                }
                Count("one for each chip"); fs.UndoRedoManager.Undo(); fs.UndoRedoManager.Undo(); fs.UndoRedoManager.Redo(); project = fs.Project; project.ValidateIntegrity(); Count("undo, undo, redo");
                foreach (var kind in new[] { "Synth", "DrumKit", "Octaves" })
                {
                    Open(kind, kind == "Octaves" ? project.Samples[0] : null); od0 = win.TopDialog; var played = 0; var kc = 0; var time = System.Diagnostics.Stopwatch.StartNew();
                    for (int k = 0; k < 250 && time.ElapsedMilliseconds < 25000; k++)
                    {
                        foreach (var page in new[] { "leftPage", "rightPage", "notesPage" })
                        {
                            var pg = Fld(od0, page); if (pg == null) continue; var pr = (System.Collections.IList)Fld(pg, "properties"); var idx = rnd.Next(pr.Count); var ctl = Fld(pr[idx], "control");
                            if (page == "notesPage" && idx == (int)Fld(od0, "chipOption") && rnd.Next(4) != 0) continue;
                            if (ctl is Slider sl) { var lo = Convert.ToDouble(Fld(sl, "min")); var hi = Convert.ToDouble(Fld(sl, "max")); var v = Math.Round(lo + rnd.NextDouble() * (hi - lo)); Call(pg, "SetPropertyValue", idx, v); Call(od0, "Page_PropertyChanged", pg, idx, -1, -1, v); }
                            else if (ctl is DropDown dd) { var n = ((string[])Fld(dd, "items")).Length; Call(pg, "SetDropDownListIndex", idx, rnd.Next(n)); Call(od0, "Page_PropertyChanged", pg, idx, -1, -1, null); }
                            else if (ctl is CheckBox) { var v = rnd.Next(2) == 0; Call(pg, "SetPropertyValue", idx, v); Call(od0, "Page_PropertyChanged", pg, idx, -1, -1, v); }
                            else if (ctl is Button && kind == "Synth") Call(od0, "Page_PropertyClicked", pg, ClickType.Button, idx, -1, -1);
                        }
                        if (rnd.Next(3) == 0) { var pi = Fld(od0, "piano"); var w = (int)Fld(pi, "width"); var h = (int)Fld(pi, "height"); Call(pi, "OnPointerDown", new PointerEventArgs(PointerEventArgs.ButtonLeft, rnd.Next(w), rnd.Next(h))); }
                        if (kind == "Synth" && rnd.Next(3) == 0) { var dr = Fld(od0, "drawing"); var w = (int)Fld(dr, "width"); var h = (int)Fld(dr, "height"); Call(dr, "OnPointerDown", new PointerEventArgs(PointerEventArgs.ButtonLeft, rnd.Next(w), rnd.Next(h))); for (int m = 0; m < 3; m++) Call(dr, "OnPointerMove", new PointerEventArgs(PointerEventArgs.ButtonLeft, rnd.Next(-20, w + 20), rnd.Next(-20, h + 20))); Call(dr, "OnPointerUp", new PointerEventArgs(PointerEventArgs.ButtonLeft, 3, 3)); if (rnd.Next(4) == 0) Call(dr, "OnPointerDown", new PointerEventArgs(PointerEventArgs.ButtonRight, 3, 3)); }
                        for (int m = rnd.Next(12); m >= 0; m--) { var before = Fld(od0, "taskPlayer"); od0.Tick(0.03f); System.Threading.Thread.Sleep(2); if (before != null && Fld(od0, "taskPlayer") == null) played++; } kc = k + 1;
                    }
                    Wait($"{kind}, {kc} random changes, {played} notes played"); Shot("synth_random_" + kind.ToLower()); Call(win.TopDialog, "Accept"); if (win.TopDialog != null) Close(); project = fs.Project; project.ValidateIntegrity(); Count(kind + " accepted");
                }
                return;
            }
            Count("before");
            Open("Synth"); Shot("synth"); Set("leftPage", "presetOption", 4, true); Wait("organ"); Shot("synth_organ");
            foreach (var chip in new[] { 1, 3, 9 }) { Set("notesPage", "chipOption", chip, true); Wait("chip " + chip); }
            Shot("synth_chip"); Set("leftPage", "presetOption", 9, true); Set("notesPage", "chipOption", 2, true); Wait("strings, Poly DPCM"); Shot("synth_poly");
            void Poly(string what) => Console.WriteLine($"  {what} : {string.Join(" ; ", project.Instruments.Where(x => x.IsPolyDpcm).Select(x => $"{x.Name}, {x.FdsWaveCount} waves, volume {x.VolumeEnvelope.Length}, from the synth {x.IsFromSynth}"))} ; {project.Samples.Count} samples, chips {project.ExpansionAudioMask:x}");
            Call(win.TopDialog, "Accept"); project = fs.Project; project.ValidateIntegrity(); Poly("added"); Shot("synth_poly_added");
            Open("Synth", null, project.Instruments.First(x => x.IsFromSynth)); Wait("open it again"); Set("leftPage", "presetOption", 4, true); Wait("now an organ"); Shot("synth_poly_edit"); Call(win.TopDialog, "Accept"); project = fs.Project; project.ValidateIntegrity(); Poly("changed");
            Open("Synth", null, project.Instruments.First(x => x.IsFromSynth)); Set("notesPage", "chipOption", 0, true); Wait("the same one, DPCM"); Call(win.TopDialog, "Accept"); project = fs.Project; project.ValidateIntegrity(); Poly("DPCM"); Count("DPCM");
            for (int k = 0; k < 3; k++) { fs.UndoRedoManager.Undo(); project = fs.Project; project.ValidateIntegrity(); Poly("undo"); }
            Open("Synth"); Set("leftPage", "presetOption", 4, true); Set("notesPage", "chipOption", 0, true); Wait("DPCM"); Call(win.TopDialog, "Accept"); project = fs.Project; Count("organ added"); Shot("synth_added");
            var from = project.Samples.First(x => x.IsFromSynth);
            Open("Synth", from); Wait("edit"); Shot("synth_edit"); Set("notesPage", "rangeOption", 1.0); Call(win.TopDialog, "Accept"); project = fs.Project; Count("one octave");
            fs.UndoRedoManager.Undo(); project = fs.Project; Count("undo"); fs.UndoRedoManager.Undo(); project = fs.Project; Count("undo"); fs.UndoRedoManager.Redo(); project = fs.Project; Count("redo");
            Open("DrumKit"); Set("leftPage", "presetOption", 0, true); Wait("kit"); Shot("synth_kit"); Call(win.TopDialog, "Accept"); project = fs.Project; Count("kit added");
            var other = project.Samples.FirstOrDefault(x => !x.IsFromSynth) ?? project.Samples[0];
            Open("Octaves", other); Set("notesPage", "rangeOption", 2.0); Wait("octaves of " + other.Name); Shot("synth_octaves"); Call(win.TopDialog, "Accept"); project = fs.Project; Count("octaves added"); Shot("synth_end");
            project.ValidateIntegrity();
        }
        void Tab(int t) { var f = ex.GetType().GetField("selectedTab", BF); f.SetValue(ex, Enum.ToObject(f.FieldType, t)); Call(ex, "RecreateAllControls"); }
        try
        {
            if (Environment.GetEnvironmentVariable("SYNTH") != null) { SynthWindow(); Console.Out.Flush(); Environment.Exit(0); }
            Shot("main");
            Tab(1); for (int y = 0; y < 3; y++) { ((Container)Fld(ex, "mainContainer")).ScrollY = y * 950; Shot("registers" + y); } Tab(0);
            var s = fs.Project.Samples.FirstOrDefault(); if (s != null) { fs.StartEditDPCMSample(s); Unfold(s); Shot("sample"); Unfold(null); }
            var inst = fs.Project.Instruments.FirstOrDefault(i => i.HasAnyMappedSamples); if (inst != null) { fs.StartEditDPCMMapping(inst); Shot("mapping"); }
            Call(ex, "EditProjectProperties"); Shot("project"); var d = win.TopDialog as MultiPropertyDialog; if (d != null) { Call(d, "SetSelectedTab", 1); Shot("expansion"); if (args.Length > 2) { var pg = d.GetPropertyPage(1); var grid = Fld(((System.Collections.IList)Fld(pg, "properties"))[0], "control") as Grid; foreach (var row in args[2].Split(',').Select(int.Parse)) { grid.ScrollToRow(row); var k = row - (int)Fld(grid, "scroll"); var rh = (int)Fld(grid, "rowHeight"); Call(grid, "OnPointerDown", new PointerEventArgs(PointerEventArgs.ButtonLeft, 8, k * rh + rh / 2)); Console.WriteLine($"  row {row} : {grid.GetData(row, 1)} {grid.GetData(row, 0)}, dialog {d.Top} + {d.Height}"); Shot("expansion_" + row); } } Call(d, "SetSelectedTab", 2); Shot("mixer"); { var pg = d.GetPropertyPage(2); var pr = (System.Collections.IList)Fld(pg, "properties"); var last = Enumerable.Range(0, pr.Count).Last(k => Fld(pr[k], "control") is Button); ((MulticastDelegate)Fld(pg, "PropertyClicked")).DynamicInvoke(pg, ClickType.Button, last, -1, -1); Shot("mixer2"); } Call(d, "SetSelectedTab", 3); Shot("engine"); } Close();
            { var vd = Activator.CreateInstance(Asm.GetType("FamiStudio.VoiceFromTextDialog"), win, TextToSpeech.GetVoiceNames()); Action<DialogResult> nothing = r => { }; Call(vd, "ShowDialogAsync", nothing); Shot("voice"); } Close();
            if (s != null)
            {
                Call(ex, "HearSampleOnChips", s); Shot("onchips"); var od = win.TopDialog; var page = Fld(od, "propertyPage"); if (page == null) page = od.GetType().BaseType.GetField("propertyPage", BF).GetValue(od);
                var grid = Fld(((System.Collections.IList)Fld(page, "properties"))[1], "control") as Grid; var rh = (int)Fld(grid, "rowHeight");
                void Wait(Func<bool> done) { for (int k = 0; k < 6000 && !done(); k++) { od.Tick(0.016f); System.Threading.Thread.Sleep(5); } }
                foreach (var row in new[] { 3, 7, 10 }) { Call(grid, "OnPointerDown", new PointerEventArgs(PointerEventArgs.ButtonLeft, 60, (row + 1) * rh + rh / 2)); Wait(() => Fld(od, "conversion") == null && Fld(od, "scoring") == null && (int)Fld(od, "clickedWay") < 0); Console.WriteLine($"  row {row} : {grid.GetData(row, 1)} {grid.GetData(row, 2)} {grid.GetData(row, 3)}, played {Fld(od, "playedWay")}"); }
                var folder = Path.Combine(dir, "wavs"); if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder); od.GetType().GetField("saveFolder", BF).SetValue(od, folder); Call(od, "StartComparing"); Wait(() => !(bool)Fld(od, "comparing")); foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) Console.WriteLine($"  {Path.GetRelativePath(folder, f)}, {new FileInfo(f).Length / 1024} KB"); Directory.Delete(folder, true);
                Shot("onchips2"); Close();
            }
            { var ab = Activator.CreateInstance(Asm.GetType("FamiStudio.AboutDialog"), win); Call(ab, "ShowDialogAsync"); Shot("about"); foreach (var pg in new[] { 1, 2 }) { Call(Fld(ab, "dialog"), "SetSelectedTab", pg); Shot("about" + pg); } } Close();
        }
        catch (Exception e) { Console.WriteLine(e); }
        Console.Out.Flush(); Environment.Exit(0); // On purpose, to never save the settings of the user.
    }

    static void Limit()
    {
        Console.WriteLine($"  all expansions, 8 N163 channels : {Channel.GetChannelCountForExpansionMask(ExpansionType.AllMask, 8)} channels (limit {Project.MaxChannels}) ; list {Channel.GetChannelsForExpansionMask(ExpansionType.AllMask, 8).Length}");
        int bad = 0, tested = 0;
        for (int m = 0; m <= ExpansionType.AllMask; m++)
            foreach (var n163 in new[] { 1, 8 })
            {
                var list = Channel.GetChannelsForExpansionMask(m, n163); tested++;
                if (list.Length != Channel.GetChannelCountForExpansionMask(m, n163)) bad++;
                for (int i = 0; i < list.Length; i++) if (Channel.ChannelTypeToIndex(list[i], m, n163) != i) { bad++; break; }
            }
        Console.WriteLine($"  {tested} expansion combinations, {bad} with a wrong channel index");
    }
}
