using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : V.R. Technology VT02 "XOP2" emulation.
    //
    // The VT02 (an NES-on-a-chip by V.R. Technology) contains two 2A03-style sound
    // generators. XOP1 is the regular APU at $4000-$4017. XOP2 is a second copy at
    // $4020-$402F with the same register layout (2 squares, triangle, noise), plus :
    //
    //   $4030 (W) : D7 = 1 : reduce loudness of XOP2      D6 = 1 : reduce loudness of XOP1
    //               D5 = max DMA length (0 = 4081, 1 = 4096 bytes)
    //               D4 = DP  : the shared DMA plays DPCM (0) or raw 8-bit PCM (1)
    //               D3 = DA2 : XOP2 output, 0 = disabled (power-on), 1 = enabled
    //               D2 = DA1 : XOP1 output, 0 = enabled (power-on), 1 = disabled
    //               D1/D0 = complement of DMA address A15/A14.
    //               Writing $00 gives a plain NES/Famicom.
    //   $4031 (W) : 8-bit PCM value, sent directly to the XOP2 DA (like $4011, one more bit).
    //   $4035 (W) : XOP2 channel enables (D0 = square 1, D1 = square 2, D2 = triangle, D3 = noise).
    //   $4017 (W) : Frame counter, shared by both XOPs.
    //
    // All V.R. Technology famiclones swap the 25% and 50% duty cycles (EmuVT, their own
    // emulator, does not). This is emulated : register duty 1 = 50%, 2 = 25%. FamiStudio
    // writes the swapped value (see SwapDuty) so the duty picked in the editor is heard.
    //
    // The XOP2 8-bit PCM channel can work in 2 ways (see the project properties) :
    //  - CPU : streamed to $4031 at DMC rates, like a CPU loop would. $4030 = $08, the DMA is
    //    left to the 2A03 DPCM channel, both can play at the same time.
    //  - DMA : $4030 = $18, the DMA unit of the DPCM channel reads the samples by itself, the
    //    CPU is free. There is only one DMA unit, so the DPCM and the 8-bit PCM cut each other
    //    (datasheet : "PCM DMA mode is exclusive from DWS mode"). $4010, $4012, $4013 and $4015
    //    work as usual, but each byte is one sample instead of 8 : one byte per DMC period. The
    //    samples come out on the ticks of the DMC timer, and the length is always 16 n + 1 bytes.
    //    A transfer is 4081 bytes at most, longer samples are chained with the DMC IRQ, which
    //    is seamless. That the rates of the datasheet are in bytes in this mode is also what
    //    the emulator YukiNES does, the datasheet itself isn't explicit about it.
    //
    // Sources : "VT02 Data Sheet Revision A5" (V.R. Technology, 2005), pages 33-37 and 42,
    // and the NESdev Wiki "VT02+ Sound" / "VT02+ Registers" pages.
    //
    // NesSndEmu (native) only has one APU per instance, so XOP2 is emulated here in C#,
    // using the exact same oscillator logic as NesSndEmu's "Nes_Oscs.cpp", the same
    // non-linear mixing formulas and the same treble EQ / bass filter as "Simple_Apu.cpp".
    // The result is added to the native output. How the two DAs are mixed on real boards
    // varies between manufacturers, here they are simply summed.
    // ------------------------------------------------------------------------------------

    public class Vt02Apu
    {
        public const int NumChannels = 5; // Square 1, Square 2, Triangle, Noise, PCM.

        public const int ChannelSquare1  = 0;
        public const int ChannelSquare2  = 1;
        public const int ChannelTriangle = 2;
        public const int ChannelNoise    = 3;
        public const int ChannelPcm      = 4;

        public const int TriggerNone = -2;
        public const int TriggerHold = -1;

        private const int ClockRateNTSC = 1789773; // Must match "Simple_Apu.cpp".
        private const int ClockRatePAL  = 1662607;

        // Must match the non-linear mixer in "Simple_Apu.cpp".
        private const float TriangleWeight = 2.75f;
        private const float NoiseWeight    = 1.85f;
        private const float PcmWeight      = 0.5f; // 8-bit PCM, in the same units as the 7-bit DMC.

        // The PCM DA rests at the center value, like a sound driver would set it at startup.
        // 8-bit samples are centered there and the DA holds its last value after a sample, so
        // this avoids a pop on the first sample and keeps the triangle/noise level consistent.
        public const int PcmRestValue = 0x80;

        // VT famiclones swap the 25% and 50% duty cycles. Applying it twice gives back the
        // original value, so the same function converts both ways.
        public static int SwapDuty(int duty)
        {
            return duty == 1 ? 2 : duty == 2 ? 1 : duty;
        }

        private static readonly byte[] LengthTable =
        {
            0x0A, 0xFE, 0x14, 0x02, 0x28, 0x04, 0x50, 0x06,
            0xA0, 0x08, 0x3C, 0x0A, 0x0E, 0x0C, 0x1A, 0x0E,
            0x0C, 0x10, 0x18, 0x12, 0x30, 0x14, 0x60, 0x16,
            0xC0, 0x18, 0x48, 0x1A, 0x10, 0x1C, 0x20, 0x1E
        };

        private static readonly short[,] NoisePeriods = new short[2, 16]
        {
            { 0x004, 0x008, 0x010, 0x020, 0x040, 0x060, 0x080, 0x0A0, 0x0CA, 0x0FE, 0x17C, 0x1FC, 0x2FA, 0x3F8, 0x7F2, 0xFE4 }, // NTSC
            { 0x004, 0x008, 0x00E, 0x01E, 0x03C, 0x058, 0x076, 0x094, 0x0BC, 0x0EC, 0x162, 0x1D8, 0x2C4, 0x3B0, 0x762, 0xEC2 }  // PAL
        };

        // ------------------------------------------------------------------------
        // Oscillators (straight ports of NesSndEmu's Nes_Oscs.cpp).
        // ------------------------------------------------------------------------

        private class Osc
        {
            public byte[] Regs = new byte[4];
            public bool[] RegWritten = new bool[4];
            public int LengthCounter;
            public int Delay;
            public int LastAmp;
            public bool Enabled = true; // Channel muting from the UI.
            public int Trigger = TriggerNone;

            public int Period => ((Regs[3] & 7) << 8) | Regs[2];

            public void ClockLength(int haltMask)
            {
                if (LengthCounter != 0 && (Regs[0] & haltMask) == 0)
                    LengthCounter--;
            }

            public virtual void Reset()
            {
                Array.Clear(Regs, 0, Regs.Length);
                Array.Clear(RegWritten, 0, RegWritten.Length);
                LengthCounter = 0;
                Delay = 0;
                LastAmp = 0;
            }
        }

        private class EnvelopeOsc : Osc
        {
            public int Envelope;
            public int EnvDelay;

            public void ClockEnvelope()
            {
                var period = Regs[0] & 15;
                if (RegWritten[3])
                {
                    RegWritten[3] = false;
                    EnvDelay = period;
                    Envelope = 15;
                }
                else if (--EnvDelay < 0)
                {
                    EnvDelay = period;
                    if ((Envelope | (Regs[0] & 0x20)) != 0)
                        Envelope = (Envelope - 1) & 15;
                }
            }

            public int Volume => LengthCounter == 0 ? 0 : (Regs[0] & 0x10) != 0 ? (Regs[0] & 15) : Envelope;

            public override void Reset()
            {
                Envelope = 0;
                EnvDelay = 0;
                base.Reset();
            }
        }

        private class Square : EnvelopeOsc
        {
            public int Phase;
            public int SweepDelay;

            public void ClockSweep(int negativeAdjust)
            {
                var sweep = Regs[1];

                if (--SweepDelay < 0)
                {
                    RegWritten[1] = true;

                    var period = Period;
                    var shift = sweep & 7;
                    if (shift != 0 && (sweep & 0x80) != 0 && period >= 8)
                    {
                        var offset = period >> shift;

                        if ((sweep & 0x08) != 0)
                            offset = negativeAdjust - offset;

                        if (period + offset < 0x800)
                        {
                            period += offset;
                            Regs[2] = (byte)(period & 0xff);
                            Regs[3] = (byte)((Regs[3] & ~7) | ((period >> 8) & 7));
                        }
                    }
                }

                if (RegWritten[1])
                {
                    RegWritten[1] = false;
                    SweepDelay = (sweep >> 4) & 7;
                }
            }

            public int MaintainPhase(int time, int endTime, int timerPeriod)
            {
                var remain = endTime - time;
                if (remain > 0)
                {
                    var count = (remain + timerPeriod - 1) / timerPeriod;
                    Phase = (Phase + count) & 7;
                    time += count * timerPeriod;
                }
                return time;
            }

            public override void Reset()
            {
                SweepDelay = 0;
                Phase = 0;
                base.Reset();
            }
        }

        private class Triangle : Osc
        {
            public int Phase;
            public int LinearCounter;

            public void ClockLinearCounter()
            {
                if (RegWritten[3])
                    LinearCounter = Regs[0] & 0x7f;
                else if (LinearCounter != 0)
                    LinearCounter--;

                if ((Regs[0] & 0x80) == 0)
                    RegWritten[3] = false;
            }

            public int CalcAmp()
            {
                var amp = 16 - Phase;
                if (amp < 0)
                    amp = Phase - 17;
                return amp;
            }

            public int MaintainPhase(int time, int endTime, int timerPeriod)
            {
                var remain = endTime - time;
                if (remain > 0)
                {
                    var count = (remain + timerPeriod - 1) / timerPeriod;
                    Phase = (int)(((uint)Phase + 1 - (uint)count) & 31);
                    Phase++;
                    time += count * timerPeriod;
                }
                return time;
            }

            public override void Reset()
            {
                LinearCounter = 0;
                Phase = 1; // Same as NesSndEmu : triangle starts on level 15.
                base.Reset();
            }
        }

        private class Noise : EnvelopeOsc
        {
            public int Shift = 4141;

            public override void Reset()
            {
                Shift = 4141; // Same as NesSndEmu.
                base.Reset();
            }
        }

        // The 8-bit DA. Either written directly ($4031) or fed by a PCM stream, which
        // emulates a CPU loop (or the PCM DMA) writing $4031 at a fixed rate.
        private class PcmDac
        {
            public int Value;
            public int LastAmp;
            public bool Enabled = true;

            public byte[] Data;
            public int Position;
            public int Period;
            public int NextTime;
            public bool Loop;
            public bool Active;
            public bool Dma;     // Driven by the DMC timer.
            public int  Length;

            public void Reset()
            {
                Dma = false;
                Value = 0;
                LastAmp = 0;
                Active = false;
                Data = null;
            }
        }

        // ------------------------------------------------------------------------
        // Band-limited synthesis buffer (same idea as Blip_Buffer). Amplitude changes are
        // added as band-limited steps, the output is the running sum.
        // ------------------------------------------------------------------------

        private class StepBuffer
        {
            public float[] Data;
            public double Accum;

            public StepBuffer(int size)
            {
                Data = new float[size];
            }
        }

        private BandLimitedKernel kernel;

        // ------------------------------------------------------------------------
        // Timed events (register writes, PCM stream start/stop), applied at end of frame.
        // ------------------------------------------------------------------------

        private const int EventPcmStart = -1;
        private const int EventPcmStop  = -2;

        private struct Event
        {
            public int Time;
            public int Addr;
            public int Data;
            public byte[] Pcm;
            public int PcmPeriod;
            public bool PcmLoop;
            public bool PcmDma;
        }

        private List<Event> events = new List<Event>(64);

        // ------------------------------------------------------------------------

        private Square    square1  = new Square();
        private Square    square2  = new Square();
        private Triangle  triangle = new Triangle();
        private Noise     noise    = new Noise();
        private PcmDac    pcm      = new PcmDac();

        private byte[] regs = new byte[0x20]; // Shadow of $4020-$403F, for the register viewer.
        private byte[] ages = new byte[0x20];

        private bool pal;
        private int  sampleRate;
        private int  oscEnables;
        private int  daControl;
        private int  dmcPeriod = 428; // Free running timer of the DMC, only used by the PCM DMA.
        private int  dmcTimer;
        private int  lastTime;
        private int  framePeriod;
        private int  frameDelay;
        private int  frame;
        private int  frameMode;
        private bool render; // False when seeking, oscillators only maintain their state.

        private double samplesPerClock;
        private double frameStartPos;
        private float  volume = 1.0f;
        private readonly double bassLeak;
        private double hpOut;
        private double hpPrev;
        private int    triggerMid;

        private StepBuffer bufSquares;
        private StepBuffer bufTnd;

        private readonly SampleFifo fifo = new SampleFifo(); // Consumed by NesApu.ReadSamples.

        public Vt02Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz)
        {
            this.pal = pal;
            this.sampleRate = sampleRate;

            samplesPerClock = sampleRate / (double)(pal ? ClockRatePAL : ClockRateNTSC);
            framePeriod = pal ? 8314 : 7458;
            triggerMid = sampleRate / (pal ? 50 : 60) / 2;

            var maxSamplesPerFrame = (int)Math.Ceiling(sampleRate / 45.0) + 16;
            bufSquares = new StepBuffer(maxSamplesPerFrame + BandLimitedKernel.Width * 2);
            bufTnd     = new StepBuffer(maxSamplesPerFrame + BandLimitedKernel.Width * 2);

            bassLeak = BandLimitedKernel.GetBassLeak(sampleRate, bassFreq);
            SetTreble(trebleDb, trebleRolloffHz);
            Reset();
        }

        public void SetVolume(float vol)
        {
            volume = vol;
        }

        public void SetTreble(float trebleDb, int rolloffFreq)
        {
            kernel = BandLimitedKernel.Get(sampleRate, trebleDb, rolloffFreq);
        }

        public void Reset()
        {
            square1.Reset();
            square2.Reset();
            triangle.Reset();
            noise.Reset();
            pcm.Reset();

            Array.Clear(regs, 0, regs.Length);
            Array.Clear(ages, 0, ages.Length);
            events.Clear();

            oscEnables = 0;
            daControl = 0;
            dmcPeriod = 428;
            dmcTimer = 0;
            lastTime = 0;
            frameDelay = 1;
            frame = 0;
            frameMode = 0;
            WriteFrameCounter(0x00);

            // Same as Nes_Apu::reset.
            for (int i = 0; i < 16; i++)
                WriteRegisterNow(0x4020 + i, (i & 3) != 0 ? 0x00 : 0x10);

            // The triangle starts at level 15 and the PCM DA at its rest value, start from
            // there so that there is no click.
            triangle.LastAmp = triangle.CalcAmp();
            pcm.Value = PcmRestValue;
            pcm.LastAmp = PcmRestValue;
            regs[0x11] = PcmRestValue;

            Array.Clear(bufSquares.Data, 0, bufSquares.Data.Length);
            Array.Clear(bufTnd.Data, 0, bufTnd.Data.Length);
            bufSquares.Accum = 0.0;
            bufTnd.Accum = triangle.LastAmp * TriangleWeight + pcm.LastAmp * PcmWeight;

            frameStartPos = 0.0;
            hpPrev = Mix(bufSquares.Accum, bufTnd.Accum);
            hpOut = 0.0;
            fifo.Clear();
        }

        // ------------------------------------------------------------------------
        // Public interface used by NesApu.
        // ------------------------------------------------------------------------

        public static bool IsVt02Register(int addr)
        {
            return addr >= 0x4020 && addr <= 0x4035;
        }

        public void WriteRegister(int time, int addr, int data)
        {
            events.Add(new Event() { Time = time, Addr = addr, Data = data });

            if (addr >= 0x4020 && addr < 0x4040)
            {
                regs[addr - 0x4020] = (byte)data;
                ages[addr - 0x4020] = 0;
            }
        }

        public void StartPcm(int time, byte[] data, int period, bool loop, bool dma)
        {
            events.Add(new Event() { Time = time, Addr = EventPcmStart, Pcm = data, PcmPeriod = period, PcmLoop = loop, PcmDma = dma });
        }

        // As last written by the CPU.
        public bool IsDmaInPcmMode => (regs[0x4030 - 0x4020] & 0x10) != 0;

        // The DMA can only play 16 n + 1 bytes, 4081 at most, longer samples are split.
        public static int GetDmaLength(int length)
        {
            const int MaxTransfer = 4081;
            var full = (length - 1) / MaxTransfer;
            var last = length - full * MaxTransfer;
            return full * MaxTransfer + (last + 14) / 16 * 16 + 1;
        }

        public void StopPcm(int time)
        {
            events.Add(new Event() { Time = time, Addr = EventPcmStop });
        }

        public void EnableChannel(int idx, bool enable)
        {
            switch (idx)
            {
                case ChannelSquare1:  SetOscEnabled(square1,  bufSquares, 1.0f,           enable, 0); break;
                case ChannelSquare2:  SetOscEnabled(square2,  bufSquares, 1.0f,           enable, 0); break;
                case ChannelTriangle: SetOscEnabled(triangle, bufTnd,     TriangleWeight, enable, triangle.CalcAmp()); break;
                case ChannelNoise:    SetOscEnabled(noise,    bufTnd,     NoiseWeight,    enable, 0); break;
                case ChannelPcm:
                {
                    if (pcm.Enabled != enable)
                    {
                        pcm.Enabled = enable;
                        ChangeLevelSilently(bufTnd, ((enable ? pcm.Value : 0) - pcm.LastAmp) * PcmWeight);
                        pcm.LastAmp = enable ? pcm.Value : 0;
                    }
                    break;
                }
            }
        }

        // Muting/unmuting a channel changes its level without a step in the output, the
        // change is absorbed by the high-pass filter. This is called in-between frames.
        // Like the native emulator, this avoids a click when muting the triangle, which
        // rests at level 15, or the PCM DA, which holds its last value.
        private void SetOscEnabled(Osc osc, StepBuffer buf, float weight, bool enable, int restAmp)
        {
            if (osc.Enabled == enable)
                return;

            osc.Enabled = enable;

            var newAmp = enable ? restAmp : 0;
            ChangeLevelSilently(buf, (newAmp - osc.LastAmp) * weight);
            osc.LastAmp = newAmp;
        }

        private void ChangeLevelSilently(StepBuffer buf, double delta)
        {
            if (delta == 0.0)
                return;

            buf.Accum += delta;
            hpPrev = Mix(bufSquares.Accum, bufTnd.Accum);
        }

        public void ResetTriggers()
        {
            square1.Trigger  = TriggerHold;
            square2.Trigger  = TriggerHold;
            triangle.Trigger = TriggerHold;
            noise.Trigger    = TriggerNone;
        }

        public int GetChannelTrigger(int idx)
        {
            switch (idx)
            {
                case ChannelSquare1:  return square1.Trigger;
                case ChannelSquare2:  return square2.Trigger;
                case ChannelTriangle: return triangle.Trigger;
                default:              return TriggerNone;
            }
        }

        // Same as Nes_Apu::get_register_values, ages saturate at 255.
        public void GetRegisterValues(byte[] outRegs, byte[] outAges)
        {
            regs[0x4031 - 0x4020] = (byte)pcm.Value; // Also updated by the PCM stream.

            Array.Copy(regs, outRegs, Math.Min(regs.Length, outRegs.Length));
            Array.Copy(ages, outAges, Math.Min(ages.Length, outAges.Length));

            for (int i = 0; i < ages.Length; i++)
            {
                if (ages[i] < 255)
                    ages[i]++;
            }
        }

        public int PcmValue => pcm.Value;
        public bool IsPcmPlaying => pcm.Active;

        // Runs the frame, applying all the events at their exact cycle, and generates
        // "numSamples" samples (the number of samples NesSndEmu generated this frame).
        public void EndFrame(int frameCycles, int numSamples, bool seeking)
        {
            render = !seeking;

            foreach (var e in events)
            {
                var time = Math.Min(Math.Max(e.Time, lastTime), frameCycles);
                RunUntil(time);

                switch (e.Addr)
                {
                    case EventPcmStart:
                        pcm.Active = false;
                        if (e.Pcm != null && e.Pcm.Length > 0 && e.PcmPeriod > 0)
                        {
                            pcm.Data     = e.Pcm;
                            pcm.Position = 0;
                            pcm.Period   = e.PcmPeriod;
                            pcm.Loop     = e.PcmLoop;
                            pcm.Active   = true;
                            pcm.Dma      = e.PcmDma;
                            pcm.Length   = e.PcmDma ? GetDmaLength(e.Pcm.Length) : e.Pcm.Length;
                            if (e.PcmDma)
                            {
                                // The DMC timer never stops : the first sample comes out at its next tick
                                // (after the 4 cycles of the DMA), the new rate is used from there.
                                while (dmcTimer < time + 4)
                                    dmcTimer += dmcPeriod;
                                dmcPeriod = e.PcmPeriod;
                                pcm.NextTime = dmcTimer;
                            }
                            else
                            {
                                pcm.NextTime = time; // First sample goes out right away.
                            }
                        }
                        break;
                    case EventPcmStop:
                        pcm.Active = false;
                        break;
                    default:
                        WriteRegisterNow(e.Addr, e.Data);
                        break;
                }
            }

            events.Clear();
            RunUntil(frameCycles);
            lastTime -= frameCycles;

            if (pcm.Active)
                pcm.NextTime -= frameCycles;

            dmcTimer -= frameCycles;
            while (dmcTimer < 0)
                dmcTimer += dmcPeriod;

            if (render)
            {
                GenerateSamples(numSamples);

                // The native emulator decides the number of samples per frame, this keeps our
                // timeline in sync with it. Should never drift since we use the same clock rate.
                frameStartPos += frameCycles * samplesPerClock - numSamples;
                if (frameStartPos < 0.0 || frameStartPos > 4.0)
                    frameStartPos = Utils.Clamp(frameStartPos, 0.0, 1.0);
            }
            else
            {
                // Nothing was rendered, simply keep the levels up to date. The triangle and the
                // DA have kept moving while seeking, start from where they are now so that the
                // first rendered frame doesn't click.
                square1.LastAmp = 0;
                square2.LastAmp = 0;
                noise.LastAmp = 0;
                triangle.LastAmp = triangle.Enabled ? triangle.CalcAmp() : 0;
                pcm.LastAmp = pcm.Enabled ? pcm.Value : 0;
                bufSquares.Accum = square1.LastAmp + square2.LastAmp;
                bufTnd.Accum = triangle.LastAmp * TriangleWeight + noise.LastAmp * NoiseWeight + pcm.LastAmp * PcmWeight;
                hpPrev = Mix(bufSquares.Accum, bufTnd.Accum);
                hpOut = 0.0;
                Array.Clear(bufSquares.Data, 0, bufSquares.Data.Length);
                Array.Clear(bufTnd.Data, 0, bufTnd.Data.Length);
                frameStartPos = 0.0;
            }
        }

        public unsafe void MixInto(short* output, int count, bool stereo) => fifo.MixInto(output, count, stereo);
        public void DiscardSamples(int count) => fifo.Discard(count);

        // ------------------------------------------------------------------------
        // Emulation.
        // ------------------------------------------------------------------------

        private void WriteFrameCounter(int data)
        {
            // Same as Nes_Apu::write_register($4017).
            frameMode = data;
            frameDelay = frameDelay & 1;
            frame = 0;

            if ((data & 0x80) == 0)
            {
                frame = 1;
                frameDelay += framePeriod;
            }
        }

        private void WriteRegisterNow(int addr, int data)
        {
            if (addr == 0x4017)
            {
                WriteFrameCounter(data);
            }
            else if (addr >= 0x4020 && addr <= 0x402f)
            {
                var oscIndex = (addr - 0x4020) >> 2;
                var osc = oscIndex == 0 ? square1 : oscIndex == 1 ? square2 : oscIndex == 2 ? triangle : (Osc)noise;
                var reg = addr & 3;

                osc.Regs[reg] = (byte)data;
                osc.RegWritten[reg] = true;

                if (reg == 3)
                {
                    // Load length counter.
                    if (((oscEnables >> oscIndex) & 1) != 0)
                        osc.LengthCounter = LengthTable[(data >> 3) & 0x1f];

                    // Reset square phase.
                    if (oscIndex < 2)
                        ((Square)osc).Phase = 7;
                }
            }
            else if (addr == 0x4030)
            {
                daControl = data;

                // The DMA goes back to the DPCM channel.
                if (pcm.Active && pcm.Dma && (data & 0x10) == 0)
                    pcm.Active = false;
            }
            else if (addr == 0x4031)
            {
                pcm.Value = data;
            }
            else if (addr == 0x4035)
            {
                if ((data & 1) == 0) square1.LengthCounter = 0;
                if ((data & 2) == 0) square2.LengthCounter = 0;
                if ((data & 4) == 0) triangle.LengthCounter = 0;
                if ((data & 8) == 0) noise.LengthCounter = 0;
                oscEnables = data;
            }
        }

        // Same as Nes_Apu::run_until.
        private void RunUntil(int endTime)
        {
            if (endTime <= lastTime)
                return;

            while (true)
            {
                var time = lastTime + frameDelay;
                if (time > endTime)
                    time = endTime;
                frameDelay -= time - lastTime;

                RunSquare(square1, lastTime, time);
                RunSquare(square2, lastTime, time);
                RunTriangle(lastTime, time);
                RunNoise(lastTime, time);
                RunPcm(lastTime, time);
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
                        // Frame 1 is slightly shorter in mode 0 (same as Nes_Apu).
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

        private bool OutputEnabled => (daControl & 0x08) != 0;

        private void AddDelta(StepBuffer buf, int time, float delta)
        {
            kernel.AddStep(buf.Data, frameStartPos + time * samplesPerClock, delta);
        }

        private void UpdateTrigger(Osc osc, int time)
        {
            var newTrigger = (int)(frameStartPos + time * samplesPerClock);

            if (osc.Trigger < 0)
            {
                osc.Trigger = newTrigger;
            }
            else
            {
                // Keep the trigger that is closest to the center of the frame (same as NesSndEmu).
                if (Math.Abs(triggerMid - newTrigger) < Math.Abs(triggerMid - osc.Trigger))
                    osc.Trigger = newTrigger;
            }
        }

        // Mutes a channel (UI muting) without a lingering DC offset.
        private bool CheckMuted(Osc osc, StepBuffer buf, float weight, int time)
        {
            if (osc.Enabled && render)
                return false;

            if (osc.LastAmp != 0 && render)
            {
                AddDelta(buf, time, -osc.LastAmp * weight);
                osc.LastAmp = 0;
            }

            return true;
        }

        // Same as Nes_Square::run.
        private void RunSquare(Square sq, int time, int endTime)
        {
            var period = sq.Period;
            var timerPeriod = (period + 1) * 2;

            if (CheckMuted(sq, bufSquares, 1.0f, time))
            {
                sq.Delay = sq.MaintainPhase(time + sq.Delay, endTime, timerPeriod) - endTime;
                sq.Trigger = TriggerNone;
                return;
            }

            var offset = period >> (sq.Regs[1] & 7);
            if ((sq.Regs[1] & 0x08) != 0)
                offset = 0;

            var vol = sq.Volume;
            if (vol == 0 || period < 8 || (period + offset) >= 0x800)
            {
                if (sq.LastAmp != 0)
                {
                    AddDelta(bufSquares, time, -sq.LastAmp);
                    sq.LastAmp = 0;
                }

                time += sq.Delay;
                time = sq.MaintainPhase(time, endTime, timerPeriod);
                sq.Trigger = TriggerNone;
            }
            else
            {
                var dutySelect = SwapDuty((sq.Regs[0] >> 6) & 3); // VT hardware swaps 25%/50%.
                var duty = 1 << dutySelect; // 1, 2, 4, 2
                var amp = 0;
                if (dutySelect == 3)
                {
                    duty = 2; // Negated 25%
                    amp = vol;
                }
                if (sq.Phase < duty)
                    amp ^= vol;

                var d = amp - sq.LastAmp;
                sq.LastAmp = amp;
                if (d != 0)
                    AddDelta(bufSquares, time, d);

                time += sq.Delay;
                if (time < endTime)
                {
                    var delta = amp * 2 - vol;
                    var phase = sq.Phase;

                    do
                    {
                        phase = (phase + 1) & 7;
                        if (phase == 0 || phase == duty)
                        {
                            delta = -delta;
                            AddDelta(bufSquares, time, delta);
                            if (delta > 0)
                                UpdateTrigger(sq, time);
                        }
                        time += timerPeriod;
                    }
                    while (time < endTime);

                    sq.LastAmp = (delta + vol) >> 1;
                    sq.Phase = phase;
                }
            }

            sq.Delay = time - endTime;
        }

        // Same as Nes_Triangle::run.
        private void RunTriangle(int time, int endTime)
        {
            var tri = triangle;
            var timerPeriod = tri.Period + 1;

            if (CheckMuted(tri, bufTnd, TriangleWeight, time))
            {
                time += tri.Delay;
                tri.Delay = 0;
                if (tri.LengthCounter != 0 && tri.LinearCounter != 0 && timerPeriod >= 3)
                    tri.Delay = tri.MaintainPhase(time, endTime, timerPeriod) - endTime;
                tri.Trigger = TriggerNone;
                return;
            }

            var amp = tri.CalcAmp();
            var d = amp - tri.LastAmp;
            tri.LastAmp = amp;
            if (d != 0)
                AddDelta(bufTnd, time, d * TriangleWeight);

            time += tri.Delay;
            if (tri.LengthCounter == 0 || tri.LinearCounter == 0 || timerPeriod < 3)
            {
                time = endTime;
                tri.Trigger = TriggerNone;
            }
            else if (time < endTime)
            {
                var phase = tri.Phase;
                var vol = 1;
                if (phase > 16)
                {
                    phase -= 16;
                    vol = -vol;
                }

                do
                {
                    if (--phase == 0)
                    {
                        phase = 16;
                        vol = -vol;
                        if (vol > 0)
                            UpdateTrigger(tri, time);
                    }
                    else
                    {
                        AddDelta(bufTnd, time, vol * TriangleWeight);
                    }

                    time += timerPeriod;
                }
                while (time < endTime);

                if (vol < 0)
                    phase += 16;
                tri.Phase = phase;
                tri.LastAmp = tri.CalcAmp();
            }

            tri.Delay = time - endTime;
        }

        // Same as Nes_Noise::run.
        private void RunNoise(int time, int endTime)
        {
            var nz = noise;

            if (CheckMuted(nz, bufTnd, NoiseWeight, time))
            {
                // Not worth emulating the LFSR when nothing is heard.
                time += nz.Delay;
                if (time < endTime)
                {
                    var period = NoisePeriods[pal ? 1 : 0, nz.Regs[2] & 15];
                    time += (endTime - time + period - 1) / period * period;
                }
                nz.Delay = time - endTime;
                return;
            }

            var vol = nz.Volume;
            var amp = (nz.Shift & 1) != 0 ? 0 : vol;
            var d = amp - nz.LastAmp;
            nz.LastAmp = amp;
            if (d != 0)
                AddDelta(bufTnd, time, d * NoiseWeight);

            time += nz.Delay;
            if (time < endTime)
            {
                var tap = (nz.Regs[2] & 0x80) != 0 ? 6 : 1;
                var period = NoisePeriods[pal ? 1 : 0, nz.Regs[2] & 15];
                var shift = nz.Shift;

                if (vol == 0)
                {
                    do
                    {
                        var feedback = (shift & 1) ^ ((shift >> tap) & 1);
                        shift = (shift >> 1) | (feedback << 14);
                        time += period;
                    }
                    while (time < endTime);
                }
                else
                {
                    var lastAmp = nz.LastAmp;

                    do
                    {
                        var feedback = (shift & 1) ^ ((shift >> tap) & 1);
                        shift = (shift >> 1) | (feedback << 14);

                        amp = (shift & 1) != 0 ? 0 : vol;
                        if (amp != lastAmp)
                        {
                            AddDelta(bufTnd, time, (amp - lastAmp) * NoiseWeight);
                            lastAmp = amp;
                        }

                        time += period;
                    }
                    while (time < endTime);

                    nz.LastAmp = lastAmp;
                }

                nz.Shift = shift;
            }

            nz.Delay = time - endTime;
        }

        private void RunPcm(int time, int endTime)
        {
            var muted = !pcm.Enabled || !render;

            if (!muted && pcm.Value != pcm.LastAmp)
            {
                AddDelta(bufTnd, time, (pcm.Value - pcm.LastAmp) * PcmWeight);
                pcm.LastAmp = pcm.Value;
            }
            else if (muted && render && pcm.LastAmp != 0)
            {
                AddDelta(bufTnd, time, -pcm.LastAmp * PcmWeight);
                pcm.LastAmp = 0;
            }

            while (pcm.Active && pcm.NextTime < endTime)
            {
                var t = Math.Max(pcm.NextTime, time);

                pcm.Value = pcm.Data[Math.Min(pcm.Position, pcm.Data.Length - 1)]; // The DMA may round the length up.

                if (!muted && pcm.Value != pcm.LastAmp)
                {
                    AddDelta(bufTnd, t, (pcm.Value - pcm.LastAmp) * PcmWeight);
                    pcm.LastAmp = pcm.Value;
                }

                if (++pcm.Position >= pcm.Length)
                {
                    if (pcm.Loop)
                        pcm.Position = 0;
                    else
                        pcm.Active = false; // Like most PCM players, leave the DA at the last value.
                }

                pcm.NextTime += pcm.Period;

                if (pcm.Dma)
                    dmcTimer = pcm.NextTime;
            }
        }

        // Same non-linear mixing as "Simple_Apu.cpp".
        private static double Mix(double squares, double tnd)
        {
            squares = Math.Max(squares, 0.00001);
            tnd = Math.Max(tnd, 0.00001);

            var sq  =  95.52 / ( 8128.0 / squares + 100.0);
            var tn  = 159.79 / (24329.0 / tnd     + 100.0);

            return sq + tn;
        }

        private void GenerateSamples(int numSamples)
        {
            numSamples = Math.Min(numSamples, bufSquares.Data.Length - kernel.NumTaps - 1);

            fifo.Reserve(numSamples);

            var sqData = bufSquares.Data;
            var tndData = bufTnd.Data;
            var sqAccum = bufSquares.Accum;
            var tndAccum = bufTnd.Accum;
            var gain = OutputEnabled ? volume * 65535.0 : 0.0;

            for (int i = 0; i < numSamples; i++)
            {
                sqAccum += sqData[i];
                tndAccum += tndData[i];

                var level = Mix(sqAccum, tndAccum);

                // Same as Blip_Reader with bass, a leaky integrator of the deltas. Done before
                // the volume is applied so that the initial levels and volume changes don't click.
                hpOut += (level - hpPrev) - hpOut * bassLeak;
                hpPrev = level;

                fifo.Add(hpOut * gain);
            }

            bufSquares.Accum = sqAccum;
            bufTnd.Accum = tndAccum;

            kernel.NextFrame(sqData, numSamples);
            kernel.NextFrame(tndData, numSamples);
        }
    }
}
