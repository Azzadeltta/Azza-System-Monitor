using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    /// <summary>
    /// The light / dark switch of the settings window: a pill with a sun and a moon, and a
    /// knob in the accent gradient under the one that is active. Click it (or press Space) to
    /// switch.
    /// </summary>
    internal sealed class ThemeToggle : Control
    {
        private bool _light;
        private bool _hover;

        /// <summary>Raised when the user switches — not when <see cref="Light"/> is set in code.</summary>
        public event EventHandler? Toggled;

        public ThemeToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Light
        {
            get => _light;
            set { _light = value; Invalidate(); }
        }

        private void Switch()
        {
            _light = !_light;
            Invalidate();
            Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = DeviceDpi / 96f;
            var pill = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            UiPalette.FillRound(g, _hover ? p.ControlHover : p.Control, pill, pill.Height / 2f);
            UiPalette.StrokeRound(g, Focused && ShowFocusCues ? p.Text : _hover ? p.Accent : p.ControlBorder, pill, pill.Height / 2f);

            // Sun on the left (light), moon on the right (dark); the knob sits under the active one.
            float half = pill.Width / 2f;
            var sunCentre = new PointF(pill.X + half / 2f + 1f * s, pill.Y + pill.Height / 2f);
            var moonCentre = new PointF(pill.Right - half / 2f - 1f * s, pill.Y + pill.Height / 2f);
            PointF active = _light ? sunCentre : moonCentre;
            float knob = pill.Height / 2f - 3f * s;
            UiPalette.FillRoundGradient(g, new RectangleF(active.X - knob, active.Y - knob, knob * 2f, knob * 2f),
                knob, p.Accent, p.Accent2);

            DrawSun(g, sunCentre, s, _light ? p.OnAccent : p.TextDim);
            DrawMoon(g, moonCentre, s, _light ? p.TextDim : p.OnAccent);
        }

        private static void DrawSun(Graphics g, PointF c, float s, Color color)
        {
            using var brush = new SolidBrush(color);
            using var pen = new Pen(color, 1.5f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float core = 3.2f * s;
            g.FillEllipse(brush, c.X - core, c.Y - core, core * 2f, core * 2f);
            for (int i = 0; i < 8; i++)
            {
                double angle = i * Math.PI / 4.0;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                g.DrawLine(pen, c.X + cos * 5.2f * s, c.Y + sin * 5.2f * s, c.X + cos * 7f * s, c.Y + sin * 7f * s);
            }
        }

        // A crescent: a disc with a second, offset disc cut out of it. Drawn on a small bitmap
        // of its own, because cutting out with SourceCopy keeps the edges smooth, whereas a
        // clipping region on the control itself would leave them jagged.
        private static void DrawMoon(Graphics g, PointF c, float s, Color color)
        {
            int size = (int)Math.Ceiling(16f * s);
            using var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics m = Graphics.FromImage(bitmap))
            {
                m.SmoothingMode = SmoothingMode.AntiAlias;
                float r = 6f * s;
                float mid = size / 2f;
                using (var brush = new SolidBrush(color))
                    m.FillEllipse(brush, mid - r, mid - r, r * 2f, r * 2f);
                m.CompositingMode = CompositingMode.SourceCopy;
                using var cut = new SolidBrush(Color.Transparent);
                m.FillEllipse(cut, mid - r + 3.4f * s, mid - r - 2.4f * s, r * 2f, r * 2f);
            }
            g.DrawImage(bitmap, c.X - size / 2f, c.Y - size / 2f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            Focus();
            Switch();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Switch();
                e.Handled = true;
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
