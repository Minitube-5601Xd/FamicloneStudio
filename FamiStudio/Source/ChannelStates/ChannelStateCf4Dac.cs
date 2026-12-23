namespace FamiStudio
{
    // FamiStudio: Dream Update : 4-bit DAC channel (City Fighter IV).
    //
    // Plays the DPCM sample mappings of the instrument, converted to the 16 levels of the DAC. There is no volume
    // control. See Cf4DacApu.cs.
    public class ChannelStateCf4Dac : ChannelState
    {
        private readonly int rateIdx;

        public ChannelStateCf4Dac(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.rateIdx = rateIdx;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Cf4DacStop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetCf4DacData(mapping.Pitch, palPlayback, rateIdx) : null;

                if (data != null && data.Length > 0)
                    NesApu.Cf4DacStart(apuIdx, data, mapping.Loop);
                else
                    NesApu.Cf4DacStop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
