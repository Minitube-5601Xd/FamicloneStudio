using System;
using System.Collections.Generic;

namespace FamiStudio
{
    // FamicloneStudio : one cycle of a wave to draw with the mouse.
    class WaveDrawing : Control
    {
        public event Action<int[]> Drawn;

        private int[] values = new int[SynthPatch.WaveLength];
        private bool drawing;
        private int lastX;
        private int lastValue;

        public WaveDrawing()
        {
            supportsDoubleClick = false;
        }

        public void SetValues(int[] v)
        {
            values = (int[])v.Clone();
            MarkDirty();
        }

        private void DrawTo(int x, int y)
        {
            var step  = Utils.Clamp(x * SynthPatch.WaveLength / Math.Max(1, width), 0, SynthPatch.WaveLength - 1);
            var value = Utils.Clamp((int)Math.Round((height - 1 - y) * (double)SynthPatch.WaveMax / Math.Max(1, height - 1)), 0, SynthPatch.WaveMax);

            // The mouse can skip a few.
            var from  = drawing ? lastX : step;
            var start = drawing ? lastValue : value;
            for (int s = from; ; s += Math.Sign(step - from))
            {
                values[s] = step == from ? value : (int)Math.Round(start + (value - start) * (double)(s - from) / (step - from));
                if (s == step)
                    break;
            }

            lastX = step;
            lastValue = value;
            Drawn?.Invoke((int[])values.Clone());
            MarkDirty();
        }

        protected override void OnPointerDown(PointerEventArgs e)
        {
            if (e.Left)
            {
                DrawTo(e.X, e.Y);
                drawing = true;
                CapturePointer();
                e.MarkHandled();
            }
            else if (e.Right)
            {
                // Rounds it a bit.
                var old = (int[])values.Clone();
                for (int i = 0; i < old.Length; i++)
                    values[i] = (int)Math.Round((old[(i + old.Length - 1) % old.Length] + old[i] * 2 + old[(i + 1) % old.Length]) / 4.0);
                Drawn?.Invoke((int[])values.Clone());
                MarkDirty();
                e.MarkHandled();
            }
        }

        protected override void OnPointerMove(PointerEventArgs e)
        {
            if (drawing)
            {
                DrawTo(e.X, e.Y);
                e.MarkHandled();
            }
        }

        protected override void OnPointerUp(PointerEventArgs e)
        {
            if (drawing)
            {
                drawing = false;
                ReleasePointer();
                e.MarkHandled();
            }
        }

        protected override void OnRender(Graphics g)
        {
            var c = g.GetCommandList();

            c.FillRectangle(0, 0, width, height, Theme.DarkGreyColor1);

            for (int i = 0; i < values.Length; i++)
            {
                var x0 = i * width / values.Length;
                var x1 = (i + 1) * width / values.Length;
                var y  = (int)Math.Round((height - 1) * (1.0 - values[i] / (double)SynthPatch.WaveMax));
                var middle = height / 2;

                c.FillRectangle(x0, Math.Min(y, middle), x1 - 1, Math.Max(Math.Max(y, middle), Math.Min(y, middle) + 2), Theme.LightGreyColor1);
            }

            c.DrawRectangle(0, 0, width, height, Theme.LightGreyColor1);
        }
    }

    // FamicloneStudio : the sample that was just made.
    class SampleView : Control
    {
        private double[] wave;
        private string text = "";

        public void SetSample(double[] w, string t)
        {
            wave = w;
            text = t;
            MarkDirty();
        }

        protected override void OnRender(Graphics g)
        {
            var c = g.GetCommandList();

            c.FillRectangle(0, 0, width, height, Theme.DarkGreyColor1);

            if (wave != null && wave.Length > 0)
            {
                var middle = (height - 1) * 0.5f;
                var last   = middle;

                for (int x = 0; x < width; x++)
                {
                    var i0  = (int)((long)x * wave.Length / width);
                    var i1  = Math.Max(i0 + 1, (int)((long)(x + 1) * wave.Length / width));
                    var min = double.MaxValue;
                    var max = double.MinValue;

                    for (int i = i0; i < i1 && i < wave.Length; i++)
                    {
                        min = Math.Min(min, wave[i]);
                        max = Math.Max(max, wave[i]);
                    }

                    // Without holes when it moves fast.
                    var y0 = (float)(middle - max * middle * 0.94);
                    var y1 = (float)(middle - min * middle * 0.94);
                    if (x > 0 && last < y0) y0 = last;
                    if (x > 0 && last > y1) y1 = last;
                    last = (float)(middle - wave[Math.Min(i1, wave.Length) - 1] * middle * 0.94);

                    c.FillRectangle(x, y0, x + 1, Math.Max(y1, y0 + 1), Theme.LightGreyColor1);
                }
            }

            c.DrawRectangle(0, 0, width, height, Theme.LightGreyColor1);

            if (!string.IsNullOrEmpty(text))
            {
                var margin = DpiScaling.ScaleForWindow(4);
                var o = g.ForegroundCommandList;
                o.FillRectangle(1, 1, Fonts.FontSmall.MeasureString(text, false) + margin * 2, Fonts.FontSmall.LineHeight + 2, Theme.DarkGreyColor1);
                o.DrawText(text, Fonts.FontSmall, margin, 1, Theme.YellowColor);
            }
        }
    }

    // FamicloneStudio : a piano with the notes of a set. The keys of the same color share a sample.
    class SampleSetPiano : Control
    {
        public event Action<int> NotePressed;

        private int firstKey = 1;
        private int lastKey = 12;
        private int pressed = -1;
        private Dictionary<int, int> samples = new Dictionary<int, int>();

        public SampleSetPiano()
        {
            supportsDoubleClick = false;
        }

        public int PressedNote { get => pressed; set => SetAndMarkDirty(ref pressed, value); }

        public void SetNotes(Dictionary<int, int> noteToSample, int first, int last)
        {
            samples = noteToSample;

            // Whole octaves, and never less than two so that the keys don't get huge.
            firstKey = (first - 1) / 12 * 12 + 1;
            lastKey  = Math.Max((last - 1) / 12 * 12 + 12, firstKey + 23);
            if (lastKey > Note.MusicalNoteMax)
            {
                lastKey  = Note.MusicalNoteMax;
                firstKey = Math.Min(firstKey, lastKey - 23);
            }
            MarkDirty();
        }

        private static bool IsBlack(int note) => ((1 << ((note - 1) % 12)) & 0b010101001010) != 0;

        private int NumWhiteKeys => (lastKey - firstKey + 1) / 12 * 7;

        private Rectangle GetKeyRect(int note)
        {
            var octave = (note - firstKey) / 12;
            var key    = (note - 1) % 12;
            var white  = octave * 7 + (key < 5 ? key / 2 : (key + 1) / 2);
            var n      = NumWhiteKeys;

            if (IsBlack(note))
            {
                var center = (white + 1) * width / n;
                var half   = Math.Max(2, width / n * 3 / 10);
                return new Rectangle(center - half, 0, half * 2, height * 6 / 10);
            }

            return new Rectangle(white * width / n, 0, (white + 1) * width / n - white * width / n, height);
        }

        private int GetNoteAt(int x, int y)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int n = firstKey; n <= lastKey; n++)
                {
                    if (IsBlack(n) == (pass == 0) && GetKeyRect(n).Contains(x, y))
                        return n;
                }
            }

            return -1;
        }

        private void Press(int x, int y)
        {
            var note = GetNoteAt(x, y);
            if (note != pressed && samples.ContainsKey(note))
            {
                PressedNote = note;
                NotePressed?.Invoke(note);
            }
        }

        protected override void OnPointerDown(PointerEventArgs e)
        {
            if (e.Left)
            {
                pressed = -1;
                Press(e.X, e.Y);
                e.MarkHandled();
            }
        }

        protected override void OnRender(Graphics g)
        {
            var c = g.GetCommandList();
            var o = g.ForegroundCommandList;
            var margin = DpiScaling.ScaleForWindow(3);
            var band   = DpiScaling.ScaleForWindow(5);
            var shared = samples.Count > new HashSet<int>(samples.Values).Count; // Colors only if they mean something.

            c.FillRectangle(0, 0, width, height, Theme.DarkGreyColor1);

            for (int n = firstKey; n <= lastKey; n++)
            {
                var black  = IsBlack(n);
                var list   = black ? o : c;
                var rect   = GetKeyRect(n);
                var used   = samples.TryGetValue(n, out var idx);
                var color  = black ? Theme.DarkGreyColor2 : used ? Theme.LightGreyColor2 : Theme.MediumGreyColor1;

                if (n == pressed)
                    color = Theme.YellowColor;

                list.FillAndDrawRectangle(rect.Left, rect.Top, rect.Right, rect.Bottom - 1, color, Theme.BlackColor);

                if (used)
                    list.FillRectangle(rect.Left + 2, rect.Bottom - band - margin, rect.Right - 1, rect.Bottom - margin, shared ? Theme.CustomColors[(idx * 5 + 5) % Theme.CustomColors.GetLength(0), 1] : Theme.MediumGreyColor1);

                if ((n - 1) % 12 == 0)
                    list.DrawText(Note.GetFriendlyName(n), Fonts.FontVerySmall, rect.Left + 2, rect.Bottom - band - margin * 2 - Fonts.FontVerySmall.LineHeight, Theme.BlackColor);
            }

            c.DrawRectangle(0, 0, width, height, Theme.LightGreyColor1);
        }
    }
}
