using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;
using SystemBarIndicator.Models;
using SystemBarIndicator.Util;

namespace SystemBarIndicator
{
    /// <summary>
    /// The history charts inside the settings window: one card per value, two to a row,
    /// drawn in the window's own palette (the line runs in the accent gradient, violet to
    /// teal, over a soft fill). The rows pair what belongs together — a load with its
    /// temperature, read with write, download with upload — in the order CPU, GPU, VRAM,
    /// RAM + power, disk, network. Not the pop-up <see cref="GraphOverlay"/>'s list: no FPS
    /// (it has nothing to say while the settings window is in front), and disk is split
    /// into read and write. It owns no data and no timer: the settings window hands it the
    /// history and repaints it.
    /// </summary>
    internal sealed class LiveGraphs : Control
    {
        private const int CellGap = 8;

        private readonly Func<List<DataPoint>> _points;
        private readonly Func<SensorData> _current;
        private readonly Func<AppSettings> _settings;
        private readonly Func<(string? Cpu, string? Gpu, string? Memory)> _detect;
        // Asked for again every so often rather than on every repaint: the models do not
        // change, except that the graphics card disappears with its sensors switched off.
        private Hardware _hardware;
        private int _paintsUntilDetect;

        /// <summary>The colour of a value on the bar, by its chart's title - for the gauges.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<string, SensorData, Color>? ColourOf { get; set; }

        // What one chart shows. Format gets the live reading and the settings (units).
        private sealed record Spec(string Title, Func<DataPoint, float> Value,
            Func<SensorData, AppSettings, string> Format, float MinimumScale, bool OnlyIfPositive,
            Func<AppSettings, bool> Enabled, Func<Hardware, string?>? Detail = null);

        // The models detected on this PC (MainForm.DetectedHardware); any of them may be null.
        private readonly record struct Hardware(string? Cpu, string? Gpu, string? Memory);

        // One row: its left and its right chart. A row is shown when either is switched on;
        // one that is off leaves its half empty, so a pair always keeps its sides.
        private static readonly (Spec Left, Spec Right)[] Rows =
        {
            (new("CPU", p => p.CpuUsage, (d, s) => Formatting.FormatPercent(d.CpuUsage), 100, false, s => s.ShowCpu, h => h.Cpu),
             new("CPU temperature", p => p.CpuTemperature, (d, s) => Formatting.FormatTemperature(d.CpuTemperature, s.UseFahrenheit), 100, true, s => s.ShowCpuTemp)),
            // An idle card really is at 0 %: its load is never "n/a" just for being zero.
            (new("GPU", p => p.GpuUsage, (d, s) => Formatting.FormatPercent(d.GpuUsage), 100, false, s => s.ShowGpu && s.ReadGpuSensors, h => h.Gpu),
             new("GPU temperature", p => p.GpuTemperature, (d, s) => Formatting.FormatTemperature(d.GpuTemperature, s.UseFahrenheit), 100, true, s => s.ShowGpuTemp && s.ReadGpuSensors)),
            (new("VRAM", p => p.GpuVramUsage, (d, s) => s.VramAsGigabytes ? Formatting.FormatGigabytesFromMegabytes(d.GpuMemoryUsed, s.DecimalComma) : Formatting.FormatPercent(d.GpuVramUsage), 100, true, s => s.ShowGpuVramUsage && s.ReadGpuSensors),
             new("VRAM temperature", p => p.GpuVramTemperature, (d, s) => Formatting.FormatTemperature(d.GpuVramTemperature, s.UseFahrenheit), 100, true, s => s.ShowGpuVramTemp && s.ReadGpuSensors)),
            (new("RAM", p => p.RamUsage, (d, s) => s.RamAsGigabytes
                    ? Formatting.FormatGigabytes(d.RamUsed, s.DecimalComma)
                    : Formatting.FormatPercent(d.RamUsage), 100, false, s => s.ShowRam, h => h.Memory),
             new("Power (CPU + GPU)", p => p.PowerWatts, (d, s) => Formatting.FormatWatts(d.PowerWatts), 200, true, s => s.ShowPower)),
            (new("Disk read", p => p.DiskRead, (d, s) => Formatting.FormatDiskRate(d.DiskRead, s.DecimalComma), 8, false, s => s.ShowDisk),
             new("Disk write", p => p.DiskWrite, (d, s) => Formatting.FormatDiskRate(d.DiskWrite, s.DecimalComma), 8, false, s => s.ShowDisk)),
            (new("Network download", p => p.NetDown, (d, s) => Formatting.FormatNetworkRate(d.NetDown, s.DecimalComma), 64, false, s => s.ShowNetwork),
             new("Network upload", p => p.NetUp, (d, s) => Formatting.FormatNetworkRate(d.NetUp, s.DecimalComma), 64, false, s => s.ShowNetwork))
        };

        public LiveGraphs(Func<List<DataPoint>> points, Func<SensorData> current, Func<AppSettings> settings,
            Func<(string? Cpu, string? Gpu, string? Memory)> hardware)
        {
            _points = points;
            _current = current;
            _settings = settings;
            _detect = hardware;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>How many rows these settings show (at least one, so the card is never empty).</summary>
        public static int RowCount(AppSettings settings)
        {
            int rows = 0;
            foreach (var (left, right) in Rows)
            {
                if (left.Enabled(settings) || right.Enabled(settings))
                    rows++;
            }
            return Math.Max(rows, 1);
        }

        /// <summary>The height a grid of <paramref name="rows"/> rows needs.</summary>
        public static int HeightFor(int rows, int cellHeight) => rows * (cellHeight + CellGap) - CellGap;

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            Color behind = UiPalette.Behind(Parent);
            g.Clear(behind);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            AppSettings settings = _settings();
            SensorData now = _current();
            List<DataPoint> data = _points();
            if (--_paintsUntilDetect < 0)
            {
                var (cpu, gpu, memory) = _detect();
                _hardware = new Hardware(cpu, gpu, memory);
                _paintsUntilDetect = 20; // about ten seconds at two repaints a second
            }

            var shown = new List<(Spec Left, Spec Right)>(Rows.Length);
            foreach (var row in Rows)
            {
                if (row.Left.Enabled(settings) || row.Right.Enabled(settings))
                    shown.Add(row);
            }
            if (shown.Count == 0)
            {
                TextRenderer.DrawText(g, "No values are switched on.", Font, ClientRectangle, p.TextDim, behind,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            if (settings.LiveGraphsAsCircles)
            {
                DrawGauges(g, p, shown, data, now, settings);
                return;
            }

            // The control keeps the height it was given when the window opened; if values are
            // switched on or off meanwhile, the rows share that height.
            float cellW = (Width - CellGap) / 2f;
            float cellH = (Height - (shown.Count - 1) * CellGap) / (float)shown.Count;
            for (int i = 0; i < shown.Count; i++)
            {
                float y = i * (cellH + CellGap);
                bool left = shown[i].Left.Enabled(settings), right = shown[i].Right.Enabled(settings);
                // A chart whose partner is switched off takes the whole row (2.0.0), as in the
                // pop-up - no empty half beside it.
                if (left != right)
                    DrawChart(g, p, left ? shown[i].Left : shown[i].Right, new RectangleF(0, y, Width, cellH), data, now, settings);
                else
                {
                    DrawChart(g, p, shown[i].Left, new RectangleF(0, y, cellW, cellH), data, now, settings);
                    DrawChart(g, p, shown[i].Right, new RectangleF(cellW + CellGap, y, cellW, cellH), data, now, settings);
                }
            }
        }

        // "Circle graphs" (1.1.0): every value that is switched on as a round gauge, in one row,
        // or in two when there are more than six - in the same order as the charts.
        private void DrawGauges(Graphics g, UiPalette p, List<(Spec Left, Spec Right)> shown, List<DataPoint> data,
            SensorData now, AppSettings settings)
        {
            var specs = new List<Spec>();
            foreach (var (left, right) in shown)
            {
                if (left.Enabled(settings))
                    specs.Add(left);
                if (right.Enabled(settings))
                    specs.Add(right);
            }

            int rows = specs.Count > 6 ? 2 : 1;
            int columns = (specs.Count + rows - 1) / rows;
            float cellW = (Width - (columns - 1) * CellGap) / (float)columns;
            float cellH = (Height - (rows - 1) * CellGap) / (float)rows;
            for (int i = 0; i < specs.Count; i++)
            {
                var cell = new RectangleF((i % columns) * (cellW + CellGap), (i / columns) * (cellH + CellGap), cellW, cellH);
                DrawGauge(g, p, specs[i], cell, data, now, settings);
            }
        }

        // One gauge (DialGauge): full = 100 for loads and temperatures, the highest reading on
        // record for the rest (the charts' own scale); its colour is the value's on the bar.
        private void DrawGauge(Graphics g, UiPalette p, Spec spec, RectangleF cell, List<DataPoint> data,
            SensorData now, AppSettings settings)
        {
            float s = DeviceDpi / 96f;
            // Hardly a box at all (the owner's wish): a faint tint of the card, no outline.
            var frame = new RectangleF(cell.X + 0.5f, cell.Y + 0.5f, cell.Width - 1f, cell.Height - 1f);
            UiPalette.FillRound(g, UiPalette.Mix(UiPalette.Behind(Parent), p.Control, 0.22f), frame, 10f * s);

            bool alive = !spec.OnlyIfPositive;
            for (int i = data.Count - 1; !alive && i >= Math.Max(0, data.Count - 10); i--)
                alive = spec.Value(data[i]) > 0f;

            float max = spec.MinimumScale;
            foreach (DataPoint point in data)
                max = Math.Max(max, spec.Value(point));
            max = Math.Max(max, 1f);

            int count = Math.Min(data.Count, 60);
            Span<float> history = stackalloc float[count];
            for (int i = 0; i < count; i++)
                history[i] = spec.Value(data[data.Count - count + i]) / max;
            float fraction = count > 0 ? history[count - 1] : 0f;

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var box = new RectangleF(cell.X + 6f * s, cell.Y + 6f * s, cell.Width - 12f * s, cell.Height - 12f * s);
            DialGauge.Draw(g, p, box, s, DialGauge.ShortTitle(spec.Title), alive ? spec.Format(now, settings) : "n/a",
                alive, fraction, history, ColourOf?.Invoke(spec.Title, now) ?? p.Accent);
        }

        private void DrawChart(Graphics g, UiPalette p, Spec spec, RectangleF cell, List<DataPoint> data,
            SensorData now, AppSettings settings)
        {
            float s = DeviceDpi / 96f;
            var frame = new RectangleF(cell.X + 0.5f, cell.Y + 0.5f, cell.Width - 1f, cell.Height - 1f);
            UiPalette.FillRound(g, p.Control, frame, 8f * s);
            UiPalette.StrokeRound(g, p.CardBorder, frame, 8f * s);

            // A value that needs a sensor and has shown nothing lately: say so instead of
            // drawing a flat line that looks like a real zero.
            bool alive = !spec.OnlyIfPositive;
            for (int i = data.Count - 1; !alive && i >= Math.Max(0, data.Count - 10); i--)
                alive = spec.Value(data[i]) > 0f;

            var header = Rectangle.Round(new RectangleF(cell.X + 8f * s, cell.Y + 3f * s, cell.Width - 16f * s, 18f * s));
            const TextFormatFlags Line = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            string reading = alive ? spec.Format(now, settings) : "n/a";
            TextRenderer.DrawText(g, spec.Title, Font, header, p.TextDim, p.Control, Line | TextFormatFlags.Left);
            TextRenderer.DrawText(g, reading, UiPalette.ButtonFont, header,
                alive ? p.Text : p.TextDisabled, p.Control, Line | TextFormatFlags.Right);

            // The detected model after the title ("CPU  AMD Ryzen 5 7600"), in the accent
            // colour, cut short with an ellipsis rather than running into the value.
            string? detail = spec.Detail?.Invoke(_hardware);
            if (!string.IsNullOrEmpty(detail))
            {
                int titleWidth = TextRenderer.MeasureText(g, spec.Title, Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
                int valueWidth = TextRenderer.MeasureText(g, reading, UiPalette.ButtonFont, Size.Empty, TextFormatFlags.NoPrefix).Width;
                int left = header.Left + titleWidth + (int)(4f * s);
                int room = header.Right - valueWidth - (int)(8f * s) - left;
                if (room > 24f * s)
                {
                    TextRenderer.DrawText(g, detail, Font, new Rectangle(left, header.Top, room, header.Height),
                        p.Accent, p.Control, Line | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            }

            var plot = new RectangleF(cell.X + 8f * s, cell.Y + 22f * s, cell.Width - 16f * s, cell.Height - 28f * s);
            if (plot.Width < 4f || plot.Height < 4f)
                return;

            // The baseline, always: an empty chart still reads as a chart.
            using (var basePen = new Pen(p.Track, 1f))
                g.DrawLine(basePen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            if (!alive || data.Count < 2)
                return;

            float max = spec.MinimumScale;
            foreach (DataPoint point in data)
                max = Math.Max(max, spec.Value(point));
            max = Math.Max(max, 1f);

            // The newest sample at the right edge; a short history starts part-way in.
            const int Capacity = 120;
            var line = new PointF[data.Count];
            float step = plot.Width / (Capacity - 1);
            for (int i = 0; i < data.Count; i++)
            {
                float value = Math.Clamp(spec.Value(data[i]) / max, 0f, 1f);
                line[i] = new PointF(plot.Right - (data.Count - 1 - i) * step, plot.Bottom - value * (plot.Height - 2f));
            }

            using (var area = new GraphicsPath())
            {
                area.AddLines(line);
                area.AddLine(line[^1].X, line[^1].Y, line[^1].X, plot.Bottom);
                area.AddLine(line[^1].X, plot.Bottom, line[0].X, plot.Bottom);
                area.CloseFigure();
                using var fill = new LinearGradientBrush(
                    new RectangleF(plot.X, plot.Y - 1f, plot.Width, plot.Height + 2f),
                    Color.FromArgb(90, p.Accent), Color.FromArgb(0, p.Accent), LinearGradientMode.Vertical);
                g.FillPath(fill, area);
            }

            using var stroke = new LinearGradientBrush(
                new RectangleF(plot.X - 1f, plot.Y, plot.Width + 2f, plot.Height), p.Accent2, p.Accent, LinearGradientMode.Horizontal);
            using var pen = new Pen(stroke, 1.6f * s) { LineJoin = LineJoin.Round };
            g.DrawLines(pen, line);
        }
    }

    /// <summary>
    /// The theme picker of the settings window: one round swatch per colour theme
    /// (UiPalette.Themes), each filled with that theme's own gradient, the chosen one ringed.
    /// Click a swatch - or use the left and right arrows - to choose.
    /// </summary>
    internal sealed class ThemePicker : Control
    {
        private const int Pitch = 26; // one swatch and its gap
        private const int Dot = 18;
        private string _selected = UiPalette.Themes[0].Name;
        private int _hover = -1;

        /// <summary>Raised when the user picks a theme - not when <see cref="Selected"/> is set in code.</summary>
        public event EventHandler? ThemeChosen;

        public ThemePicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
        }

        /// <summary>The width the row of swatches needs.</summary>
        public static int NeededWidth => UiPalette.Themes.Length * Pitch + 2;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Selected
        {
            get => _selected;
            set { _selected = UiPalette.ThemeNamed(value).Name; Invalidate(); }
        }

        /// <summary>The name of the theme whose swatch is at this point, or null between and beyond them.</summary>
        public string? NameAt(Point at)
        {
            int index = IndexAt(at);
            return index >= 0 ? UiPalette.Themes[index].Name : null;
        }

        private int IndexAt(Point at)
        {
            if (at.X < 0 || at.Y < 0 || at.Y >= Height)
                return -1;
            int index = at.X / Pitch;
            return index < UiPalette.Themes.Length ? index : -1;
        }

        private int SelectedIndex
        {
            get
            {
                for (int i = 0; i < UiPalette.Themes.Length; i++)
                {
                    if (UiPalette.Themes[i].Name == _selected)
                        return i;
                }
                return -1; // the user's own theme: no swatch is the chosen one
            }
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= UiPalette.Themes.Length || UiPalette.Themes[index].Name == _selected)
                return;
            _selected = UiPalette.Themes[index].Name;
            Invalidate();
            ThemeChosen?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int chosen = SelectedIndex;
            for (int i = 0; i < UiPalette.Themes.Length; i++)
            {
                UiPalette.Theme theme = UiPalette.Themes[i];
                float x = i * Pitch + (Pitch - Dot) / 2f + 1f;
                float y = (Height - Dot) / 2f;
                UiPalette.FillRoundGradient(g, new RectangleF(x, y, Dot, Dot), Dot / 2f, theme.Start, theme.End);

                // A ring round the chosen one; a fainter one under the mouse, and for focus.
                if (i == chosen || i == _hover)
                {
                    Color ring = i == chosen ? (Focused && ShowFocusCues ? p.Accent : p.Text) : p.TextDim;
                    using var pen = new Pen(ring, i == chosen ? 1.8f : 1f);
                    g.DrawEllipse(pen, x - 3f, y - 3f, Dot + 6f, Dot + 6f);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            Focus();
            Choose(IndexAt(e.Location));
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

        protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) switch
        {
            Keys.Left or Keys.Right => true,
            _ => base.IsInputKey(keyData)
        };

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) { Choose(SelectedIndex - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right) { Choose(SelectedIndex + 1); e.Handled = true; }
        }
    }
}
