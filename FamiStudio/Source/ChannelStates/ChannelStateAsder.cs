namespace FamiStudio
{
    // FamiStudio: Dream Update : speech channel of the Asder PC-95.
    //
    // Plays the DPCM sample mappings of the instrument, each one turned into speech frames. There is no volume control,
    // the volume of the voice is in the frames. See AsderApu.cs.
    public class ChannelStateAsder : ChannelState
    {
        public ChannelStateAsder(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.AsderStop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetAsderData(mapping.Pitch, palPlayback) : null;

                if (data != null && data.Length > 0)
                    NesApu.AsderStart(apuIdx, data, mapping.Loop);
                else
                    NesApu.AsderStop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
