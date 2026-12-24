using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : base of the chips with a single channel, that plays one sample or phrase at a time.
    //
    // FamiStudio plays its own samples, so these chips don't need the registers of the games. They only get told to start
    // or stop. The voices that they have in their ROMs aren't here.
    // ------------------------------------------------------------------------------------
    public abstract class SingleVoiceApu : ManagedExpansionApu
    {
        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;
        private const int LoopBit    = 1 << 30;

        private bool enabled = true;
        protected bool   loop;
        protected double nextTick; // When the chip has something to do, in CPU cycles from the start of the frame.

        protected SingleVoiceApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false;

        // Output level, without the muting.
        protected abstract double Level { get; }

        // "param" depends on the chip, usually it's the speed. The last sample was already stopped.
        protected abstract void StartSample(int time, object sample, int param);
        protected abstract void StopSample();

        public void Start(int time, object sample, int param, bool loop)
        {
            PostEvent(time, EventStart, param | (loop ? LoopBit : 0), sample);
        }

        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            StopSample();

            if (addr == EventStart && obj != null)
            {
                loop = (data & LoopBit) != 0;
                StartSample(time, obj, data & ~LoopBit);
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextTick -= frameCycles;
        }

        protected sealed override double CurrentLevel => enabled ? Level : 0.0;

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }
    }

    public interface ISpeechSynth
    {
        bool Done { get; }
        void Restart();
    }

    // Base of the chips that make a voice from scratch.
    public abstract class SpeechApu<T> : SingleVoiceApu where T : class, ISpeechSynth
    {
        protected T      synth; // null when idle.
        protected double output;
        protected double cyclesPerTick;

        protected SpeechApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz, double tickRateHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            cyclesPerTick = cpuClockRate / tickRateHz;
            Reset();
        }

        protected virtual double IdleOutput => 0.0;

        protected abstract T CreateSynth(object phrase); // null if there is nothing to say.
        protected abstract double ClockSynth();

        protected override void ResetChip() => StopSample();

        protected override void StopSample()
        {
            synth = null;
            output = IdleOutput;
        }

        protected override void StartSample(int time, object phrase, int param)
        {
            synth = CreateSynth(phrase);
            nextTick = time;
        }

        protected void Tick()
        {
            if (synth != null && synth.Done)
            {
                if (loop)
                    synth.Restart();
                else
                    synth = null;
            }

            output = synth != null ? ClockSynth() : IdleOutput;
        }

        protected override void RunUntil(int time)
        {
            while (synth != null && nextTick <= time)
            {
                Tick();
                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerTick;
            }
        }
    }
}
