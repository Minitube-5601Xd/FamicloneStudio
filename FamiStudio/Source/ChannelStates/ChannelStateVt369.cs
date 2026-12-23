using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : VT369 ADPCM channels (4 voices).
    //
    // Plays the DPCM sample mappings of the instrument. Each sample is converted to the ADPCM
    // of the VT369, at the rate of its sound driver (option of the project). Unlike the other sample
    // channels, each voice has a 7-bit volume, so the volume track and the volume envelope of the
    // instrument work. See Vt369Apu.cs.
    public class ChannelStateVt369 : ChannelState
    {
        private int voiceIdx;
        private int rateIdx;
        private int mix;
        private int lastVolume = -1;

        public ChannelStateVt369(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int rateIdx, int mix) : base(player, apuIdx, channelType, tuning, pal)
        {
            this.voiceIdx = channelType - ChannelType.Vt369Adpcm1;
            this.rateIdx = rateIdx;
            this.mix = mix;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.Vt369Stop(apuIdx, voiceIdx);
            }
            else if (note.IsMusical)
            {
                var volume = (int)Math.Round(GetVolume() * Vt369Apu.MaxVolume / 15.0);
                if (volume != lastVolume)
                {
                    NesApu.Vt369SetVolume(apuIdx, voiceIdx, volume);
                    lastVolume = volume;
                }

                if (noteTriggered)
                {
                    var instrument = note.Instrument;
                    var mapping = instrument != null ? instrument.GetDPCMMapping(note.Value) : null;
                    var data = mapping != null && mapping.Sample != null ? mapping.Sample.GetVt369Data(mapping.Pitch, palPlayback, rateIdx, mapping.Loop && mix != Vt369Apu.Mix16Bits) : null;

                    if (data != null && data.Length > 0)
                        NesApu.Vt369Start(apuIdx, voiceIdx, data, mapping.Loop);
                    else
                        NesApu.Vt369Stop(apuIdx, voiceIdx);
                }
            }

            base.UpdateAPU();
        }
    }
}
