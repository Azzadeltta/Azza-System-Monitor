using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;
using SystemBarIndicator.Models;
using SystemBarIndicator.Monitoring;
using SystemBarIndicator.Util;

namespace SystemBarIndicator
{
    /// <summary>
    /// The pop-up history graphs that hang on a bar. Drawn in the app theme's colours
    /// (UiPalette.Current: window, cards, the accent gradient for the lines), two charts to a
    /// row in pairs - a load with its temperature, read with write, download with upload. A
    /// chart whose partner is not shown takes the whole row. The current values are written as
    /// on the bar: same units, same colours (the Colours settings).
    /// </summary>
    internal sealed class GraphOverlay : Form
    {
        private const int ChartHeight = 78;
        private const int OuterPadding = 10;
        private const int Gap = 8;
        // Gap between the pop-up and the bar it hangs on.
        private const int BarGap = 4;
        // The overlay takes its width from the bar, but two charts side by side need room: a
        // narrow bar (most sections off) still gets a readable pop-up.
        private const int MinWidth = 540;
        // The history's capacity: the newest sample sits at the right edge, a short history
        // starts part-way in.
        private const int Capacity = 120;

        private readonly DataHistory _history;
        private readonly Func<SensorData> _getCurrentData;
        private readonly MainForm _owner;
        // The bar the graphs hang on: whichever bar was clicked (the main one or the second).
        private Form _anchor;
        private readonly Timer _updateTimer;

        private BarTheme _theme;
        private AppSettings _settings;

        // The detected models (CPU, GPU, memory), asked for again every so often rather than
        // on every frame.
        private (string? Cpu, string? Gpu, string? Memory) _hardware;
        private int _framesUntilDetect;

        // What one chart shows. Color gives the colour of the current value, as on the bar;
        // Scale, where set, words the chart's full-scale value ("max 8.0MB/s").
        private sealed record Chart(string Title, Func<DataPoint, float> Value,
            Func<SensorData, AppSettings, string> Format, float MinimumScale, bool OnlyIfPositive,
            Func<AppSettings, bool> Enabled, Func<GraphOverlay, SensorData, Color> Color,
            Func<(string? Cpu, string? Gpu, string? Memory), string?>? Detail = null,
            Func<float, AppSettings, string>? Scale = null,
            Func<float, AppSettings, string>? Peak = null);

        private Color Level(ValueKind kind, LoadLevel level) => _owner.ValueColor(kind, level);

        // One row: its left and its right chart (Right is null for a chart that has no partner).
        private static readonly (Chart Left, Chart? Right)[] Rows =
        {
            (new("CPU", p => p.CpuUsage, (d, s) => Formatting.FormatPercent(d.CpuUsage), 100, false, s => s.ShowCpu,
                (o, d) => o.Level(ValueKind.Cpu, LoadLevels.FromUsagePercent(d.CpuUsage)), h => h.Cpu),
             new("CPU temperature", p => p.CpuTemperature, (d, s) => Formatting.FormatTemperature(d.CpuTemperature, s.UseFahrenheit), 100, true, s => s.ShowCpuTemp,
                (o, d) => o.Level(ValueKind.CpuTemp, LoadLevels.FromTemperature(d.CpuTemperature)),
                Peak: (v, s) => Formatting.FormatTemperature(v, s.UseFahrenheit))),
            // An idle card really is at 0 %: its load is shown even while it is zero.
            (new("GPU", p => p.GpuUsage, (d, s) => Formatting.FormatPercent(d.GpuUsage), 100, false, s => s.ShowGpu && s.ReadGpuSensors,
                (o, d) => o.Level(ValueKind.Gpu, LoadLevels.FromUsagePercent(d.GpuUsage)), h => h.Gpu),
             new("GPU temperature", p => p.GpuTemperature, (d, s) => Formatting.FormatTemperature(d.GpuTemperature, s.UseFahrenheit), 100, true, s => s.ShowGpuTemp && s.ReadGpuSensors,
                (o, d) => o.Level(ValueKind.GpuTemp, LoadLevels.FromTemperature(d.GpuTemperature)),
                Peak: (v, s) => Formatting.FormatTemperature(v, s.UseFahrenheit))),
            (new("VRAM", p => p.GpuVramUsage, (d, s) => s.VramAsGigabytes ? Formatting.FormatGigabytesFromMegabytes(d.GpuMemoryUsed, s.DecimalComma) : Formatting.FormatPercent(d.GpuVramUsage), 100, true, s => s.ShowGpuVramUsage && s.ReadGpuSensors,
                (o, d) => o.Level(ValueKind.Vram, LoadLevels.FromUsagePercent(d.GpuVramUsage))),
             new("VRAM temperature", p => p.GpuVramTemperature, (d, s) => Formatting.FormatTemperature(d.GpuVramTemperature, s.UseFahrenheit), 100, true, s => s.ShowGpuVramTemp && s.ReadGpuSensors,
                (o, d) => o.Level(ValueKind.VramTemp, LoadLevels.FromTemperature(d.GpuVramTemperature)))),
            (new("RAM", p => p.RamUsage, (d, s) => s.RamAsGigabytes
                    ? Formatting.FormatGigabytes(d.RamUsed, s.DecimalComma)
                    : Formatting.FormatPercent(d.RamUsage), 100, false, s => s.ShowRam,
                (o, d) => o.Level(ValueKind.Ram, LoadLevels.FromRamPercent(d.RamUsage)), h => h.Memory),
             // Processor + graphics card, not the whole PC - hence the title.
             new("Power (CPU + GPU)", p => p.PowerWatts, (d, s) => Formatting.FormatWatts(d.PowerWatts), 200, true, s => s.ShowPower,
                (o, d) => o.Level(ValueKind.Power, LoadLevels.FromPower(d.PowerWatts, o._settings.PsuWatts)),
                Peak: (v, s) => Formatting.FormatWatts(v))),
            (new("Disk read", p => p.DiskRead, (d, s) => Formatting.FormatDiskRate(d.DiskRead, s.DecimalComma), 8, false, s => s.ShowDisk,
                (o, d) => o._owner.FlowColor(FlowKind.DiskRead), Scale: (v, s) => Formatting.FormatDiskRate(v, s.DecimalComma)),
             new("Disk write", p => p.DiskWrite, (d, s) => Formatting.FormatDiskRate(d.DiskWrite, s.DecimalComma), 8, false, s => s.ShowDisk,
                (o, d) => o._owner.FlowColor(FlowKind.DiskWrite), Scale: (v, s) => Formatting.FormatDiskRate(v, s.DecimalComma))),
            (new("Network download", p => p.NetDown, (d, s) => Formatting.FormatNetworkRate(d.NetDown, s.DecimalComma), 64, false, s => s.ShowNetwork,
                (o, d) => o._owner.FlowColor(FlowKind.NetDown), Scale: (v, s) => Formatting.FormatNetworkRate(v, s.DecimalComma)),
             new("Network upload", p => p.NetUp, (d, s) => Formatting.FormatNetworkRate(d.NetUp, s.DecimalComma), 64, false, s => s.ShowNetwork,
                (o, d) => o._owner.FlowColor(FlowKind.NetUp), Scale: (v, s) => Formatting.FormatNetworkRate(v, s.DecimalComma))),
            // Last, below the charts that are always there (the owner's order): it comes and
            // goes, shown only while something in front is drawing frames.
            (new("FPS", p => p.Fps, (d, s) => d.Fps >= 0.5f ? Formatting.FormatFps(d.Fps) : "--", 60, true, s => s.ShowFps,
                (o, d) => o.Level(ValueKind.Fps, LoadLevels.FromFps(d.Fps))),
             null)
        };

        public GraphOverlay(DataHistory history, Func<SensorData> getCurrentData, Form anchor,
            BarTheme theme, AppSettings settings, MainForm owner)
        {
            _history = history;
            _getCurrentData = getCurrentData;
            _anchor = anchor;
            _theme = theme;
            _settings = settings;
            _owner = owner;

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.BackColor = UiPalette.Current.Window;
            // No Form.Opacity: the window is layered and presents per-pixel alpha itself
            // (LayeredWindow, see CreateParams and RenderFrame).
            this.StartPosition = FormStartPosition.Manual;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

            UpdateSize();

            // One timer: recompute size/position plus repaint. The window follows the bar
            // through the parent's LocationChanged event, and this one refreshes every 500 ms.
            _updateTimer = new Timer { Interval = 500 };
            _updateTimer.Tick += (s, e) => { PositionAboveParent(); this.Invalidate(); };
            _updateTimer.Start();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                // Per-pixel alpha, so the background and the charts fade independently.
                // Form.Opacity must stay at its default on such a window - see LayeredWindow.
                var cp = base.CreateParams;
                cp.ExStyle |= LayeredWindow.WS_EX_LAYERED;
                return cp;
            }
        }

        /// <summary>
        /// Content opacity of the overlay: slightly more solid than the bar's content, but
        /// tracks it. (The background uses <see cref="AppSettings.BackgroundOpacity"/> as is.)
        /// </summary>
        private static double OverlayOpacity(AppSettings settings) =>
            Math.Min(1.0, settings.Opacity + 0.03);

        /// <summary>Picks up theme and settings changes without recreating the window.</summary>
        public void ApplyTheme(BarTheme theme, AppSettings settings)
        {
            _theme = theme;
            _settings = settings;
            this.BackColor = UiPalette.Current.Window;
            PositionAboveParent();
            this.Invalidate();
        }

        private bool IsVisible(Chart? chart, List<DataPoint> data) =>
            chart != null && chart.Enabled(_settings) && (!chart.OnlyIfPositive || HasRecentPositive(chart, data));

        // The rows to draw: a row is shown when either of its charts is; with only one of the
        // two, that one takes the whole row (Right is then null).
        private List<(Chart Left, Chart? Right)> VisibleRows(List<DataPoint> data)
        {
            var rows = new List<(Chart, Chart?)>(Rows.Length);
            foreach (var (left, right) in Rows)
            {
                bool l = IsVisible(left, data), r = IsVisible(right, data);
                if (l && r) rows.Add((left, right));
                else if (l) rows.Add((left, null));
                else if (r) rows.Add((right!, null));
            }
            return rows;
        }

        private void UpdateSize()
        {
            var visible = VisibleRows(_history.GetPoints());
            int rows = visible.Count;
            int rowHeight = ChartHeight;
            if (_settings.LiveGraphsAsCircles)
            {
                // Dials: every chart a cell of its own, GaugeColumns to a row.
                int charts = 0;
                foreach (var (_, right) in visible)
                    charts += right == null ? 1 : 2;
                rows = (charts + GaugeColumns - 1) / GaugeColumns;
                rowHeight = GaugeHeight;
            }
            int totalHeight = OuterPadding * 2 + rows * rowHeight + Math.Max(rows - 1, 0) * Gap;
            Rectangle area = Screen.FromRectangle(_anchor.Bounds).WorkingArea;
            this.Size = new Size(Math.Min(Math.Max(_anchor.Width, MinWidth), area.Width), Math.Min(totalHeight, area.Height));
        }

        private static bool HasRecentPositive(Chart chart, List<DataPoint> data)
        {
            for (int i = data.Count - 1; i >= Math.Max(0, data.Count - 10); i--)
            {
                if (chart.Value(data[i]) > 0)
                    return true;
            }
            return false;
        }

        internal Form AnchorBar => _anchor;

        /// <summary>Moves the graphs to another bar (the other one was clicked).</summary>
        internal void AnchorTo(Form bar)
        {
            _anchor = bar;
            PositionAboveParent();
            this.Invalidate();
        }

        // The main bar knows its edge (it can come from the taskbar); the second bar's follows
        // from where it sits: in the top half of its screen the graphs drop downwards.
        private bool AnchorOpensDownwards()
        {
            if (_anchor is MainForm main)
                return main.BarEdge == MainForm.TaskbarEdge.Top;

            var area = Screen.FromRectangle(_anchor.Bounds).WorkingArea;
            return _anchor.Top + _anchor.Height / 2 < area.Top + area.Height / 2;
        }

        public void PositionAboveParent()
        {
            if (_anchor.IsDisposed)
                return;

            UpdateSize();

            // The screen is chosen from the bar's actual position: on a monitor above or to
            // the left of the primary one coordinates are negative, so clamping at zero
            // would be wrong.
            var screen = Screen.FromRectangle(_anchor.Bounds).WorkingArea;

            int x = _anchor.Left;
            if (x + this.Width > screen.Right) x = screen.Right - this.Width;
            if (x < screen.Left) x = screen.Left;

            int y;
            if (AnchorOpensDownwards())
            {
                y = _anchor.Bottom + BarGap;
                if (y + this.Height > screen.Bottom) y = screen.Bottom - this.Height;
            }
            else
            {
                y = _anchor.Top - this.Height - BarGap;
                if (y < screen.Top) y = screen.Top;
            }

            var loc = new Point(x, y);
            if (this.Location != loc)
                this.Location = loc;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // A layered window shows nothing until its first frame is presented - make sure
            // that frame comes right away, not with the next timer tick.
            this.Invalidate();
        }

        // A window presented with UpdateLayeredWindow receives no WM_PAINT, so frames are driven
        // from Invalidate() instead - every call raises OnInvalidated - and a burst of
        // invalidations collapses into one frame per message-loop turn.
        private bool _framePending;

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            base.OnInvalidated(e);
            if (_framePending || IsDisposed || !IsHandleCreated)
                return;
            _framePending = true;
            BeginInvoke(new Action(RenderFrame));
        }

        private void RenderFrame()
        {
            _framePending = false;
            if (IsDisposed || !IsHandleCreated)
                return;

            // The window's own DC supplies the DPI, exactly as a WM_PAINT Graphics would.
            using var reference = CreateGraphics();

            if (--_framesUntilDetect < 0)
            {
                _hardware = _owner.DetectedHardware();
                _framesUntilDetect = 20; // about ten seconds at two frames a second
            }

            // A single history snapshot and a single layout per frame: LayeredWindow may run the
            // background callback more than once, and every pass must put the same charts in
            // the same places. (SmoothingMode/TextRenderingHint are set by Present.)
            var data = _history.GetPoints();
            SensorData now = _getCurrentData();
            UiPalette p = UiPalette.Current;

            var cells = new List<(Chart Chart, RectangleF Box)>(Rows.Length * 2);
            float fullWidth = this.Width - OuterPadding * 2;
            float halfWidth = (fullWidth - Gap) / 2f;
            float y = OuterPadding;
            bool dials = _settings.LiveGraphsAsCircles;
            if (dials)
            {
                var charts = new List<Chart>();
                foreach (var (left, right) in VisibleRows(data))
                {
                    charts.Add(left);
                    if (right != null)
                        charts.Add(right);
                }
                float cellWidth = (fullWidth - (GaugeColumns - 1) * Gap) / GaugeColumns;
                for (int i = 0; i < charts.Count; i++)
                {
                    cells.Add((charts[i], new RectangleF(OuterPadding + (i % GaugeColumns) * (cellWidth + Gap),
                        OuterPadding + (i / GaugeColumns) * (GaugeHeight + Gap), cellWidth, GaugeHeight)));
                }
            }
            foreach (var (left, right) in dials ? new List<(Chart Left, Chart? Right)>() : VisibleRows(data))
            {
                if (right == null)
                {
                    cells.Add((left, new RectangleF(OuterPadding, y, fullWidth, ChartHeight)));
                }
                else
                {
                    cells.Add((left, new RectangleF(OuterPadding, y, halfWidth, ChartHeight)));
                    cells.Add((right, new RectangleF(OuterPadding + halfWidth + Gap, y, halfWidth, ChartHeight)));
                }
                y += ChartHeight + Gap;
            }

            LayeredWindow.Present(this, reference, p.Window,
                _settings.BackgroundOpacity, OverlayOpacity(_settings),
                drawContent: g =>
                {
                    foreach (var (chart, box) in cells)
                    {
                        if (dials)
                            DrawDial(g, p, chart, data, now, box);
                        else
                            DrawChartContent(g, p, chart, data, now, box);
                    }
                },
                drawBackground: g =>
                {
                    // The cards are background: they fade with the background opacity.
                    foreach (var (_, box) in cells)
                    {
                        var frame = new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1f, box.Height - 1f);
                        if (dials)
                        {
                            // Dials sit on a faint tint only, no outlined box.
                            UiPalette.FillRound(g, UiPalette.Mix(p.Window, p.Card, 0.35f), frame, 12f);
                            continue;
                        }
                        UiPalette.FillRound(g, p.Card, frame, 10f);
                        UiPalette.StrokeRound(g, p.CardBorder, frame, 10f);
                    }
                });
        }

        // A value colour made for the dark bar (bright green, yellow) can be too pale on a
        // light card: darken it until it reads.
        private static Color OnCard(Color color, UiPalette p)
        {
            if (UiPalette.Luma(p.Card) < 150)
                return color;
            for (int i = 0; i < 8 && UiPalette.Luma(color) > 135; i++)
                color = UiPalette.Mix(color, Color.Black, 0.12f);
            return color;
        }

        // "Circle graphs": the chart as a dial (DialGauge), in the value's colour on the bar.
        private const int GaugeColumns = 4;
        private const int GaugeHeight = 124;

        private void DrawDial(Graphics g, UiPalette p, Chart chart, List<DataPoint> data, SensorData now, RectangleF box)
        {
            float max = chart.MinimumScale;
            foreach (DataPoint point in data)
                max = Math.Max(max, chart.Value(point));
            max = Math.Max(max, 1f);

            int count = Math.Min(data.Count, 60);
            Span<float> history = stackalloc float[count];
            for (int i = 0; i < count; i++)
                history[i] = chart.Value(data[data.Count - count + i]) / max;

            var inside = new RectangleF(box.X + 7f, box.Y + 7f, box.Width - 14f, box.Height - 14f);
            DialGauge.Draw(g, p, inside, 1f, DialGauge.ShortTitle(chart.Title), chart.Format(now, _settings), true,
                count > 0 ? history[count - 1] : 0f, history, chart.Color(this, now));
        }

        private void DrawChartContent(Graphics g, UiPalette p, Chart chart, List<DataPoint> data, SensorData now, RectangleF box)
        {
            const float Pad = 10f;
            using var format = new StringFormat(StringFormat.GenericTypographic)
            {
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter
            };

            // The value, right-aligned, in its colour on the bar.
            string reading = chart.Format(now, _settings);
            float valueWidth = g.MeasureString(reading, _theme.ValueFont, PointF.Empty, format).Width;
            using (var valueBrush = new SolidBrush(OnCard(chart.Color(this, now), p)))
                g.DrawString(reading, _theme.ValueFont, valueBrush, box.Right - Pad - valueWidth, box.Y + 5f, format);

            // The title, then the detected model in the accent colour and the scale note, cut
            // short with an ellipsis rather than running into the value.
            float titleHeight = _theme.TitleFont.GetHeight(g);
            float x = box.X + Pad, top = box.Y + 8f;
            float room = box.Right - Pad - valueWidth - 8f - x;
            using (var dim = new SolidBrush(p.TextDim))
            {
                g.DrawString(chart.Title, _theme.TitleFont, dim, new RectangleF(x, top, Math.Max(room, 0f), titleHeight + 2f), format);
                float used = g.MeasureString(chart.Title, _theme.TitleFont, PointF.Empty, format).Width + 6f;
                x += used;
                room -= used;

                string? detail = chart.Detail?.Invoke(_hardware);
                if (!string.IsNullOrEmpty(detail) && room > 24f)
                {
                    using var accent = new SolidBrush(p.Accent);
                    g.DrawString(detail, _theme.TitleFont, accent, new RectangleF(x, top, room, titleHeight + 2f), format);
                }
            }

            var plot = new RectangleF(box.X + Pad, box.Y + 34f, box.Width - 2f * Pad, box.Height - 34f - 9f);
            if (plot.Width < 4f || plot.Height < 4f)
                return;

            using (var grid = new Pen(Color.FromArgb(110, p.Track), 1f))
            {
                g.DrawLine(grid, plot.Left, plot.Top + plot.Height / 2f, plot.Right, plot.Top + plot.Height / 2f);
                g.DrawLine(grid, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            }

            float max = chart.MinimumScale, peak = 0f;
            foreach (DataPoint point in data)
            {
                float value = chart.Value(point);
                max = Math.Max(max, value);
                peak = Math.Max(peak, value);
            }
            max = Math.Max(max, 1f);

            // What the top of the chart stands for, for the rates (their scale moves): small,
            // in the plot's top left corner.
            if (chart.Scale != null)
            {
                using var note = new SolidBrush(Color.FromArgb(170, p.TextDim));
                g.DrawString("max " + chart.Scale(max, _settings), _theme.TitleFont, note, plot.Left, plot.Top - titleHeight + 1f, format);
            }
            // For temperatures and power (their scale is fixed): the highest reading in the
            // history on screen, in the same place.
            else if (chart.Peak != null && peak > 0f)
            {
                using var note = new SolidBrush(Color.FromArgb(170, p.TextDim));
                g.DrawString("max " + chart.Peak(peak, _settings), _theme.TitleFont, note, plot.Left, plot.Top - titleHeight + 1f, format);
            }

            if (data.Count < 2)
                return;

            var pts = new PointF[data.Count];
            float step = plot.Width / (Capacity - 1);
            for (int i = 0; i < data.Count; i++)
            {
                float value = Math.Clamp(chart.Value(data[i]) / max, 0f, 1f);
                pts[i] = new PointF(plot.Right - (data.Count - 1 - i) * step, plot.Bottom - value * (plot.Height - 2f));
            }

            using GraphicsPath line = SmoothLine(pts);
            using (var area = (GraphicsPath)line.Clone())
            {
                area.AddLine(pts[^1].X, pts[^1].Y, pts[^1].X, plot.Bottom);
                area.AddLine(pts[^1].X, plot.Bottom, pts[0].X, plot.Bottom);
                area.CloseFigure();
                using var fill = new LinearGradientBrush(
                    new RectangleF(plot.X, plot.Y - 1f, plot.Width, plot.Height + 2f),
                    Color.FromArgb(80, UiPalette.Mix(p.Accent2, p.Accent, 0.5f)), Color.FromArgb(0, p.Accent), LinearGradientMode.Vertical);
                g.FillPath(fill, area);
            }

            // The line in the theme's gradient, left to right.
            using var stroke = new LinearGradientBrush(
                new RectangleF(plot.X - 1f, plot.Y, plot.Width + 2f, plot.Height), p.Accent2, p.Accent, LinearGradientMode.Horizontal);
            using var pen = new Pen(stroke, 1.7f) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, line);

            using var dot = new SolidBrush(p.Accent);
            g.FillEllipse(dot, pts[^1].X - 3f, pts[^1].Y - 3f, 6f, 6f);
        }

        private static GraphicsPath SmoothLine(PointF[] points)
        {
            var path = new GraphicsPath();
            path.StartFigure();
            for (int i = 0; i < points.Length - 1; i++)
            {
                PointF a = points[i], b = points[i + 1];
                float mid = (a.X + b.X) / 2f;
                path.AddBezier(a.X, a.Y, mid, a.Y, mid, b.Y, b.X, b.Y);
            }
            return path;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _updateTimer.Stop();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _updateTimer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
