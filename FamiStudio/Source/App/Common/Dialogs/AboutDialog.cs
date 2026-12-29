using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : About page. Opened from the right-click menu of the help ("?")
    // button in the toolbar. Upstream FamiStudio doesn't have one.
    class AboutDialog
    {
        private MultiPropertyDialog dialog;

        #region Localization

        LocalizedString AboutTitle;
        LocalizedString AboutPage;
        LocalizedString ChipsPage;
        LocalizedString ThanksPage;
        LocalizedString VersionLabel;
        LocalizedString DescriptionLabel;
        LocalizedString Pcm7Feature;
        LocalizedString Vt02Feature;
        LocalizedString Mmc5PcmFeature;
        LocalizedString VoiceFeature;
        LocalizedString Upd7756Feature;
        LocalizedString Msm6585Feature;
        LocalizedString Wr550400Feature;
        LocalizedString Ym2413Feature;
        LocalizedString Vt369Feature;
        LocalizedString Vt32Feature;
        LocalizedString M50805Feature;
        LocalizedString Adpcm3BitFeature;
        LocalizedString Cf4DacFeature;
        LocalizedString Tms5220Feature;
        LocalizedString Tsp50C04Feature;
        LocalizedString AsderFeature;
        LocalizedString DripGameFeature;
        LocalizedString Mxm1Feature;
        LocalizedString PolyDpcmFeature;
        LocalizedString HearOnChipsFeature;
        LocalizedString SampleSynthFeature;
        LocalizedString Um5100Feature;
        LocalizedString FileFormatNote;
        LocalizedString BasedOnLabel;
        LocalizedString WebsiteLabel;
        LocalizedString ThanksLabel;

        #endregion

        public const string ProductName = "FamicloneStudio"; // "FamiStudio: Dream Update" until the version 1.5.4.
        public const string ProductVersion = "1.7.2"; // See CHANGELOG.md. The app keeps the number of the FamiStudio it is based on.
        public const string UpstreamUrl = "https://famistudio.org";
        public const string ChangelogUrl = "https://github.com/Minitube-5601Xd/FamicloneStudio/blob/master/DreamUpdate/CHANGELOG.md";

        private const int PageHeight = 420;

        public AboutDialog(FamiStudioWindow win)
        {
            Localization.Localize(this);

            var version = Utils.SplitVersionNumber(Platform.ApplicationVersion, out _);

            // 3 pages, with everything in a single one it was taller than most screens.
            dialog = new MultiPropertyDialog(win, AboutTitle, 640);
            dialog.HideCancelButton();

            var about = dialog.AddPropertyPage(AboutPage, "ProjectPropertiesInfo", 0);
            about.AddLabel(null, ProductName); // 0
            about.AddLabel(VersionLabel.Colon, ProductVersion); // 1
            about.AddLabel(null, DescriptionLabel, true); // 2
            foreach (var feature in new[] { SampleSynthFeature, PolyDpcmFeature, HearOnChipsFeature, Pcm7Feature, Mmc5PcmFeature, VoiceFeature })
                about.AddLabel(null, feature, true);
            about.AddLabel(null, FileFormatNote, true);
            about.AddLabel(null, BasedOnLabel.Format(version), true);
            about.AddLinkLabel(null, WebsiteLabel, UpstreamUrl);
            about.Build();

            // Same order as in the list of expansions.
            var chips = dialog.AddPropertyPage(ChipsPage, "ProjectPropertiesExpansion", PageHeight);
            foreach (var feature in new[] { Vt02Feature, Vt32Feature, Vt369Feature, Upd7756Feature, Msm6585Feature, Wr550400Feature, Adpcm3BitFeature, Um5100Feature, Cf4DacFeature, DripGameFeature, Mxm1Feature, M50805Feature, Tms5220Feature, Tsp50C04Feature, AsderFeature, Ym2413Feature })
                chips.AddLabel(null, feature, true);
            chips.Build();

            var thanks = dialog.AddPropertyPage(ThanksPage, "MenuStar", 0);
            thanks.AddLabel(null, ThanksLabel, true); // 0
            thanks.Build();
        }

        public void ShowDialogAsync()
        {
            dialog.ShowDialogAsync((r) => { });
        }
    }
}
