using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator
{
    /// <summary>
    /// The optional second bar: a copy of the main one, placed on its own
    /// (AppSettings.ShowSecondBar, SecondBarRight/SecondBarTop). It owns nothing but its
    /// window: every frame is drawn by <see cref="MainForm.PresentBarOn"/>, so the two bars
    /// always show the same content, and lock / click-through come from the same settings.
    /// The window mechanics below are copies of MainForm's (styles, drag and click decoding,
    /// staying on top, width fit) — keep them in sync with it. Always a tool window: no
    /// taskbar button, no Alt+Tab entry; closed only by MainForm.
    /// </summary>
    internal sealed class SecondBar : Form
    {
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public uint flags;
        }

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const int WM_NCHITTEST = 0x0084;
        private const int HTCAPTION = 2;
        private const int HTCLIENT = 1;
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_MOVE = 0xF010;
        private const int SC_MAXIMIZE = 0xF030;
        private const int SC_MINIMIZE = 0xF020;
        private const int SC_CLOSE = 0xF060;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int SW_SHOWNOACTIVATE = 4;

        private readonly MainForm _owner;
        private bool _clickThrough;
        private bool _framePending;
        private int _pendingWidth; // 0 means no width adjustment is scheduled
        private TopmostGuard? _guard;

        public SecondBar(MainForm owner, bool clickThrough)
        {
            _owner = owner;
            _clickThrough = clickThrough;

            Icon = owner.Icon;
            Text = AppIdentity.DisplayName;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            // The main bar's size is the best first guess: same content, same taskbar height.
            Size = owner.Size;
        }

        // Shown without taking the focus (ticking the box must not pull it out of the settings
        // window). That is also why topmost comes from the style below, not Form.TopMost:
        // WinForms focuses a TopMost form when it shows it.
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= LayeredWindow.WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                cp.ExStyle &= ~WS_EX_APPWINDOW;
                if (_clickThrough)
                    cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Place();
        }

        // --- Position ---

        /// <summary>
        /// Puts the bar where it belongs: its saved spot (left edge and top, like the main
        /// bar's), pulled into view when that spot is off every screen — without saving the
        /// pulled-in position, so the bar is back once the spot is reachable again. Never
        /// placed by the user: directly above the main bar.
        /// </summary>
        internal void Place()
        {
            if (IsDisposed)
                return;

            Height = _owner.Height;
            var (left, legacyRight, top) = _owner.SecondBarSaved;
            _legacyRight = null;
            if ((left ?? legacyRight).HasValue && top.HasValue)
            {
                // A pre-2.3.0 file stores the right edge: placed by it once more, held through
                // the next width fit, then saved as a left edge (ApplyPendingWidth).
                if (!left.HasValue)
                    _legacyRight = legacyRight;
                Rectangle[] screens = MainForm.ScreenBounds();
                var home = new Rectangle(left ?? legacyRight!.Value - Width, top.Value, Width, Height);
                if (!WindowPlacement.IsUsable(home, screens))
                    home = WindowPlacement.ClampToScreens(home, screens);
                Location = home.Location;
            }
            else
            {
                // Above the main bar, left edges together: both grow to the right.
                Rectangle main = _owner.Bounds;
                Rectangle screen = Screen.FromRectangle(main).Bounds;
                int y = main.Top - Height - 4;
                if (y < screen.Top)
                    y = main.Bottom + 4;
                Location = new Point(main.Left, y);
            }

            ForceTopMost();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (IsHandleCreated)
                _owner.BarMoved(this);
        }

        /// <summary>End of a drag: the owner stores the position if it changed.</summary>
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            _legacyRight = null;
            _owner.SaveSecondBarPosition(Left, Top);
        }

        // --- Staying on top ---

        internal void ForceTopMost()
        {
            if (IsHandleCreated && !IsDisposed)
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        /// <summary>Watches the taskbars for a moment, like the main bar's guard does for it.</summary>
        internal void WatchTaskbars(IntPtr[] taskbars, int durationMs)
        {
            if (!IsHandleCreated || IsDisposed)
                return;
            _guard ??= new TopmostGuard(Handle);
            _guard.Watch(taskbars, durationMs);
        }

        internal void SetGuardSuspended(bool suspended)
        {
            if (_guard != null)
                _guard.Suspended = suspended;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            // The guard holds this window's handle: it must not outlive it.
            _guard?.Dispose();
            _guard = null;
            base.OnHandleDestroyed(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            ForceTopMost();
        }

        // --- Mouse ---

        internal void SetClickThrough(bool clickThrough)
        {
            if (_clickThrough == clickThrough)
                return;
            _clickThrough = clickThrough;
            if (IsHandleCreated)
                UpdateStyles();
        }

        // Only reached while the bars are locked (see WM_NCHITTEST).
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
                _owner.BarClicked(this);
            else if (e.Button == MouseButtons.Right)
                _owner.ShowBarMenu(this);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYSCOMMAND)
            {
                switch ((long)m.WParam & 0xFFF0)
                {
                    case SC_MOVE:
                    {
                        // A press that did not move the bar was a click (see MainForm.WndProc).
                        var before = Location;
                        base.WndProc(ref m);
                        if (Location == before)
                            _owner.BarClicked(this);
                        return;
                    }

                    case SC_MAXIMIZE:
                    case SC_MINIMIZE:
                    case SC_CLOSE: // Alt+F4: only the app closes this bar
                        return;
                }
            }

            if (m.Msg == WM_NCLBUTTONDBLCLK)
                return;

            if (m.Msg == WM_NCRBUTTONUP)
            {
                _owner.ShowBarMenu(this);
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = (IntPtr)(_owner.BarsLocked ? HTCLIENT : HTCAPTION);
                return;
            }

            if (m.Msg == WM_WINDOWPOSCHANGING)
            {
                var wp = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
                wp.hwndInsertAfter = HWND_TOPMOST;
                wp.flags &= ~SWP_NOZORDER;
                Marshal.StructureToPtr(wp, m.LParam, false);
            }

            base.WndProc(ref m);
        }

        // --- Drawing ---

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // A layered window shows nothing until its first frame is presented.
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
            // A shell-wide minimize (Win+D, Win+M) is undone, as for the main bar.
            if (WindowState == FormWindowState.Minimized && IsHandleCreated)
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && WindowState == FormWindowState.Minimized)
                        ShowWindow(Handle, SW_SHOWNOACTIVATE);
                }));
            }
        }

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

            using var reference = CreateGraphics();
            int desiredWidth = _owner.PresentBarOn(this, reference);

            // The width follows the content, holding the left edge (see MainForm).
            if (desiredWidth > 0 && desiredWidth != Width && _pendingWidth != desiredWidth)
            {
                bool schedule = _pendingWidth == 0;
                _pendingWidth = desiredWidth;
                if (schedule)
                    BeginInvoke(new Action(ApplyPendingWidth));
            }
        }

        private void ApplyPendingWidth()
        {
            int width = _pendingWidth;
            _pendingWidth = 0;
            if (width <= 0 || width == Width || IsDisposed || !IsHandleCreated)
                return;

            // Anchored by the left edge, like the main bar: grows to the right, shrinks back.
            int left = _legacyRight.HasValue ? _legacyRight.Value - width : Left;
            var target = new Rectangle(left, Top, width, Height);
            target = WindowPlacement.ClampTo(target, Screen.FromRectangle(target).Bounds);
            SetBounds(target.X, target.Y, target.Width, target.Height);

            if (_legacyRight.HasValue)
            {
                _legacyRight = null;
                _owner.SaveSecondBarPosition(Left, Top);
            }
        }

        // The right edge of a pre-2.3.0 saved position, held through one width fit (see Place).
        private int? _legacyRight;
    }
}
