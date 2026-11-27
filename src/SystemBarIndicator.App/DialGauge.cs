using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace SystemBarIndicator
{
    /// <summary>
    /// The round gauge of "Circle graphs" (1.1.0, the owner's pick: "dial with history"): a
    /// thick arc open at the bottom, filled up to the reading in the value's own colour, the
    /// reading large in its middle with the name under it, and a short history line in the
    /// opening. Shared by the settings window's live graphs and the pop-up, so it draws with
    /// Graphics.DrawString only (the pop-up is a layered window with no flat background for
    /// TextRenderer) and leaves the card behind it to the caller.
    /// </summary>
    internal static class DialGauge
    {
        private const float StartAngle = 135f;  // bottom left, clockwise
        private const float Sweep = 270f;

        /// <summary>The names as they fit inside the ring.</summary>
        public static string ShortTitle(string title) => title switch
        {
            "CPU temperature" => "CPU temp",
            "GPU temperature" => "GPU temp",
            "VRAM temperature" => "VRAM temp",
            "Power (CPU + GPU)" => "Power",
            "Network download" => "Net down",
            "Network upload" => "Net up",
            _ => title,
        };

        /// <summary>
        /// A value colour made for the dark bar (bright green, yellow) can be too pale on a
        /// light card: darkened until it reads.
        /// </summary>
        public static Color Readable(Color color, UiPalette p)
        {
            if (UiPalette.Luma(p.Card) < 150)
                return color;
            for (int i = 0; i < 8 && UiPalette.Luma(color) > 135; i++)
                color = UiPalette.Mix(color, Color.Black, 0.12f);
            return color;
        }

        /// <param name="box">The room for the gauge; it is centred in it.</param>
        /// <param name="fraction">How full the arc is, 0 to 1.</param>
        /// <param name="history">Past readings as fractions, oldest first; may be empty.</param>
        /// <param name="alive">False for a sensor that reports nothing: drawn greyed, empty.</param>
        public static void Draw(Graphics g, UiPalette p, RectangleF box, float scale, string title, string reading,
            bool alive, float fraction, ReadOnlySpan<float> history, Color color)
        {
            float diameter = Math.Min(box.Width, box.Height);
            if (diameter < 28f)
                return;

            SmoothingMode smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float thickness = Math.Max(4f * scale, diameter * 0.095f);
            float radius = diameter / 2f - thickness / 2f - 1f;
            float cx = box.X + box.Width / 2f;
            // An arc open at the bottom leaves the lowest seventh of its circle unused: centred
            // on what is actually drawn.
            float cy = box.Y + box.Height / 2f + radius * 0.14f;
            var arc = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
            color = alive ? Readable(color, p) : p.TextDisabled;

            using (var track = new Pen(p.Track, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(track, arc, StartAngle, Sweep);
            fraction = alive ? Math.Clamp(fraction, 0f, 1f) : 0f;
            if (fraction > 0.004f)
            {
                using var fill = new Pen(color, thickness) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(fill, arc, StartAngle, Sweep * fraction);
            }

            using var centred = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };

            // The reading: as large as the inside of the ring allows, a long one a little smaller.
            float inner = radius - thickness / 2f;
            float valueSize = inner * (reading.Length > 6 ? 0.36f : reading.Length > 4 ? 0.44f : 0.56f);
            using (var valueFont = new Font("Segoe UI Semibold", Math.Max(9f, valueSize), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(color))
                g.DrawString(reading, valueFont, ink, new RectangleF(cx - inner, cy - inner * 0.62f, inner * 2f, inner * 0.74f), centred);

            // The name under it.
            float titleSize = Math.Max(9f, inner * 0.24f);
            using (var titleFont = new Font("Segoe UI", titleSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var dim = new SolidBrush(p.TextDim))
                g.DrawString(title, titleFont, dim, new RectangleF(cx - inner, cy + inner * 0.10f, inner * 2f, titleSize * 1.5f), centred);

            // The history, in the opening of the arc.
            if (alive && history.Length >= 2)
            {
                float w = radius * 0.95f, h = radius * 0.30f;
                float left = cx - w / 2f, bottom = cy + radius * 0.92f;
                var points = new PointF[history.Length];
                for (int i = 0; i < history.Length; i++)
                {
                    float v = Math.Clamp(history[i], 0f, 1f);
                    points[i] = new PointF(left + w * i / (history.Length - 1), bottom - v * h);
                }
                using (var baseline = new Pen(Color.FromArgb(120, p.Track), 1f))
                    g.DrawLine(baseline, left, bottom, left + w, bottom);
                using var line = new Pen(color, Math.Max(1.3f, 1.4f * scale)) { LineJoin = LineJoin.Round };
                g.DrawLines(line, points);
            }

            g.SmoothingMode = smoothing;
        }
    }
}
