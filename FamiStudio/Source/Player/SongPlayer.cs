using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace FamiStudio
{
    public class SongPlayer : AudioPlayer
    {
        private readonly StereoPreview stereoPreview; // Null if the panning of the export dialog isn't heard while editing.

        public SongPlayer(IAudioStream stream, bool pal, int sampleRate, bool stereo, int numFrames, bool previewPanning = false) : base(stream, NesApu.APU_SONG, pal, sampleRate, stereo, numFrames)
        {
            loopMode = LoopMode.LoopPoint;

            if (previewPanning)
                stereoPreview = new StereoPreview(pal, stereo, sampleRate);
        }

        // From 0 (left) to 100 (right), 1 for each channel. Returns false if it will only be right after starting the song again.
        public bool SetPanning(int[] panning)
        {
            return stereoPreview == null || stereoPreview.SetPanning(panning);
        }

        // The copies of the song that the stereo preview plays do the same thing at the same time as this one.
        public override void BeginPlaySong(Song s)
        {
            base.BeginPlaySong(s);
            stereoPreview?.Begin(s, accurateSeek, ChannelMask);
        }

        protected override void AdvanceChannels()
        {
            base.AdvanceChannels();
            stereoPreview?.Advance(playLocation, famitrackerSpeed);
        }

        protected override void UpdateChannels()
        {
            base.UpdateChannels();
            stereoPreview?.Update();
        }

        protected override void StartSeeking()
        {
            base.StartSeeking();
            stereoPreview?.SetSeeking(true);
        }

        protected override void StopSeeking()
        {
            base.StopSeeking();
            stereoPreview?.SetSeeking(false);
        }

        protected override void EndSeekFrame()
        {
            base.EndSeekFrame();
            stereoPreview?.EndSeekFrame();
        }

        public override void ForceInstrumentsReload()
        {
            base.ForceInstrumentsReload();
            stereoPreview?.ForceInstrumentsReload();
        }

        protected override FrameAudioData GetFrameAudioData()
        {
            var data = base.GetFrameAudioData();
            data.stereoSamples = stereoPreview?.EndFrame(data.samples, ChannelMask);
            return data;
        }

        public override void Shutdown()
        {
            Stop();
            base.Shutdown();
        }

        public void Start(Song song)
        {
            if (audioStream == null)
                return;

            var startNote = playPosition;

            BeginPlaySong(song);

            if (startNote > 0)
            {
                if (accurateSeek)
                {
                    abortSeek = false;
                    seekTask = Task.Factory.StartNew(() => { while (SeekTo(startNote) && !abortSeek); });
                    return;
                }
                else
                {
                    while (SeekTo(startNote));
                }
            }

            StartInternal();
        }

        public void StartIfSeekComplete()
        {
            if (IsSeeking && seekTask.IsCompleted)
            {
                seekTask = null;
                StartInternal();
            }
        }

        private void StartInternal()
        {
            if (UsesEmulationThread)
            {
                Debug.Assert(emulationThread == null);
                Debug.Assert(emulationQueue.Count == 0);

                ResetThreadingObjects();

                emulationThread = new Thread(EmulationThread);
                emulationThread.Start();
            }

            audioStream.Stop(); // Extra safety
            audioStream.Start(AudioBufferFillCallback, AudioStreamStartingCallback);
        }

        public void Stop()
        {
            if (IsSeeking)
            {
                abortSeek = true;
                seekTask.Wait();
                seekTask = null;
            }

            if (UsesEmulationThread)
            {
                // Keeping a local variable of the thread since the song may
                // end naturally and may set playerThread = null after we have set
                // the stop event.
                var thread = emulationThread;
                if (thread != null)
                {
                    stopEvent.Set();
                    thread.Join();
                    Debug.Assert(emulationThread == null);
                }
            }

            // This is needed to prevent a deadlock in case we were in the middle priming 
            //the emulation queue in "AudioStreamStartingCallback". 
            reachedEnd = true;

            audioStream?.Stop();

            if (UsesEmulationThread)
            {
                // When stopping, reset the play position to the first frame in the queue,
                // this prevent the cursor from jumping ahead when playing/stopping quickly
                playPosition = PlayPosition;
                emulationQueue.Clear();
            }
        }

#if false // Enable to debug oscilloscope triggers for a specific channel of a song.
        protected override FrameAudioData GetFrameAudioData()
        {
            var data = base.GetFrameAudioData();
            data.triggerSample = NesApu.GetChannelTrigger(apuIndex, ExpansionType.Vrc7, 0);
            return data;
        }
#endif

        protected override bool EmulateFrame()
        {
            var advanced = PlaySongFrame();

            // When reaching the end of a non looping song, push a null to signal to stop the stream.
            if (!advanced && UsesEmulationThread)
                emulationQueue.Enqueue(null);

            return advanced;
        }
        
        private void EmulationThread(object o)
        {
            var waitEvents = new WaitHandle[] { stopEvent, emulationSemaphore };

            while (true)
            {
                if (WaitHandle.WaitAny(waitEvents) == 0)
                    break;

                if (!EmulateFrame())
                    break;
            }

            emulationThread = null;
        }
    };
}
