using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FamiStudio
{
    public class Project
    {
        // Version 1  = FamiStudio 1.0.0
        // Version 2  = FamiStudio 1.1.0 (Project properties)
        // Version 3  = FamiStudio 1.2.0 (Volume tracks, extended notes, release envelopes)
        // Version 4  = FamiStudio 1.4.0 (VRC6, slide notes, vibrato, no-attack notes)
        // Version 5  = FamiStudio 2.0.0 (All expansions, fine pitch track, duty cycle envelope, advanced tempo, note refactor)
        // Version 6  = FamiStudio 2.1.0 (PAL authoring machine)
        // Version 7  = FamiStudio 2.2.0 (Arpeggios)
        // Version 8  = FamiStudio 2.3.0 (FamiTracker compatibility improvements)
        // Version 9  = FamiStudio 2.4.0 (DPCM sample editor)
        // Version 10 = FamiStudio 3.0.0 (VRC6 saw master volume, groove, song sorting)
        // Version 11 = FamiStudio 3.1.0 (Volume slides, DPCM fine pitch)
        // Version 12 = FamiStudio 3.2.0 (Multiple expansions, overclocking)
        // Version 13 = FamiStudio 3.3.0 (EPSM, Delta counter)
        // Version 14 = FamiStudio 4.0.0 (Unicode text).
        // Version 15 = FamiStudio 4.1.0 (DPCM bankswitching)
        // Version 16 = FamiStudio 4.2.0 (Folders, sound engine options, project mixer settings)
        // Version 17 = FamiStudio 4.3.0 (Tuning)
        // Version 18 = FamiStudio 4.4.0 (FDS multi-wave)
        // Version 19 = FamiStudio 4.5.0 (VRC7 release / stop override, groove padding serialization, project export settings)
        //
        // FamiStudio: Dream Update :
        // Version 1019 = Version 19 + 7-bit PCM DPCM mappings. Only used when a project actually uses 7-bit PCM,
        //                otherwise files are saved as version 19 and stay compatible with the official FamiStudio.
        //                The big number makes the official FamiStudio cleanly refuse to open it, instead of misreading it.
        // Version 1020 = Version 1019 + VT02 expansion. Only used when a project actually uses VT02.
        // Version 1021 = Version 1020 + MMC5 PCM channel, uPD7756C and MSM6585 expansions. Only used when
        //                a project actually uses one of those. In older versions, the MMC5 PCM channel
        //                (always the last channel) is not saved.
        // Version 1022 = Version 1021 + YM2413 and VT369 expansions, VT02 DMA PCM option. Only used when a
        //                project actually uses one of those.
        // Version 1023 = Version 1022 + VT32 and M50805 expansions, options of the VT369.
        // Version 1024 = Version 1023 + 3-bit ADPCM expansion, sound circuit of the M50805.
        // Version 1025 = Version 1024 + WR550400 / WR550402 expansion, output of the MSM6585.
        // Version 1026 = Version 1025 + 4-bit DAC (City Fighter IV) and TMS5220 expansions.
        // Version 1027 = Version 1026 + Asder PC-95 speech and DRIPGAME expansions.
        // Version 1028 = Version 1027 + UM5100 and TSP50C04 expansions.
        // Version 1029 = Version 1028 + DPCM polyphony and the console model.
        // Version 1030 = Version 1029 + number of voices of the DPCM polyphony, used when it isn't 3. Also a new way to mix the VT369.
        // Version 1031 = Version 1030 + MXM-1 expansion.
        // Version 1032 = Version 1031 + the "Cleaner DPCM" option of the samples.
        // Version 1033 = Version 1032 + the settings of the instruments made with the sample synth.
        public const int OfficialVersion = 19;
        public const int PcmEditionVersion = 1019;
        public const int DreamUpdate1Version = 1020;
        public const int DreamUpdate2Version = 1021;
        public const int DreamUpdate3Version = 1022;
        public const int DreamUpdate4Version = 1023;
        public const int DreamUpdate5Version = 1024;
        public const int DreamUpdate6Version = 1025;
        public const int DreamUpdate7Version = 1026;
        public const int DreamUpdate8Version = 1027;
        public const int DreamUpdate9Version = 1028;
        public const int DreamUpdate10Version = 1029;
        public const int DreamUpdate11Version = 1030;
        public const int DreamUpdate12Version = 1031;
        public const int DreamUpdate13Version = 1032;
        public const int DreamUpdateVersion = 1033;
        public const int Version = DreamUpdateVersion; // Used for undo/redo, clipboard, etc.
        public const int MaxMappedSampleSize = 0x40000;
        public const int MaxDPCMBanks = 64;
        public const int MaxChannels = 64; // Channel masks are 64-bit.
        public const int MaxSampleAddress = 255 * 64;

        private List<DPCMSample> samples = new List<DPCMSample>();
        private List<Instrument> instruments = new List<Instrument>();
        private List<Arpeggio> arpeggios = new List<Arpeggio>();
        private List<Song> songs = new List<Song>();
        private List<Folder> folders = new List<Folder>();
        private int nextUniqueId = 100;
        private string filename = "";
        private string name = "Untitled";
        private string author = "Unknown";
        private string copyright = "";
        private int tempoMode = TempoType.FamiStudio;
        private int expansionMask = ExpansionType.NoneMask;
        private int expansionNumN163Channels = 1; // For N163 only.
        private int polyDpcmVoices = PolyDpcmMixer.DefaultVoices; // For the DPCM polyphony only (FamicloneStudio), 1 to 6 wave voices.
        private bool vt02PcmDma = false; // For VT02 only (FamiStudio: Dream Update), see Vt02Apu.cs.
        private bool vt32Pcm = false;    // For VT32 only (FamiStudio: Dream Update), 8-bit PCM instead of ADPCM, see Vt32Apu.cs.
        private int vt32Rate  = Vt32Apu.DefaultRate;  // For VT32 only, index in Vt32Apu.Periods.
        private int vt369Rate = Vt369Apu.DefaultRate; // For VT369 only, index in Vt369Apu.TimerDividers.
        private int vt369Mix = Vt369Apu.DefaultMix; // For VT369 only, how the sound CPU adds the voices.
        private bool m50805Circuit = true; // For M50805 only, sound circuit of the cartridge, see M50805Circuit.cs.
        private int adpcm3BitRate = Adpcm3BitApu.DefaultRate; // For the 3-bit ADPCM only, index in Adpcm3BitApu.Periods.
        private bool msm6585Filter = false; // For MSM6585 only, output pin with or without the filter of the chip, see Msm6585Apu.cs.
        private int wr550400Rate = Wr550400Apu.DefaultRate; // For the WR550400 / WR550402 only, index in Wr550400Apu.ClocksHz.
        private int cf4DacRate = Cf4DacApu.DefaultRate; // For the 4-bit DAC of City Fighter IV only, index in Cf4DacApu.CyclesPerSample.
        private bool cf4DacFilter = true; // For the 4-bit DAC only, the capacitor of the cartridge.
        private int mxm1Echo = Mxm1Apu.DefaultEchoAmount; // For the MXM-1 only, how strong its echo is.
        private int mxm1EchoTime = Mxm1Apu.DefaultEchoTime;
        private int dripGameRate = DripGameApu.DefaultRate; // For the DRIPGAME only, how often the CPU fills its buffers.
        private int consoleSound = ConsoleSoundType.Original; // The CPU that plays the song, for what famiclones do in another way.
        private bool asderBoard = false; // For the Asder PC-95 only, with the filters of its board, see AsderApu.cs.
        private bool upd7756CartridgeLevel = false; // For uPD7756 only, as loud against the music as in the cartridges, see Upd7756Apu.cs.
        private int tuning = 440;
        private bool sortSongs = true;
        private bool sortInstruments = true;
        private bool sortSamples = true;
        private bool sortArpeggios = true;

        // Project mixer overrides;
        private bool allowMixerOverride = true;
        private bool overrideBassCutoffHz = false;
        private int bassCutoffHz = 24; // in Hz (matches Settings.DefaultBassCutoffHz, need to move constant somewhere)
        private ExpansionMixer[] mixerSettings = new ExpansionMixer[ExpansionType.Count];

        // Sound engine options.
        private bool soundEngineUsesExtendedInstruments = false;
        private bool soundEngineUsesExtendedDpcm = false;
        private bool soundEngineUsesBankSwitching = false;

        // This flag has different meaning depending on the tempo mode:
        //  - In FamiStudio  mode, it means the source data is authored on PAL
        //  - In FamiTracker mode, it means the last playback mode was PAL
        private bool pal = false;

        // Export settings.
        private AudioExportConfig audioExportConfig = new();
        private VideoExportConfig videoExportConfig = new();
        private NsfExportConfig nsfExportConfig = new();
        private RomFdsExportConfig romFdsExportConfig = new();
        private MidiExportConfig midiExportConfig = new();
        private VgmExportConfig vgmExportConfig = new();
        private FamiStudioTextExportConfig famiStudioTextExportConfig = new();
        private FamiTrackerTextExportConfig famiTrackerTextExportConfig = new();
        private MusicCodeExportConfig famiStudioMusicExportConfig = new();
        private SfxExportConfig famiStudioSfxExportConfig = new();
        private MusicCodeExportConfig famiTone2MusicExportConfig = new();
        private SfxExportConfig famiTone2SfxExportConfig = new();

        public List<DPCMSample> Samples => samples;
        public List<Instrument> Instruments => instruments;
        public List<Song> Songs => songs;
        public List<Arpeggio> Arpeggios => arpeggios;

        // FamiStudio: Dream Update : True if any DPCM key is mapped as 7-bit PCM.
        // FamiStudio: Dream Update : true if at least one DPCM key plays this sample as 7-bit PCM.
        public bool IsSampleUsedAsPcm(DPCMSample sample)
        {
            foreach (var inst in instruments)
            {
                if (inst.SamplesMapping == null)
                    continue;

                foreach (var mapping in inst.SamplesMapping.Values)
                {
                    if (mapping != null && mapping.Pcm && mapping.Sample == sample)
                        return true;
                }
            }

            return false;
        }

        public bool UsesPcm
        {
            get
            {
                foreach (var inst in instruments)
                {
                    if (inst.SamplesMapping == null)
                        continue;

                    foreach (var mapping in inst.SamplesMapping.Values)
                    {
                        if (mapping != null && mapping.Pcm)
                            return true;
                    }
                }

                return false;
            }
        }

        public bool UsesFamiStudioTempo => tempoMode == TempoType.FamiStudio;
        public bool UsesFamiTrackerTempo => tempoMode == TempoType.FamiTracker;

        public int ExpansionAudioMask => expansionMask;
        public int ExpansionNumN163Channels => expansionNumN163Channels;
        public int PolyDpcmVoices => polyDpcmVoices;
        public ChannelCounts ExpansionChannelCounts => new ChannelCounts(expansionNumN163Channels, polyDpcmVoices);
        public bool Vt02PcmDma { get => vt02PcmDma; set => vt02PcmDma = value; }
        public bool Vt32Pcm { get => vt32Pcm; set => vt32Pcm = value; }
        public int  Vt32Rate { get => vt32Rate; set => vt32Rate = Utils.Clamp(value, 0, Vt32Apu.Periods.Length - 1); }
        public int  Vt369Mix  { get => vt369Mix;  set => vt369Mix  = Utils.Clamp(value, 0, Vt369Apu.NumMixes - 1); }
        public int  Vt369Rate { get => vt369Rate; set => vt369Rate = Utils.Clamp(value, 0, Vt369Apu.TimerDividers.Length - 1); }
        public bool M50805Circuit { get => m50805Circuit; set => m50805Circuit = value; }
        public bool AsderBoard    { get => asderBoard;    set => asderBoard    = value; }
        public bool Upd7756CartridgeLevel { get => upd7756CartridgeLevel; set => upd7756CartridgeLevel = value; }
        public int  ConsoleSound  { get => consoleSound;  set => consoleSound  = Utils.Clamp(value, 0, ConsoleSoundType.Count - 1); }
        public int  Adpcm3BitRate { get => adpcm3BitRate; set => adpcm3BitRate = Utils.Clamp(value, 0, Adpcm3BitApu.Periods.Length - 1); }
        public bool Msm6585Filter { get => msm6585Filter; set => msm6585Filter = value; }
        public int  Wr550400Rate { get => wr550400Rate; set => wr550400Rate = Utils.Clamp(value, 0, Wr550400Apu.ClocksHz.Length - 1); }
        public int  Cf4DacRate { get => cf4DacRate; set => cf4DacRate = Utils.Clamp(value, 0, Cf4DacApu.CyclesPerSample.Length - 1); }
        public bool Cf4DacFilter { get => cf4DacFilter; set => cf4DacFilter = value; }
        public int  DripGameRate { get => dripGameRate; set => dripGameRate = Utils.Clamp(value, 0, DripGameApu.NumRates - 1); }
        public int  Mxm1Echo     { get => mxm1Echo;     set => mxm1Echo     = Utils.Clamp(value, 0, Mxm1Apu.NumEchoAmounts - 1); }
        public int  Mxm1EchoTime { get => mxm1EchoTime; set => mxm1EchoTime = Utils.Clamp(value, 0, Mxm1Apu.EchoTimes.Length - 1); }
        public int N163WaveRAMSize => 128 - 8 * expansionNumN163Channels;

        // Everything that changes how a chip sounds, but not the chips themselves.
        public void CopyChipOptionsFrom(Project other)
        {
            Vt02PcmDma            = other.Vt02PcmDma;
            Vt32Pcm               = other.Vt32Pcm;
            Vt32Rate              = other.Vt32Rate;
            Vt369Mix              = other.Vt369Mix;
            Vt369Rate             = other.Vt369Rate;
            M50805Circuit         = other.M50805Circuit;
            AsderBoard            = other.AsderBoard;
            Upd7756CartridgeLevel = other.Upd7756CartridgeLevel;
            ConsoleSound          = other.ConsoleSound;
            Adpcm3BitRate         = other.Adpcm3BitRate;
            Msm6585Filter         = other.Msm6585Filter;
            Wr550400Rate          = other.Wr550400Rate;
            Cf4DacRate            = other.Cf4DacRate;
            Cf4DacFilter          = other.Cf4DacFilter;
            DripGameRate          = other.DripGameRate;
            Mxm1Echo              = other.Mxm1Echo;
            Mxm1EchoTime          = other.Mxm1EchoTime;
            AllowMixerOverride    = other.AllowMixerOverride;
            OverrideBassCutoffHz  = other.OverrideBassCutoffHz;
            BassCutoffHz          = other.BassCutoffHz;
            Array.Copy(other.mixerSettings, mixerSettings, mixerSettings.Length);
        }

        public int Tuning { get => tuning; set => tuning = value; }

        public bool UsesAnyExpansionAudio       => (expansionMask != ExpansionType.NoneMask);
        public bool UsesSingleExpansionAudio    => (Utils.NumberOfSetBits(expansionMask) == 1);
        public bool UsesMultipleExpansionAudios => (Utils.NumberOfSetBits(expansionMask) > 1);

        public bool UsesFdsExpansion   => (expansionMask & ExpansionType.FdsMask) != 0;
        public bool UsesN163Expansion  => (expansionMask & ExpansionType.N163Mask) != 0;
        public bool UsesVrc6Expansion  => (expansionMask & ExpansionType.Vrc6Mask) != 0;
        public bool UsesVrc7Expansion  => (expansionMask & ExpansionType.Vrc7Mask) != 0;
        public bool UsesMmc5Expansion  => (expansionMask & ExpansionType.Mmc5Mask) != 0;
        public bool UsesS5BExpansion   => (expansionMask & ExpansionType.S5BMask) != 0;
        public bool UsesEPSMExpansion  => (expansionMask & ExpansionType.EPSMMask) != 0;
        public bool UsesVT02Expansion  => (expansionMask & ExpansionType.VT02Mask) != 0;
        public bool UsesUpd7756Expansion => (expansionMask & ExpansionType.Upd7756Mask) != 0;
        public bool UsesMsm6585Expansion => (expansionMask & ExpansionType.Msm6585Mask) != 0;
        public bool UsesYm2413Expansion => (expansionMask & ExpansionType.Ym2413Mask) != 0;
        public bool UsesVt369Expansion => (expansionMask & ExpansionType.Vt369Mask) != 0;
        public bool UsesVt32Expansion => (expansionMask & ExpansionType.Vt32Mask) != 0;
        public bool UsesM50805Expansion => (expansionMask & ExpansionType.M50805Mask) != 0;
        public bool UsesAdpcm3BitExpansion => (expansionMask & ExpansionType.Adpcm3BitMask) != 0;
        public bool UsesWr550400Expansion => (expansionMask & ExpansionType.Wr550400Mask) != 0;
        public bool UsesCf4DacExpansion => (expansionMask & ExpansionType.Cf4DacMask) != 0;
        public bool UsesTms5220Expansion => (expansionMask & ExpansionType.Tms5220Mask) != 0;
        public bool UsesAsderExpansion => (expansionMask & ExpansionType.AsderMask) != 0;
        public bool UsesDripGameExpansion => (expansionMask & ExpansionType.DripGameMask) != 0;
        public bool UsesMxm1Expansion => (expansionMask & ExpansionType.Mxm1Mask) != 0;
        public bool UsesUm5100Expansion => (expansionMask & ExpansionType.Um5100Mask) != 0;
        public bool UsesTsp50C04Expansion => (expansionMask & ExpansionType.Tsp50C04Mask) != 0;
        public bool UsesPolyDpcmExpansion => (expansionMask & ExpansionType.PolyDpcmMask) != 0;

        // FamiStudio: Dream Update : chips that are only emulated in the app (and in audio / video exports).
        public bool UsesAppOnlyExpansion => (expansionMask & ExpansionType.AppOnlyMask) != 0;

        // The DPCM polyphony has its own ROMs, it doesn't need any chip.
        public bool UsesOnlyPolyDpcmExpansion => expansionMask == ExpansionType.PolyDpcmMask;

        // To call before exporting to anything that isn't audio or video.
        public bool CheckExpansionsForExport(string exportName)
        {
            if (!UsesAppOnlyExpansion)
                return true;

            Log.LogMessage(LogSeverity.Error, $"{exportName} export does not support the {ExpansionType.GetStringForMask(expansionMask & ExpansionType.AppOnlyMask)} expansion. You can still export to WAV, MP3 or video.");
            return false;
        }

        // True if any song has notes on the MMC5 PCM channel (FamiStudio: Dream Update).
        public bool UsesMmc5Pcm
        {
            get
            {
                if (!UsesMmc5Expansion)
                    return false;

                foreach (var song in songs)
                {
                    foreach (var channel in song.Channels)
                    {
                        if (channel.Type == ChannelType.Mmc5Dpcm && channel.Patterns.Exists(p => p.Notes.Count > 0))
                            return true;
                    }
                }

                return false;
            }
        }

        public bool OutputsStereoAudio => UsesEPSMExpansion;
        public bool HasAnyFolders => folders.Count > 0;

        public string Filename  { get => filename;  set => filename = value; }
        public string Name      { get => name;      set => name = value; }
        public string Author    { get => author;    set => author = value; }
        public string Copyright { get => copyright; set => copyright = value; }

        public bool SoundEngineUsesExtendedInstruments { get => soundEngineUsesExtendedInstruments; set => soundEngineUsesExtendedInstruments = value; }
        public bool SoundEngineUsesExtendedDpcm        { get => soundEngineUsesExtendedDpcm || soundEngineUsesBankSwitching; set => soundEngineUsesExtendedDpcm = value; }
        public bool SoundEngineUsesDpcmBankSwitching   { get => soundEngineUsesBankSwitching; set => soundEngineUsesBankSwitching = value; }

        public bool AllowMixerOverride   { get => allowMixerOverride;   set => allowMixerOverride   = value; } // TODO : This has no business being here. More to FamiStudio class.
        public bool OverrideBassCutoffHz { get => overrideBassCutoffHz; set => overrideBassCutoffHz = value; }
        public int  BassCutoffHz         { get => bassCutoffHz;         set => bassCutoffHz         = value; }

        public ExpansionMixer[] ExpansionMixerSettings => mixerSettings;

        public AudioExportConfig AudioExportConfig => audioExportConfig;
        public VideoExportConfig VideoExportConfig => videoExportConfig;
        public NsfExportConfig NsfExportConfig => nsfExportConfig;
        public RomFdsExportConfig RomFdsExportConfig => romFdsExportConfig;
        public MidiExportConfig MidiExportConfig => midiExportConfig;
        public VgmExportConfig VgmExportConfig => vgmExportConfig;
        public FamiStudioTextExportConfig FamiStudioTextExportConfig => famiStudioTextExportConfig;
        public FamiTrackerTextExportConfig FamiTrackerTextExportConfig => famiTrackerTextExportConfig;
        public MusicCodeExportConfig FamiStudioMusicExportConfig => famiStudioMusicExportConfig;
        public SfxExportConfig FamiStudioSfxExportConfig => famiStudioSfxExportConfig;
        public MusicCodeExportConfig FamiTone2MusicExportConfig => famiTone2MusicExportConfig;
        public SfxExportConfig FamiTone2SfxExportConfig => famiTone2SfxExportConfig;

        public Project(bool createSongAndInstrument = false)
        {
            Array.Copy(ExpansionMixer.DefaultExpansionMixerSettings, mixerSettings, mixerSettings.Length);

            if (createSongAndInstrument)
            {
                CreateSong();
                CreateInstrument(ExpansionType.None);
            }
        }

        public int GenerateUniqueId()
        {
            return nextUniqueId++;
        }

        public bool PalMode
        {
            get
            {
                return pal;
            }
            set
            {
                pal = value;
            }
        }

        public int SingleExpansion
        {
            get
            {
                Debug.Assert(UsesSingleExpansionAudio);

                for (int i = ExpansionType.Start; i <= ExpansionType.End; i++)
                {
                    if (UsesExpansionAudio(i))
                        return i;
                }

                return -1;
            }
        }

        public bool AutoSortSongs
        {
            get { return sortSongs; }
            set
            {
                sortSongs = value;
                ConditionalSortSongs();
            }
        }

        public bool AutoSortInstruments
        {
            get { return sortInstruments; }
            set
            {
                sortInstruments = value;
                ConditionalSortInstruments();
            }
        }

        public bool AutoSortSamples
        {
            get { return sortSamples; }
            set
            {
                sortSamples = value;
                ConditionalSortSamples();
            }
        }

        public bool AutoSortArpeggios
        {
            get { return sortArpeggios; }
            set
            {
                sortArpeggios = value;
                ConditionalSortArpeggios();
            }
        }

        public bool UsesExpansionAudio(int type)
        {
            if (type == ExpansionType.None)
                return true;

            return (expansionMask & ExpansionType.GetMaskFromValue(type)) != 0;
        }

        public bool UsesMultipleDPCMBanks
        {
            get
            {
                foreach (var s in samples)
                {
                    if (s.Bank != 0)
                        return true;
                }

                return false;
            }
        }

        public Song GetSong(int id)
        {
            return songs.Find(s => s.Id == id);
        }

        public Song GetSong(string name)
        {
            return songs.Find(s => s.Name == name);
        }

        public Instrument GetInstrument(int id)
        {
            return instruments.Find(i => i.Id == id);
        }

        public Instrument GetInstrument(string name)
        {
            return instruments.Find(i => i.Name == name);
        }

        public Arpeggio GetArpeggio(int id)
        {
            return arpeggios.Find(a => a.Id == id);
        }

        public Arpeggio GetArpeggio(string name)
        {
            return arpeggios.Find(a => a.Name == name);
        }

        public bool SongExists(Song song)
        {
            return songs.Contains(song);
        }

        public bool InstrumentExists(Instrument inst)
        {
            return instruments.Contains(inst);
        }

        public bool SampleExists(DPCMSample sample)
        {
            return samples.Contains(sample);
        }

        public bool ArpeggioExists(Arpeggio arp)
        {
            return arpeggios.Contains(arp);
        }

        public DPCMSample GetSample(int id)
        {
            return samples.Find(s => s.Id == id);
        }

        public DPCMSample GetSample(string name)
        {
            return samples.Find(s => s.Name == name);
        }

        public Pattern GetPattern(int id)
        {
            foreach (var song in songs)
            {
                var pattern = song.GetPattern(id);
                if (pattern != null)
                {
                    return pattern;
                }
            }

            return null;
        }

        public bool IsDPCMSampleNameUnique(string name)
        {
            return samples.Find(s => s.Name == name) == null;
        }

        public bool IsSongNameUnique(string name)
        {
            return songs.Find(s => s.Name == name) == null;
        }

        public bool EnsureSongAssemblyNamesAreUnique()
        {
            foreach (var song in songs)
            {
                var asmName = Utils.MakeNiceAsmName(song.Name);
                if (songs.FindAll(s => Utils.MakeNiceAsmName(s.Name) == asmName).Count > 1)
                {
                    Log.LogMessage(LogSeverity.Error, $"Song names are not unique when exported to assemly, avoid using only special characters to differentiate songs.");
                    return false;
                }
            }

            return true;
        }

        public DPCMSample CreateDPCMSample(string name)
        {
            // Already exist, this should not happen.
            if (samples.Find(s => s.Name == name) != null)
            {
                Debug.Assert(false);
                return null;
            }

            var sample = new DPCMSample(this, GenerateUniqueId(), name);
            samples.Add(sample);
            ConditionalSortSamples();
            return sample;
        }

        public DPCMSample CreateDPCMSampleFromDmcData(string name, byte[] data, string filename = null)
        {
            var sample = CreateDPCMSample(name);

            if (sample == null)
                return null;

            sample.SetDmcSourceData(data, filename, true);
            sample.Process();

            return sample;
        }

        public DPCMSample CreateDPCMSampleFromWavData(string name, short[] data, int sampleRate, string filename = null)
        {
            var sample = CreateDPCMSample(name);

            if (sample == null)
                return null;

            sample.SetWavSourceData(data, sampleRate, filename, true);
            sample.Process();

            return sample;
        }

        public DPCMSample DuplicateDPCMSample(DPCMSample sample)
        {
            var saveSerializer = new ProjectSaveBuffer(this);
            sample.Serialize(saveSerializer);
            var newSample = CreateDPCMSample(GenerateUniqueDPCMSampleName(sample.Name));
            var loadSerializer = new ProjectLoadBuffer(this, saveSerializer.GetBuffer(), Project.Version);
            loadSerializer.RemapId(sample.Id, newSample.Id);
            newSample.Serialize(loadSerializer);
            newSample.Name = GenerateUniqueDPCMSampleName(newSample.Name.TrimEnd(new[] { ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }));
            MoveSample(newSample, sample);
            ConditionalSortSamples();
            ValidateIntegrity();
            return newSample;
        }

        public void TransposeDPCMMapping(int oldNote, int newNote, Instrument instrument)
        {
            foreach (var song in songs)
            foreach (var channel in song.SampleChannels)
            {
                foreach (var pattern in channel.Patterns)
                {
                    bool dirty = false;
                    foreach (var note in pattern.Notes.Values)
                    {
                        if (note.Instrument == instrument && note.Value == oldNote)
                        {
                            note.Value = (byte)newNote;
                            dirty = true;
                        }
                    }
                    if (dirty)
                        pattern.InvalidateCumulativeCache();
                }
            }
        }

        public DPCMSample FindMatchingSample(byte[] data)
        {
            foreach (var sample in samples)
            {
                if (sample.ProcessedData.Length == data.Length && sample.ProcessedData.SequenceEqual(data))
                    return sample;
            }

            return null;
        }

        public Song CreateSong(string name = null)
        {
            if (name == null)
                name = GenerateUniqueSongName();
            else if (songs.Find(s => s.Name == name) != null)
                return null;

            var song = new Song(this, GenerateUniqueId(), name);
            songs.Add(song);
            return song;
        }

        public void DeleteSong(Song song)
        {
            songs.Remove(song);
        }

        public Song DuplicateSong(Song song)
        {
            var saveSerializer = new ProjectSaveBuffer(this);
            song.Serialize(saveSerializer);
            var newSong = CreateSong();
            var loadSerializer = new ProjectLoadBuffer(this, saveSerializer.GetBuffer(), Project.Version);

            // Remap the ID of the song + all patterns.
            loadSerializer.RemapId(song.Id, newSong.Id);
            foreach (var channels in song.Channels)
            {
                foreach (var pattern in channels.Patterns)
                    loadSerializer.RemapId(pattern.Id, GenerateUniqueId());
            }

            newSong.Serialize(loadSerializer);
            newSong.Name = GenerateUniqueSongName(newSong.Name.TrimEnd(new[] { ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }));

            MoveSong(newSong, song);
            ConditionalSortSongs();
            ValidateIntegrity();
            return newSong;
        }

        public bool IsInstrumentNameUnique(string name)
        {
            return instruments.Find(inst => inst.Name == name) == null;
        }

        public Instrument CreateInstrument(int expansion, string name = null)
        {
            Debug.Assert(expansion >= ExpansionType.None && expansion < ExpansionType.Count);

            if (expansion != ExpansionType.None && !UsesExpansionAudio(expansion))
                return null;

            if (name == null)
                name = GenerateUniqueInstrumentName();
            else if (instruments.Find(inst => inst.Name == name) != null)
                return null;

            var instrument = new Instrument(this, GenerateUniqueId(), expansion, name);
            instruments.Add(instrument);
            ConditionalSortInstruments();
            return instrument;
        }

        public Arpeggio CreateArpeggio(string name = null)
        {
            if (name == null)
                name = GenerateUniqueArpeggioName();
            else if (arpeggios.Find(arp => arp.Name == name) != null)
                return null;

            var arpeggio = new Arpeggio(this, GenerateUniqueId(), name);
            arpeggios.Add(arpeggio);
            ConditionalSortArpeggios();
            return arpeggio;
        }

        public Arpeggio DuplicateArpeggio(Arpeggio arpeggio)
        {
            var saveSerializer = new ProjectSaveBuffer(this);
            arpeggio.Serialize(saveSerializer);
            var newArpeggio = CreateArpeggio();
            var loadSerializer = new ProjectLoadBuffer(this, saveSerializer.GetBuffer(), Project.Version);
            loadSerializer.RemapId(arpeggio.Id, newArpeggio.Id);
            newArpeggio.Serialize(loadSerializer);
            newArpeggio.Name = GenerateUniqueArpeggioName(newArpeggio.Name.TrimEnd(new[] { ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }));
            MoveArpeggio(newArpeggio, arpeggio);
            ConditionalSortArpeggios();
            ValidateIntegrity();
            return newArpeggio;
        }

        public void InvalidateCumulativePatternCache()
        {
            foreach (var song in songs)
            {
                foreach (var channel in song.Channels)
                    channel.InvalidateCumulativePatternCache();
            }
        }

        public void ReplaceInstrument(Instrument instrumentOld, Instrument instrumentNew)
        {
            Debug.Assert(instrumentNew == null || instrumentOld.Expansion == instrumentNew.Expansion);

            foreach (var song in songs)
            {
                foreach (var channel in song.Channels)
                {
                    foreach (var pattern in channel.Patterns)
                    {
                        foreach (var note in pattern.Notes.Values)
                        {
                            if (note.Instrument == instrumentOld)
                            {
                                // FamicloneStudio : the arpeggio, slide and attack of the note stayed without a note.
                                if (instrumentNew == null)
                                    note.Clear();
                                else
                                    note.Instrument = instrumentNew;
                            }
                        }

                        if (instrumentNew == null)
                            pattern.DeleteEmptyNotes();
                    }
                }
            }

            InvalidateCumulativePatternCache();
        }

        public void DeleteInstrument(Instrument instrument)
        {
            instruments.Remove(instrument);
            ReplaceInstrument(instrument, null);
        }

        public Instrument DuplicateInstrument(Instrument instrument)
        {
            var saveSerializer = new ProjectSaveBuffer(this);
            instrument.Serialize(saveSerializer);
            var newInstrument = CreateInstrument(instrument.Expansion);
            var loadSerializer = new ProjectLoadBuffer(this, saveSerializer.GetBuffer(), Project.Version);
            loadSerializer.RemapId(instrument.Id, newInstrument.Id);
            newInstrument.Serialize(loadSerializer);
            newInstrument.Name = GenerateUniqueInstrumentName(newInstrument.Name.TrimEnd(new[] { ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }));
            MoveInstrument(newInstrument, instrument);
            ConditionalSortInstruments();
            ValidateIntegrity();
            return newInstrument;
        }

        public Instrument DuplicateConvertInstrument(Instrument oldInst, int newExp)
        {
            var oldName = oldInst.Name;
            var newName = GenerateUniqueInstrumentName(oldName.TrimEnd(new[] { ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }));
            var newInst = CreateInstrument(newExp, newName);

            InstrumentConverter.Convert(oldInst, newInst);

            ConditionalSortInstruments();
            ValidateIntegrity();
            return newInst;
        }

        public void DeleteAllInstruments()
        {
            foreach (var inst in instruments)
                ReplaceInstrument(inst, null);
            instruments.Clear();
        }

        public void DeleteAllInstrumentBut(int[] instrumentIds)
        {
            for (int i = 0; i < instruments.Count;)
            {
                if (Array.IndexOf(instrumentIds, instruments[i].Id) < 0)
                {
                    ReplaceInstrument(instruments[i], null);
                    instruments.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }

        // A copy of the project with only one instrument and its samples, to save them in their own file.
        public Project CloneWithSingleInstrument(Instrument instrument)
        {
            var clone = DeepClone();

            clone.DeleteAllSongs();
            clone.DeleteAllArpeggios();
            clone.DeleteAllInstrumentBut(new[] { instrument.Id });
            clone.DeleteUnmappedSamples();
            clone.SetExpansionAudioMask(ExpansionType.GetMaskFromValue(instrument.Expansion), expansionNumN163Channels, true, polyDpcmVoices);
            clone.CreateSong();
            clone.Name = instrument.Name;

            return clone;
        }

        public void ReplaceArpeggio(Arpeggio arpeggioOld, Arpeggio arpeggioNew)
        {
            foreach (var song in songs)
            {
                foreach (var channel in song.Channels)
                {
                    foreach (var pattern in channel.Patterns)
                    {
                        foreach (var note in pattern.Notes.Values)
                        {
                            if (note.Arpeggio == arpeggioOld)
                            {
                                note.Arpeggio = arpeggioNew;
                            }
                        }
                    }
                }
            }
        }

        public void DeleteArpeggio(Arpeggio arpeggio)
        {
            arpeggios.Remove(arpeggio);
            ReplaceArpeggio(arpeggio, null);
        }

        public void ReplaceSampleInAllMappings(DPCMSample oldSample, DPCMSample newSample)
        {
            foreach (var inst in instruments)
            {
                if (inst.HasAnyMappedSamples)
                {
                    inst.ReplaceSampleInAllMappings(oldSample, newSample);
                }
            }
        }

        public void DeleteSample(DPCMSample sample)
        {
            samples.Remove(sample);
            ReplaceSampleInAllMappings(sample, null);
        }

        public void DeleteAllSamples()
        {
            foreach (var inst in instruments)
            {
                if (inst.HasAnyMappedSamples)
                {
                    inst.DeleteAllMappings();
                }
            }

            samples.Clear();
        }

        public void DeleteAllSamplesBut(int[] sampleIds)
        {
            for (int i = 0; i < samples.Count;)
            {
                if (Array.IndexOf(sampleIds, samples[i].Id) < 0)
                    DeleteSample(samples[i]);
                else
                    i++;
            }
        }

        public void DeleteAllSongs()
        {
            songs.Clear();
        }

        public void DeleteAllArpeggios()
        {
            arpeggios.Clear();
        }

        public bool IsInstrumentUsedByOtherChannelThanDPCM(Instrument instrument)
        {
            foreach (var song in songs)
            {
                foreach (var channel in song.Channels)
                {
                    if (!channel.IsSampleChannel)
                    {
                        foreach (var pattern in channel.Patterns)
                        {
                            foreach (var note in pattern.Notes.Values)
                            {
                                if (note.Instrument == instrument)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        public string GenerateUniqueSongName(string baseName = "Song")
        {
            if (string.IsNullOrEmpty(baseName))
                baseName = "Song";

            for (int i = 1; ; i++)
            {
                var name = $"{baseName} {i}";
                if (songs.Find(song => song.Name == name) == null)
                    return name;
            }
        }

        public string GenerateUniqueInstrumentName(string baseName = "Instrument")
        {
            if (string.IsNullOrEmpty(baseName))
                baseName = "Instrument";

            for (int i = 1; ; i++)
            {
                var name = $"{baseName} {i}";
                if (instruments.Find(inst => inst.Name == name) == null)
                    return name;
            }
        }

        public string GenerateUniqueArpeggioName(string baseName = "Arpeggio")
        {
            if (string.IsNullOrEmpty(baseName))
                baseName = "Arpeggio";

            for (int i = 1; ; i++)
            {
                var name = $"{baseName} {i}";
                if (arpeggios.Find(arp => arp.Name == name) == null)
                    return name;
            }
        }

        public string GenerateUniqueDPCMSampleName(string baseName)
        {
            if (string.IsNullOrEmpty(baseName))
                baseName = "Sample";

            if (samples.Find(s => s.Name == baseName) == null)
                return baseName;

            for (int i = 1; ; i++)
            {
                var name = $"{baseName} {i}";
                if (samples.Find(s => s.Name == name) == null)
                    return name;
            }
        }

        public string GenerateUniqueFolderName(int type, string baseName = "Folder")
        {
            if (string.IsNullOrEmpty(baseName))
                baseName = "Folder";

            if (!FolderExists(type, baseName))
                return baseName;

            for (int i = 1; ; i++)
            {
                var name = $"{baseName} {i}";
                if (!FolderExists(type, name))
                    return name;
            }
        }

        public bool RenameInstrument(Instrument instrument, string name)
        {
            if (instrument.Name == name)
                return true;
            if (string.IsNullOrEmpty(name))
                return false;

            if (instruments.Find(inst => inst.Name == name) == null)
            {
                instrument.Name = name;
                ConditionalSortInstruments();
                return true;
            }

            return false;
        }

        public void SortInstruments()
        {
            instruments.Sort((i1, i2) =>
            {
                var expComp = i1.Expansion.CompareTo(i2.Expansion);

                if (expComp != 0)
                    return expComp;
                else
                    return AlphaNumericComparer.CompareStatic(i1.Name, i2.Name);
            });
            SortFolders(FolderType.Instrument);
        }

        public void ConditionalSortInstruments()
        {
            if (sortInstruments)
                SortInstruments();
        }

        public void MoveInstrument(Instrument inst, Instrument instBefore)
        {
            if (inst == instBefore)
                return;

            Debug.Assert(instruments.Contains(inst));
            instruments.Remove(inst);

            if (instBefore != null)
                instruments.Insert(instruments.IndexOf(instBefore) + 1, inst);
            else
                instruments.Insert(0, inst);
        }

        public bool RenameArpeggio(Arpeggio arpeggio, string name)
        {
            if (arpeggio.Name == name)
                return true;
            if (string.IsNullOrEmpty(name))
                return false;

            if (arpeggios.Find(arp => arp.Name == name) == null)
            {
                arpeggio.Name = name;
                ConditionalSortArpeggios();
                return true;
            }

            return false;
        }

        public void SortArpeggios()
        {
            arpeggios.Sort((a1, a2) =>
            {
                return AlphaNumericComparer.CompareStatic(a1.Name, a2.Name);
            });
            SortFolders(FolderType.Arpeggio);
        }

        public void ConditionalSortArpeggios()
        {
            if (sortArpeggios)
                SortArpeggios();
        }

        public void MoveArpeggio(Arpeggio arp, Arpeggio arpBefore)
        {
            if (arp == arpBefore)
                return;

            Debug.Assert(arpeggios.Contains(arp));
            arpeggios.Remove(arp);

            if (arpBefore != null)
                arpeggios.Insert(arpeggios.IndexOf(arpBefore) + 1, arp);
            else
                arpeggios.Insert(0, arp);
        }

        public bool RenameSample(DPCMSample sample, string name)
        {
            if (sample.Name == name)
                return true;
            if (string.IsNullOrEmpty(name))
                return false;

            if (samples.Find(s => s.Name == name) == null)
            {
                sample.Name = name;
                ConditionalSortSamples();
                return true;
            }

            return false;
        }

        public void SortSamples()
        {
            samples.Sort((s1, s2) =>
            {
                return AlphaNumericComparer.CompareStatic(s1.Name, s2.Name);
            });
            SortFolders(FolderType.Sample);
        }

        public void ConditionalSortSamples()
        {
            if (sortSamples)
                SortSamples();
        }

        public void MoveSample(DPCMSample sample, DPCMSample sampleBefore)
        {
            if (sample == sampleBefore)
                return;

            Debug.Assert(samples.Contains(sample));
            samples.Remove(sample);

            if (sampleBefore != null)
                samples.Insert(samples.IndexOf(sampleBefore) + 1, sample);
            else
                samples.Insert(0, sample);
        }

        public bool RenameSong(Song song, string name)
        {
            if (song.Name == name)
                return true;
            if (string.IsNullOrEmpty(name))
                return false;

            if (songs.Find(s => s.Name == name) == null)
            {
                song.Name = name;
                return true;
            }

            return false;
        }

        public void SortSongs()
        {
            songs.Sort((s1, s2) =>
            {
                return AlphaNumericComparer.CompareStatic(s1.Name, s2.Name);
            });
            SortFolders(FolderType.Song);
        }

        public void ConditionalSortSongs()
        {
            if (sortSongs)
                SortSongs();
        }

        public void MoveSong(Song song, Song songBefore)
        {
            if (song == songBefore)
                return;

            Debug.Assert(songs.Contains(song));
            songs.Remove(song);

            if (songBefore != null)
                songs.Insert(songs.IndexOf(songBefore) + 1, song);
            else
                songs.Insert(0, song);
        }

        public void SortFolders(int type)
        {
            var foldersForType    = new List<Folder>();
            var foldersOtherTypes = new List<Folder>();

            foreach (var f in folders)
            {
                if (f.Type == type)
                    foldersForType.Add(f);
                else
                    foldersOtherTypes.Add(f);
            }

            foldersForType.Sort((f1, f2) =>
            {
                return AlphaNumericComparer.CompareStatic(f1.Name, f2.Name);
            });

            folders.Clear();
            folders.AddRange(foldersOtherTypes);
            folders.AddRange(foldersForType);
        }

        // "numPolyDpcmVoices" can be 0, not to change it.
        public void SetExpansionAudioMask(int newExpansionMask, int numChannels = 1, bool resizeN163RAM = true, int numPolyDpcmVoices = 0)
        {
            if ((newExpansionMask & ExpansionType.N163Mask) != 0 && numChannels == 0)
                newExpansionMask &= ~ExpansionType.N163Mask;

            var oldExpansionMask   = expansionMask;
            var oldNumN163Channels = expansionNumN163Channels;
            var oldCounts          = ExpansionChannelCounts;

            expansionMask = newExpansionMask;

            if ((newExpansionMask & ExpansionType.PolyDpcmMask) == 0)
                polyDpcmVoices = PolyDpcmMixer.DefaultVoices;
            else if (numPolyDpcmVoices > 0)
                polyDpcmVoices = Utils.Clamp(numPolyDpcmVoices, 1, PolyDpcmMixer.MaxVoices);

            expansionNumN163Channels = (newExpansionMask & ExpansionType.N163Mask) != 0 ? numChannels : 1;

            foreach (var song in songs)
            {
                song.CreateChannels(true, oldExpansionMask, oldCounts);
            }

            if (oldExpansionMask != newExpansionMask)
            {
                for (int i = instruments.Count - 1; i >= 0; i--)
                {
                    var inst = instruments[i];
                    if (!UsesExpansionAudio(inst.Expansion))
                        DeleteInstrument(inst);
                }
            }

            if (oldNumN163Channels != expansionNumN163Channels && resizeN163RAM)
            {
                foreach (var inst in instruments)
                {
                    inst.NotifyN163RAMSizeChanged();
                }
            }
        }

        public int GetActiveChannelCount()
        {
            int channelCount = 0;
            for (int i = 0; i < ChannelType.Count; i++)
                if (IsChannelActive(i)) channelCount++;
            return channelCount;
        }

        // In channel index order (the MMC5 PCM channel is always last, FamiStudio: Dream Update).
        public int[] GetActiveChannelList()
        {
            return Channel.GetChannelsForExpansionMask(expansionMask, ExpansionChannelCounts);
        }

        public bool IsChannelActive(int channelType)
        {
            return IsChannelActive(channelType, expansionMask, ExpansionChannelCounts);
        }

        public int[] GetActiveExpansions()
        {
            var idx = 1;
            var expansions = new int[Utils.NumberOfSetBits(expansionMask) + 1];

            expansions[0] = ExpansionType.None;

            foreach (var i in ExpansionType.DisplayOrder)
            {
                if (i != ExpansionType.None && UsesExpansionAudio(i))
                    expansions[idx++] = i;
            }

            return expansions;
        }

        public static bool IsChannelActive(int channelType, int expansionMask, ChannelCounts counts)
        {
            var exp = ChannelType.GetExpansionTypeForChannelType(channelType);

            if (exp == ExpansionType.None)
                return true;
            if ((expansionMask & ExpansionType.GetMaskFromValue(exp)) == 0)
                return false;

            return ChannelType.GetExpansionChannelIndexForChannelType(channelType) < counts.Get(exp);
        }

        public bool NeedsExpansionInstruments
        {
            get
            {
                for (int i = ExpansionType.Start; i <= ExpansionType.End; i++)
                {
                    if (UsesExpansionAudio(i) && ExpansionType.NeedsExpansionInstrument(i))
                        return true;
                }

                return false;
            }
        }

        public bool UsesSamples
        {
            get
            {
                if (samples.Count == 0)
                    return false;

                foreach (var song in songs)
                {
                    if (song.UsesDpcm)
                        return true;
                }

                return false;
            }
        }

        public int TempoMode
        {
            get
            {
                return tempoMode;
            }
            set
            {
                Debug.Assert(AreSongsEmpty);
                tempoMode = value;
            }
        }

        public bool AreSongsEmpty
        {
            get
            {
                foreach (var song in songs)
                {
                    if (!song.IsEmpty)
                        return false;
                }

                return true;
            }
        }

        public Folder CreateFolder(int type, string name = null)
        {
            if (name == null)
                name = GenerateUniqueFolderName(type);
            else if (FolderExists(type, name))
                return GetFolder(type, name);

            var folder = new Folder(type, name);
            folders.Add(folder);
            ConditionalSortFolders(type);
            return folder;
        }

        public void DeleteFolder(int type, string name)
        {
            Debug.Assert(
                (type == FolderType.Song && songs.Find(s => s.FolderName == name) == null) ||
                (type == FolderType.Instrument && instruments.Find(i => i.FolderName == name) == null) ||
                (type == FolderType.Arpeggio && arpeggios.Find(a => a.FolderName == name) == null) ||
                (type == FolderType.Sample && samples.Find(s => s.FolderName == name) == null));

            folders.RemoveAll(f => f.Type == type && f.Name == name);
        }

        public bool RenameFolder(int type, Folder folder, string name)
        {
            if (folder.Name == name)
                return true;
            if (string.IsNullOrEmpty(name))
                return false;

            if (!FolderExists(type, name))
            {
                var oldName = folder.Name;
                folder.Name = name;

                switch (type)
                {
                    case FolderType.Song:
                        songs.ForEach(s => { if (s.FolderName == oldName) s.FolderName = name; });
                        ConditionalSortSongs();
                        break;
                    case FolderType.Instrument:
                        instruments.ForEach(i => { if (i.FolderName == oldName) i.FolderName = name; });
                        ConditionalSortInstruments();
                        break;
                    case FolderType.Arpeggio:
                        arpeggios.ForEach(a => { if (a.FolderName == oldName) a.FolderName = name; });
                        ConditionalSortArpeggios();
                        break;
                    case FolderType.Sample:
                        samples.ForEach(s => { if (s.FolderName == oldName) s.FolderName = name; });
                        ConditionalSortSamples();
                        break;
                }

                return true;
            }

            return false;
        }

        private void EnsureFolderExist(int type, string name)
        {
            if (string.IsNullOrEmpty(name))
                return;
            CreateFolder(type, name);
        }

        public void EnsureAllFoldersExist(int type)
        {
            // Here we copy the lists since creating folders may re-sort stuff.
            switch (type)
            {
                case FolderType.Song:
                    var songsCopy = songs.ToArray();
                    foreach (var s in songsCopy)
                        EnsureFolderExist(FolderType.Song, s.FolderName);
                    break;
                case FolderType.Instrument:
                    var instrumentsCopy = instruments.ToArray();
                    foreach (var i in instrumentsCopy)
                        EnsureFolderExist(FolderType.Instrument, i.FolderName);
                    break;
                case FolderType.Arpeggio:
                    var arpeggiosCopy = arpeggios.ToArray();
                    foreach (var a in arpeggiosCopy)
                        EnsureFolderExist(FolderType.Arpeggio, a.FolderName);
                    break;
                case FolderType.Sample:
                    var samplesCopy = samples.ToArray();
                    foreach (var s in samplesCopy)
                        EnsureFolderExist(FolderType.Sample, s.FolderName);
                    break;
            }

        }

        public void EnsureAllFoldersExist()
        {
            EnsureAllFoldersExist(FolderType.Song);
            EnsureAllFoldersExist(FolderType.Instrument);
            EnsureAllFoldersExist(FolderType.Arpeggio);
            EnsureAllFoldersExist(FolderType.Sample);
        }

        public void MoveFolder(Folder folder, Folder folderBefore)
        {
            Debug.Assert(folders.Contains(folder));
            folders.Remove(folder);

            if (folderBefore != null)
                folders.Insert(folders.IndexOf(folderBefore) + 1, folder);
            else
                folders.Insert(0, folder);
        }

        private void ConditionalSortFolders(int type)
        {
            switch (type)
            {
                case FolderType.Song:
                    ConditionalSortSongs();
                    break;
                case FolderType.Instrument:
                    ConditionalSortInstruments();
                    break;
                case FolderType.Sample:
                    ConditionalSortSamples();
                    break;
                case FolderType.Arpeggio:
                    ConditionalSortArpeggios();
                    break;
            }
        }

        public void DeleteUnmappedSamples()
        {
            var usedSamples = new List<DPCMSample>();

            foreach (var inst in instruments)
            {
                inst.GetTotalMappedSampleSize(usedSamples);
            }

            // Preserve ordering in case sorting isnt enabled.
            for (var i = samples.Count - 1; i >= 0; i--)
            {
                if (!usedSamples.Contains(samples[i]))
                    samples.RemoveAt(i);
            }

            ConditionalSortSamples();
        }

        public int GetTotalSampleSize()
        {
            lock (DPCMSample.ProcessedDataLock)
            {
                int size = 0;
                foreach (var sample in samples)
                    size += sample.ProcessedData.Length;
                return Math.Min(MaxMappedSampleSize, size);
            }
        }

        public int GetTotalMappedSampleSize()
        {
            lock (DPCMSample.ProcessedDataLock)
            {
                var size = 0;
                var visitedSamples = new List<DPCMSample>(samples.Count);

                foreach (var inst in instruments)
                {
                    size += inst.GetTotalMappedSampleSize(visitedSamples);
                }

                return size;
            }
        }

        private int AutoAssignSamplesBanksRandom(int seed, int bankSize, out bool overflow)
        {
            var rnd = new Random(seed);
            var randomizedSamples = new List<DPCMSample>();
            randomizedSamples.AddRange(samples);

            for (int i = 0; i < randomizedSamples.Count; i++)
            {
                var i0 = rnd.Next(randomizedSamples.Count);
                var i1 = rnd.Next(randomizedSamples.Count);

                Utils.Swap(randomizedSamples, i0, i1);
            }

            foreach (var s in randomizedSamples)
                s.Bank = -1;

            overflow = false;

            var numBanks = 0;
            var bankSizes = new int[MaxDPCMBanks];

            for (var i = 0; i < randomizedSamples.Count; i++)
            {
                var sample = randomizedSamples[i];
                var sampleSize = Utils.AlignSampleOffset(sample.ProcessedData.Length);
                var foundBank = false;

                // Try to insert in existing bank.
                for (var j = 0; j < numBanks; j++)
                {
                    var bankRemainingSize = bankSize - bankSizes[j];
                    if (bankRemainingSize >= sampleSize)
                    {
                        sample.Bank = j;
                        bankSizes[j] += sampleSize;
                        foundBank = true;
                        break;
                    }
                }

                // Start a new bank otherwise
                if (!foundBank)
                {
                    if (numBanks == MaxDPCMBanks - 1)
                    {
                        sample.Bank = 0;
                        overflow = true;
                    }
                    else
                    {
                        sample.Bank = numBanks;
                        bankSizes[numBanks] += sampleSize;
                        numBanks++;
                    }
                }
            }

            return numBanks;
        }

        public int AutoAssignSamplesBanks(int bankSize, out bool overflow)
        {
            const int NumAttempts = 32;

            var optimalNumberOfBanks = Utils.DivideAndRoundUp(GetTotalSampleSize(), bankSize);
            var bestSeed = -1;
            var bestNumBanks = MaxDPCMBanks + 1;
            var bestSizeFirstBanks = 0;

            // This is basically a bin-packing problem. Do a bunch of a attempts
            // inserting samples in random order and keep the best packing.
            for (int k = 0; k < NumAttempts; k++)
            {
                var seedNumBanks = AutoAssignSamplesBanksRandom(k, bankSize, out _);

                if (seedNumBanks < bestNumBanks)
                {
                    bestNumBanks = seedNumBanks;
                    bestSeed = k;
                }

                if (seedNumBanks == optimalNumberOfBanks)
                {
                    // If optimal size, favor tries that put more samples in first banks.
                    var sizeFirstBanks = 0;

                    for (int i = 0; i < seedNumBanks - 1; i++)
                        sizeFirstBanks += GetBankSize(i);

                    if (sizeFirstBanks > bestSizeFirstBanks)
                    {
                        bestSizeFirstBanks = sizeFirstBanks;
                        bestNumBanks = seedNumBanks;
                        bestSeed = k;
                    }
                }
            }

            var numBanks = AutoAssignSamplesBanksRandom(bestSeed, bankSize, out overflow);

            if (overflow)
            {
                // Can't pack within budget, assign to bank zero, will get truncated.
                Log.LogMessage(LogSeverity.Warning, $"Unable to pack DPCM samples to stay within {MaxMappedSampleSize} bytes limit. Some samples will not play correctly.");
            }

            return numBanks;
        }

        public List<DPCMSample> GetSamplesInBank(int bank)
        {
            var samplesInBank = new List<DPCMSample>(samples.Count);

            foreach (var s in samples)
            {
                if (s.Bank == bank)
                    samplesInBank.Add(s);
            }

            // Keep things a bit more deterministic.
            samplesInBank.Sort((s1, s2) => s1.Id.CompareTo(s2.Id));

            return samplesInBank;
        }

        public int GetSampleBankOffset(DPCMSample sample)
        {
            var samplesInSameBank = GetSamplesInBank(sample.Bank);
            var offset = 0;

            for (int i = 0; i < samplesInSameBank.Count; i++)
            {
                var s = samplesInSameBank[i];
                if (s == sample)
                    return offset;
                offset += Utils.AlignSampleOffset(s.ProcessedData.Length);
            }

            return -1; // Sample isnt used.
        }

        public int GetBankSize(int bank)
        {
            var samplesInBank = GetSamplesInBank(bank);
            var size = 0;

            for (int i = 0; i < samplesInBank.Count; i++)
            {
                size += Utils.AlignSampleOffset(samplesInBank[i].ProcessedData.Length);
            }

            return size;
        }

        public byte[] GetPackedSampleData(int bank = 0, int maxBankSize = -1)
        {
            var samplesInBank = GetSamplesInBank(bank);
            var sampleData = new List<byte>();

            foreach (var sample in samplesInBank)
            {
                sampleData.AddRange(sample.ProcessedData);
                var paddedSize = Utils.AlignSampleOffset(sampleData.Count) - sampleData.Count;
                for (int i = 0; i < paddedSize; i++)
                    sampleData.Add(0x55);
            }

            if (maxBankSize > 0 && sampleData.Count > maxBankSize)
                sampleData.RemoveRange(maxBankSize, sampleData.Count - maxBankSize);

            return sampleData.ToArray();
        }

        public void DeleteAllSongsBut(int[] songIds, bool deleteUnusedData = true)
        {
            if (songIds != null)
            {
                for (int i = songs.Count - 1; i >= 0; i--)
                {
                    var song = songs[i];

                    if (Array.IndexOf(songIds, song.Id) < 0)
                    {
                        DeleteSong(song);
                    }
                }
            }

            if (deleteUnusedData)
            {
                Cleanup();
            }
        }

        public void Cleanup(bool removeUnusedSamples = true)
        {
            DeleteUnusedInstruments();
            DeleteUnusedArpeggios();

            if (removeUnusedSamples)
            {
                UnmapUnusedSamples();
                DeleteUnmappedSamples();
            }
        }

        public bool MergeProject(Project otherProject)
        {
            // These validations only make sense when merging songs.
            if (otherProject.Songs.Count > 0)
            {
                if (!ExpansionType.IsMaskIncludedInTheOther(expansionMask, otherProject.expansionMask))
                {
                    Log.LogMessage(LogSeverity.Error, $"Cannot import from a project that uses audio expansions ({ExpansionType.GetStringForMask(otherProject.expansionMask, true)}) that are not enabled in the current project.");
                    return false;
                }

                if (otherProject.tempoMode != tempoMode)
                {
                    Log.LogMessage(LogSeverity.Error, $"Cannot import from a project that uses a different tempo mode.");
                    return false;
                }

                if (otherProject.UsesPolyDpcmExpansion && otherProject.polyDpcmVoices > polyDpcmVoices)
                    Log.LogMessage(LogSeverity.Warning, $"The other project has {otherProject.polyDpcmVoices} voices of DPCM polyphony and this one has {polyDpcmVoices}. The notes of the voices that don't exist here will be lost.");

                otherProject.SetExpansionAudioMask(expansionMask, expansionNumN163Channels, true, polyDpcmVoices);
            }

            // Change all the IDs in the source project.
            List<int> allOtherIds = new List<int>();
            foreach (var inst in otherProject.Instruments)
                inst.ChangeId(GenerateUniqueId());
            foreach (var arp in otherProject.Arpeggios)
                arp.ChangeId(GenerateUniqueId());
            foreach (var sample in otherProject.Samples)
                sample.ChangeId(GenerateUniqueId());
            foreach (var song in otherProject.Songs)
            {
                song.ChangeId(GenerateUniqueId());
                foreach (var channels in song.Channels)
                {
                    foreach (var pattern in channels.Patterns)
                        pattern.ChangeId(GenerateUniqueId());
                }
            }

            // Purely to pass validation.
            otherProject.EnsureNextIdIsLargeEnough();
            otherProject.ValidateIntegrity();

            if (otherProject.Songs.Count > 0)
            {
                // Ignore songs that have name conflicts.
                for (int i = 0; i < otherProject.songs.Count;)
                {
                    var otherSong = otherProject.songs[i];
                    if (GetSong(otherSong.Name) != null)
                    {
                        Log.LogMessage(LogSeverity.Warning, $"Project already contains a song named '{otherSong.Name}', ignoring.");
                        otherProject.DeleteSong(otherSong);
                    }
                    else
                    {
                        i++;
                    }
                }

                if (otherProject.Songs.Count == 0)
                {
                    Log.LogMessage(LogSeverity.Warning, "No songs to import. Aborting.");
                    return false;
                }

                otherProject.Cleanup();
                otherProject.ValidateIntegrity();
            }

            // Match existing samples by name.
            if (otherProject.Samples.Count > 0)
            {
                for (int i = 0; i < otherProject.samples.Count; i++)
                {
                    var otherSample = otherProject.samples[i];
                    var existingSample = GetSample(otherSample.Name);
                    if (existingSample != null)
                    {
                        Log.LogMessage(LogSeverity.Warning, $"Project already contains a DPCM sample named '{existingSample.Name}', assuming it is the same.");

                        otherProject.ReplaceSampleInAllMappings(otherSample, existingSample);
                        otherProject.samples.Insert(otherProject.samples.IndexOf(otherSample), existingSample); // To pass validation.
                        otherProject.DeleteSample(otherSample);
                        otherSample.SetProject(this);
                    }
                    else
                    {
                        samples.Add(otherSample);
                        otherSample.SetProject(this);
                    }

                    EnsureFolderExist(FolderType.Sample, otherSample.FolderName);
                }

                ValidateIntegrity();
            }

            // Match existing instruments by name.
            if (otherProject.instruments.Count > 0)
            {
                for (int i = 0; i < otherProject.instruments.Count; i++)
                {
                    var otherInstrument = otherProject.instruments[i];
                    if (otherInstrument.Expansion == ExpansionType.None || (expansionMask & ExpansionType.GetMaskFromValue(otherInstrument.Expansion)) != 0)
                    {
                        var existingInstrument = GetInstrument(otherInstrument.Name);
                        if (existingInstrument != null)
                        {
                            Log.LogMessage(LogSeverity.Warning, $"Project already contains an instrument named '{existingInstrument.Name}', assuming it is the same.");

                            if (existingInstrument.Expansion == otherInstrument.Expansion)
                            {
                                otherProject.ReplaceInstrument(otherInstrument, existingInstrument);
                                otherProject.instruments.Insert(otherProject.instruments.IndexOf(otherInstrument), existingInstrument); // To pass validation.
                                otherProject.DeleteInstrument(otherInstrument);
                                otherInstrument.SetProject(this);
                            }
                            else
                            {
                                Log.LogMessage(LogSeverity.Warning, $"Instrument '{otherInstrument.Name}' already exists but uses a different expansion, renaming.");

                                // Generate a new name that is unique in both projects.
                                for (int j = 2; ; j++)
                                {
                                    var newName = $"{existingInstrument.Name} ({j})";
                                    if (GetInstrument(newName) == null && otherProject.GetInstrument(newName) == null)
                                    {
                                        otherInstrument.Name = newName;
                                        break;
                                    }
                                }

                                otherInstrument.SetProject(this);
                                instruments.Add(otherInstrument);
                            }
                        }
                        else
                        {
                            otherInstrument.SetProject(this);
                            instruments.Add(otherInstrument);
                        }

                        EnsureFolderExist(FolderType.Instrument, otherInstrument.FolderName);
                    }
                    else
                    {
                        Log.LogMessage(LogSeverity.Warning, $"Instrument '{otherInstrument.Name}' uses an inactive audio expansion, ignoring.");
                    }

                    otherInstrument.PerformPostLoadActions();
                }

                ValidateIntegrity();
            }

            // Match existing arpeggios by name.
            if (otherProject.arpeggios.Count > 0)
            {
                for (int i = 0; i < otherProject.arpeggios.Count; i++)
                {
                    var otherArpeggio = otherProject.arpeggios[i];
                    var existingArpeggio = GetArpeggio(otherArpeggio.Name);
                    if (existingArpeggio != null)
                    {
                        Log.LogMessage(LogSeverity.Warning, $"Project already contains an arpeggio named '{existingArpeggio.Name}', assuming it is the same.");

                        otherProject.ReplaceArpeggio(otherArpeggio, existingArpeggio);
                        otherProject.arpeggios.Insert(otherProject.arpeggios.IndexOf(otherArpeggio), existingArpeggio); // To pass validation.
                        otherProject.DeleteArpeggio(otherArpeggio);
                        otherArpeggio.SetProject(this);
                    }
                    else
                    {
                        arpeggios.Add(otherArpeggio);
                        otherArpeggio.SetProject(this);
                    }

                    EnsureFolderExist(FolderType.Arpeggio, otherArpeggio.FolderName);
                }

                ValidateIntegrity();
            }

            // Finally add the songs.
            foreach (var song in otherProject.Songs)
            {
                song.SetProject(this);
                songs.Add(song);

                EnsureFolderExist(FolderType.Song, song.FolderName);
            }

            ConditionalSortEverything();
            ValidateIntegrity();

            return true;
        }

        private void SortEverything(bool songs)
        {
            SortInstruments();
            SortArpeggios();
            SortSamples();
            if (songs)
                SortSongs();
        }

        public void ConditionalSortEverything()
        {
            ConditionalSortSongs();
            ConditionalSortInstruments();
            ConditionalSortSamples();
            ConditionalSortArpeggios();
        }

        public void MergeIdenticalInstruments()
        {
            var instrumentCrcMap = new Dictionary<uint, Instrument>();

            for (int i = 0; i < instruments.Count;)
            {
                var inst = instruments[i];
                var crc = inst.ComputeCRC();

                if (instrumentCrcMap.TryGetValue(crc, out var matchingInstrument))
                {
                    ReplaceInstrument(inst, matchingInstrument);
                    instruments.RemoveAt(i);
                }
                else
                {
                    instrumentCrcMap[crc] = inst;
                    i++;
                }
            }
        }

        public void RemoveDpcmNotesWithoutMapping()
        {
            foreach (var song in songs)
                song.RemoveDpcmNotesWithoutMapping();
        }

        public void PermanentlyApplyGrooves()
        {
            foreach (var song in songs)
                song.PermanentlyApplyGrooves();
        }

        public void ConvertToFamiStudioTempo()
        {
            Debug.Assert(UsesFamiTrackerTempo);

            tempoMode = TempoType.FamiStudio;

            foreach (var song in songs)
                song.ConvertToFamiStudioTempo();
        }

        public void ConvertToFamiTrackerTempo(bool setDefaults)
        {
            Debug.Assert(UsesFamiStudioTempo);

            if (setDefaults)
            {
                foreach (var song in songs)
                {
                    song.SetDefaultsForTempoMode(TempoType.FamiTracker);
                    song.UpdatePatternStartNotes();
                }
            }
            else
            {
                foreach (var song in songs)
                {
                    song.PermanentlyApplyGrooves();
                    song.FamitrackerTempo = Song.NativeTempoNTSC;
                    song.FamitrackerSpeed = 1;
                }
            }

            tempoMode = TempoType.FamiTracker;

            foreach (var song in songs)
                song.ClearCustomPatternSettingsForFamitrackerTempo();
        }

        public void ConvertToCompoundNotes()
        {
            foreach (var song in songs)
                song.ConvertToCompoundNotes();
        }

        public void ConvertToSimpleNotes()
        {
            foreach (var song in songs)
                song.ConvertToSimpleNotes();
        }

        public void DeleteUnusedInstruments()
        {
            var usedInstruments = new HashSet<Instrument>();

            foreach (var song in songs)
            {
                for (int p = 0; p < song.Length; p++)
                {
                    foreach (var channel in song.Channels)
                    {
                        var pattern = channel.PatternInstances[p];
                        if (pattern != null)
                        {
                            foreach (var note in pattern.Notes.Values)
                            {
                                if (note.Instrument != null)
                                {
                                    //Debug.Assert(note.IsMusical);
                                    usedInstruments.Add(note.Instrument);
                                }
                            }
                        }
                    }
                }
            }

            // Preserve ordering in case sorting isnt enabled.
            for (var i = instruments.Count - 1; i >= 0; i--)
            {
                if (!usedInstruments.Contains(instruments[i]))
                    instruments.RemoveAt(i);
            }

            ConditionalSortInstruments();
        }

        public void UnmapUnusedSamples()
        {
            foreach (var inst in instruments)
            {
                if (inst.HasAnyMappedSamples)
                {
                    var unusedNotes = new HashSet<int>();

                    foreach (var kv in inst.SamplesMapping)
                    {
                        unusedNotes.Add(kv.Key);
                    }

                    foreach (var song in songs)
                    foreach (var channel in song.SampleChannels)
                    {
                        for (int p = 0; p < song.Length; p++)
                        {
                            var pattern = channel.PatternInstances[p];
                            if (pattern != null)
                            {
                                foreach (var note in pattern.Notes.Values)
                                {
                                    if (note.IsMusical && note.Instrument == inst)
                                    {
                                        var mapping = inst.GetDPCMMapping(note.Value);
                                        if (mapping != null && unusedNotes.Contains(note.Value))
                                        {
                                            unusedNotes.Remove(note.Value);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    foreach (var note in unusedNotes)
                    {
                        inst.UnmapDPCMSample(note);
                    }
                }
            }
        }

        public void PermanentlyApplyAllSamplesProcessing()
        {
            foreach (var sample in samples)
            {
                sample.PermanentlyApplyAllProcessing();
            }
        }

        public void DeleteAllN163FdsResampleWavData()
        {
            foreach (var inst in instruments)
            {
                inst.DeleteFdsResampleWavData();
                inst.DeleteN163ResampleWavData();
            }
        }

        public void DeleteUnusedArpeggios()
        {
            var usedArpeggios = new HashSet<Arpeggio>();

            foreach (var song in songs)
            {
                for (int p = 0; p < song.Length; p++)
                {
                    foreach (var channel in song.Channels)
                    {
                        var pattern = channel.PatternInstances[p];
                        if (pattern != null)
                        {
                            foreach (var note in pattern.Notes.Values)
                            {
                                if (note.IsArpeggio)
                                {
                                    //Debug.Assert(note.IsMusical);
                                    usedArpeggios.Add(note.Arpeggio);
                                }
                            }
                        }
                    }
                }
            }

            // Preserve ordering in case sorting isnt enabled.
            for (var i = arpeggios.Count - 1; i >= 0; i--)
            {
                if (!usedArpeggios.Contains(arpeggios[i]))
                    arpeggios.RemoveAt(i);
            }

            ConditionalSortArpeggios();
        }

        class N163Mask
        {
            public ulong[] Bits;
            public int MinIndex = int.MaxValue;
            public int MaxIndex = int.MinValue;

            public N163Mask(int numLongs)
            {
                Bits = new ulong[numLongs];
            }
        };

        public unsafe bool AutoAssignN163WavePositions(out Dictionary<int, int> wavePositions)
        {
            if (!UsesN163Expansion)
            {
                wavePositions = null;
                return true;
            }

            // HACK : Last minute hack, when exporting we spawn multiple WavPlayer threads and
            // those may end up all in this functions.
            lock (this)
            {
                var numN163Instruments = instruments.Count(i => i.IsN163);
                var numN163AutoPos = instruments.Count(i => i.IsN163 && i.N163WaveAutoPos);

                if (numN163AutoPos == 0)
                {
                    wavePositions = null;
                    return true;
                }

                //var A = Platform.TimeSeconds();

                const int numBitsPerLong = sizeof(ulong) * 8;

                var instrumentOverlaps = new Dictionary<Instrument, HashSet<Instrument>>(numN163AutoPos);

                foreach (var song in songs)
                {
                    var numFrames = song.EndLocation.ToAbsoluteNoteIndex(song);
                    var numLongs = Utils.DivideAndRoundUp(numFrames, numBitsPerLong);
                    var instrumentMasks = new Dictionary<Instrument, N163Mask>(numN163Instruments);

                    // Buld a huge bitmask that tells us which frame each instrument is used.
                    // This is a bit overkill, but is very simple.
                    for (var i = 0; i < expansionNumN163Channels; i++)
                    {
                        var channel = song.GetChannelByType(ChannelType.N163Wave1 + i);

                        // TODO : This ignores FamiTracker delayed cuts, so it may generate sub-optimal results when they are used.
                        for (var it = channel.GetSparseNoteIterator(song.StartLocation, song.EndLocation, NoteFilter.Musical); !it.Done; it.Next())
                        {
                            var note = it.Note;

                            if (note.Instrument != null)
                            {
                                if (!instrumentMasks.TryGetValue(note.Instrument, out var mask))
                                {
                                    mask = new N163Mask(numLongs);
                                    instrumentMasks.Add(note.Instrument, mask);
                                }

                                // Start + end of this note, in frame.
                                var idx1 = it.Location.ToAbsoluteNoteIndex(song);
                                var idx2 = Math.Min(idx1 + Math.Min(note.Duration, it.DistanceToNextNote), numFrames - 1);

                                var long1 = idx1 / numBitsPerLong;
                                var long2 = idx2 / numBitsPerLong;
                                var bit1  = idx1 % numBitsPerLong;
                                var bit2  = idx2 % numBitsPerLong;

                                var mask1 = ~((1ul << bit1) - 1ul);
                                var mask2 =  ((1ul << bit2) - 1ul);

                                mask.MinIndex = Math.Min(long1, mask.MinIndex);
                                mask.MaxIndex = Math.Max(long2, mask.MaxIndex);

                                if (long1 == long2)
                                {
                                    mask.Bits[long1] |= (mask1 & mask2);
                                }
                                else
                                {
                                    mask.Bits[long1] |= mask1;
                                    mask.Bits[long2] |= mask2;

                                    for (var j = long1 + 1; j < long2; j++)
                                        mask.Bits[j] = ulong.MaxValue;
                                }
                            }
                        }
                    }

                    // Then "AND" these masks to figure out which instruments overlap, update the map of overlaps.
                    // We create overlaps both ways, so this is O(N^2/2) i guess.
                    var it1 = instrumentMasks.GetEnumerator();
                    while (it1.MoveNext())
                    {
                        var inst1 = it1.Current.Key;
                        var mask1 = it1.Current.Value;

                        var it2 = it1;
                        while (it2.MoveNext())
                        {
                            var inst2 = it2.Current.Key;
                            var mask2 = it2.Current.Value;

                            if ((inst1.N163WaveAutoPos || inst2.N163WaveAutoPos) &&
                                (mask1.MaxIndex >= mask1.MinIndex) &&
                                (mask2.MaxIndex >= mask2.MinIndex))
                            {
                                var idx1 = Math.Max(mask1.MinIndex, mask2.MinIndex);
                                var idx2 = Math.Min(mask1.MaxIndex, mask2.MaxIndex);

                                for (var i = idx1; i <= idx2; i++)
                                {
                                    if ((mask1.Bits[i] & mask2.Bits[i]) != 0)
                                    {
                                        if (inst1.N163WaveAutoPos)
                                        {
                                            if (!instrumentOverlaps.TryGetValue(inst1, out var set1))
                                            {
                                                set1 = new HashSet<Instrument>(numN163Instruments);
                                                instrumentOverlaps.Add(inst1, set1);
                                            }
                                            set1.Add(inst2);
                                        }
                                        if (inst2.N163WaveAutoPos)
                                        {
                                            if (!instrumentOverlaps.TryGetValue(inst2, out var set2))
                                            {
                                                set2 = new HashSet<Instrument>(numN163Instruments);
                                                instrumentOverlaps.Add(inst2, set2);
                                            }
                                            set2.Add(inst1);
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                // Finally, try to assign the wave positions without generating overlap.
                // TODO : Sort instrument by descending wav size + how much they are used maybe?
                wavePositions = new Dictionary<int, int>(numN163AutoPos);

                var maxPos = N163WaveRAMSize * 2;
                var overlapDetected = false;

                foreach (var kv in instrumentOverlaps)
                {
                    var inst1 = kv.Key;
                    var pos1 = 0;
                    var overlapInstruments = kv.Value;
                    var moved = false;

                    do
                    {
                        moved = false;

                        foreach (var inst2 in overlapInstruments)
                        {
                            var pos2 = (int)inst2.N163WavePos;

                            // No position assigned yet, will be done later.
                            if (inst2.N163WaveAutoPos && !wavePositions.TryGetValue(inst2.Id, out pos2))
                            {
                                continue;
                            }

                            // If overlap, try again right after this instrument.
                            if (pos1 + inst1.N163WaveSize > pos2 &&
                                pos2 + inst2.N163WaveSize > pos1)
                            {
                                pos1 = pos2 + inst2.N163WaveSize;
                                moved = true;

                                // Was not able to allocate.
                                if (pos1 + inst1.N163WaveSize > maxPos)
                                {
                                    Log.LogMessage(LogSeverity.Warning, $"Not able to assign a N163 wave position to instrument '{inst1.Name}', reduce wave size or minimize overlap with other instruments. Setting to 0.");
                                    pos1 = 0;
                                    overlapDetected = true;
                                    break;
                                }
                                else
                                {
                                    continue;
                                }
                            }
                        }
                    }
                    while (moved && !overlapDetected);

                    wavePositions.Add(inst1.Id, pos1);
                }

                //var B = Platform.TimeSeconds();
                //Trace.WriteLine($"ASSIGN TIME! {(B - A) * 1000} ms");

                return !overlapDetected;
            }
        }

        public int FindLargestUniqueId()
        {
            var largestUniqueId = 0;

            foreach (var inst in instruments)
                largestUniqueId = Math.Max(largestUniqueId, inst.Id);
            foreach (var arp in arpeggios)
                largestUniqueId = Math.Max(largestUniqueId, arp.Id);
            foreach (var sample in samples)
                largestUniqueId = Math.Max(largestUniqueId, sample.Id);
            foreach (var song in songs)
            {
                largestUniqueId = Math.Max(largestUniqueId, song.Id);
                foreach (var channels in song.Channels)
                {
                    foreach (var pattern in channels.Patterns)
                        largestUniqueId = Math.Max(largestUniqueId, pattern.Id);
                }
            }

            return largestUniqueId;
        }

        // This is to fix issues with older versions where ids go corrupted somehow,
        // likely using the old import instrument function.
        public void EnsureNextIdIsLargeEnough(int largestUniqueId)
        {
            if (largestUniqueId >= nextUniqueId)
            {
                nextUniqueId = largestUniqueId + 1;
            }
        }

        public void EnsureNextIdIsLargeEnough()
        {
            EnsureNextIdIsLargeEnough(FindLargestUniqueId());
        }

#if DEBUG
        private void ValidateDPCMSamples(Dictionary<int, object> idMap)
        {
            foreach (var sample in samples)
            {
                sample.ValidateIntegrity(this, idMap);
            }
        }

        private void ValidateInstruments(Dictionary<int, object> idMap)
        {
            foreach (var inst in instruments)
            {
                inst.ValidateIntegrity(this, idMap);
            }
        }

        private void ValidateArpeggios(Dictionary<int, object> idMap)
        {
            foreach (var arp in arpeggios)
            {
                arp.ValidateIntegrity(this, idMap);
            }
        }

        public void ValidateId(int id)
        {
            Debug.Assert(id < nextUniqueId);
        }
#endif

        public void ValidateIntegrity()
        {
#if DEBUG
            var idMap = new Dictionary<int, object>(); ;

            ValidateDPCMSamples(idMap);
            ValidateInstruments(idMap);
            ValidateArpeggios(idMap);

            foreach (var song in Songs)
                song.ValidateIntegrity(this, idMap);

            Debug.Assert(Note.EmptyNote.IsEmpty);
#endif
        }

        public bool FolderExists(Folder folder)
        {
            return folders.Exists(f => f == folder);
        }

        public bool FolderExists(int type, string name)
        {
            return folders.Exists(f => f.Type == type && f.Name == name);
        }

        public Folder GetFolder(int type, string name)
        {
            return folders.Find(f => f.Type == type && f.Name == name);
        }

        public List<Folder> GetFoldersForType(int type)
        {
            return folders.FindAll(f => f.Type == type);
        }

        public List<Song> GetSongsInFolder(string name)
        {
            return songs.FindAll(s => (name ?? "") == (s.FolderName ?? ""));
        }

        public List<Instrument> GetInstrumentsInFolder(string name)
        {
            return instruments.FindAll(i => (name ?? "") == (i.FolderName ?? ""));
        }

        public List<Arpeggio> GetArpeggiosInFolder(string name)
        {
            return arpeggios.FindAll(a => (name ?? "") == (a.FolderName ?? ""));
        }

        public List<DPCMSample> GetSamplesInFolder(string name)
        {
            return samples.FindAll(s => (name ?? "") == (s.FolderName ?? ""));
        }

        public void ExpandAllFolders(int type, bool expand)
        {
            folders.ForEach(f => { if (f.Type == type) f.Expanded = expand; });
        }

        public void ResetAudioExportSettings()
        {
            this.audioExportConfig = new AudioExportConfig();
        }

        public void ResetVideoExportSettings()
        {
            this.videoExportConfig = new VideoExportConfig();
        }

        public void ResetNsfExportSettings()
        {
            this.nsfExportConfig = new NsfExportConfig();
        }

        public void ResetRomFdsExportSettings()
        {
            this.romFdsExportConfig = new RomFdsExportConfig();
        }

        public void ResetMidiExportSettings()
        {
            this.midiExportConfig = new MidiExportConfig();
        }

        public void ResetVgmExportSettings()
        {
            this.vgmExportConfig = new VgmExportConfig();
        }

        public void ResetFamiStudioTextExportSettings()
        {
            this.famiStudioTextExportConfig = new FamiStudioTextExportConfig();
        }

        public void ResetFamiTrackerTextExportSettings()
        {
            this.famiTrackerTextExportConfig = new FamiTrackerTextExportConfig();
        }

        public void ResetFamiStudioMusicCodeExportSettings()
        {
            this.famiStudioMusicExportConfig = new MusicCodeExportConfig();
        }

        public void ResetFamiStudioSfxCodeExportSettings()
        {
            this.famiStudioSfxExportConfig = new SfxExportConfig();
        }

        public void ResetFamiTone2MusicCodeExportSettings()
        {
            this.famiTone2MusicExportConfig = new MusicCodeExportConfig();
        }

        public void ResetFamiTone2SfxCodeExportSettings()
        {
            this.famiTone2SfxExportConfig = new SfxExportConfig();
        }

        public void SerializeDPCMSamples(ProjectBuffer buffer)
        {
            // Samples
            int sampleCount = samples.Count;
            buffer.Serialize(ref sampleCount);
            buffer.InitializeList(ref samples, sampleCount);

            foreach (var sample in samples)
                sample.Serialize(buffer);
        }

        // This is only used for pre-4.1.0 files where we had just 1 global "DPCM instrument".
        public void SerializeOldDPCMSamplesMapping(ProjectBuffer buffer, out Dictionary<int, DPCMSampleMapping> legacyMappings)
        {
            ulong mappingMask = 0;
            buffer.Serialize(ref mappingMask);

            if (mappingMask != 0)
            {
                legacyMappings = new Dictionary<int, DPCMSampleMapping>();

                for (int i = 0; i < 64; i++)
                {
                    if ((mappingMask & (((ulong)1) << i)) != 0)
                    {
                        const int OldDPCMNoteMin = 0x0c;

                        var mapping = new DPCMSampleMapping();
                        mapping.Serialize(buffer);
                        legacyMappings.Add(OldDPCMNoteMin + i, mapping);
                    }
                }
            }
            else
            {
                legacyMappings = null;
            }
        }

        public void SerializeDPCMState(ProjectBuffer buffer, out Dictionary<int, DPCMSampleMapping> legacyMappings)
        {
            SerializeDPCMSamples(buffer);

            // At version 15 (FamiStudio 4.1.0) we moved DPCM samples mapping to instruments, a-la Famitracker.
            if (buffer.Version < 15)
            {
                SerializeOldDPCMSamplesMapping(buffer, out legacyMappings);
            }
            else
            {
                legacyMappings = null;
            }
        }

        private void CreateLegacyDPCMInstrument(Dictionary<int, DPCMSampleMapping> legacyMappings)
        {
            if (legacyMappings != null)
            {
                // Create the old "DPCM Instrument".
                var dpcmInstrumentName = GetInstrument("DPCM Instrument") == null ? "DPCM Instrument" : GenerateUniqueInstrumentName("DPCM Instrument");
                var dpcmInstrument = CreateInstrument(ExpansionType.None, dpcmInstrumentName);

                foreach (var kv in legacyMappings)
                {
                    dpcmInstrument.MapDPCMSample(kv.Key, kv.Value.Sample, kv.Value.Pitch, kv.Value.Loop);
                }

                // Assign this instrument to all the notes of the DPCM channel (which had a "null" instrument before)
                foreach (var song in songs)
                {
                    foreach (var pattern in song.Channels[ChannelType.Dpcm].Patterns)
                    {
                        foreach (var note in pattern.Notes.Values)
                        {
                            note.Instrument = dpcmInstrument;
                        }
                    }
                }
            }
        }

        public void SerializeInstrumentState(ProjectBuffer buffer)
        {
            int instrumentCount = instruments.Count;
            buffer.Serialize(ref instrumentCount);
            buffer.InitializeList(ref instruments, instrumentCount);
            foreach (var instrument in instruments)
                instrument.Serialize(buffer);
        }

        public void SerializeArpeggioState(ProjectBuffer buffer)
        {
            int arpeggioCount = arpeggios.Count;
            buffer.Serialize(ref arpeggioCount);
            buffer.InitializeList(ref arpeggios, arpeggioCount);
            foreach (var arp in arpeggios)
                arp.Serialize(buffer);
        }


        public void Serialize(ProjectBuffer buffer, bool includeSamples = true)
        {
            if (!buffer.IsForUndoRedo)
            {
                buffer.Serialize(ref nextUniqueId);
            }

            if (buffer.Version >= 15)
            {
                buffer.Serialize(ref sortSongs);
                buffer.Serialize(ref sortInstruments);
                buffer.Serialize(ref sortSamples);
                buffer.Serialize(ref sortArpeggios);
            }
            else if (buffer.Version >= 10)
            {
                // At version 10 (FamiStudio 3.0.0) we allowed song re-ordering, do not assume sorting.
                sortSongs = false;
            }

            // At version 2 (FamiStudio 1.1.0) we added project properties
            if (buffer.Version >= 2)
            {
                buffer.Serialize(ref name);
                buffer.Serialize(ref author);
                buffer.Serialize(ref copyright);

                // Version 2 (FamiStudio 1.1.0) had a typo in the name of the author.
                if (buffer.Version < 3 && author == "Unkown")
                {
                    author = "Unknown";
                }
            }

            // At version 4 (FamiStudio 1.4.0) we added basic expansion audio.
            if (buffer.Version >= 4)
            {
                buffer.Serialize(ref expansionMask);

                // At version 11 (FamiStudio 3.1.0) we added support for multiple audio expansions.
                if (buffer.Version < 12)
                    expansionMask = ExpansionType.GetMaskFromValue(expansionMask);
            }

            // At version 5 (FamiStudio 2.0.0) we added support for Namco 163 and advanced tempo mode.
            if (buffer.Version >= 5)
            {
                buffer.Serialize(ref expansionNumN163Channels);
                buffer.Serialize(ref tempoMode);
            }
            else
            {
                tempoMode = TempoType.FamiTracker;
            }

            if (buffer.Version >= 6)
            {
                buffer.Serialize(ref pal);
            }

            // At version 19 (FamiStudio 4.5.0), we added saving project export settings.
            if (buffer.Version >= 19)
            {
                audioExportConfig.Serialize(buffer);
                videoExportConfig.Serialize(buffer);
                nsfExportConfig.Serialize(buffer);
                romFdsExportConfig.Serialize(buffer);
                midiExportConfig.Serialize(buffer);
                vgmExportConfig.Serialize(buffer);
                famiStudioTextExportConfig.Serialize(buffer);
                famiTrackerTextExportConfig.Serialize(buffer);
                famiStudioMusicExportConfig.Serialize(buffer);
                famiStudioSfxExportConfig.Serialize(buffer);
                famiTone2MusicExportConfig.Serialize(buffer);
                famiTone2SfxExportConfig.Serialize(buffer);
            }

            // At version 17 (FamiStudio 4.3.0) we added support for tuning frequency (ex: A = 440Hz).
            if (buffer.Version >= 17)
            {
                buffer.Serialize(ref tuning);
            }

            // At version 16 (FamiStudio 4.2.0) we added little folders in the project explorer and
            // some sound-engine specific options.
            if (buffer.Version >= 16)
            {
                var folderCount = folders.Count;
                buffer.Serialize(ref folderCount);
                buffer.InitializeList(ref folders, folderCount);
                foreach (var folder in folders)
                {
                    folder.Serialize(buffer);
                }

                buffer.Serialize(ref soundEngineUsesExtendedInstruments);
                buffer.Serialize(ref soundEngineUsesExtendedDpcm);
                buffer.Serialize(ref soundEngineUsesBankSwitching);
            }

            // At version 16 (FamiStudio 4.2.0) we added project-specific mixer settings that can
            // override the app's settings.
            if (buffer.Version >= 16)
            {
                var overrideMask = 0;

                if (buffer.IsWriting)
                {
                    // Only save the settings if they are overriden AND we are really using this
                    // expansion. This is in case we want to change the default settings later.
                    // We wont end up with a bunch of files with outdated settings. Note that
                    // bit 0 is 2A03, so its shifted by 1 compared to regular expansion mask.
                    for (var i = 0; i < mixerSettings.Length; i++)
                    {
                        var bit = 1 << i;
                        var expEnabled = i == 0 || (bit & (expansionMask << 1)) != 0;
                        if (mixerSettings[i].Override && expEnabled)
                            overrideMask |= bit;
                    }
                }

                if (buffer.IsForUndoRedo)
                    buffer.Serialize(ref allowMixerOverride);
                buffer.Serialize(ref overrideBassCutoffHz);
                if (overrideBassCutoffHz)
                    buffer.Serialize(ref bassCutoffHz);
                buffer.Serialize(ref overrideMask);

                if (buffer.IsReading)
                {
                    Array.Copy(ExpansionMixer.DefaultExpansionMixerSettings, mixerSettings, mixerSettings.Length);
                }

                for (var i = 0; i < mixerSettings.Length; i++)
                {
                    if ((overrideMask & (1 << i)) != 0)
                    {
                        mixerSettings[i].Serialize(buffer);
                        mixerSettings[i].Override = true;
                    }
                }
            }

            // At version 1022 (FamiStudio: Dream Update) we added the VT02 DMA PCM option.
            if (buffer.Version >= Project.DreamUpdate3Version)
                buffer.Serialize(ref vt02PcmDma);

            // At version 1023 (FamiStudio: Dream Update) we added the VT32 and the VT369 sample rate and mixing.
            if (buffer.Version >= Project.DreamUpdate4Version)
            {
                buffer.Serialize(ref vt32Pcm);
                buffer.Serialize(ref vt32Rate);
                buffer.Serialize(ref vt369Rate);
                buffer.Serialize(ref vt369Mix);

                if (buffer.IsReading)
                {
                    Vt369Mix  = vt369Mix;
                    Vt32Rate  = vt32Rate;
                    Vt369Rate = vt369Rate;
                }
            }
            else if (buffer.IsReading && UsesVt369Expansion)
            {
                vt369Mix = Vt369Apu.Mix16Bits; // The only one at that time, so that old projects sound the same.
            }

            // At version 1024 (FamiStudio: Dream Update) we added the circuit of the M50805 and the 3-bit ADPCM.
            if (buffer.Version >= Project.DreamUpdate5Version)
            {
                buffer.Serialize(ref m50805Circuit);
                buffer.Serialize(ref adpcm3BitRate);

                if (buffer.IsReading)
                    Adpcm3BitRate = adpcm3BitRate;
            }
            else if (buffer.IsReading && UsesM50805Expansion)
            {
                m50805Circuit = false; // Old projects sound the same.
            }

            // At version 1025 (FamiStudio: Dream Update) we added the output of the MSM6585 and the WR550400 / WR550402.
            if (buffer.Version >= Project.DreamUpdate6Version)
            {
                buffer.Serialize(ref msm6585Filter);
                buffer.Serialize(ref wr550400Rate);

                if (buffer.IsReading)
                    Wr550400Rate = wr550400Rate;
            }
            else if (buffer.IsReading && UsesMsm6585Expansion)
            {
                msm6585Filter = true; // Old projects sound the same.
            }

            // At version 1026 (FamiStudio: Dream Update) we added the 4-bit DAC of City Fighter IV and the TMS5220.
            if (buffer.Version >= Project.DreamUpdate7Version)
            {
                buffer.Serialize(ref cf4DacRate);
                buffer.Serialize(ref cf4DacFilter);

                if (buffer.IsReading)
                    Cf4DacRate = cf4DacRate;
            }

            // At version 1027 (FamiStudio: Dream Update) we added the Asder PC-95 and the DRIPGAME.
            if (buffer.Version >= Project.DreamUpdate8Version)
            {
                buffer.Serialize(ref dripGameRate);

                if (buffer.IsReading)
                    DripGameRate = dripGameRate;
            }

            // At version 1029 (FamicloneStudio) we added the DPCM polyphony and the sound of the famiclones.
            if (buffer.Version >= Project.DreamUpdate10Version)
            {
                buffer.Serialize(ref consoleSound);
                buffer.Serialize(ref upd7756CartridgeLevel);
                buffer.Serialize(ref asderBoard);

                if (buffer.IsReading)
                    ConsoleSound = consoleSound;
            }

            // At version 1030 (FamicloneStudio) we added the number of voices of the DPCM polyphony.
            if (buffer.Version >= Project.DreamUpdate11Version)
            {
                buffer.Serialize(ref polyDpcmVoices);

                if (buffer.IsReading)
                    polyDpcmVoices = Utils.Clamp(polyDpcmVoices, 1, PolyDpcmMixer.MaxVoices);
            }

            // At version 1031 (FamicloneStudio) we added the MXM-1.
            if (buffer.Version >= Project.DreamUpdate12Version)
            {
                buffer.Serialize(ref mxm1Echo);
                buffer.Serialize(ref mxm1EchoTime);

                if (buffer.IsReading)
                {
                    Mxm1Echo = mxm1Echo;
                    Mxm1EchoTime = mxm1EchoTime;
                }
            }

            // DPCM samples
            var legacyMappings = (Dictionary<int, DPCMSampleMapping>)null;
            if (includeSamples)
            {
                SerializeDPCMState(buffer, out legacyMappings);
            }

            // Instruments
            SerializeInstrumentState(buffer);

            // At version 7 (FamiStudio 2.2.0) we added support for arpeggios.
            if (buffer.Version >= 7)
            {
                // Arpeggios
                SerializeArpeggioState(buffer);
            }

            // Songs
            int songCount = songs.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songs, songCount);
            foreach (var song in songs)
            {
                song.Serialize(buffer);
            }

            CreateLegacyDPCMInstrument(legacyMappings);

            if (buffer.IsReading && !buffer.IsForUndoRedo)
            {
                EnsureNextIdIsLargeEnough();

                // At version 10 (FamiStudio 3.0.0) we allow users to re-order songs.
                // At version 15 (FamiStudio 4.1.0) we adding sorting options on everything.
                if (buffer.Version < 15)
                {
                    SortEverything(buffer.Version < 10);
                }

                EnsureAllFoldersExist();
            }
        }

        public Project DeepClone()
        {
            var saveSerializer = new ProjectSaveBuffer(this);
            Serialize(saveSerializer);
            var newProject = new Project();
            var loadSerializer = new ProjectLoadBuffer(newProject, saveSerializer.GetBuffer(), Version);
            newProject.Serialize(loadSerializer);
            newProject.ValidateIntegrity();
            return newProject;
        }
    }

    public class ChannelExportSettings
    {
        private int  songId;
        private int  channelType;
        private bool enabled;
        private int  panning;
        private int  transpose;
        private int  trigger;

        public int  SongId      { get => songId;      set => songId      = value; }
        public int  ChannelType { get => channelType; set => channelType = value; }
        public bool Enabled     { get => enabled;     set => enabled     = value; }
        public int  Panning     { get => panning;     set => panning     = value; }
        public int  Transpose   { get => transpose;   set => transpose   = value; }
        public int  Trigger     { get => trigger;     set => trigger     = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref channelType);
            buffer.Serialize(ref enabled);
            buffer.Serialize(ref panning);
            buffer.Serialize(ref transpose);
            buffer.Serialize(ref trigger);
        }
    }

    public class SongListExportSettings
    {
        private int  songId;
        private bool enabled;

        public int  SongId  { get => songId;  set => songId  = value; }
        public bool Enabled { get => enabled; set => enabled = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref enabled);
        }
    }

    public class MidiInstrumentExportSettings
    {
        private int songId;
        private int mode = MidiExportInstrumentMode.Instrument;
        private int typeId; // Instrument ID / channel type.
        private int index;  // Index of MIDI instrument.

        public int SongId { get => songId; set => songId = value; }
        public int Mode   { get => mode;   set => mode   = value; }
        public int TypeId { get => typeId; set => typeId = value; }
        public int Index  { get => index;  set => index  = value; }

        public int Example { get => Example; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref mode);
            buffer.Serialize(ref typeId);
            buffer.Serialize(ref index);
        }
    }

    public class AudioExportConfig
    {
        private int     songId     = -1; // Unset.
        private string  format;
        private string  samplerate;
        private string  bitRate;
        private string  loopMode;
        private int     loopCount  = 1;
        private int     duration   = 120;
        private int     delay      = 0;
        private bool    separateFiles;
        private bool    separateIntro;
        private bool    stereo;

        private List<ChannelExportSettings> channels = new List<ChannelExportSettings>(); 

        public int    SongId        { get => songId;        set => songId        = value; }
        public string Format        { get => format;        set => format        = value; }
        public string BitRate       { get => bitRate;       set => bitRate       = value; }
        public string SampleRate    { get => samplerate;    set => samplerate    = value; }
        public string LoopMode      { get => loopMode;      set => loopMode      = value; }
        public int    LoopCount     { get => loopCount;     set => loopCount     = value; }
        public int    Duration      { get => duration;      set => duration      = value; }
        public int    Delay         { get => delay;         set => delay         = value; }
        public bool   SeparateFiles { get => separateFiles; set => separateFiles = value; }
        public bool   SeparateIntro { get => separateIntro; set => separateIntro = value; }
        public bool   Stereo        { get => stereo;        set => stereo        = value; }

        public List<ChannelExportSettings> Channels { get => channels; set => channels = value; }

        public AudioExportConfig()
        {
        }

        private ChannelExportSettings FindChannel(Song song, int channelIdx)
        {
            return channels.Find(c => c.SongId == song.Id && c.ChannelType == song.Channels[channelIdx].Type);
        }

        // Position of each channel of a song, from 0 (left) to 100 (right).
        public int[] GetPanning(Song song)
        {
            var panning = new int[song.Channels.Length];
            for (int i = 0; i < panning.Length; i++)
                panning[i] = FindChannel(song, i)?.Panning ?? 50;
            return panning;
        }

        public void SetPanning(Song song, int[] panning)
        {
            for (int i = 0; i < panning.Length; i++)
            {
                var channel = FindChannel(song, i);
                if (channel == null)
                {
                    channel = new ChannelExportSettings() { SongId = song.Id, ChannelType = song.Channels[i].Type, Enabled = true };
                    channels.Add(channel);
                }

                channel.Panning = panning[i];
            }
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref format);
            buffer.Serialize(ref samplerate);
            buffer.Serialize(ref bitRate);
            buffer.Serialize(ref loopMode);
            buffer.Serialize(ref loopCount);
            buffer.Serialize(ref duration);
            buffer.Serialize(ref delay);
            buffer.Serialize(ref separateFiles);
            buffer.Serialize(ref separateIntro);
            buffer.Serialize(ref stereo);

            var channelCount = channels.Count;
            buffer.Serialize(ref channelCount);
            buffer.InitializeList(ref channels, channelCount);

            foreach (var channel in channels)
            {
                channel.Serialize(buffer);
            }
        }
    }

    public class VideoExportConfig
    {        
        private int    songId                = -1; // Unset.
        private string mode;
        private string resolution;
        private string frameRate;
        private string audioBitRate;
        private string videoBitRate;
        private int    loopCount             = 1;
        private int    delay                 = 0;
        private int    oscColumns            = -1; // Unset.
        private int    oscWindow             = 2;
        private int    oscThickness          = 2;
        private string oscColour;
        private string pianoRollWidth;
        private string pianoRollZoom;
        private int    pianoRollRows         = -1; // Unset.
        private string pianoRollPerspective;
        private bool   overlayRegisters;
        private bool   stereo;

        private List<ChannelExportSettings> channels = new List<ChannelExportSettings>(); 

        public int    SongId               { get => songId;               set => songId               = value; }
        public string Mode                 { get => mode;                 set => mode                 = value; }
        public string Resolution           { get => resolution;           set => resolution           = value; }
        public string FrameRate            { get => frameRate;            set => frameRate            = value; }
        public string AudioBitRate         { get => audioBitRate;         set => audioBitRate         = value; }
        public string VideoBitRate         { get => videoBitRate;         set => videoBitRate         = value; }
        public int    LoopCount            { get => loopCount;            set => loopCount            = value; }
        public int    Delay                { get => delay;                set => delay                = value; }
        public int    OscColumns           { get => oscColumns;           set => oscColumns           = value; }
        public int    OscWindow            { get => oscWindow;            set => oscWindow            = value; }
        public int    OscThickness         { get => oscThickness;         set => oscThickness         = value; }
        public string OscColour            { get => oscColour;            set => oscColour            = value; }
        public string PianoRollWidth       { get => pianoRollWidth;       set => pianoRollWidth       = value; }
        public string PianoRollZoom        { get => pianoRollZoom;        set => pianoRollZoom        = value; }
        public int    PianoRollRows        { get => pianoRollRows;        set => pianoRollRows        = value; }
        public string PianoRollPerspective { get => pianoRollPerspective; set => pianoRollPerspective = value; }
        public bool   OverlayRegisters     { get => overlayRegisters;     set => overlayRegisters     = value; }
        public bool   Stereo               { get => stereo;               set => stereo               = value; }

        public List<ChannelExportSettings> Channels { get => channels; set => channels = value; }

        public VideoExportConfig()
        {
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref mode);
            buffer.Serialize(ref resolution);
            buffer.Serialize(ref frameRate);
            buffer.Serialize(ref audioBitRate);
            buffer.Serialize(ref videoBitRate);
            buffer.Serialize(ref loopCount);
            buffer.Serialize(ref delay);
            buffer.Serialize(ref oscColumns);
            buffer.Serialize(ref oscWindow);
            buffer.Serialize(ref oscThickness);
            buffer.Serialize(ref oscColour);
            buffer.Serialize(ref pianoRollWidth);
            buffer.Serialize(ref pianoRollZoom);
            buffer.Serialize(ref pianoRollRows);
            buffer.Serialize(ref pianoRollPerspective);
            buffer.Serialize(ref overlayRegisters);
            buffer.Serialize(ref stereo);

            var channelCount = channels.Count;
            buffer.Serialize(ref channelCount);
            buffer.InitializeList(ref channels, channelCount);

            foreach (var channel in channels)
            {
                channel.Serialize(buffer);
            }
        }
    }

    public class NsfExportConfig
    {
        private string name;
        private string artist;
        private string copyright;
        private string format;
        private string mode;
        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public string Name      { get => name;      set => name      = value; }
        public string Artist    { get => artist;    set => artist    = value; }
        public string Copyright { get => copyright; set => copyright = value; }
        public string Format    { get => format;    set => format    = value; }
        public string Mode      { get => mode;      set => mode      = value; }
        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public NsfExportConfig()
        {
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref name);
            buffer.Serialize(ref artist);
            buffer.Serialize(ref copyright);
            buffer.Serialize(ref format);
            buffer.Serialize(ref mode);

            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public class RomFdsExportConfig
    {
        private string type;
        private string name;
        private string artist;
        private string mode;

        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public string Type   { get => type;   set => type   = value; }
        public string Name   { get => name;   set => name   = value; }
        public string Artist { get => artist; set => artist = value; }
        public string Mode   { get => mode;   set => mode   = value; }

        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public RomFdsExportConfig()
        {
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref type);
            buffer.Serialize(ref name);
            buffer.Serialize(ref artist);
            buffer.Serialize(ref mode);

            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public class MidiExportConfig
    {
        private int    songId = -1; // Unset.
        private bool   volumeVelocity = true;
        private bool   slidesAsPitch  = true;
        private int    pitchWheelRange = 24;
        private string mode;
        private List<MidiInstrumentExportSettings> midiInstruments = new List<MidiInstrumentExportSettings>();

        public int    SongId          { get => songId;          set => songId          = value; }
        public bool   VolumeVelocity  { get => volumeVelocity;  set => volumeVelocity  = value; }
        public bool   SlidesAsPitch   { get => slidesAsPitch;   set => slidesAsPitch   = value; }
        public int    PitchWheelRange { get => pitchWheelRange; set => pitchWheelRange = value; }
        public string Mode            { get => mode;            set => mode            = value; }
        public List<MidiInstrumentExportSettings> MidiInstruments { get => midiInstruments; set => midiInstruments = value; }

        public MidiExportConfig()
        {
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref volumeVelocity);
            buffer.Serialize(ref slidesAsPitch);
            buffer.Serialize(ref pitchWheelRange);
            buffer.Serialize(ref mode);

            var instCount = midiInstruments.Count;
            buffer.Serialize(ref instCount);
            buffer.InitializeList(ref midiInstruments, instCount);

            foreach (var inst in midiInstruments)
            {
                inst.Serialize(buffer);
            }
        }
    }

    public class VgmExportConfig
    {
        // All are unset here, aside from smooth looping.
        private int    songId = -1;
        private string trackTitle;
        private string gameName;
        private string system;
        private string composer;
        private string date;
        private string vgmBy;
        private string notes;
        private bool   smoothLoop = true;

        public int    SongId     { get => songId;     set => songId     = value; }
        public string TrackTitle { get => trackTitle; set => trackTitle = value; }
        public string GameName   { get => gameName;   set => gameName   = value; }
        public string System     { get => system;     set => system     = value; }
        public string Composer   { get => composer;   set => composer   = value; }
        public string Date       { get => date;       set => date       = value; }
        public string VgmBy      { get => vgmBy;      set => vgmBy      = value; }
        public string Notes      { get => notes;      set => notes      = value; }
        public bool   SmoothLoop { get => smoothLoop; set => smoothLoop = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref songId);
            buffer.Serialize(ref trackTitle);
            buffer.Serialize(ref gameName);
            buffer.Serialize(ref system);
            buffer.Serialize(ref composer);
            buffer.Serialize(ref date);
            buffer.Serialize(ref vgmBy);
            buffer.Serialize(ref notes);
            buffer.Serialize(ref smoothLoop);
        }
    }

    public class FamiStudioTextExportConfig
    {
        private bool deleteUnusedData;
        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public bool DeleteUnusedData { get => deleteUnusedData; set => deleteUnusedData = value; }
        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref deleteUnusedData);

            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public class FamiTrackerTextExportConfig
    {
        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public class MusicCodeExportConfig
    {
        private string format;
        private bool   separate;
        private string songName = "{project}_{song}";
        private string dmcName = "{project}";
        private string dmcExportMode;
        private bool   unusedMappings;
        private bool   songListInclude;
        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public string Format          { get => format;          set => format           = value; }
        public bool   Separate        { get => separate;        set => separate         = value; }
        public string SongName        { get => songName;        set => songName         = value; }
        public string DmcName         { get => dmcName;         set => dmcName          = value; }
        public string DmcExportMode   { get => dmcExportMode;   set => dmcExportMode    = value; }
        public bool   UnusedMappings  { get => unusedMappings;  set => unusedMappings   = value; }
        public bool   SongListInclude { get => songListInclude; set => songListInclude  = value; }
        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref format);
            buffer.Serialize(ref separate);
            buffer.Serialize(ref songName);
            buffer.Serialize(ref dmcName);
            buffer.Serialize(ref dmcExportMode);
            buffer.Serialize(ref unusedMappings);
            buffer.Serialize(ref songListInclude);

            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public class SfxExportConfig
    {
        private string format;
        private string mode;
        private bool   include;
        private List<SongListExportSettings> songList = new List<SongListExportSettings>();

        public string Format  { get => format;  set => format  = value; }
        public string Mode    { get => mode;    set => mode    = value; }
        public bool   Include { get => include; set => include = value; }
        public List<SongListExportSettings> SongList { get => songList; set => songList = value; }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref format);
            buffer.Serialize(ref mode);
            buffer.Serialize(ref include);

            var songCount = songList.Count;
            buffer.Serialize(ref songCount);
            buffer.InitializeList(ref songList, songCount);

            foreach (var song in songList)
            {
                song.Serialize(buffer);
            }
        }
    }

    public static class FolderType
    {
        public const int Song       = 0;
        public const int Instrument = 1;
        public const int Arpeggio   = 2;
        public const int Sample     = 3;
    }

    public class Folder
    {
        private int    type;
        private string name;
        private bool   expanded = true;

        public int    Type     { get => type;     set => type     = value; }
        public string Name     { get => name;     set => name     = value; }
        public bool   Expanded { get => expanded; set => expanded = value; }

        public Folder()
        {
        }

        public Folder(int t, string n)
        {
            type = t;
            name = n;
        }

        public void Serialize(ProjectBuffer buffer)
        {
            buffer.Serialize(ref type);
            buffer.Serialize(ref name);
            buffer.Serialize(ref expanded);
        }

        public override string ToString()
        {
            return name;
        }
    }

    public static class ExpansionType
    {
        public const int None  = 0;
        public const int Vrc6  = 1;
        public const int Vrc7  = 2;
        public const int Fds   = 3;
        public const int Mmc5  = 4;
        public const int N163  = 5;
        public const int S5B   = 6;
        public const int EPSM  = 7;
        public const int VT02  = 8; // FamiStudio: Dream Update
        public const int Upd7756 = 9;  // FamiStudio: Dream Update, NEC uPD7756C (Jaleco)
        public const int Msm6585 = 10; // FamiStudio: Dream Update, OKI MSM6585 (Rinco Talkman)
        public const int Ym2413 = 11;  // FamiStudio: Dream Update, Yamaha YM2413 (full OPLL, 9 FM + drums)
        public const int Vt369 = 12;   // FamiStudio: Dream Update, V.R. Technology VT369 ADPCM
        public const int Vt32  = 13;   // FamiStudio: Dream Update, V.R. Technology VT32 ADPCM / PCM
        public const int M50805 = 14;  // FamiStudio: Dream Update, Mitsubishi M50805 speech synthesizer (Bandai)
        public const int Start = 1;
        public const int Adpcm3Bit = 15; // FamiStudio: Dream Update, 3-bit ADPCM chip of the Taikee TK-8007 consoles (nobody knows its name)
        public const int Wr550400 = 16;  // FamiStudio: Dream Update, WR550400 / WR550402 voice chips (bootleg of Moe Pro!)
        public const int Cf4Dac = 17;    // FamiStudio: Dream Update, 4-bit DAC of City Fighter IV
        public const int Tms5220 = 18;   // FamiStudio: Dream Update, Texas Instruments TMS5220 speech (LPC-PE, educational Famiclones)
        public const int Asder = 19;     // FamiStudio: Dream Update, speech chip of the Asder / LittleCom PC-95 (nobody knows its name)
        public const int DripGame = 20;  // FamiStudio: Dream Update, 8-bit PCM of the DRIPGAME mapper (homebrew, by Quietust)
        public const int Um5100 = 21;    // FamiStudio: Dream Update, UMC UM5100, 1-bit delta (bootleg of Moero!! Pro Yakyuu)
        public const int Tsp50C04 = 22;  // FamiStudio: Dream Update, Texas Instruments TSP50C04 speech (LPC-D6, Subor V and SB-97)
        public const int PolyDpcm = 23;  // FamicloneStudio, 3 wave voices mixed by the CPU and played by the DPCM channel. Not a chip.
        public const int Mxm1 = 24;      // FamicloneStudio, MXM-1, the mapper of Former Dawn (Something Nerdy Studios)
        public const int End   = 24;
        public const int Count = 25;

        // The values above are saved in the files, so new expansions are always added at the end. This is the
        // order used to display them, with the chips of the same family together (FamiStudio: Dream Update).
        public static readonly int[] DisplayOrder = { None, Vrc6, Vrc7, Fds, Mmc5, N163, S5B, EPSM, PolyDpcm, VT02, Vt32, Vt369, Upd7756, Msm6585, Wr550400, Adpcm3Bit, Um5100, Cf4Dac, DripGame, Mxm1, M50805, Tms5220, Tsp50C04, Asder, Ym2413 };

        // The ones that are really chips, for the list of expansions. The DPCM polyphony has its own option.
        public static readonly int[] ChipDisplayOrder = DisplayOrder.Where(e => e != PolyDpcm).ToArray();

        public const int NoneMask = 0;
        public const int Vrc6Mask = (1 << 0);
        public const int Vrc7Mask = (1 << 1);
        public const int FdsMask  = (1 << 2);
        public const int Mmc5Mask = (1 << 3);
        public const int N163Mask = (1 << 4);
        public const int S5BMask  = (1 << 5);
        public const int EPSMMask = (1 << 6);
        public const int VT02Mask = (1 << 7);
        public const int Upd7756Mask = (1 << 8);
        public const int Msm6585Mask = (1 << 9);
        public const int Ym2413Mask = (1 << 10);
        public const int Vt369Mask = (1 << 11);
        public const int Vt32Mask = (1 << 12);
        public const int M50805Mask = (1 << 13);
        public const int Adpcm3BitMask = (1 << 14);
        public const int Wr550400Mask = (1 << 15);
        public const int Cf4DacMask = (1 << 16);
        public const int Tms5220Mask = (1 << 17);
        public const int AsderMask = (1 << 18);
        public const int DripGameMask = (1 << 19);
        public const int Um5100Mask = (1 << 20);
        public const int Tsp50C04Mask = (1 << 21);
        public const int PolyDpcmMask = (1 << 22);
        public const int Mxm1Mask = (1 << 23);

        // Expansions that are emulated in C# by FamiStudio: Dream Update only (no sound engine, NSF, etc.)
        public const int AppOnlyMask = VT02Mask | Upd7756Mask | Msm6585Mask | Ym2413Mask | Vt369Mask | Vt32Mask | M50805Mask | Adpcm3BitMask | Wr550400Mask | Cf4DacMask | Tms5220Mask | AsderMask | DripGameMask | Um5100Mask | Tsp50C04Mask | PolyDpcmMask | Mxm1Mask;

        // The ones of the original FamiStudio, and everything.
        public const int OriginalMask = Vrc6Mask | Vrc7Mask | FdsMask | Mmc5Mask | N163Mask | S5BMask | EPSMMask;
        public const int AllMask      = OriginalMask | AppOnlyMask;

        // Use these to display to user
        public static LocalizedString[] LocalizedNames = new LocalizedString[Count];
        public static LocalizedString[] LocalizedChipNames = new LocalizedString[0];
        public static LocalizedString[] LocalizedKinds = new LocalizedString[Count]; // What it plays, for the list of expansions.
        public static LocalizedString[] LocalizedInfos = new LocalizedString[Count]; // A short description, for the same list.

        // Use these to save in files, etc.
        public static readonly string[] InternalNames =
        {
            "",
            "VRC6",
            "VRC7",
            "FDS",
            "MMC5",
            "N163",
            "S5B",
            "EPSM",
            "VT02",
            "UPD7756",
            "MSM6585",
            "YM2413",
            "VT369",
            "VT32",
            "M50805",
            "ADPCM3",
            "WR550400",
            "CF4DAC",
            "TMS5220",
            "ASDER",
            "DRIPGAME",
            "UM5100",
            "TSP50C04",
            "POLYDPCM",
            "MXM1"
        };

        // Same, but the chips that don't have a real name use something that can be understood. For the UI.
        public static string GetShortName(int idx)
        {
            switch (idx)
            {
                case Adpcm3Bit: return "3-bit ADPCM";
                case Cf4Dac:    return "4-bit DAC";
                case Asder:     return "PC-95";
                case PolyDpcm:  return "Poly DPCM";
                case Mxm1:      return "MXM-1";
                default:        return InternalNames[idx];
            }
        }

        // TODO: This is really UI specific, move somewhere else...
        public static readonly string[] Icons =
        {
            "Instrument",
            "InstrumentVRC6",
            "InstrumentVRC7",
            "InstrumentFds",
            "Instrument",
            "InstrumentNamco",
            "InstrumentSunsoft",
            "InstrumentEPSM",
            "InstrumentVT02",
            "InstrumentUPD7756",
            "InstrumentMSM6585",
            "InstrumentYM2413",
            "InstrumentVT369",
            "InstrumentVT32",
            "InstrumentM50805",
            "InstrumentADPCM3",
            "InstrumentWR550400",
            "InstrumentCF4DAC",
            "InstrumentTMS5220",
            "InstrumentASDER",
            "InstrumentDRIPGAME",
            "InstrumentUM5100",
            "InstrumentTSP50C04",
            "InstrumentPOLYDPCM",
            "InstrumentMXM1"
        };

        public static LocalizedString NoneName;
        public static LocalizedString NoneInstrumentName;

        static ExpansionType()
        {
            Localization.LocalizeStatic(typeof(ExpansionType));
            LocalizedChipNames = (LocalizedString[])LocalizedNames.Clone();
            LocalizedChipNames[0] = NoneName;
        }

        public static bool NeedsExpansionInstrument(int value)
        {
            return value == Fds || value == N163 || value == Vrc6 || value == Vrc7 || value == S5B || value == EPSM || value == Ym2413 || value == PolyDpcm;
        }

        // Makes sure all the bits set in "sub" are also set in "reference".
        public static bool IsMaskIncludedInTheOther(int referenceMask, int subMask)
        {
            for (int i = ExpansionType.Start; i <= ExpansionType.End; i++)
            {
                var mask = GetMaskFromValue(i);
                if ((mask & subMask) != 0 && (mask & referenceMask) == 0)
                    return false;
            }

            return true;
        }

        public static int GetValueFromMask(int mask)
        {
            Debug.Assert(Utils.NumberOfSetBits(mask) <= 1);

            for (int i = Start; i <= End; i++)
            {
                if ((mask & GetMaskFromValue(i)) != 0)
                    return i;
            }

            return None;
        }

        public static int GetMaskFromValue(int exp)
        {
            return exp == None ? NoneMask : 1 << (exp - 1);
        }

        public enum LocalizationMode
        {
            Default,
            Instrument,
            ChipName
        };

        public static string GetLocalizedName(int idx, LocalizationMode mode = LocalizationMode.Default)
        {
            if (idx == 0 && mode == LocalizationMode.Instrument)
                return NoneInstrumentName;
            else if (idx == 0 && mode == LocalizationMode.ChipName)
                return NoneName;
            else
                return LocalizedNames[idx];
        }

        // The names of the expansions of a mask, in the order of the lists.
        public static string GetLocalizedNames(int mask)
        {
            return string.Join(", ", DisplayOrder.Where(e => e != None && (GetMaskFromValue(e) & mask) != 0).Select(e => LocalizedNames[e].Value));
        }

        public static int GetValueForInternalName(string str)
        {
            return Array.IndexOf(InternalNames, str);
        }

        public static int GetValueForLocalizedName(string str)
        {
            return Array.FindIndex(LocalizedNames, n => n.Value == str);
        }

        public static string GetStringForMask(int mask, bool internalNames = false)
        {
            var names = new List<string>();

            foreach (var i in DisplayOrder)
            {
                var bit = GetMaskFromValue(i);
                if ((bit & mask) != 0)
                    names.Add(internalNames ? InternalNames[i] : LocalizedNames[i].Value);
            }

            return string.Join(", ", names);
        }
    }

    public static class MachineType
    {
        public const int NTSC = 0;
        public const int PAL = 1;
        public const int Dual = 2;
        public const int Count = 3;
        public const int CountNoDual = 2;

        public static LocalizedString[] LocalizedNames = new LocalizedString[Count];

        static MachineType()
        {
            Localization.LocalizeStatic(typeof(MachineType));
        }

        public static int GetValueForName(string str)
        {
            return Array.FindIndex(LocalizedNames, n => n.Value == str);
        }
    }

    // The CPU of the famiclones isn't an exact copy of the 2A03. This only changes what is heard in the app and in the
    // WAV / MP3 / video exports : a real famiclone does the same by itself with any NSF or ROM.
    // Sources : https://www.nesdev.org/wiki/CPU_variants and
    // https://github.com/emu-russia/breaks/blob/master/Docs/Famiclones/ChipFeatures.md
    // The ones of the UM6561 are in Um6561Apu.cs.
    public static class ConsoleSoundType
    {
        public const int Original = 0;
        public const int Ua6527P  = 1; // Dendy, Pegasus, Micro Genius... The 25% and 50% duties are swapped.
        public const int Um6561   = 2; // NES on a chip. Mixes its channels in another way, see Um6561Apu.cs.
        public const int Count    = 3;

        // Use these to display to user
        public static LocalizedString[] LocalizedNames = new LocalizedString[Count];

        // Use these to save in files, etc.
        public static readonly string[] InternalNames =
        {
            "2A03",
            "UA6527P",
            "UM6561"
        };

        static ConsoleSoundType()
        {
            Localization.LocalizeStatic(typeof(ConsoleSoundType));
        }

        public static int GetValueForInternalName(string str)
        {
            return Math.Max(0, Array.IndexOf(InternalNames, str));
        }
    }

    public static class TempoType
    {
        public const int FamiStudio  = 0;
        public const int FamiTracker = 1;

        public static readonly string[] Names =
        {
            "FamiStudio",
            "FamiTracker"
        };

        public static int GetValueForName(string str)
        {
            return Array.IndexOf(Names, str);
        }
    }

    public struct ExpansionMixer
    {
        public ExpansionMixer(float v, float t, int rf, int b = 0)
        {
            VolumeDb = v;
            TrebleDb = t;
            TrebleRolloffHz = rf;
            BassCutoffHz = b;
        }

        public bool Override;
        public float VolumeDb;
        public float TrebleDb;
        public int TrebleRolloffHz;
        public int BassCutoffHz;

        public void Serialize(ProjectBuffer buffer)
        {
            // Override flag will be serialized as a bit mask before.
            buffer.Serialize(ref VolumeDb);
            buffer.Serialize(ref TrebleDb);
            buffer.Serialize(ref TrebleRolloffHz);

            // At version 18 (FamiStudio 4.4.0) we added a separate bass filter for FDS.
            if (buffer.Version >= 18)
                buffer.Serialize(ref BassCutoffHz);
        }

        // FamicloneStudio : how much to add to the default volumes to have the levels of real cartridges, in dB. From the "Audio
        // levels survey" of NESdev (rainwarrior and James-F, 2018), against the same tests in this app. The volume of the N163 goes
        // from 11 to 20 dB over the 2A03, it depends on the cartridge, and the default (16.6 dB) is already in the middle.
        public static readonly Dictionary<int, float> RealCartridgeVolumesDb = new Dictionary<int, float>
        {
            { ExpansionType.Vrc6, -1.6f },
            { ExpansionType.Vrc7,  0.2f },
            { ExpansionType.Fds,   4.9f },
            { ExpansionType.Mmc5,  0.6f },
            { ExpansionType.N163,  0.0f },
            { ExpansionType.S5B,   2.7f }
        };

        public static readonly ExpansionMixer[] DefaultExpansionMixerSettings = new ExpansionMixer[ExpansionType.Count]
        {
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // None
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // Vrc6
            new ExpansionMixer(0.0f, -15.0f, 14000),    // Vrc7
            new ExpansionMixer(0.0f,   0.0f,  2000, 5), // Fds (special bass filter)
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // Mmc5
            new ExpansionMixer(0.0f, -15.0f, 14000),    // N163
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // S5B
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // EPSM
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // VT02 (same as 2A03)
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // uPD7756C
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // MSM6585
            new ExpansionMixer(-6.0f, -15.0f, 14000),   // YM2413 (same as VRC7, but its drums are twice as loud as an FM channel and would clip)
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // VT369
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // VT32
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // M50805
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // 3-bit ADPCM
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // WR550400 / WR550402
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // 4-bit DAC (City Fighter IV)
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // TMS5220
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // Asder PC-95
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // DRIPGAME
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // UM5100
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // TSP50C04
            new ExpansionMixer(0.0f,  -5.0f, 14000),    // DPCM polyphony (not used, it is the DPCM channel of the 2A03)
            new ExpansionMixer(0.0f,  -5.0f, 14000)     // MXM-1
        };
    }
}
