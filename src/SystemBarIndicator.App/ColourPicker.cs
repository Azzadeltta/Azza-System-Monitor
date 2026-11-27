using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator
{
    /// <summary>
    /// The app's own colour picker (1.1.0), in place of the Windows colour dialog: a colour
    /// wheel (hue around it, strength from the middle outwards), a brightness slider beside it,
    /// a transparency slider under it, the colour as "#AARRGGBB" in a box that also takes a
    /// typed or pasted code, the new colour next to the one it replaces, and the last few
    /// colours picked. Drawn by the form itself from <see cref="UiPalette.Current"/>; only the
    /// HEX box and the three buttons are controls.
    /// </summary>
    internal sealed class ColourPicker : Form
    {
        private const int MaxRecent = 8;

        private readonly TextBox _hex = new();
        private readonly Color _before;
        private readonly bool _allowAlpha;
        private readonly List<string> _recent;
        private readonly string? _fallback;
        private Bitmap? _wheel;
        private double _hue, _saturation, _value = 1.0;   // hue 0..360, the others 0..1
        private int _alpha = 255;
        private bool _syncingHex;

        private enum Drag { None, Wheel, Brightness, Alpha }
        private Drag _drag;

        /// <summary>The picked colour, "#AARRGGBB".</summary>
        [Browsable(false)]
        public string Picked => ColorCodec.ToHex(Current.ToArgb());

        /// <param name="what">What is being coloured, for the title ("CPU icon").</param>
        /// <param name="current">The colour to start from, "#AARRGGBB".</param>
        /// <param name="fallback">The colour "Default" puts back; null hides the button.</param>
        /// <param name="allowAlpha">False for a colour that must stay opaque (the bar background).</param>
        /// <param name="recent">The last colours picked, newest first - shown, not changed here.</param>
        public ColourPicker(string what, string current, string? fallback, bool allowAlpha, IEnumerable<string> recent)
        {
            _allowAlpha = allowAlpha;
            _fallback = fallback;
            _recent = new List<string>(recent);
            if (_recent.Count > MaxRecent)
                _recent.RemoveRange(MaxRecent, _recent.Count - MaxRecent);

            UiPalette p = UiPalette.Current;
            Text = string.IsNullOrEmpty(what) ? "Pick a colour" : "Pick a colour - " + what;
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

            Color start = Color.FromArgb(ColorCodec.ParseOrDefault(current, unchecked((int)0xFFE6E6E6)));
            if (!allowAlpha)
                start = Color.FromArgb(255, start);
            _before = start;
            SetFrom(start);

            _hex.BorderStyle = BorderStyle.None;
            _hex.BackColor = p.Window;
            _hex.ForeColor = p.Text;
            _hex.Font = new Font("Consolas", 11f);
            _hex.MaxLength = 9;
            _hex.CharacterCasing = CharacterCasing.Upper;
            _hex.TextChanged += (s, e) => OnHexTyped();
            Controls.Add(_hex);

            var ok = new ModernButton { Text = "OK", Primary = true };
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            var cancel = new ModernButton { Text = "Cancel" };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var reset = new ModernButton { Text = "Default", Visible = fallback != null };
            reset.Click += (s, e) =>
            {
                Color back = Color.FromArgb(ColorCodec.ParseOrDefault(_fallback, unchecked((int)0xFFE6E6E6)));
                SetFrom(_allowAlpha ? back : Color.FromArgb(255, back));
                ShowHex();
                Invalidate();
            };
            Controls.Add(ok);
            Controls.Add(cancel);
            Controls.Add(reset);
            AcceptButton = ok;
            CancelButton = cancel;

            // Everything is placed in pixels at 100 % and scaled once, here.
            float s = DeviceDpi / 96f;
            ClientSize = new Size(R(470), R(388));
            _hex.Bounds = new Rectangle(R(306), R(138), R(124), R(20));
            reset.Bounds = new Rectangle(R(14), R(344), R(96), R(32));
            cancel.Bounds = new Rectangle(R(252), R(344), R(96), R(32));
            ok.Bounds = new Rectangle(R(360), R(344), R(96), R(32));
            ShowHex();

            int R(float v) => (int)Math.Round(v * s);
        }

        private Color Current
        {
            get
            {
                Color c = FromHsv(_hue, _saturation, _value);
                return Color.FromArgb(_alpha, c);
            }
        }

        private void SetFrom(Color c)
        {
            _alpha = c.A;
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
            _value = max;
            _saturation = max <= 0 ? 0 : delta / max;
            if (delta > 0)
            {
                double hue = max == r ? ((g - b) / delta) % 6 : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
                _hue = (hue * 60 + 360) % 360;
            }
        }

        private static Color FromHsv(double hue, double saturation, double value)
        {
            double c = value * saturation;
            double x = c * (1 - Math.Abs((hue / 60.0) % 2 - 1));
            double m = value - c;
            (double r, double g, double b) = ((int)Math.Floor(hue / 60.0) % 6) switch
            {
                0 => (c, x, 0.0),
                1 => (x, c, 0.0),
                2 => (0.0, c, x),
                3 => (0.0, x, c),
                4 => (x, 0.0, c),
                _ => (c, 0.0, x),
            };
            static int Byte(double v) => Math.Clamp((int)Math.Round(v * 255), 0, 255);
            return Color.FromArgb(Byte(r + m), Byte(g + m), Byte(b + m));
        }

        // --- Geometry, in pixels at this window's DPI ---

        private float S => DeviceDpi / 96f;
        private RectangleF CardBox => new(12 * S, 10 * S, 446 * S, 318 * S);
        private PointF WheelCentre => new(128 * S, 132 * S);
        private float WheelRadius => 96 * S;
        private RectangleF BrightnessBox => new(246 * S, 36 * S, 18 * S, 192 * S);
        private RectangleF AlphaBox => new(32 * S, 286 * S, 404 * S, 16 * S);
        private RectangleF PreviewBox => new(296 * S, 52 * S, 140 * S, 44 * S);
        private RectangleF HexBox => new(296 * S, 132 * S, 140 * S, 30 * S);
        private RectangleF RecentDot(int i) => new((296 + i * 18) * S, 214 * S, 14 * S, 14 * S);

        private Bitmap Wheel()
        {
            int size = (int)Math.Ceiling(WheelRadius * 2) + 2;
            if (_wheel != null && _wheel.Width == size)
                return _wheel;

            _wheel?.Dispose();
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            float radius = WheelRadius, centre = size / 2f;
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            var pixels = new int[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - centre, dy = y - centre;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    if (distance > radius + 1)
                        continue;
                    double hue = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                    Color c = FromHsv(hue, Math.Min(1.0, distance / radius), 1.0);
                    // A soft edge: the last pixel fades out.
                    int alpha = (int)Math.Round(255 * Math.Clamp(radius + 1 - distance, 0, 1));
                    pixels[y * size + x] = Color.FromArgb(alpha, c).ToArgb();
                }
            }
            System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            bitmap.UnlockBits(data);
            return _wheel = bitmap;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            float s = S;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            UiPalette.FillRound(g, p.Card, CardBox, 12 * s);
            UiPalette.StrokeRound(g, p.CardBorder, CardBox, 12 * s);
            using var dim = new SolidBrush(p.TextDim);
            using var ink = new SolidBrush(p.Text);

            // The wheel and where the colour sits on it.
            Bitmap wheel = Wheel();
            PointF c = WheelCentre;
            g.DrawImage(wheel, c.X - wheel.Width / 2f, c.Y - wheel.Height / 2f);
            using (var rim = new Pen(p.CardBorder, 1f))
                g.DrawEllipse(rim, c.X - WheelRadius - 1.5f, c.Y - WheelRadius - 1.5f, WheelRadius * 2 + 3, WheelRadius * 2 + 3);
            double angle = _hue * Math.PI / 180;
            var mark = new PointF(c.X + (float)(Math.Cos(angle) * _saturation * WheelRadius), c.Y + (float)(Math.Sin(angle) * _saturation * WheelRadius));
            DrawRing(g, mark, 7 * s);

            // Brightness: the colour at full brightness on top, black at the bottom.
            RectangleF bright = BrightnessBox;
            using (GraphicsPath shape = UiPalette.RoundRect(bright, 9 * s))
            using (var fill = new LinearGradientBrush(new RectangleF(bright.X, bright.Y - 1, bright.Width, bright.Height + 2),
                       FromHsv(_hue, _saturation, 1.0), Color.Black, LinearGradientMode.Vertical))
            {
                g.FillPath(fill, shape);
                using var edge = new Pen(p.CardBorder);
                g.DrawPath(edge, shape);
            }
            DrawThumb(g, new RectangleF(bright.X - 3 * s, bright.Y + (float)((1 - _value) * bright.Height) - 6 * s, bright.Width + 6 * s, 12 * s));
            g.DrawString("Brightness", Font, dim, bright.X - 22 * s, bright.Bottom + 6 * s);

            // New and before, over a checkerboard so transparency shows.
            RectangleF preview = PreviewBox;
            g.DrawString("New", Font, dim, preview.X, preview.Y - 20 * s);
            g.DrawString("Before", Font, dim, preview.X + preview.Width / 2f + 4 * s, preview.Y - 20 * s);
            Checker(g, preview, 8 * s);
            using (var now = new SolidBrush(Current))
                g.FillRectangle(now, preview.X, preview.Y, preview.Width / 2f, preview.Height);
            using (var was = new SolidBrush(_before))
                g.FillRectangle(was, preview.X + preview.Width / 2f, preview.Y, preview.Width / 2f, preview.Height);
            using (var frame = new Pen(p.CardBorder))
                g.DrawRectangle(frame, preview.X, preview.Y, preview.Width, preview.Height);

            // The HEX box around the text box, ringed in the accent colour while it is typed in.
            g.DrawString("HEX", Font, dim, HexBox.X, HexBox.Y - 20 * s);
            UiPalette.FillRound(g, p.Window, HexBox, 8 * s);
            UiPalette.StrokeRound(g, _hex.Focused ? p.Accent : p.ControlBorder, HexBox, 8 * s, 1.4f * s);
            Color rgb = Current;
            g.DrawString(string.Format(CultureInfo.InvariantCulture, "R {0}    G {1}    B {2}", rgb.R, rgb.G, rgb.B), Font, dim, HexBox.X, HexBox.Bottom + 8 * s);

            if (_recent.Count > 0)
            {
                g.DrawString("Recent", Font, dim, HexBox.X, RecentDot(0).Y - 20 * s);
                for (int i = 0; i < _recent.Count; i++)
                {
                    RectangleF dot = RecentDot(i);
                    using var recent = new SolidBrush(Color.FromArgb(255, Color.FromArgb(ColorCodec.ParseOrDefault(_recent[i], 0))));
                    g.FillEllipse(recent, dot);
                    using var ring = new Pen(p.CardBorder);
                    g.DrawEllipse(ring, dot);
                }
            }

            // Transparency: from see-through on the left to solid on the right.
            RectangleF alpha = AlphaBox;
            using (var off = new SolidBrush(p.TextDisabled))
                g.DrawString("Transparency", Font, _allowAlpha ? dim : off, alpha.X, alpha.Y - 22 * s);
            string percent = (int)Math.Round(_alpha / 2.55) + "%";
            using (var bold = new Font(Font, FontStyle.Bold))
                g.DrawString(percent, bold, _allowAlpha ? ink : dim, alpha.Right - g.MeasureString(percent, bold).Width, alpha.Y - 22 * s);
            using (GraphicsPath shape = UiPalette.RoundRect(alpha, 8 * s))
            {
                GraphicsState state = g.Save();
                g.SetClip(shape, CombineMode.Intersect);
                Checker(g, alpha, 8 * s);
                Color solid = Color.FromArgb(255, Current);
                using var fade = new LinearGradientBrush(new RectangleF(alpha.X - 1, alpha.Y, alpha.Width + 2, alpha.Height),
                    Color.FromArgb(0, solid), solid, LinearGradientMode.Horizontal);
                g.FillRectangle(fade, alpha);
                if (!_allowAlpha)
                {
                    using var veil = new SolidBrush(Color.FromArgb(150, p.Card));
                    g.FillRectangle(veil, alpha);
                }
                g.Restore(state);
                using var edge = new Pen(p.CardBorder);
                g.DrawPath(edge, shape);
            }
            if (_allowAlpha)
                DrawThumb(g, new RectangleF(alpha.X + alpha.Width * _alpha / 255f - 9 * s, alpha.Y - 3 * s, 18 * s, alpha.Height + 6 * s));
        }

        private static void DrawRing(Graphics g, PointF at, float radius)
        {
            using var dark = new Pen(Color.FromArgb(200, 0, 0, 0), radius * 0.45f);
            using var light = new Pen(Color.White, radius * 0.28f);
            g.DrawEllipse(dark, at.X - radius, at.Y - radius, radius * 2, radius * 2);
            g.DrawEllipse(light, at.X - radius, at.Y - radius, radius * 2, radius * 2);
        }

        private static void DrawThumb(Graphics g, RectangleF r)
        {
            using var shadow = new Pen(Color.FromArgb(120, 0, 0, 0));
            g.FillEllipse(Brushes.White, r);
            g.DrawEllipse(shadow, r);
        }

        private static void Checker(Graphics g, RectangleF area, float cell)
        {
            using var light = new SolidBrush(Color.White);
            using var grey = new SolidBrush(Color.FromArgb(190, 190, 190));
            GraphicsState state = g.Save();
            g.SetClip(area, CombineMode.Intersect);
            g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(light, area);
            for (int row = 0; row * cell < area.Height; row++)
            {
                for (int column = row % 2; column * cell < area.Width; column += 2)
                    g.FillRectangle(grey, area.X + column * cell, area.Y + row * cell, cell, cell);
            }
            g.Restore(state);
        }

        // --- Mouse ---

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            for (int i = 0; i < _recent.Count; i++)
            {
                if (RecentDot(i).Contains(e.Location))
                {
                    Color c = Color.FromArgb(ColorCodec.ParseOrDefault(_recent[i], 0));
                    SetFrom(_allowAlpha ? c : Color.FromArgb(255, c));
                    Changed();
                    return;
                }
            }

            PointF centre = WheelCentre;
            float dx = e.X - centre.X, dy = e.Y - centre.Y;
            RectangleF bright = BrightnessBox, alpha = AlphaBox;
            bright.Inflate(6 * S, 6 * S);
            alpha.Inflate(6 * S, 6 * S);
            if (dx * dx + dy * dy <= (WheelRadius + 4 * S) * (WheelRadius + 4 * S))
                _drag = Drag.Wheel;
            else if (bright.Contains(e.Location))
                _drag = Drag.Brightness;
            else if (_allowAlpha && alpha.Contains(e.Location))
                _drag = Drag.Alpha;
            else
                return;

            Capture = true;
            Track(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag != Drag.None)
                Track(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _drag = Drag.None;
            Capture = false;
        }

        private void Track(Point at)
        {
            switch (_drag)
            {
                case Drag.Wheel:
                {
                    PointF centre = WheelCentre;
                    float dx = at.X - centre.X, dy = at.Y - centre.Y;
                    _hue = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                    _saturation = Math.Clamp(Math.Sqrt(dx * dx + dy * dy) / WheelRadius, 0, 1);
                    // Picking on the wheel from black would change nothing visible.
                    if (_value < 0.05)
                        _value = 1.0;
                    break;
                }
                case Drag.Brightness:
                    _value = Math.Clamp(1 - (at.Y - BrightnessBox.Y) / BrightnessBox.Height, 0, 1);
                    break;
                case Drag.Alpha:
                    _alpha = Math.Clamp((int)Math.Round((at.X - AlphaBox.X) / AlphaBox.Width * 255), 0, 255);
                    break;
            }
            Changed();
        }

        private void Changed()
        {
            ShowHex();
            Invalidate();
        }

        // --- The HEX box ---

        private void ShowHex()
        {
            _syncingHex = true;
            try
            {
                _hex.Text = Picked;
            }
            finally
            {
                _syncingHex = false;
            }
        }

        // Six digits are a colour (kept at its transparency), eight a colour with transparency;
        // anything else is still being typed.
        private void OnHexTyped()
        {
            if (_syncingHex)
                return;
            string text = _hex.Text.Trim().TrimStart('#');
            if (text.Length != 6 && text.Length != 8)
                return;
            if (!uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint number))
                return;

            int alpha = text.Length == 8 && _allowAlpha ? (int)(number >> 24) : text.Length == 8 ? 255 : _alpha;
            SetFrom(Color.FromArgb(alpha, (int)((number >> 16) & 0xFF), (int)((number >> 8) & 0xFF), (int)(number & 0xFF)));
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _wheel?.Dispose();
                _hex.Font?.Dispose();
                Font?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
