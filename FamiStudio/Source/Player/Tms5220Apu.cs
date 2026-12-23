using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : Texas Instruments TMS5220 speech synthesizer, "LPC-PE".
    //
    // The educational Famiclones of the 90s speak English with a chip that takes the speech frames of the TMS5220, the
    // chip that came after the one of the Speak & Spell. NESdev calls that format LPC-PE (NES 2.0 mappers 177, 178, 241, 518
    // and 602 : ABC, Subor 999, Subor V, SB-2000...). It doesn't play samples : 40 times per second, the
    // game sends the energy, the pitch, and 10 reflection coefficients (K1 to K10) with the shape of the mouth.
    //
    // Frame, first bit in the LSB of the first byte, each field starts with its high bit :
    //   energy (4 bits) : 0 is silence and 15 is the end, these frames have nothing else.
    //   repeat (1 bit)  : 1, the frame keeps the K of the previous one and ends after the pitch.
    //   pitch  (6 bits) : 0 is unvoiced, and only K1 to K4 follow.
    //   K1 to K10 (5, 5, 4, 4, 4, 4, 4, 3, 3 and 3 bits).
    //
    // This class is a port of MAME's "tms5220.cpp" (BSD-3-Clause, by Frank Palazzolo, Aaron Giles, Jonathan Gevaryahu,
    // Raphael Nabet, Couriersud and Michael Zapf), only for playing a phrase. The tables are the ones that MAME checked
    // with photos of the die of a real TMS5220. It gives the same samples as MAME, bit by bit.
    //
    // Not known : the clock of these consoles (here, 640 kHz, 8000 samples per second, the one of the manual of Texas
    // Instruments), what filter they have after the chip (here, none), and if the chips inside of them are exact copies. NESdev only says that
    // they take the same data. Also, the real chip waits for up to 25 ms more before it starts to talk.
    // ------------------------------------------------------------------------------------
    public class Tms5220Synth
    {
        public const int SampleRateHz = 8000;
        public const int NumK         = 10;
        public const int NumKUnvoiced = 4;
        public const int FrameSamples = 200;
        public const int EnergyBits   = 4;
        public const int EnergyEnd    = 15;
        public const int PitchBits    = 6;
        public const int MaxOutput    = 2047; // Of the filter, the DAC only takes the 8 high bits.

        public static readonly int[] KBits = { 5, 5, 4, 4, 4, 4, 4, 3, 3, 3 };

        public static readonly int[] EnergyTable = { 0, 1, 2, 3, 4, 6, 8, 11, 16, 23, 33, 47, 63, 85, 114, 0 };

        public static readonly int[] PitchTable =
        {
            0, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29,
            30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 44, 46, 48,
            50, 52, 53, 56, 58, 60, 62, 65, 68, 70, 72, 76, 78, 80, 84, 86,
            91, 94, 98, 101, 105, 109, 114, 118, 122, 127, 132, 137, 142, 148, 153, 159
        };

        public static readonly int[][] KTables =
        {
            new int[] { -501, -498, -497, -495, -493, -491, -488, -482, -478, -474, -469, -464, -459, -452, -445, -437,
                        -412, -380, -339, -288, -227, -158, -81, -1, 80, 157, 226, 287, 337, 379, 411, 436 },
            new int[] { -328, -303, -274, -244, -211, -175, -138, -99, -59, -18, 24, 64, 105, 143, 180, 215,
                        248, 278, 306, 331, 354, 374, 392, 408, 422, 435, 445, 455, 463, 470, 476, 506 },
            new int[] { -441, -387, -333, -279, -225, -171, -117, -63, -9, 45, 98, 152, 206, 260, 314, 368 },
            new int[] { -328, -273, -217, -161, -106, -50, 5, 61, 116, 172, 228, 283, 339, 394, 450, 506 },
            new int[] { -328, -282, -235, -189, -142, -96, -50, -3, 43, 90, 136, 182, 229, 275, 322, 368 },
            new int[] { -256, -212, -168, -123, -79, -35, 10, 54, 98, 143, 187, 232, 276, 320, 365, 409 },
            new int[] { -308, -260, -212, -164, -117, -69, -21, 27, 75, 122, 170, 218, 266, 314, 361, 409 },
            new int[] { -256, -161, -66, 29, 124, 219, 314, 409 },
            new int[] { -256, -176, -96, -15, 65, 146, 226, 307 },
            new int[] { -205, -132, -59, 14, 87, 160, 234, 307 },
        };

        // The pulse of the voice. The rest is 0.
        public static readonly int[] ChirpTable =
        {
            0x00, 0x03, 0x0f, 0x28, 0x4c, 0x6c, 0x71, 0x50, 0x25, 0x26, 0x4c, 0x44, 0x1a, 0x32, 0x3b, 0x13,
            0x37, 0x1a, 0x25, 0x1f, 0x1d
        };

        private const int NoiseLevel = 0x40;

        // How far each step of the interpolation goes towards the next frame.
        private static readonly int[] InterpolationShifts = { 0, 3, 3, 3, 2, 2, 1, 1 };

        private readonly byte[] data;
        private int  bitPosition;

        // The names of these are the ones of MAME.
        private int  ip;       // Interpolation period, 0 to 7.
        private int  pc;       // Parameter counter, 0 to 12.
        private int  subcycle; // 1 or 2.
        private bool talk;
        private bool talkDelayed;
        private bool inhibit;
        private bool pitchZero;
        private bool oldSilence;
        private bool oldUnvoiced;
        private bool zeroAll;
        private bool zeroUnvoiced;
        private int  newEnergyIdx;
        private int  newPitchIdx;
        private int[] newKIdx = new int[NumK];
        private int  energy;
        private int  prevEnergy;
        private int  pitch;
        private int  pitchCount;
        private int  noise;
        private int[] k = new int[NumK];
        private int[] u = new int[NumK + 1];
        private int[] x = new int[NumK];

        public bool Done => !talkDelayed;
        public int  Frame { get; private set; } // Number of frames read.
        public bool Voiced => !oldUnvoiced;
        public int  Energy => energy;
        public int  Pitch => pitch;
        public int[] K => k;

        public Tms5220Synth(byte[] data)
        {
            this.data = data;
            Restart();
        }

        public void Restart()
        {
            bitPosition = 0;
            ip = 0;
            pc = 0;
            subcycle = 1;
            talk = true;
            talkDelayed = true;
            inhibit = true;
            pitchZero = false;
            oldSilence = true;
            oldUnvoiced = true;
            zeroAll = true;
            zeroUnvoiced = true;
            newEnergyIdx = 0;
            newPitchIdx = 0;
            for (int i = 0; i < NumK; i++)
                newKIdx[i] = i < 4 ? 0 : i < 7 ? 15 : 7;
            energy = 0;
            prevEnergy = 0;
            pitch = 0;
            pitchCount = 0;
            noise = 0x1fff;
            Array.Clear(k, 0, k.Length);
            Array.Clear(u, 0, u.Length);
            Array.Clear(x, 0, x.Length);
            Frame = 0;
        }

        private int ReadBits(int count)
        {
            var value = 0;

            for (int i = 0; i < count; i++, bitPosition++)
                value = (value << 1) | ((bitPosition >> 3) < data.Length ? (data[bitPosition >> 3] >> (bitPosition & 7)) & 1 : 1); // Past the end, only 1s : energy 15.

            return value;
        }

        private void ReadFrame()
        {
            zeroAll = false;
            zeroUnvoiced = false;
            Frame++;

            newEnergyIdx = ReadBits(EnergyBits);
            if (newEnergyIdx == 0 || newEnergyIdx == EnergyEnd)
                return;

            var repeat = ReadBits(1) != 0;
            newPitchIdx = ReadBits(PitchBits);
            zeroUnvoiced = newPitchIdx == 0;

            if (repeat)
                return;

            for (int i = 0; i < (newPitchIdx == 0 ? NumKUnvoiced : NumK); i++)
                newKIdx[i] = ReadBits(KBits[i]);
        }

        private static int Wrap(int value, int bits)
        {
            return (value << (32 - bits)) >> (32 - bits);
        }

        private static int Multiply(int a, int b)
        {
            return (Wrap(a, 10) * Wrap(b, 15)) >> 9;
        }

        private int Interpolate(int from, int to)
        {
            return inhibit && ip != 0 ? from : from + ((to - from) >> InterpolationShifts[ip]);
        }

        private void UpdateParameters()
        {
            if (ip == 0 && pc == 12 && subcycle == 1)
            {
                ReadFrame();

                if (newEnergyIdx == EnergyEnd)
                    talk = false;

                var newUnvoiced = newPitchIdx == 0;
                var newSilence  = newEnergyIdx == 0;

                // The values jump at the end of the frame when the voice changes too much.
                inhibit = oldUnvoiced != newUnvoiced || (oldSilence && !newSilence) || (oldUnvoiced && newSilence);
            }
            else if (subcycle == 2)
            {
                if (pc == 0)
                {
                    if (ip == 0)
                        pitchZero = false;
                    energy = zeroAll ? 0 : Interpolate(energy, EnergyTable[newEnergyIdx]);
                }
                else if (pc == 1)
                {
                    pitch = zeroAll ? 0 : Interpolate(pitch, PitchTable[newPitchIdx]);
                }
                else
                {
                    var i = pc - 2;
                    k[i] = (i < NumKUnvoiced ? zeroAll : zeroUnvoiced) ? 0 : Interpolate(k[i], KTables[i][newKIdx[i]]);
                }
            }
        }

        private void NextCycle()
        {
            subcycle++;

            if (subcycle == 2 && pc == 12)
            {
                if (ip == 7)
                {
                    if (inhibit)
                        pitchZero = true;

                    oldSilence  = newEnergyIdx == 0;
                    oldUnvoiced = newPitchIdx == 0;
                    talkDelayed = talk;
                }

                subcycle = 1;
                pc = 0;
                ip = (ip + 1) & 7;
            }
            else if (subcycle == 3)
            {
                subcycle = 1;
                pc++;
            }

            pitchCount++;
            if (pitchCount >= pitch || pitchZero)
                pitchCount = 0;
            pitchCount &= 0x1ff;
        }

        // Next sample, -128 to 127. "unclamped" is the same before the clipping, with 4 more bits.
        public int Clock(out int unclamped)
        {
            unclamped = -1;

            if (Done)
                return -1; // The real chip does this.

            UpdateParameters();

            var excitation = 0;

            if (oldUnvoiced)
                excitation = (noise & 1) != 0 ? -NoiseLevel : NoiseLevel;
            else if (pitchCount < ChirpTable.Length)
                excitation = ChirpTable[pitchCount];

            for (int i = 0; i < 20; i++)
                noise = (noise << 1) | (((noise >> 12) ^ (noise >> 3) ^ (noise >> 2) ^ noise) & 1);

            // Lattice filter.
            u[NumK] = Multiply(prevEnergy, excitation << 6);
            for (int i = NumK - 1; i >= 0; i--)
                u[i] = u[i + 1] - Multiply(k[i], x[i]);
            for (int i = NumK - 1; i >= 1; i--)
                x[i] = x[i - 1] + Multiply(k[i - 1], u[i - 1]);
            x[0] = u[0];
            prevEnergy = energy;

            unclamped = Wrap(u[0], 15);
            NextCycle();

            return Utils.Clamp(unclamped, -MaxOutput - 1, MaxOutput) >> 4;
        }
    }

    public class Tms5220Apu : ManagedExpansionApu
    {
        // Playing, frame, bits of the phrase, output, voiced, then the energy, the pitch and K1 to K10.
        public const int NumStateValues = 7 + Tms5220Synth.NumK;

        private const double OutputScale = DmcFullScaleLevel / 256.0; // Same swing as the 2A03 DMC going from 0 to 127.

        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;

        private Tms5220Synth synth; // null when idle.
        private bool loop;
        private bool enabled = true;
        private int  output = -1;
        private int  numBytes;
        private double nextTick;
        private double cyclesPerTick;

        public Tms5220Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            cyclesPerTick = cpuClockRate / Tms5220Synth.SampleRateHz;
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false; // Each console has it at a different address.

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = synth != null ? 1 : 0;
            state[1] = synth != null ? synth.Frame : 0;
            state[2] = numBytes;
            state[3] = output;
            state[4] = synth != null && synth.Voiced ? 1 : 0;
            state[5] = synth != null ? synth.Energy : 0;
            state[6] = synth != null ? synth.Pitch : 0;

            for (int i = 0; i < Tms5220Synth.NumK; i++)
                state[7 + i] = synth != null ? synth.K[i] : 0;
        }

        public void StartPhrase(int time, byte[] data, bool loop)
        {
            PostEvent(time, EventStart, loop ? 1 : 0, data);
        }

        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        protected override void ResetChip()
        {
            synth = null;
            output = -1;
            numBytes = 0;
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            synth = null;
            output = -1;

            if (addr == EventStart && obj is byte[] bytes && bytes.Length > 0)
            {
                synth = new Tms5220Synth(bytes);
                numBytes = bytes.Length;
                loop = data != 0;
                nextTick = time;
            }
        }

        protected override void RunUntil(int time)
        {
            while (synth != null && nextTick <= time)
            {
                if (synth.Done)
                {
                    if (loop)
                        synth.Restart();
                    else
                        synth = null;
                }

                output = synth != null ? synth.Clock(out _) : -1;
                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerTick;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextTick -= frameCycles;
        }

        protected override double CurrentLevel => enabled ? output * OutputScale : 0.0;

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }
    }
}
