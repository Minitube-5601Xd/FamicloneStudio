using System;
using System.IO;
using System.Linq;
using FamiStudio;

// 1 to 6 voices of DPCM polyphony (1.7.1) : "polyvoices" checks the app, "polyheavy" writes a song that never stops changing for each number of voices, for "polyrom".
partial class Program
{
    static void PolyVoices()
    {
        // The DAC : the sum of all the voices at their loudest has to fit, and 3 voices have to be what 1.7.0 had.
        for (int n = 1; n <= PolyDpcmMixer.MaxVoices; n++)
        {
            var t = PolyDpcmMixer.GetVolumeTable(n); var all = PolyDpcmMixer.ConvertSample(Enumerable.Range(0, 256).Select(i => (byte)i).ToArray(), n); int lo = t.Min() * n + all.Min(), hi = t.Max() * n + all.Max(), quiet = Enumerable.Range(0, 16).Sum(v => Math.Abs(t[v * 32 + 16] - PolyDpcmMixer.GetVoiceSilence(n))) + Math.Abs(all[128] - PolyDpcmMixer.GetSampleSilence(n));
            var m = new PolyDpcmMixer(n); var rnd = new Random(n); var square = Enumerable.Range(0, 64).Select(i => (byte)(i < 32 ? 0 : 31)).ToArray(); var smp = PolyDpcmMixer.ConvertSample(Enumerable.Range(0, 5000).Select(i => (byte)(rnd.Next(2) * 255)).ToArray(), n); int dac = PolyDpcmMixer.InitialLevel, ignored = 0, wrong = 0, dl = 127, dh = 0;
            for (int i = 0; i < 300000; i++) { if (i % 69 == 0) for (int v = 0; v < n; v++) m.SetVoice(v, (ushort)rnd.Next(65536), rnd.Next(4) == 0 ? rnd.Next(16) : 15, square); if (i % 5000 == 0) m.StartSample(smp, false); var b = m.NextByte(); for (int k = 0; k < 8; k++) { var d = dac + ((b >> k & 1) != 0 ? 2 : -2); if (d < 0 || d > 127) ignored++; else dac = d; dl = Math.Min(dl, dac); dh = Math.Max(dh, dac); } if (dac != m.Level) wrong++; }
            var same = n != 3 || Enumerable.Range(0, 512).All(i => t[i] == 16 + (int)Math.Round((i % 32 - 16) * (i / 32) / 15.0, MidpointRounding.AwayFromZero)) && all.Select((v, i) => v == Math.Min(31, (i + 4) >> 3)).All(x => x);
            Console.WriteLine($"  {n} : a voice goes from {t.Min()} to {t.Max()}, the sample from {all.Min()} to {all.Max()}, the sum from {lo} to {hi}{(lo < 0 || hi > 127 ? " IT DOESN'T FIT" : "")}, silence off by {quiet}. 300000 random bytes : DAC {dl} to {dh}, {ignored} steps ignored, {wrong} wrong{(n == 3 ? $", like 1.7.0 {same}" : "")}");
        }
        // Each voice has its own channel, sounds in tune, and the files keep it.
        double first = 0;
        for (int n = 1; n <= PolyDpcmMixer.MaxVoices; n++)
        {
            var p = NewProject(ExpansionType.NoneMask, out var song, 2); p.SetExpansionAudioMask(ExpansionType.PolyDpcmMask, 1, true, n); var inst = PolyInst(p, "Sine", WavePresetType.Sine); var L = song.PatternLength; var fl = 44100 / 60.0988; double worst = 0; string[] notes = { "A2", "C3", "E3", "G3", "A3", "D3" };
            for (int c = 0; c < n; c++) { Put(song, ChannelType.PolyDpcm1 + c, 0, c * (L / 6), notes[c], inst, L / 6 - 2); Put(song, ChannelType.PolyDpcm1 + c, 1, 0, notes[c], inst, L - 4); } song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); var w = Render(song);
            for (int c = 0; c < n; c++) worst = Math.Max(worst, Math.Abs(1200 * Math.Log2(Freq(w, (int)((c * (L / 6) + 2) * fl), (int)(fl * (L / 6 - 5))) / (440.0 * Math.Pow(2, (Note.FromFriendlyName(notes[c]) - Note.FromFriendlyName("A4")) / 12.0)))));
            var level = Mag(w, (int)(3 * fl), 12000, 110); if (n == 1) first = level; var solo = Enumerable.Range(0, n).All(c => Render(song, 1L << song.GetChannelByType(ChannelType.PolyDpcm1 + c).Index).Max(v => Math.Abs((int)v)) > 500);
            var f = Path.Combine(Out, "polyv.fms"); new ProjectFile().Save(p, f); var ver = BitConverter.ToInt32(File.ReadAllBytes(f), 4); var q = new ProjectFile().Load(f); var g = Path.Combine(Out, "polyv.txt"); new FamistudioTextFile().Save(q, g, q.Songs.Select(s => s.Id).ToArray(), false); var r = new FamistudioTextFile().Load(g);
            Console.WriteLine($"  {n} : {song.Channels.Length} channels, tuning within {worst:0.0} cents, a voice at {20 * Math.Log10(level / first):+0.0;-0.0;0.0} dB, each one alone {solo}. Saved as version {ver} : {q.PolyDpcmVoices} voices, same sound {Render(q.Songs[0]).SequenceEqual(w)}. Text : {r.PolyDpcmVoices} voices, same sound {Render(r.Songs[0]).SequenceEqual(w)}");
        }
        // Changing the number, and undoing it with a copy.
        {
            var p = NewProject(ExpansionType.NoneMask, out var song, 2); p.SetExpansionAudioMask(ExpansionType.PolyDpcmMask | ExpansionType.Vrc6Mask, 1, true, 6); var inst = PolyInst(p, "Saw", WavePresetType.Sawtooth); for (int c = 0; c < 6; c++) Put(song, ChannelType.PolyDpcm1 + c, 0, c * 10, "A2", inst, 100); Put(song, ChannelType.Vrc6Saw, 0, 0, "A2", p.CreateInstrument(ExpansionType.Vrc6, "V"), 50); song.InvalidateCumulativePatternCache();
            string Now() => $"{p.PolyDpcmVoices} voices, {song.Channels.Length} channels, {song.Channels.Count(c => c.IsPolyDpcmChannel && c.Patterns.Count > 0)} with notes"; var a = Now(); p.SetExpansionAudioMask(p.ExpansionAudioMask, 1, true, 2); p.ValidateIntegrity(); var b = Now(); p.SetExpansionAudioMask(p.ExpansionAudioMask, 1, true, 5); p.ValidateIntegrity(); var c2 = Now(); p.SetExpansionAudioMask(p.ExpansionAudioMask); p.ValidateIntegrity(); var d = Now(); var o = p.DeepClone(); p.SetExpansionAudioMask(ExpansionType.Vrc6Mask); p.ValidateIntegrity(); var e = Now(); p.SetExpansionAudioMask(ExpansionType.PolyDpcmMask); p.ValidateIntegrity();
            Console.WriteLine($"  6 : {a} / to 2 : {b} / to 5 : {c2} / without saying : {d} (copy {o.PolyDpcmVoices}) / off : {e} / on : {Now()}");
            var x = NewProject(ExpansionType.NoneMask, out _); x.SetExpansionAudioMask(ExpansionType.PolyDpcmMask, 1, true, 2); var y = NewProject(ExpansionType.NoneMask, out var ys); y.SetExpansionAudioMask(ExpansionType.PolyDpcmMask, 1, true, 5); ys.Name = "Other"; Put(ys, ChannelType.PolyDpcm5, 0, 0, "A2", PolyInst(y, "S", WavePresetType.Sawtooth), 50); var ok = x.MergeProject(y); x.ValidateIntegrity(); Console.WriteLine($"  importing songs of 5 voices into a project of 2 : {ok}, {x.PolyDpcmVoices} voices");
        }
    }

    static void PolyHeavy()
    {
        for (int n = 1; n <= PolyDpcmMixer.MaxVoices; n++)
        {
            var p = NewProject(ExpansionType.NoneMask, out var song, 3); p.SetExpansionAudioMask(ExpansionType.PolyDpcmMask, 1, true, n); p.Name = $"Heavy, {n} voices"; song.Name = "All of it at once"; song.SetLoopPoint(1); var L = song.PatternLength; string[] ns = { "A1", "C2", "E2", "A2", "C3", "E3", "G3", "A3" }; var lead = p.CreateInstrument(ExpansionType.None, "Lead");
            var insts = Enumerable.Range(0, 4).Select(k => { var i = PolyInst(p, "I" + k, (byte)new[] { WavePresetType.Triangle, WavePresetType.Sawtooth, WavePresetType.Square50, WavePresetType.Sine }[k]); var v = i.Envelopes[EnvelopeType.Volume]; v.Length = 40; for (int j = 0; j < 40; j++) v.Values[j] = (sbyte)(15 - (j * (k + 3)) % 9); return i; }).ToArray();
            var kit = p.CreateInstrument(ExpansionType.None, "Kit"); kit.MapDPCMSample(C4, p.CreateDPCMSampleFromWavData("Long", Sine(22050, 180, 3.5, 0.95), 22050), 15); kit.MapDPCMSample(C4 + 1, p.CreateDPCMSampleFromWavData("Loop", Sine(22050, 300, 0.05, 0.95), 22050), 15, true);
            for (int b = 0; b < 3; b++)
            {
                // In the first half every voice begins in the same frame, and all of them slide or have vibrato, so that all of it changes in every frame.
                for (int c = 0; c < n; c++) for (int i = 0; i < 16; i++) { var x = Put(song, ChannelType.PolyDpcm1 + c, b, i * L / 16, ns[(i * (c + 1) + b) % 8], insts[(i + c) % 4], L / 16 - 1, 15 - (i + c) % 3); if (i % 2 == 0) { x.VibratoSpeed = (byte)(4 + c); x.VibratoDepth = (byte)(5 + c); } else x.SlideNoteTarget = (byte)Note.FromFriendlyName(ns[(i + c + 3) % 8]); }
                var s1 = Put(song, ChannelType.Square1, b, 0, "A3", lead, L - 4, 6); s1.VibratoSpeed = 5; s1.VibratoDepth = 6; var s2 = Put(song, ChannelType.Square2, b, 0, "E3", lead, L - 4, 6); s2.VibratoSpeed = 4; s2.VibratoDepth = 7; var tr = Put(song, ChannelType.Triangle, b, 0, "A2", lead, L - 4); tr.VibratoSpeed = 6; tr.VibratoDepth = 5; for (int i = 0; i < 8; i++) Put(song, ChannelType.Noise, b, i * L / 8, "A5", lead, 5, 9); Put(song, ChannelType.Dpcm, b, 0, b == 1 ? "C#4" : "C4", kit, L - 1);
            }
            song.InvalidateCumulativePatternCache(); p.ValidateIntegrity(); new ProjectFile().Save(p, $"polyheavy{n}.fms");
        }
        Console.WriteLine("  polyheavy1.fms to polyheavy6.fms");
    }
}
