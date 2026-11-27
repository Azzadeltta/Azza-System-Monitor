using System.Collections.Generic;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    // The settings window's own controls. The stock WinForms ones cannot be made to look
    // current — least of all in dark mode, where group boxes keep hard white frames and
    // track bars their Windows 95 ticks — so the few kinds the window needs are drawn here:
    // rounded cards, slim sliders, tick boxes, segmented choices and buttons, in one palette
    // (UiPalette) with a dark and a light variant. They keep the stock controls' member names
    // (Value, Minimum, Checked, SelectedIndex …), so SettingsForm reads as it always did.
    //
    // Every public settable property carries DesignerSerializationVisibility.Hidden: the
    // WinForms analyzer (WFO1000) demands a serialization decision for properties of
    // controls, and these are never used in a designer.

    /// <summary>The colours of the settings window, dark or light.</summary>
    internal sealed class UiPalette
    {
        public Color Window { get; private init; }        // behind the cards
        public Color Card { get; private init; }          // a card's fill — what controls sit on
        public Color CardBorder { get; private init; }
        public Color Text { get; private init; }
        public Color TextDim { get; private init; }       // card titles, secondary text
        public Color TextDisabled { get; private init; }
        // The accent is a pair: filled things (ticked boxes, the primary button, a slider's
        // filled part) run as a gradient from one to the other — teal to violet.
        public Color Accent { get; private init; }
        public Color Accent2 { get; private init; }
        public Color AccentHover { get; private init; }
        public Color OnAccent { get; private init; }      // text and glyphs on the accent colour
        public Color Track { get; private init; }         // the unfilled part of a slider
        public Color Thumb { get; private init; }         // a slider's handle
        public Color Control { get; private init; }       // fill of boxes, buttons, segments
        public Color ControlHover { get; private init; }
        public Color ControlBorder { get; private init; }

        // Deep navy with teal and violet — the look the owner asked for (dark is the default).
        public static readonly UiPalette Dark = new()
        {
            Window = Color.FromArgb(17, 22, 43),
            Card = Color.FromArgb(27, 34, 64),
            CardBorder = Color.FromArgb(48, 59, 104),
            Text = Color.FromArgb(236, 240, 255),
            TextDim = Color.FromArgb(150, 162, 204),
            TextDisabled = Color.FromArgb(92, 103, 143),
            Accent = Color.FromArgb(22, 212, 180),
            Accent2 = Color.FromArgb(124, 92, 255),
            AccentHover = Color.FromArgb(70, 230, 205),
            OnAccent = Color.FromArgb(255, 255, 255),
            Track = Color.FromArgb(56, 68, 114),
            Thumb = Color.FromArgb(232, 236, 255),
            Control = Color.FromArgb(37, 46, 86),
            ControlHover = Color.FromArgb(48, 59, 108),
            ControlBorder = Color.FromArgb(72, 86, 142)
        };

        public static readonly UiPalette Light = new()
        {
            Window = Color.FromArgb(238, 241, 250),
            Card = Color.FromArgb(255, 255, 255),
            CardBorder = Color.FromArgb(214, 220, 240),
            Text = Color.FromArgb(24, 29, 54),
            TextDim = Color.FromArgb(92, 102, 140),
            TextDisabled = Color.FromArgb(160, 168, 196),
            Accent = Color.FromArgb(0, 168, 150),
            Accent2 = Color.FromArgb(108, 76, 240),
            AccentHover = Color.FromArgb(0, 190, 170),
            OnAccent = Color.FromArgb(255, 255, 255),
            Track = Color.FromArgb(198, 205, 230),
            Thumb = Color.FromArgb(255, 255, 255),
            Control = Color.FromArgb(244, 246, 253),
            ControlHover = Color.FromArgb(232, 236, 250),
            ControlBorder = Color.FromArgb(188, 196, 226)
        };

        /// <summary>
        /// The palette in use. Set before the settings window is created; its controls read it
        /// when they paint. (The window is re-created when the mode changes.)
        /// </summary>
        public static UiPalette Current { get; set; } = Dark;

        // --- Themes ---

        /// <summary>
        /// One colour theme as it is written down: the dark window and card, their border, the
        /// two ends of the accent gradient (Start on the left, End on the right) and what is
        /// drawn on top of that gradient. Everything else - text, tracks, control fills, and
        /// the whole light variant - is derived from these (<see cref="For"/>).
        /// </summary>
        public sealed record Theme(string Name, Color Window, Color Card, Color Border, Color Start, Color End, Color OnAccent);

        /// <summary>
        /// Every theme, in the order the picker shows them. The names are what the settings
        /// file stores (AppSettings.AppTheme; Core's AppThemes lists the same names - keep the
        /// two in step). "Aurora" is the original teal-to-violet look and the default; 2 to 6
        /// were taken from the owner's reference images, the rest added.
        /// </summary>
        public static readonly Theme[] Themes =
        {
            new("Aurora", Color.FromArgb(17, 22, 43), Color.FromArgb(27, 34, 64), Color.FromArgb(48, 59, 104), Color.FromArgb(124, 92, 255), Color.FromArgb(22, 212, 180), Color.White),
            // 2.0.0, from the owner's palettes.
            new("Dusk", Color.FromArgb(13, 14, 28), Color.FromArgb(22, 26, 46), Color.FromArgb(39, 46, 71), Color.FromArgb(253, 164, 129), Color.FromArgb(180, 24, 45), Color.White),
            new("Harbour", Color.FromArgb(20, 10, 18), Color.FromArgb(22, 29, 56), Color.FromArgb(39, 51, 89), Color.FromArgb(255, 92, 122), Color.FromArgb(46, 143, 230), Color.White),
            new("Cyberpunk", Color.FromArgb(6, 6, 7), Color.FromArgb(27, 28, 34), Color.FromArgb(45, 47, 58), Color.FromArgb(255, 46, 136), Color.FromArgb(46, 242, 255), Color.FromArgb(6, 6, 7)),
            new("Sunset", Color.FromArgb(18, 12, 52), Color.FromArgb(40, 18, 76), Color.FromArgb(86, 36, 112), Color.FromArgb(234, 34, 100), Color.FromArgb(247, 141, 96), Color.White),
            new("Neon", Color.FromArgb(13, 8, 32), Color.FromArgb(28, 14, 56), Color.FromArgb(72, 36, 116), Color.FromArgb(124, 77, 255), Color.FromArgb(255, 46, 166), Color.White),
            new("Ember", Color.FromArgb(20, 31, 45), Color.FromArgb(33, 52, 72), Color.FromArgb(62, 88, 112), Color.FromArgb(84, 119, 146), Color.FromArgb(255, 78, 42), Color.White),
            new("Crimson", Color.FromArgb(15, 20, 44), Color.FromArgb(40, 22, 58), Color.FromArgb(92, 34, 78), Color.FromArgb(148, 22, 74), Color.FromArgb(255, 38, 86), Color.White),
            new("Solar", Color.FromArgb(34, 8, 40), Color.FromArgb(58, 14, 60), Color.FromArgb(112, 32, 92), Color.FromArgb(235, 91, 0), Color.FromArgb(255, 204, 0), Color.FromArgb(48, 14, 36)),
            new("Ocean", Color.FromArgb(7, 19, 38), Color.FromArgb(13, 33, 60), Color.FromArgb(30, 66, 106), Color.FromArgb(0, 112, 255), Color.FromArgb(0, 224, 255), Color.White),
            new("Emerald", Color.FromArgb(7, 25, 23), Color.FromArgb(13, 41, 37), Color.FromArgb(30, 80, 70), Color.FromArgb(0, 168, 120), Color.FromArgb(176, 236, 84), Color.FromArgb(8, 34, 26)),
            new("Rose Gold", Color.FromArgb(29, 17, 26), Color.FromArgb(47, 27, 40), Color.FromArgb(98, 58, 76), Color.FromArgb(236, 110, 150), Color.FromArgb(246, 198, 132), Color.FromArgb(54, 24, 36)),
            new("Cyber", Color.FromArgb(5, 10, 12), Color.FromArgb(13, 22, 24), Color.FromArgb(30, 62, 58), Color.FromArgb(0, 240, 170), Color.FromArgb(196, 255, 0), Color.FromArgb(6, 26, 20))
        };

        /// <summary>The name of the user's own theme (AppThemes.Custom in Core).</summary>
        public const string CustomName = "Custom";

        /// <summary>
        /// The user's own theme (2.0.0): six colours picked in the "Custom theme" window and
        /// kept in AppSettings.CustomTheme. MainForm.ApplyAppLook puts them here before the
        /// palette is built; until then it is Aurora's colours under the custom name.
        /// </summary>
        public static Theme Custom { get; set; } = new(CustomName, Color.FromArgb(17, 22, 43), Color.FromArgb(27, 34, 64),
            Color.FromArgb(48, 59, 104), Color.FromArgb(124, 92, 255), Color.FromArgb(22, 212, 180), Color.White);

        /// <summary>The theme of that name; the first (Aurora) when there is none.</summary>
        public static Theme ThemeNamed(string? name)
        {
            if (string.Equals(name, CustomName, StringComparison.OrdinalIgnoreCase))
                return Custom;
            foreach (Theme theme in Themes)
            {
                if (string.Equals(theme.Name, name, StringComparison.OrdinalIgnoreCase))
                    return theme;
            }
            return Themes[0];
        }

        /// <summary>
        /// The full palette of a theme, dark or light. Aurora is the two hand-made palettes
        /// above, untouched; the others are worked out from their theme: the dark one from its
        /// own window, card and border, the light one as a near-white window faintly tinted
        /// with the accent, and the accents themselves deepened so that they still show on
        /// white.
        /// </summary>
        public static UiPalette For(string? themeName, bool light)
        {
            Theme theme = ThemeNamed(themeName);
            if (ReferenceEquals(theme, Themes[0]))
                return light ? Light : Dark;

            Color text = Color.FromArgb(238, 240, 250);
            if (!light)
            {
                return new UiPalette
                {
                    Window = theme.Window,
                    Card = theme.Card,
                    CardBorder = theme.Border,
                    Text = text,
                    TextDim = Mix(text, theme.Card, 0.40f),
                    TextDisabled = Mix(text, theme.Card, 0.68f),
                    Accent = theme.End,
                    Accent2 = theme.Start,
                    AccentHover = Mix(theme.End, Color.White, 0.25f),
                    OnAccent = theme.OnAccent,
                    Track = Mix(theme.Border, theme.Card, 0.25f),
                    Thumb = Color.FromArgb(236, 238, 252),
                    Control = Mix(theme.Card, theme.Border, 0.35f),
                    ControlHover = Mix(theme.Card, theme.Border, 0.65f),
                    ControlBorder = Mix(theme.Border, text, 0.18f)
                };
            }

            // Light: bright accents (yellow, peach, lime) wash out on white, so both ends are
            // darkened until they carry; what is drawn on them is then white or dark by how
            // bright the result still is.
            Color start = Deepen(theme.Start);
            Color end = Deepen(theme.End);
            Color mid = Mix(start, end, 0.5f);
            Color ink = Color.FromArgb(24, 28, 50);
            return new UiPalette
            {
                Window = Mix(Color.FromArgb(244, 245, 250), theme.Start, 0.05f),
                Card = Color.White,
                CardBorder = Mix(Color.FromArgb(218, 222, 236), theme.Start, 0.10f),
                Text = ink,
                TextDim = Color.FromArgb(92, 100, 134),
                TextDisabled = Color.FromArgb(164, 170, 194),
                Accent = end,
                Accent2 = start,
                AccentHover = Mix(end, Color.White, 0.18f),
                OnAccent = Luma(mid) > 150 ? ink : Color.White,
                Track = Mix(Color.FromArgb(202, 208, 228), theme.Start, 0.10f),
                Thumb = Color.White,
                Control = Color.FromArgb(244, 246, 252),
                ControlHover = Color.FromArgb(232, 236, 248),
                ControlBorder = Color.FromArgb(190, 198, 224)
            };
        }

        public static Color Mix(Color from, Color to, float amount) => Color.FromArgb(
            (int)Math.Round(from.R + (to.R - from.R) * amount),
            (int)Math.Round(from.G + (to.G - from.G) * amount),
            (int)Math.Round(from.B + (to.B - from.B) * amount));

        /// <summary>Perceived brightness, 0 to 255 (ITU-R BT.601).</summary>
        public static double Luma(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;

        // Darker until it stands out on white: a bright colour by a lot, a deep one hardly.
        private static Color Deepen(Color c)
        {
            double luma = Luma(c);
            float amount = luma > 170 ? 0.38f : luma > 120 ? 0.22f : 0.06f;
            return Mix(c, Color.Black, amount);
        }

        /// <summary>
        /// A colour made bright enough to read as small text on a dark bar: lightened towards
        /// white until its brightness reaches <paramref name="minimum"/>. (The deep end of
        /// some gradients - Crimson's wine, Ember's slate - would otherwise be too dim.)
        /// </summary>
        public static Color Legible(Color c, double minimum = 120)
        {
            for (int i = 0; i < 12 && Luma(c) < minimum; i++)
                c = Mix(c, Color.White, 0.12f);
            return c;
        }

        public static readonly Font TitleFont = new("Segoe UI Semibold", 10.5f);
        public static readonly Font ButtonFont = new("Segoe UI Semibold", 9f);

        /// <summary>A rounded rectangle filled left to right from one colour to another.</summary>
        public static void FillRoundGradient(Graphics g, RectangleF r, float radius, Color from, Color to)
        {
            if (r.Width <= 0f || r.Height <= 0f)
                return;
            using GraphicsPath path = RoundRect(r, radius);
            // One pixel wider on each side: at the very edge a gradient brush wraps round and
            // would paint a sliver of the other colour.
            using var brush = new LinearGradientBrush(
                new RectangleF(r.X - 1f, r.Y, r.Width + 2f, r.Height), from, to, LinearGradientMode.Horizontal);
            g.FillPath(brush, path);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 1f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color fill, RectangleF r, float radius)
        {
            using GraphicsPath path = RoundRect(r, radius);
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
        }

        public static void StrokeRound(Graphics g, Color stroke, RectangleF r, float radius, float width = 1f)
        {
            using GraphicsPath path = RoundRect(r, radius);
            using var pen = new Pen(stroke, width);
            g.DrawPath(pen, path);
        }

        /// <summary>Side of a tick box, in pixels at 100 %.</summary>
        public const float BoxSize = 18f;

        /// <summary>
        /// The one tick box of the window — a rounded square, accent-filled with a check mark
        /// when ticked — shared by <see cref="ModernCheckBox"/> and <see cref="ChoiceGroup"/>
        /// so that every box looks the same.
        /// </summary>
        public static void PaintBox(Graphics g, RectangleF r, float scale, bool isChecked, bool enabled,
            bool hover, bool focus, Color behind)
        {
            UiPalette p = Current;
            float radius = 4f * scale;
            if (isChecked)
            {
                // Ticked: the accent gradient, teal to violet; greyed when disabled.
                if (enabled)
                    FillRoundGradient(g, r, radius, hover ? p.AccentHover : p.Accent, p.Accent2);
                else
                    FillRound(g, p.TextDisabled, r, radius);
                using var pen = new Pen(enabled ? p.OnAccent : behind, 1.8f * scale)
                {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                };
                g.DrawLines(pen, new[]
                {
                    new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f),
                    new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.70f),
                    new PointF(r.X + r.Width * 0.77f, r.Y + r.Height * 0.32f)
                });
            }
            else
            {
                FillRound(g, hover && enabled ? p.ControlHover : p.Control, r, radius);
                StrokeRound(g, enabled ? p.ControlBorder : p.CardBorder,
                    new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), radius);
            }

            if (focus)
                StrokeRound(g, p.Text, new RectangleF(r.X - 0.5f, r.Y - 0.5f, r.Width + 1f, r.Height + 1f), radius + 1f);
        }

        /// <summary>The colour a control sitting on <paramref name="parent"/> must clear itself with.</summary>
        public static Color Behind(Control? parent) => parent is Card ? Current.Card : Current.Window;
    }

    /// <summary>A titled, rounded panel — what a GroupBox was. Children are placed as in one.</summary>
    internal sealed class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Window);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            UiPalette.FillRound(g, p.Card, r, 12f * s);
            UiPalette.StrokeRound(g, p.CardBorder, r, 12f * s);
            TextRenderer.DrawText(g, Text, UiPalette.TitleFont, new Point((int)(12 * s), (int)(4 * s)),
                p.Text, p.Card, TextFormatFlags.NoPrefix);

            // The chevron of a card that folds: pointing down while open, right while folded.
            if (Collapsible)
            {
                using var pen = new Pen(_titleHover ? p.Text : p.TextDim, 1.6f * s)
                {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                };
                float cx = Width - 18f * s, cy = 14f * s, a = 4f * s;
                g.DrawLines(pen, _collapsed
                    ? new[] { new PointF(cx - a / 2f, cy - a), new PointF(cx + a / 2f, cy), new PointF(cx - a / 2f, cy + a) }
                    : new[] { new PointF(cx - a, cy - a / 2f), new PointF(cx, cy + a / 2f), new PointF(cx + a, cy - a / 2f) });
            }

            // The reset mark of a card that has one: a circling arrow, left of the chevron.
            if (Resettable)
            {
                // As small as the chevron beside it and on the same line.
                RectangleF mark = ResetBox;
                float d = 9f * s;
                var circle = new RectangleF(mark.X + (mark.Width - d) / 2f, 14f * s - d / 2f, d, d);
                using var pen = new Pen(_resetHover ? p.Text : p.TextDim, 1.4f * s)
                {
                    StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
                };
                // Clockwise from the upper left, open for a sixth of the way; the arrow head
                // sits on the end, at the lower right.
                g.DrawArc(pen, circle, 150f, 300f);
                double end = (150 + 300) * Math.PI / 180.0;
                var tip = new PointF(circle.X + d / 2f + (float)Math.Cos(end) * d / 2f, circle.Y + d / 2f + (float)Math.Sin(end) * d / 2f);
                float a = 2.6f * s;
                g.DrawLines(pen, new[] { new PointF(tip.X - a, tip.Y - a * 0.2f), tip, new PointF(tip.X + a * 0.3f, tip.Y - a) });
            }
        }

        // --- Reset (2.0.0): a mark in the title strip that puts this card's settings back ---

        private bool _resetHover;

        /// <summary>Raised by a click on the reset mark.</summary>
        public event EventHandler? ResetRequested;

        /// <summary>Whether the card shows the reset mark. Off by default.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Resettable { get; set; }

        private RectangleF ResetBox
        {
            get
            {
                float s = DeviceDpi / 96f;
                return new RectangleF(Width - 46f * s, 5f * s, 18f * s, 18f * s);
            }
        }

        // --- Folding (1.1.0): a click on the title strip folds the card down to its title ---

        private bool _collapsed;
        private bool _titleHover;
        private int _expandedHeight;
        private readonly List<Control> _foldedAway = new();

        /// <summary>Raised after the card was folded or unfolded - its height has changed.</summary>
        public event EventHandler? CollapsedChanged;

        /// <summary>Whether a click on the title folds the card. Off by default (the Setup window).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Collapsible { get; set; }

        private int TitleHeight => (int)Math.Round(28 * DeviceDpi / 96f);

        /// <summary>The card's height while open, whether it is folded now or not.</summary>
        [Browsable(false)]
        public int ExpandedHeight => _collapsed ? _expandedHeight : Height;

        /// <summary>
        /// Folded down to its title. The children are not hidden one by one: a Panel clips
        /// them to its bounds, and they are disabled meanwhile so the keyboard skips them.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Collapsed
        {
            get => _collapsed;
            set
            {
                if (value == _collapsed)
                    return;
                if (value)
                {
                    _expandedHeight = Height;
                    _collapsed = true;
                    Height = TitleHeight;
                }
                else
                {
                    _collapsed = false;
                    Height = _expandedHeight;
                }
                // Only what was visible is hidden, and only that comes back: a child the window
                // keeps hidden for its own reasons must not appear on unfolding.
                if (_collapsed)
                {
                    _foldedAway.Clear();
                    foreach (Control child in Controls)
                    {
                        if (child.Visible)
                        {
                            _foldedAway.Add(child);
                            child.Visible = false;
                        }
                    }
                }
                else
                {
                    foreach (Control child in _foldedAway)
                        child.Visible = true;
                    _foldedAway.Clear();
                }
                Invalidate();
                CollapsedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Resettable && e.Button == MouseButtons.Left && ResetBox.Contains(e.Location))
            {
                ResetRequested?.Invoke(this, EventArgs.Empty);
                return;
            }
            if (Collapsible && e.Button == MouseButtons.Left && e.Y < TitleHeight)
                Collapsed = !Collapsed;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool reset = Resettable && ResetBox.Contains(e.Location);
            bool over = Collapsible && e.Y < TitleHeight && !reset;
            if (over != _titleHover || reset != _resetHover)
            {
                _titleHover = over;
                _resetHover = reset;
                Cursor = over || reset ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_titleHover || _resetHover)
            {
                _titleHover = false;
                _resetHover = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }
    }

    /// <summary>
    /// A slider: a thin track, filled up to a round thumb. Same members as TrackBar. Mouse:
    /// click or drag anywhere on it. Keyboard: arrows (SmallChange), Page Up/Down
    /// (LargeChange), Home, End. The mouse wheel is ignored on purpose — scrolling past a
    /// slider must not change it.
    /// </summary>
    internal sealed class ModernSlider : Control
    {
        private int _minimum;
        private int _maximum = 100;
        private int _value;
        private bool _dragging;
        private bool _hover;

        public event EventHandler? ValueChanged;

        public ModernSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
        }

        // Changing the range clamps the value silently: only a real change of Value — by the
        // user or by the window loading its settings — raises ValueChanged.
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Minimum
        {
            get => _minimum;
            set { _minimum = value; _value = Math.Max(_value, _minimum); Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Maximum
        {
            get => _maximum;
            set { _maximum = value; _value = Math.Min(_value, _maximum); Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, _minimum, Math.Max(_minimum, _maximum));
                if (clamped == _value)
                    return;
                _value = clamped;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SmallChange { get; set; } = 1;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int LargeChange { get; set; } = 10;

        /// <summary>Kept for TrackBar compatibility; this slider draws no ticks.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int TickFrequency { get; set; } = 1;

        private float Scale96 => DeviceDpi / 96f;
        private float ThumbRadius => 11f * Scale96; // the handle plus its halo: the track stays clear of the edges
        private float TrackLeft => ThumbRadius + 1f;
        private float TrackRight => Width - ThumbRadius - 1f;
        // On the line of the label next to it (which sits 6 px lower than the slider's top).
        private float CentreY => 16f * Scale96;

        private float ThumbX
        {
            get
            {
                int range = Math.Max(1, _maximum - _minimum);
                return TrackLeft + (TrackRight - TrackLeft) * (_value - _minimum) / range;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = Scale96;
            float cy = CentreY;
            float thickness = 6f * s;
            float x = ThumbX;
            bool lit = Enabled && (_hover || _dragging);

            var track = new RectangleF(TrackLeft, cy - thickness / 2f, TrackRight - TrackLeft, thickness);
            UiPalette.FillRound(g, Enabled ? p.Track : p.CardBorder, track, thickness / 2f);
            if (x > TrackLeft + 1f)
            {
                // The filled part: violet at the start, running into teal at the handle.
                var filled = new RectangleF(TrackLeft, track.Y, x - TrackLeft, thickness);
                if (Enabled)
                    UiPalette.FillRoundGradient(g, filled, thickness / 2f, p.Accent2, lit ? p.AccentHover : p.Accent);
                else
                    UiPalette.FillRound(g, p.TextDisabled, filled, thickness / 2f);
            }

            // The handle: a light disc with a violet centre, and a soft halo under the mouse.
            float outer = 8f * s;
            float inner = (_dragging ? 3f : 4f) * s;
            if (lit)
            {
                using var halo = new SolidBrush(Color.FromArgb(_dragging ? 70 : 45, p.Accent));
                float h = outer + 3f * s;
                g.FillEllipse(halo, x - h, cy - h, h * 2f, h * 2f);
            }
            using (var disc = new SolidBrush(Enabled ? p.Thumb : p.TextDisabled))
                g.FillEllipse(disc, x - outer, cy - outer, outer * 2f, outer * 2f);
            // An outline, or a white handle would vanish on a white card (light mode).
            using (var edge = new Pen(p.ControlBorder, 1f))
                g.DrawEllipse(edge, x - outer, cy - outer, outer * 2f, outer * 2f);
            if (Focused && ShowFocusCues)
            {
                using var ring = new Pen(p.Accent, 1.5f * s);
                g.DrawEllipse(ring, x - outer - 2f * s, cy - outer - 2f * s, (outer + 2f * s) * 2f, (outer + 2f * s) * 2f);
            }
            using (var dot = new SolidBrush(Enabled ? p.Accent2 : p.Card))
                g.FillEllipse(dot, x - inner, cy - inner, inner * 2f, inner * 2f);
        }

        private void SetFromMouse(int mouseX)
        {
            float span = Math.Max(1f, TrackRight - TrackLeft);
            float t = Math.Clamp((mouseX - TrackLeft) / span, 0f, 1f);
            Value = _minimum + (int)Math.Round(t * (_maximum - _minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            Focus();
            _dragging = true;
            Capture = true;
            SetFromMouse(e.X);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
                SetFromMouse(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging)
                return;
            _dragging = false;
            Capture = false;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        // Without this the arrow keys move the focus to the next control instead.
        protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) switch
        {
            Keys.Left or Keys.Right or Keys.Up or Keys.Down => true,
            _ => base.IsInputKey(keyData)
        };

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value -= SmallChange; e.Handled = true; break;
                case Keys.Right: case Keys.Up: Value += SmallChange; e.Handled = true; break;
                case Keys.PageDown: Value -= LargeChange; e.Handled = true; break;
                case Keys.PageUp: Value += LargeChange; e.Handled = true; break;
                case Keys.Home: Value = _minimum; e.Handled = true; break;
                case Keys.End: Value = _maximum; e.Handled = true; break;
            }
        }
    }

    /// <summary>
    /// A tick box: rounded, filled with the accent colour when ticked. A real CheckBox
    /// underneath — same behaviour, keyboard and accessibility — with its own painting.
    /// </summary>
    internal sealed class ModernCheckBox : CheckBox
    {
        private bool _hover;

        public ModernCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private float Scale96 => DeviceDpi / 96f;
        private float BoxSize => UiPalette.BoxSize * Scale96;

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
            return new Size((int)Math.Ceiling(BoxSize + 8f * Scale96) + text.Width,
                Math.Max((int)Math.Ceiling(BoxSize + 4f * Scale96), text.Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            Color behind = UiPalette.Behind(Parent);
            g.Clear(behind);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = Scale96;
            float box = BoxSize;
            var r = new RectangleF(1f, (Height - box) / 2f, box, box);
            UiPalette.PaintBox(g, r, s, Checked, Enabled, _hover, Focused && ShowFocusCues, behind);

            var textArea = new Rectangle((int)Math.Ceiling(box + 8f * s), 0, Math.Max(0, Width - (int)Math.Ceiling(box + 8f * s)), Height);
            TextRenderer.DrawText(g, Text, Font, textArea, Enabled ? p.Text : p.TextDisabled, behind,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    /// <summary>
    /// A row of tick boxes of which exactly one is ticked — a drop-down or a group of radio
    /// buttons laid open: every choice visible, one click each. The boxes are the same square
    /// ones as <see cref="ModernCheckBox"/> (the owner wants one kind of box in the whole
    /// window, no round radio dots); ticking one unticks the others, and the ticked one
    /// cannot be unticked. Keyboard: left/right.
    /// </summary>
    internal sealed class ChoiceGroup : Control
    {
        private readonly string[] _items;
        private int _selected = -1;
        private int _hover = -1;

        public event EventHandler? SelectedIndexChanged;

        public ChoiceGroup(params string[] items)
        {
            _items = items ?? Array.Empty<string>();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedIndex
        {
            get => _selected;
            set
            {
                int clamped = _items.Length == 0 ? -1 : Math.Clamp(value, 0, _items.Length - 1);
                if (clamped == _selected)
                    return;
                _selected = clamped;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Stack the choices one under the other, each a row of the full width, instead of
        /// side by side.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Vertical { get; set; }

        /// <summary>
        /// For a stacked group whose choices are NOT evenly spaced: the top of each row,
        /// <see cref="RowHeight"/> high (both in pixels at 100 %). Other controls can then sit
        /// in the gaps - the swatches that belong to the choice above them. A click in a gap
        /// chooses nothing.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int[]? RowTops { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int RowHeight { get; set; } = 26;

        // Side by side, each choice takes the room its box and text need, plus a gap to the
        // next one; stacked, each is a row.
        private Rectangle[] ItemBounds()
        {
            float s = DeviceDpi / 96f;
            if (Vertical)
            {
                var rows = new Rectangle[_items.Length];
                if (RowTops != null && RowTops.Length == _items.Length)
                {
                    for (int i = 0; i < rows.Length; i++)
                        rows[i] = new Rectangle(0, (int)Math.Round(RowTops[i] * s), Width, (int)Math.Round(RowHeight * s));
                    return rows;
                }
                int rowHeight = Height / Math.Max(1, _items.Length);
                for (int i = 0; i < rows.Length; i++)
                    rows[i] = new Rectangle(0, i * rowHeight, Width, rowHeight);
                return rows;
            }
            int box = (int)Math.Ceiling(UiPalette.BoxSize * s + 8f * s);
            int gap = (int)Math.Round(16f * s);
            var bounds = new Rectangle[_items.Length];
            int x = 0;
            for (int i = 0; i < _items.Length; i++)
            {
                int text = TextRenderer.MeasureText(_items[i], Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
                bounds[i] = new Rectangle(x, 0, box + text, Height);
                x += box + text + gap;
            }
            return bounds;
        }

        // The whole stretch up to the next choice counts as that choice: no dead gaps to miss.
        private int IndexAt(Point at)
        {
            Rectangle[] bounds = ItemBounds();
            if (Vertical && RowTops != null && RowTops.Length == _items.Length)
            {
                for (int i = 0; i < bounds.Length; i++)
                {
                    if (at.Y >= bounds[i].Top && at.Y < bounds[i].Bottom)
                        return i;
                }
                return -1;
            }
            if (Vertical)
            {
                int rowHeight = Math.Max(1, Height / Math.Max(1, _items.Length));
                return bounds.Length == 0 ? -1 : Math.Clamp(at.Y / rowHeight, 0, bounds.Length - 1);
            }
            int x = at.X;
            for (int i = bounds.Length - 1; i >= 0; i--)
            {
                if (x >= bounds[i].Left)
                    return i;
            }
            return bounds.Length > 0 ? 0 : -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            Color behind = UiPalette.Behind(Parent);
            g.Clear(behind);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = DeviceDpi / 96f;
            float box = UiPalette.BoxSize * s;
            Rectangle[] bounds = ItemBounds();
            for (int i = 0; i < _items.Length; i++)
            {
                Rectangle r = bounds[i];
                var boxRect = new RectangleF(r.X + 1f, r.Y + (r.Height - box) / 2f, box, box);
                UiPalette.PaintBox(g, boxRect, s, i == _selected, Enabled, i == _hover,
                    Focused && ShowFocusCues && i == Math.Max(0, _selected), behind);

                int textX = r.X + (int)Math.Ceiling(box + 8f * s);
                TextRenderer.DrawText(g, _items[i], Font, new Rectangle(textX, r.Y, Math.Max(0, r.Right - textX), r.Height),
                    Enabled ? p.Text : p.TextDisabled, behind,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            Focus();
            int index = IndexAt(e.Location);
            if (index >= 0)
                SelectedIndex = index;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int over = IndexAt(e.Location);
            if (over != _hover) { _hover = over; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) switch
        {
            Keys.Left or Keys.Right or Keys.Up or Keys.Down => true,
            _ => base.IsInputKey(keyData)
        };

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode is Keys.Left or Keys.Up) { SelectedIndex = Math.Max(0, _selected - 1); e.Handled = true; }
            else if (e.KeyCode is Keys.Right or Keys.Down) { SelectedIndex = _selected + 1; e.Handled = true; }
        }
    }

    /// <summary>
    /// A pill-shaped button; <see cref="Primary"/> fills it with the accent gradient, and
    /// <see cref="Swatch"/> turns it into a colour sample. Not derived from Button: in dark
    /// mode WinForms hands standard buttons to Windows to draw, and OnPaint is never called.
    /// It implements IButtonControl itself, so it still works as a form's Accept/Cancel button.
    /// </summary>
    internal sealed class ModernButton : Control, IButtonControl
    {
        private bool _hover;
        private bool _down;
        private bool _default;
        private Color? _swatch;

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Primary { get; set; }

        /// <summary>A ring in the text colour round the button: "this is the chosen one".</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Ringed { get; set; }

        /// <summary>A colour to show instead of a caption (the background-colour picker).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color? Swatch
        {
            get => _swatch;
            set { _swatch = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DialogResult DialogResult { get; set; }

        public void NotifyDefault(bool value) { _default = value; Invalidate(); }

        public void PerformClick()
        {
            if (Enabled && Visible)
                OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = DeviceDpi / 96f;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = _swatch.HasValue ? 7f * s : r.Height / 2f;
            bool lit = Enabled && (_hover || _down);

            if (_swatch.HasValue)
            {
                // A frame in the control colour around the sample itself.
                UiPalette.FillRound(g, lit ? p.ControlHover : p.Control, r, radius);
                UiPalette.StrokeRound(g, Focused && ShowFocusCues ? p.Text : p.ControlBorder, r, radius);
                var sample = new RectangleF(r.X + 4f * s, r.Y + 4f * s, r.Width - 8f * s, r.Height - 8f * s);
                UiPalette.FillRound(g, Enabled ? _swatch.Value : Color.FromArgb(90, _swatch.Value), sample, radius - 3f * s);
                UiPalette.StrokeRound(g, p.ControlBorder, sample, radius - 3f * s);
                return;
            }

            Color text;
            if (Primary && Enabled)
            {
                UiPalette.FillRoundGradient(g, r, radius,
                    _down ? p.Accent2 : p.Accent, lit && !_down ? p.AccentHover : p.Accent2);
                text = p.OnAccent;
            }
            else
            {
                UiPalette.FillRound(g, _down ? p.Card : lit ? p.ControlHover : p.Control, r, radius);
                UiPalette.StrokeRound(g, !Enabled ? p.CardBorder : lit || _default ? p.Accent : p.ControlBorder, r, radius);
                text = Enabled ? p.Text : p.TextDisabled;
            }
            if (Focused && ShowFocusCues)
                UiPalette.StrokeRound(g, p.Text, new RectangleF(r.X + 2f, r.Y + 2f, r.Width - 4f, r.Height - 4f), radius - 2f);

            // DrawString, not TextRenderer: the latter needs one flat background colour, and
            // this caption sits on a gradient.
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var brush = new SolidBrush(text);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            };
            g.DrawString(Text, Primary ? UiPalette.ButtonFont : Font, brush, new RectangleF(0, 0, Width, Height), format);

            // The trim of the chosen one, like the ring round the chosen theme swatch.
            if (Ringed)
            {
                float line = 1.8f * DeviceDpi / 96f;
                UiPalette.StrokeRound(g, p.Text, new RectangleF(line / 2f, line / 2f, Width - line, Height - line), Height / 2f, line);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); _down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                PerformClick();
                e.Handled = true;
            }
        }
    }

    /// <summary>
    /// A whole number with a minus and a plus (was NumericUpDown, and keeps its member names):
    /// a pill with the value in the middle, which can also be typed - Enter or leaving the box
    /// applies it. Up / Down step it too. No mouse wheel, like the sliders.
    /// </summary>
    internal sealed class ModernNumberBox : Control
    {
        private readonly TextBox _text = new();
        private decimal _value;
        private decimal _minimum;
        private decimal _maximum = 100;
        private int _hover; // -1 minus, +1 plus, 0 neither

        public event EventHandler? ValueChanged;

        public ModernNumberBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UiPalette p = UiPalette.Current;
            _text.BorderStyle = BorderStyle.None;
            _text.TextAlign = HorizontalAlignment.Center;
            _text.BackColor = p.Control;
            _text.ForeColor = p.Text;
            _text.MaxLength = 6;
            _text.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            _text.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Commit(); e.Handled = e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Up) { Commit(); Step(+1); e.Handled = true; }
                else if (e.KeyCode == Keys.Down) { Commit(); Step(-1); e.Handled = true; }
            };
            _text.LostFocus += (s, e) => Commit();
            Controls.Add(_text);
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public decimal Minimum { get => _minimum; set { _minimum = value; Value = _value; } }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public decimal Maximum { get => _maximum; set { _maximum = value; Value = _value; } }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public decimal Increment { get; set; } = 1;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public decimal Value
        {
            get => _value;
            set
            {
                decimal next = Math.Round(Math.Clamp(value, _minimum, Math.Max(_minimum, _maximum)));
                bool changed = next != _value;
                _value = next;
                _text.Text = next.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                if (changed)
                    ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private int Side => Height; // the width of the minus and of the plus zone

        private void Commit()
        {
            Value = decimal.TryParse(_text.Text, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out decimal typed) ? typed : _value;
        }

        // To the next multiple of the increment, so 760 goes to 800 and then on in whole steps.
        private void Step(int direction)
        {
            if (Increment <= 0)
                return;
            decimal steps = _value / Increment;
            Value = (direction > 0 ? Math.Floor(steps) + 1 : Math.Ceiling(steps) - 1) * Increment;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int h = _text.PreferredHeight;
            _text.Bounds = new Rectangle(Side, (Height - h) / 2, Math.Max(10, Width - 2 * Side), h);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _text.ForeColor = Enabled ? UiPalette.Current.Text : UiPalette.Current.TextDisabled;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = box.Height / 2f;
            UiPalette.FillRound(g, p.Control, box, radius);
            if (_hover != 0 && Enabled)
            {
                // The half under the mouse, clipped to the pill.
                using GraphicsPath pill = RoundPath(box, radius);
                Region? before = g.Clip;
                g.SetClip(pill);
                using var lit = new SolidBrush(p.ControlHover);
                g.FillRectangle(lit, _hover < 0 ? 0 : Width - Side, 0, Side, Height);
                g.Clip = before;
            }
            UiPalette.StrokeRound(g, _text.Focused ? p.Accent : p.ControlBorder, box, radius);

            using var pen = new Pen(Enabled ? p.Accent : p.TextDisabled, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float cy = Height / 2f, arm = 4f;
            float minus = Side / 2f + 1f, plus = Width - Side / 2f - 1f;
            g.DrawLine(pen, minus - arm, cy, minus + arm, cy);
            g.DrawLine(pen, plus - arm, cy, plus + arm, cy);
            g.DrawLine(pen, plus, cy - arm, plus, cy + arm);
        }

        private static GraphicsPath RoundPath(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private int ZoneAt(int x) => x < Side ? -1 : x >= Width - Side ? +1 : 0;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int zone = ZoneAt(e.X);
            if (zone != _hover) { _hover = zone; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = 0; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int zone = ZoneAt(e.X);
            if (e.Button != MouseButtons.Left || zone == 0)
                return;
            Commit();
            Step(zone);
        }
    }

    /// <summary>
    /// A colour shown, not chosen: a flat rounded sample with no outline, no hover and no
    /// click - unlike a <see cref="ModernButton"/> swatch, which looks and acts like a button.
    /// </summary>
    internal sealed class ColourChip : Control
    {
        private Color _colour = Color.Gray;

        public ColourChip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color Colour
        {
            get => _colour;
            set { _colour = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            // Smaller than a swatch button and without its frame: it reads as a sample.
            var r = new RectangleF(4f * s, 4f * s, Width - 8f * s, Height - 8f * s);
            UiPalette.FillRound(g, _colour, r, r.Height / 2f);
        }
    }
}
