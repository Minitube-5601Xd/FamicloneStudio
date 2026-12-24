namespace FamiStudio
{
    // FamiStudio: Dream Update : PCM channels of the DRIPGAME mapper (2 of them).
    //
    // Plays the samples with 8 bits, at the rate of the note. The volume track and the volume envelope of the instrument
    // work, but the volume 0 of this chip isn't silent. See DripGameApu.cs.
    public class ChannelStateDripGame : ChannelStateSample
    {
        private readonly int voiceIdx;
        private int lastVolume = -1;

        public ChannelStateDripGame(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            voiceIdx = channelType - ChannelType.DripGamePcm1;
        }

        protected override void StartSample(object data, int param, bool loop) => NesApu.DripGameStart(apuIdx, voiceIdx, (byte[])data, param, loop);
        protected override void StopSample() => NesApu.DripGameStop(apuIdx, voiceIdx);

        protected override void UpdateVolume()
        {
            var volume = GetVolume();
            if (volume != lastVolume)
            {
                NesApu.DripGameSetVolume(apuIdx, voiceIdx, volume);
                lastVolume = volume;
            }
        }
    }
}
