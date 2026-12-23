namespace FamiStudio
{
    // FamiStudio: Dream Update : PCM channels of the DRIPGAME mapper (2 of them).
    //
    // Plays the DPCM sample mappings of the instrument with 8 bits, at the rate of the note. The volume track and the volume envelope
    // of the instrument work, but the volume 0 of this chip isn't silent. See DripGameApu.cs.
    public class ChannelStateDripGame : ChannelState
    {
        private readonly int voiceIdx;
        private readonly int rateIdx;
        private int lastVolume = -1;

        public ChannelStateDripGame(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.voiceIdx = channelType - ChannelType.DripGamePcm1;
            this.rateIdx = rateIdx;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.DripGameStop(apuIdx, voiceIdx);
            }
            else if (note.IsMusical)
            {
                var volume = GetVolume();
                if (volume != lastVolume)
                {
                    NesApu.DripGameSetVolume(apuIdx, voiceIdx, volume);
                    lastVolume = volume;
                }

                if (noteTriggered)
                {
                    var instrument = note.Instrument;
                    var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                    var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetDripGameData(mapping.Pitch, palPlayback, rateIdx) : null;

                    if (data != null && data.Length > 0)
                        NesApu.DripGameStart(apuIdx, voiceIdx, data, DripGameApu.GetPeriod(mapping.Pitch, palPlayback, rateIdx), mapping.Loop);
                    else
                        NesApu.DripGameStop(apuIdx, voiceIdx);
                }
            }

            base.UpdateAPU();
        }
    }
}
