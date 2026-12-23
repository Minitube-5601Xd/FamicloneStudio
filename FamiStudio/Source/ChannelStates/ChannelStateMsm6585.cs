namespace FamiStudio
{
    // FamiStudio: Dream Update : OKI MSM6585 ADPCM channel (Rinco Talkman).
    //
    // Plays the DPCM sample mappings of the instrument. Each sample is converted to OKI
    // ADPCM at the MSM6585 rate (4, 8, 16 or 32 kHz) closest to the DMC rate of the mapping,
    // the rate register ($5001) is written and the data is streamed in the FIFO ($5000).
    // There is no volume control. See Msm6585Apu.cs.
    public class ChannelStateMsm6585 : ChannelState
    {
        public ChannelStateMsm6585(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Msm6585Stop(apuIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var rateCode = 0;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetMsm6585Data(mapping.Pitch, palPlayback, out rateCode) : null;

                if (data != null && data.Length > 0)
                    NesApu.Msm6585Start(apuIdx, data, rateCode, mapping.Loop);
                else
                    NesApu.Msm6585Stop(apuIdx);
            }

            base.UpdateAPU();
        }
    }
}
