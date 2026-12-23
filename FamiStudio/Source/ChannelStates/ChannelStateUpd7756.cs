namespace FamiStudio
{
    // FamiStudio: Dream Update : NEC uPD7756C ADPCM channel (Jaleco voice chip).
    //
    // Plays the DPCM sample mappings of the instrument. Each sample is converted to the
    // chip's ADPCM format and stored in a ROM image, at the chip rate (640 kHz / 4 / 9..32)
    // closest to the DMC rate of the mapping, so it sounds at the same pitch and speed.
    // Like the real chip, there is no volume control, a new note resets the chip and starts
    // the sample (reset pulse, sample number on the port, /START pulse), looping samples
    // are started again as soon as the chip is done (/BUSY goes high). See Upd7756Apu.cs.
    public class ChannelStateUpd7756 : ChannelState
    {
        public ChannelStateUpd7756(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Upd7756Stop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var rom = mapping != null && mapping.Sample != null ? mapping.Sample.GetUpd7756Rom(mapping.Pitch, palPlayback) : null;

                if (rom != null)
                    NesApu.Upd7756Start(apuIdx, rom, 0, mapping.Loop);
                else
                    NesApu.Upd7756Stop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
