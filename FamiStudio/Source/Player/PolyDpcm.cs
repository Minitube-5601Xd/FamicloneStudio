using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamicloneStudio : DPCM polyphony.
    //
    // Not a chip. The CPU of the console mixes 1 to 6 wave voices and a sample voice into a buffer
    // in RAM, encodes the result as DPCM, and the DPCM channel of the 2A03 plays that buffer.
    // This class is the CPU part. It only uses operations that a 6502 can do in time, and the
    // ROM made by "PolyDpcmRomFile" does exactly the same ones : the tests compare every byte.
    //
    // - The DPCM channel runs at its fastest rate, 8 bits every 432 cycles (400 in PAL). That is
    //   4143 bytes per second, and the mixer makes one output value per byte.
    // - Each voice has a wave of 64 steps with values from 0 to 31, a 16-bit phase and 16
    //   volumes. The volume scales around the silence, so a decay doesn't move the DAC.
    // - All of them share the DAC : the table of the volumes also scales each voice, so that the
    //   sum goes from 0 to 124 at most, and the DAC goes from 0 to 127 : it can't clip. With less
    //   voices, each one is louder, and there is less noise next to it.
    // - Each bit moves the DAC by 2 up or down, so a byte can move it by -16 to +16, in steps
    //   of 4. The encoder looks at where the DAC really is, so errors never add up.
    // ------------------------------------------------------------------------------------
    public class PolyDpcmMixer
    {
        public const int MaxVoices    = 6;  // Wave voices, what the CPU has time for. The sample voice is apart.
        public const int DefaultVoices = 3;
        public const int SampleVoice  = MaxVoices; // Its number, for the events and to mute it.
        public const int WaveLength   = 64;
        public const int MaxValue     = 31;
        public const int MidValue     = 16;
        public const int NumVolumes   = 16;
        public const int DmcRateIndex = 15;
        public const int InitialLevel = 64; // The DAC in silence, the middle.

        // CPU cycles that the DPCM channel takes to play one byte.
        public static int GetCyclesPerByte(bool pal) => NesApu.DmcPeriods[pal ? 1 : 0, DmcRateIndex] * 8;
        public static double GetSampleRate(bool pal) => (pal ? NesApu.FreqPal : NesApu.FreqNtsc) / (double)GetCyclesPerByte(pal);

        // Phase step for a frequency, 65536 is a whole cycle of the wave.
        public static ushort GetPhaseStep(double frequency, bool pal) => (ushort)Math.Min(0xffff, Math.Round(frequency * 65536.0 / GetSampleRate(pal)));

        // For each number of voices : how much the 5-bit values are scaled, and the value of a voice in silence. What is left
        // until 64 is the silence of the sample.
        private static readonly double[] Scales  = { 0.0, 2.0, 4.0 / 3.0, 1.0, 0.8, 0.64, 0.5625 };
        private static readonly int[]    Silence = { 0, 32, 21, 16, 13, 10, 9 };

        // What a voice adds to the mix, at each volume. The ROM has the same table.
        private static readonly byte[][] VolumeTables = CreateVolumeTables();

        public static byte[] GetVolumeTable(int numVoices) => VolumeTables[numVoices];
        public static int GetVoiceSilence(int numVoices) => Silence[numVoices];
        public static int GetSampleSilence(int numVoices) => InitialLevel - Silence[numVoices] * numVoices;

        // For each difference (-128 to 127, as a byte) : the 8 bits to send, and what they do to the DAC.
        public static readonly byte[]  BitsTable = new byte[256];
        public static readonly sbyte[] MoveTable = new sbyte[256];

        private readonly byte[][] waves   = new byte[MaxVoices][];
        private readonly ushort[] phases  = new ushort[MaxVoices];
        private readonly ushort[] steps   = new ushort[MaxVoices];
        private readonly int[]    volumes = new int[MaxVoices];
        private readonly bool[]   muted   = new bool[MaxVoices];
        private readonly bool[]   wrapped = new bool[MaxVoices];

        private readonly int    numVoices;
        private readonly int    voiceSilence;
        private readonly int    sampleSilence;
        private readonly byte[] volumeTable;

        private byte[] sample;
        private int    samplePos;
        private bool   sampleLoop;
        private bool   sampleMuted;
        private int    level = InitialLevel;

        public int  NumVoices => numVoices;
        public int  VoiceSilence => voiceSilence;
        public int  Level => level;
        public bool IsSamplePlaying => sample != null;
        public int  SamplePosition  => samplePos;
        public int  SampleLength    => sample != null ? sample.Length : 0;

        public ushort GetPhase (int voice) => phases[voice];
        public ushort GetStep  (int voice) => steps[voice];
        public int    GetVolume(int voice) => volumes[voice];
        public byte[] GetWave  (int voice) => waves[voice];
        public bool   HasWrapped(int voice) => wrapped[voice]; // If the last byte started a new cycle of the wave.

        static PolyDpcmMixer()
        {
            var patterns = CreateBitPatterns();

            for (int i = 0; i < 256; i++)
            {
                var ones = Utils.Clamp(((sbyte)i + 18) >> 2, 0, 8);
                BitsTable[i] = patterns[ones];
                MoveTable[i] = (sbyte)(ones * 4 - 16);
            }
        }

        public PolyDpcmMixer(int numVoices)
        {
            this.numVoices = Utils.Clamp(numVoices, 1, MaxVoices);
            voiceSilence   = GetVoiceSilence(this.numVoices);
            sampleSilence  = GetSampleSilence(this.numVoices);
            volumeTable    = GetVolumeTable(this.numVoices);
        }

        private static byte[][] CreateVolumeTables()
        {
            var tables = new byte[MaxVoices + 1][];

            for (int voices = 1; voices <= MaxVoices; voices++)
            {
                var table = new byte[NumVolumes * (MaxValue + 1)];

                for (int vol = 0; vol < NumVolumes; vol++)
                {
                    for (int i = 0; i <= MaxValue; i++)
                        table[vol * (MaxValue + 1) + i] = (byte)(Silence[voices] + (int)Math.Round((i - MidValue) * vol / 15.0 * Scales[voices], MidpointRounding.AwayFromZero));
                }

                tables[voices] = table;
            }

            return tables;
        }

        // The byte with "n" ones that stays closest to a straight line. The DAC ignores a step that would take it
        // out of 0-127, so on the way it can't go further than both ends of the line, plus one step up.
        private static byte[] CreateBitPatterns()
        {
            var patterns = new byte[9];
            var best = new double[9];
            Array.Fill(best, double.MaxValue);

            for (int bits = 0; bits < 256; bits++)
            {
                var move = 0;
                var ones = 0;

                for (int b = 0; b < 8; b++)
                    ones += (bits >> b) & 1;

                var end = ones * 4 - 16;
                var min = Math.Min(0, end);
                var max = Math.Max(0, end) + 2;
                var error = 0.0;

                for (int b = 0; b < 8; b++) // The lowest bit goes out first.
                {
                    move += ((bits >> b) & 1) != 0 ? 2 : -2;
                    if (move < min || move > max)
                        error = double.MaxValue;
                    else if (error != double.MaxValue)
                        error += (move - end * (b + 1) / 8.0) * (move - end * (b + 1) / 8.0);
                }

                if (error < best[ones])
                {
                    best[ones] = error;
                    patterns[ones] = (byte)bits;
                }
            }

            return patterns;
        }

        public void SetVoice(int voice, ushort step, int volume, byte[] wave)
        {
            Debug.Assert(wave == null || wave.Length == WaveLength);

            steps[voice] = step;
            volumes[voice] = volume;
            if (wave != null)
                waves[voice] = wave;
        }

        public void ResetPhase(int voice)
        {
            phases[voice] = 0;
        }

        // One value per output byte, see "ConvertSample". Null stops the sample.
        public void StartSample(byte[] data, bool loop)
        {
            sample = data != null && data.Length > 0 ? data : null;
            samplePos = 0;
            sampleLoop = loop;
        }

        public void MuteVoice(int voice, bool mute) => muted[voice] = mute;
        public void MuteSample(bool mute) => sampleMuted = mute;

        // What voice "voice" adds to the mix right now.
        public int GetVoiceOutput(int voice)
        {
            var wave = waves[voice];
            return wave == null || muted[voice] ? voiceSilence : volumeTable[volumes[voice] * (MaxValue + 1) + wave[phases[voice] >> 10]];
        }

        public byte NextByte()
        {
            var sum = 0;

            for (int i = 0; i < numVoices; i++)
            {
                var phase = phases[i] + steps[i];
                wrapped[i] = phase > 0xffff;
                phases[i] = (ushort)phase;
                sum += GetVoiceOutput(i);
            }

            if (sample != null)
            {
                sum += sampleMuted ? sampleSilence : sample[samplePos];

                if (++samplePos == sample.Length)
                {
                    samplePos = 0;
                    if (!sampleLoop)
                        sample = null;
                }
            }
            else
            {
                sum += sampleSilence;
            }

            var diff = (byte)(sum - level);
            level += MoveTable[diff];
            Debug.Assert(level >= 0 && level <= 126);

            return BitsTable[diff];
        }

        // Turns 8-bit PCM (the middle is $80) into the values of the sample voice, scaled like the others.
        public static byte[] ConvertSample(byte[] pcm8, int numVoices)
        {
            var silence = GetSampleSilence(numVoices);
            var scale   = Scales[numVoices] / 8.0;
            var min     = Math.Max(-silence, (int)Math.Round(-MidValue * Scales[numVoices]));
            var max     = (int)Math.Round((MaxValue - MidValue) * Scales[numVoices]);

            var data = new byte[pcm8.Length];
            for (int i = 0; i < pcm8.Length; i++)
                data[i] = (byte)(silence + Utils.Clamp((int)Math.Floor((pcm8[i] - 128) * scale + 0.5), min, max));
            return data;
        }
    }

    // Feeds the emulated DPCM channel. It plays a looped sample that never ends, and every byte it reads comes from here.
    public class PolyDpcmStream
    {
        public const int NumStateValues = 5; // Per voice : step, volume, output, phase, muted.
        public const int NumStates = PolyDpcmMixer.MaxVoices * NumStateValues + 4; // Then : DAC, sample playing, position, length.

        public struct Event
        {
            public int    Time;
            public int    Voice; // Or PolyDpcmMixer.SampleVoice.
            public ushort Step;
            public int    Volume;
            public byte[] Data;
            public bool   Flag; // Reset the phase, or loop the sample.
        }

        private readonly PolyDpcmMixer mixer;
        private readonly List<Event> events = new List<Event>();
        private readonly int[] triggers = new int[PolyDpcmMixer.MaxVoices];
        private readonly bool[] enabled = new bool[PolyDpcmMixer.MaxVoices + 1];
        private readonly double samplesPerCycle;
        private readonly int triggerMid;
        private readonly int cyclesPerByte;
        private int nextByteTime; // CPU cycles, from the start of the frame.

        public PolyDpcmMixer Mixer => mixer;
        public List<Event> Recorder; // For the ROM export, then nothing is played.
        public bool AnyEnabled => enabled[PolyDpcmMixer.SampleVoice] || Array.IndexOf(enabled, true, 0, mixer.NumVoices) >= 0;

        public PolyDpcmStream(int numVoices, bool pal, int sampleRate)
        {
            mixer = new PolyDpcmMixer(numVoices);
            samplesPerCycle = sampleRate / (double)(pal ? NesApu.FreqPal : NesApu.FreqNtsc);
            cyclesPerByte = PolyDpcmMixer.GetCyclesPerByte(pal);
            triggerMid = sampleRate / (pal ? 100 : 120);
            Array.Fill(enabled, true);
            ResetTriggers();
        }

        public void Start(int time)
        {
            nextByteTime = time;
        }

        private void AddEvent(Event e)
        {
            (Recorder ?? events).Add(e);
        }

        public void SetVoice(int time, int voice, ushort step, int volume, byte[] wave)
        {
            AddEvent(new Event() { Time = time, Voice = voice, Step = step, Volume = volume, Data = wave });
        }

        public void ResetPhase(int time, int voice)
        {
            AddEvent(new Event() { Time = time, Voice = voice, Flag = true, Volume = -1 });
        }

        public void StartSample(int time, byte[] data, bool loop)
        {
            AddEvent(new Event() { Time = time, Voice = PolyDpcmMixer.SampleVoice, Data = data, Flag = loop });
        }

        private void ApplyEvents(int time)
        {
            var count = 0;

            for (; count < events.Count && events[count].Time <= time; count++)
            {
                var e = events[count];

                if (e.Voice == PolyDpcmMixer.SampleVoice)
                    mixer.StartSample(e.Data, e.Flag);
                else if (e.Volume < 0)
                    mixer.ResetPhase(e.Voice);
                else
                    mixer.SetVoice(e.Voice, e.Step, e.Volume, e.Data);
            }

            if (count > 0)
                events.RemoveRange(0, count);
        }

        public byte ReadByte()
        {
            ApplyEvents(nextByteTime);
            var data = mixer.NextByte();
            nextByteTime += cyclesPerByte;

            for (int i = 0; i < mixer.NumVoices; i++)
            {
                if (mixer.HasWrapped(i) && mixer.GetVolume(i) > 0)
                {
                    var trigger = Math.Max(0, (int)(nextByteTime * samplesPerCycle)); // Heard after the byte that is playing now.
                    if (triggers[i] < 0 || Math.Abs(triggerMid - trigger) < Math.Abs(triggerMid - triggers[i]))
                        triggers[i] = trigger;
                }
            }

            return data;
        }

        public void EndFrame(int frameCycles, bool seeking)
        {
            // The DPCM channel doesn't run while seeking.
            while (seeking && nextByteTime < frameCycles)
                ReadByte();

            nextByteTime -= frameCycles;

            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                e.Time -= frameCycles;
                events[i] = e;
            }
        }

        public void EnableVoice(int voice, bool enable)
        {
            enabled[voice] = enable;

            if (voice == PolyDpcmMixer.SampleVoice)
                mixer.MuteSample(!enable);
            else
                mixer.MuteVoice(voice, !enable);
        }

        public void ResetTriggers() => Array.Fill(triggers, ManagedExpansionApu.TriggerHold);
        public int GetTrigger(int voice) => triggers[voice];

        // For the register viewer.
        public void GetState(int[] state)
        {
            for (int i = 0; i < mixer.NumVoices; i++)
            {
                state[i * NumStateValues + 0] = mixer.GetStep(i);
                state[i * NumStateValues + 1] = mixer.GetVolume(i);
                state[i * NumStateValues + 2] = mixer.GetVoiceOutput(i) - mixer.VoiceSilence;
                state[i * NumStateValues + 3] = mixer.GetPhase(i) >> 10;
                state[i * NumStateValues + 4] = enabled[i] ? 0 : 1;
            }

            var o = PolyDpcmMixer.MaxVoices * NumStateValues;
            state[o + 0] = mixer.Level;
            state[o + 1] = mixer.IsSamplePlaying ? 1 : 0;
            state[o + 2] = mixer.SamplePosition;
            state[o + 3] = mixer.SampleLength;
        }

        public void GetWaves(byte[] waves)
        {
            for (int i = 0; i < mixer.NumVoices; i++)
            {
                var wave = mixer.GetWave(i);
                if (wave != null)
                    Array.Copy(wave, 0, waves, i * PolyDpcmMixer.WaveLength, PolyDpcmMixer.WaveLength);
                else
                    Array.Fill(waves, (byte)PolyDpcmMixer.MidValue, i * PolyDpcmMixer.WaveLength, PolyDpcmMixer.WaveLength);
            }
        }
    }
}
