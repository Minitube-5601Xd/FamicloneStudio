using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : NEC uPD7756C ADPCM speech synthesizer.
    //
    // Jaleco put this chip (and the uPD7755C) on a few Famicom boards to play voice clips :
    // Moero!! Pro Yakyuu (JF-13, mapper 86), Moero!! Juudou Warriors, Moero!! Pro Tennis,
    // Shin Moero!! Pro Yakyuu (JF-17/JF-19, mappers 72/92), Terao no Dosukoi Oozumou (JF-24,
    // mapper 18)... The mapper writes the sample number to the chip's port and pulses its
    // /START pin, the chip plays the sample from its internal mask ROM on its own.
    //
    // The decoder is a port of MAME's "upd7759.cpp" (stand-alone mode), by Juergen Buchmueller,
    // Mike Balfour, Howie Cohen, Olivier Galibert and Aaron Giles, BSD-3-Clause license :
    // the same state machine, the same 16x16 step table and the same state table. The chip runs
    // at 640 kHz.
    //
    // One timing is different on purpose. MAME waits 36 clocks each time that a block of 256
    // nibbles ends, to read the header of the next one. The real chip doesn't : in the recordings
    // of 4 cartridges with the uPD7756C (one of them not compressed, by lidnariq, from NESdev) the
    // sample clock never stops, for up to 2.6 seconds and more than 60 blocks in a row, with an
    // error of less than 1 clock. It must read the header while the last nibbles play. See
    // "clock.py" in the tests. After a silence it's supposed to do the same, that isn't measured.
    //
    // The time from /START to the first sound is the one of NEC's User's Manual (1985, table 3-2,
    // "speech output start time") : 2.1 ms typical, 2.2 ms maximum. MAME takes 0.5 ms.
    //
    // Not emulated, from the same manual : 3 seconds after the last sound, the chip goes to sleep.
    // The next /START has to wake it up, which takes 46.5 ms (a slow ramp of the DAC, so that it
    // doesn't pop) plus 4 to 80 ms for the oscillator to start, that depend on the resonator.
    //
    // ROM format (stand-alone mode) :
    //   nn 5A A5 69 55             nn = number of the last sample
    //   [hi lo] x (nn + 1)          start offset of each sample (x2 on the uPD7759)
    //   at each offset : a dummy byte, then blocks :
    //     00000000                  end of the sample (after 1024 clocks of silence)
    //     00dddddd                  silence, (d + 1) * 1024 clocks
    //     01ffffff                  256 nibbles follow, one every (f + 1) * 4 clocks
    //     10ffffff nnnnnnnn         n + 1 nibbles follow
    //     11---rrr                  repeat the next block r + 1 times
    //   The sample rate is 640 kHz / 4 / (f + 1), the datasheet allows f + 1 = 9 to 32
    //   (17.78 kHz to 5 kHz). Each nibble moves the 9-bit DAC by a step from the table.
    //
    // The internal ROMs of the Jaleco chips have never been dumped, so FamiStudio builds the
    // ROM from your samples (see AdpcmEncoder.cs) : it is what the mask ROM of a chip made
    // for your game would contain. uPD7756C = 256 Kbit (32 KB) of ROM.
    // ------------------------------------------------------------------------------------
    public class Upd7756Apu : ManagedExpansionApu
    {
        public const int ChipClock = 640000;
        public const int RomSize     = 32768; // uPD7756C : 256 Kbit
        public const int RomSize7755 = 12288; // uPD7755C : 96 Kbit
        public const int RomHeaderSize = 5;
        public const int MinDivider = 9;
        public const int MaxDivider = 32;

        // Virtual registers (the real port is wired differently on each Jaleco board).
        public const int RegPort    = 0x1c000; // Sample number.
        public const int RegControl = 0x1c001; // Bit 0 = /RESET, bit 1 = /START (starts on the falling edge).

        // From /START to the first nibble : what the state machine below takes on its own, and the 2.1 ms
        // (1344 clocks) of NEC's manual.
        private const int StateMachineStartClocks = 70 + 44 + 28 + 32 + 44 + 36 + 36 + 36;
        private const int SpeechStartClocks       = ChipClock * 21 / 10000;

        private const int EventStartRom = -1;
        private const int EventStop     = -2;

        private const int StateIdle        = 0;
        private const int StateDropDrq     = 1;
        private const int StateStart       = 2;
        private const int StateFirstReq    = 3;
        private const int StateLastSample  = 4;
        private const int StateDummy1      = 5;
        private const int StateAddrMsb     = 6;
        private const int StateAddrLsb     = 7;
        private const int StateDummy2      = 8;
        private const int StateBlockHeader = 9;
        private const int StateNibbleCount = 10;
        private const int StateNibbleMsn   = 11;
        private const int StateNibbleLsn   = 12;

        public static readonly int[,] StepTable = new int[16, 16]
        {
            { 0,  0,  1,  2,  3,   5,   7,  10,  0,   0,  -1,  -2,  -3,   -5,   -7,  -10 },
            { 0,  1,  2,  3,  4,   6,   8,  13,  0,  -1,  -2,  -3,  -4,   -6,   -8,  -13 },
            { 0,  1,  2,  4,  5,   7,  10,  15,  0,  -1,  -2,  -4,  -5,   -7,  -10,  -15 },
            { 0,  1,  3,  4,  6,   9,  13,  19,  0,  -1,  -3,  -4,  -6,   -9,  -13,  -19 },
            { 0,  2,  3,  5,  8,  11,  15,  23,  0,  -2,  -3,  -5,  -8,  -11,  -15,  -23 },
            { 0,  2,  4,  7, 10,  14,  19,  29,  0,  -2,  -4,  -7, -10,  -14,  -19,  -29 },
            { 0,  3,  5,  8, 12,  16,  22,  33,  0,  -3,  -5,  -8, -12,  -16,  -22,  -33 },
            { 1,  4,  7, 10, 15,  20,  29,  43, -1,  -4,  -7, -10, -15,  -20,  -29,  -43 },
            { 1,  4,  8, 13, 18,  25,  35,  53, -1,  -4,  -8, -13, -18,  -25,  -35,  -53 },
            { 1,  6, 10, 16, 22,  31,  43,  64, -1,  -6, -10, -16, -22,  -31,  -43,  -64 },
            { 2,  7, 12, 19, 27,  37,  51,  76, -2,  -7, -12, -19, -27,  -37,  -51,  -76 },
            { 2,  9, 16, 24, 34,  46,  64,  96, -2,  -9, -16, -24, -34,  -46,  -64,  -96 },
            { 3, 11, 19, 29, 41,  57,  79, 117, -3, -11, -19, -29, -41,  -57,  -79, -117 },
            { 4, 13, 24, 36, 50,  69,  96, 143, -4, -13, -24, -36, -50,  -69,  -96, -143 },
            { 4, 16, 29, 44, 62,  85, 118, 175, -4, -16, -29, -44, -62,  -85, -118, -175 },
            { 6, 20, 36, 54, 76, 104, 144, 214, -6, -20, -36, -54, -76, -104, -144, -214 },
        };

        public static readonly int[] StateTable = { -1, -1, 0, 0, 1, 2, 2, 3, -1, -1, 0, 0, 1, 2, 2, 3 };

        // Chip state (same names as MAME).
        private int  state;
        private int  clocksLeft;
        private int  postDrqState;
        private int  postDrqClocks;
        private bool drq;
        private int  reqSample;
        private int  lastSample;
        private int  blockHeader;
        private int  divider;
        private bool firstValidHeader;
        private bool readAhead; // A block is playing, so the chip reads the next header without stopping.
        private int  offset;
        private int  repeatOffset;
        private int  repeatCount;
        private int  nibblesLeft;
        private int  adpcmState;
        private int  adpcmData;
        private int  sample;
        private int  port;
        private bool startPin = true;
        private bool resetPin = true;

        private byte[] rom;
        private bool loop;
        private double nextClock; // CPU cycle (from the start of the frame) at which "clocksLeft" runs out.
        private double cpuCyclesPerClock;
        private bool enabled = true;

        public Upd7756Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            cpuCyclesPerClock = cpuClockRate / ChipClock;
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => addr == RegPort || addr == RegControl;

        // Register viewer.
        public bool IsBusy => state != StateIdle;
        public int  SampleNumber => reqSample;
        public int  Divider => divider;
        public int  SampleRateHz => divider > 0 ? ChipClock / 4 / divider : 0;
        public int  AdpcmState => adpcmState;
        public int  DacValue => sample;
        public int  RomOffset => offset;
        public int  RomUsed => rom != null ? rom.Length : 0;

        // Size of the ROM with all the samples of the project, set by the player.
        public int  ProjectRomSize { get; set; }

        protected override double CurrentLevel => enabled && state != StateIdle ? sample * (DmcFullScaleLevel / 512.0) : 0.0;

        protected override void ResetChip()
        {
            DeviceReset();
            rom = null;
            loop = false;
            port = 0;
            startPin = true;
            resetPin = true;
            nextClock = 0;
        }

        // Same as upd775x_device::device_reset.
        private void DeviceReset()
        {
            state = StateIdle;
            clocksLeft = 0;
            nibblesLeft = 0;
            repeatCount = 0;
            postDrqState = StateIdle;
            postDrqClocks = 0;
            reqSample = 0;
            lastSample = 0;
            blockHeader = 0;
            divider = 0;
            firstValidHeader = false;
            readAhead = false;
            offset = 0;
            repeatOffset = 0;
            adpcmState = 0;
            adpcmData = 0;
            sample = 0;
            drq = false;
        }

        // Plays sample "index" of "romData" : what the game does, reset pulse, sample number
        // on the port, then a pulse on /START.
        public void StartSample(int time, byte[] romData, int index, bool loop)
        {
            PostEvent(time, EventStartRom, index | (loop ? 1 << 30 : 0), romData);
        }

        public void Stop(int time)
        {
            PostEvent(time, EventStop, 0, null);
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }

        private void Start()
        {
            // Start on the falling edge of /START, when idle and not in reset.
            if (state == StateIdle && resetPin)
            {
                state = StateStart;
                clocksLeft = 0;
            }
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            switch (addr)
            {
                case EventStartRom:
                    rom = obj as byte[];
                    loop = (data & (1 << 30)) != 0;
                    port = data & 0xff;
                    DeviceReset();
                    nextClock = time;
                    Start();
                    break;
                case EventStop:
                    loop = false;
                    DeviceReset();
                    break;
                case RegPort:
                    port = data & 0xff;
                    break;
                case RegControl:
                {
                    var newReset = (data & 1) != 0;
                    var newStart = (data & 2) != 0;
                    if (resetPin && !newReset)
                        DeviceReset();
                    resetPin = newReset;
                    if (startPin && !newStart)
                    {
                        nextClock = time;
                        Start();
                    }
                    startPin = newStart;
                    break;
                }
            }
        }

        private int HeaderClocks => readAhead ? 0 : 36;

        private int ReadByte(int addr)
        {
            return rom != null && addr >= 0 && addr < rom.Length ? rom[addr] : 0;
        }

        private void UpdateAdpcm(int data)
        {
            sample += StepTable[adpcmState, data];
            adpcmState += StateTable[data];

            if (adpcmState < 0)
                adpcmState = 0;
            else if (adpcmState > 15)
                adpcmState = 15;
        }

        // Same as upd775x_device::advance_state, stand-alone mode, but for "readAhead".
        private void AdvanceState()
        {
            switch (state)
            {
                case StateIdle:
                    clocksLeft = 4;
                    break;

                case StateDropDrq:
                    drq = false;
                    clocksLeft = postDrqClocks;
                    state = postDrqState;
                    break;

                case StateStart:
                    reqSample = port;
                    clocksLeft = 70 + SpeechStartClocks - StateMachineStartClocks;
                    state = StateFirstReq;
                    break;

                case StateFirstReq:
                    drq = true;
                    clocksLeft = 44;
                    state = StateLastSample;
                    break;

                case StateLastSample:
                    lastSample = ReadByte(0);
                    drq = true;
                    clocksLeft = 28;
                    state = reqSample > lastSample ? StateIdle : StateDummy1;
                    break;

                case StateDummy1:
                    drq = true;
                    clocksLeft = 32;
                    state = StateAddrMsb;
                    break;

                case StateAddrMsb:
                    offset = ReadByte(reqSample * 2 + 5) << 8;
                    drq = true;
                    clocksLeft = 44;
                    state = StateAddrLsb;
                    break;

                case StateAddrLsb:
                    offset |= ReadByte(reqSample * 2 + 6);
                    drq = true;
                    clocksLeft = 36;
                    state = StateDummy2;
                    break;

                case StateDummy2:
                    offset++;
                    firstValidHeader = false;
                    readAhead = false;
                    drq = true;
                    clocksLeft = 36;
                    state = StateBlockHeader;
                    break;

                case StateBlockHeader:
                    if (repeatCount != 0)
                    {
                        repeatCount--;
                        offset = repeatOffset;
                    }
                    blockHeader = ReadByte(offset++);
                    drq = !readAhead;

                    switch (blockHeader & 0xc0)
                    {
                        case 0x00: // Silence
                            clocksLeft = 1024 * ((blockHeader & 0x3f) + 1);
                            state = (blockHeader == 0 && firstValidHeader) ? StateIdle : StateBlockHeader;
                            sample = 0;
                            adpcmState = 0;
                            readAhead = true;
                            break;
                        case 0x40: // 256 nibbles
                            divider = (blockHeader & 0x3f) + 1;
                            nibblesLeft = 256;
                            clocksLeft = HeaderClocks;
                            state = StateNibbleMsn;
                            break;
                        case 0x80: // n nibbles
                            divider = (blockHeader & 0x3f) + 1;
                            clocksLeft = HeaderClocks;
                            state = StateNibbleCount;
                            break;
                        case 0xc0: // Repeat loop
                            repeatCount = (blockHeader & 7) + 1;
                            repeatOffset = offset;
                            clocksLeft = HeaderClocks;
                            state = StateBlockHeader;
                            break;
                    }

                    if (blockHeader != 0)
                        firstValidHeader = true;
                    break;

                case StateNibbleCount:
                    nibblesLeft = ReadByte(offset++) + 1;
                    drq = !readAhead;
                    clocksLeft = HeaderClocks;
                    state = StateNibbleMsn;
                    break;

                case StateNibbleMsn:
                    adpcmData = ReadByte(offset++);
                    UpdateAdpcm(adpcmData >> 4);
                    drq = true;
                    readAhead = true;
                    clocksLeft = divider * 4;
                    state = --nibblesLeft == 0 ? StateBlockHeader : StateNibbleLsn;
                    break;

                case StateNibbleLsn:
                    UpdateAdpcm(adpcmData & 15);
                    clocksLeft = divider * 4;
                    state = --nibblesLeft == 0 ? StateBlockHeader : StateNibbleMsn;
                    break;
            }

            if (drq)
            {
                postDrqState = state;
                postDrqClocks = clocksLeft - 21;
                state = StateDropDrq;
                clocksLeft = 21;
            }
        }

        protected override void RunUntil(int time)
        {
            while (state != StateIdle && nextClock + clocksLeft * cpuCyclesPerClock <= time)
            {
                nextClock += clocksLeft * cpuCyclesPerClock;
                AdvanceState();

                // The CPU notices that /BUSY went high and starts the sample again.
                if (state == StateIdle && loop)
                {
                    DeviceReset();
                    Start();
                }

                SetOutput((int)nextClock, CurrentLevel);
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            if (state != StateIdle)
                nextClock -= frameCycles;
            else
                nextClock = 0;
        }
    }
}
