using System;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : MMC5 PCM channel.
    //
    // The MMC5 has an 8-bit DAC, on top of its 2 squares (which NesSndEmu emulates) :
    //
    //   $5010 (W) : I... ...M   M = 0 : write mode, the DAC is set by writing to $5011.
    //                           M = 1 : read mode, the DAC is set by reading $8000-$BFFF.
    //                           I = 1 : IRQ when a $00 is written/read.
    //   $5011 (W) : 8-bit PCM value. Writing $00 does NOT change the DAC (it fires the IRQ
    //               instead, this is how a $00-terminated sample stops). Ignored in read mode.
    //
    // There is no DMA, the CPU streams the samples. Only "Shin 4 Nin Uchi Mahjong" used it.
    //
    // Level : measured in a recording of a real console (rainwarrior's "mmc5_test_2", where the
    // same 256 bytes go through $4011 and then through $5011). Next to $4011 and to the squares
    // of both chips, $5011 is 4.2 dB quieter than the full DMC swing that was used until 1.6.1 :
    // $5011 = $7F is a bit quieter than $4011 = $7F (0.8 times), and $FF is twice as loud as $7F.
    // The MMC5 DAC is linear (pin 2 voltage = value / 255 * 0.4 * AVcc + 0.1 * AVcc).
    //
    // All the MMC5 channels are inverted compared to the APU (the recording shows it too). Like the
    // MMC5 squares of NesSndEmu, the PCM is not inverted here (it only matters when mixing it
    // with the exact same sound on the 2A03).
    //
    // FamiStudio streams the samples at DMC rates, one value every DMC period, which is what
    // a timed CPU loop writing $5011 does. Sample values of 0 are turned into 1 when the
    // samples are prepared, since a 0 would be skipped by the hardware.
    // ------------------------------------------------------------------------------------
    public class Mmc5PcmApu : ManagedExpansionApu
    {
        public const int RegMode = 0x5010;
        public const int RegData = 0x5011;

        public const int RestValue = 0x80;

        private const int EventPcmStart = -1;
        private const int EventPcmStop  = -2;

        private class Stream
        {
            public byte[] Data;
            public int Position;
            public int Period;
            public int NextTime;
            public bool Loop;
            public bool Active;
        }

        private int  dac;
        private int  mode;
        private bool enabled = true;
        private bool irqTripped;
        private Stream stream = new Stream();

        private byte modeAge = 255;
        private byte dacAge = 255;

        public Mmc5PcmApu(bool pal, int sampleRate, int bassFreq, float trebleDb, int trebleRolloffHz) : base(pal, sampleRate, bassFreq, trebleDb, trebleRolloffHz)
        {
            Reset();
        }

        public override int NumChannels => 1;
        public override bool IsRegister(int addr) => addr == RegMode || addr == RegData;

        public int  Dac => dac;
        public int  Mode => mode;
        public bool IsPlaying => stream.Active;

        private const double MeasuredLevel = 0.62; // -4.2 dB, see above.
        private const double StepLevel = DmcFullScaleLevel * MeasuredLevel / 127.0;

        protected override double CurrentLevel => enabled ? dac * StepLevel : 0.0;

        protected override void ResetChip()
        {
            dac = RestValue;
            mode = 0;
            irqTripped = false;
            stream.Active = false;
        }

        public void StartPcm(int time, byte[] data, int period, bool loop)
        {
            PostEvent(time, EventPcmStart, period | (loop ? 1 << 30 : 0), data);
        }

        public void StopPcm(int time)
        {
            PostEvent(time, EventPcmStop, 0, null);
        }

        public override void EnableChannel(int idx, bool enable)
        {
            if (enabled != enable)
            {
                enabled = enable;
                ChangeLevelSilently();
            }
        }

        public void GetState(int[] state, byte[] ages)
        {
            state[0] = mode;
            state[1] = dac;
            state[2] = stream.Active ? 1 : 0;
            state[3] = irqTripped ? 1 : 0;
            ages[0] = modeAge;
            ages[1] = dacAge;

            if (modeAge < 255) modeAge++;
            if (dacAge  < 255) dacAge++;
        }

        private void WriteDac(int data)
        {
            // Write mode only. A $00 doesn't change the DAC, it trips the IRQ.
            if ((mode & 1) != 0)
                return;

            if (data == 0)
            {
                irqTripped = true;
            }
            else
            {
                dac = data;
                irqTripped = false;
            }

            dacAge = 0;
        }

        protected override void ApplyEvent(int time, int addr, int data, object obj)
        {
            switch (addr)
            {
                case EventPcmStart:
                {
                    var bytes = obj as byte[];
                    var period = data & 0xffff;
                    stream.Active = false;
                    if (bytes != null && bytes.Length > 0 && period > 0)
                    {
                        stream.Data     = bytes;
                        stream.Position = 0;
                        stream.Period   = period;
                        stream.Loop     = (data & (1 << 30)) != 0;
                        stream.NextTime = time; // First sample goes out right away.
                        stream.Active   = true;
                        RunUntil(time + 1);
                    }
                    break;
                }
                case EventPcmStop:
                    stream.Active = false;
                    break;
                case RegMode:
                    mode = data;
                    modeAge = 0;
                    break;
                case RegData:
                    WriteDac(data);
                    break;
            }
        }

        protected override void RunUntil(int time)
        {
            while (stream.Active && stream.NextTime < time)
            {
                var t = stream.NextTime;

                WriteDac(stream.Data[stream.Position]);
                SetOutput(t, CurrentLevel);

                if (++stream.Position >= stream.Data.Length)
                {
                    if (stream.Loop)
                        stream.Position = 0;
                    else
                        stream.Active = false; // Leave the DAC at the last value, like the CPU would.
                }

                stream.NextTime += stream.Period;
            }
        }

        protected override void EndFrameChip(int frameCycles)
        {
            if (stream.Active)
                stream.NextTime -= frameCycles;
        }
    }
}
