using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : VT369 ADPCM channels (4 voices).
    //
    // Each sample is converted to the ADPCM of the VT369, at the rate of its sound driver (option of the project).
    // Unlike most of the sample channels, each voice has a 7-bit volume, so the volume track and the volume envelope of the
    // instrument work. See Vt369Apu.cs.
    public class ChannelStateVt369 : ChannelStateSample
    {
        private readonly int voiceIdx;
        private int lastVolume = -1;

        public ChannelStateVt369(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            voiceIdx = channelType - ChannelType.Vt369Adpcm1;
        }

        protected override void StartSample(object data, int param, bool loop) => NesApu.Vt369Start(apuIdx, voiceIdx, (byte[])data, loop);
        protected override void StopSample() => NesApu.Vt369Stop(apuIdx, voiceIdx);

        protected override void UpdateVolume()
        {
            var volume = (int)Math.Round(GetVolume() * Vt369Apu.MaxVolume / 15.0);
            if (volume != lastVolume)
            {
                NesApu.Vt369SetVolume(apuIdx, voiceIdx, volume);
                lastVolume = volume;
            }
        }
    }
}
