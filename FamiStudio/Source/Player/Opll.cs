using System;
using System.Numerics;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : Yamaha YM2413 (OPLL) core, all 9 FM channels and the 5 drums.
    //
    // C# port of "emu2413" v1.7.1 (https://github.com/digital-sound-antiques/emu2413),
    // Copyright (C) 2001-2026 Mitsutaka Okazaki, MIT license.
    //
    // NesSndEmu already contains an older emu2413 for the VRC7, but it only gives access to
    // 6 channels, and it can't be rebuilt here. This one was compared, sample by sample, with
    // Nuked-OPLL (Nuke.YKT's core, made from the die shots of the chip), and corrected until
    // both gave the same numbers : the 15 instruments, the 9 channels, the 5 drums and a whole
    // song are identical. What had to change :
    //
    // - Instruments : emu2413 has a set made by ear, on purpose. These are the ones of the chip.
    // - Envelopes : timing of the steps, damping of the previous note, order of the changes.
    // - Noise : it was inverted, and the snare drum takes it 3 steps after the hi-hat.
    // - Hi-hat, snare drum and cymbal share their phases, each one at the moment the chip does.
    // - Key scale level : the chip adds the values of a 16-entry ROM with full precision.
    //   emu2413 rounds twice, custom patches with KSL were up to 9 dB off.
    // - The DAC has 9 bits and has no zero, 0 is output as +1. It is what gives the YM2413 its
    //   grainy fade outs.
    // - Half sine : the flat half of the wave is -1, not 0 (the sign bit is still applied).
    //
    // Nothing was copied from Nuked-OPLL (GPL), it's only used to test this one.
    // ------------------------------------------------------------------------------------
    public class Opll
    {
        public const int ClockRate    = 3579545;
        public const int ClockDivider = 72; // Master clocks per sample, about 49716 Hz.

        public const int NumFmChannels = 9;
        public const int NumOutputs    = 14; // 9 FM channels, then BD, HH, SD, TOM, CYM.

        // Index of the drums in the outputs.
        public const int OutBassDrum = 9;
        public const int OutHiHat    = 10;
        public const int OutSnare    = 11;
        public const int OutTom      = 12;
        public const int OutCymbal   = 13;

        private const int EgMute  = 127;
        private const int EgOff   = 124; // From here the chip treats the operator as finished.
        private const int DampRate = 12;

        private const int SlotBD1 = 12;
        private const int SlotHH  = 14;
        private const int SlotSD  = 15;
        private const int SlotTom = 16;
        private const int SlotCym = 17;

        private const int StateAttack  = 0;
        private const int StateDecay   = 1;
        private const int StateSustain = 2;
        private const int StateRelease = 3;

        private const int UpdateWS  = 1;
        private const int UpdateTLL = 2;
        private const int UpdateRKS = 4;
        private const int UpdateAll = 255;

        // The 15 instruments and the 3 drum patches of the YM2413, read from photos of its ROM
        // (https://siliconpr0n.org/archive/doku.php?id=vendor:yamaha:opl2).
        public static readonly byte[][] RomPatches =
        {
            new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, // Custom.
            new byte[] { 0x71, 0x61, 0x1e, 0x17, 0xd0, 0x78, 0x00, 0x17 }, // Violin
            new byte[] { 0x13, 0x41, 0x1a, 0x0d, 0xd8, 0xf7, 0x23, 0x13 }, // Guitar
            new byte[] { 0x13, 0x01, 0x99, 0x00, 0xf2, 0xc4, 0x11, 0x23 }, // Piano
            new byte[] { 0x31, 0x61, 0x0e, 0x07, 0xa8, 0x64, 0x70, 0x27 }, // Flute
            new byte[] { 0x32, 0x21, 0x1e, 0x06, 0xe0, 0x76, 0x00, 0x28 }, // Clarinet
            new byte[] { 0x31, 0x22, 0x16, 0x05, 0xe0, 0x71, 0x00, 0x18 }, // Oboe
            new byte[] { 0x21, 0x61, 0x1d, 0x07, 0x82, 0x81, 0x10, 0x07 }, // Trumpet
            new byte[] { 0x23, 0x21, 0x2d, 0x14, 0xa2, 0x72, 0x00, 0x07 }, // Organ
            new byte[] { 0x61, 0x61, 0x1b, 0x06, 0x64, 0x65, 0x10, 0x17 }, // Horn
            new byte[] { 0x41, 0x61, 0x0b, 0x18, 0x85, 0xf7, 0x71, 0x07 }, // Synthesizer
            new byte[] { 0x13, 0x01, 0x83, 0x11, 0xfa, 0xe4, 0x10, 0x04 }, // Harpsichord
            new byte[] { 0x17, 0xc1, 0x24, 0x07, 0xf8, 0xf8, 0x22, 0x12 }, // Vibraphone
            new byte[] { 0x61, 0x50, 0x0c, 0x05, 0xc2, 0xf5, 0x20, 0x42 }, // Synth bass
            new byte[] { 0x01, 0x01, 0x55, 0x03, 0xc9, 0x95, 0x03, 0x02 }, // Acoustic bass
            new byte[] { 0x61, 0x41, 0x89, 0x03, 0xf1, 0xe4, 0x40, 0x13 }, // Electric guitar
            new byte[] { 0x01, 0x01, 0x18, 0x0f, 0xdf, 0xf8, 0x6a, 0x6d }, // Bass drum
            new byte[] { 0x01, 0x01, 0x00, 0x00, 0xc8, 0xd8, 0xa7, 0x48 }, // Hi-hat (M), snare drum (C)
            new byte[] { 0x05, 0x01, 0x00, 0x00, 0xf8, 0xaa, 0x59, 0x55 }, // Tom-tom (M), top cymbal (C)
        };

        private class Patch
        {
            public int TL, FB, EG, ML, AR, DR, SL, RR, KR, KL, AM, PM, WS;
        }

        private class Slot
        {
            public int Type; // Bit 0 : carrier. Bit 1 : single operator (drums).
            public Patch Patch;
            public int Output0;
            public int Output1;
            public int[] WaveTable;
            public int PgPhase;
            public int PgOut;
            public int BlkFnum;
            public int Fnum;
            public int Blk;
            public int EgState;
            public int Volume;
            public bool KeyFlag;
            public bool SusFlag;
            public int Tll;
            public int Rks;
            public int EgOut;
            public int UpdateRequests;
        }

        // ------------------------------------------------------------------------
        // Tables.
        // ------------------------------------------------------------------------

        private static readonly int[]   ExpTable = new int[256];
        private static readonly int[]   FullSin  = new int[1024];
        private static readonly int[]   HalfSin  = new int[1024];
        private static readonly byte[]  AmTable  = new byte[210];
        private static readonly int[,]  KslTable = new int[128, 4];
        private static readonly int[]   Multiplier = { 1, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 20, 24, 24, 30, 30 };
        private static readonly int[]   KslRom = { 0, 32, 40, 45, 48, 51, 53, 55, 56, 58, 59, 60, 61, 62, 63, 64 };
        private static readonly sbyte[] VibratoShape = { 0, 1, 2, 1, 0, -1, -2, -1 };

        // Which of the 4 values of the envelope timer get the bigger step, for the 4 fractions of a rate.
        private static readonly bool[,] EgFastSteps =
        {
            { false, false, false, false },
            { true,  false, false, false },
            { true,  false, true,  false },
            { true,  true,  true,  false },
        };

        static Opll()
        {
            for (int i = 0; i < 256; i++)
                ExpTable[i] = (int)Math.Round((Math.Pow(2.0, i / 256.0) - 1.0) * 1024.0);

            for (int i = 0; i < 1024; i++)
            {
                var q = (i & 0x100) != 0 ? 255 - (i & 0xff) : i & 0xff;
                var s = (int)Math.Round(-Math.Log2(Math.Sin((q + 0.5) * Math.PI / 512.0)) * 256.0);
                FullSin[i] = i >= 512 ? 0x8000 | s : s;
                HalfSin[i] = i >= 512 ? 0x8fff : s; // The sign is still applied, it's -1, not 0.
            }

            // Triangle, 0 to 13 and back.
            for (int i = 0; i < AmTable.Length; i++)
                AmTable[i] = (byte)(i < 107 ? Math.Min(13, i / 8) : 12 - (i - 107) / 8);

            for (int i = 0; i < 128; i++)
            {
                var ksl = Math.Max(0, 2 * (KslRom[i & 15] - 8 * (8 - (i >> 4))));
                for (int j = 1; j < 4; j++)
                    KslTable[i, j] = ksl >> (3 - j);
            }
        }

        // ------------------------------------------------------------------------
        // State.
        // ------------------------------------------------------------------------

        private readonly Patch[] patches = new Patch[19 * 2];
        private readonly Slot[]  slots = new Slot[18];
        private readonly int[]   patchNumber = new int[9];
        private readonly byte[]  regs = new byte[0x40];
        private readonly int[]   outputs = new int[NumOutputs];

        private int  slotKeyStatus;
        private int  lateModulators;
        private bool rhythmMode;
        private uint egCounter;
        private uint pmPhase;
        private uint lastPmPhase;
        private uint amPhase;
        private int  lfoAm;
        private int  lastLfoAm;
        private int  lastCymPhase;
        private uint noise;
        private int  testFlag;

        public byte[] Registers => regs;
        public int[]  Outputs => outputs;
        public bool   RhythmMode => rhythmMode;

        // Phase of the carrier of a FM channel, for the oscilloscope.
        public int GetCarrierPhase(int channel) => slots[channel * 2 + 1].PgPhase;

        // Output of a silent channel, not 0 (see "Dac").
        public const int IdleFm   = -16;
        public const int IdleDrum = -32;

        public Opll()
        {
            for (int i = 0; i < patches.Length; i++)
                patches[i] = new Patch();
            for (int i = 0; i < slots.Length; i++)
                slots[i] = new Slot();

            Reset();
        }

        public void Reset()
        {
            Array.Clear(regs, 0, regs.Length);

            slotKeyStatus = 0;
            lateModulators = 0;
            rhythmMode = false;
            egCounter = 0;
            pmPhase = 0;
            lastPmPhase = 0;
            amPhase = 0;
            lfoAm = 0;
            lastLfoAm = 0;
            lastCymPhase = 0;
            noise = 1;
            testFlag = 0;

            for (int i = 0; i < 19; i++)
                SetPatchData(i, RomPatches[i]);

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new Slot();
                slots[i].Type = i & 1;
                slots[i].EgState = StateRelease;
                slots[i].EgOut = EgMute;
                slots[i].WaveTable = FullSin;
            }

            for (int i = 0; i < 9; i++)
                SetPatch(i, 0);

            for (int i = 0; i < 0x40; i++)
                WriteRegister(i, 0);

            UpdateLateModulators();

            for (int i = 0; i < NumOutputs; i++)
                outputs[i] = i < NumFmChannels ? IdleFm : IdleDrum;
        }

        private void SetPatchData(int idx, byte[] d)
        {
            var m = patches[idx * 2 + 0];
            var c = patches[idx * 2 + 1];

            for (int i = 0; i < 8; i++)
                SetPatchRegister(m, c, i, d[i]);
        }

        private static void SetPatchRegister(Patch m, Patch c, int reg, int data)
        {
            var p = (reg & 1) == 0 ? m : c;

            switch (reg)
            {
                case 0:
                case 1:
                    p.AM = (data >> 7) & 1;
                    p.PM = (data >> 6) & 1;
                    p.EG = (data >> 5) & 1;
                    p.KR = (data >> 4) & 1;
                    p.ML = data & 15;
                    break;
                case 2:
                    m.KL = (data >> 6) & 3;
                    m.TL = data & 63;
                    break;
                case 3:
                    c.KL = (data >> 6) & 3;
                    c.WS = (data >> 4) & 1;
                    m.WS = (data >> 3) & 1;
                    m.FB = data & 7;
                    break;
                case 4:
                case 5:
                    p.AR = (data >> 4) & 15;
                    p.DR = data & 15;
                    break;
                case 6:
                case 7:
                    p.SL = (data >> 4) & 15;
                    p.RR = data & 15;
                    break;
            }
        }

        // ------------------------------------------------------------------------
        // Registers.
        // ------------------------------------------------------------------------

        public void WriteRegister(int reg, int data)
        {
            if (reg < 0 || reg >= 0x40)
                return;

            // Mirrors.
            if ((reg >= 0x19 && reg <= 0x1f) || (reg >= 0x29 && reg <= 0x2f) || (reg >= 0x39 && reg <= 0x3f))
                reg -= 9;

            data &= 0xff;
            regs[reg] = (byte)data;

            if (reg <= 0x07)
            {
                SetPatchRegister(patches[0], patches[1], reg, data);

                for (int i = 0; i < 9; i++)
                {
                    if (patchNumber[i] == 0)
                    {
                        var m = slots[i * 2 + 0];
                        var c = slots[i * 2 + 1];

                        switch (reg)
                        {
                            case 0: m.UpdateRequests |= UpdateRKS; break;
                            case 1: c.UpdateRequests |= UpdateRKS; break;
                            case 2: m.UpdateRequests |= UpdateTLL; break;
                            case 3: m.UpdateRequests |= UpdateWS; c.UpdateRequests |= UpdateWS | UpdateTLL; break;
                        }
                    }
                }
            }
            else if (reg == 0x0e)
            {
                UpdateRhythmMode();
                UpdateKeyStatus();
            }
            else if (reg == 0x0f)
            {
                testFlag = data;
            }
            else if (reg >= 0x10 && reg <= 0x18)
            {
                var ch = reg - 0x10;
                SetFnumber(ch, data | ((regs[0x20 + ch] & 1) << 8), FirstSlot(ch));
            }
            else if (reg >= 0x20 && reg <= 0x28)
            {
                var ch = reg - 0x20;
                SetFnumber(ch, ((data & 1) << 8) | regs[0x10 + ch], FirstSlot(ch));
                SetBlock(ch, (data >> 1) & 7, FirstSlot(ch));
                SetSustain(ch, ((data >> 5) & 1) != 0);
                UpdateKeyStatus();
            }
            else if (reg >= 0x30 && reg <= 0x38)
            {
                var ch = reg - 0x30;

                if ((regs[0x0e] & 0x20) != 0 && reg >= 0x36)
                {
                    if (reg == 0x37)
                        SetSlotVolume(slots[SlotHH], ((data >> 4) & 15) << 2);
                    else if (reg == 0x38)
                        SetSlotVolume(slots[SlotTom], ((data >> 4) & 15) << 2);
                }
                else
                {
                    SetPatch(ch, (data >> 4) & 15, FirstSlot(ch));
                }

                SetSlotVolume(slots[ch * 2 + 1], (data & 15) << 2);
            }
        }

        // The chip computes the 18 operators in turns, and reads the registers of each channel in its own turn. For
        // the first 3 channels, the modulator has already had its turn : it sees every change one sample later.
        private int FirstSlot(int ch)
        {
            if (ch >= 3)
                return 0;

            lateModulators |= 1 << ch;
            return 1;
        }

        private void UpdateLateModulators()
        {
            for (int ch = 0; ch < 3; ch++)
            {
                if ((lateModulators & (1 << ch)) == 0)
                    continue;

                SetFnumber(ch, regs[0x10 + ch] | ((regs[0x20 + ch] & 1) << 8), 0, 0);
                SetBlock(ch, (regs[0x20 + ch] >> 1) & 7, 0, 0);
                if (slots[ch * 2].Patch != patches[(regs[0x30 + ch] >> 4) * 2])
                    SetPatch(ch, regs[0x30 + ch] >> 4, 0, 0);
            }

            lateModulators = 0;
            UpdateKeyStatus();
        }

        private void SetPatch(int ch, int num, int first = 0, int last = 1)
        {
            patchNumber[ch] = num;

            for (int i = first; i <= last; i++)
            {
                var s = slots[ch * 2 + i];
                s.Patch = patches[num * 2 + i];
                s.UpdateRequests |= UpdateAll;
            }
        }

        private static void SetSlotVolume(Slot slot, int volume)
        {
            slot.Volume = volume;
            slot.UpdateRequests |= UpdateTLL;
        }

        private void SetSustain(int ch, bool sus)
        {
            slots[ch * 2 + 0].SusFlag = sus;
            slots[ch * 2 + 1].SusFlag = sus;
        }

        private void SetFnumber(int ch, int fnum, int first = 0, int last = 1)
        {
            for (int i = first; i <= last; i++)
            {
                var s = slots[ch * 2 + i];
                s.Fnum = fnum;
                s.BlkFnum = (s.BlkFnum & 0xe00) | (fnum & 0x1ff);
                s.UpdateRequests |= UpdateRKS | UpdateTLL;
            }
        }

        private void SetBlock(int ch, int blk, int first = 0, int last = 1)
        {
            for (int i = first; i <= last; i++)
            {
                var s = slots[ch * 2 + i];
                s.Blk = blk;
                s.BlkFnum = (blk << 9) | (s.BlkFnum & 0x1ff);
                s.UpdateRequests |= UpdateRKS | UpdateTLL;
            }
        }

        private void UpdateRhythmMode()
        {
            var newMode = (regs[0x0e] & 0x20) != 0;

            if (rhythmMode == newMode)
                return;

            rhythmMode = newMode;

            if (newMode)
            {
                slots[SlotHH].Type  = 3;
                slots[SlotSD].Type  = 3;
                slots[SlotTom].Type = 3;
                slots[SlotCym].Type = 3;
                SetPatch(6, 16);
                SetPatch(7, 17);
                SetPatch(8, 18);
                SetSlotVolume(slots[SlotHH],  ((regs[0x37] >> 4) & 15) << 2);
                SetSlotVolume(slots[SlotTom], ((regs[0x38] >> 4) & 15) << 2);
            }
            else
            {
                slots[SlotHH].Type  = 0;
                slots[SlotSD].Type  = 1;
                slots[SlotTom].Type = 0;
                slots[SlotCym].Type = 1;
                SetPatch(6, regs[0x36] >> 4);
                SetPatch(7, regs[0x37] >> 4);
                SetPatch(8, regs[0x38] >> 4);
            }
        }

        private void UpdateKeyStatus()
        {
            var r14 = regs[0x0e];
            var status = 0;

            for (int ch = 0; ch < 9; ch++)
            {
                if ((regs[0x20 + ch] & 0x10) != 0)
                    status |= 3 << (ch * 2);
            }

            if ((r14 & 0x20) != 0)
            {
                if ((r14 & 0x10) != 0) status |= 3 << SlotBD1;
                if ((r14 & 0x01) != 0) status |= 1 << SlotHH;
                if ((r14 & 0x08) != 0) status |= 1 << SlotSD;
                if ((r14 & 0x04) != 0) status |= 1 << SlotTom;
                if ((r14 & 0x02) != 0) status |= 1 << SlotCym;
            }

            for (int ch = 0; ch < 3; ch++)
            {
                if ((lateModulators & (1 << ch)) != 0)
                    status = (status & ~(1 << (ch * 2))) | (slotKeyStatus & (1 << (ch * 2)));
            }

            var changed = slotKeyStatus ^ status;

            for (int i = 0; changed != 0 && i < 18; i++)
            {
                if (((changed >> i) & 1) == 0)
                    continue;

                var s = slots[i];

                if (((status >> i) & 1) != 0)
                {
                    s.KeyFlag = true;
                    s.EgState = StateRelease; // Until the previous note is muted.
                }
                else
                {
                    s.KeyFlag = false;
                }
            }

            slotKeyStatus = status;
        }

        // ------------------------------------------------------------------------
        // Synthesis.
        // ------------------------------------------------------------------------

        // The envelope rate, 0 to 15, before the key scaling.
        private static int GetRate(Slot slot, bool carrier, bool start)
        {
            if (slot.KeyFlag)
            {
                // A new note first mutes the previous one, quickly.
                if (slot.EgState == StateRelease && !start)
                    return DampRate;
            }
            else
            {
                // Modulators keep their level when the note is released.
                if (slot.Type == 0)
                    return 0;
                if (carrier && !slot.SusFlag && slot.Patch.EG == 0)
                    return 7;
            }

            switch (start ? StateAttack : slot.EgState)
            {
                case StateAttack:  return slot.Patch.AR;
                case StateDecay:   return slot.Patch.DR;
                case StateSustain: return slot.Patch.EG != 0 ? 0 : slot.Patch.RR;
                default:           return slot.SusFlag ? 5 : slot.Patch.RR;
            }
        }

        private static void CommitSlotUpdate(Slot slot)
        {
            var req = slot.UpdateRequests;

            if ((req & UpdateWS) != 0)
                slot.WaveTable = slot.Patch.WS != 0 ? HalfSin : FullSin;

            if ((req & UpdateTLL) != 0)
                slot.Tll = KslTable[slot.BlkFnum >> 5, slot.Patch.KL] + (((slot.Type & 1) == 0 ? slot.Patch.TL : slot.Volume) << 1);

            if ((req & UpdateRKS) != 0)
                slot.Rks = slot.Patch.KR != 0 ? slot.BlkFnum >> 8 : slot.BlkFnum >> 10;

            slot.UpdateRequests = 0;
        }

        // The timer of the envelopes advances once every 4 samples. The slow rates look for its lowest bit set : the
        // lower the rate, the higher (and rarer) the bit. The timing was checked against the real chip's logic.
        private void CalcEnvelope(int idx, Slot slot, Slot buddy, uint counter)
        {
            var level   = slot.EgOut;
            var carrier = (idx & 1) != 0;

            if (level == EgMute && !slot.KeyFlag && slot.EgState == StateRelease)
                return;

            var off   = level >= EgOff;
            var start = off && slot.KeyFlag && slot.EgState == StateRelease;
            var rate  = GetRate(slot, carrier, start);
            var hi    = Math.Min(15, rate + (slot.Rks >> 2));
            var lo    = slot.Rks & 3;
            var timer = (counter >> 2) & 0x3ffff;
            var fast  = EgFastSteps[lo, timer & 3];
            var slow  = false;

            if (hi < 12 && rate != 0 && timer != 0)
            {
                switch (hi + BitOperations.TrailingZeroCount(timer))
                {
                    case 11: slow = true; break;
                    case 12: slow = (lo & 2) != 0; break;
                    case 13: slow = (lo & 1) != 0; break;
                }
            }

            if (start)
            {
                // The attack starts as soon as the previous note is muted.
                slot.EgState = StateAttack;
                if (hi == 15)
                    slot.EgOut = 0;

                // The carrier resets the phase of both operators.
                if ((slot.Type & 1) != 0)
                {
                    slot.PgPhase = 0;
                    if (buddy != null)
                        buddy.PgPhase = 0;
                }

                return;
            }

            var state = slot.EgState;

            if (state == StateAttack)
            {
                var step = hi < 12 ? (slow ? 1 : 0) : hi - 11 + (fast ? 1 : 0);

                if (level != 0 && hi != 15 && step > 0 && slot.KeyFlag)
                    slot.EgOut = level - (level >> (5 - step)) - 1;
                if (level == 0)
                    slot.EgState = StateDecay;
            }
            else if (off)
            {
                slot.EgOut = EgMute;
            }
            else if (state != StateDecay || (level >> 3) != slot.Patch.SL)
            {
                // The last operator is computed when the counter has already advanced.
                var time = (idx == 17 ? counter + 1 : counter) & 3;

                switch (hi)
                {
                    case 15: slot.EgOut = level + 2; break;
                    case 14: slot.EgOut = level + (fast ? 2 : 1); break;
                    case 13: if (fast || (time & 1) != 0) slot.EgOut = level + 1; break;
                    case 12: if (time == 3 || fast && time == 1) slot.EgOut = level + 1; break;
                    default: if (time == 3 && slow) slot.EgOut = level + 1; break;
                }
            }

            // The changes of state look at the level before this step.
            if (state == StateDecay && (level >> 3) == slot.Patch.SL)
                slot.EgState = StateSustain;
            if (!slot.KeyFlag)
                slot.EgState = StateRelease;
        }

        private static void CalcPhase(Slot slot, uint pmPhase, bool reset)
        {
            var pm = 0;

            if (slot.Patch.PM != 0)
            {
                // About 14 cents, computed from the 3 upper bits of the f-number.
                var depth = (slot.Fnum >> 6) & 7;
                var shape = VibratoShape[(pmPhase >> 10) & 7];
                pm = Math.Abs(shape) == 2 ? depth : Math.Abs(shape) == 1 ? depth >> 1 : 0;
                if (shape < 0)
                    pm = -pm;
            }

            if (reset)
                slot.PgPhase = 0;

            slot.PgPhase += (((((slot.Fnum & 0x1ff) * 2 + pm) << slot.Blk) >> 1) * Multiplier[slot.Patch.ML]) >> 1;
            slot.PgPhase &= 0x7ffff;
            slot.PgOut = slot.PgPhase >> 9;
        }

        private static int ToLinear(int logSin, Slot slot, int am)
        {
            if (slot.EgOut == EgMute)
                return 0;

            var i = logSin + (Math.Min(EgMute, slot.EgOut + slot.Tll + am) << 4);
            var res = (ExpTable[(i & 0xff) ^ 0xff] + 1024) >> ((i & 0x7f00) >> 8);

            return ((i & 0x8000) != 0 ? ~res : res) << 1;
        }

        // The DAC only has 9 bits, and has no zero : ..., -2, -1, 1, 2, ... The chip has 2 output pins, one for the FM
        // channels and one for the drums. The one that is not in use still follows the sign of the wave, which adds
        // another step once both are mixed.
        private static int Dac(int x)
        {
            x >>= 4;
            return x >= 0 ? x + 2 : x - 1;
        }

        private int CalcFm(int ch, int am)
        {
            var m = slots[ch * 2 + 0];
            var c = slots[ch * 2 + 1];

            var fb = m.Patch.FB > 0 ? (m.Output1 + m.Output0) >> (9 - m.Patch.FB) : 0;
            m.Output1 = m.Output0;
            m.Output0 = ToLinear(m.WaveTable[(m.PgOut + fb) & 0x3ff], m, m.Patch.AM != 0 ? am : 0);

            c.Output1 = c.Output0;
            c.Output0 = ToLinear(c.WaveTable[(c.PgOut + 2 * (m.Output0 >> 1)) & 0x3ff], c, c.Patch.AM != 0 ? am : 0);

            return c.Output0;
        }

        private static bool Metal(int hh, int cym)
        {
            return ((((hh >> 2) ^ (hh >> 7)) | ((hh >> 3) ^ (cym >> 5)) | ((cym >> 3) ^ (cym >> 5))) & 1) != 0;
        }

        private void UpdateNoise(int cycles)
        {
            for (int i = 0; i < cycles; i++)
            {
                if ((noise & 1) != 0)
                    noise ^= 0x800200;
                noise >>= 1;
            }
        }

        // Generates one sample (72 master clocks), each channel is available in "Outputs". The drums
        // are twice as loud as the FM channels, the chip outputs them twice per sample.
        public void Clock()
        {
            // The chip plays the phase and level of the previous step, but with the current volume, feedback and waveform.
            foreach (var slot in slots)
            {
                if (slot.UpdateRequests != 0)
                    CommitSlotUpdate(slot);
            }

            for (int i = 0; i < 6; i++)
                outputs[i] = -Dac(CalcFm(i, lfoAm)) * 8;

            if (!rhythmMode)
            {
                outputs[6] = -Dac(CalcFm(6, lastLfoAm)) * 8;
                UpdateNoise(14);
                outputs[7] = -Dac(CalcFm(7, lastLfoAm)) * 8;
                UpdateNoise(2);
                outputs[8] = -Dac(CalcFm(8, lastLfoAm)) * 8;
                UpdateNoise(2);

                for (int i = OutBassDrum; i <= OutCymbal; i++)
                    outputs[i] = IdleDrum;
            }
            else
            {
                outputs[6] = IdleFm;
                outputs[7] = IdleFm;
                outputs[8] = IdleFm;

                outputs[OutBassDrum] = -Dac(CalcFm(6, lastLfoAm)) * 16;
                UpdateNoise(14);

                // Metallic noise of the hi-hat and cymbal.
                var hh = slots[SlotHH].PgOut;
                var n = (noise & 1) == 0;
                var s = slots[SlotHH];
                outputs[OutHiHat] = -Dac(ToLinear(s.WaveTable[Metal(hh, lastCymPhase) ? (n ? 0x2d0 : 0x234) : (n ? 0x34 : 0xd0)], s, 0)) * 16;
                UpdateNoise(3);

                n = (noise & 1) == 0;
                s = slots[SlotSD]; // Phase of the hi-hat.
                outputs[OutSnare] = -Dac(ToLinear(s.WaveTable[(hh & 0x100) != 0 ? (n ? 0x300 : 0x200) : (n ? 0 : 0x100)], s, 0)) * 16;

                s = slots[SlotTom];
                outputs[OutTom] = -Dac(ToLinear(s.WaveTable[s.PgOut], s, 0)) * 16;

                s = slots[SlotCym];
                outputs[OutCymbal] = -Dac(ToLinear(s.WaveTable[Metal(hh, s.PgOut) ? 0x300 : 0x100], s, 0)) * 16;
                UpdateNoise(1);
            }

            // LFOs.
            if ((testFlag & 2) != 0)
            {
                pmPhase = 0;
                amPhase = 0;
            }
            else
            {
                pmPhase += (testFlag & 8) != 0 ? 1024u : 1u;
                amPhase += (testFlag & 8) != 0 ? 64u : 1u;
            }

            // The last 3 channels (and the drums) are computed late in the sample, they still see the previous values.
            var latePm = lastPmPhase;

            lastLfoAm = lfoAm;
            lfoAm = AmTable[(amPhase >> 6) % AmTable.Length];
            lastPmPhase = pmPhase;

            lastCymPhase = slots[SlotCym].PgOut; // The hi-hat is computed before the cymbal, it sees its previous phase.
            egCounter++;

            for (int i = 0; i < 18; i++)
            {
                var slot  = slots[i];
                var buddy = slot.Type == 0 ? slots[i + 1] : slot.Type == 1 ? slots[i - 1] : null;

                CalcEnvelope(i, slot, buddy, i < SlotBD1 ? egCounter : egCounter - 1);
                CalcPhase(slot, i < SlotBD1 ? pmPhase : latePm, (testFlag & 4) != 0);
            }

            if (lateModulators != 0)
                UpdateLateModulators();
        }
    }
}
