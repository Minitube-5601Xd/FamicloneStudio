namespace FamiStudio
{
    // FamiStudio: Dream Update : TMS5220 speech channel (LPC-PE).
    //
    // Plays the DPCM sample mappings of the instrument, each one turned into speech frames. There is no volume control,
    // the energy of the voice is in the frames. See Tms5220Apu.cs.
    public class ChannelStateTms5220 : ChannelState
    {
        public ChannelStateTms5220(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Tms5220Stop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetTms5220Data(mapping.Pitch, palPlayback) : null;

                if (data != null && data.Length > 0)
                    NesApu.Tms5220Start(apuIdx, data, mapping.Loop);
                else
                    NesApu.Tms5220Stop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
