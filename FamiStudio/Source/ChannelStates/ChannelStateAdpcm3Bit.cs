namespace FamiStudio
{
    // FamiStudio: Dream Update : 3-bit ADPCM channel (Taikee TK-8007).
    //
    // Plays the DPCM sample mappings of the instrument, converted to the 3-bit ADPCM of the chip at the rate of the
    // project. There is no volume control. See Adpcm3BitApu.cs.
    public class ChannelStateAdpcm3Bit : ChannelState
    {
        private readonly int rateIdx;

        public ChannelStateAdpcm3Bit(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.rateIdx = rateIdx;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Adpcm3BitStop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetAdpcm3BitData(mapping.Pitch, palPlayback, rateIdx) : null;

                if (data != null && data.Length > 0)
                    NesApu.Adpcm3BitStart(apuIdx, data, Adpcm3BitApu.Periods[rateIdx], mapping.Loop);
                else
                    NesApu.Adpcm3BitStop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
