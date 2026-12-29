using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FamiStudio
{
    // FamicloneStudio : the list of every chip that can play a sample. Click one to hear it, or let it compare them all.
    class SampleOnChipsDialog : PropertyDialog
    {
        private readonly FamiStudio app;
        private readonly Project project;
        private readonly DPCMSample sample;

        // One of each per chip, in the order of "SampleOnChips.Ways".
        private readonly short[][] waves = new short[SampleOnChips.Ways.Length][];
        private readonly string[] sizes = new string[SampleOnChips.Ways.Length];
        private readonly float[] scores = new float[SampleOnChips.Ways.Length]; // -1 if it isn't known yet.

        // The chip of each row. The first row is the original, and it isn't here.
        private readonly int[] order = Enumerable.Range(0, SampleOnChips.Ways.Length).ToArray();

        // The chip that is being worked on : first the conversion, then the score.
        private SampleOnChips current;
        private Task<int> conversion;
        private Task<float> scoring;
        private int currentWay = -1;
        private SampleCloseness original;

        private int  clickedWay = -1; // To play as soon as it's ready.
        private int  playedWay  = -1;
        private bool comparing;
        private string saveFolder;

        private int gridOption;
        private int compareOption;
        private int saveOption;
        private int saveAllOption;

        #region Localization

        LocalizedString HelpLabel;
        LocalizedString OriginalLabel;
        LocalizedString DpcmLabel;
        LocalizedString PcmLabel;
        LocalizedString NameColumn;
        LocalizedString SizeColumn;
        LocalizedString ScoreColumn;
        LocalizedString WaitLabel;
        LocalizedString EmptyLabel;
        LocalizedString CutLabel;
        LocalizedString CompareLabel;
        LocalizedString CompareTooltip;
        LocalizedString SaveLabel;
        LocalizedString SaveTooltip;
        LocalizedString SaveAllLabel;
        LocalizedString SaveAllTooltip;
        LocalizedString SavedMessage;
        LocalizedString SaveErrorMessage;
        LocalizedString FolderName;

        #endregion

        public SampleOnChipsDialog(FamiStudioWindow win, string title, FamiStudio app, DPCMSample sample) : base(win, title, 520, true, false)
        {
            Localization.Localize(this);

            this.app = app;
            this.project = app.Project;
            this.sample = sample;

            Array.Fill(sizes, "");
            Array.Fill(scores, -1.0f);

            Properties.AddLabel(null, HelpLabel, true);
            gridOption = Properties.AddGrid(null, new[]
            {
                new ColumnDesc("", 0.0f, ColumnType.Image),
                new ColumnDesc(NameColumn, 0.56f),
                new ColumnDesc(SizeColumn, 0.22f),
                new ColumnDesc(ScoreColumn, 0.16f)
            }, GetGridData(), SampleOnChips.Ways.Length + 2);
            compareOption = Properties.AddButton(null, CompareLabel, CompareTooltip);
            saveOption = Properties.AddButton(null, SaveLabel, SaveTooltip);
            saveAllOption = Properties.AddButton(null, SaveAllLabel, SaveAllTooltip);
            Properties.SetPropertyEnabled(saveOption, false);
            Properties.SetPropertyVisible(saveOption, Platform.IsDesktop);
            Properties.SetPropertyVisible(saveAllOption, Platform.IsDesktop);
            Properties.PropertyClicked += Properties_PropertyClicked;
            Properties.Build();
        }

        private static string GetSizeText(int bytes) => bytes < 1000 ? $"{bytes} B" : $"{bytes / 1024.0:0.0} KB";

        private string GetWayName(SampleOnChips.Way way)
        {
            return way.Expansion != ExpansionType.None ? ExpansionType.GetLocalizedName(way.Expansion) : way.Pcm ? PcmLabel : DpcmLabel;
        }

        private object[,] GetGridData()
        {
            var rows = new object[order.Length + 1, 4];

            rows[0, 0] = "MenuWave";
            rows[0, 1] = OriginalLabel.ToString();
            rows[0, 2] = GetSizeText(sample.SourceDataSize);
            rows[0, 3] = "";

            for (int i = 0; i < order.Length; i++)
            {
                var way = SampleOnChips.Ways[order[i]];
                rows[i + 1, 0] = ExpansionType.Icons[way.Expansion];
                rows[i + 1, 1] = GetWayName(way);
                rows[i + 1, 2] = sizes[order[i]];
                rows[i + 1, 3] = GetScoreText(order[i]);
            }

            return rows;
        }

        private string GetScoreText(int way) => scores[way] < 0.0f ? "" : $"{scores[way]:0}%";

        private void UpdateRow(int way)
        {
            var row = Array.IndexOf(order, way) + 1;
            Properties.UpdateGrid(gridOption, row, 2, sizes[way]);
            Properties.UpdateGrid(gridOption, row, 3, GetScoreText(way));
        }

        private void Properties_PropertyClicked(PropertyPage props, ClickType click, int propIdx, int rowIdx, int colIdx)
        {
            if (propIdx == gridOption && rowIdx >= 0 && click == ClickType.Left)
            {
                clickedWay = -1;
                if (rowIdx == 0)
                    app.PreviewDPCMSample(sample, true);
                else if (waves[order[rowIdx - 1]] != null)
                    PlayWay(order[rowIdx - 1]);
                else
                    clickedWay = order[rowIdx - 1];
            }
            else if (propIdx == compareOption && click == ClickType.Button)
            {
                StartComparing();
            }
            else if (propIdx == saveOption && click == ClickType.Button && playedWay >= 0)
            {
                Save();
            }
            else if (propIdx == saveAllOption && click == ClickType.Button && !comparing)
            {
                saveFolder = Platform.ShowBrowseFolderDialog(SaveAllLabel, ref Settings.LastExportFolder);
                if (!string.IsNullOrEmpty(saveFolder))
                    StartComparing();
            }
        }

        private void StartComparing()
        {
            comparing = true;
            Properties.SetPropertyEnabled(compareOption, false);
            Properties.SetPropertyEnabled(saveAllOption, false);
        }

        // The closest one goes first.
        private void FinishComparing()
        {
            comparing = false;
            Properties.SetPropertyEnabled(saveAllOption, true);

            var sorted = order.OrderByDescending(w => scores[w]).ToArray();
            Array.Copy(sorted, order, order.Length);
            Properties.UpdateGrid(gridOption, GetGridData());

            if (!string.IsNullOrEmpty(saveFolder))
                SaveAll();
            saveFolder = null;
        }

        private void PlayWay(int way)
        {
            playedWay = way;
            Properties.SetPropertyEnabled(saveOption, waves[way].Length > 0);
            if (waves[way].Length > 0)
                app.PlayRawPcmSample(waves[way], SampleOnChips.SampleRate);
        }

        private void Save()
        {
            var filename = Platform.ShowSaveFileDialog(SaveLabel, "Wave Audio File (*.wav)|*.wav", ref Settings.LastExportFolder);
            if (!string.IsNullOrEmpty(filename))
                WaveFile.Save(waves[playedWay], filename, SampleOnChips.SampleRate, 1);
        }

        private void SaveAll()
        {
            static string CleanName(string name) => string.Join("-", name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');

            try
            {
                var folder = Path.Combine(saveFolder, CleanName(FolderName.Format(sample.Name)));
                var count  = 0;

                Directory.CreateDirectory(folder);

                foreach (var way in order)
                {
                    if (waves[way].Length > 0)
                        WaveFile.Save(waves[way], Path.Combine(folder, CleanName($"{++count:00} - {GetWayName(SampleOnChips.Ways[way])} ({GetScoreText(way)})") + ".wav"), SampleOnChips.SampleRate, 1);
                }

                Platform.ShowToast(ParentWindow, SavedMessage.Format(count, folder));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Platform.ShowToast(ParentWindow, SaveErrorMessage.Format(e.Message));
            }
        }

        public override void Tick(float delta)
        {
            base.Tick(delta);

            if (conversion != null && conversion.IsCompleted)
            {
                var way  = currentWay;
                var ok   = conversion.Status == TaskStatus.RanToCompletion && conversion.Result > 0;
                var wave = ok ? current.Play() : new short[0];

                waves[way] = wave;
                sizes[way] = !ok ? EmptyLabel.ToString() : current.IsCut ? CutLabel.Format(GetSizeText(conversion.Result)) : GetSizeText(conversion.Result);
                conversion = null;
                current = null;
                scoring = Task.Run(() =>
                {
                    original ??= SampleOnChips.GetOriginal(project, sample);
                    return original.GetScore(wave, SampleOnChips.SampleRate);
                });
                UpdateRow(way);
            }

            if (scoring != null && scoring.IsCompleted)
            {
                scores[currentWay] = scoring.Status == TaskStatus.RanToCompletion ? scoring.Result : 0.0f;
                scoring = null;
                UpdateRow(currentWay);
            }

            if (clickedWay >= 0 && waves[clickedWay] != null)
            {
                PlayWay(clickedWay);
                clickedWay = -1;
            }

            if (conversion == null && scoring == null)
            {
                var next = clickedWay >= 0 ? clickedWay : comparing ? Array.FindIndex(scores, s => s < 0.0f) : -1;

                if (next >= 0)
                {
                    currentWay = next;
                    current = new SampleOnChips(project, sample, SampleOnChips.Ways[next]);
                    sizes[next] = WaitLabel;
                    UpdateRow(next);
                    conversion = Task.Run(current.Convert);
                }
                else if (comparing)
                {
                    FinishComparing();
                }
            }
        }
    }
}
