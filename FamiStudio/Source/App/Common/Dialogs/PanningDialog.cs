using System;

namespace FamiStudio
{
    // The panning that the export dialog uses, for all the channels of a song. The changes are heard while the song plays.
    class PanningDialog
    {
        private readonly PropertyDialog dialog;
        private readonly FamiStudio app;
        private readonly Song song;
        private readonly int[] panning;

        #region Localization

        LocalizedString PanningTitle;
        LocalizedString HearLabel;
        LocalizedString HearTooltip;
        LocalizedString ChannelColumn;
        LocalizedString PanColumn;
        LocalizedString ChannelsTooltip;
        LocalizedString CenterLabel;

        #endregion

        public PanningDialog(FamiStudioWindow win, Song s)
        {
            Localization.Localize(this);

            app = win.FamiStudio;
            song = s;
            panning = app.Project.AudioExportConfig.GetPanning(song);

            dialog = new PropertyDialog(win, PanningTitle.Format(song.Name), 400);
            dialog.Properties.AddCheckBox(HearLabel.Colon, app.StereoPreview, HearTooltip); // 0
            dialog.Properties.AddGrid(null, new[] // 1
            {
                new ColumnDesc(ChannelColumn, 0.4f),
                new ColumnDesc(PanColumn, 0.6f, 0, 100, (o) => FormattableString.Invariant($"{(int)o} %"))
            }, GetGridData(), Math.Clamp(panning.Length, 5, 12), ChannelsTooltip);
            dialog.Properties.AddButton(null, CenterLabel); // 2
            dialog.Properties.PropertyChanged += Properties_PropertyChanged;
            dialog.Properties.PropertyClicked += Properties_PropertyClicked;
            dialog.Properties.Build();
        }

        private object[,] GetGridData()
        {
            var data = new object[panning.Length, 2];
            for (int i = 0; i < panning.Length; i++)
            {
                data[i, 0] = song.Channels[i].NameWithExpansion;
                data[i, 1] = panning[i];
            }
            return data;
        }

        private void Properties_PropertyChanged(PropertyPage props, int propIdx, int rowIdx, int colIdx, object value)
        {
            if (propIdx == 0)
            {
                app.StereoPreview = (bool)value;
            }
            else if (propIdx == 1 && colIdx == 1)
            {
                panning[rowIdx] = props.GetPropertyValue<int>(1, rowIdx, 1);
                app.PreviewPanning((int[])panning.Clone());
            }
        }

        private void Properties_PropertyClicked(PropertyPage props, ClickType click, int propIdx, int rowIdx, int colIdx)
        {
            if (propIdx == 2 && click == ClickType.Button)
                Array.Fill(panning, StereoPreview.CenterPanning);
            else if (propIdx == 1 && click == ClickType.Right && colIdx == 1)
                panning[rowIdx] = StereoPreview.CenterPanning;
            else
                return;

            props.UpdateGrid(1, GetGridData());
            app.PreviewPanning((int[])panning.Clone());
        }

        public void ShowDialogAsync()
        {
            dialog.ShowDialogAsync((r) =>
            {
                if (r == DialogResult.OK)
                {
                    app.UndoRedoManager.BeginTransaction(TransactionScope.ProjectNoDPCMSamples);
                    app.Project.AudioExportConfig.SetPanning(song, panning);
                    app.UndoRedoManager.EndTransaction();
                }

                app.PreviewPanning(null);
            });
        }
    }
}
