namespace FamiStudio
{
    // FamiStudio: Dream Update : MMC5 PCM channel ($5011).
    //
    // Plays the DPCM sample mappings of the instrument (same as the DPCM channel), as 8-bit
    // PCM written to $5011, one value every DMC period of the mapping's pitch, like a timed
    // CPU loop would. See Mmc5PcmApu.cs.
    public class ChannelStateMmc5Pcm : ChannelState
    {
        // The channel is always there with the MMC5, but it must not take any CPU time until it is used : the other channels
        // of a song without MMC5 PCM have to play exactly like they did before this channel existed (and like in a NSF).
        private bool used;

        public ChannelStateMmc5Pcm(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        private void WriteDeltaCounter()
        {
            // Delta counter effect sets the DAC before the first sample (7-bit value, like the DMC).
            // A $00 would be ignored by the MMC5, so the lowest value is $01.
            WriteRegister(NesApu.MMC5_PCM_DATA, System.Math.Max(1, note.DeltaCounter * 2));
            note.HasDeltaCounter = false; // HACK : Clear so we don't set multiple times.
        }

        public override void UpdateAPU()
        {
            used |= (note.IsMusical && noteTriggered) || note.HasDeltaCounter;

            if (note.IsStop)
            {
                NesApu.Mmc5StopPcm(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                NesApu.Mmc5StopPcm(apuIdx);

                var instrument = note.Instrument;
                if (instrument != null)
                {
                    var mapping = instrument.GetDPCMMapping(note.Value);
                    var data = mapping != null && mapping.Sample != null ? mapping.Sample.ProcessedMmc5Data : null;

                    if (data != null && data.Length > 0)
                    {
                        if (note.HasDeltaCounter)
                            WriteDeltaCounter();

                        NesApu.Mmc5StartPcm(apuIdx, data, NesApu.GetPcmPeriod(apuIdx, mapping.Pitch), mapping.Loop);
                    }
                }
            }

            if (note.HasDeltaCounter)
                WriteDeltaCounter();

            if (used)
            {
                base.UpdateAPU();
            }
            else
            {
                noteTriggered = false;
                noteReleased = false;
            }
        }

        public override void PostUpdate()
        {
            if (used)
                base.PostUpdate();
        }
    }
}
