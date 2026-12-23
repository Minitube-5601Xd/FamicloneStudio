using System.Diagnostics;

namespace FamiStudio
{
    public class ChannelStateNoise : ChannelState
    {
        int regOffset = 0;

        public ChannelStateNoise(IPlayerInterface player, int apuIdx, int channelIdx, int tuning, bool pal) : base(player, apuIdx, channelIdx, tuning, pal)
        {
            // FamiStudio: Dream Update : The VT02 XOP2 noise is identical, at $402C.
            regOffset = channelIdx == ChannelType.Vt02Noise ? NesApu.VT02_REG_OFFSET : 0;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                WriteRegister(NesApu.APU_NOISE_VOL + regOffset, 0xf0);
            }
            else if (note.IsMusical)
            {
                var slide  = slideShift < 0 ? (slidePitch >> -slideShift) : (slidePitch << slideShift); // Remove the fraction part.
                var volume = GetVolume();
                var duty   = GetDuty();
                var period = (int)(((note.Value + slide + envelopeValues[EnvelopeType.Arpeggio]) & 0x0f) ^ 0x0f) | ((duty << 7) & 0x80);

                WriteRegister(NesApu.APU_NOISE_LO + regOffset, period);
                WriteRegister(NesApu.APU_NOISE_VOL + regOffset, 0x30 | volume);
            }

            base.UpdateAPU();
        }
    }
}
