using System;

namespace FamiStudio
{
    // FamicloneStudio : PCM voices of the MXM-1 (8 of them).
    //
    // The samples stay at the rate of the note and the chip does the rest, with its own filter. Each voice has a 6-bit volume, so the
    // volume track and the volume envelope of the instrument work. See Mxm1Apu.cs.
    public class ChannelStateMxm1 : ChannelStateSample
    {
        private readonly int voiceIdx;
        private int lastVolume = -1;

        public ChannelStateMxm1(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            voiceIdx = channelType - ChannelType.Mxm1Pcm1;
        }

        protected override void StartSample(object data, int param, bool loop)
        {
            // Stopping a note leaves the volume at 0.
            NesApu.Mxm1SetVolume(apuIdx, voiceIdx, lastVolume);
            NesApu.Mxm1Start(apuIdx, voiceIdx, (byte[])data, param, loop);
        }

        protected override void StopSample() => NesApu.Mxm1Stop(apuIdx, voiceIdx);

        protected override void UpdateVolume()
        {
            var volume = (int)Math.Round(GetVolume() * Mxm1Chip.MaxVolume / 15.0);
            if (volume != lastVolume)
            {
                NesApu.Mxm1SetVolume(apuIdx, voiceIdx, volume);
                lastVolume = volume;
            }
        }
    }
}
