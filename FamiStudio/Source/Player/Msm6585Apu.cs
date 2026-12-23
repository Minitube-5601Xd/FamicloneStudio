using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : OKI MSM6585 ADPCM, as wired in the Rinco "Talkman" RS-7600.
    //
    // The Talkman is a Famiclone (NES 2.0 mapper 594 for its 3-in-1 cart) with a 1024-byte
    // FIFO (AMD Am7202A) feeding an OKI MSM6585 :
    //
    //   $5000 (W) : ADPCM data byte, pushed into the FIFO.
    //   $5001 (W) : DD.. ....  empties the FIFO and sets the playback rate :
    //               0 = 4 kHz, 1 = 8 kHz, 2 = 16 kHz, 3 = 32 kHz.
    //   $5001 (R) : .D.. ....  0 = FIFO at least half full, 1 = less than half full.
    //               The games keep writing bytes while bit 6 is set.
    //
    // The decoder is OKI's 4-bit ADPCM, a port of MAME's "msm5205.cpp" (MSM6585 device), by
    // Aaron Giles and others, BSD-3-Clause license : 49 step sizes (16 * 1.1^n), the same
    // nibble-to-difference table and step index adjustments, and the 12-bit output clamped
    // to -2048..2047 (the MSM6585 has an "overflow prevent circuit"). The MSM6585 runs at
    // 640 kHz, its sample clock is 640 kHz / 160, 80, 40 or 20.
    //
    // Unlike the MSM5205, the MSM6585 has a 12-bit DAC and two output pins : DAO is the DAC, and AOUT
    // is the same after a built-in low-pass filter (cutoff = sample rate / 2.5, it moves with it).
    // The filter emulated here follows the curve printed by OKI ("Voice Synthesis ICs" databook, 1994,
    // page 55), within 1 dB down to -47 dB : 4 poles and 2 notches. After that, the curve of OKI stays
    // between -53 and -66 dB, and this one between -50 and -68.
    //
    // The Talkman uses DAO : in a recording of a real one (Captain Tsubasa II, 541 windows of 0.3 s), the mirror images
    // that a DAC leaves are all there, only 0.3 dB (4 kHz) to 3 dB (14 kHz) below a DAC with no filter. AOUT
    // would take them down by 60 dB. That console played at 7964 Hz, so its clock was 637 kHz.
    //
    // Not documented for the Talkman, so assumed here : each FIFO byte holds 2 nibbles, the high one
    // first (the order of OKI's own example circuit, databook page 56), and the MSM6585 is held in
    // reset when the FIFO is empty (output back to 0, what the databook says that the reset does).
    // FamiStudio prepares the ADPCM data so that it ends at 0.
    // ------------------------------------------------------------------------------------
    public class Msm6585Apu : ManagedExpansionApu
    {
        public const int ChipClock = 640000;
        public const int FifoSize = 1024;

        // On the Talkman, these are $5000 and $5001. FamiStudio lets you use the MMC5 at the same
        // time, whose square 1 is at $5000-$5003, so internally the registers are moved out of the
        // way (the register viewer still shows them as $5000 / $5001).
        public const int RegData = 0x1c010; // $5000
        public const int RegRate = 0x1c011; // $5001

        // Virtual address, the "CPU" streaming data in the FIFO (see Stream below).
        private const int EventStartStream = -1;
        private const int EventStopStream  = -2;

        public static readonly int[] RateDividers = { 160, 80, 40, 20 }; // 4, 8, 16, 32 kHz.
        public static readonly int[] RatesHz = { 4000, 8000, 16000, 32000 };

        public static readonly int[] IndexShift = { -1, -1, -1, -1, 2, 4, 6, 8 };
        public static readonly int[] DiffLookup = ComputeDiffLookup();

        // Same as msm5205_device::compute_tables.
        private static int[] ComputeDiffLookup()
        {
            var nbl2bit = new int[16, 4]
            {
                { 1, 0, 0, 0}, { 1, 0, 0, 1}, { 1, 0, 1, 0}, { 1, 0, 1, 1},
                { 1, 1, 0, 0}, { 1, 1, 0, 1}, { 1, 1, 1, 0}, { 1, 1, 1, 1},
                {-1, 0, 0, 0}, {-1, 0, 0, 1}, {-1, 0, 1, 0}, {-1, 0, 1, 1},
                {-1, 1, 0, 0}, {-1, 1, 0, 1}, {-1, 1, 1, 0}, {-1, 1, 1, 1}
            };

            var table = new int[49 * 16];

            for (int step = 0; step <= 48; step++)
            {
                var stepval = (int)Math.Floor(16.0 * Math.Pow(11.0 / 10.0, step));

                for (int nib = 0; nib < 16; nib++)
                {
                    table[step * 16 + nib] = nbl2bit[nib, 0] *
                        (stepval   * nbl2bit[nib, 1] +
                         stepval/2 * nbl2bit[nib, 2] +
                         stepval/4 * nbl2bit[nib, 3] +
                         stepval/8);
                }
            }

            return table;
        }

        private class Stream
        {
            public byte[] Data;
            public int Position;
            public bool Loop;
            public bool Active;
        }

        private byte[] fifo = new byte[FifoSize];
        private int fifoRead;
        private int fifoCount;
        private bool lowNibble;
        private int curByte;
        private bool hasByte;

        private int signal;
        private int step;
        private int rate;
        private bool inReset = true;
        private double nextVck;
        private double cpuCyclesPerVck;
        private bool enabled = true;

        private Stream stream = new Stream();

        private bool filterEnabled;
        private int filterRate = -1;
        private Biquad[] lpf = new Biquad[2];

        private byte rateAge = 255;
        private byte dataAge = 255;
        private int lastData;

        public Msm6585Apu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => addr == RegData || addr == RegRate;

        // Register viewer.
        public int  Rate => rate;
        public int  RateHz => RatesHz[rate];
        public int  Signal => signal;
        public int  StepIndex => step;
        public int  FifoCount => fifoCount;
        public bool IsPlaying => stream.Active || fifoCount > 0;
        public int  LastData => lastData;
        public byte RateAge => rateAge;
        public byte DataAge => dataAge;

        public void UpdateAges()
        {
            if (rateAge < 255) rateAge++;
            if (dataAge < 255) dataAge++;
        }

        protected override double CurrentLevel => enabled ? signal * (DmcFullScaleLevel / 4096.0) : 0.0;

        protected override void ResetChip()
        {
            fifoRead = 0;
            fifoCount = 0;
            hasByte = false;
            lowNibble = false;
            signal = 0;
            step = 0;
            rate = 0;
            inReset = true;
            stream.Active = false;
            SetRate(0, 0);
        }

        public void StartStream(int time, byte[] data, int rateCode, bool loop)
        {
            PostEvent(time, EventStartStream, rateCode | (loop ? 1 << 30 : 0), data);
        }

        public void StopStream(int time)
        {
            PostEvent(time, EventStopStream, 0, null);
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }

        // Which output pin of the chip is connected. Set once, before anything plays.
        public void SetFilterEnabled(bool enabled)
        {
            filterEnabled = enabled;
        }

        private void SetRate(int time, int r)
        {
            rate = r & 3;
            cpuCyclesPerVck = cpuClockRate * RateDividers[rate] / ChipClock;
            nextVck = time + cpuCyclesPerVck;
        }

        private void ClearFifo()
        {
            fifoRead = 0;
            fifoCount = 0;
            hasByte = false;
            lowNibble = false;
        }

        private void PushFifo(int data)
        {
            lastData = data;
            dataAge = 0;

            if (fifoCount < FifoSize)
            {
                fifo[(fifoRead + fifoCount) % FifoSize] = (byte)data;
                fifoCount++;
            }
        }

        // What the CPU does : keep the FIFO filled.
        private void FeedFifo()
        {
            while (stream.Active && fifoCount < FifoSize)
            {
                PushFifo(stream.Data[stream.Position]);

                if (++stream.Position >= stream.Data.Length)
                {
                    if (stream.Loop)
                        stream.Position = 0;
                    else
                        stream.Active = false;
                }
            }
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            switch (addr)
            {
                case EventStartStream:
                {
                    var bytes = obj as byte[];
                    stream.Active = false;
                    ClearFifo();
                    SetRate(time, (data & 3) << 0);
                    rateAge = 0;
                    if (bytes != null && bytes.Length > 0)
                    {
                        stream.Data = bytes;
                        stream.Position = 0;
                        stream.Loop = (data & (1 << 30)) != 0;
                        stream.Active = true;
                        FeedFifo();
                    }
                    break;
                }
                case EventStopStream:
                    stream.Active = false;
                    ClearFifo();
                    rateAge = 0;
                    break;
                case RegData:
                    PushFifo(data);
                    break;
                case RegRate:
                    ClearFifo();
                    SetRate(time, (data >> 6) & 3);
                    rateAge = 0;
                    break;
            }
        }

        // One VCK : the next nibble goes to the ADPCM decoder.
        private void Clock()
        {
            if (!hasByte && fifoCount > 0)
            {
                curByte = fifo[fifoRead];
                fifoRead = (fifoRead + 1) % FifoSize;
                fifoCount--;
                hasByte = true;
                lowNibble = false;
            }

            if (!hasByte)
            {
                // FIFO empty : held in reset.
                inReset = true;
                signal = 0;
                step = 0;
                return;
            }

            inReset = false;

            var nibble = lowNibble ? curByte & 15 : curByte >> 4;

            if (lowNibble)
                hasByte = false;
            lowNibble = !lowNibble;

            // Same as msm5205_device::update_adpcm.
            var newSignal = signal + DiffLookup[step * 16 + nibble];

            if (newSignal > 2047)
                newSignal = 2047;
            else if (newSignal < -2048)
                newSignal = -2048;

            step += IndexShift[nibble & 7];

            if (step > 48)
                step = 48;
            else if (step < 0)
                step = 0;

            signal = newSignal;
        }

        protected override void RunUntil(int time)
        {
            while (nextVck <= time)
            {
                if (fifoCount > 0 || hasByte || !inReset)
                {
                    Clock();
                    SetOutput((int)nextVck, CurrentLevel);
                }

                nextVck += cpuCyclesPerVck;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            nextVck -= frameCycles;

            // The CPU tops up the FIFO once per frame (it's half a second of data at 4 kHz,
            // 64 ms at 32 kHz, the games do it in their main loop).
            FeedFifo();
        }

        // ------------------------------------------------------------------------
        // Built-in low-pass filter, fitted to the curve of OKI's databook for 8 kHz (see
        // "okifilter.py" in the tests). The curve moves with the sample rate.
        // ------------------------------------------------------------------------

        private static readonly double[,] FilterSections =
        {
            // Poles Hz, Q, notch Hz.
            { 3294.8, 2.4344, 14230.5 },
            { 2336.6, 0.6293,  8828.4 }
        };

        protected override void PrepareFilter()
        {
            if (filterRate == rate)
                return;

            filterRate = rate;

            var scale = RatesHz[rate] / 8000.0;
            for (int i = 0; i < 2; i++)
                lpf[i].SetCoefsFrom(Biquad.LowPassNotch(sampleRate, FilterSections[i, 0] * scale, FilterSections[i, 1], FilterSections[i, 2] * scale));
        }

        protected override double Filter(double x)
        {
            if (!filterEnabled)
                return x;

            return lpf[1].Process(lpf[0].Process(x));
        }

        protected override void SettleFilter(double x)
        {
            PrepareFilter();
            for (int i = 0; i < 2; i++)
                lpf[i].Settle(x);
        }
    }
}
