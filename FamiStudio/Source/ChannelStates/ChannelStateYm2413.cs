using System.Diagnostics;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : YM2413 channels, see Ym2413Apu.cs.
    //
    // FM 7, 8 and 9 and the 5 drums share the same hardware, the chip can only do one or the
    // other at any given time. FamiStudio lets you use both in the same song, the last note
    // to start wins :
    //   - A drum turns the rhythm mode on and cuts FM 7-9.
    //   - A note on FM 7-9 turns the rhythm mode off and cuts the drums.
    // ------------------------------------------------------------------------------------
    public abstract class ChannelStateYm2413Base : ChannelState
    {
        protected const int RegRhythm = Ym2413Apu.RegRhythm;

        protected ChannelStateYm2413Base(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        protected Ym2413Apu Apu => NesApu.GetYm2413Apu(apuIdx);
        protected bool RhythmMode => Apu != null && Apu.CpuRhythmMode;

        // Same timings as the VRC7. The chip needs 12 of its clocks (6 CPU cycles) after an address
        // write, 84 (42 CPU cycles) after a data write.
        protected void WriteYm2413Register(int reg, int data)
        {
            WriteRegister(NesApu.YM2413_REG_SEL, reg, 16);
            WriteRegister(NesApu.YM2413_REG_WRITE, data, 84);
        }

        protected int GetYm2413Register(int reg)
        {
            return Apu != null ? Apu.GetCpuRegister(reg) : 0;
        }

        protected static int GetOctave(ref int period)
        {
            var octave = 0;
            while (period >= 0x200)
            {
                period >>= 1;
                octave++;
            }
            return octave;
        }

        // Releases the keys of the 3 shared channels, or of all the drums.
        protected void SetRhythmMode(bool enable)
        {
            for (int i = 6; i < Ym2413Apu.NumFmChannels; i++)
                WriteYm2413Register(NesApu.YM2413_REG_HI_1 + i, GetYm2413Register(NesApu.YM2413_REG_HI_1 + i) & 0x0f);

            WriteYm2413Register(RegRhythm, enable ? 0x20 : 0x00);
        }
    }

    public class ChannelStateYm2413Fm : ChannelStateYm2413Base
    {
        private const long FmChannelMask =
            (1L << ChannelType.Ym2413Fm1) |
            (1L << ChannelType.Ym2413Fm2) |
            (1L << ChannelType.Ym2413Fm3) |
            (1L << ChannelType.Ym2413Fm4) |
            (1L << ChannelType.Ym2413Fm5) |
            (1L << ChannelType.Ym2413Fm6) |
            (1L << ChannelType.Ym2413Fm7) |
            (1L << ChannelType.Ym2413Fm8) |
            (1L << ChannelType.Ym2413Fm9);

        private int  channelIdx;
        private int  patch;
        private int  prevPeriodHi;
        private bool overrideStop;

        public ChannelStateYm2413Fm(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            channelIdx = channelType - ChannelType.Ym2413Fm1;
        }

        private bool SharedWithDrums => channelIdx >= 6;

        protected override void LoadInstrument(Instrument instrument)
        {
            if (instrument == null)
                return;

            Debug.Assert(instrument.IsYm2413);

            if (instrument.IsYm2413)
            {
                if (instrument.Vrc7Patch == 0)
                {
                    // There is only one custom patch, tell the other channels that they will
                    // need to reload theirs.
                    player.NotifyInstrumentLoaded(instrument, FmChannelMask);

                    for (byte i = 0; i < 8; i++)
                        WriteYm2413Register(i, instrument.Vrc7PatchRegs[i]);
                }

                patch = instrument.Vrc7Patch << 4;
            }
        }

        public override void IntrumentLoadedNotify(Instrument instrument)
        {
            Debug.Assert(instrument.IsYm2413 && instrument.Vrc7Patch == 0);

            var currentInstrument = note.Instrument;

            if (currentInstrument != null &&
                currentInstrument != instrument &&
                currentInstrument.Vrc7Patch == 0)
            {
                forceInstrumentReload = true;
            }
        }

        public override void UpdateAPU()
        {
            var ownsHardware = true;

            if (SharedWithDrums && RhythmMode)
            {
                if (note.IsMusical && noteTriggered && !noteReleased)
                {
                    SetRhythmMode(false);
                }
                else
                {
                    // The drums are using our hardware, wait for the next note.
                    ownsHardware = false;
                }

                prevPeriodHi &= ~0x10;
            }

            if (ownsHardware)
            {
                if (SharedWithDrums)
                {
                    // The other shared channels lose their note when the mode changes, never start one by accident.
                    prevPeriodHi = (prevPeriodHi & ~0x10) | (GetYm2413Register(NesApu.YM2413_REG_HI_1 + channelIdx) & prevPeriodHi & 0x10);
                }

                if (note.IsStop)
                {
                    prevPeriodHi = (prevPeriodHi & ~0x30) | (overrideStop ? 0x20 : 0x00);
                    WriteYm2413Register(NesApu.YM2413_REG_HI_1 + channelIdx, prevPeriodHi);
                }
                else if (note.IsMusical)
                {
                    if (noteReleased)
                    {
                        prevPeriodHi &= ~0x10;
                    }
                    else if (noteTriggered)
                    {
                        // Key off, then on again, to restart the envelopes.
                        if ((prevPeriodHi & 0x10) != 0)
                            WriteYm2413Register(NesApu.YM2413_REG_HI_1 + channelIdx, 0);
                        else
                            prevPeriodHi |= 0x10;
                    }

                    var period  = GetPeriod();
                    var octave  = GetOctave(ref period);
                    var volume  = 15 - GetVolume();
                    var sustain = 0;

                    // Instrument can end up null if playing notes and switching between channels quickly.
                    var inst = note.Instrument;
                    if (inst != null)
                    {
                        overrideStop = inst.Vrc7OverrideStop;

                        if (inst.Vrc7OverrideRelease)
                            sustain = 0x20;
                    }

                    var periodHi = sustain | (prevPeriodHi & 0x10) | ((octave & 0x7) << 1) | ((period >> 8) & 1);

                    WriteYm2413Register(NesApu.YM2413_REG_VOL_1 + channelIdx, patch | volume);
                    WriteYm2413Register(NesApu.YM2413_REG_LO_1  + channelIdx, period & 0xff);
                    WriteYm2413Register(NesApu.YM2413_REG_HI_1  + channelIdx, periodHi); // This triggers the note, do last.

                    prevPeriodHi = periodHi;
                }
            }

            base.UpdateAPU();
        }
    }

    public class ChannelStateYm2413Drum : ChannelStateYm2413Base
    {
        // In channel order : bass drum, snare, tom-tom, cymbal, hi-hat.
        private static readonly int[]  KeyBits    = { 0x10, 0x08, 0x04, 0x02, 0x01 };
        private static readonly int[]  VolumeRegs = { 0x36, 0x37, 0x38, 0x38, 0x37 };
        private static readonly bool[] VolumeHigh = { false, false, true, false, true };
        private static readonly int[]  FmChannels = { 6, 7, 8, 8, 7 };

        // Frequencies recommended by Yamaha for the 3 channels (F-number << block), what every game
        // uses : $16 = $20, $17 = $50, $18 = $C0, $26 = $05, $27 = $05, $28 = $01. This is what you
        // get with C4, other notes transpose the drum. The snare and the hi-hat share the same
        // frequency, and so do the tom-tom and the cymbal.
        private static readonly int[] BasePeriods = { 0x120 << 2, 0x150 << 2, 0x1c0 };

        private int drumIdx;

        public ChannelStateYm2413Drum(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            drumIdx = channelType - ChannelType.Ym2413BassDrum;
        }

        private void WritePeriod(int fmChannel, int period)
        {
            period = Utils.Clamp(period, 0, 0x1ff << 7);
            var octave = GetOctave(ref period);
            var lo = period & 0xff;
            var hi = (octave << 1) | (period >> 8);

            if (GetYm2413Register(NesApu.YM2413_REG_LO_1 + fmChannel) != lo)
                WriteYm2413Register(NesApu.YM2413_REG_LO_1 + fmChannel, lo);
            if (GetYm2413Register(NesApu.YM2413_REG_HI_1 + fmChannel) != hi)
                WriteYm2413Register(NesApu.YM2413_REG_HI_1 + fmChannel, hi);
        }

        public override void UpdateAPU()
        {
            var triggered = note.IsMusical && noteTriggered && !noteReleased;
            var bit = KeyBits[drumIdx];

            if (triggered && !RhythmMode)
            {
                SetRhythmMode(true);

                for (int i = 0; i < BasePeriods.Length; i++)
                {
                    WriteYm2413Register(NesApu.YM2413_REG_VOL_1 + 6 + i, 0xff); // Silent until used.
                    WritePeriod(6 + i, BasePeriods[i]);
                }
            }

            // Otherwise FM 7-9 are using our hardware, wait for the next note.
            if (RhythmMode)
            {
                var keys = GetYm2413Register(RegRhythm);

                if (note.IsStop || noteReleased || triggered)
                {
                    if ((keys & bit) != 0)
                        WriteYm2413Register(RegRhythm, keys & ~bit);
                }

                if (note.IsMusical)
                {
                    // Volume, 2 drums per register.
                    var reg = VolumeRegs[drumIdx];
                    var old = GetYm2413Register(reg);
                    var vol = 15 - GetVolume();
                    var val = VolumeHigh[drumIdx] ? (old & 0x0f) | (vol << 4) : (old & 0xf0) | vol;

                    if (val != old)
                        WriteYm2413Register(reg, val);

                    // Pitch. The drums that share a channel don't fight over it, the one that was hit last decides.
                    if (triggered || (keys & bit) != 0)
                    {
                        var fmChannel = FmChannels[drumIdx];
                        var ratio = GetPeriod() / (double)noteTable[Note.MusicalNoteC4];
                        if (triggered || ratio != lastRatio)
                            WritePeriod(fmChannel, (int)System.Math.Round(BasePeriods[fmChannel - 6] * ratio));
                        lastRatio = ratio;
                    }

                    if (triggered)
                        WriteYm2413Register(RegRhythm, (keys & ~bit) | bit | 0x20);
                }
            }

            base.UpdateAPU();
        }

        private double lastRatio = 1.0;
    }
}
