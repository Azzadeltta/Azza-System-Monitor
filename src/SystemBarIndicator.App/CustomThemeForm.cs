using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator
{
    /// <summary>
    /// The "Custom theme" window (2.0.0): the six colours of a theme, each with a swatch that
    /// opens the colour picker, next to a small sample - a box, a tick box, a slider and a
    /// button - drawn in those colours as they are picked. The window itself keeps the look of
    /// the theme in use; only the sample shows the one being made.
    /// </summary>
    internal sealed class CustomThemeForm : Form
    {
        private readonly CustomThemeColors _colours;
        private readonly List<string> _recent;
        private readonly List<(ModernButton Swatch, Func<string> Get)> _swatches = new();

        /// <summary>The colours as picked.</summary>
        [Browsable(false)]
        public CustomThemeColors Colours => _colours.Clone();

        /// <summary>Colours picked here, to be remembered among the recent ones (newest first).</summary>
        [Browsable(false)]
        public IReadOnlyList<string> Picked => _picked;
        private readonly List<string> _picked = new();

        public CustomThemeForm(CustomThemeColors start, IEnumerable<string> recent)
        {
            _colours = start.Normalized();
            _recent = new List<string>(recent);

            UiPalette p = UiPalette.Current;
            Text = "Custom theme";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = p.Window;
            ForeColor = p.Text;
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;

            float s = DeviceDpi / 96f;
            int R(float v) => (int)Math.Round(v * s);
            ClientSize = new Size(R(500), R(300));

            (string Text, Func<string> Get, Action<string> Set, string What)[] rows =
            {
                ("Window", () => _colours.Window, v => _colours.Window = v, "window background"),
                ("Boxes", () => _colours.Card, v => _colours.Card = v, "boxes"),
                ("Box borders", () => _colours.Border, v => _colours.Border = v, "box borders"),
                ("Gradient, start", () => _colours.Start, v => _colours.Start = v, "gradient start"),
                ("Gradient, end", () => _colours.End, v => _colours.End = v, "gradient end"),
                ("Text on the gradient", () => _colours.OnAccent, v => _colours.OnAccent = v, "text on the gradient"),
            };
            var defaults = new CustomThemeColors();
            string[] fallbacks = { defaults.Window, defaults.Card, defaults.Border, defaults.Start, defaults.End, defaults.OnAccent };
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                string fallback = fallbacks[i];
                var swatch = new ModernButton { Bounds = new Rectangle(R(24), R(26 + i * 34), R(34), R(22)), Swatch = Color.Gray };
                swatch.Click += (sender, e) =>
                {
                    using var picker = new ColourPicker(row.What, row.Get(), fallback, allowAlpha: false, _recent);
                    if (picker.ShowDialog(this) != DialogResult.OK)
                        return;
                    row.Set(picker.Picked);
                    _picked.Remove(picker.Picked);
                    _picked.Insert(0, picker.Picked);
                    _recent.Remove(picker.Picked);
                    _recent.Insert(0, picker.Picked);
                    ShowColours();
                };
                Controls.Add(swatch);
                _swatches.Add((swatch, row.Get));
                Controls.Add(new Label
                {
                    Text = row.Text, AutoSize = true, BackColor = p.Card, ForeColor = p.Text,
                    Location = new Point(R(68), R(29 + i * 34))
                });
            }

            var ok = new ModernButton { Text = "Use theme", Primary = true, Bounds = new Rectangle(R(378), R(256), R(108), R(32)) };
            ok.Click += (sender, e) => { DialogResult = DialogResult.OK; Close(); };
            var cancel = new ModernButton { Text = "Cancel", Bounds = new Rectangle(R(270), R(256), R(96), R(32)) };
            cancel.Click += (sender, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ShowColours();
        }

        private static Color Parse(string hex) =>
            Color.FromArgb(255, Color.FromArgb(ColorCodec.ParseOrDefault(hex, unchecked((int)0xFF808080))));

        private void ShowColours()
        {
            foreach (var (swatch, get) in _swatches)
                swatch.Swatch = Parse(get());
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            float s = DeviceDpi / 96f;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // The list of colours sits on a box of the theme in use.
            var list = new RectangleF(12 * s, 12 * s, 236 * s, 228 * s);
            UiPalette.FillRound(g, p.Card, list, 12 * s);
            UiPalette.StrokeRound(g, p.CardBorder, list, 12 * s);

            // The sample, in the colours being picked.
            Color window = Parse(_colours.Window), card = Parse(_colours.Card), border = Parse(_colours.Border);
            Color start = Parse(_colours.Start), end = Parse(_colours.End), on = Parse(_colours.OnAccent);
            Color text = Color.FromArgb(238, 240, 250);
            var sample = new RectangleF(260 * s, 12 * s, 228 * s, 228 * s);
            UiPalette.FillRound(g, window, sample, 12 * s);
            UiPalette.StrokeRound(g, p.CardBorder, sample, 12 * s);

            var box = new RectangleF(sample.X + 12 * s, sample.Y + 12 * s, sample.Width - 24 * s, sample.Height - 24 * s);
            UiPalette.FillRound(g, card, box, 10 * s);
            UiPalette.StrokeRound(g, border, box, 10 * s);
            using var ink = new SolidBrush(text);
            using var title = new Font("Segoe UI Semibold", 10f);
            g.DrawString("Sample", title, ink, box.X + 10 * s, box.Y + 8 * s);

            // A ticked box and its caption.
            var tick = new RectangleF(box.X + 12 * s, box.Y + 42 * s, 18 * s, 18 * s);
            UiPalette.FillRoundGradient(g, tick, 4 * s, end, start);
            using (var check = new Pen(on, 1.8f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLines(check, new[]
                {
                    new PointF(tick.X + tick.Width * 0.24f, tick.Y + tick.Height * 0.52f),
                    new PointF(tick.X + tick.Width * 0.43f, tick.Y + tick.Height * 0.70f),
                    new PointF(tick.X + tick.Width * 0.77f, tick.Y + tick.Height * 0.32f)
                });
            }
            g.DrawString("A setting", Font, ink, tick.Right + 8 * s, tick.Y + 1 * s);

            // A slider.
            var track = new RectangleF(box.X + 12 * s, box.Y + 84 * s, box.Width - 24 * s, 5 * s);
            UiPalette.FillRound(g, UiPalette.Mix(border, card, 0.25f), track, 3 * s);
            UiPalette.FillRoundGradient(g, new RectangleF(track.X, track.Y, track.Width * 0.6f, track.Height), 3 * s, start, end);
            float knob = track.X + track.Width * 0.6f;
            g.FillEllipse(Brushes.White, knob - 8 * s, track.Y - 6 * s, 16 * s, 16 * s);
            using (var ring = new Pen(end, 3 * s))
                g.DrawEllipse(ring, knob - 8 * s, track.Y - 6 * s, 16 * s, 16 * s);

            // The bar's disk / network colours follow the gradient's two ends.
            using (var first = new SolidBrush(UiPalette.Legible(start)))
            using (var second = new SolidBrush(UiPalette.Legible(end)))
            {
                g.DrawString("1.2Mb/s", title, first, box.X + 10 * s, box.Y + 108 * s);
                g.DrawString("0.3Mb/s", title, second, box.X + 82 * s, box.Y + 108 * s);
            }

            // A gradient button with text on it.
            var button = new RectangleF(box.X + 12 * s, box.Bottom - 46 * s, box.Width - 24 * s, 32 * s);
            UiPalette.FillRoundGradient(g, button, 16 * s, start, end);
            using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var onBrush = new SolidBrush(on);
            g.DrawString("Button", title, onBrush, button, centred);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Font?.Dispose();
            base.Dispose(disposing);
        }
    }
}
