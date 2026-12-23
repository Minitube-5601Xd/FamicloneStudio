namespace FamiStudio
{
    // FamiStudio: Dream Update : Mitsubishi M50805 speech channel (Bandai).
    //
    // Plays the DPCM sample mappings of the instrument. Each sample is analyzed and turned into speech
    // frames (energy, pitch and mouth shape), that the chip plays with its own voice. It is made for
    // voices, other sounds will be hard to recognize. There is no volume control. A new note starts the
    // phrase again. See M50805Apu.cs and M50805Encoder.cs.
    public class ChannelStateM50805 : ChannelState
    {
        public ChannelStateM50805(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.M50805Stop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetM50805Data(mapping.Pitch, palPlayback) : null;

                if (data != null && data.Length > 0)
                    NesApu.M50805Start(apuIdx, data, mapping.Loop);
                else
                    NesApu.M50805Stop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
