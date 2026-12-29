using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamicloneStudio : the sound of the MXM-1, the mapper that Something Nerdy Studios is making for its NES game Former Dawn.
    //
    // The chip hasn't been released and it can still change. This follows the version of the emulator that its authors gave with the
    // demo of the game (MesenMXM, demo v3.2), as documented by the people who studied it. It's what the game sounds like there.
    // Nobody has published a recording of a real board next to the 2A03, so that part is not checked with hardware.
    //
    // - 8 voices of signed 8-bit PCM, at 44100 Hz. Each one has a step of 16 bits, a volume of 6 bits and an instrument (start, end and
    //   length of the loop). The first 4 voices move 4 times per output sample, so they can go 4 times faster. A sample can't just
    //   end : it has to finish in a loop, of silence if needed.
    // - Interpolation with the last 7 samples and a filter that the game uploads, 1 KB that is half of a symmetric curve. The game has
    //   its own, here it's the one that its authors describe : a sinc of 7 lobes with a Hann window. Of all of its positions, the
    //   emulator only uses the ones of whole and half samples.
    // - 2 echoes in 8-bit memory. What comes back is noisy when the sound is quiet, because there are few bits left.
    // - The mix has 10 bits. It doesn't clip : if it's too loud, it goes around to the other side.
    // ------------------------------------------------------------------------------------
    public class Mxm1Chip
    {
        public const int NumVoices  = 8;
        public const int NumFast    = 4; // The first voices.
        public const int OutputRate = 44100;
        public const int KernelSize = 0x400;
        public const int LobeSize   = 0x100; // Positions of the filter per sample.
        public const int MaxVolume  = 63;

        private const int NumTaps    = 7;
        private const int NumEchoes  = 2;
        private const int EchoMemory = 0x10000;

        public class Voice
        {
            public byte[] Memory; // Signed samples. Past the end it's all silence.
            public int    Start;
            public int    End;
            public int    LoopLength;
            public int    Position;
            public int    Phase;
            public int    Step;
            public int    Volume;
            public bool   Interpolate = true;
            public bool   Muted;
            public readonly int[] Last = new int[NumTaps]; // Newest first.

            public void Advance()
            {
                Phase += Step;

                if (Phase <= 0xffff)
                    return;

                Phase &= 0xffff;
                if (++Position == End)
                    Position -= LoopLength;

                var addr   = Start + Position;
                var sample = Memory != null && addr < Memory.Length ? (sbyte)Memory[addr] : 0;

                if (Interpolate)
                {
                    for (int i = NumTaps - 1; i > 0; i--)
                        Last[i] = Last[i - 1];
                    Last[0] = sample;
                }
                else
                {
                    Array.Fill(Last, sample);
                }
            }

            // On a whole sample the middle of the filter is on the 4th one. Halfway, it's between the 3rd and the 4th.
            public int GetLevel(sbyte[] kernel)
            {
                var half = Phase >= 0x8000;
                var sum = 0;

                for (int i = 0; i < NumTaps; i++)
                {
                    var distance = half ? Math.Abs(2 * i - 5) * (LobeSize / 2) : Math.Abs(i - 3) * LobeSize;
                    sum += Last[i] * kernel[distance];
                }

                return sum * Volume;
            }
        }

        public class Echo
        {
            public readonly byte[] Memory = new byte[EchoMemory];
            public int  Base;
            public int  Length;
            public int  Level;
            public int  Feedback;
            public int  Position;
            public int  Voices;   // One bit for each voice that goes into it.
            public bool Enabled;
            public bool Filling;  // Until the first time around, what was in the memory isn't played.
        }

        public readonly Voice[] Voices = new Voice[NumVoices];
        public readonly Echo[]  Echoes = new Echo[NumEchoes];
        public readonly sbyte[] Kernel = new sbyte[KernelSize];

        public bool Enabled;
        public int  MasterVolume;
        public int  MasterGain;
        public int  Output { get; private set; } // 10 bits and a sign, times 8.

        public Mxm1Chip()
        {
            for (int i = 0; i < NumVoices; i++)
                Voices[i] = new Voice();
            for (int i = 0; i < NumEchoes; i++)
                Echoes[i] = new Echo();
        }

        public void Write(int addr, int data)
        {
            if (addr >= 0x4200 && addr < 0x4200 + NumVoices * 0x10)
            {
                var v = Voices[(addr >> 4) & 7];

                switch (addr & 0xf)
                {
                    case 0: v.Step = (v.Step & 0xff00) | data; break;
                    case 1: v.Step = (v.Step & 0x00ff) | (data << 8); break;
                    case 2:
                        v.Volume = data & 0x3f;
                        v.Interpolate = (data & 0x40) == 0;
                        if ((data & 0x80) != 0)
                            v.Position = 0;
                        break;
                }
            }
            else if (addr == 0x42f0 || addr == 0x42f1)
            {
                var shift = (addr & 1) * 4;
                Echoes[0].Voices = (Echoes[0].Voices & ~(0xf << shift)) | ((data & 0xf) << shift);
                Echoes[1].Voices = (Echoes[1].Voices & ~(0xf << shift)) | ((data >> 4) << shift);
            }
            else if (addr >= 0x42f2 && addr <= 0x42f9)
            {
                var e = Echoes[(addr - 0x42f2) >> 2];

                switch ((addr - 0x42f2) & 3)
                {
                    case 0: e.Base   = data << 8; e.Filling = true; break;
                    case 1: e.Length = data << 8; e.Filling = true; break;
                    case 2: e.Level    = data & 0x3f; break;
                    case 3: e.Feedback = data & 0x3f; break;
                }
            }
            else if (addr == 0x42fe)
            {
                MasterVolume = data & 0x3f;
                MasterGain = data >> 6;
            }
            else if (addr == 0x42ff)
            {
                Enabled = (data & 0x80) != 0;
                Echoes[0].Enabled = (data & 1) != 0;
                Echoes[1].Enabled = (data & 2) != 0;
            }
        }

        // The next output sample, at 44100 Hz.
        public void Step()
        {
            if (!Enabled)
            {
                Output = 0;
                return;
            }

            var total = 0;
            var send0 = 0;
            var send1 = 0;

            for (int i = 0; i < NumVoices; i++)
            {
                var v = Voices[i];
                var count = i < NumFast ? 4 : 1;

                for (int j = 0; j < count; j++)
                    v.Advance();

                if (v.Volume == 0 || v.Muted)
                    continue;

                var level = v.GetLevel(Kernel);
                total += level;
                if (((Echoes[0].Voices >> i) & 1) != 0) send0 += level;
                if (((Echoes[1].Voices >> i) & 1) != 0) send1 += level;
            }

            total += StepEcho(Echoes[0], send0);
            total += StepEcho(Echoes[1], send1);

            var mix = (short)((MasterVolume * total) >> 16) >> (4 - MasterGain);
            Output = (short)(mix << 6) >> 3;
        }

        private static int StepEcho(Echo e, int send)
        {
            var addr = (e.Base + e.Position) & (EchoMemory - 1);
            var held = (sbyte)e.Memory[addr];
            var output = 0;

            if (!e.Enabled)
                send = 0;

            if (!e.Filling)
            {
                output = e.Level * held * 0x400;
                send += (e.Feedback * held + 0x20) * 0x400;
            }

            e.Memory[addr] = (byte)(send >> 16);

            if ((short)e.Length <= (short)++e.Position)
            {
                e.Position = 0;
                e.Filling = false;
            }

            return output;
        }
    }

    public class Mxm1Apu : ManagedExpansionApu
    {
        public const int NumStateValues = 7; // Per voice : playing, step, volume, sample, position, length, rate (Hz).

        // The delay of the echo, in pages of 256 samples. The one of the demo is $20.
        public static readonly int[] EchoTimes = { 0x08, 0x10, 0x20, 0x40 };
        public const int DefaultEchoTime = 2;

        // How much comes back, and how much of that goes in again. Out of 64.
        private static readonly (int Level, int Feedback)[] EchoAmounts = { (0, 0), (16, 12), (28, 26), (44, 42) };
        public static int NumEchoAmounts => EchoAmounts.Length;
        public const int DefaultEchoAmount = 0;

        private const int Master = 0x70; // What the demo uses. One voice at full volume is 93 of 511.

        // In MesenMXM, the DMC going from 0 to 127 moves the output by 2806.7.
        private const double OutputScale = DmcFullScaleLevel / 2806.7;

        private const int EventStart    = 0x100000; // + voice.
        private const int EventStop     = 0x100010;
        private const int EventVolume   = 0x100020;

        private const int SilenceLength = 16;

        private class StartInfo
        {
            public byte[] Data;
            public int    Step;
            public bool   Loop;
        }

        private readonly Mxm1Chip chip = new Mxm1Chip();
        private readonly bool[] playing = new bool[Mxm1Chip.NumVoices];
        private int clock; // Counts output samples x the clock of the CPU.
        private int now;   // CPU cycles from the start of the frame.
        private int echoAmount = DefaultEchoAmount;
        private int echoTime   = DefaultEchoTime;

        public Mxm1Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            CreateKernel(chip.Kernel);
            Reset();
        }

        public override int NumChannels => Mxm1Chip.NumVoices;
        public override bool IsRegister(int addr) => false; // FamiStudio plays its own samples.

        public static void CreateKernel(sbyte[] kernel)
        {
            for (int i = 0; i < kernel.Length; i++)
            {
                var x = Math.PI * i / Mxm1Chip.LobeSize;
                var window = 0.5 + 0.5 * Math.Cos(Math.PI * i / kernel.Length);
                kernel[i] = (sbyte)Math.Round(127.0 * window * (i == 0 ? 1.0 : Math.Sin(x) / x));
            }
        }

        // The first 4 voices are 4 times faster with the same step.
        public static int GetStep(double rate, int voiceIdx)
        {
            return Utils.Clamp((int)Math.Round(rate * 0x10000 / (Mxm1Chip.OutputRate * (voiceIdx < Mxm1Chip.NumFast ? 4 : 1))), 1, 0xffff);
        }

        public static double GetSampleRate(int step, int voiceIdx)
        {
            return step * (double)Mxm1Chip.OutputRate * (voiceIdx < Mxm1Chip.NumFast ? 4 : 1) / 0x10000;
        }

        public static double GetEchoMilliseconds(int idx) => EchoTimes[idx] * 256 * 1000.0 / Mxm1Chip.OutputRate;

        public void SetEcho(int amount, int time)
        {
            echoAmount = amount;
            echoTime = time;
            WriteEcho();
        }

        private void WriteEcho()
        {
            var on = EchoAmounts[echoAmount].Level > 0;

            chip.Write(0x42f0, 0x0f);
            chip.Write(0x42f1, 0x0f);
            chip.Write(0x42f2, 0);
            chip.Write(0x42f3, EchoTimes[echoTime]);
            chip.Write(0x42f4, EchoAmounts[echoAmount].Level);
            chip.Write(0x42f5, EchoAmounts[echoAmount].Feedback);
            chip.Write(0x42ff, on ? 0x81 : 0x80);
        }

        // Register viewer.
        public void GetState(int[] state)
        {
            for (int i = 0; i < Mxm1Chip.NumVoices; i++)
            {
                var v = chip.Voices[i];
                var o = i * NumStateValues;

                state[o + 0] = playing[i] ? 1 : 0;
                state[o + 1] = v.Step;
                state[o + 2] = v.Volume;
                state[o + 3] = playing[i] ? v.Last[3] : 0;
                state[o + 4] = playing[i] ? v.Position : 0;
                state[o + 5] = playing[i] ? v.End : 0;
                state[o + 6] = playing[i] ? (int)Math.Round(GetSampleRate(v.Step, i)) : 0;
            }
        }

        public void Start(int time, int voiceIdx, byte[] samples, int step, bool loop)
        {
            PostEvent(time, EventStart + voiceIdx, 0, new StartInfo() { Data = samples, Step = step, Loop = loop });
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
            for (int i = 0; i < Mxm1Chip.NumVoices; i++)
            {
                var v = chip.Voices[i];
                v.Memory = null;
                v.Step = v.Phase = v.Position = v.Volume = 0;
                v.End = v.LoopLength = SilenceLength;
                Array.Clear(v.Last);
                playing[i] = false;
            }

            foreach (var e in chip.Echoes)
            {
                Array.Clear(e.Memory);
                e.Position = 0;
            }

            chip.Write(0x42fe, Master);
            WriteEcho();
            chip.Step();
            clock = 0;
            now = 0;
        }

        protected override void ApplyEvent(int time, int addr, int eventData, object obj)
        {
            var idx  = addr & 0xf;
            var v    = chip.Voices[idx];
            var regs = 0x4200 + idx * 0x10;

            switch (addr & ~0xf)
            {
                case EventVolume:
                    chip.Write(regs + 2, Utils.Clamp(eventData, 0, Mxm1Chip.MaxVolume));
                    break;
                case EventStop:
                    chip.Write(regs + 2, 0);
                    playing[idx] = false;
                    break;
                case EventStart:
                    // Same as uploading the instrument and selecting it in $42x3.
                    var info = (StartInfo)obj;
                    v.Memory = info.Data;
                    v.Start = 0;
                    v.End = info.Data.Length + (info.Loop ? 0 : SilenceLength);
                    v.LoopLength = info.Loop ? info.Data.Length : SilenceLength;
                    chip.Write(regs + 0, info.Step & 0xff);
                    chip.Write(regs + 1, info.Step >> 8);
                    chip.Write(regs + 2, 0x80 | v.Volume);
                    playing[idx] = info.Data.Length > 0;
                    break;
            }
        }

        protected override void RunUntil(int time)
        {
            var cpuRate = pal ? ClockRatePAL : ClockRateNTSC;

            while (true)
            {
                // The next output sample is when the count goes past the clock of the CPU.
                var cycles = (cpuRate - clock) / Mxm1Chip.OutputRate + 1;
                if (now + cycles > time)
                    break;

                now += cycles;
                clock += cycles * Mxm1Chip.OutputRate - cpuRate;
                chip.Step();
                SetOutput(now, CurrentLevel);
            }

            clock += (time - now) * Mxm1Chip.OutputRate;
            now = time;

            for (int i = 0; i < Mxm1Chip.NumVoices; i++)
            {
                if (playing[i] && chip.Voices[i].LoopLength == SilenceLength && chip.Voices[i].Position >= chip.Voices[i].Memory.Length + SilenceLength / 2)
                    playing[i] = false; // Only for the register viewer.
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            now -= frameCycles;
        }

        protected override double CurrentLevel => chip.Output * OutputScale;

        public override void EnableChannel(int idx, bool enable)
        {
            chip.Voices[idx].Muted = !enable;
        }
    }
}
