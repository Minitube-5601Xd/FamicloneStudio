using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : V.R. Technology VT369 ADPCM.
    //
    // The VT368 / VT369 (the NES-on-a-chip found in many recent plug & play consoles) have a
    // second CPU just for the sound, with 8 KB of RAM, a timer, a hardware ADPCM decoder and
    // two 16-bit DACs. The sound driver of the games plays 4 ADPCM voices : at each timer
    // interrupt, the decoder gives the next sample of each voice, multiplied by the volume of
    // the voice, the driver adds them and writes the result to both DACs.
    //
    // This class emulates that result : the ADPCM decoder, the volumes, the way that the driver
    // adds the voices and the sample rate. It doesn't emulate the sound CPU itself.
    //
    // - Mixing : it is done by the program of the sound CPU, so it depends on the game. Three are known :
    //     - Zuma : adds the high bytes of the 4 voices and clips the sum to 8 bits.
    //     - The Thumbs Up 240-in-1 mini arcade : adds the 16-bit values with the adder of the chip, doubles
    //       the sum, clips it, and only writes the high byte to the DACs. The low byte that it writes is
    //       the last byte of ADPCM that it read, by accident.
    //   In both, a voice that ends or stops leaves its last value in the sum, and a sample that loops
    //   repeats its last value once and doesn't reset the decoder.
    //     - The most common : 174 sound programs in the dump "240in1ar", another 240-in-1. Adds the 16-bit
    //       values with the CPU, doubles the sum, clips it to 16 bits and writes both bytes to the DACs. In 114
    //       of them, a voice that ends or stops goes back to silence, and that is what is done here. The other
    //       60 leave its last value. A sample that loops is silent for one tick.
    //   The fourth option is not from a game : the sum of 16 bits without doubling it, as the emulators do.
    //
    // - Rate : a timer divides the 10.738636 MHz clock of the sound CPU. Each game sets it once : 1342
    //   (8002 Hz, Zuma) is the most common, others use 976 (11003 Hz, the 240-in-1), 768 (13983 Hz) or
    //   671 (16004 Hz).
    //   All the voices play at that rate. On PAL consoles the clock is 10.640685 MHz : a recording of a Lexibook JG7800, whose
    //   DPCM plays at the PAL rates, has 13857.8 Hz, and 10640685 / 768 is 13855.1.
    // - ADPCM : frames of 25 bytes, a header then 48 codes of 4 bits, low nibble first. The
    //   header picks the row of the step table, the predictor, and how the row changes for the
    //   second half of the frame. $FF instead of a header ends the sample.
    //
    // There is no public datasheet. The format comes from reverse engineering work done on real
    // games : the documentation of the "zumavt369-disasm" project (GamingFanboy365), and the
    // emulators Furbtendulator (FurblandChannel) and YukiNES (Yuki001), whose decoders agree with
    // each other, step table included. This is a new implementation, made from the documentation. The
    // step table and the rules were then confirmed with 194400 samples of real ADPCM,
    // from the ROM of the 240-in-1, and the mixing comes from the disassembly of both drivers. It has not
    // been compared to a recording of a real console.
    // ------------------------------------------------------------------------------------
    public class Vt369Apu : ManagedExpansionApu
    {
        public const int NumVoices       = 4;
        public const int MasterClockNTSC = 10738636;
        public const int MasterClockPAL  = 10640685; // 26.601712 MHz / 2.5.

        // Values of the timer found in games, according to the list of MAME.
        public static readonly int[] TimerDividers = { 1342, 976, 768, 671 };
        public const int DefaultRate = 0;

        // How the driver adds the voices, see above.
        public const int Mix16Bits   = 0;
        public const int Mix8Bits    = 1;
        public const int Mix8BitsX2  = 2;
        public const int Mix16BitsX2 = 3;
        public const int NumMixes    = 4;
        public const int DefaultMix  = Mix8Bits;

        public static double GetSampleRate(int rateIdx, bool pal) => (double)(pal ? MasterClockPAL : MasterClockNTSC) / TimerDividers[rateIdx];

        public const int FrameBytes = 25;
        public const int FrameCodes = 48;
        public const int EndMarker  = 0xff;
        public const int MaxVolume  = 127;

        // One voice at full volume has the same swing as the 2A03 DMC going from 0 to 127. How
        // loud the DACs are next to the APU depends on the console.
        private const double OutputScale = DmcFullScaleLevel / (255.0 * MaxVolume);

        private const int EventStart  = 0x100000; // + voice.
        private const int EventStop   = 0x100010;
        private const int EventVolume = 0x100020;

        // The 16 step sizes. The change of the output is the 4-bit code (-8 to 7) times the step size,
        // rounded. The 256 values that the chip gives all match this, the exact step sizes are only
        // known to about 1%.
        private static readonly double[] StepSizes =
        {
            13.92, 13.0, 10.72, 8.85, 6.72, 5.52, 4.52, 3.76, 2.91, 2.4, 2.0, 1.6, 1.23, 1.0, 0.85, 0.72
        };

        public static readonly sbyte[,] StepTable = BuildStepTable();

        private static sbyte[,] BuildStepTable()
        {
            var table = new sbyte[16, 16];

            for (int row = 0; row < 16; row++)
            {
                for (int code = 0; code < 16; code++)
                    table[row, code] = (sbyte)Math.Round((code < 8 ? code : code - 16) * StepSizes[row], MidpointRounding.AwayFromZero);
            }

            return table;
        }

        // Row of the step table used by the 24 first (half = 0) or 24 last (half = 1) codes of a frame.
        public static int GetRow(int header, int half)
        {
            var row = header & 15;
            if (half != 0)
            {
                if ((header & 0x40) != 0) row -= 1;
                if ((header & 0x80) != 0) row += 2;
            }
            return row & 15;
        }

        // y1 and y2 are the 2 previous values. The result wraps, like the 8-bit register of the chip.
        public static int Decode(int mode, int step, int y1, int y2)
        {
            switch (mode)
            {
                case 0:  return (sbyte)step;
                case 1:  return (sbyte)(step + y1);
                case 2:  return (sbyte)(step + y1 * 2 - y2);
                default: return (sbyte)(step + y1 - (y2 >> 1));
            }
        }

        private class Voice
        {
            public byte[] Data;
            public int  Position; // Start of the current frame.
            public int  Code;
            public int  Y1;
            public int  Y2;
            public int  Volume = MaxVolume;
            public bool Loop;
            public bool Active;
            public bool Enabled = true;
            public int  Output;    // Kept by the drivers of the games when the voice ends or stops.
            public int  LastFetch; // Last byte of ADPCM read in this tick, -1 if none.

            public void Start(byte[] data, bool loop)
            {
                Data = data;
                Loop = loop;
                Active = data != null && data.Length > FrameBytes && data[0] != EndMarker;
                Restart();
            }

            private void Restart()
            {
                Position = 0;
                Code = 0;
                Y1 = 0;
                Y2 = 0;
            }

            public void Clock(int mix)
            {
                LastFetch = -1;

                if (!Active)
                {
                    if (mix == Mix16Bits || mix == Mix16BitsX2)
                        Output = 0;
                    return;
                }

                if (Code == FrameCodes)
                {
                    Code = 0;
                    Position += FrameBytes;

                    if (Position + FrameBytes > Data.Length || Data[Position] == EndMarker)
                    {
                        LastFetch = EndMarker;

                        if (mix == Mix16Bits)
                        {
                            Active = Loop;
                            if (!Loop)
                                Output = 0;
                            Restart();
                        }
                        else
                        {
                            // The driver uses this whole tick to go back to the start.
                            Active = Loop;
                            Position = 0;
                            if (mix == Mix16BitsX2)
                                Output = 0;
                        }

                        if (!Loop || mix != Mix16Bits)
                            return;
                    }
                }

                var header = Data[Position];
                var codes  = Data[Position + 1 + (Code >> 1)];
                var code   = (Code & 1) != 0 ? codes >> 4 : codes & 15;
                var y      = Decode((header >> 4) & 3, StepTable[GetRow(header, Code / (FrameCodes / 2)), code], Y1, Y2);

                if ((Code & 1) == 0)
                    LastFetch = Code == 0 ? header : codes;

                Y2 = Y1;
                Y1 = y;
                Output = y * Volume;
                Code++;
            }
        }

        private Voice[] voices = new Voice[NumVoices];
        private double nextTick;
        private double cyclesPerTick;
        private int timerDivider = TimerDividers[DefaultRate];
        private int mix = DefaultMix;
        private int dac;

        public Vt369Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            TimerDivider = timerDivider;
            Reset();
        }

        public override int NumChannels => NumVoices;
        public override bool IsRegister(int addr) => false; // The main CPU only sends commands to the sound CPU.

        public int TimerDivider
        {
            get => timerDivider;
            set
            {
                timerDivider = value;
                cyclesPerTick = cpuClockRate * value / MasterClock;
            }
        }

        public int Mix { get => mix; set => mix = value; }

        // Register viewer.
        private int MasterClock => pal ? MasterClockPAL : MasterClockNTSC;
        public double SampleRateHz => (double)MasterClock / timerDivider;
        public int  DacValue => dac;
        public bool IsVoicePlaying(int idx) => voices[idx].Active;
        public int  GetVoiceVolume(int idx) => voices[idx].Volume;
        public int  GetVoiceOutput(int idx) => voices[idx].Active ? voices[idx].Y1 : 0;
        public int  GetVoiceHeader(int idx) => voices[idx].Active ? voices[idx].Data[voices[idx].Position] : -1;

        public void StartVoice(int time, int idx, byte[] data, bool loop)
        {
            PostEvent(time, EventStart + idx, loop ? 1 : 0, data);
        }

        public void StopVoice(int time, int idx)
        {
            PostEvent(time, EventStop + idx, 0, null);
        }

        public void SetVoiceVolume(int time, int idx, int volume)
        {
            PostEvent(time, EventVolume + idx, Utils.Clamp(volume, 0, MaxVolume), null);
        }

        protected override void ResetChip()
        {
            for (int i = 0; i < NumVoices; i++)
            {
                var enabled = voices[i] == null || voices[i].Enabled;
                voices[i] = new Voice() { Enabled = enabled };
            }

            nextTick = 0.0;
            dac = 0;
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            var voice = voices[addr & 0xf];

            // The DACs are only updated at the next timer interrupt.
            switch (addr & ~0xf)
            {
                case EventStart:  voice.Start(obj as byte[], data != 0); break;
                case EventStop:   voice.Active = false; break;
                case EventVolume: voice.Volume = data; break; // From the next sample of the voice.
            }
        }

        protected override void RunUntil(int time)
        {
            while (nextTick <= time)
            {
                foreach (var v in voices)
                    v.Clock(mix);

                UpdateDac();
                SetOutput((int)nextTick, CurrentLevel);
                nextTick += cyclesPerTick;
            }
        }

        private void UpdateDac()
        {
            var sum = 0;
            var low = 0;

            foreach (var v in voices)
            {
                if (v.Enabled)
                    sum += mix == Mix8Bits ? v.Output >> 8 : v.Output;
                if (v.LastFetch >= 0)
                    low = v.LastFetch;
            }

            dac = MixVoices(mix, sum, low);
        }

        // "sum" is the sum of the high bytes for Mix8Bits, of the 16-bit values for the others.
        public static int MixVoices(int mix, int sum, int low)
        {
            switch (mix)
            {
                case Mix8Bits:   return sum > 127 ? 0x7fff : Math.Max(sum, -128) * 256;
                case Mix8BitsX2: return Utils.Clamp((short)sum >> 7, -128, 127) * 256 | low; // The adder has 16 bits, and wraps in MAME and YukiNES.
                case Mix16BitsX2: return Utils.Clamp(sum * 2, short.MinValue, short.MaxValue);
                default:         return Utils.Clamp(sum, short.MinValue, short.MaxValue);
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextTick -= frameCycles;
        }

        protected override double CurrentLevel => dac * OutputScale;

        public override void EnableChannel(int idx, bool enable)
        {
            if (idx >= 0 && idx < NumVoices && voices[idx].Enabled != enable)
            {
                voices[idx].Enabled = enable;
                UpdateDac();
                ChangeLevelSilently();
            }
        }
    }
}
