using System;

namespace FamiStudio
{
    public class ChannelStateTriangle : ChannelState
    {
        int regOffset = 0;

        public ChannelStateTriangle(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            // FamiStudio: Dream Update : The VT02 XOP2 triangle is identical, at $4028.
            regOffset = channelType == ChannelType.Vt02Triangle ? NesApu.VT02_REG_OFFSET : 0;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                WriteRegister(NesApu.APU_TRI_LINEAR + regOffset, 0x80);
            }
            else if (note.IsMusical)
            {
                var period = GetPeriod();
                var volume = GetVolume();

                WriteRegister(NesApu.APU_TRI_LO + regOffset, (period >> 0) & 0xff);
                WriteRegister(NesApu.APU_TRI_HI + regOffset, (period >> 8) & 0x07);
                WriteRegister(NesApu.APU_TRI_LINEAR + regOffset, 0x80 | volume);
            }

            base.UpdateAPU();
        }
    }
}
