using System;

namespace FamiStudio
{
    // FamiStudio: Dream Update : small pill with a short text, like the "PCM" tag on DPCM samples played as 7-bit PCM.
    public class BadgeLabel : Label
    {
        private Color fillColor = Theme.DarkGreyColor2;

        public BadgeLabel(string txt) : base(txt, false)
        {
            color = Theme.YellowColor;
        }

        public Color FillColor
        {
            get { return fillColor; }
            set { fillColor = value; MarkDirty(); }
        }

        public static int GetWidth(Font font, string text)
        {
            return font.MeasureString(text, false) + DpiScaling.ScaleForWindow(8);
        }

        protected override void OnAddedToContainer()
        {
            Font = fonts.FontSmall;
            base.OnAddedToContainer();
        }

        protected override void OnRender(Graphics g)
        {
            var c = g.GetCommandList();
            var h = Math.Min(height - 2, Font.LineHeight + DpiScaling.ScaleForWindow(2));
            var y0 = (height - h) / 2;
            c.FillAndDrawRectangle(0, y0, width - 1, y0 + h, fillColor, Theme.BlackColor, 1, true);
            c.DrawText(text, Font, 0, y0, enabled ? color : disabledColor, TextFlags.MiddleCenter, width, h);
        }
    }
}
