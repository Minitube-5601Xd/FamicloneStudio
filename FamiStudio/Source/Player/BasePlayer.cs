using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace FamiStudio
{
    public enum LoopMode
    {
        LoopPoint,
        Song,
        Pattern,
        None,
        Max
    };

    public interface IPlayerInterface
    {
        void NotifyInstrumentLoaded(Instrument instrument, long channelTypeMask);
        void NotifyRegisterWrite(int apuIndex, int reg, int data, int metadata = 0);
        int GetN163AutoWavePosition(Instrument instrument);
        ChannelState GetChannelByType(int type); // Use sparingly, kind of hacky.
        object GetChipSample(int channelType, DPCMSample sample, int pitch, bool loop, out int param); // FamiStudio: Dream Update.
    }

    public class BasePlayer : IPlayerInterface
    {
        protected int apuIndex;
        protected NesApu.DmcReadDelegate dmcCallback;
        protected int sampleRate;
        protected int loopCount = 0;
        protected int maxLoopCount = -1;
        protected int frameNumber = 0;
        protected int playbackRate = 1; // 1 = normal, 2 = 1/2, 4 = 1/4, etc.
        protected int playbackRateCounter = 1;
        protected int minSelectedPattern = -1;
        protected int maxSelectedPattern = -1;
        protected int numPlayedPatterns = 0;
        protected bool famitrackerTempo = true;
        protected bool palPlayback = false;
        protected bool seeking = false;
        protected bool beat = false;
        protected bool stereo = false;
        protected bool accurateSeek = false;
        protected bool forceReadRegisterValues = false;
        protected volatile bool reachedEnd = false;
        protected int  tndMode = NesApu.TND_MODE_SINGLE;
        protected int  beatIndex = -1;
        protected Dictionary<int, int> n163AutoWavPosMap;
        protected Song song;
        protected ChannelState[] channelStates;
        protected LoopMode loopMode = LoopMode.Song;
        protected long channelMask = -1;
        protected long emulatedChannelMask = -1; // The chips with none of these channels don't take any time, nobody would hear them.
        protected volatile int playPosition = 0;
        protected NoteLocation playLocation = new NoteLocation(0, 0);
        protected NesApu.NesRegisterValues registerValues = new NesApu.NesRegisterValues();

        // Only used by FamiTracker tempo.
        protected int famitrackerTempoCounter = 0;
        protected int famitrackerSpeed = 6;

        // Only used by FamiStudio tempo.
        protected GrooveIterator grooveIterator;

        // Only used by FamiStudio tempo when doing adapted playback (NTSC -> PAL or vice-versa).
        protected byte[] tempoEnvelope;
        protected int tempoEnvelopeIndex;
        protected int tempoEnvelopeCounter;

        protected BasePlayer(int apu, bool pal, bool inStereo, int rate = 44100)
        {
            apuIndex = apu;
            sampleRate = rate;
            dmcCallback = new NesApu.DmcReadDelegate(NesApu.DmcReadCallback);
            stereo = inStereo;
            palPlayback = pal;
            registerValues.SetPalMode(pal);
        }

        public virtual void Shutdown()
        {
        }

        public long ChannelMask
        {
            get { return Thread.VolatileRead(ref channelMask); }
            set { Thread.VolatileWrite(ref channelMask, value); }
        }

        public LoopMode Loop
        {
            get { return loopMode; }
            set { loopMode = value; }
        }

        public bool AccurateSeek
        {
            get { return accurateSeek; }
            set { accurateSeek = value; }
        }

        public virtual int PlayPosition
        {
            get { return Math.Max(0, playPosition); }
            set { playPosition = value; }
        }

        public int PlayRate
        {
            get { return playbackRate; }
            set
            {
                Debug.Assert(value == 1 || value == 2 || value == 4);
                playbackRate = value;
            }
        }
        
        public void SetSelectionRange(int min, int max)
        {
            minSelectedPattern = min;
            maxSelectedPattern = max;
        }

        // Returns the number of frames to run (0, 1 or 2)
        protected int UpdateFamiStudioTempo()
        {
            if (!playLocation.IsValid || famitrackerTempo || song.Project.PalMode == palPlayback)
            {
                return 1;
            }
            else
            {
                if (--tempoEnvelopeCounter <= 0)
                {
                    tempoEnvelopeIndex++;

                    if (tempoEnvelope[tempoEnvelopeIndex] == 0x80)
                        tempoEnvelopeIndex = 1;

                    tempoEnvelopeCounter = tempoEnvelope[tempoEnvelopeIndex];

#if FALSE //DEBUG
                    if (song.Project.PalMode)
                        Debug.WriteLine("*** Will do nothing for 1 frame!");
                    else
                        Debug.WriteLine("*** Will run 2 frames!"); 
#endif

                    // A NTSC song playing on PAL will sometimes need to run 2 frames to keep up.
                    // A PAL song playing on NTSC will sometimes need to do nothing for 1 frame to avoid going too fast.
                    return palPlayback ? 2 : 0;
                }
                else
                {
                    return 1;
                }
            }
        }

        private void ResetFamiStudioTempo()
        {
            if (!famitrackerTempo)
            {
                var newGroove = song.GetPatternGroove(playLocation.PatternIndex);
                var newGroovePadMode = song.GetPatternGroovePaddingMode(playLocation.PatternIndex);

                FamiStudioTempoUtils.ValidateGroove(newGroove);

                grooveIterator = new GrooveIterator(newGroove, newGroovePadMode);

                tempoEnvelope = FamiStudioTempoUtils.GetTempoEnvelope(newGroove, newGroovePadMode, song.Project.PalMode);
                tempoEnvelopeCounter = tempoEnvelope[0];
                tempoEnvelopeIndex = 0;
            }
        }

        protected bool ShouldAdvanceSong()
        {
            if (!playLocation.IsValid) // Here we are really "before the first frame"
            {
                return true;
            }
            else
            {
                if (famitrackerTempo)
                {
                    return famitrackerTempoCounter <= 0;
                }
                else
                {
                    return !grooveIterator.IsPadFrame;
                }
            }
        }

        protected void UpdateTempo()
        {
            if (famitrackerTempo)
            {
                // Tempo/speed logic straight from Famitracker.
                var tempoDecrement = (song.FamitrackerTempo * 24) / famitrackerSpeed;
                var tempoRemainder = (song.FamitrackerTempo * 24) % famitrackerSpeed;

                if (famitrackerTempoCounter <= 0)
                {
                    int ticksPerSec = palPlayback ? 50 : 60;
                    famitrackerTempoCounter += (60 * ticksPerSec) - tempoRemainder;
                }

                famitrackerTempoCounter -= tempoDecrement;
            }
            else
            {
                grooveIterator.Advance();
            }
        }

        protected virtual void AdvanceChannels()
        {
            foreach (var channel in channelStates)
            {
                channel.Advance(song, playLocation, ref famitrackerSpeed);
            }
        }

        protected virtual void UpdateChannels()
        {
            // Main channel update, advance song, update APU, etc.
            foreach (var channel in channelStates)
            {
                channel.Update();
            }

            // This will do the phase resets (if any) this attempts to mimic the sound engine a bit more closely.
            foreach (var channel in channelStates)
            {
                channel.PostUpdate();
            }
        }

        protected void EnableChannelType(int channelType, bool enable)
        {
            var exp = ChannelType.GetExpansionTypeForChannelType(channelType);
            var idx = ChannelType.GetExpansionChannelIndexForChannelType(channelType);

            NesApu.EnableChannel(apuIndex, exp, idx, enable ? 1 : 0);
        }

        protected void InitAndResetApu(Project project)
        {
            var expMixerSettings = new ExpansionMixer[ExpansionType.Count];

            // Apply project overrides.
            for (int i = 0; i < expMixerSettings.Length; i++)
            {
                expMixerSettings[i] = project.AllowMixerOverride && project.ExpansionMixerSettings[i].Override ?
                    project.ExpansionMixerSettings[i] :
                    Settings.ExpansionMixerSettings[i];
            }

            // With the balance of the cartridges, the voice of the uPD7756 stays where it is and the rest goes down.
            var upd7756Balance = project.UsesUpd7756Expansion && project.Upd7756CartridgeLevel ? Upd7756Apu.CartridgeLevelDb : 0.0f;

            NesApu.SetConsoleSound(apuIndex, project.ConsoleSound);
            NesApu.SetPolyDpcmVoices(apuIndex, project.PolyDpcmVoices);

            NesApu.InitAndReset(
                apuIndex, 
                sampleRate, 
                Settings.GlobalVolumeDb - upd7756Balance,
                project.OverrideBassCutoffHz ? project.BassCutoffHz : Settings.BassCutoffHz, 
                expMixerSettings,
                palPlayback, 
                Settings.N163Mix,
                tndMode, 
                project.ExpansionAudioMask, 
                project.ExpansionNumN163Channels, 
                dmcCallback);

            // Both are set once, before anything plays.
            var vt32 = NesApu.GetVt32Apu(apuIndex);
            if (vt32 != null)
                vt32.SetRate(project.Vt32Rate);

            var vt369 = NesApu.GetVt369Apu(apuIndex);
            if (vt369 != null)
            {
                vt369.TimerDivider = Vt369Apu.TimerDividers[project.Vt369Rate];
                vt369.Mix = project.Vt369Mix;
            }

            NesApu.GetUpd7756Apu(apuIndex)?.SetCartridgeLevel(project.Upd7756CartridgeLevel);
            NesApu.GetM50805Apu(apuIndex)?.SetCircuit(project.M50805Circuit);
            NesApu.GetAsderApu(apuIndex)?.SetBoardEnabled(project.AsderBoard);
            NesApu.GetMxm1Apu(apuIndex)?.SetEcho(project.Mxm1Echo, project.Mxm1EchoTime);
            NesApu.GetMsm6585Apu(apuIndex)?.SetFilterEnabled(project.Msm6585Filter);
            NesApu.GetWr550400Apu(apuIndex)?.SetRate(project.Wr550400Rate);

            var cf4Dac = NesApu.GetCf4DacApu(apuIndex);
            if (cf4Dac != null)
            {
                cf4Dac.SetRate(project.Cf4DacRate);
                cf4Dac.SetFilterEnabled(project.Cf4DacFilter);
            }
        }

        protected virtual void UpdateChannelsMuting()
        {
            for (int i = 0; i < channelStates.Length; i++)
            {
                var state = channelStates[i];

                EnableChannelType(state.InnerChannelType, (channelMask & (1L << i)) != 0);
            }
        }

        // The chips that have at least one channel that can be heard.
        private int GetEmulatedExpansionMask(Project project)
        {
            var channelTypes = project.GetActiveChannelList();
            var mask = 0;

            for (int i = 0; i < channelTypes.Length; i++)
            {
                if ((emulatedChannelMask & (1L << i)) != 0)
                    mask |= ExpansionType.GetMaskFromValue(ChannelType.GetExpansionTypeForChannelType(channelTypes[i]));
            }

            return mask;
        }

        public virtual void BeginPlaySong(Song s)
        {
            Debug.Assert(s.Project.OutputsStereoAudio == stereo);

            song = s;
            song.Project.AutoAssignN163WavePositions(out n163AutoWavPosMap);
            PrepareAdpcmSamples(song);
            famitrackerTempo = song.UsesFamiTrackerTempo;
            famitrackerSpeed = song.FamitrackerSpeed;
            playLocation = NoteLocation.Invalid; // This means "before the first frame".
            frameNumber = 0;
            famitrackerTempoCounter = 0;
            channelStates = CreateChannelStates(song.Project, apuIndex, song.Project.Tuning, palPlayback, song.Project.ExpansionNumN163Channels);
            reachedEnd = false;
            playbackRateCounter = 1;
            tempoEnvelopeCounter = 0;

            InitAndResetApu(song.Project);
            NesApu.SetEmulatedExpansions(apuIndex, GetEmulatedExpansionMask(song.Project));
            UpdateChannelsMuting();
            NesApu.StartPolyDpcm(apuIndex);

            var upd7756 = NesApu.GetUpd7756Apu(apuIndex);
            if (upd7756 != null)
                upd7756.ProjectRomSize = GetUpd7756ProjectRomSize(song.Project, palPlayback);

            var m50805 = NesApu.GetM50805Apu(apuIndex);
            if (m50805 != null)
                m50805.ProjectBits = GetM50805ProjectBits(song.Project, palPlayback);
        }

        public bool SeekTo(int startNote)
        {
            Debug.Assert(startNote > 0);

            StartSeeking();

            var stillSeeking = true;

            while (true)
            {
                // We 1 frame before the target so that we "advance" to the correct frame on the first PlaySongFrame().
                var reachedStartNote = playLocation.IsValid && playLocation.ToAbsoluteNoteIndex(song) >= startNote - 1;
                if (reachedStartNote || !PlaySongFrameInternal(true))
                {
                    stillSeeking = false;
                    break;
                }

                // In accurate seek mode, this can be slow, so the caller must call in a loop until we return false.
                if (accurateSeek)
                {
                    EndSeekFrame();
                    break;
                }
            }

            StopSeeking();

            return stillSeeking;
        }

        protected bool PlaybackRateShouldSkipFrame(bool seeking)
        {
            if (seeking)
                return false;

            if (--playbackRateCounter > 0)
                return true;

            Debug.Assert(playbackRateCounter == 0);
            playbackRateCounter = playbackRate;
            return false;
        }

        protected bool PlaySongFrameInternal(bool seeking)
        {
            ClearBeat();

            //Debug.WriteLine($"PlaySongFrameInternal {playPosition}!");
            //Debug.WriteLine($"PlaySongFrameInternal {song.GetPatternStartNote(playPattern) + playNote}!");

            if (PlaybackRateShouldSkipFrame(seeking))
                return true;

            int numFramesToRun = UpdateFamiStudioTempo();

            for (int i = 0; i < numFramesToRun; i++)
            {
                if (ShouldAdvanceSong())
                {
                    //Debug.WriteLine($"  Seeking Frame {song.GetPatternStartNote(playPattern) + playNote}!");

                    if (!AdvanceSong(song.Length, seeking ? LoopMode.None : loopMode))
                    {
                        reachedEnd = true;
                        return false;
                    }

                    AdvanceChannels();
                }

                UpdateChannels();
                UpdateTempo();

#if DEBUG
                if (i > 0)
                {
                    var noteLength = song.GetPatternNoteLength(playLocation.PatternIndex);
                    if ((playLocation.NoteIndex % noteLength) == 0 && noteLength != 1)
                        Debug.WriteLine("*********** INVALID SKIPPED NOTE!");
                }
#endif
            }

            if (!seeking)
                playPosition = playLocation.ToAbsoluteNoteIndex(song);

            frameNumber++;

            return true;
        }

        public bool PlaySongFrame()
        {
            BeginFrame();

            if (!PlaySongFrameInternal(false))
                return false;

            UpdateChannelsMuting();
            EndFrame();

            return true;
        }

        protected virtual void StartSeeking()
        {
            seeking = true;
            if (!accurateSeek)
                NesApu.StartSeeking(apuIndex);
        }

        protected virtual void StopSeeking()
        {
            if (!accurateSeek)
                NesApu.StopSeeking(apuIndex);
            seeking = false;
        }

        protected bool AdvanceSong(int songLength, LoopMode loopMode)
        {
            bool advancedPattern = false;

            // Pretend we "advance" to the first note on the first frame.
            if (!playLocation.IsValid)
            {
                playLocation = new NoteLocation(0, 0);
                advancedPattern = true;
            }
            else
            {
                if (++playLocation.NoteIndex >= song.GetPatternLength(playLocation.PatternIndex))
                {
                    playLocation.NoteIndex = 0;

                    if (loopMode != LoopMode.Pattern)
                    {
                        playLocation.PatternIndex++;
                        advancedPattern = true;
                    }
                    else
                    {
                        // Make sure the selection is valid, updated on another thread, so could be sketchy.
                        var minPatternIdx = minSelectedPattern;
                        var maxPatternIdx = maxSelectedPattern;

                        if (minPatternIdx >= 0 &&
                            maxPatternIdx >= 0 &&
                            maxPatternIdx >= minPatternIdx &&
                            minPatternIdx < song.Length)
                        {
                            if (playLocation.PatternIndex + 1 > maxPatternIdx)
                            {
                                playLocation.PatternIndex = minPatternIdx;
                            }
                            else
                            {
                                playLocation.PatternIndex++;
                                advancedPattern = true;
                            }
                        }
                    }
                }

                if (playLocation.PatternIndex >= songLength)
                {
                    if (maxLoopCount > 0 && ((loopMode == LoopMode.LoopPoint && song.LoopPoint >= 0) || loopMode == LoopMode.Song) && ++loopCount >= maxLoopCount)
                    {
                        return false;
                    }

                    if (loopMode == LoopMode.LoopPoint) // This loop mode is actually unused.
                    {
                        if (song.LoopPoint >= 0)
                        {
                            playLocation.PatternIndex = song.LoopPoint;
                            playLocation.NoteIndex = 0;
                            advancedPattern = true;
                        }
                        else
                        {
                            return false;
                        }
                    }
                    else if (loopMode == LoopMode.Song)
                    {
                        playLocation.PatternIndex = Math.Max(0, song.LoopPoint);
                        playLocation.NoteIndex = 0;
                        advancedPattern = true;
                    }
                    else if (loopMode == LoopMode.None)
                    {
                        return false;
                    }
                }
            }

            if (advancedPattern)
            {
                numPlayedPatterns++;
                ResetFamiStudioTempo();
            }

            UpdateBeat();

            return true;
        }

        private void ClearBeat()
        {
            beat = false;
        }

        private void UpdateBeat()
        {
            if (!seeking)
            {
                var beatLength = song.GetPatternBeatLength(playLocation.PatternIndex);

                beat = playLocation.NoteIndex % beatLength == 0;
                beatIndex = playLocation.NoteIndex / beatLength;
            }
            else
            {
                beat = false;
                beatIndex = -1;
            }
        }

        // Options of the project being played (FamiStudio: Dream Update).
        private bool vt02PcmDma;
        private bool vt32Pcm;
        private int  vt32Rate;
        private int  vt369Rate;
        private int  vt369Mix;
        private int  adpcm3BitRate;
        private int  wr550400Rate;
        private int  cf4DacRate;
        private int  dripGameRate;
        private int  polyDpcmVoices; // 0 without polyphony.

        private ChannelState CreateChannelState(int apuIdx, int channelType, int expNumChannels, int tuning, bool pal)
        {
            switch (channelType)
            {
                case ChannelType.Square1:
                case ChannelType.Square2:
                    return new ChannelStateSquare(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Triangle:
                    return new ChannelStateTriangle(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Noise:
                    return new ChannelStateNoise(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Dpcm:
                    return polyDpcmVoices > 0 ? new ChannelStatePolyDpcmSample(this, apuIdx, channelType, tuning, pal, polyDpcmVoices) : new ChannelStateDpcm(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vrc6Square1:
                case ChannelType.Vrc6Square2:
                    return new ChannelStateVrc6Square(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vrc6Saw:
                    return new ChannelStateVrc6Saw(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vrc7Fm1:
                case ChannelType.Vrc7Fm2:
                case ChannelType.Vrc7Fm3:
                case ChannelType.Vrc7Fm4:
                case ChannelType.Vrc7Fm5:
                case ChannelType.Vrc7Fm6:
                    return new ChannelStateVrc7(this, apuIdx, channelType, tuning);
                case ChannelType.FdsWave:
                    return new ChannelStateFds(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Mmc5Square1:
                case ChannelType.Mmc5Square2:
                    return new ChannelStateMmc5Square(this, apuIdx, channelType, tuning, pal);
                case ChannelType.N163Wave1:
                case ChannelType.N163Wave2:
                case ChannelType.N163Wave3:
                case ChannelType.N163Wave4:
                case ChannelType.N163Wave5:
                case ChannelType.N163Wave6:
                case ChannelType.N163Wave7:
                case ChannelType.N163Wave8:
                    return new ChannelStateN163(this, apuIdx, channelType, tuning, pal, expNumChannels);
                case ChannelType.S5BSquare1:
                case ChannelType.S5BSquare2:
                case ChannelType.S5BSquare3:
                    return new ChannelStateS5B(this, apuIdx, channelType, tuning, pal);
                case ChannelType.EPSMSquare1:
                case ChannelType.EPSMSquare2:
                case ChannelType.EPSMSquare3:
                    return new ChannelStateEPSMSquare(this, apuIdx, channelType, tuning, pal);
                case ChannelType.EPSMFm1:
                case ChannelType.EPSMFm2:
                case ChannelType.EPSMFm3:
                case ChannelType.EPSMFm4:
                case ChannelType.EPSMFm5:
                case ChannelType.EPSMFm6:
                    return new ChannelStateEPSMFm(this, apuIdx, channelType, tuning, pal);
                case ChannelType.EPSMrythm1:
                case ChannelType.EPSMrythm2:
                case ChannelType.EPSMrythm3:
                case ChannelType.EPSMrythm4:
                case ChannelType.EPSMrythm5:
                case ChannelType.EPSMrythm6:
                    return new ChannelStateEPSMRythm(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt02Square1:
                case ChannelType.Vt02Square2:
                    return new ChannelStateSquare(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt02Triangle:
                    return new ChannelStateTriangle(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt02Noise:
                    return new ChannelStateNoise(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt02Pcm:
                    return new ChannelStateVt02Pcm(this, apuIdx, channelType, tuning, pal, vt02PcmDma);
                case ChannelType.Mmc5Dpcm:
                    return new ChannelStateMmc5Pcm(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt369Adpcm1:
                case ChannelType.Vt369Adpcm2:
                case ChannelType.Vt369Adpcm3:
                case ChannelType.Vt369Adpcm4:
                    return new ChannelStateVt369(this, apuIdx, channelType, tuning, pal);
                case ChannelType.Vt32Sample1:
                case ChannelType.Vt32Sample2:
                    return new ChannelStateVt32(this, apuIdx, channelType, tuning, pal);
                case ChannelType.DripGamePcm1:
                case ChannelType.DripGamePcm2:
                    return new ChannelStateDripGame(this, apuIdx, channelType, tuning, pal);
                case ChannelType.PolyDpcm1:
                case ChannelType.PolyDpcm2:
                case ChannelType.PolyDpcm3:
                case ChannelType.PolyDpcm4:
                case ChannelType.PolyDpcm5:
                case ChannelType.PolyDpcm6:
                    return new ChannelStatePolyDpcm(this, apuIdx, channelType, tuning, pal);
            }

            if (ChannelType.IsYm2413FmChannel(channelType))
                return new ChannelStateYm2413Fm(this, apuIdx, channelType, tuning, pal);
            if (ChannelType.IsMxm1Channel(channelType))
                return new ChannelStateMxm1(this, apuIdx, channelType, tuning, pal);
            if (ChannelType.IsYm2413DrumChannel(channelType))
                return new ChannelStateYm2413Drum(this, apuIdx, channelType, tuning, pal);
            if (ChannelType.IsAdpcmChannel(channelType))
                return new ChannelStateSample(this, apuIdx, channelType, tuning, pal);

            Debug.Assert(false);
            return null;
        }

        // FamiStudio: Dream Update : the data of the ADPCM and speech chips is encoded the first time it is
        // needed. Do it for the whole song before playing, not in the middle of the song.
        private void PrepareAdpcmSamples(Song s)
        {
            LoadChipOptions(s.Project);

            // The speech chips and the VT369 take up to 0.8 seconds per second of sound, and no sample needs the others.
            var options = new ParallelOptions() { MaxDegreeOfParallelism = NumConversionThreads };
            Parallel.ForEach(GetChipSamples(s), options, i => GetChipSample(i.channelType, i.sample, i.pitch, i.loop, out _));
        }

        protected record struct ChipSample(int channelType, DPCMSample sample, int pitch, bool loop);

        protected static int NumConversionThreads => Utils.Clamp(Environment.ProcessorCount / 2, 1, 8);

        // All the samples that a song plays in the ADPCM and speech chips, once each.
        protected static HashSet<ChipSample> GetChipSamples(Song s)
        {
            var samples = new HashSet<ChipSample>();

            foreach (var channel in s.Channels)
            {
                if (!channel.IsAdpcmChannel)
                    continue;

                // All the voices of these chips use the same data.
                var type = channel.IsVt369Channel ? ChannelType.Vt369Adpcm1 : channel.IsDripGameChannel ? ChannelType.DripGamePcm1 : channel.IsMxm1Channel ? ChannelType.Mxm1Pcm1 : channel.Type;

                foreach (var pattern in channel.Patterns)
                {
                    foreach (var note in pattern.Notes.Values)
                    {
                        var mapping = note.IsMusical && note.Instrument != null ? note.Instrument.GetDPCMMapping(note.Value) : null;
                        if (mapping != null && mapping.Sample != null)
                            samples.Add(new ChipSample(type, mapping.Sample, mapping.Pitch, mapping.Loop));
                    }
                }
            }

            return samples;
        }

        // The same, for a sample that isn't in a song. The project has the options of the chip.
        public object ConvertSample(Project project, int channelType, DPCMSample sample, int pitch, bool loop = false)
        {
            LoadChipOptions(project);
            return GetChipSample(channelType, sample, pitch, loop, out _);
        }

        // The sample in the format of a chip. "param" is the other thing that the chip needs to play it, usually its speed. Null if there is
        // nothing to play. This is the only place that knows how each chip gets its data.
        public object GetChipSample(int channelType, DPCMSample sample, int pitch, bool loop, out int param)
        {
            var pal = palPlayback;
            param = 0;

            if (ChannelType.IsMxm1Channel(channelType))
                return sample.GetMxm1Data(pitch, pal, channelType - ChannelType.Mxm1Pcm1, loop, out param);

            switch (channelType)
            {
                case ChannelType.Upd7756Adpcm:  return sample.GetUpd7756Rom(pitch, pal);
                case ChannelType.Msm6585Adpcm:  return sample.GetMsm6585Data(pitch, pal, out param);
                case ChannelType.Um5100Sample:  return sample.GetUm5100Data(pitch, pal, out param);
                case ChannelType.M50805Speech:  return sample.GetM50805Data(pitch, pal);
                case ChannelType.Tms5220Speech: return sample.GetTms5220Data(pitch, pal);
                case ChannelType.Tsp50C04Speech: return sample.GetTsp50C04Data(pitch, pal);
                case ChannelType.AsderSpeech:   return sample.GetAsderData(pitch, pal);
                case ChannelType.Wr550400Adpcm: return sample.GetWr550400Rom(pitch, pal, wr550400Rate); // Always the sound 0 of the ROM.
                case ChannelType.Cf4DacSample:  return sample.GetCf4DacData(pitch, pal, cf4DacRate);
                case ChannelType.Adpcm3BitSample:
                    param = Adpcm3BitApu.Periods[adpcm3BitRate];
                    return sample.GetAdpcm3BitData(pitch, pal, adpcm3BitRate);
                case ChannelType.DripGamePcm1:
                case ChannelType.DripGamePcm2:
                    param = DripGameApu.GetPeriod(pitch, pal, dripGameRate);
                    return sample.GetDripGameData(pitch, pal, dripGameRate, loop);
                case ChannelType.Vt32Sample1:
                case ChannelType.Vt32Sample2:
                    param = vt32Pcm ? 1 : 0;
                    return sample.GetVt32Data(pitch, pal, channelType - ChannelType.Vt32Sample1, vt32Rate, vt32Pcm, loop);
                case ChannelType.Vt369Adpcm1:
                case ChannelType.Vt369Adpcm2:
                case ChannelType.Vt369Adpcm3:
                case ChannelType.Vt369Adpcm4:
                    return sample.GetVt369Data(pitch, pal, vt369Rate, loop && vt369Mix != Vt369Apu.Mix16Bits, loop);
            }

            Debug.Assert(false);
            return null;
        }

        // All the samples (at a given pitch) that a channel plays in the whole project, once each.
        private static HashSet<(DPCMSample sample, int pitch)> GetSamplesPlayedByChannel(Project project, int channelType)
        {
            var samples = new HashSet<(DPCMSample sample, int pitch)>();

            foreach (var s in project.Songs)
            {
                foreach (var pattern in s.GetChannelByType(channelType).Patterns)
                {
                    foreach (var note in pattern.Notes.Values)
                    {
                        var mapping = note.IsMusical && note.Instrument != null ? note.Instrument.GetDPCMMapping(note.Value) : null;
                        if (mapping != null && mapping.Sample != null)
                            samples.Add((mapping.Sample, mapping.Pitch));
                    }
                }
            }

            return samples;
        }

        // Size of the mask ROM a uPD7755C / uPD7756C would need for all the samples of the project.
        private static int GetUpd7756ProjectRomSize(Project project, bool pal)
        {
            if (!project.UsesUpd7756Expansion)
                return 0;

            var size = Upd7756Apu.RomHeaderSize;

            foreach (var s in GetSamplesPlayedByChannel(project, ChannelType.Upd7756Adpcm))
            {
                var rom = s.sample.GetUpd7756Rom(s.pitch, pal);
                if (rom != null)
                    size += rom.Length - Upd7756Apu.RomHeaderSize;
            }

            return size;
        }

        // Bits of the ROM of the M50805 that all the phrases of the project would take.
        private static int GetM50805ProjectBits(Project project, bool pal)
        {
            var bits = 0;

            foreach (var s in GetSamplesPlayedByChannel(project, ChannelType.M50805Speech))
            {
                var data = s.sample.GetM50805Data(s.pitch, pal);
                if (data != null)
                {
                    M50805Synth.DecodeFrames(data, out var numBits);
                    bits += numBits;
                }
            }

            return bits;
        }

        protected void LoadChipOptions(Project project)
        {
            vt02PcmDma    = project.Vt02PcmDma;
            vt32Pcm       = project.Vt32Pcm;
            vt32Rate      = project.Vt32Rate;
            vt369Rate     = project.Vt369Rate;
            vt369Mix      = project.Vt369Mix;
            adpcm3BitRate = project.Adpcm3BitRate;
            wr550400Rate  = project.Wr550400Rate;
            cf4DacRate    = project.Cf4DacRate;
            dripGameRate  = project.DripGameRate;
            polyDpcmVoices = project.UsesPolyDpcmExpansion ? project.PolyDpcmVoices : 0;
        }

        protected ChannelState[] CreateChannelStates(Project project, int apuIdx, int tuning, bool pal, int expNumChannels)
        {
            LoadChipOptions(project);

            // In channel index order (the MMC5 PCM channel is always last, FamiStudio: Dream Update).
            var channelTypes = project.GetActiveChannelList();
            var states = new ChannelState[channelTypes.Length];

            for (int idx = 0; idx < channelTypes.Length; idx++)
                states[idx] = CreateChannelState(apuIdx, channelTypes[idx], expNumChannels, tuning, pal);

            return states;
        }

        protected virtual void BeginFrame()
        {
            NesApu.ResetTriggers(apuIndex);
        }

        protected virtual unsafe void EndSeekFrame()
        {
            Debug.Assert(accurateSeek);

            NesApu.EndFrame(apuIndex);
            NesApu.ReadSamples(apuIndex, IntPtr.Zero, NesApu.SamplesAvailable(apuIndex));
        }

        protected virtual unsafe short[] EndFrame()
        {
            NesApu.EndFrame(apuIndex);
            
            var numTotalSamples = NesApu.SamplesAvailable(apuIndex);
            var samples = new short[numTotalSamples * (stereo ? 2 : 1)];

            fixed (short* ptr = &samples[0])
            {
                NesApu.ReadSamples(apuIndex, new IntPtr(ptr), numTotalSamples);
            }

            ReadBackRegisterValues();

            return samples;
        }

        public virtual void ForceInstrumentsReload()
        {
            if (channelStates != null)
            {
                foreach (var channelState in channelStates)
                    channelState.ForceInstrumentReload();
            }
        }

        public void NotifyInstrumentLoaded(Instrument instrument, long channelTypeMask)
        {
            foreach (var channelState in channelStates)
            {
                if (((1L << channelState.InnerChannelType) & channelTypeMask) != 0)
                {
                    channelState.IntrumentLoadedNotify(instrument);
                }
            }
        }

        public virtual void NotifyRegisterWrite(int apuIndex, int reg, int data, int metadata = 0)
        {
        }

        public virtual ChannelState GetChannelByType(int type)
        {
            return Array.Find(channelStates, c => c.InnerChannelType == type);
        }

        public int GetN163AutoWavePosition(Instrument instrument)
        {
            Debug.Assert(instrument != null && instrument.IsN163 && instrument.N163WaveAutoPos);

            // Cant be NULL on instrument player thread, its fine, lets all put them at 0.
            var pos = 0;
            n163AutoWavPosMap?.TryGetValue(instrument.Id, out pos);

            return pos;
        }

        protected virtual void ReadBackRegisterValues()
        {
            if (Settings.ShowRegisterViewer || forceReadRegisterValues)
            {
                lock (registerValues)
                {
                    registerValues.ReadRegisterValues(apuIndex);

                    // Read some additionnal information that we may need for the
                    // register viewer, such as instrument colors, etc.
                    foreach (var state in channelStates)
                    {
                        state.AddRegisterValuesExtraData(registerValues);
                    }
                }
            }
        }

        public void GetRegisterValues(NesApu.NesRegisterValues values)
        {
            lock (registerValues)
            {
                registerValues.CopyTo(values);
            }
        }

        protected int GetOscilloscopeTrigger(int channelType)
        {
            var expType = ChannelType.GetExpansionTypeForChannelType(channelType);
            var chanIdx = ChannelType.GetExpansionChannelIndexForChannelType(channelType);

            return NesApu.GetChannelTrigger(apuIndex, expType, chanIdx);
        }
    };
}
