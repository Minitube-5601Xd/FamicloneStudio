using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : V.R. Technology VT32 ADPCM / PCM.
    //
    // The VT32 is a NES-on-a-chip that came after the VT02 / VT03 and before the VT368 / VT369.
    // It adds 2 sample channels that play from the ROM by themselves :
    //
    //   $4012, $4035, $4036 : address of the sample, in units of 64 bytes.
    //   $4010 : rate of channel 1, the same table as the DMC. The games write $0C.
    //   $4032 : rate of channel 2, a period in CPU cycles. The games write 111.
    //   Both count one cycle more than the number : 107 cycles (16727 Hz) and 112 cycles (15980 Hz).
    //   $4033 : bit 7 PCM, bit 6 ADPCM, bit 4 plays channel 1, bit 3 plays channel 2.
    //   $4014 : (read) the channels that are playing. $4037, $4038, $4039 stop them.
    //
    // - ADPCM : IMA ADPCM, 4 bits per sample, high nibble first, with 3 differences. The value is
    //   clamped to 12 bits, the step index goes up by 1, 2, 4 or 6 (not 2, 4, 6 or 8), and the table stops
    //   at 1552, like the one of OKI. The bytes $00 $00 $FF end the sample.
    // - PCM : 8 bits, unsigned. $FF ends the sample.
    //
    // There is no public datasheet of its sound. The registers come from the reverse engineering work of
    // NewRisingSun, in the NintendulatorNRS emulator (the VT32 page of the NESdev wiki is an older version of it, where
    // $4031 / $4032 were thought to be volumes), and of the author of Furbtendulator. This is a new implementation.
    //
    // The decoder was checked with the ADPCM samples in the ROM of a Lexibook console, that writes $50 to $4033 to play
    // them. A sample starts and ends in silence, so with the right rules it must come back to 0 : 1862 of 1896 do. With the 89
    // steps of IMA, or the 59 of the emulators, less than 1500 do.
    //
    // The rates are different from the emulators, which use $4032 for both channels. They come from the
    // sound driver of a VT32 console (NX-85) and were measured in recordings of 3 other ones, see
    // "VT32 findings.md". Those games use PCM. Nobody has recorded a console that plays ADPCM.
    //
    // The addresses of the registers collide with the ones of the VT02 ($4031 to $4036), and both
    // can be used in the same project here, so the channels are driven by commands instead.
    // ------------------------------------------------------------------------------------
    public class Vt32Apu : ManagedExpansionApu
    {
        public const int NumVoices = 2;

        // What each option writes to $4010 (channel 1) and $4032 (channel 2). The third one is what the
        // games use, and the first one is what the menu of the NX-85 writes. The other two are possible,
        // but nobody has seen them.
        public static readonly int[] DmcRates = {   7,   9,  12, 13 };
        public static readonly int[] Periods  = { 222, 160, 111, 84 };
        public const int DefaultRate = 2;

        public static readonly int[] IndexTable = { -1, -1, -1, -1, 1, 2, 4, 6 };

        // The steps of IMA ADPCM, up to 1552.
        public static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17,
            19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552
        };

        // CPU cycles from one sample to the next. Always the NTSC table of the DMC : no known clone of the 2A03
        // has the PAL one, not even in PAL consoles (NESdev wiki, "CPU variants").
        public static int GetCyclesPerSample(int voiceIdx, int rateIdx)
        {
            return (voiceIdx == 0 ? NesApu.DmcPeriods[0, DmcRates[rateIdx]] : Periods[rateIdx]) + 1;
        }

        public static double GetSampleRate(int voiceIdx, int rateIdx, bool pal)
        {
            return (double)(pal ? ClockRatePAL : ClockRateNTSC) / GetCyclesPerSample(voiceIdx, rateIdx);
        }

        // Decodes one nibble. The value has 12 bits, "step" is the index in the step table.
        public static void Decode(int value, int step, int nibble, out int newValue, out int newStep)
        {
            var size = StepTable[step];
            var diff = size >> 3;

            if ((nibble & 4) != 0) diff += size;
            if ((nibble & 2) != 0) diff += size >> 1;
            if ((nibble & 1) != 0) diff += size >> 2;

            newValue = Utils.Clamp((nibble & 8) != 0 ? value - diff : value + diff, -2048, 2047);
            newStep  = Utils.Clamp(step + IndexTable[nibble & 7], 0, StepTable.Length - 1);
        }

        public static bool IsAdpcmEnd(byte[] data, int address)
        {
            return address + 2 < data.Length && data[address] == 0x00 && data[address + 1] == 0x00 && data[address + 2] == 0xff;
        }

        // One voice has the same swing as the 2A03 DMC going from 0 to 127. How loud the
        // channels are next to the APU on a real console isn't known.
        private const double OutputScale = DmcFullScaleLevel / 4096.0;

        private const int EventStart  = 0x100000; // + voice.
        private const int EventStop   = 0x100010;

        private const int FlagPcm  = 1;
        private const int FlagLoop = 2;

        private class Voice
        {
            public byte[] Data;
            public int  Address;
            public bool SecondNibble;
            public bool Pcm;
            public bool Loop;
            public bool Playing;
            public bool Enabled = true;
            public int  Sample;
            public int  Step;
            public double NextTick;
            public int  Cycles; // Per sample.

            public int Output => Enabled ? Sample : 0;

            public void Start(double time, byte[] data, bool pcm, bool loop)
            {
                Data = data;
                Pcm = pcm;
                Loop = loop;
                NextTick = time;
                Playing = data != null && !IsEnd(0);
                Restart();
            }

            public void Stop()
            {
                Playing = false;
                Sample = 0;
            }

            private void Restart()
            {
                Address = 0;
                SecondNibble = false;
                Sample = 0;
                Step = 0;
            }

            private bool IsEnd(int address)
            {
                if (address >= Data.Length)
                    return true;

                return Pcm ? Data[address] == 0xff : IsAdpcmEnd(Data, address);
            }

            public void Clock()
            {
                if (IsEnd(Address))
                {
                    if (!Loop)
                    {
                        Stop();
                        return;
                    }

                    // The CPU starts it again as soon as $4014 tells that it is done.
                    Restart();
                }

                if (Pcm)
                {
                    Sample = (Data[Address++] - 0x80) << 4;
                }
                else
                {
                    var nibble = SecondNibble ? Data[Address++] & 15 : Data[Address] >> 4;
                    SecondNibble = !SecondNibble;
                    Decode(Sample, Step, nibble, out Sample, out Step);
                }
            }
        }

        private Voice[] voices = new Voice[NumVoices];

        public Vt32Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            Reset();
        }

        public override int NumChannels => NumVoices;
        public override bool IsRegister(int addr) => false; // See above.

        public void SetCyclesPerSample(int idx, int cycles)
        {
            voices[idx].Cycles = Math.Max(1, cycles);
        }

        public void SetRate(int rateIdx)
        {
            for (int i = 0; i < NumVoices; i++)
                SetCyclesPerSample(i, GetCyclesPerSample(i, rateIdx));
        }

        // Register viewer.
        public const int NumStateValues = 7; // Per voice.

        public void GetState(int[] state)
        {
            for (int i = 0; i < NumVoices; i++)
            {
                var v = voices[i];
                var o = i * NumStateValues;
                state[o + 0] = v.Playing ? 1 : 0;
                state[o + 1] = v.Pcm ? 1 : 0;
                state[o + 2] = v.Address;
                state[o + 3] = v.Sample;
                state[o + 4] = v.Step;
                state[o + 5] = v.Cycles;
                state[o + 6] = (int)Math.Round(cpuClockRate / v.Cycles);
            }
        }

        public void StartVoice(int time, int idx, byte[] data, bool pcm, bool loop)
        {
            PostEvent(time, EventStart + idx, (pcm ? FlagPcm : 0) | (loop ? FlagLoop : 0), data);
        }

        public void StopVoice(int time, int idx)
        {
            PostEvent(time, EventStop + idx, 0, null);
        }

        protected override void ResetChip()
        {
            for (int i = 0; i < NumVoices; i++)
            {
                var enabled = voices[i] == null || voices[i].Enabled;
                var cycles  = voices[i] == null ? GetCyclesPerSample(i, DefaultRate) : voices[i].Cycles;
                voices[i] = new Voice() { Enabled = enabled, Cycles = cycles };
            }
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            var voice = voices[addr & 0xf];

            switch (addr & ~0xf)
            {
                case EventStart: voice.Start(time, obj as byte[], (data & FlagPcm) != 0, (data & FlagLoop) != 0); break;
                case EventStop:  voice.Stop(); break;
            }
        }

        protected override void RunUntil(int time)
        {
            while (true)
            {
                // Each voice has its own rate and starts at its own time.
                Voice next = null;
                foreach (var v in voices)
                {
                    if (v.Playing && v.NextTick <= time && (next == null || v.NextTick < next.NextTick))
                        next = v;
                }

                if (next == null)
                    return;

                var tick = next.NextTick;
                next.Clock();
                next.NextTick += next.Cycles;
                SetOutput((int)tick, CurrentLevel);
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            foreach (var v in voices)
                v.NextTick -= frameCycles;
        }

        protected override double CurrentLevel => (voices[0].Output + voices[1].Output) * OutputScale;

        public override void EnableChannel(int idx, bool enable)
        {
            if (idx >= 0 && idx < NumVoices && voices[idx].Enabled != enable)
            {
                voices[idx].Enabled = enable;
                ChangeLevelSilently();
            }
        }
    }
}
