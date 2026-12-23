namespace FamiStudio
{
    // FamiStudio: Dream Update : VT32 sample channels (2 voices).
    //
    // Plays the DPCM sample mappings of the instrument. Each sample is converted to the ADPCM of the
    // VT32 or to 8-bit PCM (option of the project), at the rate of the voice : they don't have the same one.
    // There is no volume control. A new note stops the voice, writes the address of the sample and
    // starts it. See Vt32Apu.cs.
    public class ChannelStateVt32 : ChannelState
    {
        private int  voiceIdx;
        private int  rateIdx;
        private bool pcm;

        public ChannelStateVt32(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx, bool pcm) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.voiceIdx = channelType - ChannelType.Vt32Sample1;
            this.rateIdx = rateIdx;
            this.pcm = pcm;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Vt32Stop(apuIdx, voiceIdx);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var instrument = note.Instrument;
                var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetVt32Data(mapping.Pitch, palPlayback, voiceIdx, rateIdx, pcm) : null;

                if (data != null && data.Length > 0)
                    NesApu.Vt32Start(apuIdx, voiceIdx, data, pcm, mapping.Loop);
                else
                    NesApu.Vt32Stop(apuIdx, voiceIdx);
            }

            base.UpdateAPU();
        }
    }
}
