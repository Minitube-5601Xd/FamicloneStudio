using System;
using System.Linq;

namespace FamiStudio
{
    class NsfImportDialog
    {
        private PropertyDialog dialog;
        private string[] songNames;
        private int[]    songDurations;
        private string filename;

        #region Localization

        LocalizedString NsfImportTitle;
        LocalizedString SongsLabel;
        LocalizedString SongsTooltip;
        LocalizedString DurationLabel;
        LocalizedString DurationTooltip;
        LocalizedString PatternLength;
        LocalizedString StartFrameLabel;
        LocalizedString RemoveIntroSilenceLabel;
        LocalizedString ReverseDPCMBitsLabel;
        LocalizedString PreserveDPCMPaddingByte;
        LocalizedString ImportDMCValuesLabel;
        LocalizedString TuningLabel;

        #endregion

        public NsfImportDialog(FamiStudioWindow win, string file)
        {
            Localization.Localize(this);

            filename = file;
            songNames = NsfFile.GetSongNamesAndDurations(filename, out songDurations);

            if (songNames != null && songNames.Length > 0)
            {
                dialog = new PropertyDialog(win, NsfImportTitle, 400);
                var songList = songNames.Select((s, i) => songDurations[i] <= 0 ? s : $"{s} ({songDurations[i] / 60}:{songDurations[i] % 60:00})").ToArray();
                var selected = songNames.Select((s, i) => i == 0).ToArray();

                dialog.Properties.AddCheckBoxList(SongsLabel.Colon, songList, selected, SongsTooltip, Utils.Clamp(songList.Length, 2, 10)); // 0
                dialog.Properties.AddNumericUpDown(DurationLabel.Colon, 120, 1, 600, 1, DurationTooltip);  // 1
                dialog.Properties.AddNumericUpDown(PatternLength.Colon, 256, 4, Pattern.MaxLength, 1);     // 2
                dialog.Properties.AddNumericUpDown(StartFrameLabel.Colon, 0, 0, Pattern.MaxLength - 1, 1); // 3
                dialog.Properties.AddNumericUpDown(TuningLabel.Colon, 440, 300, 580, 1);                   // 4
                dialog.Properties.AddCheckBox(RemoveIntroSilenceLabel.Colon, true);                        // 5
                dialog.Properties.AddCheckBox(ReverseDPCMBitsLabel.Colon, false);                          // 6
                dialog.Properties.AddCheckBox(PreserveDPCMPaddingByte.Colon, false);                       // 7
                dialog.Properties.AddCheckBox(ImportDMCValuesLabel.Colon, true);                           // 8
                dialog.Properties.PropertyChanged += Properties_PropertyChanged;
                dialog.Properties.Build();
                UpdateSongDuration();
            }
        }

        private int[] GetSelectedSongs()
        {
            var selected = dialog.Properties.GetPropertyValue<bool[]>(0);
            return Enumerable.Range(0, selected.Length).Where(i => selected[i]).ToArray();
        }

        // With one song, its duration can be changed. With more, it's only for the ones that don't say how long they are.
        private void UpdateSongDuration()
        {
            var songs = GetSelectedSongs();

            if (songs.Length == 1)
                dialog.Properties.SetPropertyValue(1, songDurations[songs[0]] <= 0 ? 120 : songDurations[songs[0]]);

            dialog.Properties.SetPropertyEnabled(1, songs.Length == 1 || songs.Any(i => songDurations[i] <= 0));
        }

        private void Properties_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (propIdx == 0)
                UpdateSongDuration();
        }

        public void ShowDialogAsync(FamiStudioWindow parent, Action<Project> action)
        {
            if (dialog != null)
            {
                // This is only ran in desktop and this isnt really async, so its ok.
                dialog.ShowDialogAsync((r) =>
                {
                    var songs = GetSelectedSongs();

                    if (r == DialogResult.OK && songs.Length > 0)
                    {
                        var duration            = dialog.Properties.GetPropertyValue<int>(1);
                        var patternLen          = dialog.Properties.GetPropertyValue<int>(2);
                        var startFrame          = dialog.Properties.GetPropertyValue<int>(3);
                        var tuning              = dialog.Properties.GetPropertyValue<int>(4);
                        var removeIntro         = dialog.Properties.GetPropertyValue<bool>(5);
                        var reverseDpcmBits     = dialog.Properties.GetPropertyValue<bool>(6);
                        var preserveDpcmPadding = dialog.Properties.GetPropertyValue<bool>(7);
                        var importDmcValues     = dialog.Properties.GetPropertyValue<bool>(8);

                        var durations = songs.Select(i => songs.Length == 1 || songDurations[i] <= 0 ? duration : songDurations[i]).ToArray();
                        var project = new NsfFile().Load(filename, songs, durations, patternLen, startFrame, removeIntro, reverseDpcmBits, preserveDpcmPadding, importDmcValues, tuning);
                        action(project);
                    }
                    else
                    {
                        action(null);
                    }
                });
            }
            else
            {
                action(null);
            }
        }
    }
}
