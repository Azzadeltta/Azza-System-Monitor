using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    /// <summary>The small line icon drawn in front of a menu item (ModernMenu).</summary>
    internal enum MenuGlyph
    {
        None,
        Graphs,
        Taskbar,
        Settings,
        Reset,
        Exit
    }

    /// <summary>
    /// The look of the right-click / tray menu, in the settings window's palette: a rounded
    /// navy panel with the app's name on top, a line icon per item, and on the item under the
    /// mouse a soft highlight with the accent gradient as a bar at its left edge.
    ///
    /// Still an ordinary ContextMenuStrip — keyboard, accessibility and the tray icon's
    /// handling of it are untouched; only the painting and the item sizes are ours.
    /// </summary>
    internal static class ModernMenu
    {
        private const int ItemWidth = 236;
        private const int ItemHeight = 34;
        // The icon column: every item's line icon is drawn in this 16 px box, and the app icon
        // in the header sits in the very same box - one column down the whole menu. (The item
        // icons keep this size: the owner liked them as they were; it is the header icon that
        // was moved to match them.)
        private const int IconLeft = 14;
        private const int IconSize = 16;

        /// <summary>Applies the look to a menu. Call once, after the menu is created.</summary>
        public static void Style(ContextMenuStrip menu, Image? appIcon, string appName)
        {
            menu.Renderer = new Renderer();
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = false;
            menu.Padding = new Padding(6, 6, 6, 6);
            // A drop-down menu sizes its items to the widest text, whatever Size they were given:
            // the menu itself is what holds the width.
            menu.MinimumSize = new Size(ItemWidth + 12, 0);
            menu.Font = SystemFonts.MessageBoxFont ?? menu.Font;
            // Rounded corners for the pop-up window itself (Windows 11; ignored before).
            menu.Opened += (s, e) => RoundCorners(menu.Handle);

            // A menu item like the others, only disabled - not a ToolStripLabel: a drop-down menu
            // lays labels out further to the right than its items, which put the app icon out of
            // line with the item icons below it. Disabled, it cannot be highlighted or clicked.
            var header = new ToolStripMenuItem(appName)
            {
                Enabled = false,
                AutoSize = false,
                Size = new Size(ItemWidth, ItemHeight + 2),
                Image = appIcon,
                Tag = HeaderTag
            };
            menu.Items.Insert(0, header);
            menu.Items.Insert(1, new ToolStripSeparator());
        }

        /// <summary>Adds an item in the menu's size, with its icon.</summary>
        public static ToolStripMenuItem Add(ContextMenuStrip menu, string text, MenuGlyph glyph, EventHandler onClick)
        {
            var item = new ToolStripMenuItem(text, null, onClick)
            {
                AutoSize = false,
                Size = new Size(ItemWidth, ItemHeight),
                Tag = glyph
            };
            menu.Items.Add(item);
            return item;
        }

        private static readonly object HeaderTag = new();

        private static void RoundCorners(IntPtr handle)
        {
            try
            {
                int round = 2; // DWMWCP_ROUND
                _ = DwmSetWindowAttribute(handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // Square corners, then.
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private sealed class Renderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var back = new SolidBrush(UiPalette.Current.Card);
                e.Graphics.FillRectangle(back, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using var pen = new Pen(UiPalette.Current.CardBorder);
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using var pen = new Pen(UiPalette.Current.CardBorder);
                int y = e.Item.Height / 2;
                e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected || !e.Item.Enabled)
                    return;
                UiPalette p = UiPalette.Current;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new RectangleF(0.5f, 0.5f, e.Item.Width - 1f, e.Item.Height - 1f);
                UiPalette.FillRound(g, p.ControlHover, r, 7f);
                UiPalette.FillRoundGradient(g, new RectangleF(1f, 7f, 4f, e.Item.Height - 14f), 2f, p.Accent2, p.Accent);
            }

            // Text, and what stands in front of it: the app's icon for the header, the line
            // icon for an item.
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                UiPalette p = UiPalette.Current;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                ToolStripItem item = e.Item;
                bool header = ReferenceEquals(item.Tag, HeaderTag);
                bool lit = item.Selected && item.Enabled && !header;
                Color back = lit ? p.ControlHover : p.Card;

                if (header)
                {
                    if (item.Image != null)
                        g.DrawImage(item.Image, new Rectangle(IconLeft, (item.Height - IconSize) / 2, IconSize, IconSize));
                }
                else if (item.Tag is MenuGlyph glyph)
                {
                    // Always in the accent gradient (violet to teal), a little brighter under the
                    // mouse: the icons carry the colour, the text stays plain.
                    DrawGlyph(g, glyph, IconLeft, (item.Height - IconSize) / 2, p.Accent2, lit ? p.AccentHover : p.Accent);
                }

                var text = new Rectangle(IconLeft + IconSize + 10, 0, item.Width - (IconLeft + IconSize + 18), item.Height);
                TextRenderer.DrawText(g, item.Text, header ? UiPalette.ButtonFont : item.Font, text,
                    header ? p.TextDim : item.Enabled ? p.Text : p.TextDisabled, back,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }

            // The header's own image is drawn with its text, above; nothing else has one.
            protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
            {
            }

            // 16 x 16 line icons, drawn rather than loaded so they take the palette's colours.
            private static void DrawGlyph(Graphics g, MenuGlyph glyph, float x, float y, Color from, Color to)
            {
                // The brush reaches a little past the icon: at its very edge a gradient wraps round.
                using var brush = new LinearGradientBrush(new RectangleF(x - 2, y - 2, 20, 20), from, to, LinearGradientMode.Horizontal);
                using var pen = new Pen(brush, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                switch (glyph)
                {
                    case MenuGlyph.Graphs: // a rising line chart
                        g.DrawLines(pen, new[]
                        {
                            new PointF(x + 1, y + 13), new PointF(x + 6, y + 6),
                            new PointF(x + 10, y + 10), new PointF(x + 15, y + 2)
                        });
                        break;
                    case MenuGlyph.Taskbar: // a screen with a taskbar along its bottom
                        g.DrawRectangle(pen, x + 1, y + 3, 14, 10);
                        g.DrawLine(pen, x + 1, y + 10, x + 15, y + 10);
                        break;
                    case MenuGlyph.Settings: // two sliders
                        g.DrawLine(pen, x + 1, y + 5, x + 15, y + 5);
                        g.DrawLine(pen, x + 1, y + 11, x + 15, y + 11);
                        g.FillEllipse(brush, x + 8.5f, y + 2.5f, 5, 5);
                        g.FillEllipse(brush, x + 2.5f, y + 8.5f, 5, 5);
                        break;
                    case MenuGlyph.Reset: // an arrow going round
                        g.DrawArc(pen, x + 2, y + 2, 12, 12, 40, 280);
                        g.DrawLines(pen, new[]
                        {
                            new PointF(x + 9.5f, y + 2.5f), new PointF(x + 14, y + 3.5f), new PointF(x + 13, y + 8)
                        });
                        break;
                    case MenuGlyph.Exit: // a cross
                        g.DrawLine(pen, x + 3, y + 3, x + 13, y + 13);
                        g.DrawLine(pen, x + 13, y + 3, x + 3, y + 13);
                        break;
                }
            }
        }
    }
}
