using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : the 3-bit ADPCM chip of the Taikee TK-8007 consoles.
    //
    // Nobody knows the name of this chip, it is under a black blob. It plays most of the sound of the plug & play
    // consoles with the Taikee TK-8007 board (NES 2.0 mapper 419, wireless tennis and other sports), and of
    // the cartridge NJ033 of "Shin Samurai Spirits" (mapper 163, submapper 1).
    //
    // The CPU sends it bytes through 4 data pins and a clock ($410F and $4016), and reads a READY pin ($4017) :
    //
    //   $03 + 2 bytes  : sample rate, clock of the chip / period. Also clears the decoder.
    //   $04 + 96 bytes : new data for the whole buffer.
    //   $06 + 8 bytes  : one frame of data, and more of them while READY is high.
    //   $07            : stop, clears the buffer and the decoder.
    //   $55 $AA        : reset.
    //
    // The buffer has 12 frames. A frame is 8 bytes : 21 codes of 3 bits, the first one in the low bits, and the bit
    // that is left (the highest) is 1 when the frame has to be ignored. Each code has 2 bits of size and 1 bit
    // of sign, and the output has 8 bits.
    //
    // The rules of the decoder come from the source of Furbtendulator and from the NESdev wiki, this is
    // a new implementation. The 84 values of its table are a formula (see ComputeSteps). They were
    // checked with a recording of a real console : the waves follow each other (0.94), and the volume is the same at all the
    // frequencies. That console played period 512 at 7783 Hz, so its clock was 3.985 MHz, and it changed a
    // little during the recording. The documentation says 4.09 MHz, which was a guess.
    //
    // They were also checked with the 45 sounds of the NJ033 cartridge, without an emulator : many of them end at exactly 0,
    // and changing any of the 84 values by 1, or the limits of the output, breaks that.
    //
    // Not known : how loud it is next to the APU, and if other consoles have the same clock.
    // ------------------------------------------------------------------------------------
    public class Adpcm3BitApu : ManagedExpansionApu
    {
        public const double ClockHz = 3985000.0;

        public const int BufferFrames = 12;
        public const int BytesPerFrame = 8;
        public const int CodesPerFrame = 21;
        public const int NumCodes = 8;
        public const int NumSteps = 21;
        public const int NumStateValues = 6;
        private const ulong EmptyFrameBit = 1UL << 63;

        public const int DefaultRate = 0;
        public static readonly int[] Periods = { 512, 384, 256 }; // The games use 512 (voices, effects) and 384 (music). It is a 16-bit value, so 256 is possible.
        public const int NumRatesUsedByGames = 2;

        private static readonly int[] StepBase = { 5, 8, 8, 10, 12, 13, 16, 18, 21, 26, 29, 34, 40, 45, 52, 61, 69, 82, 93, 109, 125 };
        private static readonly int[] StepIndexChange = { -1, -1, 2, 4 };
        private static readonly int[] Steps = ComputeSteps();

        private static int[] ComputeSteps()
        {
            var steps = new int[NumSteps * NumCodes];

            for (int i = 0; i < NumSteps; i++)
            {
                for (int code = 0; code < NumCodes; code++)
                {
                    var delta = (2 * (code & 3) + 1) * StepBase[i] / 8;
                    steps[i * NumCodes + code] = (code & 4) != 0 ? -delta : delta;
                }
            }

            return steps;
        }

        public static double GetSampleRate(int rateIdx) => ClockHz / Periods[rateIdx];

        public static void Decode(int value, int step, int code, out int newValue, out int newStep)
        {
            newValue = Utils.Clamp(value + Steps[step * NumCodes + code], -128, 127);
            newStep  = Utils.Clamp(step + StepIndexChange[code & 3], 0, NumSteps - 1);
        }

        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;

        // In the chip.
        private readonly Queue<ulong> buffer = new Queue<ulong>(BufferFrames);
        private ulong codes;
        private int   numCodes;
        private int   period = Periods[DefaultRate];
        private int   value;
        private int   step;

        // The CPU.
        private byte[] data;
        private int    position;
        private bool   loop;

        private double nextSample;
        private double cyclesPerSample;
        private bool   enabled = true;

        public Adpcm3BitApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false; // The CPU talks to it with pins, not with registers of its own.

        protected override double CurrentLevel => enabled ? value * (DmcFullScaleLevel / 256.0) : 0.0;

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = numCodes > 0 || buffer.Count > 0 ? 1 : 0;
            state[1] = period;
            state[2] = (int)Math.Round(ClockHz / period);
            state[3] = buffer.Count;
            state[4] = step;
            state[5] = value;
        }

        public void Start(int time, byte[] frames, int newPeriod, bool loop)
        {
            PostEvent(time, EventStart, newPeriod | (loop ? 0x10000 : 0), frames);
        }

        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        protected override void ResetChip()
        {
            data = null;
            Command07();
            Command03(0, Periods[DefaultRate]);
        }

        private void Command03(int time, int newPeriod)
        {
            period = newPeriod;
            value = 0;
            step = 0;
            cyclesPerSample = cpuClockRate * period / ClockHz;
            nextSample = time + cyclesPerSample;
        }

        private void Command07()
        {
            buffer.Clear();
            numCodes = 0;
            value = 0;
            step = 0;
        }

        // What the program of the console does : send frames while the chip is READY.
        private void FillBuffer()
        {
            while (data != null && buffer.Count < BufferFrames)
            {
                var frame = BitConverter.ToUInt64(data, position);
                buffer.Enqueue((frame & EmptyFrameBit) != 0 ? 0 : frame); // An ignored frame plays as if all its codes were 0.
                position += BytesPerFrame;

                if (position >= data.Length)
                {
                    position = 0;
                    if (!loop)
                        data = null;
                }
            }
        }

        protected override void ApplyEvent(int time, int addr, int eventData, object obj)
        {
            data = null;
            Command07();

            if (addr == EventStart && obj is byte[] bytes && bytes.Length >= BytesPerFrame)
            {
                Command03(time, eventData & 0xffff);
                data = bytes;
                position = 0;
                loop = (eventData & 0x10000) != 0;
                FillBuffer();
            }
        }

        protected override void RunUntil(int time)
        {
            while (nextSample <= time)
            {
                if (numCodes == 0 && buffer.Count > 0)
                {
                    codes = buffer.Dequeue();
                    numCodes = CodesPerFrame;
                    FillBuffer();
                }

                // Without data it stays where it was.
                if (numCodes > 0)
                {
                    Decode(value, step, (int)(codes & 7), out value, out step);
                    codes >>= 3;
                    numCodes--;
                    SetOutput((int)nextSample, CurrentLevel);
                }

                nextSample += cyclesPerSample;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextSample -= frameCycles;
        }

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
