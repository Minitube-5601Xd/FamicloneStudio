using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamicloneStudio : DPCM polyphony.
    //
    // Not a chip. The CPU of the console mixes 3 wave voices and a sample voice into a buffer
    // in RAM, encodes the result as DPCM, and the DPCM channel of the 2A03 plays that buffer.
    // This class is the CPU part. It only uses operations that a 6502 can do in time, and the
    // ROM made by "PolyDpcmRomFile" does exactly the same ones : the tests compare every byte.
    //
    // - The DPCM channel runs at its fastest rate, 8 bits every 432 cycles (400 in PAL). That is
    //   4143 bytes per second, and the mixer makes one output value per byte.
    // - Each voice has a wave of 64 steps with values from 0 to 31, a 16-bit phase and 16
    //   volumes. The volume scales around 16, the silence, so a decay doesn't move the DAC.
    // - The sum of 4 voices goes from 0 to 124, and the DAC goes from 0 to 127 : it can't clip.
    // - Each bit moves the DAC by 2 up or down, so a byte can move it by -16 to +16, in steps
    //   of 4. The encoder looks at where the DAC really is, so errors never add up.
    // ------------------------------------------------------------------------------------
    public class PolyDpcmMixer
    {
        public const int NumVoices    = 3;  // Wave voices. The sample voice is apart.
        public const int WaveLength   = 64;
        public const int MaxValue     = 31;
        public const int MidValue     = 16;
        public const int NumVolumes   = 16;
        public const int DmcRateIndex = 15;
        public const int InitialLevel = MidValue * (NumVoices + 1); // The DAC in silence, 64.

        // CPU cycles that the DPCM channel takes to play one byte.
        public static int GetCyclesPerByte(bool pal) => NesApu.DmcPeriods[pal ? 1 : 0, DmcRateIndex] * 8;
        public static double GetSampleRate(bool pal) => (pal ? NesApu.FreqPal : NesApu.FreqNtsc) / (double)GetCyclesPerByte(pal);

        // Phase step for a frequency, 65536 is a whole cycle of the wave.
        public static ushort GetPhaseStep(double frequency, bool pal) => (ushort)Math.Min(0xffff, Math.Round(frequency * 65536.0 / GetSampleRate(pal)));

        // 5-bit values at each volume. The ROM has the same table.
        public static readonly byte[] VolumeTable = CreateVolumeTable();

        // For each difference (-128 to 127, as a byte) : the 8 bits to send, and what they do to the DAC.
        public static readonly byte[]  BitsTable = new byte[256];
        public static readonly sbyte[] MoveTable = new sbyte[256];

        private readonly byte[][] waves   = new byte[NumVoices][];
        private readonly ushort[] phases  = new ushort[NumVoices];
        private readonly ushort[] steps   = new ushort[NumVoices];
        private readonly int[]    volumes = new int[NumVoices];
        private readonly bool[]   muted   = new bool[NumVoices];
        private readonly bool[]   wrapped = new bool[NumVoices];

        private byte[] sample;
        private int    samplePos;
        private bool   sampleLoop;
        private bool   sampleMuted;
        private int    level = InitialLevel;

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

        private static byte[] CreateVolumeTable()
        {
            var table = new byte[NumVolumes * (MaxValue + 1)];

            for (int vol = 0; vol < NumVolumes; vol++)
            {
                for (int i = 0; i <= MaxValue; i++)
                    table[vol * (MaxValue + 1) + i] = (byte)(MidValue + (int)Math.Round((i - MidValue) * vol / 15.0, MidpointRounding.AwayFromZero));
            }

            return table;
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

        // One value from 0 to 31 per output byte. Null stops the sample.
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
            return wave == null || muted[voice] ? MidValue : VolumeTable[volumes[voice] * (MaxValue + 1) + wave[phases[voice] >> 10]];
        }

        public byte NextByte()
        {
            var sum = 0;

            for (int i = 0; i < NumVoices; i++)
            {
                var phase = phases[i] + steps[i];
                wrapped[i] = phase > 0xffff;
                phases[i] = (ushort)phase;
                sum += GetVoiceOutput(i);
            }

            if (sample != null)
            {
                sum += sampleMuted ? MidValue : sample[samplePos];

                if (++samplePos == sample.Length)
                {
                    samplePos = 0;
                    if (!sampleLoop)
                        sample = null;
                }
            }
            else
            {
                sum += MidValue;
            }

            var diff = (byte)(sum - level);
            level += MoveTable[diff];
            Debug.Assert(level >= 0 && level <= 126);

            return BitsTable[diff];
        }

        // Turns 8-bit PCM (the middle is $80) into the values of the sample voice.
        public static byte[] ConvertSample(byte[] pcm8)
        {
            var data = new byte[pcm8.Length];
            for (int i = 0; i < pcm8.Length; i++)
                data[i] = (byte)Math.Min(MaxValue, (pcm8[i] + 4) >> 3);
            return data;
        }
    }

    // Feeds the emulated DPCM channel. It plays a looped sample that never ends, and every byte it reads comes from here.
    public class PolyDpcmStream
    {
        public const int NumStateValues = 5; // Per voice : step, volume, output, phase, muted.
        public const int NumStates = PolyDpcmMixer.NumVoices * NumStateValues + 4; // Then : DAC, sample playing, position, length.

        public struct Event
        {
            public int    Time;
            public int    Voice; // NumVoices is the sample voice.
            public ushort Step;
            public int    Volume;
            public byte[] Data;
            public bool   Flag; // Reset the phase, or loop the sample.
        }

        private readonly PolyDpcmMixer mixer = new PolyDpcmMixer();
        private readonly List<Event> events = new List<Event>();
        private readonly int[] triggers = new int[PolyDpcmMixer.NumVoices];
        private readonly bool[] enabled = new bool[PolyDpcmMixer.NumVoices + 1];
        private readonly double samplesPerCycle;
        private readonly int triggerMid;
        private readonly int cyclesPerByte;
        private int nextByteTime; // CPU cycles, from the start of the frame.

        public PolyDpcmMixer Mixer => mixer;
        public List<Event> Recorder; // For the ROM export, then nothing is played.
        public bool AnyEnabled => Array.IndexOf(enabled, true) >= 0;

        public PolyDpcmStream(bool pal, int sampleRate)
        {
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
            AddEvent(new Event() { Time = time, Voice = PolyDpcmMixer.NumVoices, Data = data, Flag = loop });
        }

        private void ApplyEvents(int time)
        {
            var count = 0;

            for (; count < events.Count && events[count].Time <= time; count++)
            {
                var e = events[count];

                if (e.Voice == PolyDpcmMixer.NumVoices)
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

            for (int i = 0; i < PolyDpcmMixer.NumVoices; i++)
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

            if (voice == PolyDpcmMixer.NumVoices)
                mixer.MuteSample(!enable);
            else
                mixer.MuteVoice(voice, !enable);
        }

        public void ResetTriggers() => Array.Fill(triggers, ManagedExpansionApu.TriggerHold);
        public int GetTrigger(int voice) => triggers[voice];

        // For the register viewer.
        public void GetState(int[] state)
        {
            for (int i = 0; i < PolyDpcmMixer.NumVoices; i++)
            {
                state[i * NumStateValues + 0] = mixer.GetStep(i);
                state[i * NumStateValues + 1] = mixer.GetVolume(i);
                state[i * NumStateValues + 2] = mixer.GetVoiceOutput(i) - PolyDpcmMixer.MidValue;
                state[i * NumStateValues + 3] = mixer.GetPhase(i) >> 10;
                state[i * NumStateValues + 4] = enabled[i] ? 0 : 1;
            }

            var o = PolyDpcmMixer.NumVoices * NumStateValues;
            state[o + 0] = mixer.Level;
            state[o + 1] = mixer.IsSamplePlaying ? 1 : 0;
            state[o + 2] = mixer.SamplePosition;
            state[o + 3] = mixer.SampleLength;
        }

        public void GetWaves(byte[] waves)
        {
            for (int i = 0; i < PolyDpcmMixer.NumVoices; i++)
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
