using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : the sound of the DRIPGAME mapper (NES 2.0 mapper 284), that Quietust designed for the NES
    // version of the game Drip. 2 channels of 8-bit PCM, each one with its own speed and volume.
    //
    // Everything here comes from the document of its designer (qmtpro.com/~nes/drip/dripmap.txt, 2006) :
    //
    // - $8001 / $8005 : each sample goes to a buffer of 256 bytes. The chip plays them by itself, minus $80, and goes silent when
    //   there are no more.
    // - $8002, $8003 / $8006, $8007 : CPU cycles per sample, 12 bits. A change waits for the end of the current sample.
    // - High nibble of $8003 / $8007 : volume. It isn't a multiplication : of every 16 cycles, the sample is there for volume + 1, then
    //   there is a 0. This is at 112 kHz, so what can be heard is the average. The volume 0 isn't silent, it's 1/16.
    // - $8000 / $8004 : empties the buffer.
    //
    // The CPU has to keep the buffers full. A program that does it once per frame can't play more than 256 samples per frame, that's
    // 15.3 kHz. The mapper has an IRQ timer to do it more often, that's the other option of the project.
    //
    // Not known : how loud it is next to the 2A03, and no recording of a real one was found. Here each channel is as loud as the 2A03
    // DMC, like the other chips without a known volume.
    // ------------------------------------------------------------------------------------
    public class DripGameApu : ManagedExpansionApu
    {
        public const int NumVoices      = 2;
        public const int BufferSize     = 256;
        public const int MaxPeriod      = 0xfff;
        public const int MaxVolume      = 15;
        public const int NumRates       = 2;
        public const int RateOncePerFrame = 0;
        public const int RateAnyPeriod  = 1;
        public const int DefaultRate    = RateOncePerFrame;
        public const int NumStateValues = 6; // Per voice : playing, period, volume, sample, bytes in the buffer, rate (Hz).

        private const double OutputScale = DmcFullScaleLevel / 256.0;

        private const int EventStart  = 0x100000; // + voice.
        private const int EventStop   = 0x100010;
        private const int EventVolume = 0x100020;

        private class Voice
        {
            public byte[] Data; // null if silent.
            public int    Position;
            public int    Period;
            public int    Volume = MaxVolume;
            public int    Sample; // -128 to 127.
            public bool   Loop;
            public bool   Enabled = true;
            public double NextSample;

            public double Output => Enabled ? Sample * (Volume + 1) / 16.0 : 0.0;
        }

        private class StartInfo
        {
            public byte[] Data;
            public int    Period;
            public bool   Loop;
        }

        private readonly Voice[] voices = { new Voice(), new Voice() };

        public DripGameApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            Reset();
        }

        public override int NumChannels => NumVoices;
        public override bool IsRegister(int addr) => false; // They are in the ROM area, FamiStudio plays its own samples.

        // Cycles per sample : the same periods as the DPCM, but the buffer can be the limit.
        public static int GetPeriod(int pitch, bool pal, int rateIdx)
        {
            var clock  = pal ? ClockRatePAL : ClockRateNTSC;
            var period = (int)Math.Round(clock / DPCMSampleRate.Frequencies[pal ? 1 : 0, pitch]);

            return rateIdx == RateOncePerFrame ? Math.Max(period, GetShortestPeriod(pal)) : period;
        }

        // 256 samples have to last for a whole frame.
        public static int GetShortestPeriod(bool pal) => (int)Math.Ceiling((pal ? 33247.5 : 29780.5) / BufferSize);

        public static double GetSampleRate(int period, bool pal) => (pal ? ClockRatePAL : ClockRateNTSC) / (double)period;

        // Register viewer.
        public void GetState(int[] state)
        {
            for (int i = 0; i < NumVoices; i++)
            {
                var v = voices[i];
                var o = i * NumStateValues;

                state[o + 0] = v.Data != null ? 1 : 0;
                state[o + 1] = v.Period;
                state[o + 2] = v.Volume;
                state[o + 3] = v.Sample;
                state[o + 4] = v.Data == null ? 0 : v.Loop ? BufferSize : Math.Min(v.Data.Length - v.Position, BufferSize);
                state[o + 5] = v.Period > 0 ? (int)Math.Round(GetSampleRate(v.Period, pal)) : 0;
            }
        }

        public void Start(int time, int voiceIdx, byte[] samples, int period, bool loop)
        {
            PostEvent(time, EventStart + voiceIdx, 0, new StartInfo() { Data = samples, Period = Utils.Clamp(period, 1, MaxPeriod), Loop = loop });
        }

        public void Stop(int time, int voiceIdx)
        {
            PostEvent(time, EventStop + voiceIdx, 0, null);
        }

        public void SetVoiceVolume(int time, int voiceIdx, int volume)
        {
            PostEvent(time, EventVolume + voiceIdx, volume, null);
        }

        protected override void ResetChip()
        {
            foreach (var v in voices)
            {
                v.Data = null;
                v.Sample = 0;
                v.Period = 0;
                v.Volume = MaxVolume;
            }
        }

        protected override void ApplyEvent(int time, int addr, int eventData, object obj)
        {
            var v = voices[addr & 0xf];

            if ((addr & ~0xf) == EventVolume)
            {
                v.Volume = Utils.Clamp(eventData, 0, MaxVolume);
                return;
            }

            v.Data = null;
            v.Sample = 0;

            if (obj is StartInfo info && info.Data != null && info.Data.Length > 0)
            {
                v.Data = info.Data;
                v.Period = info.Period;
                v.Loop = info.Loop;
                v.Position = 0;
                v.NextSample = time;
                PlaySample(v);
            }
        }

        private void PlaySample(Voice v)
        {
            if (v.Position >= v.Data.Length)
            {
                if (!v.Loop)
                {
                    v.Data = null;
                    v.Sample = 0;
                    return;
                }

                v.Position = 0;
            }

            v.Sample = v.Data[v.Position++] - 0x80;
            v.NextSample += v.Period;
        }

        protected override void RunUntil(int time)
        {
            while (true)
            {
                Voice next = null;

                foreach (var v in voices)
                {
                    if (v.Data != null && v.NextSample <= time && (next == null || v.NextSample < next.NextSample))
                        next = v;
                }

                if (next == null)
                    break;

                var now = (int)next.NextSample;
                PlaySample(next);
                SetOutput(now, CurrentLevel);
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            foreach (var v in voices)
                v.NextSample -= frameCycles;
        }

        protected override double CurrentLevel => (voices[0].Output + voices[1].Output) * OutputScale;

        public override void EnableChannel(int idx, bool enable)
        {
            if (voices[idx].Enabled != enable)
            {
                voices[idx].Enabled = enable;
                ChangeLevelSilently();
            }
        }
    }
}
