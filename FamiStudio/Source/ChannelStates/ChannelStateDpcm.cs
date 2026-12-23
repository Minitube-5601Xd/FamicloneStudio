using System.Collections.Generic;
namespace FamiStudio
{
    public class ChannelStateDpcm : ChannelState
    {
        public ChannelStateDpcm(IPlayerInterface player, int apuIdx, int channelIdx, int tuning, bool pal) : base(player, apuIdx, channelIdx, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            var setCounter = false;

            // Keeps a 7-bit PCM sample in sync when seeking (no-op otherwise).
            NesApu.AdvancePcmWhileSeeking(apuIdx);

            if (note.IsStop)
            {
                NesApu.StopPcm(apuIdx);
                WriteRegister(NesApu.APU_SND_CHN, 0x0f);
            }
            else if (note.IsMusical && noteTriggered)
            {
                NesApu.StopPcm(apuIdx);
                WriteRegister(NesApu.APU_SND_CHN, 0x0f);

                var instrument = note.Instrument;
                if (instrument != null)
                {
                    var mapping = instrument.GetDPCMMapping(note.Value);
                    if (mapping != null)
                    {
                        var sample = mapping.Sample;

                        if (mapping.Pcm)
                        {
                            // 7-bit PCM : The DMC is left disabled and the CPU writes $4011 directly.
                            var pcmData = sample != null ? sample.ProcessedPcmData : null;
                            if (pcmData != null && pcmData.Length > 0)
                            {
                                // Delta counter effect still works, it sets the DAC before the first PCM sample.
                                if (note.HasDeltaCounter)
                                {
                                    WriteRegister(NesApu.APU_DMC_RAW, note.DeltaCounter);
                                    note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
                                }

                                NesApu.StartPcm(apuIdx, pcmData, NesApu.GetPcmPeriod(apuIdx, mapping.Pitch), mapping.Loop);
                                setCounter = true;
                            }
                        }
                        else if (sample != null && sample.ProcessedData.Length > 0)
                        {
                            var dmcInitialValue = 0;

                            var useDmcInitialValue = note.HasAttack || note.HasDeltaCounter;
                            if (useDmcInitialValue)
                            {
                                // Override by mapping, if enabled.
                                if (mapping.OverrideDmcInitialValue)
                                {
                                    dmcInitialValue = mapping.DmcInitialValueDiv2 * 2;
                                }
                                else
                                {
                                    dmcInitialValue = sample.DmcInitialValueDiv2 * 2;
                                }

                                // Override with effect, if present.
                                if (note.HasDeltaCounter)
                                {
                                    dmcInitialValue = note.DeltaCounter;
                                    note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
                                }
                            }

                            // VT02 in DMA mode : take the DMA back, this cuts the 8-bit PCM (FamiStudio: Dream Update).
                            if (NesApu.IsVt02DmaInPcmMode(apuIdx))
                                WriteRegister(NesApu.VT02_DA_CTRL, 0x08);

                            lock (DPCMSample.ProcessedDataLock)
                            {
                                NesApu.CurrentSample[apuIdx] = sample.ProcessedData;

                                WriteRegister(NesApu.APU_DMC_START, 0, 4, sample.Id);
                                WriteRegister(NesApu.APU_DMC_LEN, sample.ProcessedData.Length >> 4);
                                WriteRegister(NesApu.APU_DMC_FREQ, mapping.Pitch | (mapping.Loop ? 0x40 : 0x00));

                                if (useDmcInitialValue)
                                    WriteRegister(NesApu.APU_DMC_RAW, dmcInitialValue);

                                WriteRegister(NesApu.APU_SND_CHN, 0x1f);
                            }

                            setCounter = true;
                        }
                    }
                }
            }

            if (note.HasDeltaCounter && !setCounter)
            {
                WriteRegister(NesApu.APU_DMC_RAW, note.DeltaCounter);
                note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
            }

            base.UpdateAPU();
        }
    }
}
