using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace SystemBarIndicator
{
    /// <summary>
    /// A scroll bar in the app's own colours (1.1.0) - Windows' own can only be light or dark,
    /// never themed. A rounded thumb on a faint track, the accent gradient while it is under
    /// the mouse or dragged. <see cref="Extent"/> is the length of what is scrolled,
    /// <see cref="Page"/> how much of it shows, <see cref="Value"/> how far it is scrolled
    /// (0 .. Extent - Page). Drag the thumb, or click the track to move a page.
    /// </summary>
    internal sealed class ModernScrollBar : Control
    {
        /// <summary>The bar's thickness in pixels at 100 %.</summary>
        public const int Thickness = 12;

        private int _extent = 1, _page = 1, _value;
        private bool _hover, _dragging;
        private int _grab;   // from the thumb's start to where it was grabbed, along the bar

        public event EventHandler? ValueChanged;

        public ModernScrollBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Vertical { get; set; } = true;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Clamp(value, 0, Math.Max(0, _extent - _page));
                if (clamped == _value)
                    return;
                _value = clamped;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [Browsable(false)]
        public int Extent => _extent;

        [Browsable(false)]
        public int Page => _page;

        /// <summary>Sets what is scrolled and how much of it shows; the value is kept in range.</summary>
        public void SetRange(int extent, int page)
        {
            _extent = Math.Max(1, extent);
            _page = Math.Clamp(page, 1, _extent);
            int clamped = Math.Clamp(_value, 0, _extent - _page);
            bool moved = clamped != _value;
            _value = clamped;
            Invalidate();
            if (moved)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private int Length => Vertical ? Height : Width;

        private (int Start, int Size) Thumb()
        {
            int length = Length;
            int size = Math.Max((int)(24 * DeviceDpi / 96f), (int)((long)length * _page / _extent));
            size = Math.Min(size, length);
            int travel = length - size, range = _extent - _page;
            return (range > 0 ? (int)((long)travel * _value / range) : 0, size);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            UiPalette p = UiPalette.Current;
            Graphics g = e.Graphics;
            g.Clear(p.Window);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            float inset = 2.5f * s;

            var track = new RectangleF(inset, inset, Width - 2 * inset, Height - 2 * inset);
            UiPalette.FillRound(g, UiPalette.Mix(p.Window, p.Track, 0.55f), track, 99f);

            (int start, int size) = Thumb();
            RectangleF thumb = Vertical
                ? new RectangleF(inset, start + inset, Width - 2 * inset, Math.Max(4f, size - 2 * inset))
                : new RectangleF(start + inset, inset, Math.Max(4f, size - 2 * inset), Height - 2 * inset);
            if (_hover || _dragging)
                UiPalette.FillRoundGradient(g, thumb, 99f, p.Accent, p.Accent2);
            else
                UiPalette.FillRound(g, UiPalette.Mix(p.Track, p.Accent, 0.55f), thumb, 99f);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            int at = Vertical ? e.Y : e.X;
            (int start, int size) = Thumb();
            if (at < start)
                Value -= _page;
            else if (at >= start + size)
                Value += _page;
            else
            {
                _dragging = true;
                _grab = at - start;
                Capture = true;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging)
            {
                if (!_hover)
                {
                    _hover = true;
                    Invalidate();
                }
                return;
            }
            (_, int size) = Thumb();
            int travel = Length - size;
            if (travel <= 0)
                return;
            int start = Math.Clamp((Vertical ? e.Y : e.X) - _grab, 0, travel);
            Value = (int)((long)start * (_extent - _page) / travel);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover)
            {
                _hover = false;
                Invalidate();
            }
        }
    }
}
