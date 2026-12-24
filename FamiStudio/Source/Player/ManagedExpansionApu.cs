using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : base class for the sound chips that are emulated in C#.
    //
    // The native emulator (NesSndEmu) can't be rebuilt here, so the chips it doesn't know
    // about (MMC5 PCM, NEC uPD7756C, OKI MSM6585, ...) are emulated in C# and their output
    // is added to the native output, exactly like the VT02 (see Vt02Apu.cs).
    //
    // - Events (register writes, sample starts, ...) are queued with the CPU cycle at which
    //   they happen, and applied at that exact cycle when the frame ends.
    // - The chips set their output level at precise CPU cycles, which is turned into
    //   band-limited steps (same kernel as Blip_Buffer, with the same treble EQ), then the
    //   same bass filter as Blip_Buffer is applied. The output is linear.
    // - The number of samples generated per frame is whatever the native emulator generated
    //   for that frame, so both stay perfectly in sync.
    //
    // Output units : 1.0 is the full 16-bit range, same as Vt02Apu.
    // ------------------------------------------------------------------------------------
    public abstract class ManagedExpansionApu
    {
        public const int TriggerNone = -2;
        public const int TriggerHold = -1;

        protected const int ClockRateNTSC = 1789773; // Must match "Simple_Apu.cpp".
        protected const int ClockRatePAL  = 1662607;

        // Full-scale level used for the chips whose loudness relative to the 2A03 isn't
        // documented (it depends on the board) : the same swing as the DMC going from 0 to 127.
        public const double DmcFullScaleLevel = 0.548;

        protected struct Event
        {
            public int Time;
            public int Addr;
            public int Data;
            public object Obj;
        }

        private List<Event> events = new List<Event>(64);

        private BandLimitedKernel kernel;

        protected readonly bool pal;
        protected readonly int sampleRate;
        protected readonly double cpuClockRate;
        protected bool render = true; // False when seeking, the chip only maintains its state.

        private double samplesPerClock;
        private double frameStartPos;
        private float  volume = 1.0f;
        private readonly double bassLeak;
        private double hpOut;
        private double hpPrev;
        private float[] steps;
        private double accum;
        private double pendingLevel;

        private readonly SampleFifo fifo = new SampleFifo();

        protected ManagedExpansionApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz)
        {
            this.pal = pal;
            this.sampleRate = sampleRate;

            cpuClockRate = pal ? ClockRatePAL : ClockRateNTSC;
            samplesPerClock = sampleRate / cpuClockRate;

            var maxSamplesPerFrame = (int)Math.Ceiling(sampleRate / 45.0) + 16;
            steps = new float[maxSamplesPerFrame + BandLimitedKernel.Width * 2];

            bassLeak = BandLimitedKernel.GetBassLeak(sampleRate, bassFreq);
            SetTreble(trebleDb, trebleRolloffHz);
        }

        // ------------------------------------------------------------------------
        // To implement.
        // ------------------------------------------------------------------------

        public abstract int NumChannels { get; }
        public abstract bool IsRegister(int addr);

        // Resets the chip to its power-on state. The output level at that point is the
        // reference level (no click).
        protected abstract void ResetChip();

        // Runs the chip until "time" (CPU cycles from the start of the frame), calling
        // SetOutput as its output changes.
        protected abstract void RunUntil(int time);

        // Applies an event, the chip has already been run until "time".
        protected abstract void ApplyEvent(int time, int addr, int data, object obj);

        // Called after the frame has been run, all internal times must be moved back by
        // "frameCycles" so that the next frame starts at 0.
        protected abstract void EndFrameChip(int frameCycles);

        // Current output level of the chip, with muting applied.
        protected abstract double CurrentLevel { get; }

        public abstract void EnableChannel(int idx, bool enable);

        // Optional filter applied to the output, at the output sample rate.
        protected virtual double Filter(double x) => x;

        // Puts the filter in the state it would be in if "x" had been the input forever.
        protected virtual void SettleFilter(double x) { }

        // Called once per frame before generating the samples (to update filters, etc.)
        protected virtual void PrepareFilter() { }

        public virtual void ResetTriggers() { }
        public virtual int GetChannelTrigger(int idx) => TriggerNone;

        // ------------------------------------------------------------------------
        // Public interface used by NesApu.
        // ------------------------------------------------------------------------

        public void Reset()
        {
            events.Clear();
            ResetChip();

            Array.Clear(steps, 0, steps.Length);
            pendingLevel = CurrentLevel;
            accum = pendingLevel;
            frameStartPos = 0.0;
            SettleFilter(accum);
            hpPrev = accum;
            hpOut = 0.0;
            fifo.Clear();
        }

        // A chip that isn't emulated still takes the writes, so that the other ones get theirs at the same time as always.
        public bool Emulated { get; set; } = true;

        public void SetVolume(float vol)
        {
            volume = vol;
        }

        public virtual void WriteRegister(int time, int addr, int data)
        {
            events.Add(new Event() { Time = time, Addr = addr, Data = data });
        }

        public void PostEvent(int time, int addr, int data, object obj)
        {
            events.Add(new Event() { Time = time, Addr = addr, Data = data, Obj = obj });
        }

        public void EndFrame(int frameCycles, int numSamples, bool seeking)
        {
            if (!Emulated)
            {
                events.Clear();
                return;
            }

            render = !seeking;

            foreach (var e in events)
            {
                var time = Utils.Clamp(e.Time, 0, frameCycles);
                RunUntil(time);
                ApplyEvent(time, e.Addr, e.Data, e.Obj);
                SetOutput(time, CurrentLevel);
            }

            events.Clear();
            RunUntil(frameCycles);
            EndFrameChip(frameCycles);

            if (render)
            {
                GenerateSamples(numSamples);

                // Keep our timeline in sync with the native emulator (never drifts, same clock).
                frameStartPos += frameCycles * samplesPerClock - numSamples;
                if (frameStartPos < 0.0 || frameStartPos > 4.0)
                    frameStartPos = Utils.Clamp(frameStartPos, 0.0, 1.0);
            }
            else
            {
                // Nothing rendered, start from the current level so that the first rendered
                // frame doesn't click.
                Array.Clear(steps, 0, steps.Length);
                pendingLevel = CurrentLevel;
                accum = pendingLevel;
                SettleFilter(accum);
                hpPrev = accum;
                hpOut = 0.0;
                frameStartPos = 0.0;
            }
        }

        public unsafe void MixInto(short* output, int count, bool stereo) => fifo.MixInto(output, count, stereo);
        public void DiscardSamples(int count) => fifo.Discard(count);

        // ------------------------------------------------------------------------
        // For the chips.
        // ------------------------------------------------------------------------

        protected double CyclesToSamples(int time) => frameStartPos + time * samplesPerClock;

        // Sets the output level at "time" (CPU cycles from the start of the frame).
        protected void SetOutput(int time, double level)
        {
            if (level == pendingLevel)
                return;

            if (render)
                kernel.AddStep(steps, CyclesToSamples(time), (float)(level - pendingLevel));

            pendingLevel = level;
        }

        // Changes the level without a step in the output (the bass filter absorbs it).
        // Used when muting / unmuting a channel in-between frames, like the native emulator.
        protected void ChangeLevelSilently()
        {
            var level = CurrentLevel;
            var delta = level - pendingLevel;

            if (delta == 0.0)
                return;

            pendingLevel = level;
            accum += delta;
            SettleFilter(accum);
            hpPrev = accum;
        }

        private void GenerateSamples(int numSamples)
        {
            numSamples = Math.Min(numSamples, steps.Length - kernel.NumTaps - 1);

            fifo.Reserve(numSamples);

            PrepareFilter();

            var gain = volume * 65535.0;
            var a = accum;

            for (int i = 0; i < numSamples; i++)
            {
                a += steps[i];

                var level = Filter(a);

                // Same as Blip_Reader with bass, a leaky integrator of the deltas.
                hpOut += (level - hpPrev) - hpOut * bassLeak;
                hpPrev = level;

                fifo.Add(hpOut * gain);
            }

            accum = a;
            kernel.NextFrame(steps, numSamples);
        }

        public void SetTreble(float trebleDb, int rolloffFreq)
        {
            kernel = BandLimitedKernel.Get(sampleRate, trebleDb, rolloffFreq);
        }
    }

    // A simple biquad, used for the analog filters some chips have.
    public struct Biquad
    {
        private double b0, b1, b2, a1, a2;
        private double z1, z2;

        public static Biquad LowPass(double sampleRate, double cutoff, double q)
        {
            cutoff = Math.Min(cutoff, sampleRate * 0.49);
            var w0 = 2.0 * Math.PI * cutoff / sampleRate;
            var cosw = Math.Cos(w0);
            var alpha = Math.Sin(w0) / (2.0 * q);
            var a0 = 1.0 + alpha;

            var f = new Biquad();
            f.b0 = (1.0 - cosw) * 0.5 / a0;
            f.b1 = (1.0 - cosw) / a0;
            f.b2 = (1.0 - cosw) * 0.5 / a0;
            f.a1 = -2.0 * cosw / a0;
            f.a2 = (1.0 - alpha) / a0;
            return f;
        }

        // A low-pass with a notch : two poles at "poleHz" and two zeros at "zeroHz". Each frequency is
        // corrected on its own, so that both stay in their place when the sample rate is low.
        public static Biquad LowPassNotch(double sampleRate, double poleHz, double q, double zeroHz)
        {
            var p = 1.0 / Math.Tan(Math.PI * Math.Min(poleHz / sampleRate, 0.45));
            var z = 1.0 / Math.Tan(Math.PI * Math.Min(zeroHz / sampleRate, 0.49));
            var a0 = 1.0 + p / q + p * p;

            var f = new Biquad();
            f.b0 = (1.0 + z * z) / a0;
            f.b1 = 2.0 * (1.0 - z * z) / a0;
            f.b2 = f.b0;
            f.a1 = 2.0 * (1.0 - p * p) / a0;
            f.a2 = (1.0 - p / q + p * p) / a0;
            return f;
        }

        public void SetCoefsFrom(Biquad other)
        {
            b0 = other.b0; b1 = other.b1; b2 = other.b2;
            a1 = other.a1; a2 = other.a2;
        }

        // Sets the internal state as if "x" had been the input forever.
        public void Settle(double x)
        {
            var y = x * (b0 + b1 + b2) / (1.0 + a1 + a2);
            z2 = b2 * x - a2 * y;
            z1 = b1 * x - a1 * y + z2;
        }

        public double Process(double x)
        {
            var y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return y;
        }
    }
}
