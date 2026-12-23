using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : WR550400 and WR550402, the voice chips of the bootleg cartridge of
    // "Moe Pro! Saikyou-hen" (VRC4 clone, NES 2.0 mapper 23).
    //
    // Two chips of 18 pins, each one with 8 voices in its own mask ROM. A rising edge in one of its 8 inputs plays a
    // voice, and cuts the one that was playing. The game does it by writing $E001 (WR550400) or $E003 (WR550402),
    // $E002 clears both. There is no documentation. All of this was worked out from the pin
    // captures and the recordings that krzysiobal made (forums.nesdev.org, topic 17478) :
    //
    // - The clock (pin 16) comes from a resistor (750K, about 80 kHz). One code every 16 clocks, so about 5 kHz.
    // - The ROM is read bit by bit, addresses are in bits, the low bit goes first :
    //     - $00000 : 8 pointers of 20 bits, one for each voice.
    //     - A list of entries of 40 bits for each voice : 4 bits always at 1, 16 bits with the size in bits
    //       minus 1, and the 20-bit address of the data. An entry full of zeros ends the list.
    //     - 25 codes of time go by from the trigger to the first code, and 20 between 2 blocks.
    // - The data is OKI's 4-bit ADPCM (the same differences as the MSM5205 and the MSM6585), but the output has 12 bits
    //   without sign, and starts at 0.
    // - Every voice of the 2 chips has the same shape : a ramp of 128 codes up to the middle (2048), the voice, a
    //   ramp of 128 codes back to 0, and 3072 codes at 0 from the address $F0000, that don't move the output.
    //
    // How it was proven : in the 16 voices, the ramp up ends at exactly 2048, the voice ends at exactly 2048, the ramp
    // down ends at exactly 0, and nothing goes out of 0 to 4095. Any other decoder misses by hundreds or thousands. And the output
    // of this decoder explains 97% to 99.6% of the recordings of the real chips.
    //
    // Not known : what happens if a voice goes out of 12 bits (it never does), how loud it is next to the APU, and if the
    // cartridge squashes the loud parts. The recordings do, but the output is a current, and it depends on what was
    // connected to it. Here it is linear.
    // ------------------------------------------------------------------------------------
    public class Wr550400Apu : ManagedExpansionApu
    {
        public const int DefaultRate = 0;
        public static readonly int[] ClocksHz = { 80136, 76842 }; // Pin 16, measured in the recordings of the WR550400 and the WR550402.
        public const int ClocksPerCode = 16;

        public const int NumSounds     = 8;
        public const int PointerBits   = 20;
        public const int EntryBits     = 40;
        public const int EntryFlags    = 0xf;
        public const int BitsPerCode   = 4;
        public const int CodesPerBlock = 16384;
        public const int RampCodes     = 128;
        public const int MiddleValue   = 2048;
        public const int MaxValue      = 4095;
        public const int SilentAddress = 0xf0000;
        public const int NumStateValues = 6;

        private const int TriggerPause = 25; // In codes.
        private const int BlockPause   = 20;
        private const int OutputDelay  = 6;  // From the data pin to the audio pin, measured.

        public static double GetSampleRate(int rateIdx) => ClocksHz[rateIdx] / (double)ClocksPerCode;

        public static void Decode(int value, int step, int code, out int newValue, out int newStep)
        {
            newValue = Utils.Clamp(value + Msm6585Apu.DiffLookup[step * 16 + code], 0, MaxValue);
            newStep  = Utils.Clamp(step + Msm6585Apu.IndexShift[code & 7], 0, 48);
        }

        private const int EventStart = 0x100000;
        private const int EventStop  = 0x100001;

        private byte[] rom;
        private int    sound;
        private bool   loop;
        private bool   playing;
        private int    entryAddress;
        private int    dataAddress;
        private int    codesLeft;
        private int    pause;
        private int    value;
        private int    step;

        private int    clock = ClocksHz[DefaultRate];
        private double nextCode;
        private double cyclesPerCode;
        private bool   enabled = true;

        public Wr550400Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            SetRate(DefaultRate);
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => false; // FamiStudio plays its own ROM, not the voices of the game.

        protected override double CurrentLevel => enabled ? value * (DmcFullScaleLevel / 4096.0) : 0.0;

        // Set once, before anything plays.
        public void SetRate(int rateIdx)
        {
            clock = ClocksHz[rateIdx];
            cyclesPerCode = cpuClockRate * ClocksPerCode / clock;
        }

        // Register viewer.
        public void GetState(int[] state)
        {
            state[0] = playing ? 1 : 0;
            state[1] = clock;
            state[2] = clock / ClocksPerCode;
            state[3] = playing ? dataAddress : 0;
            state[4] = step;
            state[5] = value;
        }

        public void Start(int time, byte[] romData, int soundIdx, bool loop)
        {
            PostEvent(time, EventStart, soundIdx | (loop ? 0x100 : 0), romData);
        }

        // The chip can't stop a voice, the game has to play another one. This is like playing an empty one.
        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        private static int ReadBits(byte[] data, int address, int count)
        {
            var result = 0;

            for (int i = 0; i < count; i++, address++)
            {
                if ((address >> 3) < data.Length && (data[address >> 3] & (1 << (address & 7))) != 0)
                    result |= 1 << i;
            }

            return result;
        }

        protected override void ResetChip()
        {
            rom = null;
            playing = false;
            value = 0;
            step = 0;
            nextCode = 0;
        }

        private void Trigger()
        {
            value = 0;
            step = 0;
            entryAddress = ReadBits(rom, sound * PointerBits, PointerBits);
            pause = TriggerPause + OutputDelay;
            playing = ReadEntry();
        }

        // Returns false at the end of the list.
        private bool ReadEntry()
        {
            var size = ReadBits(rom, entryAddress, 20);
            dataAddress = ReadBits(rom, entryAddress + 20, 20);
            entryAddress += EntryBits;
            codesLeft = ((size >> 4) + 1) / BitsPerCode;
            return size != 0;
        }

        protected override void ApplyEvent(int time, int addr, int eventData, object obj)
        {
            playing = false;
            value = 0;
            step = 0;

            if (addr == EventStart && obj is byte[] bytes && bytes.Length > 0)
            {
                rom = bytes;
                sound = eventData & 7;
                loop = (eventData & 0x100) != 0;
                nextCode = time + cyclesPerCode;
                Trigger();
            }
        }

        private void Clock()
        {
            if (pause > 0)
            {
                pause--;
                return;
            }

            if (dataAddress < SilentAddress)
                Decode(value, step, ReadBits(rom, dataAddress, BitsPerCode), out value, out step);

            dataAddress += BitsPerCode;

            if (--codesLeft <= 0)
            {
                pause = BlockPause;
                playing = ReadEntry();

                if (!playing && loop)
                    Trigger();
            }
        }

        protected override void RunUntil(int time)
        {
            while (playing && nextCode <= time)
            {
                var oldValue = value;
                Clock();
                if (value != oldValue)
                    SetOutput((int)nextCode, CurrentLevel);
                nextCode += cyclesPerCode;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextCode -= frameCycles;
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }
    }
}
