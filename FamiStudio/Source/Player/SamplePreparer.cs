using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace FamiStudio
{
    // FamicloneStudio : converts the samples of a project for the ADPCM and speech chips while you look at it, so it plays right away when you
    // press play. It never makes a sound. What isn't ready by then is converted by the player, as always.
    public class SamplePreparer : BasePlayer
    {
        private static readonly object workLock = new object();
        private static SamplePreparer current;
        private static int numThreads;

        private readonly Queue<ChipSample> queue;

        private SamplePreparer(Project project, Song firstSong, bool pal) : base(NesApu.APU_WAV_EXPORT, pal, false)
        {
            LoadChipOptions(project);

            // The song on the screen goes first. The long samples too, so all the threads finish at about the same time.
            var songs = project.Songs.OrderBy(s => s != firstSong);
            queue = new Queue<ChipSample>(songs.SelectMany(s => GetChipSamples(s).OrderByDescending(i => i.sample.ProcessedPcmLength)).Distinct());
        }

        // Call it from the main thread, when a project is open or changes. What was left of the last call is forgotten.
        public static void Start(Project project, Song firstSong, bool pal)
        {
            var preparer = new SamplePreparer(project, firstSong, pal);

            lock (workLock)
            {
                current = preparer;

                // Not too many, there are other programs. The player uses more.
                var maxThreads = Math.Min((NumConversionThreads + 1) / 2, preparer.queue.Count);

                while (numThreads < maxThreads)
                {
                    numThreads++;
                    new Thread(Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "SamplePreparer" }.Start();
                }
            }
        }

        public static void Stop()
        {
            lock (workLock)
                current = null;
        }

        private static void Run()
        {
            while (true)
            {
                SamplePreparer preparer;
                ChipSample i;

                lock (workLock)
                {
                    preparer = current;

                    if (preparer == null || !preparer.queue.TryDequeue(out i))
                    {
                        numThreads--;
                        return;
                    }
                }

                try
                {
                    preparer.GetChipSample(i.channelType, i.sample, i.pitch, i.loop, out _);
                }
                catch
                {
                    // If it's a real problem, it will be seen when the song is played.
                }
            }
        }
    }
}
