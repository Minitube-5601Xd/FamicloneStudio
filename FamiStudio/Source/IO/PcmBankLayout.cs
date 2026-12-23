using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // FamiStudio: Dream Update : layout of the 7-bit PCM sample data for NSF/ROM export.
    //
    // PCM data is 1 byte per sample (0-127), stored in banks that follow the DPCM banks and that are mapped
    // in the same window by famistudio_dpcm_bank_callback. Each sample starts at the beginning of a 256-byte
    // page, and each page holds 255 samples followed by a marker for the sound engine:
    //   - $81 : continue at the next page.
    //   - $82 : continue at the first page of the next bank (last page of a bank).
    //   - $80 : end of sample. When a sample ends before the end of a page, the rest of the page is $80.
    // This lets the engine skip samples quickly (it skips the ones that would play while the music updates).
    //
    // Bridges : while the CPU runs the music code, the PCM loop cannot write samples. To avoid freezing the DAC 
    // during that time, the engine starts a short regular DPCM sample (a "bridge") that plays the samples it 
    // skips in that frame. The frames are deterministic (they only depend on the rate, the machine and the 
    // cycles reserved by the driver), so the exporter knows exactly what each frame skips and encodes one bridge 
    // per frame, for each (sample, pitch, loop) played as PCM. Each bridge is 49 bytes (DMC length code 3) in a 
    // 64-byte slot (DMC addresses are multiples of 64). They are stored in banks after the PCM banks, mapped in
    // the same window. Looping samples get bridges for their first LoopBridgeFrames frames only.
    //
    // MMC5 PCM (FamiStudio: Dream Update) : same idea, with the 8-bit samples of the MMC5 PCM channel. They need
    // all 8 bits, but a sample is never 0 (the MMC5 DAC ignores zeros), so 0 is what tells the engine that it
    // reached a marker. Each page holds 254 samples, a 0, then the marker ($80, $81 or $82) in the last byte. When
    // a sample ends before the end of a page, the rest of the page is 0. No bridges, the DPCM channel is free to 
    // play its own samples at the same time.
    public class PcmBridgeSettings
    {
        public bool Pal;
        public int  ReservedCycles;
    }

    public class PcmBankLayout
    {
        public const int  BridgeSlotSize   = 64;
        public const int  BridgeLength     = 49;  // DMC length code 3.
        public const int  BridgeLengthCode = 3;
        public const int  LoopBridgeFrames = 256; // Must match FAMISTUDIO_PCM_LOOP_BRIDGE_FRAMES.
        public const byte NoBridgeBank     = 0xff;

        private static readonly int[] PeriodsNTSC = { 428, 380, 340, 320, 286, 254, 226, 214, 190, 160, 142, 128, 106, 84, 72, 54 };
        private static readonly int[] PeriodsPAL  = { 398, 354, 316, 298, 276, 236, 210, 198, 176, 148, 132, 118,  98, 78, 66, 50 };

        public const byte EndMarker      = 0x80;
        public const byte NextPageMarker = 0x81;
        public const byte NextBankMarker = 0x82;
        public const int  PageSize       = 256;

        private bool mmc5;
        private int bankSize;
        private int firstBank;
        private List<byte> data = new List<byte>();
        private List<byte> bridges = new List<byte>();
        private Dictionary<int, int> sampleOffsets = new Dictionary<int, int>();
        private Dictionary<(int, int, bool), int> bridgeSlots = new Dictionary<(int, int, bool), int>();

        public bool IsMmc5   => mmc5;
        public int BankSize  => bankSize;
        public int FirstBank => firstBank;
        public int NumPcmBanks => Utils.DivideAndRoundUp(data.Count, bankSize);
        public int NumBridgeBanks => Utils.DivideAndRoundUp(bridges.Count, bankSize);
        public int NumBanks  => NumPcmBanks + NumBridgeBanks;
        public int TotalSize => data.Count;
        public int BridgeSize => bridges.Count;
        public int NumBridges => bridges.Count / BridgeSlotSize;
        public int NumSamples => sampleOffsets.Count;

        private PcmBankLayout(int bankSize, int firstBank, bool mmc5)
        {
            this.mmc5 = mmc5;
            this.bankSize = bankSize;
            this.firstBank = firstBank;
        }

        // Gathers every sample played as PCM by the songs of the project and packs them in banks.
        // firstBank is the bank number (in the DPCM bank numbering) of the first PCM bank.
        // With mmc5 = true, gathers the samples of the MMC5 PCM channel instead.
        public static PcmBankLayout Build(Project project, int bankSize, int firstBank, PcmBridgeSettings bridgeSettings = null, bool mmc5 = false)
        {
            var layout = new PcmBankLayout(bankSize, firstBank, mmc5);
            var samples = new SortedDictionary<int, DPCMSample>();
            var mappings = new SortedDictionary<(int, int, bool), DPCMSampleMapping>();

            foreach (var song in project.Songs)
            {
                var channel = song.GetChannelByType(mmc5 ? ChannelType.Mmc5Dpcm : ChannelType.Dpcm);

                for (var it = channel.GetSparseNoteIterator(song.StartLocation, song.EndLocation, NoteFilter.Musical); !it.Done; it.Next())
                {
                    var mapping = it.Note.Instrument?.GetDPCMMapping(it.Note.Value);
                    if (mapping != null && (mapping.Pcm || mmc5) && mapping.Sample != null && layout.GetSampleData(mapping.Sample).Length > 0)
                    {
                        samples[mapping.Sample.Id] = mapping.Sample;
                        mappings[(mapping.Sample.Id, mapping.Pitch, mapping.Loop)] = mapping;
                    }
                }
            }

            foreach (var sample in samples.Values)
                layout.AddSample(sample);

            if (bridgeSettings != null && !mmc5)
            {
                foreach (var kv in mappings)
                    layout.AddBridges(kv.Key, kv.Value.Sample.ProcessedPcmData, bridgeSettings);
            }

            return layout;
        }

        private byte[] GetSampleData(DPCMSample sample)
        {
            return mmc5 ? sample.ProcessedMmc5Data : sample.ProcessedPcmData;
        }

        // Mirrors famistudio_pcm_update (fixed reserved cycles) frame by frame and encodes, for each frame, 
        // the samples that the engine skips as a regular DPCM sample, starting from the last value written.
        private void AddBridges((int, int, bool) key, byte[] pcmData, PcmBridgeSettings settings)
        {
            var len = pcmData.Length;
            var loop = key.Item3;
            var period = (settings.Pal ? PeriodsPAL : PeriodsNTSC)[key.Item2 & 15];
            var frameCyclesX2 = settings.Pal ? 66495 : 59561;
            var n8 = frameCyclesX2 * 128 / period;
            var m = (frameCyclesX2 - 2 * settings.ReservedCycles) / (2 * period);
            var pos = 0;
            var acc = 0x80;
            var first = bridges.Count / BridgeSlotSize;
            var numFrames = 0;

            int Sample(int idx) => loop ? pcmData[idx % len] & 0x7f : pcmData[Math.Min(idx, len - 1)] & 0x7f;

            while (true)
            {
                acc += n8 & 0xff;
                var cnt = (n8 >> 8) + (acc >> 8);
                acc &= 0xff;

                // Without looping, the engine stops in this frame if it reaches the end of the sample.
                if (!loop && pos + cnt >= len)
                    break;

                var start = pos + m;
                var level = Sample(start - 1);
                var bits = new byte[BridgeSlotSize];
                var lastBit = 0;

                for (var i = 0; i < BridgeLength * 8; i++)
                {
                    var target = Sample(start + i);
                    var bit = target > level ? 1 : target < level ? 0 : lastBit ^ 1;
                    if (bit == 1 && level <= 125) level += 2;
                    if (bit == 0 && level >= 2)   level -= 2;
                    bits[i >> 3] |= (byte)(bit << (i & 7));
                    lastBit = bit;
                }

                bridges.AddRange(bits);
                numFrames++;

                pos += cnt;
                if (loop)
                {
                    pos %= len;
                    if (numFrames == LoopBridgeFrames)
                        break;
                }
            }

            if (numFrames > 0)
                bridgeSlots[key] = first;
        }

        public bool GetBridgeLocation(DPCMSampleMapping mapping, out int bank, out int slot)
        {
            if (mapping != null && mapping.Sample != null && bridgeSlots.TryGetValue((mapping.Sample.Id, mapping.Pitch, mapping.Loop), out var idx))
            {
                var slotsPerBank = bankSize / BridgeSlotSize;
                bank = firstBank + NumPcmBanks + idx / slotsPerBank;
                slot = idx % slotsPerBank;
                return true;
            }

            bank = NoBridgeBank;
            slot = 0;
            return false;
        }

        private void AddSample(DPCMSample sample)
        {
            PadToEndOfPage();

            sampleOffsets[sample.Id] = data.Count;

            var pcm = GetSampleData(sample);
            var samplesPerPage = mmc5 ? PageSize - 2 : PageSize - 1;

            for (var i = 0; i < pcm.Length; i++)
            {
                data.Add((byte)(mmc5 ? Math.Max((byte)1, pcm[i]) : pcm[i] & 0x7f));

                // Last byte of the page is the marker.
                if (data.Count % PageSize == samplesPerPage)
                {
                    if (mmc5)
                        data.Add(0);

                    if (i == pcm.Length - 1)
                        data.Add(EndMarker);
                    else if (data.Count % bankSize == bankSize - 1)
                        data.Add(NextBankMarker);
                    else
                        data.Add(NextPageMarker);
                }
            }

            PadToEndOfPage();
        }

        private void PadToEndOfPage()
        {
            while (data.Count % PageSize != 0)
                data.Add(mmc5 && data.Count % PageSize != PageSize - 1 ? (byte)0 : EndMarker);
        }

        public bool GetSampleLocation(DPCMSample sample, out int bank, out int page, out int offsetInPage)
        {
            if (sample != null && sampleOffsets.TryGetValue(sample.Id, out var offset))
            {
                bank = firstBank + offset / bankSize;
                page = (offset % bankSize) / PageSize;
                offsetInPage = offset % PageSize; // Always zero.
                return true;
            }

            bank = 0;
            page = 0;
            offsetInPage = 0;
            return false;
        }

        public byte[] GetBankData(int idx)
        {
            var bytes = new byte[bankSize];

            if (idx >= NumPcmBanks)
            {
                var bridgeStart = (idx - NumPcmBanks) * bankSize;
                var bridgeCount = Math.Min(bankSize, bridges.Count - bridgeStart);
                for (var i = 0; i < bridgeCount; i++)
                    bytes[i] = bridges[bridgeStart + i];
                return bytes;
            }

            var start = idx * bankSize;
            var count = Math.Min(bankSize, data.Count - start);

            for (var i = 0; i < bankSize; i++)
                bytes[i] = i < count ? data[start + i] : EndMarker;

            return bytes;
        }
    }
}
