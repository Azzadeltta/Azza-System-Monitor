using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SystemBarIndicator
{
    /// <summary>
    /// The app's icon ("Pulse": a heartbeat line on a dark rounded square) drawn at run time in
    /// an app theme's colours, for the taskbar button, the tray and the menu's header. The same
    /// drawing as docs/make-icon.ps1, which makes the icon file of the exe (always Aurora:
    /// shortcuts and the Start menu show that file, and a running app cannot change it).
    /// </summary>
    internal static class PulseIcon
    {
        // One frame per size Windows asks for at 100..400 % scaling (tray 16..64, taskbar 24..96).
        private static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96 };

        /// <summary>A multi-size icon in the theme's colours. The caller disposes it.</summary>
        public static Icon Create(UiPalette.Theme theme)
        {
            using var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                var frames = new byte[Sizes.Length][];
                for (int i = 0; i < Sizes.Length; i++)
                {
                    using Bitmap bitmap = Render(theme, Sizes[i]);
                    frames[i] = Dib(bitmap);
                }

                w.Write((short)0); w.Write((short)1); w.Write((short)Sizes.Length);
                int offset = 6 + 16 * Sizes.Length;
                for (int i = 0; i < Sizes.Length; i++)
                {
                    w.Write((byte)Sizes[i]); w.Write((byte)Sizes[i]);
                    w.Write((byte)0); w.Write((byte)0);
                    w.Write((short)1); w.Write((short)32);
                    w.Write(frames[i].Length); w.Write(offset);
                    offset += frames[i].Length;
                }
                foreach (byte[] frame in frames)
                    w.Write(frame);
            }
            stream.Position = 0;
            return new Icon(stream);
        }

        private static Bitmap Render(UiPalette.Theme theme, int size)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using Graphics g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            DrawMark(g, theme, size, size <= 32);
            return bitmap;
        }

        // Small sizes get a thicker, wider line and no outline, or they turn to mush.
        private static void DrawMark(Graphics g, UiPalette.Theme theme, float side, bool small)
        {
            float f = side / 256f;
            float inset = small ? 0f : 8f * f;
            var box = new RectangleF(inset, inset, side - 2f * inset, side - 2f * inset);
            Color top = UiPalette.Mix(theme.Card, theme.Border, 0.15f);
            Color bottom = UiPalette.Mix(theme.Window, Color.Black, 0.15f);
            using (GraphicsPath path = Round(box, (small ? 60f : 54f) * f))
            {
                using (var back = new LinearGradientBrush(box, top, bottom, 90f))
                    g.FillPath(back, path);
                if (!small)
                {
                    using var edge = new Pen(UiPalette.Mix(theme.Border, Color.White, 0.15f), Math.Max(1f, 3f * f));
                    g.DrawPath(edge, path);
                }
            }

            float l = small ? 30f : 44f, r = small ? 226f : 212f;
            var pts = new[]
            {
                new PointF(l * f, 142f * f),
                new PointF(88f * f, 142f * f),
                new PointF(110f * f, (small ? 70f : 78f) * f),
                new PointF(140f * f, (small ? 194f : 186f) * f),
                new PointF(162f * f, 122f * f),
                new PointF(r * f, 122f * f)
            };
            // The brush reaches past both ends: at its very edge a gradient brush wraps round
            // and would tip the line with the other colour. Dark accents are lightened so the
            // line stays visible on the dark square.
            var span = new RectangleF((l - 40f) * f, 0, (r - l + 80f) * f, side);
            using var brush = new LinearGradientBrush(span, UiPalette.Legible(theme.Start, 110),
                UiPalette.Legible(theme.End, 110), 0f);
            using var pen = new Pen(brush, (small ? 30f : 18f) * f)
            {
                LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round
            };
            g.DrawLines(pen, pts);
        }

        private static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // A 32-bit icon bitmap: header (height doubled, as the format demands), the pixels
        // bottom-up as BGRA, then an all-zero 1-bit mask (the alpha channel does the masking).
        private static byte[] Dib(Bitmap bitmap)
        {
            int n = bitmap.Width;
            int maskStride = ((n + 31) / 32) * 4;
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(40); w.Write(n); w.Write(n * 2); w.Write((short)1); w.Write((short)32);
            w.Write(0); w.Write(n * n * 4 + maskStride * n); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[n * 4];
                for (int y = n - 1; y >= 0; y--)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    w.Write(row);
                }
            }
            finally { bitmap.UnlockBits(data); }
            w.Write(new byte[maskStride * n]);
            w.Flush();
            return ms.ToArray();
        }
    }
}
