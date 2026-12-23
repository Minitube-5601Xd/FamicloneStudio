using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : makes a sample that says a text, see TextToSpeech.cs.
    class VoiceFromTextDialog
    {
        private const int TextOption   = 0;
        private const int VoiceOption  = 1;
        private const int SpeedOption  = 2;
        private const int PitchOption  = 3;
        private const int ListenOption = 4;

        // So that the next one starts with the same settings.
        private static string lastVoice;
        private static int lastSpeed;
        private static int lastPitch;

        private PropertyDialog dialog;

        #region Localization

        LocalizedString VoiceTitle;
        LocalizedString TextLabel;
        LocalizedString TextTooltip;
        LocalizedString VoiceLabel;
        LocalizedString VoiceTooltip;
        LocalizedString SpeedLabel;
        LocalizedString PitchLabel;
        LocalizedString ListenLabel;
        LocalizedString ChipsNote;

        #endregion

        public string Text     => dialog.Properties.GetPropertyValue<string>(TextOption).Trim();
        public int    VoiceIdx => dialog.Properties.GetSelectedIndex(VoiceOption);
        public int    Speed    => (int)Math.Round(dialog.Properties.GetPropertyValue<double>(SpeedOption));
        public int    Pitch    => (int)Math.Round(dialog.Properties.GetPropertyValue<double>(PitchOption));

        public VoiceFromTextDialog(FamiStudioWindow win, string[] voices)
        {
            Localization.Localize(this);

            dialog = new PropertyDialog(win, VoiceTitle, 420);
            dialog.Properties.AddTextBox(TextLabel.Colon, "", 200, false, TextTooltip); // 0
            dialog.Properties.AddDropDownList(VoiceLabel.Colon, voices, Array.IndexOf(voices, lastVoice) >= 0 ? lastVoice : voices[0], VoiceTooltip); // 1
            dialog.Properties.AddSlider(SpeedLabel.Colon, lastSpeed, -TextToSpeech.MaxSpeed, TextToSpeech.MaxSpeed, (v) => $"{v:+0;-0;0}"); // 2
            dialog.Properties.AddSlider(PitchLabel.Colon, lastPitch, -TextToSpeech.MaxPitch, TextToSpeech.MaxPitch, (v) => $"{v:+0;-0;0}"); // 3
            dialog.Properties.AddButton(null, ListenLabel); // 4
            dialog.Properties.AddLabel(null, ChipsNote, true); // 5
            dialog.Properties.PropertyClicked += Properties_PropertyClicked;
            dialog.Properties.Build();
        }

        private void Properties_PropertyClicked(PropertyPage props, ClickType click, int propIdx, int rowIdx, int colIdx)
        {
            if (propIdx == ListenOption && click == ClickType.Button)
                TextToSpeech.Listen(Text, VoiceIdx, Speed, Pitch);
        }

        public void ShowDialogAsync(Action<DialogResult> callback)
        {
            dialog.ShowDialogAsync((r) =>
            {
                TextToSpeech.StopListening();
                lastVoice = dialog.Properties.GetPropertyValue<string>(VoiceOption);
                lastSpeed = Speed;
                lastPitch = Pitch;
                callback(r);
            });
        }
    }
}
