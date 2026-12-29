using System.Diagnostics;

namespace FamiStudio
{
    // FamicloneStudio : a wave voice of the DPCM polyphony, see PolyDpcm.cs.
    public class ChannelStatePolyDpcm : ChannelState
    {
        private readonly int voiceIdx;
        private int waveIndex = -1;
        private byte[] wave;

        public ChannelStatePolyDpcm(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal) : base(player, apuIdx, channelType, tuning, pal)
        {
            voiceIdx = channelType - ChannelType.PolyDpcm1;
        }

        protected override void LoadInstrument(Instrument instrument)
        {
            Debug.Assert(instrument == null || instrument.IsPolyDpcm);
            waveIndex = -1; // The wave may have changed too.
        }

        public override int GetEnvelopeFrame(int envIdx)
        {
            return envIdx == EnvelopeType.FdsWaveform ? waveIndex * PolyDpcmMixer.WaveLength + NesApu.GetPolyDpcmWavePos(apuIdx, voiceIdx) : base.GetEnvelopeFrame(envIdx);
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.PolyDpcmSetVoice(apuIdx, voiceIdx, 0, 0, null);
            }
            else if (note.IsMusical)
            {
                var newWaveIndex = envelopeIdx[EnvelopeType.WaveformRepeat];

                if (newWaveIndex != waveIndex)
                {
                    wave = envelopes[EnvelopeType.FdsWaveform]?.GetChunk(newWaveIndex);
                    waveIndex = newWaveIndex;
                }

                NesApu.PolyDpcmSetVoice(apuIdx, voiceIdx, (ushort)GetPeriod(), wave != null ? GetVolume() : 0, wave);
            }

            base.UpdateAPU();
        }

        protected override void ResetPhase()
        {
            NesApu.PolyDpcmResetPhase(apuIdx, voiceIdx);
        }
    }

    // The DPCM channel of the project, when it shares the real one with the wave voices.
    public class ChannelStatePolyDpcmSample : ChannelState
    {
        private readonly int numVoices; // The wave voices, they decide how much room there is for the sample.

        public ChannelStatePolyDpcmSample(IPlayerInterface player, int apuIdx, int channelType, int tuning, bool pal, int numWaveVoices) : base(player, apuIdx, channelType, tuning, pal)
        {
            numVoices = numWaveVoices;
        }

        public override void UpdateAPU()
        {
            if (note.IsStop)
            {
                NesApu.PolyDpcmStartSample(apuIdx, null, false);
            }
            else if (note.IsMusical && noteTriggered)
            {
                var mapping = note.Instrument?.GetDPCMMapping(note.Value);
                NesApu.PolyDpcmStartSample(apuIdx, mapping?.Sample?.GetPolyDpcmData(mapping.Pitch, palPlayback, mapping.Loop, numVoices), mapping != null && mapping.Loop);
            }

            base.UpdateAPU();
        }
    }
}
