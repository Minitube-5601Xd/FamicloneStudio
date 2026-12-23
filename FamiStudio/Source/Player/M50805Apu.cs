using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : Mitsubishi M50805 speech synthesizer.
    //
    // The chip that talks in "Family Trainer: Aerobics Studio" (Bandai). It doesn't play samples : it
    // makes a voice from scratch, with a PARCOR synthesizer, 50 frames per second. A frame has the energy,
    // the pitch and 8 reflection coefficients (K1 to K8). Pulses (voiced sounds) or noise (unvoiced
    // sounds) go through a lattice filter with these coefficients, which works like a throat and a
    // mouth. The output has 7 bits, at 10 kHz. A second of speech takes about 200 bytes or less.
    //
    // Frame, in the ROM of the chip (7680 bits) :
    //   energy (5 bits) : 0 is silence and 31 is the end of the phrase, these frames have nothing else.
    //   repeat (1 bit)  : 1, the frame keeps the K of the previous one and ends after the pitch.
    //   pitch  (6 bits) : 0 is unvoiced.
    //   K1 to K8 (6, 6, 4, 4, 4, 4, 4 and 3 bits).
    //
    // There is no public documentation of how it works inside. The tables come from the photos of
    // the die by Sean Riddle, who also dumped the ROM and recorded the output of the chip. The rest of the
    // rules (times, interpolation, excitation, noise, filter) were found by comparing models with his
    // recordings, for FamiStudio: Dream Update. This class gives the same value as the real chip for
    // about half of the samples, and at most 1 step away for 79% of them (signal to noise ratio from
    // 17 to 26 dB). The only part that isn't known is how the multiplier of the filter rounds.
    // ------------------------------------------------------------------------------------
    public class M50805Synth
    {
        public const int SampleRateHz = 10000;
        public const int NumK         = 8;
        public const int FrameValues  = 2 + NumK; // Energy, pitch, K1 to K8.
        public const int FrameSamples = 200;
        public const int StepSamples  = 25;       // The values change 8 times per frame.
        public const int MaxOutput    = 63;
        public const int RomBits      = 7680;

        public const int EnergyBits   = 5;
        public const int EnergyEnd    = 31;
        public const int PitchBits    = 6;

        public static readonly int[] KBits = { 6, 6, 4, 4, 4, 4, 4, 3 };

        // Energy codes 1 to 7 aren't used by the game, what they do is unknown.
        public static readonly int[] EnergyTable =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8,
            9, 11, 13, 15, 17, 19, 22, 27, 37, 50, 70, 83, 98, 115, 127, 0
        };

        public static readonly int[] PitchTable =
        {
            0, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33,
            34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 49, 50,
            51, 53, 54, 56, 57, 59, 61, 63, 65, 67, 69, 71, 73, 75, 79, 81,
            84, 86, 89, 93, 97, 101, 105, 109, 113, 117, 121, 125, 129, 133, 137, 199
        };

        public static readonly int[][] KTables =
        {
            new int[] { -127, -126, -125, -124, -123, -122, -121, -120, -119, -118, -117, -116, -115, -114, -113, -112,
                        -111, -109, -106, -104, -101, -98, -94, -89, -86, -81, -76, -70, -64, -57, -49, -41,
                        -32, -27, -22, -17, -11, -6, 0, 6, 12, 18, 25, 30, 38, 44, 51, 55,
                        59, 64, 68, 73, 78, 81, 85, 90, 96, 102, 105, 108, 112, 116, 119, 124 },
            new int[] { -87, -76, -70, -63, -56, -48, -40, -31, -27, -22, -18, -13, -8, -4, 0, 6,
                        11, 15, 20, 24, 29, 33, 38, 42, 46, 50, 54, 58, 61, 65, 68, 72,
                        75, 78, 81, 83, 86, 89, 91, 93, 95, 97, 99, 101, 103, 104, 106, 107,
                        109, 110, 111, 112, 114, 115, 117, 118, 120, 121, 122, 123, 124, 125, 126, 127 },
            new int[] { -108, -100, -91, -79, -66, -51, -35, -18, 0, 17, 34, 48, 62, 73, 82, 90 },
            new int[] { -92, -83, -73, -61, -48, -33, -17, 0, 16, 32, 47, 61, 73, 83, 92, 100 },
            new int[] { -86, -78, -69, -59, -48, -37, -25, -12, 0, 12, 24, 36, 47, 56, 65, 74 },
            new int[] { -70, -61, -50, -39, -26, -13, 0, 13, 27, 39, 51, 62, 72, 81, 88, 95 },
            new int[] { -78, -69, -59, -48, -37, -25, -13, 0, 13, 25, 36, 47, 57, 62, 74, 82 },
            new int[] { -69, -48, -24, 0, 23, 44, 62, 76 },
        };

        // How far each step of the interpolation goes towards the next frame (1/8, 1/8, 1/8, 1/4, 1/4, 1/4, 1/2, 1).
        private static readonly int[] InterpolationShifts = { 3, 3, 3, 2, 2, 2, 1, 0 };

        // When each value is loaded, in samples from the start of a step.
        private const int VoicedDelay = 24;
        private const int EnergyDelay = 25; // Also the pitch.
        private const int KDelay      = 28; // K1, then the next one every 2 samples.
        private const int PulseCount  = 12;

        // 13-bit LFSR. It starts at the same place for each phrase.
        private const int NoiseStart  = 539;
        private static readonly int NoiseSeed = ComputeNoiseSeed();

        private static int ClockNoise(int lfsr)
        {
            return ((lfsr << 1) | (((lfsr >> 12) ^ (lfsr >> 3) ^ (lfsr >> 2) ^ lfsr) & 1)) & 0x1fff;
        }

        private static int ComputeNoiseSeed()
        {
            var lfsr = 0x1000; // Bit 0 is the last bit that came in.
            for (int i = 12; i < NoiseStart; i++)
                lfsr = ClockNoise(lfsr);
            return lfsr;
        }

        private readonly int[][] steps; // All the steps of the interpolation.
        private readonly int numSamples;
        private int[] b = new int[NumK + 1];
        private int sample;
        private int counter;
        private int noise;

        public int NumSamples => numSamples;
        public int Position => sample;
        public bool Done => sample >= numSamples;

        // The values that are being used now.
        public int[] Current { get; } = new int[FrameValues];
        public bool Voiced { get; private set; }

        // "frames" don't include the end.
        public M50805Synth(IList<int[]> frames)
        {
            numSamples = frames.Count * FrameSamples;
            steps = Interpolate(frames);
            Restart();
        }

        public void Restart()
        {
            Array.Clear(b, 0, b.Length);
            Array.Clear(Current, 0, Current.Length);
            Voiced = false;
            sample = 0;
            counter = 0;
            noise = NoiseSeed;
        }

        private static int[][] Interpolate(IList<int[]> frames)
        {
            var steps = new int[frames.Count * 8 + 8][];

            if (frames.Count == 0)
                return steps;

            // The phrase ends with the energy going to 0.
            var end = (int[])frames[frames.Count - 1].Clone();
            end[0] = 0;

            var cur = (int[])frames[0].Clone();
            for (int i = 0; i < 8; i++)
                steps[i] = cur;

            for (int f = 0; f < frames.Count; f++)
            {
                var from = frames[f];
                var to   = f + 1 < frames.Count ? frames[f + 1] : end;

                // Nothing changes until the last step between voiced and unvoiced, or out of silence.
                var hold = (from[1] == 0) != (to[1] == 0) || (from[0] == 0 && to[0] != 0);

                for (int i = 0; i < 8; i++)
                {
                    var next = (int[])cur.Clone();
                    if (!hold || i == 7)
                    {
                        for (int j = 0; j < FrameValues; j++)
                            next[j] = hold ? to[j] : cur[j] + ((to[j] - cur[j]) >> InterpolationShifts[i]);
                    }
                    steps[8 + f * 8 + i] = cur = next;
                }
            }

            return steps;
        }

        private int[] GetStep(int delay)
        {
            return steps[Utils.Clamp((sample - delay + FrameSamples) / StepSamples, 0, steps.Length - 1)];
        }

        // Next sample, -63 to 63. "unclamped" is the same without the limits of the output.
        public int Clock(out int unclamped)
        {
            unclamped = 0;

            if (Done)
                return 0;

            // The pitch counter never stops. The pulse is given when it reaches 12.
            if (sample > 0)
                counter = counter >= Current[1] ? 0 : counter + 1;

            var step = GetStep(EnergyDelay);
            Current[0] = step[0];
            Current[1] = step[1];
            Voiced = GetStep(VoicedDelay)[1] > 0;

            var energy = Current[0];
            var e = 0;

            if (Voiced)
                e = counter == PulseCount && Current[1] > 0 ? energy * 4 : 0;
            else if (energy > 0)
                e = energy * ((noise & 1) != 0 ? -12 : 4) - 2;

            noise = ClockNoise(noise);

            // Lattice filter. The values have 3 more bits than the output.
            for (int j = NumK - 1; j >= 0; j--)
            {
                if (sample >= 3 + j * 2)
                    Current[2 + j] = GetStep(KDelay + j * 2)[2 + j];

                var k = Current[2 + j];
                e -= (k * b[j]) >> 7;
                b[j + 1] = b[j] + ((k * e + 16) >> 7);
            }

            b[0] = e;
            sample++;

            unclamped = e >= 0 ? e >> 3 : -(~e >> 3);
            return Utils.Clamp(unclamped, -MaxOutput, MaxOutput);
        }

        // ------------------------------------------------------------------------
        // Bits of the ROM, first bit in the MSB of the first byte.
        // ------------------------------------------------------------------------

        public static List<int[]> DecodeFrames(byte[] data, out int numBits)
        {
            var frames = new List<int[]>();
            var prev = new int[FrameValues];
            var pos = 0;

            int ReadBits(int count)
            {
                var value = 0;
                for (int i = 0; i < count; i++, pos++)
                    value = (value << 1) | (pos / 8 < data.Length ? (data[pos / 8] >> (7 - (pos & 7))) & 1 : 1); // Past the end, only 1s : energy 31.
                return value;
            }

            while (true)
            {
                var energy = ReadBits(EnergyBits);
                if (energy == EnergyEnd)
                    break;

                var frame = (int[])prev.Clone();
                frame[0] = EnergyTable[energy];

                if (energy != 0)
                {
                    var repeat = ReadBits(1) != 0;
                    frame[1] = PitchTable[ReadBits(PitchBits)];

                    if (!repeat)
                    {
                        for (int i = 0; i < NumK; i++)
                            frame[2 + i] = KTables[i][ReadBits(KBits[i])];
                    }
                }

                frames.Add(frame);
                prev = frame;
            }

            numBits = pos;
            return frames;
        }
    }

    public class M50805Apu : ManagedExpansionApu
    {
        // Playing, frame, frame count, bits of the phrase, bits of the project, output, voiced, then the energy, the pitch and K1 to K8.
        public const int NumStateValues = 7 + M50805Synth.FrameValues;

        // Without the circuit : same swing as the 2A03 DMC going from 0 to 127.
        private const double OutputScale = DmcFullScaleLevel / (2 * M50805Synth.MaxOutput);

        // With the circuit : for 1 volt at Q4. Measured in a recording of a real cartridge, where the triangle of the console, that
        // has only one volume, tells how loud the voice is. In that recording the fundamental of the triangle is at 0.100,
        // the same as here, and each volt of the voice is 0.25.
        private const double CircuitScale = 0.25;

        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;

        private M50805Synth synth; // null when idle.
        private bool loop;
        private bool enabled = true;
        private int  output;
        private int  numBits;
        private double nextTick;
        private double cyclesPerTick;
        private M50805Circuit circuit; // null for the output of the chip alone.
        private int  circuitStep;

        public M50805Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            cyclesPerTick = cpuClockRate / M50805Synth.SampleRateHz;
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false; // It only has pins to pick a phrase and start it.

        // Sound circuit of the cartridge, or the chip alone. Set once, before anything plays.
        public void SetCircuit(bool enable)
        {
            circuit = enable ? new M50805Circuit() : null;
            Reset();
        }

        // Bits that all the phrases of the project would take in the ROM, set by the player.
        public int ProjectBits { get; set; }

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = synth != null ? 1 : 0;
            state[1] = synth != null ? synth.Position / M50805Synth.FrameSamples : 0;
            state[2] = synth != null ? synth.NumSamples / M50805Synth.FrameSamples : 0;
            state[3] = numBits;
            state[4] = ProjectBits;
            state[5] = output;
            state[6] = synth != null && synth.Voiced ? 1 : 0;

            for (int i = 0; i < M50805Synth.FrameValues; i++)
                state[7 + i] = synth != null ? synth.Current[i] : 0;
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
            output = 0;
            numBits = 0;
            circuitStep = 0;
            circuit?.Reset();
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            synth = null;
            output = 0;

            if (addr == EventStart && obj is byte[] bytes)
            {
                var frames = M50805Synth.DecodeFrames(bytes, out numBits);

                if (frames.Count > 0)
                {
                    synth = new M50805Synth(frames);
                    loop = data != 0;
                    nextTick = time;
                    circuitStep = 0;
                }
            }
        }

        protected override void RunUntil(int time)
        {
            if (circuit != null)
            {
                RunCircuitUntil(time);
                return;
            }

            while (synth != null && nextTick <= time)
            {
                if (synth.Done)
                {
                    if (loop)
                        synth.Restart();
                    else
                        synth = null;
                }

                output = synth != null ? synth.Clock(out _) : 0;
                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerTick;
            }
        }

        // Same thing, but the circuit runs 16 times per sample, and it keeps going after the end of the phrase.
        private void RunCircuitUntil(int time)
        {
            var cyclesPerStep = cyclesPerTick / M50805Circuit.StepsPerSample;

            if (synth == null && circuit.IsAtRest)
            {
                circuit.Reset();
                circuitStep = 0;
                nextTick = Math.Max(nextTick, time);
                return;
            }

            while (nextTick <= time)
            {
                if (circuitStep == 0)
                {
                    if (synth != null && synth.Done)
                    {
                        if (loop)
                            synth.Restart();
                        else
                            synth = null;
                    }

                    output = synth != null ? synth.Clock(out _) : 0;
                }

                circuit.Step(output, circuitStep);
                circuitStep = (circuitStep + 1) % M50805Circuit.StepsPerSample;
                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerStep;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextTick -= frameCycles;
        }

        protected override double CurrentLevel => !enabled ? 0.0 : circuit != null ? circuit.Output * CircuitScale : output * OutputScale;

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
