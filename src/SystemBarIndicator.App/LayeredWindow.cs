using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    /// <summary>
    /// Per-pixel alpha for a borderless window, so the background and the content (text, load
    /// bars, charts) get independent opacities — Form.Opacity is one alpha for the whole window
    /// and cannot do that.
    ///
    /// The window carries WS_EX_LAYERED (add <see cref="WS_EX_LAYERED"/> in CreateParams) and is
    /// presented with UpdateLayeredWindow: WM_PAINT is only the trigger, what the system shows is
    /// the bitmap handed over here, and it composes that bitmap itself — uncovering the window
    /// needs no repaint at all. Form.Opacity and TransparencyKey must stay at their defaults on
    /// such a window: WinForms would then call SetLayeredWindowAttributes, which cannot be mixed
    /// with UpdateLayeredWindow.
    /// </summary>
    internal static class LayeredWindow
    {
        public const int WS_EX_LAYERED = 0x00080000;

        // A pixel with alpha 0 is click-through (hit-testing skips it), and the bar must stay
        // draggable and clickable between its letters even with a fully transparent background.
        // 1/255 is invisible to the eye.
        private const byte MinBackgroundAlpha = 1;

        /// <summary>
        /// Renders one frame at the window's current size and presents it.
        /// </summary>
        /// <param name="form">The layered window; nothing happens before its handle exists.</param>
        /// <param name="reference">
        /// The Graphics of the WM_PAINT being handled. Only its DPI is used: under PerMonitorV2
        /// it follows the monitor the window is on, and drawing at the same DPI keeps every
        /// MeasureString/DrawString result identical to drawing on the window directly.
        /// </param>
        /// <param name="background">Background colour; its own alpha is ignored.</param>
        /// <param name="backgroundOpacity">0..1, independent of the content.</param>
        /// <param name="contentOpacity">0..1, applied to everything <paramref name="drawContent"/> draws.</param>
        /// <param name="drawContent">
        /// Draws the content. SmoothingMode and TextRenderingHint are already set — ClearType where
        /// the content lands on an opaque background, grayscale anti-aliasing otherwise (ClearType
        /// needs an opaque surface to blend against) — and must not be overridden.
        /// </param>
        /// <param name="drawBackground">
        /// Optional: more background on top of the fill (the overlay's chart cards). Drawn opaque
        /// and faded together with the fill, at the background opacity.
        /// </param>
        public static void Present(Form form, Graphics reference, Color background,
            double backgroundOpacity, double contentOpacity, Action<Graphics> drawContent,
            Action<Graphics>? drawBackground = null)
        {
            if (!form.IsHandleCreated)
                return;
            int width = form.Width, height = form.Height;
            if (width <= 0 || height <= 0)
                return;

            byte backgroundAlpha = ToAlpha(backgroundOpacity);
            float content = (float)Math.Clamp(double.IsNaN(contentOpacity) ? 1.0 : contentOpacity, 0.0, 1.0);
            var opaqueBackground = Color.FromArgb(255, background);
            bool opaque = backgroundAlpha == 255;

            using var frame = NewSurface(width, height, reference);
            using (var g = Graphics.FromImage(frame))
            {
                Prepare(g, clearType: opaque);

                // --- Background ---
                if (opaque)
                {
                    g.Clear(opaqueBackground);
                    drawBackground?.Invoke(g);
                }
                else if (drawBackground == null || backgroundAlpha <= 2)
                {
                    // (At 2/255 or less extra background would be invisible anyway, and the
                    // fade below could round the alpha down to 0 — a click-through window.)
                    g.Clear(Color.FromArgb(backgroundAlpha, background));
                }
                else
                {
                    // Fill and extras drawn opaque, then copied in at the background alpha, so
                    // where they overlap the result is that alpha too rather than a double layer.
                    using var backLayer = NewSurface(width, height, reference);
                    using (var bg = Graphics.FromImage(backLayer))
                    {
                        Prepare(bg, clearType: false);
                        bg.Clear(opaqueBackground);
                        drawBackground(bg);
                    }
                    g.CompositingMode = CompositingMode.SourceCopy;
                    DrawFaded(g, backLayer, backgroundAlpha / 255f, width, height);
                    g.CompositingMode = CompositingMode.SourceOver;
                }

                // --- Content ---
                if (opaque && content >= 1f)
                {
                    // Opaque throughout: draw straight on, with ClearType — exactly what an
                    // ordinary window shows.
                    drawContent(g);
                }
                else
                {
                    // The content goes onto its own layer, laid over the background at the
                    // content opacity. Over an opaque background that layer starts as a copy of
                    // the background, so ClearType has something to blend against and fading it
                    // gives exactly "text at x% over the background"; over a translucent one it
                    // starts transparent and the text is anti-aliased in grayscale.
                    using var layer = NewSurface(width, height, reference);
                    using (var lg = Graphics.FromImage(layer))
                    {
                        Prepare(lg, clearType: opaque);
                        if (opaque)
                        {
                            lg.Clear(opaqueBackground);
                            drawBackground?.Invoke(lg);
                        }
                        else
                        {
                            lg.Clear(Color.Transparent);
                        }
                        drawContent(lg);
                    }
                    DrawFaded(g, layer, content, width, height);
                }
            }

            Push(form.Handle, frame, width, height);
        }

        private static void DrawFaded(Graphics g, Bitmap layer, float alpha, int width, int height)
        {
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
            g.DrawImage(layer, new Rectangle(0, 0, width, height),
                0, 0, width, height, GraphicsUnit.Pixel, attributes);
        }

        private static byte ToAlpha(double opacity)
        {
            if (double.IsNaN(opacity))
                return 255;
            int alpha = (int)Math.Round(Math.Clamp(opacity, 0.0, 1.0) * 255);
            return (byte)Math.Max(alpha, MinBackgroundAlpha);
        }

        private static Bitmap NewSurface(int width, int height, Graphics reference)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            bitmap.SetResolution(reference.DpiX, reference.DpiY);
            return bitmap;
        }

        private static void Prepare(Graphics g, bool clearType)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = clearType
                ? TextRenderingHint.ClearTypeGridFit
                : TextRenderingHint.AntiAliasGridFit;
        }

        /// <summary>Hands the frame to the window manager (UpdateLayeredWindow, per-pixel alpha).</summary>
        private static void Push(IntPtr hwnd, Bitmap frame, int width, int height)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmap = IntPtr.Zero;
            IntPtr previous = IntPtr.Zero;
            try
            {
                // Background colour with alpha 0: GetHbitmap then keeps the alpha channel
                // (premultiplied, which is what UpdateLayeredWindow expects).
                bitmap = frame.GetHbitmap(Color.FromArgb(0));
                previous = SelectObject(memoryDc, bitmap);

                var size = new SIZE { cx = width, cy = height };
                var source = new POINT();
                var blend = new BLENDFUNCTION
                {
                    BlendOp = AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = AC_SRC_ALPHA
                };
                // No destination point: the window keeps its position; only size and pixels change.
                UpdateLayeredWindow(hwnd, screenDc, IntPtr.Zero, ref size, memoryDc, ref source,
                    0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (previous != IntPtr.Zero)
                    SelectObject(memoryDc, previous);
                if (bitmap != IntPtr.Zero)
                    DeleteObject(bitmap);
                DeleteDC(memoryDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // --- P/Invoke ---

        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;
        private const int ULW_ALPHA = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst,
            ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
    }
}
