using System;
using System.Diagnostics;
using System.Linq;

namespace FamiStudio
{
    // Hears the panning of the export dialog while editing. The emulation has a single output for all the channels, so the song is played
    // once more for each position that is in use (left, center...). Each copy only sounds with the channels that are there, and all of them
    // go in step with the player of the song. It's the same thing that the export does, but with 1 copy per position and not per channel.
    public class StereoPreview
    {
        private class Voice : BasePlayer
        {
            public Voice(int index, long mask, bool pal, bool stereo, int sampleRate) : base(NesApu.APU_WAV_EXPORT + index, pal, stereo, sampleRate)
            {
                tndMode = NesApu.TND_MODE_SEPARATE; // Like the export.
                emulatedChannelMask = mask;
            }

            // Only the main player has registers to show.
            protected override void ReadBackRegisterValues()
            {
            }

            public void Advance(NoteLocation location, int speed)
            {
                playLocation = location;
                famitrackerSpeed = speed;
                AdvanceChannels();
            }

            public void Update()
            {
                UpdateChannels();
            }

            public void SetSeeking(bool seek)
            {
                if (seek)
                    StartSeeking();
                else
                    StopSeeking();
            }

            public new void EndSeekFrame()
            {
                base.EndSeekFrame();
            }

            public short[] EndFrame(long mask)
            {
                channelMask = mask & emulatedChannelMask;
                UpdateChannelsMuting();
                return EndFrame();
            }
        }

        public const int CenterPanning = 50;

        private readonly bool pal;
        private readonly bool stereo; // If the project already is in stereo (EPSM).
        private readonly int sampleRate;
        private Voice[] voices = Array.Empty<Voice>();
        private int[] channelVoices = Array.Empty<int>(); // The voice that has each channel.
        private volatile int[] panning = Array.Empty<int>();

        public StereoPreview(bool pal, bool stereo, int sampleRate)
        {
            this.pal = pal;
            this.stereo = stereo;
            this.sampleRate = sampleRate;
        }

        // Returns false if a channel has left the others that were in the same place : it can't be alone until the song starts again.
        public bool SetPanning(int[] pan)
        {
            panning = pan;

            for (int i = 0; i < Math.Min(pan.Length, channelVoices.Length); i++)
            {
                if (pan[i] != pan[Array.IndexOf(channelVoices, channelVoices[i])])
                    return false;
            }

            return true;
        }

        public void Begin(Song song, bool accurateSeek, long channelMask)
        {
            var pan = panning;
            Debug.Assert(pan.Length == song.Channels.Length);

            // With more positions than copies, the ones with fewer channels go to the closest place.
            var positions = pan.GroupBy(p => p).OrderByDescending(g => g.Count()).Take(NesApu.NUM_WAV_EXPORT_APU).Select(g => g.Key).ToArray();
            channelVoices = pan.Select(p => Array.IndexOf(positions, positions.MinBy(q => Math.Abs(q - p)))).ToArray();

            // With everything in the same place, the sound of the main player is enough.
            voices = new Voice[positions.Length <= 1 ? 0 : positions.Length];

            for (int i = 0; i < voices.Length; i++)
            {
                var mask = 0L;
                for (int j = 0; j < channelVoices.Length; j++)
                {
                    if (channelVoices[j] == i)
                        mask |= 1L << j;
                }

                voices[i] = new Voice(i, mask, pal, stereo, sampleRate) { AccurateSeek = accurateSeek, ChannelMask = channelMask & mask };
                voices[i].BeginPlaySong(song);
            }
        }

        public void Advance(NoteLocation location, int speed)
        {
            foreach (var v in voices)
                v.Advance(location, speed);
        }

        public void Update()
        {
            foreach (var v in voices)
                v.Update();
        }

        public void SetSeeking(bool seek)
        {
            foreach (var v in voices)
                v.SetSeeking(seek);
        }

        public void EndSeekFrame()
        {
            foreach (var v in voices)
                v.EndSeekFrame();
        }

        public void ForceInstrumentsReload()
        {
            foreach (var v in voices)
                v.ForceInstrumentsReload();
        }

        public short[] EndFrame(short[] mainSamples, long channelMask)
        {
            var pan = panning;
            var mix = new float[mainSamples.Length / (stereo ? 2 : 1) * 2];

            if (voices.Length == 0)
            {
                Mix(mix, mainSamples, pan.Length == 0 ? CenterPanning : pan[0]);
            }
            else
            {
                for (int i = 0; i < voices.Length; i++)
                    Mix(mix, voices[i].EndFrame(channelMask), pan[Array.IndexOf(channelVoices, i)]);
            }

            var result = new short[mix.Length];
            for (int i = 0; i < mix.Length; i++)
                result[i] = (short)Utils.Clamp((int)MathF.Round(mix[i]), short.MinValue, short.MaxValue);

            return result;
        }

        private void Mix(float[] mix, short[] samples, int position)
        {
            GetVolumes(position / 100.0f, out var left, out var right);

            var step = stereo ? 2 : 1;
            var count = Math.Min(mix.Length / 2, samples.Length / step);

            Debug.Assert(samples.Length == mix.Length / 2 * step);

            for (int i = 0; i < count; i++)
            {
                mix[i * 2 + 0] += samples[i * step] * left;
                mix[i * 2 + 1] += samples[i * step + step - 1] * right;
            }
        }

        // From 0 (left) to 1 (right). In the center, both sides have all the volume.
        public static void GetVolumes(float pan, out float left, out float right)
        {
            left  = 1.0f - Utils.Clamp( 2.0f * (pan - 0.5f), 0.0f, 1.0f);
            right = 1.0f - Utils.Clamp(-2.0f * (pan - 0.5f), 0.0f, 1.0f);
        }
    }
}
