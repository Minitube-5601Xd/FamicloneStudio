using System;
using System.Collections.Generic;

namespace FamiStudio
{
    class ProjectPropertiesDialog
    {
        enum ProjectSection
        {
            Info,
            Expansion,
            Mixer,
            SoundEngine,
            Max
        };

        #region Localization

        // Title
        LocalizedString DialogTitle;

        // Sections
        LocalizedString[] SectionNames = new LocalizedString[(int)ProjectSection.Max];

        // Information labels
        LocalizedString TitleLabel;
        LocalizedString AuthorLabel;
        LocalizedString CopyrightLabel;
        LocalizedString TempoModeLabel;
        LocalizedString MachineLabel;
        LocalizedString TuningLabel;
        LocalizedString ConsoleSoundLabel;

        // Information tooltips
        LocalizedString TempoModeTooltip;
        LocalizedString AuthoringMachineTooltip;
        LocalizedString TuningTooltip;
        LocalizedString DpcmPolyphonyLabel;
        LocalizedString DpcmPolyphonyOffOption;
        LocalizedString DpcmPolyphonyVoiceOption;
        LocalizedString DpcmPolyphonyVoicesOption;
        LocalizedString DpcmPolyphonyTooltip;
        LocalizedString ConsoleSoundTooltip;

        // Expansion labels
        LocalizedString N163ChannelsLabel;
        LocalizedString ExpansionLabel;
        LocalizedString Vt02PcmModeLabel;
        LocalizedString Vt02PcmCpuOption;
        LocalizedString Vt02PcmDmaOption;
        LocalizedString Vt32FormatLabel;
        LocalizedString Vt32AdpcmOption;
        LocalizedString Vt32PcmOption;
        LocalizedString Vt32RateLabel;
        LocalizedString Vt369RateLabel;
        LocalizedString Vt369MixLabel;
        LocalizedString Vt369Mix16Option;
        LocalizedString Vt369Mix8Option;
        LocalizedString Vt369Mix8X2Option;
        LocalizedString Vt369Mix16X2Option;
        LocalizedString Adpcm3BitRateLabel;
        LocalizedString Upd7756LevelLabel;
        LocalizedString Upd7756BalancedOption;
        LocalizedString Upd7756CartridgeOption;
        LocalizedString Msm6585OutputLabel;
        LocalizedString Msm6585DirectOption;
        LocalizedString Msm6585FilterOption;
        LocalizedString Wr550400RateLabel;
        LocalizedString Cf4DacRateLabel;
        LocalizedString Cf4DacSoundLabel;
        LocalizedString Cf4DacFilterOption;
        LocalizedString Cf4DacDirectOption;
        LocalizedString DripGameRateLabel;
        LocalizedString DripGameFrameOption;
        LocalizedString DripGameAnyOption;
        LocalizedString Mxm1EchoLabel;
        LocalizedString Mxm1EchoOffOption;
        LocalizedString Mxm1EchoSoftOption;
        LocalizedString Mxm1EchoMediumOption;
        LocalizedString Mxm1EchoStrongOption;
        LocalizedString Mxm1EchoTimeLabel;
        LocalizedString Mxm1EchoDemoOption;
        LocalizedString M50805SoundLabel;
        LocalizedString M50805CircuitOption;
        LocalizedString M50805ChipOption;
        LocalizedString AsderSoundLabel;
        LocalizedString AsderChipOption;
        LocalizedString AsderBoardOption;
        LocalizedString UsedByGamesOption;
        LocalizedString UsedByTheGameOption;

        // Expansion tooltips
        LocalizedString ExpansionAudioTooltip;
        LocalizedString ExpansionNumChannelsTooltip;
        LocalizedString Vt02PcmModeTooltip;
        LocalizedString Vt32FormatTooltip;
        LocalizedString Vt32RateTooltip;
        LocalizedString Vt369RateTooltip;
        LocalizedString Vt369MixTooltip;
        LocalizedString Adpcm3BitRateTooltip;
        LocalizedString Upd7756LevelTooltip;
        LocalizedString Msm6585OutputTooltip;
        LocalizedString Wr550400RateTooltip;
        LocalizedString Cf4DacRateTooltip;
        LocalizedString Cf4DacSoundTooltip;
        LocalizedString DripGameRateTooltip;
        LocalizedString Mxm1EchoTooltip;
        LocalizedString Mxm1EchoTimeTooltip;
        LocalizedString AsderSoundTooltip;
        LocalizedString M50805SoundTooltip;

        // Expansion warnings
        LocalizedString MultipleExpansionsROMWarning;
        LocalizedString Vt02ExportWarning;
        LocalizedString SelectExpansionInfo;
        LocalizedString SampleChipInfo;
        LocalizedString AppOnlyInfo;
        LocalizedString DpcmPolyphonyWarning;
        LocalizedString DpcmPolyphonyMixedWarning;

        // Sound engine labels
        LocalizedString SoundEngineSettingsLabel;
        LocalizedString DPCMBankSwitchingLabel;
        LocalizedString DPCMExtendedRangeLabel;
        LocalizedString ExtendedInstrumentLabel;

        // Sound engine tooltips
        LocalizedString DPCMBankSwitchingTooltip;
        LocalizedString DPCMExtendedRangeTooltip;
        LocalizedString ExtendedInstrumentTooltip;

        #endregion

        private PropertyPage[] pages = new PropertyPage[(int)ProjectSection.Max];
        private MultiPropertyDialog dialog;
        private Project project;
        private MixerProperties mixerProperties;

        // Options of the chips, they are only visible when their chip is selected (FamiStudio: Dream Update).
        private readonly List<(int Property, int Expansion)> chipOptions = new List<(int, int)>();
        private int chipInfoLabel;
        private int dpcmPolyphonyOption;
        private int n163ChannelsOption;
        private int vt02PcmModeOption;
        private int vt32FormatOption;
        private int vt32RateOption;
        private int vt369RateOption;
        private int vt369MixOption;
        private int upd7756LevelOption;
        private int msm6585OutputOption;
        private int wr550400RateOption;
        private int adpcm3BitRateOption;
        private int cf4DacRateOption;
        private int cf4DacSoundOption;
        private int dripGameRateOption;
        private int mxm1EchoOption;
        private int mxm1EchoTimeOption;
        private int asderSoundOption;
        private int m50805SoundOption;

        public PropertyPage InfoPage        => dialog.GetPropertyPage((int)ProjectSection.Info);
        public PropertyPage ExpansionPage   => dialog.GetPropertyPage((int)ProjectSection.Expansion);
        public PropertyPage SoundEnginePage => dialog.GetPropertyPage((int)ProjectSection.SoundEngine);

        public string Title     => InfoPage.GetPropertyValue<string>(0);
        public string Author    => InfoPage.GetPropertyValue<string>(1);
        public string Copyright => InfoPage.GetPropertyValue<string>(2);
        public int    TempoMode => InfoPage.GetSelectedIndex(3);
        public int    Machine   => InfoPage.GetSelectedIndex(4);
        public int    Tuning    => InfoPage.GetPropertyValue<int>(5);
        public int    ConsoleSound => InfoPage.GetSelectedIndex(6);
        public int    PolyDpcmVoices => InfoPage.GetSelectedIndex(dpcmPolyphonyOption); // 0 is off.

        public MixerProperties MixerProperties => mixerProperties;

        public int ExpansionMask   => GetSelectedExpansionMask();
        public int NumN163Channels => ExpansionPage.GetPropertyValue<int>(n163ChannelsOption);
        public bool Vt02PcmDma    => ExpansionPage.GetSelectedIndex(vt02PcmModeOption) == 1;
        public bool Vt32Pcm       => ExpansionPage.GetSelectedIndex(vt32FormatOption) == 1;
        public int  Vt32Rate      => ExpansionPage.GetSelectedIndex(vt32RateOption);
        public int  Vt369Rate     => ExpansionPage.GetSelectedIndex(vt369RateOption);
        public int  Vt369Mix      => ExpansionPage.GetSelectedIndex(vt369MixOption);
        public bool Upd7756CartridgeLevel => ExpansionPage.GetSelectedIndex(upd7756LevelOption) == 1;
        public bool Msm6585Filter => ExpansionPage.GetSelectedIndex(msm6585OutputOption) == 1;
        public int  Wr550400Rate  => ExpansionPage.GetSelectedIndex(wr550400RateOption);
        public int  Adpcm3BitRate => ExpansionPage.GetSelectedIndex(adpcm3BitRateOption);
        public int  Cf4DacRate    => ExpansionPage.GetSelectedIndex(cf4DacRateOption);
        public bool Cf4DacFilter  => ExpansionPage.GetSelectedIndex(cf4DacSoundOption) == 0;
        public bool AsderBoard    => ExpansionPage.GetSelectedIndex(asderSoundOption) == 1;
        public int  Mxm1Echo      => ExpansionPage.GetSelectedIndex(mxm1EchoOption);
        public int  Mxm1EchoTime  => ExpansionPage.GetSelectedIndex(mxm1EchoTimeOption);
        public int  DripGameRate  => ExpansionPage.GetSelectedIndex(dripGameRateOption);
        public bool M50805Circuit => ExpansionPage.GetSelectedIndex(m50805SoundOption) == 0;

        public bool DPCMBankswitching => SoundEnginePage.GetPropertyValue<bool>(1);
        public bool DPCMExtendedRange => SoundEnginePage.GetPropertyValue<bool>(2);
        public bool InstrumentExtendedRange => SoundEnginePage.GetPropertyValue<bool>(3);

        public unsafe ProjectPropertiesDialog(FamiStudioWindow win, Project proj)
        {
            Localization.Localize(this);

            project = proj;

            dialog = new MultiPropertyDialog(win, DialogTitle, 640, true);

            for (int i = 0; i < (int)ProjectSection.Max; i++)
            {
                var section = (ProjectSection)i;
                var scroll = i == (int)ProjectSection.Mixer ? 300 : 0;
                var page = dialog.AddPropertyPage(SectionNames[i], "ProjectProperties" + section.ToString(), scroll);
                CreatePropertyPage(page, section);
            }

            dialog.SetPageVisible((int)ProjectSection.SoundEngine, Platform.IsDesktop);
        }

        private PropertyPage CreatePropertyPage(PropertyPage page, ProjectSection section)
        {
            switch (section)
            {
                case ProjectSection.Info:
                {
                    page.AddTextBox(TitleLabel.Colon, project.Name, 31); // 0
                    page.AddTextBox(AuthorLabel.Colon, project.Author, 31); // 1
                    page.AddTextBox(CopyrightLabel.Colon, project.Copyright, 31); // 2
                    page.AddDropDownList(TempoModeLabel.Colon, TempoType.Names, TempoType.Names[project.TempoMode], TempoModeTooltip); // 3
                    page.AddDropDownList(MachineLabel.Colon, Localization.ToStringArray(MachineType.LocalizedNames, MachineType.CountNoDual), MachineType.LocalizedNames[project.PalMode ? MachineType.PAL : MachineType.NTSC], AuthoringMachineTooltip); // 4
                    page.AddNumericUpDown(TuningLabel, project.Tuning, 300, 580, 1, TuningTooltip); // 5
                    page.AddDropDownList(ConsoleSoundLabel.Colon, Localization.ToStringArray(ConsoleSoundType.LocalizedNames), ConsoleSoundType.LocalizedNames[project.ConsoleSound], ConsoleSoundTooltip); // 6

                    // Not a chip, so it isn't in the list of expansions.
                    var polyOptions = new string[PolyDpcmMixer.MaxVoices + 1];
                    polyOptions[0] = DpcmPolyphonyOffOption;
                    polyOptions[1] = DpcmPolyphonyVoiceOption;
                    for (int i = 2; i < polyOptions.Length; i++)
                        polyOptions[i] = DpcmPolyphonyVoicesOption.Format(i);
                    dpcmPolyphonyOption = page.AddDropDownList(DpcmPolyphonyLabel.Colon, polyOptions, polyOptions[project.UsesPolyDpcmExpansion ? project.PolyDpcmVoices : 0], DpcmPolyphonyTooltip); // 7
                    page.ShowWarnings = true;
                    UpdateDpcmPolyphonyWarning(page, project.ExpansionAudioMask);
                    page.SetPropertyEnabled(4, project.UsesFamiStudioTempo);
                    page.PropertyChanged += Info_PropertyChanged;
                    break;
                }
                case ProjectSection.Expansion:
                {
                    var numExpansions = ExpansionType.ChipDisplayOrder.Length - 1; // Skip "None".
                    var expNames = new string[numExpansions];
                    var expBools = new bool[numExpansions];
                    var expKinds = new string[numExpansions];
                    for (int i = 0; i < numExpansions; i++)
                    {
                        var exp = ExpansionType.ChipDisplayOrder[i + 1];
                        expNames[i] = ExpansionType.GetLocalizedName(exp);
                        expBools[i] = project.UsesExpansionAudio(exp);
                        expKinds[i] = ExpansionType.LocalizedKinds[exp];
                    }

                    page.ShowWarnings = true;
                    page.AddCheckBoxList(ExpansionLabel.Colon, expNames, expBools, ExpansionAudioTooltip, notes: expKinds); // 0 (7 rows and a scroll bar, like the classic FamiStudio)
                    chipInfoLabel = page.AddLabel(null, GetExpansionInfo(Array.IndexOf(expBools, true)), true, null, 6);
                    AddChipOptions(page);
                    UpdateExpansionOptions(page, project.ExpansionAudioMask);
                    page.PropertyChanged += Expansion_PropertyChanged;
                    page.PropertyClicked += Expansion_PropertyClicked;
                    UpdateExpansionWarnings(page);
                    break;
                }
                case ProjectSection.Mixer:
                {
                    mixerProperties = new MixerProperties(page, project, project.ExpansionAudioMask);
                    break;
                }
                case ProjectSection.SoundEngine:
                {
                    page.AddLabel(null, SoundEngineSettingsLabel, true); // 0
                    page.AddLabelCheckBox(DPCMBankSwitchingLabel, project.SoundEngineUsesDpcmBankSwitching, 0, DPCMBankSwitchingTooltip); // 1
                    page.AddLabelCheckBox(DPCMExtendedRangeLabel, project.SoundEngineUsesDpcmBankSwitching || project.SoundEngineUsesExtendedDpcm, 0, DPCMExtendedRangeTooltip); // 2
                    page.AddLabelCheckBox(ExtendedInstrumentLabel, project.SoundEngineUsesExtendedInstruments, 0, ExtendedInstrumentTooltip); // 3
                    page.SetPropertyEnabled(2, !project.SoundEngineUsesDpcmBankSwitching);
                    page.PropertyChanged += SoundEngine_PropertyChanged;
                    break;
                }
            }

            page.Build();
            pages[(int)section] = page;

            // Show the first expansion in use, the list is longer than the 7 rows.
            if (section == ProjectSection.Expansion)
                page.ScrollListToRow(0, Math.Max(0, Array.IndexOf(page.GetPropertyValue<bool[]>(0), true)));

            return page;
        }

        private int GetSelectedExpansionMask()
        {
            var selectedExpansions = ExpansionPage.GetPropertyValue<bool[]>(0);
            var mask = PolyDpcmVoices > 0 ? ExpansionType.PolyDpcmMask : 0;

            for (int i = 0; i < selectedExpansions.Length; i++)
            {
                if (selectedExpansions[i])
                {
                    mask |= ExpansionType.GetMaskFromValue(ExpansionType.ChipDisplayOrder[i + 1]);
                }
            }

            return mask;
        }

        private void Info_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (propIdx == 3) // Tempo Mode
            {
                // Machine setting only makes sense in FamiStudio tempo.
                props.SetPropertyEnabled(4, (string)value == TempoType.Names[TempoType.FamiStudio]);
            }
            else if (propIdx == dpcmPolyphonyOption)
            {
                mixerProperties.SetExpansionMask(GetSelectedExpansionMask());
                UpdateExpansionWarnings(ExpansionPage);
            }
        }

        private void SoundEngine_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (propIdx == 1)
            {
                var bankswitching = (bool)value;
                props.SetPropertyEnabled(2, !bankswitching);
                if (bankswitching)
                    props.SetPropertyValue(2, true);
            }
        }

        private void Expansion_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (propIdx == 0) // Expansion
            {
                var app = dialog.ParentWindow.FamiStudio;
                var infoPage = InfoPage;
                var expansionMask = GetSelectedExpansionMask();

                props.SetLabelText(chipInfoLabel, GetExpansionInfo(rowIdx));
                UpdateExpansionOptions(props, expansionMask);
                props.UpdateLayout();

                infoPage.SetPropertyEnabled(4, infoPage.GetSelectedIndex(3) == TempoType.FamiStudio);
                infoPage.SetDropDownListIndex(4, app.Project.PalMode ? 1 : 0);

                mixerProperties.SetExpansionMask(expansionMask);
            }

            UpdateExpansionWarnings(props);
        }

        private void Expansion_PropertyClicked(PropertyPage props, ClickType click, int propIdx, int rowIdx, int colIdx)
        {
            if (propIdx == 0 && rowIdx >= 0)
            {
                props.SetLabelText(chipInfoLabel, GetExpansionInfo(rowIdx));
                props.UpdateLayout();
            }
        }

        // What the chip of a row of the list is, and how to use it.
        private string GetExpansionInfo(int rowIdx)
        {
            if (rowIdx < 0)
                return SelectExpansionInfo;

            var exp = ExpansionType.ChipDisplayOrder[rowIdx + 1];
            var info = $"{ExpansionType.GetLocalizedName(exp)}: {ExpansionType.LocalizedInfos[exp]}";

            if ((ExpansionType.GetMaskFromValue(exp) & ExpansionType.AppOnlyMask) != 0)
            {
                if (ChannelType.IsAdpcmChannel(Array.IndexOf(ChannelType.ExpansionTypes, exp)))
                    info += " " + SampleChipInfo;
                info += "\n" + AppOnlyInfo;
            }

            return info;
        }

        // Same order as in the list of expansions.
        private void AddChipOptions(PropertyPage page)
        {
            string[] CreateNames(int count, Func<int, string> name)
            {
                var names = new string[count];
                for (int i = 0; i < count; i++)
                    names[i] = name(i);
                return names;
            }

            int AddOption(int expansion, LocalizedString label, string[] values, int selected, LocalizedString tooltip)
            {
                var idx = page.AddDropDownList(label.Colon, values, values[selected], tooltip);
                chipOptions.Add((idx, expansion));
                return idx;
            }

            string UsedBy(bool used, LocalizedString text) => used ? ", " + text : "";

            var pal = project.PalMode;

            n163ChannelsOption = page.AddNumericUpDown(N163ChannelsLabel.Colon, project.ExpansionNumN163Channels, 1, 8, 1, ExpansionNumChannelsTooltip);
            chipOptions.Add((n163ChannelsOption, ExpansionType.N163));

            vt02PcmModeOption   = AddOption(ExpansionType.VT02,      Vt02PcmModeLabel,   new string[] { Vt02PcmCpuOption, Vt02PcmDmaOption }, project.Vt02PcmDma ? 1 : 0, Vt02PcmModeTooltip);
            vt32FormatOption    = AddOption(ExpansionType.Vt32,      Vt32FormatLabel,    new string[] { Vt32AdpcmOption, Vt32PcmOption }, project.Vt32Pcm ? 1 : 0, Vt32FormatTooltip);
            vt32RateOption      = AddOption(ExpansionType.Vt32,      Vt32RateLabel,      CreateNames(Vt32Apu.Periods.Length, i => $"{Vt32Apu.GetSampleRate(0, i, pal):0} / {Vt32Apu.GetSampleRate(1, i, pal):0} Hz{UsedBy(i == Vt32Apu.DefaultRate, UsedByGamesOption)}"), project.Vt32Rate, Vt32RateTooltip);
            vt369RateOption     = AddOption(ExpansionType.Vt369,     Vt369RateLabel,     CreateNames(Vt369Apu.TimerDividers.Length, i => $"{Vt369Apu.GetSampleRate(i, pal):0} Hz"), project.Vt369Rate, Vt369RateTooltip);
            vt369MixOption      = AddOption(ExpansionType.Vt369,     Vt369MixLabel,      new string[] { Vt369Mix16Option, Vt369Mix8Option, Vt369Mix8X2Option, Vt369Mix16X2Option }, project.Vt369Mix, Vt369MixTooltip); // Same order as Vt369Apu.
            upd7756LevelOption  = AddOption(ExpansionType.Upd7756,   Upd7756LevelLabel,  new string[] { Upd7756BalancedOption, Upd7756CartridgeOption }, project.Upd7756CartridgeLevel ? 1 : 0, Upd7756LevelTooltip);
            msm6585OutputOption = AddOption(ExpansionType.Msm6585,   Msm6585OutputLabel, new string[] { Msm6585DirectOption, Msm6585FilterOption }, project.Msm6585Filter ? 1 : 0, Msm6585OutputTooltip);
            wr550400RateOption  = AddOption(ExpansionType.Wr550400,  Wr550400RateLabel,  CreateNames(Wr550400Apu.ClocksHz.Length, i => $"{Wr550400Apu.GetSampleRate(i):0} Hz, WR55040{i * 2}"), project.Wr550400Rate, Wr550400RateTooltip);
            adpcm3BitRateOption = AddOption(ExpansionType.Adpcm3Bit, Adpcm3BitRateLabel, CreateNames(Adpcm3BitApu.Periods.Length, i => $"{Adpcm3BitApu.GetSampleRate(i):0} Hz{UsedBy(i < Adpcm3BitApu.NumRatesUsedByGames, UsedByGamesOption)}"), project.Adpcm3BitRate, Adpcm3BitRateTooltip);
            cf4DacRateOption    = AddOption(ExpansionType.Cf4Dac,    Cf4DacRateLabel,    CreateNames(Cf4DacApu.CyclesPerSample.Length, i => $"{Cf4DacApu.GetSampleRate(i, pal):0} Hz{UsedBy(i == Cf4DacApu.DefaultRate, UsedByTheGameOption)}"), project.Cf4DacRate, Cf4DacRateTooltip);
            cf4DacSoundOption   = AddOption(ExpansionType.Cf4Dac,    Cf4DacSoundLabel,   new string[] { Cf4DacFilterOption, Cf4DacDirectOption }, project.Cf4DacFilter ? 0 : 1, Cf4DacSoundTooltip);
            dripGameRateOption  = AddOption(ExpansionType.DripGame,  DripGameRateLabel,  new string[] { DripGameFrameOption.Format($"{DripGameApu.GetSampleRate(DripGameApu.GetShortestPeriod(pal), pal):0}"), DripGameAnyOption }, project.DripGameRate, DripGameRateTooltip); // Same order as DripGameApu.
            mxm1EchoOption      = AddOption(ExpansionType.Mxm1,      Mxm1EchoLabel,      new string[] { Mxm1EchoOffOption, Mxm1EchoSoftOption, Mxm1EchoMediumOption, Mxm1EchoStrongOption }, project.Mxm1Echo, Mxm1EchoTooltip); // Same order as Mxm1Apu.
            mxm1EchoTimeOption  = AddOption(ExpansionType.Mxm1,      Mxm1EchoTimeLabel,  CreateNames(Mxm1Apu.EchoTimes.Length, i => $"{Mxm1Apu.GetEchoMilliseconds(i):0} ms{UsedBy(i == Mxm1Apu.DefaultEchoTime, Mxm1EchoDemoOption)}"), project.Mxm1EchoTime, Mxm1EchoTimeTooltip);
            asderSoundOption    = AddOption(ExpansionType.Asder,     AsderSoundLabel,    new string[] { AsderChipOption, AsderBoardOption }, project.AsderBoard ? 1 : 0, AsderSoundTooltip);
            m50805SoundOption   = AddOption(ExpansionType.M50805,    M50805SoundLabel,   new string[] { M50805CircuitOption, M50805ChipOption }, project.M50805Circuit ? 0 : 1, M50805SoundTooltip);
        }

        // The options of a chip are only there when it is selected.
        private void UpdateExpansionOptions(PropertyPage props, int expansionMask)
        {
            foreach (var option in chipOptions)
                props.SetPropertyVisible(option.Property, (expansionMask & ExpansionType.GetMaskFromValue(option.Expansion)) != 0);
        }

        private void UpdateExpansionWarnings(PropertyPage props)
        {
            var expansionMask = GetSelectedExpansionMask();

            var chipMask = expansionMask & ~ExpansionType.PolyDpcmMask;

            UpdateDpcmPolyphonyWarning(InfoPage, expansionMask);

            if ((chipMask & ExpansionType.AppOnlyMask) != 0)
                props.SetPropertyWarning(0, CommentType.Warning, Vt02ExportWarning.Format(ExpansionType.GetLocalizedNames(chipMask & ExpansionType.AppOnlyMask)));
            else if (Utils.NumberOfSetBits(chipMask) > 1)
                props.SetPropertyWarning(0, CommentType.Warning, MultipleExpansionsROMWarning);
            else
                props.SetPropertyWarning(0, CommentType.Good, "");
        }

        private void UpdateDpcmPolyphonyWarning(PropertyPage props, int expansionMask)
        {
            if ((expansionMask & ExpansionType.PolyDpcmMask) == 0)
                props.SetPropertyWarning(dpcmPolyphonyOption, CommentType.Good, "");
            else
                props.SetPropertyWarning(dpcmPolyphonyOption, CommentType.Warning, expansionMask == ExpansionType.PolyDpcmMask ? DpcmPolyphonyWarning : DpcmPolyphonyMixedWarning);
        }

        public void EditProjectPropertiesAsync(Action<DialogResult> callback)
        {
            dialog.ShowDialogAsync((r) =>
            {
                callback(r);
            });
        }
    }
}
