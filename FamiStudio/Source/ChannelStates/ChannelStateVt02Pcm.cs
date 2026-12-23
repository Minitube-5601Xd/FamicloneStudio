namespace FamiStudio
{
    // FamiStudio: Dream Update : VT02 XOP2 8-bit PCM channel.
    //
    // Plays the DPCM sample mappings of the instrument (same as the DPCM channel), but as
    // 8-bit PCM sent to the XOP2 DA ($4031), one value every DMC period of the mapping's
    // pitch. The values are written by the CPU, or read by the DMA of the DPCM channel if the
    // project uses the DMA mode. In that case, the DPCM and this channel cut each other, since
    // there is only one DMA unit. See Vt02Apu.cs.
    public class ChannelStateVt02Pcm : ChannelState
    {
        private bool dma;

        public ChannelStateVt02Pcm(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, bool dma) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.dma = dma;
        }

        private void Stop()
        {
            NesApu.Vt02StopPcm(apuIdx);

            // Give the DMA back to the DPCM channel.
            if (dma && NesApu.IsVt02DmaInPcmMode(apuIdx))
                WriteRegister(NesApu.VT02_DA_CTRL, 0x08);
        }

        public override void UpdateAPU()
        {
            var setCounter = false;

            if (note.IsStop)
            {
                Stop();
            }
            else if (note.IsMusical && noteTriggered)
            {
                Stop();

                var instrument = note.Instrument;
                if (instrument != null)
                {
                    var mapping = instrument.GetDPCMMapping(note.Value);
                    var data = mapping != null && mapping.Sample != null ? mapping.Sample.ProcessedPcm8Data : null;

                    if (data != null && data.Length > 0)
                    {
                        // Delta counter effect sets the DA before the first PCM sample (7-bit value, like the DMC).
                        if (note.HasDeltaCounter)
                        {
                            WriteRegister(NesApu.VT02_PCM_DATA, note.DeltaCounter * 2);
                            note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
                        }

                        if (dma)
                        {
                            // Stop the DPCM, it is about to lose its DMA.
                            WriteRegister(NesApu.APU_SND_CHN, 0x0f);
                            WriteRegister(NesApu.VT02_DA_CTRL, 0x18);
                        }

                        NesApu.Vt02StartPcm(apuIdx, data, NesApu.GetPcmPeriod(apuIdx, mapping.Pitch), mapping.Loop, dma);
                        setCounter = true;
                    }
                }
            }

            if (note.HasDeltaCounter && !setCounter)
            {
                WriteRegister(NesApu.VT02_PCM_DATA, note.DeltaCounter * 2);
                note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
            }

            base.UpdateAPU();
        }
    }
}
