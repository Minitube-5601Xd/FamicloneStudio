using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using FamiStudio;

// The sample synth of 1.7.2 : every note is played by the emulation of its chip and measured there.
partial class Program
{
    static double RateOf(SampleOnChips.Way way, bool pal = false) => SampleSet.GetChipRate(new Project() { PalMode = pal }, way);
    static string WayName(SampleOnChips.Way w) => w.Expansion == 0 ? w.Pcm ? "NES PCM" : "NES DPCM" : ExpansionType.GetLocalizedName(w.Expansion);

    // Cents away from "freq", from how the phase of the first harmonic moves. "noise" : everything that isn't a harmonic, in dB. "click" : its highest peak, in times its level.
    static (double cents, double noise, double click) MeasureNote(short[] x, double freq, double rate = 44100)
    {
        int n = (int)(0.3 * rate), hop = (int)(0.02 * rate), start = (int)(0.4 * rate); if (x.Length < start + n + hop * 20) return (999, 0, 0);
        double Phase(int s, double f, out double amp) { double c = 0, d = 0, w = 0; for (int i = 0; i < n; i++) { var h = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n); var a = 2 * Math.PI * f * (s + i) / rate; c += x[s + i] * h * Math.Cos(a); d += x[s + i] * h * Math.Sin(a); w += h; } amp = 2 * Math.Sqrt(c * c + d * d) / w; return Math.Atan2(c, d); }
        var f0 = freq; for (int pass = 0; pass < 3; pass++) { var step = hop * (pass == 0 ? 1 : 10); var d = Phase(start + step, f0, out _) - Phase(start, f0, out _); d -= 2 * Math.PI * Math.Round(d / (2 * Math.PI)); f0 += d * rate / (2 * Math.PI * step); }
        // Takes the harmonics out of a piece with a whole number of cycles.
        var len = (int)Math.Round(Math.Round(n * f0 / rate) * rate / f0); var y = new double[len]; var mean = 0.0; for (int i = 0; i < len; i++) mean += x[start + i]; mean /= len; for (int i = 0; i < len; i++) y[i] = x[start + i] - mean; var total = y.Sum(v => v * v);
        for (int k = 1; k * f0 < rate * 0.45; k++) { double c = 0, s = 0, w = 2 * Math.PI * k * f0 / rate; for (int i = 0; i < len; i++) { c += y[i] * Math.Cos(w * i); s += y[i] * Math.Sin(w * i); } c *= 2.0 / len; s *= 2.0 / len; for (int i = 0; i < len; i++) y[i] -= c * Math.Cos(w * i) + s * Math.Sin(w * i); }
        peakAt = start + Enumerable.Range(0, len).MaxBy(i => Math.Abs(y[i])); peakAt2 = start + Enumerable.Range(0, len).Where(i => Math.Abs(i + start - peakAt) > 300).MaxBy(i => Math.Abs(y[i]));
        var rest = y.Sum(v => v * v); return (1200 * Math.Log2(f0 / freq), 10 * Math.Log10((rest + 1e-9) / (total + 1e-9)), y.Max(v => Math.Abs(v)) / Math.Sqrt(rest / len + 1e-9));
    }

    static Project SynthProject(SampleOnChips.Way way, bool pal, SampleSet set, out Song song, out Instrument inst, double[] volumes = null, int sustain = 0)
    {
        var p = NewProject(ExpansionType.GetMaskFromValue(way.Expansion), out song, 4); p.PalMode = pal; inst = set.AddToProject(p, "Synth", "test", null, volumes, sustain); return p;
    }

    static short[] PlayNote(Project p, Song song, SampleOnChips.Way way, Instrument inst, int note, double seconds)
    {
        var ch = song.GetChannelByType(way.ChannelType); var pat = ch.PatternInstances[0] ?? ch.CreatePatternAndInstance(0); pat.DeleteAllNotes(); if (song.Length * song.PatternLength > seconds * 62) song.SetLength((int)(seconds * 62 / song.PatternLength) + 1);
        var no = pat.GetOrCreateNoteAt(0); no.Value = (byte)note; no.Instrument = inst; no.Duration = 1000; song.InvalidateCumulativePatternCache(); return Render(song);
    }

    // Held notes. "organ" doesn't move, so everything that isn't one of its harmonics is noise of the chip, or a bad join.
    static void SynthLoops(string only = null)
    {
        foreach (var pal in new[] { false, true })
            foreach (var way in SampleOnChips.Ways.Where(w => SampleSet.CanLoop(w)))
            {
                if (only != null && !WayName(way).Contains(only)) continue;
                foreach (var share in new[] { false, true })
                {
                    var sw = Stopwatch.StartNew(); var set = new SampleSet(new SampleSynth(new SynthPatch().Set((SynthParam.Wave, (int)SynthWave.Organ), (SynthParam.Sustain, 100))), new SampleSet.Options() { Way = way, ChipRate = RateOf(way, pal), FirstNote = 13, NumNotes = 36, Loop = true, Share = share }, 440, pal); var plan = sw.ElapsedMilliseconds; sw.Restart(); set.Render(); var render = sw.ElapsedMilliseconds;
                    var p = SynthProject(way, pal, set, out var song, out var inst); var worst = 0.0; var wn = 0; var diff = 0.0; var noises = new List<double>(); var clicks = new List<double>();
                    foreach (var key in set.Samples.SelectMany(s => s.Keys).Where((k, i) => i % 3 == 0)) { var x = PlayNote(p, song, way, inst, key.Note, 1); var m = MeasureNote(x, SampleSet.GetNoteFrequency(key.Note, 440)); if (Math.Abs(m.cents) > Math.Abs(worst)) { worst = m.cents; wn = key.Note; } diff = Math.Max(diff, Math.Abs(m.cents - key.Cents)); noises.Add(m.noise); clicks.Add(m.click); }
                    Console.WriteLine($"  {(pal ? "PAL " : "NTSC")} {WayName(way),-32} {(share ? "shared" : "      ")} {set.Samples.Count,2} samples {set.GetSize(p) / 1024.0,6:0.0} KB, predicted {set.WorstCents,4:0.0} cents, worst played {worst,5:0.0} ({Note.GetFriendlyName(wn)}), far from the prediction {diff,4:0.0}, noise {noises.Average(),6:0.0} dB (worst {noises.Max(),6:0.0}), clicks {clicks.Max(),4:0.0}, planned in {plan} ms, made in {render} ms");
                }
            }
    }

    // Where the highest peak of what isn't a harmonic is, and the same note without a loop to compare.
    static void SynthClicks()
    {
        foreach (var wi in new[] { 0, 1, 5, 6 })
        {
            var way = SampleOnChips.Ways[wi];
            foreach (var note in new[] { 13, 19, 24, 31, 38, 45 })
                foreach (var loop in new[] { true, false })
                {
                    var set = new SampleSet(new SampleSynth(new SynthPatch().Set((SynthParam.Wave, (int)SynthWave.Organ), (SynthParam.Sustain, 100), (SynthParam.Length, 72))), new SampleSet.Options() { Way = way, ChipRate = RateOf(way), FirstNote = note, NumNotes = 1, Loop = loop }, 440, false); set.Render();
                    var p = SynthProject(way, false, set, out var song, out var inst); var x = PlayNote(p, song, way, inst, note, 1); var m = MeasureNote(x, SampleSet.GetNoteFrequency(note, 440)); var s = set.Samples[0];
                    Console.WriteLine($"  {WayName(way),-24} {Note.GetFriendlyName(note),-4} {(loop ? $"loop of {s.Length,5} ({s.Cycles,3} cycles)" : "once                      ")} noise {m.noise,6:0.0} dB, highest {m.click,5:0.0} at {peakAt / 44100.0 * 60.0988:0.00} frames, second half {peakAt2 / 44100.0 * 60.0988:0.00}");
                }
        }
    }
    static int peakAt, peakAt2;

    // The encoder of the synth next to the one of the imported samples, with the same wave and the same volume.
    static void SynthDpcm()
    {
        double Db(byte[] d, double[] t, int start, double cut) { var v = start; var e = new double[t.Length]; for (int i = 0; i < t.Length; i++) { v += (d[i / 8] >> (i & 7) & 1) != 0 ? 1 : -1; v = Math.Clamp(v, 0, 63); e[i] = v - t[i]; } double F(double[] a) { var y = 0.0; var z = 0.0; var s = 0.0; var k = 1 - Math.Exp(-2 * Math.PI * cut / 33144); foreach (var q in a) { y += k * (q - y); z += k * (y - z); s += z * z; } return s; } return 10 * Math.Log10(F(t.Select(q => q - 32).ToArray()) / F(e)); }
        foreach (var name in new[] { "Deep Bass", "Organ", "E-Piano", "Strings", "Bell", "Kick", "Snare", "Crash" })
        {
            var pr = SampleSynth.Presets.First(q => q.Name == name); var f = SampleSet.GetNoteFrequency(pr.FirstNote + (pr.NumNotes > 1 ? 7 : 0), 440); var syn = new SampleSynth(pr.Patch); var w = syn.Render(f, 33143.945, 128 * 128 + 8); var g = DpcmEncoder.FindGain(w); var t = DpcmEncoder.ToDac(w, g); var sw = Stopwatch.StartNew(); var a = DpcmEncoder.Encode(t, 32, out _); var ms = sw.ElapsedMilliseconds;
            WaveUtils.WaveToDpcm(t.Select(q => (short)Math.Clamp((q - 32) * 1024, -32767, 32767)).ToArray(), 0, t.Length, 33144, 33144, 32, WaveToDpcmRoundingMode.None, out var b);
            Console.WriteLine($"  {name,-10} {f,6:0} Hz, volume {g,4:0.0} of 31, up to 4 kHz : this {Db(a, t, 32, 4000),5:0.0} dB, the old one {Db(b, t, 32, 4000),5:0.0} dB ; up to 12 kHz : {Db(a, t, 32, 12000),5:0.0} and {Db(b, t, 32, 12000),5:0.0} ; {ms} ms");
        }
    }

    // Every preset, held or not, through a few chips. Silence, clipping or a wrong note would show up here.
    static void SynthPresets(string wavs = null)
    {
        foreach (var pr in SampleSynth.Presets)
        {
            var line = $"  {pr.Name,-14}"; var f = SampleSet.GetNoteFrequency(pr.FirstNote, 440); var wave = new SampleSynth(pr.Patch).Render(f, 33143.945, 20000); line += $" peak {wave.Max(Math.Abs):0.00}, level {Math.Sqrt(wave.Average(x => x * x)):0.00}";
            foreach (var w in new[] { 0, 1, 6, 8 })
            {
                var way = SampleOnChips.Ways[w]; var set = new SampleSet(new SampleSynth(pr.Patch), new SampleSet.Options() { Way = way, ChipRate = RateOf(way), FirstNote = pr.FirstNote, NumNotes = pr.NumNotes, Loop = pr.Held, Share = w == 0 }, 440, false); var sw = Stopwatch.StartNew(); set.Render(); var ms = sw.ElapsedMilliseconds;
                var env = new SampleSynth(pr.Patch).GetFrameEnvelope(60.1, out var hold); var p = SynthProject(way, false, set, out var song, out var inst, env, hold); var x = PlayNote(p, song, way, inst, pr.FirstNote, 1);
                line += $" | {WayName(way)} {set.Samples.Count,2} x {set.GetSize(p) / 1024.0,5:0.0} KB {set.WorstCents,3:0.0} c {ms,4} ms peak {x.Max(v => Math.Abs((int)v)),5}";
                if (wavs != null) WaveFile.Save(x, Path.Combine(wavs, $"{pr.Name} - {WayName(way)}.wav"), 44100, 1);
            }
            Console.WriteLine(line);
        }
        var rnd = new Random(7); var bad = 0; for (int i = 0; i < 300; i++) { var pt = SampleSynth.GetRandom(rnd, out var from); if (SynthPatch.Parse(pt.ToString()).ToString() != pt.ToString()) bad++; var held = i % 2 == 0; var syn = new SampleSynth(pt); var w = held ? syn.RenderLoop(33144, 40, 6000) : syn.Render(220, 33144, 8000); if (w.Any(double.IsNaN) || w.Any(double.IsInfinity) || w.Max(Math.Abs) > 1.0001 || w.Max(Math.Abs) < 0.99) { bad++; Console.WriteLine($"  bad : {pt}"); } }
        Console.WriteLine($"  300 random sounds, {bad} bad");
    }

    // Octaves from a sample : does it find its note, and are the new ones in tune?
    static void SynthOctaves()
    {
        double worst = 0; int bad = 0, total = 0, none = 0;
        foreach (var name in new[] { "Deep Bass", "Slap Bass", "Organ", "E-Piano", "Piano", "Marimba", "Strings", "Brass", "Flute", "Choir", "Guitar", "Lead" })
        {
            var pr = SampleSynth.Presets.First(q => q.Name == name); var line = $"  {name,-10}";
            foreach (var note in new[] { 13, 20, 27, 34, 41, 48 }.Select(n => n + (pr.FirstNote - 1) / 12 * 12 - 12 >= 5 ? n + (pr.FirstNote - 1) / 12 * 12 - 12 : n))
                foreach (var rate in new[] { 11025.0, 44100.0 })
                {
                    var f = SampleSet.GetNoteFrequency(note, 440) * 1.012; if (f > 1300) continue; var w = new SampleSynth(pr.Patch).Render(f, rate, (int)(rate * 0.8)).Select(x => (short)(x * 20000)).ToArray(); var found = RecordedSound.FindNote(w, rate); total++;
                    if (found == 0) { none++; line += $" {f:0}:none"; continue; }
                    var c = 1200 * Math.Log2(found / f); if (Math.Abs(c) > 25) { bad++; line += $" {f:0}:{found:0}"; } else worst = Math.Max(worst, Math.Abs(c));
                }
            Console.WriteLine(line);
        }
        Console.WriteLine($"  {total} sounds : {bad} wrong notes, {none} not found, the others within {worst:0.0} cents");
        // No note in these.
        foreach (var name in new[] { "Snare", "Clap", "Hi-Hat", "Crash" }) { var pr = SampleSynth.Presets.First(q => q.Name == name); Console.WriteLine($"  {name} : {RecordedSound.FindNote(new SampleSynth(pr.Patch).Render(200, 22050, 15000).Select(x => (short)(x * 20000)).ToArray(), 22050):0.0} Hz"); }

        // A recorded organ at 220 * 1.01 Hz, and the notes made from it through the chips.
        var root = 220 * 1.01; var rec = new SampleSynth(new SynthPatch().Set((SynthParam.Wave, (int)SynthWave.Organ), (SynthParam.Sustain, 100), (SynthParam.Length, 80))).Render(root, 22050, 22050 * 3 / 2).Select(x => (short)(x * 25000)).ToArray(); var det = RecordedSound.FindNote(rec, 22050); Console.WriteLine($"  recorded at {root:0.00} Hz, found {det:0.00} Hz");
        foreach (var wi in new[] { 0, 1, 5, 6, 8 })
            foreach (var mode in new[] { "once", "same length", "held" })
            {
                var way = SampleOnChips.Ways[wi]; var sw = Stopwatch.StartNew(); var set = new SampleSet(new RecordedSound(rec, 22050, det, mode == "same length"), new SampleSet.Options() { Way = way, ChipRate = RateOf(way), FirstNote = 25, NumNotes = 24, Loop = mode == "held", Share = wi == 0 }, 440, false); set.Render(); var ms = sw.ElapsedMilliseconds;
                var p = SynthProject(way, false, set, out var song, out var inst); var cents = new List<double>(); var noise = new List<double>(); var length = new List<double>();
                foreach (var note in new[] { 25, 31, 34, 37, 43, 48 }) { var x = PlayNote(p, song, way, inst, note, 4); var end = Array.FindLastIndex(x, v => Math.Abs((int)v) > 200); length.Add(end / 44100.0); var m = MeasureNote(x, SampleSet.GetNoteFrequency(note, 440)); if (m.cents != 999) { cents.Add(m.cents); noise.Add(m.noise); } }
                Console.WriteLine($"  {WayName(way),-24} {mode,-11} {set.Samples.Count,2} samples {set.GetSize(p) / 1024.0,6:0.0} KB, cents {string.Join(" ", cents.Select(c => c.ToString("0.0")))}, noise {string.Join(" ", noise.Select(c => c.ToString("0")))} dB, seconds {string.Join(" ", length.Select(c => c.ToString("0.00")))}, {ms} ms");
            }
    }

    // The volume envelope that goes with the held notes, and what is left after saving and loading.
    static void SynthSave()
    {
        var pt = new SynthPatch().Set((SynthParam.Wave, (int)SynthWave.Organ), (SynthParam.Attack, 45), (SynthParam.Decay, 55), (SynthParam.Sustain, 40), (SynthParam.Release, 60));
        foreach (var wi in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var way = SampleOnChips.Ways[wi]; var set = new SampleSet(new SampleSynth(pt), new SampleSet.Options() { Way = way, ChipRate = RateOf(way), FirstNote = 13, NumNotes = 24, Loop = true, Share = wi == 0 }, 440, false); set.Render();
            var env = new SampleSynth(pt).GetFrameEnvelope(60.0988, out var hold); var p = SynthProject(way, false, set, out var song, out var inst, env, hold);
            var ch = song.GetChannelByType(way.ChannelType); var pat = ch.CreatePatternAndInstance(0); var frame = song.PatternLength; void Put(int at, int note, int dur, int rel) { var n = pat.GetOrCreateNoteAt(at); n.Value = (byte)note; n.Instrument = inst; n.Duration = dur; if (SampleSet.HasVolume(way)) n.Release = rel; }
            Put(0, 25, frame - 8, frame * 5 / 8); song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); pat.RemoveUnsupportedChannelFeatures(false); var x = Render(song); var per = 44100 / 60.0988; var level = Enumerable.Range(0, Math.Min(frame, (int)(x.Length / per))).Select(i => { var s = 0.0; for (int k = (int)(i * per); k < (i + 1) * per; k++) s += x[k] * (double)x[k]; return Math.Sqrt(s / per); }).ToArray(); var top = level.Max();
            Console.WriteLine($"  {WayName(way),-24} level by 10 frames : {string.Join(" ", level.Where((v, i) => i % 10 == 0).Select(v => (v / top).ToString("0.00")))}");
            var file = Path.GetFullPath("synth.fms"); new ProjectFile().Save(p, file); var q = new ProjectFile().Load(file); var y = Render(q.Songs[0]); var same = x.Length == y.Length && x.SequenceEqual(y); var smp = q.Samples[0];
            var q2 = NewProject(ExpansionType.GetMaskFromValue(way.Expansion), out _, 1); var loaded = new ProjectFile().Load(file); q2.DeleteAllSongs(); q2.MergeProject(loaded); var z = Render(q2.Songs[0]); var same2 = x.Length == z.Length && x.SequenceEqual(z);
            Console.WriteLine($"    saved and loaded : {(same ? "the same" : "DIFFERENT")} ; into another project : {(same2 ? "the same" : "DIFFERENT")} ; from the synth {smp.IsFromSynth}, loop {smp.IsSeamlessLoop}, {new FileInfo(file).Length / 1024.0:0.0} KB");
        }
    }

    // The three kits through a few chips.
    static void SynthKits(string wavs = null)
    {
        for (int kit = 0; kit < DrumKits.Count; kit++)
            foreach (var wi in new[] { 0, 1, 5, 6 })
            {
                var way = SampleOnChips.Ways[wi]; var sw = Stopwatch.StartNew(); var set = new SampleSet(DrumKits.Get(kit), new SampleSet.Options() { Way = way, ChipRate = RateOf(way), FirstNote = 25 }, 440, false); set.Render(); var ms = sw.ElapsedMilliseconds; var p = SynthProject(way, false, set, out var song, out var inst); var all = new List<short>(); var line = "";
                for (int n = 25; n < 41; n++) { var x = PlayNote(p, song, way, inst, n, 1.2); var end = Array.FindLastIndex(x, v => Math.Abs((int)v) > 300); double c = 0, e = 0; for (int i = 1; i < x.Length; i++) { double d = x[i] - x[i - 1]; c += d * d; e += (double)x[i] * x[i]; } var bright = Math.Sqrt(c / (e + 1)) * 44100 / (2 * Math.PI); line += $" {DrumKits.DrumNames[n - 25]} {end / 44.1:0}ms/{x.Max(v => Math.Abs((int)v)) / 1000}k/{bright / 1000:0.0}kHz"; all.AddRange(x.Take(end + 4410)); }
                Console.WriteLine($"  kit {kit} {WayName(way),-24} {set.Samples.Count} samples {set.GetSize(p) / 1024.0:0.0} KB, {ms} ms :{line}"); if (wavs != null) WaveFile.Save(all.ToArray(), Path.Combine(wavs, $"kit {kit} - {WayName(way)}.wav"), 44100, 1);
            }
    }

    // The "Cleaner DPCM" option of the imported samples : noise with and without it, the size, and what the files keep.
    static void CleanDpcm()
    {
        double Db(byte[] d, short[] w, int start, double cut) { var v = start; var y = new double[2]; double k = 1 - Math.Exp(-2 * Math.PI * cut / 33144), s = 0, n = 0, m = w.Average(q => (double)q), a = 0, b = 0, c = 0, e = 0; for (int i = 0; i < Math.Min(d.Length * 8, w.Length) - 1; i++) { v = Math.Clamp(v + ((d[i / 8] >> (i & 7) & 1) != 0 ? 1 : -1), 0, 63); var t = w[i + 1] - m; var x = v * 1024.0 - 32768 - w[i + 1]; a += k * (t - a); b += k * (a - b); c += k * (x - c); e += k * (c - e); s += b * b; n += e * e; } return 10 * Math.Log10(s / n); }
        var better = 0; var total = 0;
        foreach (var name in new[] { "Deep Bass", "Organ", "E-Piano", "Strings", "Choir", "Guitar", "Orchestra Hit", "Kick", "Snare", "Crash" })
            foreach (var volume in new[] { 6000, 16000, 30000 })
            {
                var pr = SampleSynth.Presets.First(q => q.Name == name); var wave = new SampleSynth(pr.Patch).Render(SampleSet.GetNoteFrequency(pr.FirstNote + 5, 440), 33143.945, 30000).Select(x => (short)(x * volume)).ToArray(); var p = NewProject(0, out var song); var s = p.CreateDPCMSampleFromWavData("a", wave, 33144); s.Process(); var old = s.ProcessedData.ToArray(); var pcm = s.ProcessedPcm16Data.ToArray(); var sw = Stopwatch.StartNew(); s.CleanDpcm = true; s.Process(); var ms = sw.ElapsedMilliseconds; var now = s.ProcessedData; var a = Db(old, pcm, 32, 4000); var b = Db(now, pcm, 32, 4000); total++; if (b > a) better++;
                if (!pcm.SequenceEqual(s.ProcessedPcm16Data) || old.Length != now.Length) Console.WriteLine("  CHANGED the size or the PCM");
                Console.WriteLine($"  {name,-14} volume {volume / 327.67,3:0}% : {a,5:0.0} dB before, {b,5:0.0} dB with it ({b - a:+0.0;-0.0}), {old.Length} and {now.Length} bytes, {ms} ms");
                if (volume == 16000 && name == "Organ") { var f = Path.GetFullPath("clean.fms"); new ProjectFile().Save(p, f); var q = new ProjectFile().Load(f); Console.WriteLine($"    saved and loaded : {(q.Samples[0].CleanDpcm && q.Samples[0].ProcessedData.SequenceEqual(now) ? "the same" : "DIFFERENT")}, version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}"); s.CleanDpcm = false; s.Process(); new ProjectFile().Save(p, f); q = new ProjectFile().Load(f); Console.WriteLine($"    without it : {(!q.Samples[0].CleanDpcm && q.Samples[0].ProcessedData.SequenceEqual(old) ? "the same" : "DIFFERENT")}, version {BitConverter.ToInt32(File.ReadAllBytes(f), 4)}"); }
            }
        Console.WriteLine($"  cleaner in {better} of {total}");
    }
}

// "Poly DPCM" in the synth : an instrument with waves for the voices of the polyphony.
partial class Program
{
    static void SynthPoly(string wavs = null)
    {
        var way = new SampleOnChips.Way(ExpansionType.PolyDpcm, ChannelType.PolyDpcm1, false);
        Project Make(PolyWaveSet w, bool pal, out Song song, out Instrument inst) { var p = NewProject(ExpansionType.PolyDpcmMask, out song, 4); p.PalMode = pal; inst = w.AddToProject(p, "Synth", "kind=Synth;chip=-1"); return p; }
        var sine = new SynthPatch().Set((SynthParam.Sustain, 100)); var worst = 0.0; var where = ""; var held = 0;
        foreach (var pal in new[] { false, true })
            foreach (var pr in SampleSynth.Presets.Where(q => q.Held && q.Patch[SynthParam.Vibrato] == 0 && q.Patch[SynthParam.Noise] == 0 && q.Patch[SynthParam.Detune2] == 0).Append(new SampleSynth.Preset("Sine", true, 13, 24, sine)))
                foreach (var note in new[] { 13, 19, 25, 32, 40, 49 })
                {
                    var w = new PolyWaveSet(pr.Patch, 13, 37, true, 440, pal); var p = Make(w, pal, out var song, out var inst); var m = MeasureNote(PlayNote(p, song, way, inst, note, 1), PolyWaveSet.GetFrequency(note, 440)); held++;
                    if (Math.Abs(m.cents) > worst) { worst = Math.Abs(m.cents); where = $"{pr.Name} {Note.GetFriendlyName(note)} {(pal ? "PAL" : "NTSC")}"; }
                }
        Console.WriteLine($"  {held} held notes, the worst one is {worst:0.0} cents away ({where})");

        foreach (var pr in SampleSynth.Presets)
        {
            var first = pr.FirstNote + 12; var sw = Stopwatch.StartNew(); var w = new PolyWaveSet(pr.Patch, first, pr.NumNotes, pr.Held, 440, false); var ms = sw.Elapsed.TotalMilliseconds; var p = Make(w, false, out var song, out var inst); p.ValidateIntegrity();
            var note = first + pr.NumNotes / 2; var x = PlayNote(p, song, way, inst, note, 3.2); var per = 44100 / 60.0988; var top = x.Max(v => Math.Abs((int)v));
            // How much each second of the original looks like this one : its level in steps of a tenth of a second.
            var f = PolyWaveSet.GetFrequency(note, 440); var y = new SampleSynth(pr.Patch).Render(f, 44100, (int)(44100 * new SampleSynth(pr.Patch).GetDuration(f)));
            string Levels(Func<int, double> get, int n) { var l = Enumerable.Range(0, 10).Select(i => { var s = 0.0; for (int k = i * 4410; k < (i + 1) * 4410; k++) s += k < n ? get(k) * get(k) : 0; return Math.Sqrt(s / 4410); }).ToArray(); var mx = l.Max(); return string.Join(" ", l.Select(v => (v / mx).ToString("0.0"))); }
            var mean = x.Skip(20000).Average(v => (double)v);
            Console.WriteLine($"  {pr.Name,-14} {(pr.Held ? "held" : "once")} {w.Waves.Count,2} waves ({string.Join(",", w.Frames)}){(w.LoopWave >= 0 ? " loop " + w.LoopWave : "")} volume {w.Volumes.Length,3} hold {w.HoldFrame,3} arp {w.Arpeggio.Length} pitch {w.Pitches.Length}, {ms:0.0} ms, peak {top}");
            Console.WriteLine($"    level here     {Levels(k => x[k], x.Length)}\n    in the samples {Levels(k => y[k], y.Length)}");
            if (wavs != null) WaveFile.Save(x, Path.Combine(wavs, $"{pr.Name} - Poly DPCM.wav"), 44100, 1);
            var file = Path.GetFullPath("poly.fms"); new ProjectFile().Save(p, file); var q = new ProjectFile().Load(file); var z = Render(q.Songs[0]); var i2 = q.Instruments[0]; if (!x.SequenceEqual(z) || i2.SynthTag != inst.SynthTag || !i2.IsFromSynth) Console.WriteLine("    *** DIFFERENT after loading it");
            var txt = Path.GetFullPath("poly.txt"); new FamistudioTextFile().Save(p, txt, p.Songs.Select(s => s.Id).ToArray(), false); var t = new FamistudioTextFile().Load(txt); var zt = Render(t.Songs[0]); if (!x.SequenceEqual(zt)) Console.WriteLine("    *** DIFFERENT after the text file");
        }

        var rnd = new Random(33); var bad = 0; double slow = 0, sum = 0; var time = Stopwatch.StartNew(); var many = 0;
        for (int i = 0; i < 1500; i++)
        {
            var pt = SampleSynth.GetRandom(rnd, out var from); if (i % 3 == 0) for (var q = SynthParam.Wave; q < SynthParam.Count; q++) { var info = SynthPatch.GetInfo(q); if (rnd.Next(2) == 0) pt[q] = rnd.Next(info.Min, info.Max + 1); }
            var sw = Stopwatch.StartNew(); var w = new PolyWaveSet(pt, rnd.Next(1, 72), rnd.Next(4) == 0 ? 1 : rnd.Next(1, 7) * 12, i % 2 == 0, 440, i % 5 == 0); var ms = sw.Elapsed.TotalMilliseconds; if (i > 5) { slow = Math.Max(slow, ms); sum += ms; } many = Math.Max(many, w.Waves.Count);
            var ok = w.Waves.Count >= 1 && w.Waves.Count <= 16 && w.Frames.Count == w.Waves.Count && w.Frames.All(k => k >= 1 && k <= 63) && w.Volumes.Length >= 2 && w.Volumes.Length <= 256 && w.Volumes.Max() == 15 && w.Volumes[^1] == 0 && w.LoopWave < w.Waves.Count && w.HoldFrame < w.Volumes.Length - 1 && w.Arpeggio.Length <= 256 && w.Waves.All(k => k.Length == 64 && k.All(v => v <= 31)) && w.Waves.Any(k => k.Max() >= 30 || k.Min() <= 2);
            if (ok && i % 10 == 0) { var p = Make(w, false, out var song, out var inst); p.ValidateIntegrity(); var x = PlayNote(p, song, way, inst, 37, 0.5); if (x.Max(v => Math.Abs((int)v)) < 300) ok = false; }
            if (!ok) { bad++; if (bad < 6) Console.WriteLine($"  bad : {pt} : {w.Waves.Count} waves, volume {w.Volumes.Length} ({w.Volumes.Max()}), hold {w.HoldFrame}, arp {w.Arpeggio.Length}"); }
        }
        Console.WriteLine($"  1500 random sounds, {bad} bad, up to {many} waves, {sum / 1494:0.0} ms each (the slowest {slow:0} ms)");
    }
}

partial class Program
{
    // A chord with three of them, as a ROM for the NES. The ROM and its check are in PolyRom170.cs.
    static void SynthPolyRom()
    {
        var p = NewProject(ExpansionType.PolyDpcmMask, out var song, 4); p.Name = "Synth chord"; var names = new[] { "Strings", "E-Piano", "Reese Bass" };
        for (int v = 0; v < 3; v++)
        {
            var pr = SampleSynth.Presets.First(q => q.Name == names[v]); var inst = new PolyWaveSet(pr.Patch, 25, 24, pr.Held, 440, false).AddToProject(p, names[v], "kind=Synth;chip=-1"); var ch = song.GetChannelByType(ChannelType.PolyDpcm1 + v);
            for (int b = 0; b < song.Length; b++) { var pat = ch.CreatePatternAndInstance(b); for (int k = 0; k < 4; k++) { var n = pat.GetOrCreateNoteAt(k * song.PatternLength / 4); n.Value = (byte)(new[] { 37, 41, 25 }[v] + new[] { 0, 5, 7, 3 }[(b + k) % 4]); n.Instrument = inst; n.Duration = song.PatternLength / 4 - 6; } }
        }
        song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var x = Render(song); Console.WriteLine($"  the song in the app : {x.Length / 44100.0:0.0} s, peak {x.Max(v => Math.Abs((int)v))}"); var f = Path.GetFullPath("synthchord.fms"); new ProjectFile().Save(p, f); PolyRom(f);
    }
}
