using System;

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
    // Nuked-OPLL (Nuke.YKT's core, made from the die shots of the chip), and corrected where
    // emu2413 was different from the silicon :
    //
    // - Key scale level : the chip adds the values of a 16-entry ROM with full precision.
    //   emu2413 rounds twice, custom patches with KSL were up to 9 dB off.
    // - The DAC has 9 bits and has no zero, 0 is output as +1. It is what gives the YM2413 its
    //   grainy fade outs.
    // - Half sine : the flat half of the wave is -1, not 0 (the sign bit is still applied).
    // - The snare drum uses the phase of the hi-hat operator, not its own.
    // - The phase of the hi-hat and top cymbal are reset at key on, like all the operators.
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
        private const int EgMax   = 123;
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
        private const int StateDamp    = 4;

        private const int UpdateWS  = 1;
        private const int UpdateTLL = 2;
        private const int UpdateRKS = 4;
        private const int UpdateEG  = 8;
        private const int UpdateAll = 255;

        // The 15 instruments and the 3 drum patches of the YM2413 (dumped from the chip).
        public static readonly byte[][] RomPatches =
        {
            new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }, // Custom.
            new byte[] { 0x71, 0x61, 0x1e, 0x17, 0xd0, 0x78, 0x00, 0x17 }, // Violin
            new byte[] { 0x13, 0x41, 0x1a, 0x0d, 0xd8, 0xf7, 0x23, 0x13 }, // Guitar
            new byte[] { 0x13, 0x01, 0x99, 0x00, 0xf2, 0xc4, 0x21, 0x23 }, // Piano
            new byte[] { 0x11, 0x61, 0x0e, 0x07, 0x8d, 0x64, 0x70, 0x27 }, // Flute
            new byte[] { 0x32, 0x21, 0x1e, 0x06, 0xe1, 0x76, 0x01, 0x28 }, // Clarinet
            new byte[] { 0x31, 0x22, 0x16, 0x05, 0xe0, 0x71, 0x00, 0x18 }, // Oboe
            new byte[] { 0x21, 0x61, 0x1d, 0x07, 0x82, 0x81, 0x11, 0x07 }, // Trumpet
            new byte[] { 0x33, 0x21, 0x2d, 0x13, 0xb0, 0x70, 0x00, 0x07 }, // Organ
            new byte[] { 0x61, 0x61, 0x1b, 0x06, 0x64, 0x65, 0x10, 0x17 }, // Horn
            new byte[] { 0x41, 0x61, 0x0b, 0x18, 0x85, 0xf0, 0x81, 0x07 }, // Synthesizer
            new byte[] { 0x33, 0x01, 0x83, 0x11, 0xea, 0xef, 0x10, 0x04 }, // Harpsichord
            new byte[] { 0x17, 0xc1, 0x24, 0x07, 0xf8, 0xf8, 0x22, 0x12 }, // Vibraphone
            new byte[] { 0x61, 0x50, 0x0c, 0x05, 0xd2, 0xf5, 0x40, 0x42 }, // Synth bass
            new byte[] { 0x01, 0x01, 0x55, 0x03, 0xe9, 0x90, 0x03, 0x02 }, // Acoustic bass
            new byte[] { 0x41, 0x41, 0x89, 0x03, 0xf1, 0xe4, 0xc0, 0x13 }, // Electric guitar
            new byte[] { 0x01, 0x01, 0x18, 0x0f, 0xdf, 0xf8, 0x6a, 0x6d }, // Bass drum
            new byte[] { 0x01, 0x01, 0x00, 0x00, 0xc8, 0xd8, 0xa7, 0x68 }, // Hi-hat (M), snare drum (C)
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
            public int EgRateH;
            public int EgRateL;
            public int EgShift;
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

        private static readonly byte[,] EgSteps =
        {
            { 0, 1, 0, 1, 0, 1, 0, 1 },
            { 0, 1, 0, 1, 1, 1, 0, 1 },
            { 0, 1, 1, 1, 0, 1, 1, 1 },
            { 0, 1, 1, 1, 1, 1, 1, 1 },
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
        private bool rhythmMode;
        private uint egCounter;
        private uint pmPhase;
        private uint amPhase;
        private int  lfoAm;
        private uint noise;
        private bool shortNoise;
        private int  testFlag;

        public byte[] Registers => regs;
        public int[]  Outputs => outputs;
        public bool   RhythmMode => rhythmMode;

        // Phase of the carrier of a FM channel, for the oscilloscope.
        public int GetCarrierPhase(int channel) => slots[channel * 2 + 1].PgPhase;

        // Output of a silent channel, not 0 (see "Dac").
        public const int IdleFm   = -8;
        public const int IdleDrum = 16;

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
            rhythmMode = false;
            egCounter = 0;
            pmPhase = 0;
            amPhase = 0;
            lfoAm = 0;
            noise = 1;
            shortNoise = false;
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
                            case 0: m.UpdateRequests |= UpdateRKS | UpdateEG; break;
                            case 1: c.UpdateRequests |= UpdateRKS | UpdateEG; break;
                            case 2: m.UpdateRequests |= UpdateTLL; break;
                            case 3: m.UpdateRequests |= UpdateWS; c.UpdateRequests |= UpdateWS | UpdateTLL; break;
                            case 4:
                            case 6: m.UpdateRequests |= UpdateEG; break;
                            case 5:
                            case 7: c.UpdateRequests |= UpdateEG; break;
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
                SetFnumber(ch, data | ((regs[0x20 + ch] & 1) << 8));
            }
            else if (reg >= 0x20 && reg <= 0x28)
            {
                var ch = reg - 0x20;
                SetFnumber(ch, ((data & 1) << 8) | regs[0x10 + ch]);
                SetBlock(ch, (data >> 1) & 7);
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
                    SetPatch(ch, (data >> 4) & 15);
                }

                SetSlotVolume(slots[ch * 2 + 1], (data & 15) << 2);
            }
        }

        private void SetPatch(int ch, int num)
        {
            var m = slots[ch * 2 + 0];
            var c = slots[ch * 2 + 1];

            patchNumber[ch] = num;
            m.Patch = patches[num * 2 + 0];
            c.Patch = patches[num * 2 + 1];
            m.UpdateRequests |= UpdateAll;
            c.UpdateRequests |= UpdateAll;
        }

        private static void SetSlotVolume(Slot slot, int volume)
        {
            slot.Volume = volume;
            slot.UpdateRequests |= UpdateTLL;
        }

        private void SetSustain(int ch, bool sus)
        {
            var m = slots[ch * 2 + 0];
            var c = slots[ch * 2 + 1];

            c.SusFlag = sus;
            c.UpdateRequests |= UpdateEG;

            if ((m.Type & 1) != 0)
            {
                m.SusFlag = sus;
                m.UpdateRequests |= UpdateEG;
            }
        }

        private void SetFnumber(int ch, int fnum)
        {
            for (int i = 0; i < 2; i++)
            {
                var s = slots[ch * 2 + i];
                s.Fnum = fnum;
                s.BlkFnum = (s.BlkFnum & 0xe00) | (fnum & 0x1ff);
                s.UpdateRequests |= UpdateEG | UpdateRKS | UpdateTLL;
            }
        }

        private void SetBlock(int ch, int blk)
        {
            for (int i = 0; i < 2; i++)
            {
                var s = slots[ch * 2 + i];
                s.Blk = blk;
                s.BlkFnum = (blk << 9) | (s.BlkFnum & 0x1ff);
                s.UpdateRequests |= UpdateEG | UpdateRKS | UpdateTLL;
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

            var changed = slotKeyStatus ^ status;

            for (int i = 0; changed != 0 && i < 18; i++)
            {
                if (((changed >> i) & 1) == 0)
                    continue;

                var s = slots[i];

                if (((status >> i) & 1) != 0)
                {
                    s.KeyFlag = true;
                    s.EgState = StateDamp;
                    s.UpdateRequests |= UpdateEG;
                }
                else
                {
                    s.KeyFlag = false;
                    if ((s.Type & 1) != 0)
                    {
                        s.EgState = StateRelease;
                        s.UpdateRequests |= UpdateEG;
                    }
                }
            }

            slotKeyStatus = status;
        }

        // ------------------------------------------------------------------------
        // Synthesis.
        // ------------------------------------------------------------------------

        private static int GetParameterRate(Slot slot)
        {
            if ((slot.Type & 1) == 0 && !slot.KeyFlag)
                return 0;

            switch (slot.EgState)
            {
                case StateAttack:  return slot.Patch.AR;
                case StateDecay:   return slot.Patch.DR;
                case StateSustain: return slot.Patch.EG != 0 ? 0 : slot.Patch.RR;
                case StateRelease: return slot.SusFlag ? 5 : slot.Patch.EG != 0 ? slot.Patch.RR : 7;
                case StateDamp:    return DampRate;
            }

            return 0;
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

            if ((req & (UpdateRKS | UpdateEG)) != 0)
            {
                var rate = GetParameterRate(slot);

                if (rate == 0)
                {
                    slot.EgShift = 0;
                    slot.EgRateH = 0;
                    slot.EgRateL = 0;
                }
                else
                {
                    slot.EgRateH = Math.Min(15, rate + (slot.Rks >> 2));
                    slot.EgRateL = slot.Rks & 3;
                    slot.EgShift = slot.EgRateH < (slot.EgState == StateAttack ? 12 : 13) ? 13 - slot.EgRateH : 0;
                }
            }

            slot.UpdateRequests = 0;
        }

        private static int LookupAttackStep(Slot slot, uint counter)
        {
            switch (slot.EgRateH)
            {
                case 12:
                case 13:
                case 14: return 16 - slot.EgRateH - EgSteps[slot.EgRateL, (counter & 0xc) >> 1];
                case 0:
                case 15: return 0;
                default: return EgSteps[slot.EgRateL, (counter >> slot.EgShift) & 7] != 0 ? 4 : 0;
            }
        }

        private static int LookupDecayStep(Slot slot, uint counter)
        {
            switch (slot.EgRateH)
            {
                case 0:  return 0;
                case 13: return EgSteps[slot.EgRateL, ((counter & 0xc) >> 1) | (counter & 1)];
                case 14: return EgSteps[slot.EgRateL, (counter & 0xc) >> 1] + 1;
                case 15: return 2;
                default: return EgSteps[slot.EgRateL, (counter >> slot.EgShift) & 7];
            }
        }

        private static void CalcEnvelope(Slot slot, Slot buddy, uint counter, bool test)
        {
            // Nothing to do while sustaining/releasing at a fixed level.
            if (!test && (slot.EgState == StateSustain || slot.EgState == StateRelease) && (slot.EgOut >= EgMute || slot.EgRateH == 0))
                return;

            var mask = (1u << slot.EgShift) - 1;

            if (slot.EgState == StateAttack)
            {
                if (slot.EgOut > 0 && slot.EgRateH > 0 && (counter & mask & ~3u) == 0)
                {
                    var s = LookupAttackStep(slot, counter);
                    if (s > 0)
                        slot.EgOut = Math.Max(0, slot.EgOut - (slot.EgOut >> s) - 1);
                }
            }
            else if (slot.EgState != StateDecay || (slot.EgOut >> 3) != slot.Patch.SL)
            {
                if (slot.EgRateH > 0 && (counter & mask) == 0)
                    slot.EgOut = Math.Min(EgMute, slot.EgOut + LookupDecayStep(slot, counter));
            }

            switch (slot.EgState)
            {
                case StateDamp:
                    // The attack starts when the envelope of the previous note is (almost) muted.
                    if (slot.EgOut >= EgMax && (counter & mask) == 0)
                    {
                        if (Math.Min(15, slot.Patch.AR + (slot.Rks >> 2)) == 15)
                        {
                            slot.EgState = StateDecay;
                            slot.EgOut = 0;
                        }
                        else
                        {
                            slot.EgState = StateAttack;
                        }

                        slot.UpdateRequests |= UpdateEG;

                        // The carrier resets the phase of both operators.
                        if ((slot.Type & 1) != 0)
                        {
                            slot.PgPhase = 0;
                            if (buddy != null)
                                buddy.PgPhase = 0;
                        }
                    }
                    break;

                case StateAttack:
                    if (slot.EgOut == 0)
                    {
                        slot.EgState = StateDecay;
                        slot.UpdateRequests |= UpdateEG;
                    }
                    break;

                case StateDecay:
                    if ((slot.EgOut >> 3) == slot.Patch.SL)
                    {
                        slot.EgState = StateSustain;
                        slot.UpdateRequests |= UpdateEG;
                    }
                    break;
            }

            if (test)
                slot.EgOut = 0;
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

            slot.PgPhase += (((slot.Fnum & 0x1ff) * 2 + pm) * Multiplier[slot.Patch.ML]) << slot.Blk >> 2;
            slot.PgPhase &= 0x7ffff;
            slot.PgOut = slot.PgPhase >> 9;
        }

        private static int ToLinear(int logSin, Slot slot, int am)
        {
            if (slot.EgOut > EgMax)
                return 0;

            var i = logSin + (Math.Min(EgMute, slot.EgOut + slot.Tll + am) << 4);
            var res = (ExpTable[(i & 0xff) ^ 0xff] + 1024) >> ((i & 0x7f00) >> 8);

            return ((i & 0x8000) != 0 ? ~res : res) << 1;
        }

        // The DAC only has 9 bits, and has no zero : ..., -2, -1, 1, 2, ...
        private static int Dac(int x)
        {
            x >>= 4;
            return x >= 0 ? x + 1 : x;
        }

        private int CalcFm(int ch)
        {
            var m = slots[ch * 2 + 0];
            var c = slots[ch * 2 + 1];

            var fb = m.Patch.FB > 0 ? (m.Output1 + m.Output0) >> (9 - m.Patch.FB) : 0;
            m.Output1 = m.Output0;
            m.Output0 = ToLinear(m.WaveTable[(m.PgOut + fb) & 0x3ff], m, m.Patch.AM != 0 ? lfoAm : 0);

            c.Output1 = c.Output0;
            c.Output0 = ToLinear(c.WaveTable[(c.PgOut + 2 * (m.Output0 >> 1)) & 0x3ff], c, c.Patch.AM != 0 ? lfoAm : 0);

            return c.Output0;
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

            lfoAm = AmTable[(amPhase >> 6) % AmTable.Length];

            // Metallic noise of the hi-hat and cymbal.
            var hh  = slots[SlotHH].PgOut;
            var cym = slots[SlotCym].PgOut;
            shortNoise = ((((hh >> 2) ^ (hh >> 7)) | ((hh >> 3) ^ (cym >> 5)) | ((cym >> 3) ^ (cym >> 5))) & 1) != 0;

            egCounter++;

            for (int i = 0; i < 18; i++)
            {
                var slot  = slots[i];
                var buddy = slot.Type == 0 ? slots[i + 1] : slot.Type == 1 ? slots[i - 1] : null;

                if (slot.UpdateRequests != 0)
                    CommitSlotUpdate(slot);

                CalcEnvelope(slot, buddy, egCounter & 0xffff, (testFlag & 1) != 0);
                CalcPhase(slot, pmPhase, (testFlag & 4) != 0);
            }

            for (int i = 0; i < 6; i++)
                outputs[i] = -Dac(CalcFm(i)) * 8;

            if (!rhythmMode)
            {
                outputs[6] = -Dac(CalcFm(6)) * 8;
                UpdateNoise(14);
                outputs[7] = -Dac(CalcFm(7)) * 8;
                UpdateNoise(2);
                outputs[8] = -Dac(CalcFm(8)) * 8;
                UpdateNoise(2);

                for (int i = OutBassDrum; i <= OutCymbal; i++)
                    outputs[i] = IdleDrum;
            }
            else
            {
                outputs[6] = IdleFm;
                outputs[7] = IdleFm;
                outputs[8] = IdleFm;

                outputs[OutBassDrum] = Dac(CalcFm(6)) * 16;
                UpdateNoise(14);

                var n = (noise & 1) != 0;
                var s = slots[SlotHH];
                outputs[OutHiHat] = Dac(ToLinear(s.WaveTable[shortNoise ? (n ? 0x2d0 : 0x234) : (n ? 0x34 : 0xd0)], s, 0)) * 16;

                s = slots[SlotSD]; // Phase of the hi-hat.
                outputs[OutSnare] = Dac(ToLinear(s.WaveTable[(slots[SlotHH].PgOut & 0x100) != 0 ? (n ? 0x300 : 0x200) : (n ? 0 : 0x100)], s, 0)) * 16;
                UpdateNoise(2);

                s = slots[SlotTom];
                outputs[OutTom] = Dac(ToLinear(s.WaveTable[s.PgOut], s, 0)) * 16;

                s = slots[SlotCym];
                outputs[OutCymbal] = Dac(ToLinear(s.WaveTable[shortNoise ? 0x300 : 0x100], s, 0)) * 16;
                UpdateNoise(2);
            }
        }
    }
}
