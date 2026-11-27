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
    /// The layout editor of the settings window (1.1.0): the tiles of one bar in three zones -
    /// top row, bottom row, not shown. A tile is dragged to another place or zone, and its
    /// right edge is dragged to make it wider; a click selects it (the window then offers its
    /// parts). It edits the <see cref="BarLayout"/> it is given IN PLACE and raises
    /// <see cref="LayoutChanged"/> on every change, so the real bar follows while dragging.
    /// A sketch, not a preview: tiles are label chips, and a tile's extra width is drawn at
    /// half size (<see cref="ExtraScale"/>) so that a full bar fits the card.
    /// </summary>
    internal sealed class LayoutEditor : Control
    {
        private const float ExtraScale = 0.5f;   // editor pixels per pixel of BarSlot.Extra
        private const int CaptionHeight = 16;
        private const int ZoneHeight = 32;
        private const int ZoneGap = 6;
        private const int EdgeGrip = 7;          // how close to the right edge a press resizes
        private const int DragThreshold = 4;

        private static readonly string[] Captions = { "Top row", "Bottom row", "Not shown" };

        private BarLayout _layout = new();
        private string? _selected;
        // Every selected tile (Ctrl+click adds one): dragging the edge of one of them gives all of
        // them the same extra width, so disk and network can be made exactly alike. _selected
        // is the one clicked last - the tile whose parts the window offers.
        private readonly HashSet<string> _picked = new();
        private string? _hover;
        private bool _hoverEdge;

        private enum Mode { None, Pending, Drag, Resize }
        private Mode _mode;
        private BarSlot? _active;        // the tile being pressed, dragged or resized
        private Point _pressAt;
        private int _startExtra;
        private float _rowFit = 1f;      // the shrink factor of the row being resized
        private Point _dragAt;           // where the mouse is while dragging: the ghost is drawn there
        private SizeF _ghostSize;        // the dragged tile's size when it was picked up
        private float _grabOffset;       // how far into the tile it was grabbed

        // Where every tile was last drawn: rebuilt by Arrange() before painting and hit-testing.
        private readonly List<(BarSlot Slot, int Zone, RectangleF Bounds)> _tiles = new();

        public event EventHandler? LayoutChanged;
        public event EventHandler? SelectionChanged;

        public LayoutEditor()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>The layout being edited - changed in place.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public BarLayout Rows
        {
            get => _layout;
            set
            {
                _layout = value ?? new BarLayout();
                _picked.RemoveWhere(id => _layout.Find(id) == null);
                if (_selected != null && _layout.Find(_selected) == null)
                    _selected = null;
                _mode = Mode.None;
                _active = null;
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>The selected tile's id, or null. Only a shown tile can be selected.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string? Selected => _selected;

        /// <summary>Whether a tile's sensor exists on this PC; a missing one is drawn dimmed.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Func<string, bool>? IsAvailable { get; set; }

        /// <summary>The height the three zones need at the control's DPI.</summary>
        public int PreferredHeightAtDpi => (int)Math.Ceiling((3 * (CaptionHeight + ZoneHeight) + 2 * ZoneGap) * Dpi);

        private float Dpi => DeviceDpi / 96f;

        public static string LabelOf(string id) => id switch
        {
            BarItems.Cpu => "CPU",
            BarItems.Gpu => "GPU",
            BarItems.Ram => "RAM",
            BarItems.Vram => "VRAM",
            BarItems.VramTemp => "VRAM °C",
            BarItems.Power => "PWR",
            BarItems.Fps => "FPS",
            BarItems.Disk => "DSK",
            BarItems.Network => "NET",
            _ => id,
        };

        private RectangleF ZoneBounds(int zone)
        {
            float s = Dpi;
            float top = zone * (CaptionHeight + ZoneHeight + ZoneGap) * s + CaptionHeight * s;
            return new RectangleF(0.5f, top, Width - 1f, ZoneHeight * s);
        }

        private List<BarSlot> SlotsOf(int zone)
        {
            if (zone == 0)
                return _layout.Top;
            if (zone == 1)
                return _layout.Bottom;

            // Not shown: every tile that is in neither row, in the bar's default order. The
            // tile being dragged keeps its own slot (its width and parts) while it is here.
            var hidden = new List<BarSlot>();
            foreach (string id in BarItems.All)
            {
                if (_layout.Find(id) == null)
                    hidden.Add(_active != null && _active.Id == id ? _active : new BarSlot { Id = id });
            }
            return hidden;
        }

        private void Arrange(Graphics g)
        {
            _tiles.Clear();
            float s = Dpi;
            float pad = 4f * s;
            float gap = 4f * s;
            for (int zone = 0; zone < 3; zone++)
            {
                RectangleF box = ZoneBounds(zone);
                List<BarSlot> slots = SlotsOf(zone);
                var widths = new float[slots.Count];
                float total = 0f;
                for (int i = 0; i < slots.Count; i++)
                {
                    float text = g.MeasureString(LabelOf(slots[i].Id), Font).Width;
                    widths[i] = text + 14f * s + (zone < 2 ? slots[i].Extra * ExtraScale * s : 0f);
                    total += widths[i];
                }
                float room = box.Width - 2f * pad - gap * Math.Max(0, slots.Count - 1);
                float fit = total > room && total > 0f ? room / total : 1f;

                float x = box.X + pad;
                for (int i = 0; i < slots.Count; i++)
                {
                    float w = widths[i] * fit;
                    _tiles.Add((slots[i], zone, new RectangleF(x, box.Y + pad, w, box.Height - 2f * pad)));
                    x += w + gap;
                }
            }
        }

        private void ArrangeNow()
        {
            using Graphics g = CreateGraphics();
            Arrange(g);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            UiPalette p = UiPalette.Current;
            g.Clear(UiPalette.Behind(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Arrange(g);

            float s = Dpi;
            using var dim = new SolidBrush(Enabled ? p.TextDim : p.TextDisabled);
            using var text = new SolidBrush(Enabled ? p.Text : p.TextDisabled);
            using var off = new SolidBrush(p.TextDisabled);
            using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            centred.FormatFlags |= StringFormatFlags.NoWrap;

            for (int zone = 0; zone < 3; zone++)
            {
                RectangleF box = ZoneBounds(zone);
                g.DrawString(Captions[zone], Font, dim, 0f, box.Y - CaptionHeight * s);
                UiPalette.FillRound(g, UiPalette.Mix(p.Card, p.Window, 0.6f), box, 6f * s);
                UiPalette.StrokeRound(g, p.CardBorder, box, 6f * s);
            }

            // An empty zone says what it is for.
            for (int zone = 0; zone < 3; zone++)
            {
                if (_tiles.Exists(tile => tile.Zone == zone))
                    continue;
                string hint = zone == 2 ? "Everything is on the bar - drag a tile here to hide it" : "Drag a tile here";
                g.DrawString(hint, Font, off, ZoneBounds(zone), centred);
            }

            foreach ((BarSlot slot, int zone, RectangleF r) in _tiles)
            {
                // The tile being dragged: only a dashed outline where it would land - the tile
                // itself follows the mouse as a ghost, drawn last.
                if (_mode == Mode.Drag && ReferenceEquals(slot, _active))
                {
                    using var dash = new Pen(p.Accent, 1.4f * s) { DashStyle = DashStyle.Dash };
                    using GraphicsPath outline = UiPalette.RoundRect(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), 5f * s);
                    g.DrawPath(dash, outline);
                    continue;
                }

                bool active = ReferenceEquals(slot, _active) && _mode is Mode.Drag or Mode.Resize;
                bool selected = zone < 2 && _picked.Contains(slot.Id);
                bool hover = Enabled && slot.Id == _hover && _mode == Mode.None;
                bool available = IsAvailable?.Invoke(slot.Id) ?? true;

                if (active || selected)
                    UiPalette.FillRoundGradient(g, r, 5f * s, p.Accent, p.Accent2);
                else
                    UiPalette.FillRound(g, hover ? p.ControlHover : p.Control, r, 5f * s);
                if (!active && !selected)
                    UiPalette.StrokeRound(g, p.ControlBorder, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), 5f * s);

                Brush ink = !Enabled || !available ? off : zone == 2 ? dim : text;
                using var onAccent = new SolidBrush(p.OnAccent);
                g.DrawString(LabelOf(slot.Id), Font, active || selected ? onAccent : ink, r, centred);

                // The grip: two short strokes at the right edge of a tile that can be resized.
                // The resize handle: a solid bar on the tile's right edge while the mouse is on
                // that edge or dragging it (the mock-up's purple line); two faint strokes there
                // otherwise, on the tile under the mouse, to say the edge can be grabbed.
                bool resizing = _mode == Mode.Resize && ReferenceEquals(slot, _active);
                if (zone < 2 && Enabled && (resizing || (hover && _hoverEdge)))
                {
                    var bar = new RectangleF(r.Right - 2.5f * s, r.Y - 2f * s, 5f * s, r.Height + 4f * s);
                    UiPalette.FillRound(g, selected || active ? p.Text : p.Accent2, bar, 2.5f * s);
                }
                else if (zone < 2 && Enabled && hover)
                {
                    using var grip = new Pen(selected ? p.OnAccent : p.TextDim, 1f * s);
                    float gx = r.Right - 3.5f * s;
                    g.DrawLine(grip, gx, r.Y + r.Height * 0.3f, gx, r.Y + r.Height * 0.7f);
                    g.DrawLine(grip, gx - 2.5f * s, r.Y + r.Height * 0.3f, gx - 2.5f * s, r.Y + r.Height * 0.7f);
                }
            }

            // The ghost: the dragged tile under the mouse, held where it was grabbed.
            if (_mode == Mode.Drag && _active != null)
            {
                var ghost = new RectangleF(_dragAt.X - _grabOffset, _dragAt.Y - _ghostSize.Height / 2f, _ghostSize.Width, _ghostSize.Height);
                ghost.X = Math.Clamp(ghost.X, 0f, Math.Max(0f, Width - ghost.Width));
                ghost.Y = Math.Clamp(ghost.Y, 0f, Math.Max(0f, Height - ghost.Height));
                using GraphicsPath shape = UiPalette.RoundRect(ghost, 5f * s);
                using var fill = new LinearGradientBrush(new RectangleF(ghost.X - 1f, ghost.Y, ghost.Width + 2f, ghost.Height),
                    Color.FromArgb(225, p.Accent), Color.FromArgb(225, p.Accent2), LinearGradientMode.Horizontal);
                g.FillPath(fill, shape);
                using var onGhost = new SolidBrush(p.OnAccent);
                g.DrawString(LabelOf(_active.Id), Font, onGhost, ghost, centred);
            }
        }

        private (BarSlot Slot, int Zone, RectangleF Bounds)? TileAt(Point at)
        {
            foreach (var tile in _tiles)
            {
                if (tile.Bounds.Contains(at))
                    return tile;
            }
            return null;
        }

        private int ZoneAt(int y)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int zone = 0; zone < 3; zone++)
            {
                RectangleF box = ZoneBounds(zone);
                float distance = y < box.Top ? box.Top - y : y > box.Bottom ? y - box.Bottom : 0f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = zone;
                }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled)
                return;
            ArrangeNow();
            var hit = TileAt(e.Location);
            if (hit == null)
            {
                // A click on nothing lets go of the selection.
                if (_picked.Count > 0)
                {
                    _picked.Clear();
                    _selected = null;
                    Invalidate();
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
                return;
            }

            _active = hit.Value.Slot;
            _pressAt = e.Location;
            _dragAt = e.Location;
            _ghostSize = hit.Value.Bounds.Size;
            _grabOffset = e.X - hit.Value.Bounds.X;
            if (hit.Value.Zone < 2 && e.X >= hit.Value.Bounds.Right - EdgeGrip * Dpi)
            {
                _mode = Mode.Resize;
                _startExtra = _active.Extra;
                _rowFit = RowFit(hit.Value.Zone);
            }
            else
            {
                _mode = Mode.Pending;
            }
            Capture = true;
            Invalidate();
        }

        // How much the row is shrunk to fit the card: a drag of the edge is divided by it, so
        // the edge still follows the mouse in a crowded row.
        private float RowFit(int zone)
        {
            float natural = 0f, drawn = 0f;
            using Graphics g = CreateGraphics();
            foreach (var tile in _tiles)
            {
                if (tile.Zone != zone)
                    continue;
                natural += g.MeasureString(LabelOf(tile.Slot.Id), Font).Width + 14f * Dpi + tile.Slot.Extra * ExtraScale * Dpi;
                drawn += tile.Bounds.Width;
            }
            return natural > 0f ? Math.Clamp(drawn / natural, 0.2f, 1f) : 1f;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Enabled)
                return;

            if (_mode == Mode.Resize && _active != null)
            {
                float moved = (e.X - _pressAt.X) / (ExtraScale * Dpi * _rowFit);
                int extra = Math.Clamp(_startExtra + (int)Math.Round(moved), 0, BarSlot.MaxExtra);
                if (extra != _active.Extra)
                {
                    _active.Extra = extra;
                    // One of several selected tiles: they all take the same width.
                    if (_picked.Count > 1 && _picked.Contains(_active.Id))
                    {
                        foreach (string id in _picked)
                        {
                            BarSlot? other = _layout.Find(id);
                            if (other != null)
                                other.Extra = extra;
                        }
                    }
                    Changed();
                }
                return;
            }
            if (_mode == Mode.Pending)
            {
                if (Math.Abs(e.X - _pressAt.X) < DragThreshold && Math.Abs(e.Y - _pressAt.Y) < DragThreshold)
                    return;
                _mode = Mode.Drag;
                Cursor = Cursors.SizeAll;
            }
            if (_mode == Mode.Drag)
            {
                _dragAt = e.Location;
                MoveActiveTo(e.Location);
                Invalidate();
                return;
            }

            ArrangeNow();
            var hit = TileAt(e.Location);
            string? hover = hit?.Slot.Id;
            bool edge = hit != null && hit.Value.Zone < 2 && e.X >= hit.Value.Bounds.Right - EdgeGrip * Dpi;
            if (hover != _hover || edge != _hoverEdge)
            {
                _hover = hover;
                _hoverEdge = edge;
                Cursor = edge ? Cursors.SizeWE : hover != null ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        // Puts the dragged tile where the mouse is: the zone nearest to it, before the first
        // tile whose middle lies to the right of it.
        private void MoveActiveTo(Point at)
        {
            if (_active == null)
                return;
            ArrangeNow();
            int zone = ZoneAt(at.Y);

            int index = 0;
            foreach (var tile in _tiles)
            {
                if (tile.Zone == zone && !ReferenceEquals(tile.Slot, _active) && at.X > tile.Bounds.X + tile.Bounds.Width / 2f)
                    index++;
            }

            bool wasTop = _layout.Top.Contains(_active);
            bool wasBottom = _layout.Bottom.Contains(_active);
            int was = wasTop ? 0 : wasBottom ? 1 : 2;
            int wasIndex = wasTop ? _layout.Top.IndexOf(_active) : wasBottom ? _layout.Bottom.IndexOf(_active) : -1;
            if (zone == was && (zone == 2 || index == wasIndex))
                return;

            // A bar with nothing on it could not be grabbed any more: the last tile stays.
            if (zone == 2 && _layout.Top.Count + _layout.Bottom.Count <= 1)
                return;

            _layout.Top.Remove(_active);
            _layout.Bottom.Remove(_active);
            if (zone < 2)
            {
                List<BarSlot> row = zone == 0 ? _layout.Top : _layout.Bottom;
                row.Insert(Math.Clamp(index, 0, row.Count), _active);
            }
            else if (_picked.Remove(_active.Id))
            {
                if (_selected == _active.Id)
                    _selected = null;
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
            Changed();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left)
                return;

            // A press without movement is a click: it selects the tile (a shown one).
            if (_mode == Mode.Pending && _active != null)
            {
                string? pick = _layout.Find(_active.Id) != null ? _active.Id : null;
                bool adding = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
                if (pick == null)
                {
                    _picked.Clear();
                    _selected = null;
                }
                else if (!adding)
                {
                    _picked.Clear();
                    _picked.Add(pick);
                    _selected = pick;
                }
                else if (_picked.Add(pick))
                {
                    _selected = pick;
                }
                else
                {
                    // Ctrl+click on a selected tile takes it out again.
                    _picked.Remove(pick);
                    if (_selected == pick)
                        _selected = null;
                }
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }

            _mode = Mode.None;
            _active = null;
            Capture = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_mode == Mode.None && _hover != null)
            {
                _hover = null;
                Invalidate();
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        private void Changed()
        {
            Invalidate();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
