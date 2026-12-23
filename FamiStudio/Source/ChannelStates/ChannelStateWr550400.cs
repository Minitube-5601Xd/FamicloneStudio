namespace FamiStudio
{
    // FamiStudio: Dream Update : voice channel of the WR550400 / WR550402.
    //
    // Plays the DPCM sample mappings of the instrument, each one converted to a mask ROM with a single voice, in the
    // format of the chip. There is no volume control. See Wr550400Apu.cs.
    public class ChannelStateWr550400 : ChannelState
    {
        private readonly int rateIdx;

        public ChannelStateWr550400(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.rateIdx = rateIdx;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Wr550400Stop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetWr550400Rom(mapping.Pitch, palPlayback, rateIdx) : null;

                if (data != null && data.Length > 0)
                    NesApu.Wr550400Start(apuIdx, data, mapping.Loop);
                else
                    NesApu.Wr550400Stop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
