using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamicloneStudio : the sound of the UMC UM6561, an NES on a chip found in lots of famiclones.
    //
    // It has the 5 channels of the 2A03 at the same addresses, and plays the same songs. What changes :
    //
    //  - The channels are simply added. One volume step of a square, of the noise or of the triangle
    //    are the same size, and nothing gets quieter when something else is loud. On a 2A03, the
    //    squares and the noise are 3 to 5 dB lower next to the triangle.
    //  - The triangle goes back to its start (level 0, going up) when it stops. A 2A03 stays at the
    //    level it was in. This is the click at the end of the bass notes of these consoles.
    //  - The bits of the DPCM samples are played in the opposite order, see NesApu.ReadDmcByte.
    //
    // The first two were measured in a recording of a real console (agatcomp.ru, "6561ai.wav") : steps of
    // 0.0143 (triangle), 0.0142 (noise) and 0.0135 to 0.0145 (squares). When the triangle stops, the output
    // jumps by 1 to 14 steps and always lands at the bottom of the wave. In a recording of a normal 6527
    // playing the same tune, it doesn't move. New notes start from the bottom and go up.
    // The third one was reported by a listener of the NESdev forum, who also describes the other two.
    //
    // Not known : the level of the DPCM channel. It has the one it has on a 2A03 next to a quiet triangle.
    //
    // The oscillators work like the ones of NesSndEmu ("Nes_Oscs.cpp"). NesSndEmu keeps running at the same
    // time, without volume : it reads the DPCM samples, that are then played here, and fills the register viewer.
    // ------------------------------------------------------------------------------------

    public class Um6561Apu : ManagedExpansionApu
    {
        public const int ChannelSquare1  = 0;
        public const int ChannelSquare2  = 1;
        public const int ChannelTriangle = 2;
        public const int ChannelNoise    = 3;
        public const int ChannelDpcm     = 4;

        // The loudness of a console depends on its amplifier : a square on its own is as loud as on a 2A03.
        public const double StepLevel = 95.52 / (8128.0 / 15.0 + 100.0) / 15.0;
        public const double DmcStep   = 1.0 / 2.75; // Next to a step of the triangle, see "Simple_Apu.cpp".

        private readonly Vt02Apu.Square square1 = new Vt02Apu.Square();
        private readonly Vt02Apu.Square square2 = new Vt02Apu.Square();
        private readonly Triangle       triangle = new Triangle();
        private readonly Vt02Apu.Noise  noise = new Vt02Apu.Noise();
        private readonly Dmc            dmc = new Dmc();

        private readonly bool[] enabled = { true, true, true, true, true };
        private readonly int framePeriod;
        private readonly int triggerMid;
        private int oscEnables;
        private int lastTime;
        private int frameDelay;
        private int frame;
        private int frameMode;

        // What NesSndEmu read for its DPCM channel, that runs just ahead of ours.
        private readonly Queue<byte> dmcBytes = new Queue<byte>();

        // Last value of each register while seeking, like NesSndEmu does.
        private readonly int[] shadowRegs = new int[0x18];

        private class Triangle : Vt02Apu.Osc
        {
            public int Phase; // 0 to 31
            public int LinearCounter;

            public int Level => Phase < 16 ? Phase : 31 - Phase;

            public void ClockLinearCounter()
            {
                if (RegWritten[3])
                    LinearCounter = Regs[0] & 0x7f;
                else if (LinearCounter != 0)
                    LinearCounter--;

                if ((Regs[0] & 0x80) == 0)
                    RegWritten[3] = false;
            }

            public override void Reset()
            {
                LinearCounter = 0;
                Phase = 0;
                base.Reset();
            }
        }

        private class Dmc : Vt02Apu.Osc
        {
            public int  Dac;
            public int  Rate;
            public int  Bits;
            public int  BitsRemain;
            public int  Buffer;
            public bool BufferFull;
            public bool Silence;

            public override void Reset()
            {
                Dac = 0;
                Rate = 0x1ac;
                Bits = 0;
                BitsRemain = 1;
                Buffer = 0;
                BufferFull = false;
                Silence = true;
                base.Reset();
            }
        }

        public Um6561Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            framePeriod = pal ? 8314 : 7458;
            triggerMid = sampleRate / (pal ? 50 : 60) / 2;
            Reset();
        }

        public override int NumChannels => 5;
        public override bool IsRegister(int addr) => addr >= 0x4000 && addr <= 0x4013 || addr == 0x4015 || addr == 0x4017;

        // Bytes of DPCM read by NesSndEmu that have not been played yet.
        public int PendingDmcBytes => dmcBytes.Count;
        public int MissingDmcBytes { get; private set; }

        public void AddDmcByte(int value)
        {
            dmcBytes.Enqueue((byte)value);
        }

        protected override void ResetChip()
        {
            square1.Reset();
            square2.Reset();
            triangle.Reset();
            noise.Reset();
            dmc.Reset();
            dmcBytes.Clear();
            MissingDmcBytes = 0;

            // Same as Nes_Apu::reset.
            lastTime = 0;
            oscEnables = 0;
            frameDelay = 1;
            Write(0x4017, 0x00);
            Write(0x4015, 0x00);
            for (int addr = 0x4000; addr <= 0x4013; addr++)
                Write(addr, (addr & 3) != 0 ? 0x00 : 0x10);

            ResetTriggers();
            Array.Fill(shadowRegs, -1);
        }

        // ------------------------------------------------------------------------
        // Seeking : only the last value of each register is kept.
        // ------------------------------------------------------------------------

        public void StartSeeking()
        {
            Array.Fill(shadowRegs, -1);
        }

        public void WriteShadowRegister(int addr, int data)
        {
            shadowRegs[addr - 0x4000] = data;
        }

        public void StopSeeking(int time)
        {
            for (int i = 0; i < shadowRegs.Length; i++)
            {
                if (shadowRegs[i] >= 0)
                    WriteRegister(time += 4, 0x4000 + i, shadowRegs[i]);
            }
        }

        // ------------------------------------------------------------------------
        // Output.
        // ------------------------------------------------------------------------

        protected override double CurrentLevel
        {
            get
            {
                var steps = 0.0;
                if (enabled[ChannelSquare1])  steps += square1.LastAmp;
                if (enabled[ChannelSquare2])  steps += square2.LastAmp;
                if (enabled[ChannelTriangle]) steps += triangle.LastAmp;
                if (enabled[ChannelNoise])    steps += noise.LastAmp;
                if (enabled[ChannelDpcm])     steps += dmc.LastAmp * DmcStep;
                return steps * StepLevel;
            }
        }

        private void SetAmp(Vt02Apu.Osc osc, int time, int amp)
        {
            if (osc.LastAmp != amp)
            {
                osc.LastAmp = amp;
                SetOutput(time, CurrentLevel);
            }
        }

        public override void EnableChannel(int idx, bool enable)
        {
            enabled[idx] = enable;
            ChangeLevelSilently();
        }

        public override void ResetTriggers()
        {
            triangle.Trigger = TriggerHold;
        }

        // The squares have the same phase as in NesSndEmu, that already takes care of them.
        public override int GetChannelTrigger(int idx)
        {
            return idx == ChannelTriangle && enabled[idx] ? triangle.Trigger : TriggerNone;
        }

        private void UpdateTrigger(Vt02Apu.Osc osc, int time)
        {
            var newTrigger = (int)CyclesToSamples(time);

            // Keep the one that is closest to the center of the frame (same as NesSndEmu).
            if (osc.Trigger < 0 || Math.Abs(triggerMid - newTrigger) < Math.Abs(triggerMid - osc.Trigger))
                osc.Trigger = newTrigger;
        }

        // ------------------------------------------------------------------------
        // Registers.
        // ------------------------------------------------------------------------

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            Write(addr, data);
        }

        private void Write(int addr, int data)
        {
            if (addr <= 0x4013)
            {
                var idx = (addr - 0x4000) >> 2;
                var reg = addr & 3;
                var osc = GetOsc(idx);

                osc.Regs[reg] = (byte)data;
                osc.RegWritten[reg] = true;

                if (idx == ChannelDpcm)
                {
                    if (reg == 0)
                        dmc.Rate = NesApu.DmcPeriods[pal ? 1 : 0, data & 15];
                    else if (reg == 1)
                        dmc.Dac = data & 0x7f;
                }
                else if (reg == 3)
                {
                    if (((oscEnables >> idx) & 1) != 0)
                        osc.LengthCounter = Vt02Apu.LengthTable[(data >> 3) & 0x1f];

                    if (idx < 2)
                        ((Vt02Apu.Square)osc).Phase = 7;
                }
            }
            else if (addr == 0x4015)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (((data >> i) & 1) == 0)
                        GetOsc(i).LengthCounter = 0;
                }

                var start = (data & 0x10) != 0 && (oscEnables & 0x10) == 0;
                oscEnables = data;

                if (start)
                {
                    dmc.LengthCounter = dmc.Regs[3] * 0x10 + 1;
                    FillDmcBuffer();
                }
            }
            else if (addr == 0x4017)
            {
                frameMode = data;
                frameDelay &= 1;
                frame = 0;

                if ((data & 0x80) == 0)
                {
                    frame = 1;
                    frameDelay += framePeriod;
                }
            }
        }

        private Vt02Apu.Osc GetOsc(int idx)
        {
            switch (idx)
            {
                case ChannelSquare1:  return square1;
                case ChannelSquare2:  return square2;
                case ChannelTriangle: return triangle;
                case ChannelNoise:    return noise;
                default:              return dmc;
            }
        }

        // ------------------------------------------------------------------------
        // Emulation.
        // ------------------------------------------------------------------------

        // Same as Nes_Apu::run_until.
        protected override void RunUntil(int endTime)
        {
            while (lastTime < endTime)
            {
                var time = Math.Min(lastTime + frameDelay, endTime);
                frameDelay -= time - lastTime;

                RunSquare(square1, lastTime, time);
                RunSquare(square2, lastTime, time);
                RunTriangle(lastTime, time);
                RunNoise(lastTime, time);
                RunDmc(lastTime, time);
                lastTime = time;

                if (time == endTime)
                    break;

                frameDelay = framePeriod;
                switch (frame++)
                {
                    case 0:
                    case 2:
                        square1.ClockLength(0x20);
                        square2.ClockLength(0x20);
                        noise.ClockLength(0x20);
                        triangle.ClockLength(0x80);
                        square1.ClockSweep(-1);
                        square2.ClockSweep(0);
                        break;
                    case 1:
                        if ((frameMode & 0x80) == 0)
                            frameDelay -= 2;
                        break;
                    case 3:
                        frame = 0;
                        if ((frameMode & 0x80) != 0)
                            frameDelay += framePeriod - 6;
                        break;
                }

                triangle.ClockLinearCounter();
                square1.ClockEnvelope();
                square2.ClockEnvelope();
                noise.ClockEnvelope();
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            lastTime -= frameCycles;
        }

        private void RunSquare(Vt02Apu.Square sq, int time, int endTime)
        {
            var period = sq.Period;
            var timerPeriod = (period + 1) * 2;
            var offset = (sq.Regs[1] & 0x08) != 0 ? 0 : period >> (sq.Regs[1] & 7);
            var vol = sq.Volume;

            if (vol == 0 || period < 8 || period + offset >= 0x800)
            {
                SetAmp(sq, time, 0);
                sq.Delay = sq.MaintainPhase(time + sq.Delay, endTime, timerPeriod) - endTime;
                return;
            }

            var dutySelect = (sq.Regs[0] >> 6) & 3;
            var duty = dutySelect == 3 ? 2 : 1 << dutySelect;
            var high = dutySelect == 3 ? 0 : vol;
            var low  = vol - high;

            SetAmp(sq, time, sq.Phase < duty ? high : low);

            for (time += sq.Delay; time < endTime; time += timerPeriod)
            {
                sq.Phase = (sq.Phase + 1) & 7;
                if (sq.Phase == 0 || sq.Phase == duty)
                    SetAmp(sq, time, sq.Phase < duty ? high : low);
            }

            sq.Delay = time - endTime;
        }

        private void RunTriangle(int time, int endTime)
        {
            var timerPeriod = triangle.Period + 1;

            if (triangle.LengthCounter == 0 || triangle.LinearCounter == 0)
            {
                triangle.Phase = 0;
                triangle.Delay = 0;
                triangle.Trigger = TriggerNone;
                SetAmp(triangle, time, 0);
                return;
            }

            // Too high to be heard, NesSndEmu stops there too.
            if (timerPeriod < 3)
            {
                triangle.Delay = 0;
                triangle.Trigger = TriggerNone;
                return;
            }

            for (time += triangle.Delay; time < endTime; time += timerPeriod)
            {
                triangle.Phase = (triangle.Phase + 1) & 31;
                if (triangle.Phase == 0)
                    UpdateTrigger(triangle, time);
                SetAmp(triangle, time, triangle.Level);
            }

            triangle.Delay = time - endTime;
        }

        private void RunNoise(int time, int endTime)
        {
            var vol = noise.Volume;
            var tap = (noise.Regs[2] & 0x80) != 0 ? 6 : 1;
            var period = Vt02Apu.NoisePeriods[pal ? 1 : 0, noise.Regs[2] & 15];

            SetAmp(noise, time, (noise.Shift & 1) != 0 ? 0 : vol);

            for (time += noise.Delay; time < endTime; time += period)
            {
                var feedback = (noise.Shift & 1) ^ ((noise.Shift >> tap) & 1);
                noise.Shift = (noise.Shift >> 1) | (feedback << 14);
                SetAmp(noise, time, (noise.Shift & 1) != 0 ? 0 : vol);
            }

            noise.Delay = time - endTime;
        }

        private void RunDmc(int time, int endTime)
        {
            SetAmp(dmc, time, dmc.Dac);

            for (time += dmc.Delay; time < endTime; time += dmc.Rate)
            {
                if (!dmc.Silence)
                {
                    var dac = dmc.Dac + ((dmc.Bits & 1) != 0 ? 2 : -2);
                    dmc.Bits >>= 1;

                    if (dac >= 0 && dac <= 0x7f)
                    {
                        dmc.Dac = dac;
                        SetAmp(dmc, time, dac);
                    }
                }

                if (--dmc.BitsRemain == 0)
                {
                    dmc.BitsRemain = 8;
                    dmc.Silence = !dmc.BufferFull;

                    if (dmc.BufferFull)
                    {
                        dmc.Bits = dmc.Buffer;
                        dmc.BufferFull = false;
                        FillDmcBuffer();
                    }
                }
            }

            dmc.Delay = time - endTime;
        }

        private void FillDmcBuffer()
        {
            if (dmc.BufferFull || dmc.LengthCounter == 0)
                return;

            if (dmcBytes.Count > 0)
            {
                dmc.Buffer = dmcBytes.Dequeue();
            }
            else
            {
                dmc.Buffer = 0x55; // Flat. Never happens, NesSndEmu always goes first.
                MissingDmcBytes++;
            }

            dmc.BufferFull = true;

            if (--dmc.LengthCounter == 0)
            {
                if ((dmc.Regs[0] & 0x40) != 0)
                    dmc.LengthCounter = dmc.Regs[3] * 0x10 + 1;
                else
                    oscEnables &= ~0x10;
            }
        }
    }
}
