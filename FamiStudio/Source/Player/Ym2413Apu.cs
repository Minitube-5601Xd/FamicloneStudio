using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : Yamaha YM2413 (OPLL), the full chip.
    //
    // The VRC7 is a cut-down YM2413 : 6 FM channels, its own instruments, no drums. This is
    // the complete chip, with its 9 FM channels, its original 15 instruments and its rhythm
    // mode (5 drums), as found on the "Family Noraebang" Famicom karaoke cartridge (NES 2.0
    // mapper 515, with a K-663A, a clone of the YM2413) and on the MSX-MUSIC / Master System.
    //
    // The synthesis itself is in Opll.cs. This class connects it to the CPU timeline : one
    // output sample every 72 clocks of a 3.579545 MHz crystal (~36 CPU cycles on NTSC).
    //
    // FM channels 7, 8 and 9 and the drums are the same hardware : register $0E bit 5 turns
    // the last 3 FM channels into the bass drum (ch. 7), hi-hat + snare (ch. 8) and tom-tom +
    // cymbal (ch. 9). See ChannelStateYm2413.cs for how FamiStudio deals with it.
    // ------------------------------------------------------------------------------------
    public class Ym2413Apu : ManagedExpansionApu
    {
        public const int NumFmChannels   = 9;
        public const int NumDrumChannels = 5;

        // The mapper exposes the 2 ports of the chip. Virtual addresses, to stay clear of the other chips.
        public const int RegSelect = 0x1c020;
        public const int RegData   = 0x1c021;

        public const int RegRhythm = 0x0e;

        // The native VRC7 is an older emu2413 played through a Blip_Synth with a range of 7200,
        // so this is exactly the loudness of the VRC7.
        private const double OutputScale = 1.0 / 7200.0;

        // Outputs of Opll.cs, in channel order : FM 1-9, bass drum, snare, tom-tom, cymbal, hi-hat.
        private static readonly int[] OutputIndex =
        {
            0, 1, 2, 3, 4, 5, 6, 7, 8,
            Opll.OutBassDrum, Opll.OutSnare, Opll.OutTom, Opll.OutCymbal, Opll.OutHiHat
        };

        private Opll opll = new Opll();
        private int selectedReg;
        private double nextClock;
        private double cyclesPerClock;
        private bool[] enabled = new bool[NumFmChannels + NumDrumChannels];
        private int[] triggers = new int[NumFmChannels];
        private int[] lastPhase = new int[NumFmChannels];
        private double triggerMid;

        private byte[] regs = new byte[0x40];
        private byte[] ages = new byte[0x40];

        // What the CPU has written so far. The events are only applied at the end of the
        // frame, but the channels need to know the current state (rhythm mode, volumes...).
        private byte[] cpuRegs = new byte[0x40];
        private int cpuSelectedReg;

        public Ym2413Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            // The chip has its own crystal, always the same speed.
            cyclesPerClock = cpuClockRate * Opll.ClockDivider / Opll.ClockRate;
            triggerMid = sampleRate / (pal ? 50.0 : 60.0) / 2.0;

            for (int i = 0; i < enabled.Length; i++)
                enabled[i] = true;

            Reset();
        }

        public override int NumChannels => NumFmChannels + NumDrumChannels;
        public override bool IsRegister(int addr) => addr == RegSelect || addr == RegData;

        public byte GetCpuRegister(int reg) => cpuRegs[reg & 0x3f];
        public bool CpuRhythmMode => (cpuRegs[RegRhythm] & 0x20) != 0;

        protected override void ResetChip()
        {
            // ResetChip is called by the base class, make sure we exist.
            opll.Reset();
            selectedReg = 0;
            cpuSelectedReg = 0;
            nextClock = 0.0;
            Array.Clear(regs, 0, regs.Length);
            Array.Clear(cpuRegs, 0, cpuRegs.Length);
            for (int i = 0; i < ages.Length; i++)
                ages[i] = 255;
            ResetTriggers();
        }

        public override void WriteRegister(int time, int addr, int data)
        {
            if (addr == RegSelect)
                cpuSelectedReg = data & 0x3f;
            else
                cpuRegs[cpuSelectedReg] = (byte)data;

            base.WriteRegister(time, addr, data);
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            if (addr == RegSelect)
            {
                selectedReg = data & 0x3f;
            }
            else if (addr == RegData)
            {
                opll.WriteRegister(selectedReg, data);
                regs[selectedReg] = (byte)data;
                ages[selectedReg] = 0;
            }
        }

        protected override void RunUntil(int time)
        {
            // While seeking, only the registers matter : the notes simply start again from their attack.
            if (!render)
            {
                nextClock = Math.Max(nextClock, time);
                return;
            }

            while (nextClock <= time)
            {
                opll.Clock();
                SetOutput((int)nextClock, CurrentLevel);
                UpdateTriggers(nextClock);
                nextClock += cyclesPerClock;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextClock = Math.Max(0.0, nextClock - frameCycles);
        }

        protected override double CurrentLevel
        {
            get
            {
                var outputs = opll.Outputs;
                var sum = 0;

                for (int i = 0; i < OutputIndex.Length; i++)
                    sum += enabled[i] ? outputs[OutputIndex[i]] : (i < NumFmChannels ? Opll.IdleFm : Opll.IdleDrum);

                return sum * OutputScale;
            }
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (idx >= 0 && idx < enabled.Length && enabled[idx] != enable)
            {
                enabled[idx] = enable;
                ChangeLevelSilently();
            }
        }

        // Oscilloscope triggers : when the phase of the carrier wraps around, the closest one to
        // the center of the frame (same as the other chips).
        private void UpdateTriggers(double time)
        {
            for (int i = 0; i < NumFmChannels; i++)
            {
                var phase = opll.GetCarrierPhase(i);
                if (phase < lastPhase[i])
                {
                    var newTrigger = (int)CyclesToSamples((int)time);
                    if (triggers[i] < 0 || Math.Abs(triggerMid - newTrigger) < Math.Abs(triggerMid - triggers[i]))
                        triggers[i] = newTrigger;
                }
                lastPhase[i] = phase;
            }
        }

        public override void ResetTriggers()
        {
            for (int i = 0; i < triggers.Length; i++)
                triggers[i] = TriggerHold;
        }

        public override int GetChannelTrigger(int idx)
        {
            return idx < triggers.Length ? triggers[idx] : TriggerNone;
        }

        // Register viewer, ages saturate at 255.
        public void GetRegisterValues(byte[] outRegs, byte[] outAges)
        {
            Array.Copy(regs, outRegs, regs.Length);
            Array.Copy(ages, outAges, ages.Length);

            for (int i = 0; i < ages.Length; i++)
            {
                if (ages[i] < 255)
                    ages[i]++;
            }
        }
    }
}
