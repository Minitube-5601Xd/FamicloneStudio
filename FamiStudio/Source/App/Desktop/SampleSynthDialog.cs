using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace FamiStudio
{
    // FamicloneStudio : makes instruments for the chips that play samples. From a synth, from a sample that is already in the project, or
    // from the drum kits. See SampleSynth.cs for the sounds and SampleSet.cs for the notes. The DPCM polyphony plays waves instead of samples,
    // its instruments are in PolyWaveSet.cs.
    class SampleSynthDialog : Dialog
    {
        public enum Kind { Synth, Octaves, DrumKit }

        private const int ColumnWidth = 286;
        private const int MaxOctaves  = 6;
        private const float PlayDelay = 0.35f;

        private static readonly SynthParam[] LeftParams  = { SynthParam.Wave, SynthParam.Wave2, SynthParam.Mix2, SynthParam.Interval2, SynthParam.Detune2, SynthParam.FmAmount, SynthParam.FmRatio, SynthParam.FmDecay, SynthParam.Noise, SynthParam.NoiseDecay, SynthParam.Vibrato };
        private static readonly SynthParam[] RightParams = { SynthParam.Cutoff, SynthParam.Resonance, SynthParam.FilterEnvelope, SynthParam.FilterDecay, SynthParam.LowCut, SynthParam.Drive, SynthParam.PitchDrop, SynthParam.PitchDecay, SynthParam.Attack, SynthParam.Decay, SynthParam.Sustain, SynthParam.Release, SynthParam.Length };

        private readonly FamiStudio app;
        private readonly Project project;
        private readonly Kind kind;
        private readonly string oldTag; // Of the samples that this replaces, null if it's a new one.
        private readonly Random random = new Random();

        // What the user chose.
        private SynthPatch patch = new SynthPatch();
        private int preset;
        private string autoName = "";
        private static SampleOnChips.Way? lastWay; // So that the next one starts with the same chip.
        private static bool playChanges = true;

        // Only for the notes of a sample.
        private short[] recording;
        private float   recordingRate;
        private readonly DPCMSample recordedSample;

        // The notes and how they sound.
        private SampleSet set;
        private PolyWaveSet waves; // One or the other.
        private SampleSet taskSet;
        private PolyWaveSet taskWaves;
        private SampleSetPlayer taskPlayer;
        private Task task;
        private int taskNote;
        private int pendingNote = -1;
        private int lastNote = -1;
        private float playTimer = -1.0f;
        private bool changed;
        private bool updating;

        private readonly PropertyPage leftPage;
        private readonly PropertyPage rightPage;
        private readonly PropertyPage notesPage;
        private readonly List<Container> containers = new List<Container>();
        private WaveDrawing drawing;
        private SampleView view;
        private SampleSetPiano piano;
        private Button buttonYes;
        private Button buttonNo;

        private int presetOption = -1;
        private int randomOption = -1;
        private readonly Dictionary<SynthParam, int> leftOptions  = new Dictionary<SynthParam, int>();
        private readonly Dictionary<SynthParam, int> rightOptions = new Dictionary<SynthParam, int>();
        private int rootOption = -1;
        private int fineOption = -1;
        private int sameLengthOption = -1;
        private int originalOption = -1;
        private int nameOption;
        private int targetOption;
        private int chipOption;
        private int firstOption;
        private int rangeOption;
        private int holdOption;
        private int shareOption;
        private int playOption;
        private int infoOption;
        private Instrument[] targets;
        private bool targetsHaveWaves;
        private Instrument oldInstrument; // The one that is being changed.
        private readonly SampleOnChips.Way[] ways;

        // The ones of the list. The samples of the DPCM channel are the same thing with or without the polyphony, see "SelectedWay".
        private static readonly SampleOnChips.Way DpcmWay     = SampleOnChips.Ways[0];
        private static readonly SampleOnChips.Way PolyDpcmWay = Array.Find(SampleOnChips.Ways, w => w.Expansion == ExpansionType.PolyDpcm);
        private static readonly SampleOnChips.Way WavesWay    = PolyWaveSet.Way;

        private readonly int margin     = DpiScaling.ScaleForWindow(8);
        private readonly int buttonSize = DpiScaling.ScaleForWindow(36);

        #region Localization

        LocalizedString SynthTitle;
        LocalizedString OctavesTitle;
        LocalizedString DrumKitTitle;
        LocalizedString PresetLabel;
        LocalizedString KitLabel;
        LocalizedString RandomLabel;
        LocalizedString RandomTooltip;
        LocalizedString NameLabel;
        LocalizedString TargetLabel;
        LocalizedString TargetTooltip;
        LocalizedString NewInstrumentLabel;
        LocalizedString ChipLabel;
        LocalizedString ChipTooltip;
        LocalizedString DpcmLabel;
        LocalizedString PcmLabel;
        LocalizedString PolyDpcmLabel;
        LocalizedString FirstNoteLabel;
        LocalizedString RangeLabel;
        LocalizedString OneNoteLabel;
        LocalizedString OneOctaveLabel;
        LocalizedString OctavesLabel;
        LocalizedString HoldLabel;
        LocalizedString HoldTooltip;
        LocalizedString ShareLabel;
        LocalizedString ShareTooltip;
        LocalizedString PlayChangesLabel;
        LocalizedString RootLabel;
        LocalizedString RootTooltip;
        LocalizedString FineLabel;
        LocalizedString SameLengthLabel;
        LocalizedString SameLengthTooltip;
        LocalizedString OriginalLabel;
        LocalizedString FoundNoteLabel;
        LocalizedString NoNoteLabel;
        LocalizedString InfoLabel;
        LocalizedString InfoCentsLabel;
        LocalizedString NoHoldLabel;
        LocalizedString NoVolumeLabel;
        LocalizedString NewChipLabel;
        LocalizedString WavesInfoLabel;
        LocalizedString NewPolyLabel;
        LocalizedString BigDpcmLabel;
        LocalizedString TooManyChannelsMessage;
        LocalizedString DrawingTooltip;
        LocalizedString PianoTooltip;
        LocalizedString OffLabel;
        LocalizedString StaysLabel;
        LocalizedString AcceptTooltip;
        LocalizedString CancelTooltip;
        LocalizedString[] ParamNames    = new LocalizedString[(int)SynthParam.Count];
        LocalizedString[] ParamTooltips = new LocalizedString[(int)SynthParam.Count];
        LocalizedString[] WaveNames     = new LocalizedString[(int)SynthWave.Count];
        LocalizedString[] PresetNames   = new LocalizedString[SampleSynth.Presets.Length];
        LocalizedString[] KitNames      = new LocalizedString[DrumKits.Count];

        #endregion

        // "sample" is where the notes come from (Octaves), or one of the samples to change (Synth and DrumKit). "instrument" is one with waves
        // to change.
        public SampleSynthDialog(FamiStudioWindow win, FamiStudio app, Kind kind, DPCMSample sample = null, Instrument instrument = null) : base(win)
        {
            Localization.Localize(this);

            this.app = app;
            this.kind = kind;
            project = app.Project;

            Title = kind == Kind.Synth ? SynthTitle : kind == Kind.DrumKit ? DrumKitTitle : OctavesTitle.Format(sample.Name);

            var tag = new Dictionary<string, string>();

            if (kind == Kind.Octaves)
            {
                recordedSample = sample;
                recording = SampleOnChips.GetOriginalPcm(project, sample, out recordingRate);
            }
            else if (sample != null)
            {
                oldTag = sample.SourceFilename;
                tag = ParseTag(oldTag);
            }

            else if (instrument != null)
            {
                oldInstrument = instrument;
                oldTag = instrument.SynthTag;
                tag = ParseTag(oldTag);
            }

            // Drums and recorded sounds can't be a few waves.
            ways = SampleOnChips.Ways.Where(w => w != PolyDpcmWay).ToArray();
            if (kind == Kind.Synth)
                ways = ways.Take(2).Append(WavesWay).Concat(ways.Skip(2)).ToArray();

            leftPage  = CreatePage(0);
            rightPage = kind == Kind.Synth ? CreatePage(1) : null;
            notesPage = CreatePage(kind == Kind.Synth ? 2 : 1);

            preset = Utils.Clamp(GetTagValue(tag, "pre", 0), 0, SampleSynth.Presets.Length - 1);

            if (kind == Kind.Synth)
            {
                patch = oldTag != null ? SynthPatch.Parse(oldTag) : SampleSynth.Presets[preset].Patch.Clone();
                AddSynthOptions();
            }
            else if (kind == Kind.Octaves)
            {
                AddSampleOptions();
            }
            else
            {
                presetOption = leftPage.AddDropDownList(KitLabel.Colon, Localization.ToStringArray(KitNames), KitNames[Utils.Clamp(GetTagValue(tag, "kit", 0), 0, DrumKits.Count - 1)]);
            }

            AddNoteOptions(tag);

            foreach (var page in new[] { leftPage, rightPage, notesPage })
            {
                if (page != null)
                {
                    page.PropertyChanged += Page_PropertyChanged;
                    page.PropertyClicked += Page_PropertyClicked;
                    page.Build();
                }
            }

            CreateControls();
            UpdateOptions();
            UpdateSet();
            FocusedControl = null;
        }

        private PropertyPage CreatePage(int column)
        {
            var columnWidth = DpiScaling.ScaleForWindow(ColumnWidth);
            var container = new Container();
            container.Move(margin + column * (columnWidth + margin * 2), margin + titleBarSizeY, columnWidth, 100);
            container.SetupClipRegion(false);
            containers.Add(container);
            AddControl(container);
            return new PropertyPage(container, columnWidth);
        }

        // ------------------------------------------------------------------------
        // Options.
        // ------------------------------------------------------------------------

        private void AddSynthOptions()
        {
            presetOption = leftPage.AddDropDownList(PresetLabel.Colon, Localization.ToStringArray(PresetNames), PresetNames[preset]);
            randomOption = leftPage.AddButton(null, RandomLabel, RandomTooltip);

            foreach (var p in LeftParams)
                leftOptions.Add(p, AddParam(leftPage, p));
            foreach (var p in RightParams)
                rightOptions.Add(p, AddParam(rightPage, p));
        }

        private int AddParam(PropertyPage page, SynthParam p)
        {
            if (p == SynthParam.Wave || p == SynthParam.Wave2)
                return page.AddDropDownList(ParamNames[(int)p].Colon, Localization.ToStringArray(WaveNames), WaveNames[patch[p]], ParamTooltips[(int)p]);

            var info = SynthPatch.GetInfo(p);
            return page.AddSlider(ParamNames[(int)p].Colon, patch[p], info.Min, info.Max, (v) => FormatParam(p, (int)Math.Round(v)), ParamTooltips[(int)p]);
        }

        private string FormatParam(SynthParam p, int value)
        {
            switch (p)
            {
                case SynthParam.Cutoff when value == 100:
                case SynthParam.LowCut when value == 0:
                    return OffLabel;
                case SynthParam.FmDecay when value == 0:
                case SynthParam.NoiseDecay when value == 0:
                    return StaysLabel;
                case SynthParam.FmDecay:
                case SynthParam.NoiseDecay:
                case SynthParam.FilterDecay:
                case SynthParam.PitchDecay:
                case SynthParam.Attack:
                case SynthParam.Decay:
                case SynthParam.Release:
                case SynthParam.Length:
                    var ms = SynthPatch.GetMilliseconds(value);
                    return ms < 1000 ? $"{ms} ms" : $"{ms / 1000.0:0.00} s";
                case SynthParam.Interval2:
                    return value == 0 ? "0" : $"{value:+0;-0}";
                case SynthParam.FmRatio:
                    return $"x{value}";
                case SynthParam.PitchDrop:
                case SynthParam.Detune2:
                case SynthParam.Vibrato:
                    return value.ToString();
                default:
                    return $"{value}%";
            }
        }

        private void AddSampleOptions()
        {
            var freq = RecordedSound.FindNote(recording, recordingRate);
            var note = freq > 0.0 ? GetNoteFromFrequency(freq) : Note.MusicalNoteC4;
            var root = Utils.Clamp((int)Math.Round(note), Note.MusicalNoteMin, Note.MusicalNoteMax);
            var fine = Utils.Clamp((int)Math.Round((note - root) * 100.0), -50, 50);

            leftPage.AddLabel(null, freq > 0.0 ? FoundNoteLabel.Format(Note.GetFriendlyName(root), $"{fine:+0;-0;0}") : NoNoteLabel, true);
            rootOption = leftPage.AddSlider(RootLabel.Colon, root, Note.MusicalNoteMin, Note.MusicalNoteMax, (v) => Note.GetFriendlyName((int)Math.Round(v)), RootTooltip);
            fineOption = leftPage.AddSlider(FineLabel.Colon, fine, -50, 50, (v) => $"{(int)Math.Round(v):+0;-0;0}");
            sameLengthOption = leftPage.AddLabelCheckBox(SameLengthLabel, false, 0, SameLengthTooltip);
            originalOption = leftPage.AddButton(null, OriginalLabel);
        }

        private double GetNoteFromFrequency(double freq) => Note.MusicalNoteMin + 12.0 * Math.Log2(freq / SampleSet.GetNoteFrequency(Note.MusicalNoteMin, project.Tuning));

        private void AddNoteOptions(Dictionary<string, string> tag)
        {
            var chip = GetTagValue(tag, "chip", -1);
            var way  = oldInstrument != null ? WavesWay : oldTag == null || chip < 0 || chip >= SampleOnChips.Ways.Length ? lastWay ?? default : SampleOnChips.Ways[chip];

            if (way == PolyDpcmWay)
                way = DpcmWay;

            // The first chip of the project that plays samples.
            if (Array.IndexOf(ways, way) < 0 || (oldTag == null && (lastWay == null || !IsWayEnabled(way))))
                way = ways[Math.Max(0, Array.FindIndex(ways, w => w.Expansion != ExpansionType.None && IsWayEnabled(w)))];

            var p     = SampleSynth.Presets[preset];
            var root  = kind == Kind.Octaves ? (int)Math.Round(leftPage.GetPropertyValue<double>(rootOption)) : 0;
            var first = kind == Kind.Synth ? p.FirstNote : kind == Kind.DrumKit ? Note.MusicalNoteMin + 24 : Math.Max(Note.MusicalNoteMin, (root - 1) / 12 * 12 - 11);
            var count = kind == Kind.Synth ? p.NumNotes : 24;

            first = GetTagValue(tag, "key", first);
            count = GetTagValue(tag, "num", count);
            autoName = kind == Kind.Synth ? PresetNames[preset] : kind == Kind.DrumKit ? KitNames[0] : recordedSample.Name;

            if (kind == Kind.Synth && way == WavesWay && oldTag == null)
                first = MoveFirstNote(first, 12);

            targetsHaveWaves = way == WavesWay;
            targets = GetTargets();
            if (oldTag != null && oldInstrument == null)
                oldInstrument = FindInstrument(oldTag);

            nameOption   = notesPage.AddTextBox(NameLabel.Colon, way == WavesWay && oldInstrument != null ? oldInstrument.Name : tag.TryGetValue("name", out var name) ? Uri.UnescapeDataString(name) : autoName, 40);
            targetOption = notesPage.AddDropDownList(TargetLabel.Colon, GetTargetNames(), oldInstrument != null ? oldInstrument.Name : NewInstrumentLabel, TargetTooltip);
            chipOption   = notesPage.AddDropDownList(ChipLabel.Colon, ways.Select(GetWayName).ToArray(), GetWayName(way), ChipTooltip);
            firstOption  = notesPage.AddSlider(FirstNoteLabel.Colon, first, Note.MusicalNoteMin, Note.MusicalNoteMin + 71, (v) => Note.GetFriendlyName((int)Math.Round(v)));
            rangeOption  = notesPage.AddSlider(RangeLabel.Colon, count / 12, 0, MaxOctaves, (v) => GetRangeText((int)Math.Round(v)));
            holdOption   = notesPage.AddLabelCheckBox(HoldLabel, GetTagValue(tag, "hold", kind == Kind.Synth && p.Held ? 1 : 0) != 0, 0, HoldTooltip);
            shareOption  = notesPage.AddLabelCheckBox(ShareLabel, GetTagValue(tag, "share", Is1Bit(way) ? 1 : 0) != 0, 0, ShareTooltip);
            playOption   = notesPage.AddLabelCheckBox(PlayChangesLabel, playChanges);
            infoOption   = notesPage.AddLabel(null, " ", true, null, 6);

            notesPage.SetPropertyVisible(rangeOption, kind != Kind.DrumKit);
            notesPage.SetPropertyVisible(holdOption,  kind != Kind.DrumKit);
            notesPage.SetPropertyVisible(shareOption, kind != Kind.DrumKit);
        }

        // An instrument has samples or waves, not both.
        private Instrument[] GetTargets() => project.Instruments.Where(i => i.Expansion == (targetsHaveWaves ? ExpansionType.PolyDpcm : ExpansionType.None)).ToArray();

        private string[] GetTargetNames() => new[] { NewInstrumentLabel.ToString() }.Concat(targets.Select(i => i.Name)).ToArray();

        // The voices of the polyphony play one octave below, like the triangle.
        private static int MoveFirstNote(int note, int distance) => Utils.Clamp(note + distance, Note.MusicalNoteMin, Note.MusicalNoteMin + 71);

        private static bool Is1Bit(SampleOnChips.Way way) => (way.Expansion == ExpansionType.None && !way.Pcm) || way.Expansion == ExpansionType.PolyDpcm;

        private bool IsWayEnabled(SampleOnChips.Way way) => way.Expansion == ExpansionType.None || project.UsesExpansionAudio(way.Expansion);

        private string GetWayName(SampleOnChips.Way way) => way == WavesWay ? PolyDpcmLabel : way.Expansion != ExpansionType.None ? ExpansionType.GetLocalizedName(way.Expansion) : way.Pcm ? PcmLabel : DpcmLabel;

        private string GetRangeText(int octaves) => octaves == 0 ? OneNoteLabel : octaves == 1 ? OneOctaveLabel : OctavesLabel.Format(octaves);

        private Instrument FindInstrument(string tag) => project.Instruments.Find(i => i.HasAnyMappedSamples && i.SamplesMapping.Values.Any(m => m.Sample != null && m.Sample.SourceFilename == tag));

        // ------------------------------------------------------------------------
        // Controls.
        // ------------------------------------------------------------------------

        private void CreateControls()
        {
            var top    = containers.Zip(new[] { leftPage, rightPage, notesPage }.Where(p => p != null), (c, p) => c.Top + p.LayoutHeight).Max();
            var strip  = DpiScaling.ScaleForWindow(kind == Kind.Synth ? 122 : 108);
            var viewHeight = DpiScaling.ScaleForWindow(kind == Kind.Synth ? 50 : 42);
            var totalWidth = containers[containers.Count - 1].Right + margin;
            var x      = margin;

            foreach (var c in containers)
                c.Resize(c.Width, top - c.Top);

            if (kind == Kind.Synth)
            {
                drawing = new WaveDrawing();
                drawing.Move(margin, top, containers[0].Width, strip);
                drawing.ToolTip = DrawingTooltip;
                drawing.Drawn += Drawing_Drawn;
                AddControl(drawing);
                x = containers[1].Left;
            }

            view = new SampleView();
            view.Move(x, top, totalWidth - margin - x, viewHeight);
            AddControl(view);

            piano = new SampleSetPiano();
            piano.Move(x, top + viewHeight + margin, totalWidth - margin - x, strip - viewHeight - margin);
            piano.ToolTip = PianoTooltip;
            piano.NotePressed += (n) => { pendingNote = n; };
            AddControl(piano);

            buttonYes = new Button("Yes", null);
            buttonYes.Resize(buttonSize, buttonSize);
            buttonYes.ToolTip = AcceptTooltip;
            buttonYes.Click += (s) => Accept();
            AddControl(buttonYes);

            buttonNo = new Button("No", null);
            buttonNo.Resize(buttonSize, buttonSize);
            buttonNo.ToolTip = CancelTooltip;
            buttonNo.Click += (s) => Close(DialogResult.Cancel);
            AddControl(buttonNo);

            var buttonY = top + strip + margin;
            buttonYes.Move(totalWidth - buttonSize * 2 - margin * 2, buttonY);
            buttonNo.Move(totalWidth - buttonSize - margin, buttonY);

            Resize(totalWidth, buttonY + buttonSize + margin);
            UpdateDrawing();
        }

        protected override void OnShowDialog()
        {
            CenterToWindow();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.Handled)
                return;

            if (e.Key == Keys.Enter || e.Key == Keys.KeypadEnter)
                Accept();
            else if (e.Key == Keys.Escape)
                Close(DialogResult.Cancel);
            else if (e.Key == Keys.Space && !(FocusedControl is TextBox))
                pendingNote = lastNote;
        }

        // ------------------------------------------------------------------------
        // What happens when something changes.
        // ------------------------------------------------------------------------

        private void Page_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (updating)
                return;

            var isSynthPage = kind == Kind.Synth && props != notesPage;

            if (props == leftPage && propIdx == presetOption)
            {
                if (kind == Kind.Synth)
                    LoadPreset(leftPage.GetSelectedIndex(presetOption));
                else
                    SetAutoName(KitNames[leftPage.GetSelectedIndex(presetOption)]);
            }
            else if (isSynthPage)
            {
                ReadPatch();
            }
            else if (props == notesPage && propIdx == playOption)
            {
                playChanges = notesPage.GetPropertyValue<bool>(playOption);
                return;
            }
            else if (props == notesPage && (propIdx == nameOption || propIdx == targetOption))
            {
                return;
            }
            else if (props == notesPage && propIdx == chipOption)
            {
                // 1 bit is small already, but 24 of them aren't. The others have room.
                updating = true;
                notesPage.SetPropertyValue(shareOption, Is1Bit(SelectedWay));

                if (targetsHaveWaves != IsWaves)
                {
                    targetsHaveWaves = IsWaves;
                    targets = GetTargets();
                    notesPage.UpdateDropDownListItems(targetOption, GetTargetNames());
                    notesPage.SetDropDownListIndex(targetOption, Array.IndexOf(targets, oldInstrument) + 1);

                    // So that it still sounds the same.
                    notesPage.SetPropertyValue(firstOption, (double)MoveFirstNote((int)Math.Round(notesPage.GetPropertyValue<double>(firstOption)), IsWaves ? 12 : -12));
                    lastNote = -1;
                }

                updating = false;
            }

            SetChanged();
        }

        private void SetChanged()
        {
            changed = true;
            if (playChanges)
                playTimer = PlayDelay;
            UpdateOptions();
        }

        private void Page_PropertyClicked(PropertyPage props, ClickType click, int propIdx, int rowIdx, int colIdx)
        {
            if (click != ClickType.Button)
                return;

            if (props == leftPage && propIdx == randomOption)
            {
                patch = SampleSynth.GetRandom(random, out var from);
                ShowPatch();
                ShowPresetNotes(from);
                SetChanged();
                playTimer = 0.01f;
            }
            else if (props == leftPage && propIdx == originalOption)
            {
                app.PlayRawPcmSample(recording, (int)recordingRate);
            }
        }

        private void ReadPatch()
        {
            foreach (var (options, page) in new[] { (leftOptions, leftPage), (rightOptions, rightPage) })
            {
                foreach (var (p, idx) in options)
                    patch[p] = p == SynthParam.Wave || p == SynthParam.Wave2 ? page.GetSelectedIndex(idx) : (int)Math.Round(page.GetPropertyValue<double>(idx));
            }

            UpdateDrawing();
        }

        private void ShowPatch()
        {
            updating = true;

            foreach (var (options, page) in new[] { (leftOptions, leftPage), (rightOptions, rightPage) })
            {
                foreach (var (p, idx) in options)
                {
                    if (p == SynthParam.Wave || p == SynthParam.Wave2)
                        page.SetDropDownListIndex(idx, patch[p]);
                    else
                        page.SetPropertyValue(idx, (double)patch[p]);
                }
            }

            updating = false;
            UpdateDrawing();
        }

        private void LoadPreset(int idx)
        {
            preset = idx;
            patch = SampleSynth.Presets[idx].Patch.Clone();
            ShowPatch();
            ShowPresetNotes(SampleSynth.Presets[idx]);
        }

        private void ShowPresetNotes(SampleSynth.Preset p)
        {
            updating = true;
            preset = Array.IndexOf(SampleSynth.Presets, p);
            leftPage.SetDropDownListIndex(presetOption, preset);
            notesPage.SetPropertyValue(firstOption, (double)MoveFirstNote(p.FirstNote, IsWaves ? 12 : 0));
            notesPage.SetPropertyValue(rangeOption, (double)(p.NumNotes / 12));
            notesPage.SetPropertyValue(holdOption, p.Held);
            updating = false;
            lastNote = -1;
            SetAutoName(PresetNames[preset]);
        }

        // Unless the user wrote another one.
        private void SetAutoName(string name)
        {
            if (oldTag == null && notesPage.GetPropertyValue<string>(nameOption) == autoName)
            {
                updating = true;
                notesPage.SetPropertyValue(nameOption, name);
                updating = false;
            }

            autoName = name;
        }

        private void Drawing_Drawn(int[] values)
        {
            Array.Copy(values, patch.Drawing, values.Length);

            if (patch[SynthParam.Wave] != (int)SynthWave.Drawn && patch[SynthParam.Wave2] != (int)SynthWave.Drawn)
            {
                patch[SynthParam.Wave] = (int)SynthWave.Drawn;
                updating = true;
                leftPage.SetDropDownListIndex(leftOptions[SynthParam.Wave], (int)SynthWave.Drawn);
                updating = false;
            }

            SetChanged();
        }

        // The drawing, or the wave that was picked so that it can be the start of a drawing.
        private void UpdateDrawing()
        {
            if (drawing == null)
                return;

            var wave = (SynthWave)patch[SynthParam.Wave];

            if (wave == SynthWave.Drawn || patch[SynthParam.Wave2] == (int)SynthWave.Drawn)
            {
                drawing.SetValues(patch.Drawing);
                return;
            }

            var table = new SampleSynth(patch).GetTable(wave, 64);
            var shape = new int[SynthPatch.WaveLength];
            for (int i = 0; i < shape.Length; i++)
                shape[i] = Utils.Clamp((int)Math.Round((table[(int)((i + 0.5) * (table.Length - 1) / shape.Length)] * 0.95 + 1.0) * 7.5), 0, SynthPatch.WaveMax);
            drawing.SetValues(shape);
        }

        // With the polyphony on, the samples of the DPCM channel go through its mixer, that doesn't need them to be DPCM.
        private SampleOnChips.Way SelectedWay
        {
            get
            {
                var way = ways[notesPage.GetSelectedIndex(chipOption)];
                return way == DpcmWay && project.UsesPolyDpcmExpansion ? PolyDpcmWay : way;
            }
        }

        private bool IsWaves => SelectedWay == WavesWay;

        private void UpdateOptions()
        {
            var canLoop = SampleSet.CanLoop(SelectedWay);
            notesPage.SetPropertyEnabled(holdOption, canLoop);
            notesPage.SetPropertyEnabled(shareOption, !IsWaves && notesPage.GetPropertyValue<double>(rangeOption) >= 0.5);
        }

        private SampleSet.Options GetOptions()
        {
            var octaves = (int)Math.Round(notesPage.GetPropertyValue<double>(rangeOption));

            return new SampleSet.Options()
            {
                Way       = SelectedWay,
                FirstNote = (int)Math.Round(notesPage.GetPropertyValue<double>(firstOption)),
                NumNotes  = octaves == 0 ? 1 : octaves * 12,
                Loop      = notesPage.GetPropertyValue<bool>(holdOption) && SampleSet.CanLoop(SelectedWay),
                Share     = notesPage.GetPropertyValue<bool>(shareOption),
                ChipRate  = SampleSet.GetChipRate(project, SelectedWay)
            };
        }

        private void UpdateSet()
        {
            var options = GetOptions();
            var notes   = new Dictionary<int, int>();

            waves = null;

            if (IsWaves)
            {
                waves = new PolyWaveSet(patch, options.FirstNote, options.NumNotes, options.Loop, project.Tuning, project.PalMode);
                for (int i = 0; i < options.NumNotes && options.FirstNote + i <= Note.MusicalNoteMax; i++)
                    notes[options.FirstNote + i] = 0;
            }
            else if (kind == Kind.DrumKit)
            {
                set = new SampleSet(DrumKits.Get(leftPage.GetSelectedIndex(presetOption)), options, project.Tuning, project.PalMode);
            }
            else
            {
                var source = kind == Kind.Synth ? (ISampleSource)new SampleSynth(patch) : GetRecordedSound();
                set = new SampleSet(source, options, project.Tuning, project.PalMode);
            }

            for (int i = 0; !IsWaves && i < set.Samples.Count; i++)
            {
                foreach (var k in set.Samples[i].Keys)
                    notes[k.Note] = i;
            }

            piano.SetNotes(notes, notes.Keys.Min(), notes.Keys.Max());
            if (!notes.ContainsKey(lastNote))
                lastNote = kind == Kind.DrumKit ? notes.Keys.Min() : notes.ContainsKey(notes.Keys.Min() + 12) ? notes.Keys.Min() + 12 : notes.Keys.Min();
            if (pendingNote >= 0 && !notes.ContainsKey(pendingNote))
                pendingNote = lastNote;

            UpdateInfo(options);
        }

        private RecordedSound GetRecordedSound()
        {
            var note = Math.Round(leftPage.GetPropertyValue<double>(rootOption)) + Math.Round(leftPage.GetPropertyValue<double>(fineOption)) / 100.0;
            var freq = SampleSet.GetNoteFrequency(Note.MusicalNoteMin, project.Tuning) * Math.Pow(2.0, (note - Note.MusicalNoteMin) / 12.0);
            return new RecordedSound(recording, recordingRate, freq, leftPage.GetPropertyValue<bool>(sameLengthOption));
        }

        private void UpdateInfo(SampleSet.Options options)
        {
            if (IsWaves)
            {
                notesPage.SetPropertyValue(infoOption, WavesInfoLabel.Format(waves.Waves.Count, waves.Size) + (NeedsNewChip ? "\n" + NewPolyLabel.Format(project.PolyDpcmVoices) : ""));
                return;
            }

            var size  = set.GetSize(project);
            var text  = InfoLabel.Format(set.Samples.Count, size < 1000 ? $"{size} B" : $"{size / 1024.0:0.0} KB");
            var cents = set.WorstCents;

            if (size == 0)
                text = text.Substring(0, text.IndexOf(',')) + ".";
            if (cents >= 0.95)
                text += " " + InfoCentsLabel.Format($"{cents:0}");
            if (!IsWayEnabled(options.Way))
                text += "\n" + NewChipLabel;
            if (!SampleSet.CanLoop(options.Way) && kind != Kind.DrumKit)
                text += "\n" + NoHoldLabel;
            else if (options.Loop && !SampleSet.HasVolume(options.Way) && kind == Kind.Synth)
                text += "\n" + NoVolumeLabel;
            if (options.Way.Expansion == ExpansionType.None && !options.Way.Pcm && size > 0x4000 && !project.SoundEngineUsesDpcmBankSwitching)
                text += "\n" + BigDpcmLabel;

            notesPage.SetPropertyValue(infoOption, text);
        }

        // ------------------------------------------------------------------------
        // Playing. The sample is made in another thread, only the emulation of the chip is done here.
        // ------------------------------------------------------------------------

        private double[] GetVolumes(out int sustainFrame)
        {
            sustainFrame = 0;
            return kind == Kind.Synth ? new SampleSynth(patch).GetFrameEnvelope(project.PalMode ? NesApu.FpsPAL : NesApu.FpsNTSC, out sustainFrame) : null;
        }

        public override void Tick(float delta)
        {
            base.Tick(delta);

            if (changed)
            {
                changed = false;
                UpdateSet();
            }

            if (playTimer > 0.0f && (playTimer -= delta) <= 0.0f)
                pendingNote = lastNote;

            if (task != null && task.IsCompleted)
            {
                var ok = task.Status == TaskStatus.RanToCompletion;
                task = null;

                // Something else is wanted already.
                if (ok && pendingNote < 0)
                {
                    if (taskPlayer == null)
                    {
                        var volumes = GetVolumes(out var sustainFrame);
                        var player  = taskWaves != null ? new SampleSetPlayer(project, taskWaves) : new SampleSetPlayer(project, taskSet, volumes, sustainFrame);
                        taskPlayer = player;
                        task = Task.Run(() => player.Convert(taskNote));
                    }
                    else
                    {
                        app.PlayRawPcmSample(taskPlayer.Play(taskNote), SampleSetPlayer.SampleRate);
                        if (taskWaves != null)
                            view.SetSample(taskWaves.GetPicture(), Note.GetFriendlyName(taskNote));
                        else
                            ShowSample(taskSet.GetSample(taskNote));
                        taskPlayer = null;
                    }
                }
            }

            if (task == null && pendingNote >= 0)
            {
                var note = pendingNote;
                var s    = waves == null ? set : null;

                pendingNote = -1;
                lastNote = note;
                piano.PressedNote = note;
                taskSet = s;
                taskWaves = waves;
                taskNote = note;
                taskPlayer = null;
                task = Task.Run(() => s?.Render(note));
            }
        }

        private void ShowSample(SampleSet.Sample s)
        {
            if (s == null)
                return;

            var name = s.Name ?? Note.GetFriendlyName(taskNote);

            // A few cycles are enough if it repeats.
            if (s.Cycles > 0)
            {
                var length = Math.Min(s.Wave.Length, (int)Math.Ceiling(8.0 * s.Wave.Length / s.Cycles));
                view.SetSample(s.Wave.AsSpan(0, length).ToArray(), name);
            }
            else
            {
                view.SetSample(s.Wave, name);
            }
        }

        // ------------------------------------------------------------------------
        // The result.
        // ------------------------------------------------------------------------

        private void Accept()
        {
            var way  = SelectedWay;
            var mask = project.ExpansionAudioMask | ExpansionType.GetMaskFromValue(way.Expansion);

            if (NeedsNewChip && Channel.GetChannelCountForExpansionMask(mask, new ChannelCounts(project.ExpansionNumN163Channels, project.PolyDpcmVoices)) > Project.MaxChannels)
            {
                Platform.ShowToast(ParentWindow, TooManyChannelsMessage.Format(Project.MaxChannels));
                return;
            }

            Close(DialogResult.OK);
        }

        public bool IsNew => oldTag == null;

        public bool CanPlayIn(int channelType)
        {
            if (IsWaves)
                return ChannelType.IsPolyDpcmChannel(channelType);

            return ChannelType.IsSampleChannel(channelType) && ChannelType.GetExpansionTypeForChannelType(channelType) == ChannelType.GetExpansionTypeForChannelType(SelectedWay.ChannelType);
        }

        public bool NeedsNewChip => !IsWayEnabled(SelectedWay);

        private static int GetTagValue(Dictionary<string, string> tag, string key, int def) => tag.TryGetValue(key, out var text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : def;

        // "synth:loop|kind=0;chip=3;..."
        private static Dictionary<string, string> ParseTag(string text)
        {
            var tag = new Dictionary<string, string>();
            foreach (var part in text.Substring(text.IndexOf('|') + 1).Split(';'))
            {
                var equal = part.IndexOf('=');
                if (equal > 0)
                    tag[part.Substring(0, equal)] = part.Substring(equal + 1);
            }
            return tag;
        }

        // What can be opened again with "Edit".
        public static bool CanEdit(DPCMSample sample, out Kind kind)
        {
            kind = Kind.Synth;
            return sample.IsFromSynth && ParseTag(sample.SourceFilename).TryGetValue("kind", out var text) && Enum.TryParse(text, out kind) && kind != Kind.Octaves;
        }

        public static bool CanEdit(Instrument instrument) => instrument.IsPolyDpcm && instrument.IsFromSynth;

        // Inside of a transaction.
        public Instrument AddToProject()
        {
            var options = GetOptions();
            var name    = notesPage.GetPropertyValue<string>(nameOption).Trim();
            var target  = notesPage.GetSelectedIndex(targetOption) - 1;
            var tag     = $"kind={kind};chip={Array.IndexOf(SampleOnChips.Ways, options.Way)};key={options.FirstNote};num={(options.NumNotes == 1 ? 0 : options.NumNotes)};hold={(options.Loop ? 1 : 0)};share={(options.Share ? 1 : 0)};name={Uri.EscapeDataString(name)}";

            if (string.IsNullOrEmpty(name))
                name = autoName;
            if (kind == Kind.Synth)
                tag += $";pre={preset};{patch}";
            if (kind == Kind.DrumKit)
                tag += $";kit={leftPage.GetSelectedIndex(presetOption)}";

            UpdateSet();
            if (!IsWaves)
                set.Render();

            if (NeedsNewChip)
                project.SetExpansionAudioMask(project.ExpansionAudioMask | ExpansionType.GetMaskFromValue(options.Way.Expansion), project.ExpansionNumN163Channels, true, project.PolyDpcmVoices);

            lastWay = ways[notesPage.GetSelectedIndex(chipOption)];

            var instrument = target >= 0 ? targets[target] : null;

            // If it was made of samples, they stay where they were.
            if (IsWaves)
            {
                if (instrument != null && instrument == oldInstrument && project.IsInstrumentNameUnique(name))
                    project.RenameInstrument(instrument, name);
                return waves.AddToProject(project, name, tag, instrument);
            }

            if (oldTag != null)
                DeleteOldSamples();

            // The volume envelope of an instrument that was already there belongs to the user, unless it was made here.
            var volumes    = (double[])null;
            var sustain    = 0;
            if (instrument == null || (oldTag != null && instrument == oldInstrument))
                volumes = GetVolumes(out sustain);

            return set.AddToProject(project, name, tag, instrument, volumes, sustain);
        }

        private void DeleteOldSamples()
        {
            var old     = project.Samples.Where(s => s.SourceFilename == oldTag).ToArray();
            var folders = old.Select(s => s.FolderName).Where(f => !string.IsNullOrEmpty(f)).Distinct().ToArray();

            foreach (var s in old)
                project.DeleteSample(s);

            foreach (var f in folders)
            {
                if (!project.Samples.Exists(s => s.FolderName == f))
                    project.DeleteFolder(FolderType.Sample, f);
            }
        }
    }
}
