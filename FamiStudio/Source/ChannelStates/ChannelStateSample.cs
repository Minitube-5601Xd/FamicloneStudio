namespace FamiStudio
{
    // FamiStudio: Dream Update : base of the channels that play the DPCM sample mappings of the instrument with the format of
    // another chip, and the whole channel for the chips that have only one (the speech and ADPCM chips).
    //
    // The sample is converted by "GetChipSample" of the player, at the speed of the chip that is the closest to the DMC rate of the
    // mapping. A new note starts it again. Most of these chips have no volume control.
    public class ChannelStateSample : ChannelState
    {
        private readonly int expansion;

        public ChannelStateSample(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            expansion = ChannelType.GetExpansionTypeForChannelType(channelType);
        }

        // "param" depends on the chip, see "GetChipSample".
        protected virtual void StartSample(object data, int param, bool loop) => NesApu.StartSample(apuIdx, expansion, data, param, loop);
        protected virtual void StopSample() => NesApu.StopSample(apuIdx, expansion);
        protected virtual void UpdateVolume() { }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                StopSample();
            }
            else if (note.IsMusical)
            {
                UpdateVolume();

                if (noteTriggered)
                {
                    var mapping = note.Instrument?.GetDPCMMapping(note.Value);
                    var param = 0;
                    var data = mapping != null && mapping.Sample != null ? player.GetChipSample(InnerChannelType, mapping.Sample, mapping.Pitch, mapping.Loop, out param) : null;

                    if (data != null)
                        StartSample(data, param, mapping.Loop);
                    else
                        StopSample();
                }
            }

            base.UpdateAPU();
        }
    }
}
