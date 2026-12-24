namespace FamiStudio
{
    // FamiStudio: Dream Update : VT32 sample channels (2 voices).
    //
    // Each sample is converted to the ADPCM of the VT32 or to 8-bit PCM (option of the project), at the rate of the voice :
    // they don't have the same one. There is no volume control. A new note stops the voice, writes the address of the
    // sample and starts it. See Vt32Apu.cs.
    public class ChannelStateVt32 : ChannelStateSample
    {
        private readonly int voiceIdx;

        public ChannelStateVt32(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            voiceIdx = channelType - ChannelType.Vt32Sample1;
        }

        protected override void StartSample(object data, int param, bool loop) => NesApu.Vt32Start(apuIdx, voiceIdx, (byte[])data, param != 0, loop);
        protected override void StopSample() => NesApu.Vt32Stop(apuIdx, voiceIdx);
    }
}
