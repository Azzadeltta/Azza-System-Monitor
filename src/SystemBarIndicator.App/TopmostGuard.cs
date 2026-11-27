using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SystemBarIndicator
{
    /// <summary>
    /// Keeps a topmost window above a few rival windows (the taskbars) for a short while,
    /// reacting within about a millisecond — well inside one screen refresh, so the moment a
    /// rival covers the window is not composed onto the screen.
    ///
    /// Why it exists — two things Windows 11 does to the taskbars, both measured, neither
    /// announced by any event:
    /// 1. Around a change of the active window (a click on a taskbar button, Start opening or
    ///    closing) it lifts the taskbars to the top of the desktop band, above every topmost
    ///    window, slightly after the foreground change. Re-asserting from the foreground event
    ///    alone loses that race, and a WinForms timer (~15 ms) still shows a one-frame blink.
    /// 2. While Start or a taskbar flyout is open — and for a while after, up to ~20 s — the main
    ///    taskbar moves into the Start menu's band (ZBID_IMMERSIVE_MOGO), drawn above the whole
    ///    desktop band. No ordinary window can rise above that (only UIAccess apps can), so the
    ///    bar is hidden meanwhile. When the taskbar drops back, it lands on top of the desktop
    ///    band, covering the bar, at a moment no event marks. So while a taskbar is up there,
    ///    the guard keeps watching and puts the bar back the moment it returns.
    ///
    /// Cost: the thread sleeps on an event until <see cref="Watch"/> is called (on a change of
    /// the active window). It then checks once per millisecond, for the given duration, whether
    /// any rival sits above the window — a few reads of the window list, nothing drawn — and
    /// calls SetWindowPos only when one does; while a taskbar is in a system band it checks
    /// every 4 ms instead, for at most a minute. The wait uses a high-resolution waitable
    /// timer, which does not change the system timer resolution the way timeBeginPeriod would.
    /// </summary>
    internal sealed class TopmostGuard : IDisposable
    {
        private readonly IntPtr _window;
        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new(false);
        private volatile bool _disposed;
        private long _untilMs;
        // Replaced as a whole (never mutated), so the guard thread always reads a complete set.
        private volatile IntPtr[] _rivals = Array.Empty<IntPtr>();

        /// <summary>Set while the window must not be raised (its context menu is open).</summary>
        public volatile bool Suspended;

        public TopmostGuard(IntPtr window)
        {
            _window = window;
            _thread = new Thread(Run) { IsBackground = true, Name = "TopmostGuard" };
            _thread.Start();
        }

        /// <summary>Watches <paramref name="rivals"/> for the next <paramref name="durationMs"/>.</summary>
        public void Watch(IntPtr[] rivals, int durationMs)
        {
            _rivals = rivals;
            Interlocked.Exchange(ref _untilMs, Environment.TickCount64 + durationMs);
            _wake.Set();
        }

        /// <summary>Ends the current watch early (another window became active).</summary>
        public void Stop() => Interlocked.Exchange(ref _untilMs, 0);

        private void Run()
        {
            IntPtr timer = CreateWaitableTimerExW(IntPtr.Zero, null,
                CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            try
            {
                while (!_disposed)
                {
                    // A guard can be disposed while the app keeps running (the second bar's).
                    try { _wake.WaitOne(); }
                    catch (ObjectDisposedException) { break; }
                    long watchStarted = Environment.TickCount64;
                    while (!_disposed && Environment.TickCount64 < Interlocked.Read(ref _untilMs))
                    {
                        IntPtr[] rivals = _rivals;
                        if (AnyRaised(rivals))
                        {
                            // A taskbar sits in a system band (Start, Quick Settings, the
                            // notification centre are open, or were until recently): it is
                            // drawn above every desktop window, this one included, and nothing
                            // can be done about that. Keep watching, a little more slowly,
                            // so the bar is back the moment it returns to the desktop band —
                            // which it does on its own timing, often with no event at all.
                            long now = Environment.TickCount64;
                            if (now - watchStarted < MaxRaisedWatchMs)
                                Interlocked.Exchange(ref _untilMs, Math.Max(Interlocked.Read(ref _untilMs), now + RaisedGraceMs));
                            Wait(timer, RaisedPollMs);
                            continue;
                        }

                        if (!Suspended && AnyAbove(rivals, _window))
                        {
                            // Asynchronous: posted to the window's own thread, so this thread
                            // never waits on the UI. WM_WINDOWPOSCHANGING there keeps it topmost.
                            SetWindowPos(_window, HWND_TOPMOST, 0, 0, 0, 0,
                                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
                        }
                        Wait(timer, 1);
                    }
                }
            }
            finally
            {
                if (timer != IntPtr.Zero)
                    CloseHandle(timer);
            }
        }

        // While a taskbar is up in a system band: how often to look whether it came back down
        // (well inside one frame), how long to keep watching after it did, and an upper bound
        // after the last change of the active window, so a taskbar that stays up for some
        // unforeseen reason cannot keep this thread awake for good (the bar's 1 s timer
        // remains as the safety net).
        private const int RaisedPollMs = 4;
        private const int RaisedGraceMs = 1000;
        private const int MaxRaisedWatchMs = 60_000;

        private static void Wait(IntPtr timer, int milliseconds)
        {
            if (timer != IntPtr.Zero)
            {
                long due = -10_000L * milliseconds; // relative, in 100 ns units
                if (SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                {
                    WaitForSingleObject(timer, INFINITE);
                    return;
                }
            }
            Thread.Sleep(milliseconds); // no high-resolution timer: ~15 ms steps, still correct
        }

        // ZBID_DESKTOP: the band of ordinary windows, always-on-top ones included. Windows 11
        // lifts the main taskbar into ZBID_IMMERSIVE_MOGO (6) — the Start menu's band — while
        // Start or a taskbar flyout is open, and for a while after (measured: up to ~20 s).
        private const uint DesktopBand = 1;
        private static bool _bandUnavailable;

        /// <summary>Whether any rival is currently in a band above the desktop's.</summary>
        private static bool AnyRaised(IntPtr[] rivals)
        {
            if (_bandUnavailable)
                return false;
            try
            {
                foreach (IntPtr h in rivals)
                {
                    if (GetWindowBand(h, out uint band) && band > DesktopBand)
                        return true;
                }
            }
            catch (EntryPointNotFoundException)
            {
                // GetWindowBand is not documented; should a Windows version drop it, the guard
                // just goes back to watching the z-order alone.
                _bandUnavailable = true;
            }
            return false;
        }

        /// <summary>Whether any of <paramref name="rivals"/> is above <paramref name="window"/> in the z-order.</summary>
        private static bool AnyAbove(IntPtr[] rivals, IntPtr window)
        {
            if (rivals.Length == 0)
                return false;
            // Only the topmost band sits above a topmost window, so the walk is short; the cap
            // guards against a z-order that changes under our feet.
            IntPtr h = window;
            for (int i = 0; i < 512; i++)
            {
                h = GetWindow(h, GW_HWNDPREV);
                if (h == IntPtr.Zero)
                    return false;
                if (Array.IndexOf(rivals, h) >= 0)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Stop();
            _wake.Set();
            _thread.Join(200);
            _wake.Dispose();
        }

        // --- P/Invoke ---

        private const uint GW_HWNDPREV = 3;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_ASYNCWINDOWPOS = 0x4000;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
        private const uint TIMER_ALL_ACCESS = 0x001F0003;
        private const uint INFINITE = 0xFFFFFFFF;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        // Undocumented but present since Windows 8 (it is how the shell's own z-order "bands"
        // can be read); read-only. Guarded by _bandUnavailable above.
        [DllImport("user32.dll")]
        private static extern bool GetWindowBand(IntPtr hWnd, out uint pdwBand);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWaitableTimerExW(IntPtr lpTimerAttributes, string? lpTimerName, uint dwFlags, uint dwDesiredAccess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetWaitableTimer(IntPtr hTimer, ref long pDueTime, int lPeriod, IntPtr pfnCompletionRoutine, IntPtr lpArgToCompletionRoutine, bool fResume);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);
    }
}
