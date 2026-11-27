using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SystemBarIndicator.Configuration;
using SystemBarIndicator.Models;
using SystemBarIndicator.Monitoring;
using SystemBarIndicator.Sensors;
using SystemBarIndicator.Util;

namespace SystemBarIndicator
{
    internal static class Program
    {
        /// <summary>
        /// Set by a second launch to ask the running instance to put its taskbar button back.
        /// Without it a Start-menu click on an app in tray-only mode would look like nothing
        /// happened.
        /// Works between instances at the same elevation level — which is the normal case: the
        /// installed shortcuts all go through the scheduled task, a plain copy starts the exe.
        /// </summary>
        internal const string ShowBarEventName = @"Local\SystemBarIndicator_ShowBar";

        [STAThread]
        private static bool HandOverToLauncher()
        {
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    if (new System.Security.Principal.WindowsPrincipal(identity)
                        .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                        return false; // already elevated: nothing to gain
                }

                string launcher = System.IO.Path.Combine(AppContext.BaseDirectory, StartupCommand.LauncherFileName);
                if (!System.IO.File.Exists(launcher))
                    return false;

                var (file, arguments) = StartupCommand.LauncherCommand(launcher, Environment.SystemDirectory);
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = AppContext.BaseDirectory
                });
                return process != null;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or System.IO.IOException
                or InvalidOperationException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Better a bar without temperatures than no bar.
                return false;
            }
        }

        static void Main()
        {
            // Started by the "start with Windows" entry (StartupCommand): that entry names this
            // exe so that Task Manager lists the app by name, but it starts it WITHOUT
            // administrator rights. Where the elevated scheduled task is set up (launch.vbs next
            // to the exe), pass the start on to it and leave; otherwise carry on as started.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), StartupCommand.AutostartArgument) >= 0 && HandOverToLauncher())
                return;

            // One instance per session: a second launch (including a double-click on the
            // shortcut) simply exits, so the app never runs twice.
            System.Threading.Mutex instanceLock;
            bool isNewInstance;
            try
            {
                instanceLock = new System.Threading.Mutex(initiallyOwned: true, @"Local\SystemBarIndicator_SingleInstance", out isNewInstance);
            }
            catch (UnauthorizedAccessException)
            {
                // An instance is already running at another elevation level; the signal will
                // most likely be refused as well, but it costs nothing to try.
                SignalRunningInstance();
                return;
            }

            using (instanceLock)
            {
                if (!isNewInstance)
                {
                    SignalRunningInstance();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.Run(new MainForm());
            }
        }

        private static void SignalRunningInstance()
        {
            try
            {
                if (System.Threading.EventWaitHandle.TryOpenExisting(ShowBarEventName, out var signal))
                {
                    using (signal)
                        signal.Set();
                }
            }
            catch (UnauthorizedAccessException)
            {
                // The running instance is elevated and this one is not (or the other way round).
            }
            catch (System.IO.IOException)
            {
            }
        }
    }

    public class MainForm : Form
    {
        public enum TaskbarEdge { Bottom, Top }

        // --- Win32: window management ---
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private delegate void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint idEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventProc lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string lpszClass, string? lpszWindow);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        [DllImport("shell32.dll", CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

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

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private const uint ABM_GETTASKBARPOS = 0x00000005;
        private const uint ABE_TOP = 1;
        private const uint ABE_BOTTOM = 3;

        private const int WM_NCHITTEST = 0x0084;
        private const int HTCAPTION = 2;
        private const int HTCLIENT = 1; // "Lock position": no drag loop, see WM_NCHITTEST
        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const int WM_DISPLAYCHANGE = 0x007E;
        // The window returns HTCAPTION for any hit-test, so the system turns a press straight
        // into SC_MOVE: client-area WM_LBUTTONDOWN/UP never occur, the non-client
        // WM_NCLBUTTONUP is swallowed, and WM_ENTERSIZEMOVE does not arrive at all for a
        // click without movement. The only place the whole gesture is visible is SC_MOVE.
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_MOVE = 0xF010;
        // The other side of that coin: the system reads the remaining title-bar gestures the same
        // way — a double-click maximizes the window and a right-click opens the system menu (which
        // offers "Maximize" as well). Both are intercepted in WndProc.
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int SC_MAXIMIZE = 0xF030;
        // Minimizing is turned into tray-only mode (SetTrayOnly): the taskbar button goes, the
        // bar stays on screen. An iconic bar would be nothing but an empty taskbar button.
        private const int SC_MINIMIZE = 0xF020;
        private const int WS_MINIMIZEBOX = 0x00020000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        // "Click-through": on a layered window it takes the window out of hit-testing entirely.
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;

        // --- Bar geometry ---
        // Text is measured without GDI+'s built-in margins (see Tight), so these are the real
        // gaps on screen.
        private const int EdgePad = 6;      // padding from the window edges
        private const int LabelGap = 4;     // between a label and its value
        private const int ValueGap = 4;     // between a load and its temperature
        private const int CellGap = 6;      // after a group, before the next divider
        private const int SeparatorGap = 6; // after a divider

        // A horizontal gap at the user's spacing (AppSettings.HorizontalSpacing: 1 = these
        // constants as they are). EdgePad is not scaled: it is the window's own margin.
        private int Gap(int standard) =>
            Math.Max(0, (int)Math.Round(standard * _gapScale));

        // The spacing of the bar being drawn: each bar has its own (DrawBar sets it first).
        private double _gapScale = AppSettings.DefaultHorizontalSpacing;

        private const string PercentTemplate = "100%"; // loads can reach three digits
        // How close (pixels at 100 %) a divider must be to one of the other row to snap onto it.
        private const int SnapDistance = 7;
        // Two rows (AppSettings.*OnSecondRow), in pixels at 96 DPI: the closest the rows come
        // ("Row spacing" 0), the room kept from the bar's top and bottom edges ("Row spacing"
        // 1), and how far a divider reaches above and below its own row's text.
        private const float RowMinGap = 2f;
        private const float RowEdgeMargin = 3f;
        private const float RowDividerReach = 4f;
        // How much wider (px at 100 %, scaled with DPI and font size) a two-row bar may get so
        // that a divider of one row lands on a divider of the other (BarRows.AlignRows).
        private const float MaxAlignGrowth = 64f;
        // Segoe UI's digits and capitals are 0.70 em tall (1434 of its 2048 units per em).
        // GDI+ reports no cap height, and the bar's font is fixed (BarTheme).
        private const float CapHeightEm = 1434f / 2048f;

        // The base smoothing coefficients are calibrated for a 1 s tick; at any other
        // interval they are recomputed (SmoothingRates).
        private const float NetAlphaPerSecond = 0.4f;
        private const float DiskAlphaPerSecond = 0.4f;
        private const float ScaleDecayPerSecond = 0.97f;


        // --- Sensors ---
        private CpuSensor? _cpuSensor;
        private readonly RamSensor _ramSensor = new();
        private DiskSensor? _diskSensor;
        private NetworkSensor? _networkSensor;
        private HardwareSensor? _hardwareSensor;
        // Runs only while the FPS section is switched on (UpdateFps), so with it off the app
        // keeps no ETW session at all. Latched unavailable once it fails (no admin rights).
        private FpsSensor? _fpsSensor;
        private bool _fpsUnavailable;
        private int _fpsTargetPid;

        // --- State and UI ---
        private readonly Timer _timer;
        private readonly Timer _topmostTimer;
        private readonly Timer _saveTimer;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _menu; // shared by the tray icon and the bar itself
        private readonly ToolStripMenuItem _barToggleItem; // "Minimize to Tray" / "Show on Taskbar"
        // Tray-only mode: the bar stays on screen but has no taskbar button (CreateParams).
        private bool _trayOnly;
        // "Click-through" as CreateParams sees it (a copy of the setting, see there).
        private bool _clickThrough;
        private readonly System.Threading.EventWaitHandle _showBarSignal;  // set by a second launch
        private readonly System.Threading.RegisteredWaitHandle _showBarWait;
        // Two autostart entries at sign-in (Install.ps1 -AutoStart plus "Start with Windows")
        // launch twice; the second launch must not take the bar out of tray-only mode.
        private const long SecondLaunchGraceMs = 30_000;
        private readonly long _startedAtMs = Environment.TickCount64;
        // Kept in a field: the hook calls back through this delegate for the whole run.
        private readonly WinEventProc _foregroundChanged;
        private IntPtr _foregroundHook;
        // Watches the taskbars for a moment after each change of the active window (see the hook).
        private TopmostGuard? _taskbarGuard;
        private const int TaskbarGuardDurationMs = 1000; // covers a press-and-release on a button
        private readonly DataHistory _history;
        private GraphOverlay? _graphOverlay;
        private SettingsForm? _settingsForm;
        // The optional copy of the bar (AppSettings.ShowSecondBar); it draws through PresentBarOn.
        private SecondBar? _secondBar;
        private Icon _appIcon;

        private readonly SensorData _current = new();

        // --- Settings ---
private readonly string _settingsPath = SettingsStore.DefaultPath;
        private AppSettings _settings;
        private BarTheme _theme;
        private bool _settingsDirty;
        // The position counts as user-defined only if the user dragged the bar themselves.
        // Otherwise the bar must follow the taskbar on every start.
        private bool _positionUserDefined;
        // A right edge from a pre-2.3.0 settings file, held through the first width fit and
        // then replaced by the left edge (TryRestoreSavedPosition).
        private int? _legacyRight;
        private bool _positionTrackingReady;

        // Sensor availability latches: once a section has appeared it never disappears, so a
        // brief sensor dropout (null → 0) does not shift the layout.
        private bool _hasCpuTemp;
        private bool _hasGpu;
        private bool _hasGpuTemp;
        private bool _hasGpuVramTemp;
        private bool _hasGpuVramUsage;
        private bool _hasPower;
        // Disk works the other way round: it is available until the counters prove otherwise
        // (they can be disabled machine-wide), and it never comes back within a run.
        private bool _diskAvailable;

        private int _pendingBarWidth; // 0 means no width adjustment is scheduled

        // Smoothing and auto-scaling for the inherently jagged network and disk indicators.
        private readonly Ema _netDownEma = new(NetAlphaPerSecond);
        private readonly Ema _netUpEma = new(NetAlphaPerSecond);
        private readonly AutoScale _netScale = new(floor: 64f, decay: ScaleDecayPerSecond);   // KB/s
        private readonly Ema _diskReadEma = new(DiskAlphaPerSecond);
        private readonly Ema _diskWriteEma = new(DiskAlphaPerSecond);
        private readonly AutoScale _diskScale = new(floor: 8f, decay: ScaleDecayPerSecond);   // MB/s

        public TaskbarEdge BarEdge { get; private set; } = TaskbarEdge.Bottom;

        /// <summary>Sensor availability — the settings window marks unavailable sections with it.</summary>
        public bool HasCpuTempSensor => _hasCpuTemp;
        public bool HasGpuSensor => _hasGpu;
        public bool HasGpuTempSensor => _hasGpuTemp;
        public bool HasGpuVramTempSensor => _hasGpuVramTemp;
        public bool HasGpuVramUsageSensor => _hasGpuVramUsage;
        public bool HasPowerSensor => _hasPower;
        public bool HasDiskSensor => _diskAvailable;
        // Unknown counts as available: the FPS session only starts while the section is on.
        public bool HasFpsSensor => !_fpsUnavailable;

        private SensorData GetCurrentData() => _current;

        public MainForm()
        {
            _history = new DataHistory(120);

            // The first start under the new name: bring the settings over from where the app
            // kept them as "SystemBar Indicator" (up to 2.3.0).
            if (SettingsStore.MigrateLegacy(_settingsPath, SettingsStore.LegacyDefaultPath, out var migrateError))
                Logger.Warn("Settings carried over from " + SettingsStore.LegacyDefaultPath);
            else if (migrateError != null)
                Logger.Error("SettingsStore.MigrateLegacy", migrateError);

            _settings = SettingsStore.Load(_settingsPath, out var settingsError);
            if (settingsError != null)
                Logger.Error("SettingsStore.Load", settingsError);

            // Before any control exists: the colour mode decides how they are all drawn.
            ApplyAppLook(_settings);

            // After the settings: with "Read graphics card sensors" off, the GPU support of the
            // hardware library must never be opened, not even once at start.
            InitSensors();

            _positionUserDefined = (_settings.BarLeft ?? _settings.BarRight).HasValue && _settings.BarTop.HasValue;
            // Before anything creates the handle: CreateParams reads them.
            _trayOnly = _settings.TrayOnly;
            _clickThrough = _settings.ClickThrough;
            _theme = BarTheme.Create(_settings);

            _appIcon = ThemedIcon(_settings.AppTheme);
            this.Icon = _appIcon;
            // Borderless, so the title is never drawn — but the taskbar button and Alt+Tab
            // show it.
            this.Text = AppIdentity.DisplayName;
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = true;
            this.TopMost = true;
            this.BackColor = _theme.Background;
            // No Form.Opacity: the window is layered and draws its own per-pixel alpha (OnPaint).
            this.DoubleBuffered = true;
            this.Size = new Size(520, 32);
            this.StartPosition = FormStartPosition.Manual;
            this.LocationChanged += (s, e) => BarMoved(this);

            // The tray icon and its menu come first: the timers below refer to the menu.
            _trayIcon = new NotifyIcon
            {
                Visible = true,
                Text = AppIdentity.DisplayName,
                Icon = _appIcon
            };
            _trayIcon.MouseClick += TrayIconClick;

            // Painted in the settings window's style (ModernMenu): the app's name on top, an
            // icon per item.
            _menu = new ContextMenuStrip();
            ModernMenu.Add(_menu, "Graphs", MenuGlyph.Graphs, (s, e) => OpenGraphOverlay());
            _barToggleItem = ModernMenu.Add(_menu, "Minimize to Tray", MenuGlyph.Taskbar,
                (s, e) => SetTrayOnly(!_trayOnly));
            ModernMenu.Add(_menu, "Settings...", MenuGlyph.Settings, (s, e) => OpenSettings());
            ModernMenu.Add(_menu, "Reset Positions", MenuGlyph.Reset, (s, e) => ResetPosition());
            _menu.Items.Add(new ToolStripSeparator());
            ModernMenu.Add(_menu, "Exit", MenuGlyph.Exit, (s, e) => { _trayIcon.Visible = false; Application.Exit(); });
            ModernMenu.Style(_menu, MenuHeaderImage(_appIcon), AppIdentity.DisplayName);
            // The toggle is relabelled every time the menu opens.
            _menu.Opening += (s, e) =>
                _barToggleItem.Text = _trayOnly ? "Show on Taskbar" : "Minimize to Tray";
            _trayIcon.ContextMenuStrip = _menu;

            // A second launch (Start menu, desktop shortcut) signals this event instead of
            // starting a second copy of the app — see Program.ShowBarEventName. Not System.Threading via a
            // using: its Timer would clash with the WinForms one used throughout this class.
            _showBarSignal = new System.Threading.EventWaitHandle(
                false, System.Threading.EventResetMode.AutoReset, Program.ShowBarEventName);
            _showBarWait = System.Threading.ThreadPool.RegisterWaitForSingleObject(
                _showBarSignal, (state, timedOut) => OnShowBarRequested(), null,
                System.Threading.Timeout.Infinite, executeOnlyOnce: false);

            _timer = new Timer { Interval = _settings.UpdateIntervalMs };
            _timer.Tick += TimerTick;
            ApplySmoothingRates(_settings.UpdateIntervalMs);
            _timer.Start();

            // Staying on top is handled by WM_WINDOWPOSCHANGING; this timer is only a rare
            // safety net (it used to run at an aggressive 200 ms interval).
            _topmostTimer = new Timer { Interval = 1000 };
            // Not while the menu is open: re-asserting HWND_TOPMOST would lift the bar above the
            // drop-down and cover it.
            _topmostTimer.Tick += (s, e) => { if (!_menu.Visible) { _secondBar?.ForceTopMost(); ForceTopMost(); } };
            _topmostTimer.Start();

            // Windows lifts the taskbars above every topmost window around a change of the active
            // window — the main one when one of its buttons is clicked, and ALL of them (every
            // monitor) when the Start menu opens or closes — and since nothing moves this window
            // then, WM_WINDOWPOSCHANGING never sees it: the bar sat covered until the timer above
            // came round, up to a second — a visible flicker. Windows reports every change of the
            // active window to an out-of-context hook as a plain message to this thread: no DLL
            // goes into other processes, nothing polls.
            //
            // Measured: one re-assert is not enough — the taskbars raise themselves once more just
            // after the foreground event, without any event of their own, and a 15 ms timer still
            // let one frame through. So after every change of the active window TopmostGuard
            // watches the taskbars at millisecond resolution for TaskbarGuardDurationMs, raising
            // the bar only when one of them actually got above it.
            _foregroundChanged = (hook, eventType, hwnd, idObject, idChild, thread, time) =>
            {
                if (!IsHandleCreated)
                    return;
                if (!_menu.Visible)
                    ForceTopMost();

                _taskbarGuard ??= new TopmostGuard(Handle);
                IntPtr[] taskbars = TaskbarWindows();
                _taskbarGuard.Watch(taskbars, TaskbarGuardDurationMs);

                // The second bar gets the same treatment, through a guard of its own.
                if (_secondBar != null)
                {
                    if (!_menu.Visible)
                        _secondBar.ForceTopMost();
                    _secondBar.WatchTaskbars(taskbars, TaskbarGuardDurationMs);
                }
            };
            _menu.Opened += (s, e) =>
            {
                if (_taskbarGuard != null) _taskbarGuard.Suspended = true;
                _secondBar?.SetGuardSuspended(true);
            };
            _menu.Closed += (s, e) =>
            {
                if (_taskbarGuard != null) _taskbarGuard.Suspended = false;
                _secondBar?.SetGuardSuspended(false);
            };
            _foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _foregroundChanged, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            if (_foregroundHook == IntPtr.Zero)
                Logger.Warn("SetWinEventHook(EVENT_SYSTEM_FOREGROUND) failed; the 1 s timer keeps the bar on top.");

            // Settings writes are deferred: dragging the bar and moving a slider must not
            // cause a storm of disk writes.
            _saveTimer = new Timer { Interval = 1500 };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); FlushSettings(); };
        }

        private void InitSensors()
        {
            try { _cpuSensor = new CpuSensor(); }
            catch (Exception ex) { Logger.Error("CpuSensor.init", ex); }

            try { _diskSensor = new DiskSensor(); }
            catch (Exception ex)
            {
                // Expected where the performance-counter service is disabled: the section is
                // hidden rather than drawn as permanently idle.
                if (PerfCounters.IsExpectedFailure(ex))
                    Logger.Warn($"disk performance counters unavailable ({PerfCounters.Describe(ex)}); " +
                                "disk activity will not be shown");
                else
                    Logger.Error("DiskSensor.init", ex);
            }

            _diskAvailable = _diskSensor?.Available == true;

            try { _networkSensor = new NetworkSensor(); }
            catch (Exception ex) { Logger.Error("NetworkSensor.init", ex); }

            try { _hardwareSensor = new HardwareSensor(readGpu: _settings.ReadGpuSensors); }
            catch (Exception ex) { Logger.Error("HardwareSensor.init", ex); }
        }

        // The icon is embedded in the assembly as a resource (see EmbeddedResource in the
        // .csproj). It is a multi-size .ico: Windows picks the right frame itself (16 px for
        // the tray, larger ones for the window and taskbar).
        private static Icon LoadAppIcon()
        {
            using var stream = typeof(MainForm).Assembly
                .GetManifestResourceStream("SystemBarIndicator.appicon.ico");
            return stream != null ? new Icon(stream) : SystemIcons.Application;
        }

        // The icon in an app theme's colours. Aurora is the icon file itself; the others are
        // drawn (PulseIcon). Only what the running app shows can follow the theme - taskbar
        // button, tray, menu header, the settings window's title bar; shortcuts and the Start
        // menu show the exe's own icon.
        private static Icon ThemedIcon(string? themeName)
        {
            UiPalette.Theme theme = UiPalette.ThemeNamed(themeName);
            if (theme.Name == UiPalette.Themes[0].Name)
                return LoadAppIcon();
            try
            {
                return PulseIcon.Create(theme);
            }
            catch (Exception ex)
            {
                Logger.Error("ThemedIcon", ex);
                return LoadAppIcon();
            }
        }

        private static Bitmap MenuHeaderImage(Icon icon)
        {
            using var small = new Icon(icon, 16, 16);
            return small.ToBitmap();
        }

        // Swaps the icon everywhere it is shown, after a theme change.
        private void ApplyThemedIcon(string? themeName)
        {
            Icon old = _appIcon;
            _appIcon = ThemedIcon(themeName);
            this.Icon = _appIcon;
            _trayIcon.Icon = _appIcon;
            if (_secondBar != null && !_secondBar.IsDisposed)
                _secondBar.Icon = _appIcon;
            if (_menu.Items.Count > 0)
            {
                Image? before = _menu.Items[0].Image;
                _menu.Items[0].Image = MenuHeaderImage(_appIcon);
                before?.Dispose();
            }
            old.Dispose();
        }

        /// <summary>
        /// Taskbar presence. In normal mode: adds WS_MINIMIZEBOX — with FormBorderStyle.None
        /// WinForms never fills in the title-bar button styles (the same reason MaximizeBox
        /// cannot be used, see WndProc), and without it a click on the taskbar button cannot
        /// minimize the window. In tray-only mode: a tool window, which gets neither a taskbar
        /// button nor an Alt+Tab entry. WS_EX_APPWINDOW has to go as well — WinForms sets it
        /// because ShowInTaskbar stays true, and it would win over WS_EX_TOOLWINDOW. Applied at
        /// handle creation, and at runtime by SetTrayOnly. Always layered: the bar draws its own
        /// per-pixel alpha (OnPaint, LayeredWindow).
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= LayeredWindow.WS_EX_LAYERED;
                // Not _settings: WinForms reads CreateParams already in the base constructor,
                // before this class has loaded its settings (it is still null then).
                if (_clickThrough)
                    cp.ExStyle |= WS_EX_TRANSPARENT; // the mouse goes to whatever is underneath
                if (_trayOnly)
                {
                    cp.ExStyle |= WS_EX_TOOLWINDOW;
                    cp.ExStyle &= ~WS_EX_APPWINDOW;
                }
                else
                {
                    cp.Style |= WS_MINIMIZEBOX;
                }
                return cp;
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            PositionOnTaskbar();
            TryRestoreSavedPosition();
            _positionTrackingReady = true;
            SyncSecondBar();
            // "--settings" on the command line opens the settings window straight away — for
            // working on that window without going through the tray menu each time.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--settings") >= 0)
                BeginInvoke(new Action(OpenSettings));
            // "--graphs" opens the graph pop-up, same purpose.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--graphs") >= 0)
                BeginInvoke(new Action(() => OpenGraphOverlay()));
            // "--menu" pops the right-click menu up in the middle of the screen, same purpose.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--menu") >= 0)
            {
                Rectangle screen = Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 800, 600);
                BeginInvoke(new Action(() => _menu.Show(new Point(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2))));
            }
            UpdateData();
            MaybeShowPerfCounterNotice();
        }

        /// <summary>
        /// Tells the user once why the disk section is missing. Deliberately narrow: it fires
        /// only when something visible was actually lost — CPU load survives on the
        /// GetSystemTimes fallback, so a working CPU section must not be called "limited".
        /// The notice is not a repair instruction either: a failed counter can mean disabled,
        /// damaged or unreadable counters, and those need different fixes (see the README).
        /// A tray balloon can be suppressed by Windows, so the settings "(n/a)" marker and the
        /// README remain the durable explanation.
        /// </summary>
        private void MaybeShowPerfCounterNotice()
        {
            if (_diskAvailable)
            {
                // Counters are healthy: re-arm, so a later breakage is reported again.
                if (_settings.PerfCounterNoticeShown)
                {
                    _settings.PerfCounterNoticeShown = false;
                    MarkSettingsDirty();
                }
                return;
            }

            if (_settings.PerfCounterNoticeShown || !_settings.ShowDisk)
                return;

            _settings.PerfCounterNoticeShown = true;
            MarkSettingsDirty();

            _trayIcon.ShowBalloonTip(10000, AppIdentity.DisplayName,
                "Windows performance counters are unavailable, so disk activity cannot be shown. " +
                "CPU usage is measured another way and is unaffected — see Troubleshooting in the README.",
                ToolTipIcon.Info);
        }

        private void PositionOnTaskbar()
        {
            // The real width is fitted to the content after the first measurement
            // (ApplyBarWidth); the current one is used here so "Reset Position" does not
            // snap back to the initial 520.
            int barWidth = this.Width;
            const int margin = 10;

            var abd = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
            if (SHAppBarMessage(ABM_GETTASKBARPOS, ref abd) != IntPtr.Zero)
            {
                RECT rc = abd.rc;
                bool horizontal = abd.uEdge == ABE_TOP || abd.uEdge == ABE_BOTTOM;

                if (horizontal)
                {
                    int tbH = rc.Bottom - rc.Top;
                    int height = Math.Max(tbH - 4, 28);
                    this.Size = new Size(barWidth, height);
                    this.Location = new Point(rc.Right - barWidth - margin, rc.Top + (tbH - height) / 2);
                    BarEdge = abd.uEdge == ABE_TOP ? TaskbarEdge.Top : TaskbarEdge.Bottom;
                }
                else
                {
                    // Vertical taskbar (left/right, Windows 10): dock to the bottom edge of
                    // the screen's working area.
                    var wa = SystemInformation.WorkingArea;
                    this.Size = new Size(barWidth, 30);
                    this.Location = new Point(wa.Right - barWidth - margin, wa.Bottom - 34);
                    BarEdge = TaskbarEdge.Bottom;
                }
            }
            else
            {
                int sw = GetSystemMetrics(SM_CXSCREEN);
                int sh = GetSystemMetrics(SM_CYSCREEN);
                this.Size = new Size(barWidth, 32);
                this.Location = new Point(sw - barWidth - margin, sh - 40);
                BarEdge = TaskbarEdge.Bottom;
            }

            ForceTopMost();
        }

        /// <summary>
        /// Returns the bar to where the user left it: its LEFT edge and top. The window width is
        /// still the initial estimate and is fitted to the content after the first frame, and
        /// that fit (<see cref="ApplyPendingBarWidth"/>) holds the left edge. The height is not
        /// restored — it is derived from the taskbar.
        ///
        /// A file from before 2.3.0 has the right edge instead (the bar was anchored by it):
        /// that is restored by the right edge once more, the first width fit keeps holding it
        /// (<see cref="_legacyRight"/>), and the left edge the bar ends up at is saved.
        /// </summary>
        private void TryRestoreSavedPosition()
        {
            if (!_settings.BarTop.HasValue)
                return;
            if (!_settings.BarLeft.HasValue)
            {
                if (!_settings.BarRight.HasValue)
                    return;
                _legacyRight = _settings.BarRight;
                this.Location = new Point(_settings.BarRight.Value - this.Width, _settings.BarTop.Value);
                UpdateBarEdgeFromPosition();
                ForceTopMost();
                return;
            }

            var screens = ScreenBounds();
            var candidate = new Rectangle(_settings.BarLeft.Value, _settings.BarTop.Value, this.Width, this.Height);

            if (!WindowPlacement.IsUsable(candidate, screens))
            {
                var clamped = WindowPlacement.ClampToScreens(candidate, screens);
                if (!WindowPlacement.IsUsable(clamped, screens))
                {
                    Logger.Warn($"Saved bar position is unreachable ({candidate}); docking to the taskbar.");
                    return;
                }

                // Remember the repaired position, otherwise the file would keep an
                // unreachable point forever and the clamp would repeat on every start.
                Logger.Warn($"Saved bar position adjusted to the current screens: {candidate} → {clamped}.");
                candidate = clamped;
                _settings.BarLeft = clamped.Left;
                _settings.BarTop = clamped.Top;
                MarkSettingsDirty();
            }

            this.Location = candidate.Location;
            UpdateBarEdgeFromPosition();
            ForceTopMost();
        }

        /// <summary>
        /// Which way the overlay opens is decided from the bar's actual position: once
        /// dragged into the top half of the screen, the graphs must drop downwards.
        /// </summary>
        private void UpdateBarEdgeFromPosition()
        {
            var area = Screen.FromRectangle(this.Bounds).WorkingArea;
            BarEdge = this.Top + this.Height / 2 < area.Top + area.Height / 2
                ? TaskbarEdge.Top
                : TaskbarEdge.Bottom;
        }

        internal static Rectangle[] ScreenBounds()
        {
            var screens = Screen.AllScreens;
            var bounds = new Rectangle[screens.Length];
            for (int i = 0; i < screens.Length; i++)
                bounds[i] = screens[i].Bounds;
            return bounds;
        }

        /// <summary>
        /// Every taskbar: the main monitor's ("Shell_TrayWnd") and one per further monitor
        /// ("Shell_SecondaryTrayWnd"). Looked up afresh on each change of the active window, so
        /// a monitor plugged in or an Explorer restart is picked up by itself.
        /// </summary>
        private static IntPtr[] TaskbarWindows()
        {
            var taskbars = new System.Collections.Generic.List<IntPtr>(4);
            IntPtr main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero)
                taskbars.Add(main);
            IntPtr secondary = IntPtr.Zero;
            for (int i = 0; i < 16; i++) // a cap, in case the window list changes underfoot
            {
                secondary = FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null);
                if (secondary == IntPtr.Zero)
                    break;
                taskbars.Add(secondary);
            }
            return taskbars.ToArray();
        }

        private void ForceTopMost()
        {
            SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        private void TimerTick(object? sender, EventArgs e)
        {
            UpdateData();
        }

        private void UpdateData()
        {
            try
            {
                _current.CpuUsage = _cpuSensor?.GetUsage() ?? 0f;

                if (_hardwareSensor != null)
                {
                    _hardwareSensor.Update();
                    _current.CpuTemperature = _hardwareSensor.GetCpuTemperature() ?? 0f;
                    _current.GpuUsage = _hardwareSensor.GetGpuUsage() ?? 0f;
                    _current.GpuTemperature = _hardwareSensor.GetGpuTemperature() ?? 0f;
                    _current.GpuVramTemperature = _hardwareSensor.GetGpuVramTemperature() ?? 0f;
                    _current.GpuVramUsage = _hardwareSensor.GetGpuVramUsage() ?? 0f;
                    _current.PowerWatts = _hardwareSensor.GetPowerWatts() ?? 0f;

                    var gpuMem = _hardwareSensor.GetGpuMemory();
                    if (gpuMem.HasValue)
                    {
                        _current.GpuMemoryUsed = gpuMem.Value.used ?? 0f;
                        _current.GpuMemoryTotal = gpuMem.Value.total ?? 0f;
                    }
                }

                _hasCpuTemp |= _current.CpuTemperature > 0f;
                _hasGpu |= _current.GpuUsage > 0f || _current.GpuTemperature > 0f;
                _hasGpuTemp |= _current.GpuTemperature > 0f;
                _hasGpuVramTemp |= _current.GpuVramTemperature > 0f;
                _hasGpuVramUsage |= _current.GpuVramUsage > 0f;
                _hasPower |= _current.PowerWatts > 0f;

                var ram = _ramSensor.GetInfo();
                _current.RamUsage = ram.usagePercent;
                _current.RamUsed = ram.usedBytes;
                _current.RamTotal = ram.totalBytes;

                // Its own try: a failure here must not cost the rest of the tick (disk, network,
                // the tray text, the repaint and the history) — the same rule as for the
                // performance counters. A sensor that throws is given up for the run.
                try
                {
                    UpdateFps();
                }
                catch (Exception ex)
                {
                    Logger.Error("UpdateFps", ex);
                    _fpsUnavailable = true;
                    _fpsSensor?.Dispose();
                    _fpsSensor = null;
                    _current.Fps = 0f;
                }

                if (_diskSensor != null)
                {
                    var disk = _diskSensor.GetInfo();
                    _current.DiskRead = disk.readMBps;
                    _current.DiskWrite = disk.writeMBps;
                    _current.DiskUsagePercent = disk.usagePercent;
                    // The sensor gives up permanently if its counters break mid-run.
                    _diskAvailable &= _diskSensor.Available;
                }

                float dskR = _diskReadEma.Update(_current.DiskRead);
                float dskW = _diskWriteEma.Update(_current.DiskWrite);
                _diskScale.Update(Math.Max(dskR, dskW));

                if (_networkSensor != null)
                {
                    var net = _networkSensor.GetInfo();
                    _current.NetDown = net.downloadKBps;
                    _current.NetUp = net.uploadKBps;
                }

                // Smooth the instantaneous rate and update the shared bar scale from the peak.
                float netDl = _netDownEma.Update(_current.NetDown);
                float netUl = _netUpEma.Update(_current.NetUp);
                _netScale.Update(Math.Max(netDl, netUl));

                _trayIcon.Text = string.Format("CPU: {0:F0}% | RAM: {1:F0}% | GPU: {2:F0}%",
                    _current.CpuUsage, _current.RamUsage, _current.GpuUsage);

                this.Invalidate();
                _secondBar?.Invalidate();

                _history.Add(new DataPoint
                {
                    Timestamp = DateTime.Now,
                    CpuUsage = _current.CpuUsage,
                    CpuTemperature = _current.CpuTemperature,
                    GpuUsage = _current.GpuUsage,
                    GpuTemperature = _current.GpuTemperature,
                    GpuVramTemperature = _current.GpuVramTemperature,
                    GpuVramUsage = _current.GpuVramUsage,
                    RamUsage = _current.RamUsage,
                    DiskRead = _current.DiskRead,
                    DiskWrite = _current.DiskWrite,
                    NetDown = _current.NetDown,
                    NetUp = _current.NetUp,
                    // Capped like the label ("999"): a game menu running at 2000 fps would
                    // otherwise flatten the chart for the next two minutes.
                    Fps = Math.Min(_current.Fps, 999f),
                    PowerWatts = _current.PowerWatts
                });
            }
            catch (Exception ex)
            {
                Logger.Error("UpdateData", ex);
            }
        }

        /// <summary>
        /// FPS of the app in front. The ETW session (FpsSensor) exists only while the section is
        /// on, so switching FPS off in the settings also switches the tracing off.
        /// </summary>
        /// <summary>
        /// The colour of a live chart or gauge, by the chart's title: the colour that value has
        /// on the bar right now (its load level through the Colours setting, or its disk /
        /// network colour). Used by the settings window's gauges.
        /// </summary>
        internal Color ChartColour(string title, SensorData d) => title switch
        {
            "CPU" => ValueColor(ValueKind.Cpu, LoadLevels.FromUsagePercent(d.CpuUsage)),
            "CPU temperature" => ValueColor(ValueKind.CpuTemp, LoadLevels.FromTemperature(d.CpuTemperature)),
            "GPU" => ValueColor(ValueKind.Gpu, LoadLevels.FromUsagePercent(d.GpuUsage)),
            "GPU temperature" => ValueColor(ValueKind.GpuTemp, LoadLevels.FromTemperature(d.GpuTemperature)),
            "VRAM" => ValueColor(ValueKind.Vram, LoadLevels.FromUsagePercent(d.GpuVramUsage)),
            "VRAM temperature" => ValueColor(ValueKind.VramTemp, LoadLevels.FromTemperature(d.GpuVramTemperature)),
            "RAM" => ValueColor(ValueKind.Ram, LoadLevels.FromRamPercent(d.RamUsage)),
            "Power (CPU + GPU)" => ValueColor(ValueKind.Power, LoadLevels.FromPower(d.PowerWatts, _settings.PsuWatts)),
            "Disk read" => FlowColor(FlowKind.DiskRead),
            "Disk write" => FlowColor(FlowKind.DiskWrite),
            "Network download" => FlowColor(FlowKind.NetDown),
            "Network upload" => FlowColor(FlowKind.NetUp),
            _ => UiPalette.Current.Accent,
        };

        private void UpdateFps()
        {
            // Either bar may be the one showing it: the second bar can have a layout of its own.
            bool shown = _settings.ShowFps ||
                (_settings.ShowSecondBar && _settings.LayoutFor(secondBar: true).Find(BarItems.Fps) != null);
            if (!shown || _fpsUnavailable)
            {
                if (_fpsSensor != null)
                {
                    _fpsSensor.Dispose();
                    _fpsSensor = null;
                }
                _current.Fps = 0f;
                return;
            }

            if (_fpsSensor == null)
            {
                try { _fpsSensor = new FpsSensor(); }
                catch (Exception ex) { Logger.Error("FpsSensor.init", ex); }
                _fpsTargetPid = 0;
            }
            if (_fpsSensor == null || !_fpsSensor.Available)
            {
                // No admin rights (or tracing refused): stop trying; the sensor logged why.
                _fpsUnavailable = true;
                _fpsSensor?.Dispose();
                _fpsSensor = null;
                _current.Fps = 0f;
                return;
            }

            int pid = ForegroundAppProcessId();
            if (pid != 0 && pid != _fpsTargetPid)
            {
                _fpsTargetPid = pid;
                _fpsSensor.TargetProcessId = pid;
            }
            // Averaged over the poll interval, like every other measurement: at 2 s the frames of
            // the last 2 s, at 0.5 s those of the last half second.
            _current.Fps = _fpsSensor.GetFps(_settings.UpdateIntervalMs / 1000.0);
        }

        /// <summary>
        /// The process whose frames are counted: the foreground window's — except windows that
        /// only take the focus for a moment on the way back to the game, for which this returns
        /// 0, meaning "keep measuring the previous app": this app itself (a click on the bar),
        /// and the shell — the taskbars, the desktop, the tray overflow (all explorer.exe, the
        /// taskbar's process) and the Start menu, Search, notification and quick-settings
        /// panes, Task View and Alt+Tab (their own hosts, recognised by window class).
        /// Only window handles and process ids are read: no process is ever opened, which
        /// keeps this invisible to anti-cheat software.
        /// </summary>
        private static int ForegroundAppProcessId()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return 0;
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == (uint)Environment.ProcessId)
                return 0;

            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar != IntPtr.Zero)
            {
                GetWindowThreadProcessId(taskbar, out uint shellPid);
                if (pid == shellPid)
                    return 0;
            }

            var name = new System.Text.StringBuilder(64);
            if (GetClassName(hwnd, name, name.Capacity) > 0 && TransientShellClasses.Contains(name.ToString()))
                return 0;
            return (int)pid;
        }

        // Shell surfaces outside explorer.exe that take the focus only briefly.
        private static readonly System.Collections.Generic.HashSet<string> TransientShellClasses = new(StringComparer.Ordinal)
        {
            "Windows.UI.Core.CoreWindow",        // Start, Search, notification / quick settings
            "XamlExplorerHostIslandWindow",      // Task View, Alt+Tab, snap layouts
            "MultitaskingViewFrame",
            "TaskSwitcherWnd",
            "ForegroundStaging",
        };

        // 'at' is the bar that was clicked: the graphs open there, or move there when they are
        // open at the other bar. null (tray icon, menu) is a plain open/close at the main bar.
        private void OpenGraphOverlay(Form? at = null)
        {
            if (_graphOverlay == null || _graphOverlay.IsDisposed)
            {
                _graphOverlay = new GraphOverlay(_history, GetCurrentData, at ?? this, _theme, _settings, this);
                _graphOverlay.PositionAboveParent();
                _graphOverlay.FormClosed += (s, e) => { _graphOverlay = null; };
                _graphOverlay.Show();
            }
            else if (at != null && _graphOverlay.AnchorBar != at)
            {
                _graphOverlay.AnchorTo(at);
            }
            else
            {
                _graphOverlay.Close();
                _graphOverlay = null;
            }
        }

        internal void ShowBarMenu(Form bar)
        {
            // A drop-down whose owner is not the foreground window does not close on a click
            // outside it, so the bar is pulled forward first.
            SetForegroundWindow(bar.Handle);
            _menu.Show(Cursor.Position);
        }

        private void TrayIconClick(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenGraphOverlay();
            }
        }

        // --- Tray-only mode ---

        /// <summary>
        /// Moves the app between the taskbar and the tray. Only the taskbar button (and the
        /// Alt+Tab entry) comes and goes: the bar stays on screen in both modes, and polling,
        /// the tooltip and the history never stop.
        ///
        /// The styles come from CreateParams. The shell decides on a taskbar button only when a
        /// window is shown, so the change needs the documented hide / restyle / show round trip
        /// ("Managing Taskbar Buttons"); the show does not activate, so the app the user was in
        /// keeps the focus. Deliberately not ShowInTaskbar = false: that recreates the handle,
        /// which changes the HWND and destroys owned windows such as an open settings window.
        /// The graph overlay is a separate, unowned window that tracks the bar's bounds, which
        /// do not change here, so it simply stays open.
        /// </summary>
        private void SetTrayOnly(bool trayOnly)
        {
            if (_trayOnly == trayOnly)
                return;

            _trayOnly = trayOnly;
            _settings.TrayOnly = trayOnly;
            MarkSettingsDirty();

            if (!IsHandleCreated)
                return; // CreateParams applies it when the handle is created

            bool wasVisible = Visible;
            try
            {
                if (wasVisible)
                    ShowWindow(Handle, SW_HIDE);
                UpdateStyles();
            }
            finally
            {
                // Whatever happened above, the bar must not be left hidden: with no taskbar
                // button, only a restart would bring it back.
                if (wasVisible)
                {
                    ShowWindow(Handle, SW_SHOWNOACTIVATE);
                    ForceTopMost();
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// A second launch asked for the app: put the taskbar button back — unless this run has
        /// only just started, which means two autostart entries fired at sign-in rather than a
        /// user asking (SecondLaunchGraceMs). Arrives on a thread-pool thread, possibly while the
        /// window is closing, so it only hands over to the UI thread.
        /// </summary>
        private void OnShowBarRequested()
        {
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(() =>
                    {
                        if (Environment.TickCount64 - _startedAtMs < SecondLaunchGraceMs)
                            return;
                        SetTrayOnly(false);
                        _secondBar?.ForceTopMost();
                        ForceTopMost();
                    }));
            }
            catch (InvalidOperationException)
            {
                // The handle went away between the check and the call: the app is exiting.
            }
        }

        /// <summary>
        /// A minimize that does not arrive as SC_MINIMIZE — shell-wide ones such as Win+M, Win+D
        /// or the Show-desktop corner, which minimize windows directly — is simply undone: the
        /// bar stays on screen and its mode stays as it was. Only minimizing the bar itself (its
        /// taskbar button, the menu) means tray-only. Restored without activation (setting
        /// WindowState would take the focus), and deferred out of the resize being processed.
        /// </summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // The presented frame has the old size until the next one (the width follows the
            // content, ApplyPendingBarWidth).
            Invalidate();
            if (WindowState == FormWindowState.Minimized)
            {
                BeginInvoke(new Action(() =>
                {
                    if (WindowState == FormWindowState.Minimized)
                        ShowWindow(Handle, SW_SHOWNOACTIVATE);
                }));
            }
        }

        // --- Settings ---

        /// <summary>A copy of the current settings — the settings window edits this one, not the live copy.</summary>
        public AppSettings CurrentSettings => _settings.Clone();

        // For the charts inside the settings window: a snapshot of the history and the live
        // readings. Same thread as the polling timer, so no locking is involved.
        internal List<DataPoint> HistoryPoints() => _history.GetPoints();
        internal SensorData CurrentData => _current;

        /// <summary>
        /// What this PC is made of, as far as it can be detected: the processor and graphics
        /// card models from the hardware library, the installed memory from Windows. Any of
        /// them may be null (no library, graphics card sensors switched off).
        /// </summary>
        internal (string? Cpu, string? Gpu, string? Memory) DetectedHardware()
        {
            string? cpu = null, gpu = null;
            try
            {
                cpu = Formatting.CleanHardwareName(_hardwareSensor?.GetCpuName());
                gpu = Formatting.CleanHardwareName(_hardwareSensor?.GetGpuName());
            }
            catch (Exception ex)
            {
                Logger.Error("DetectedHardware", ex);
            }
            return (cpu, gpu, Formatting.InstalledMemoryLabel(_current.RamTotal));
        }

        private void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Activate();
                return;
            }

            // Ownership rather than TopMost: the bar forces itself to the top of the z-order
            // once a second and would cover an ordinary window, whereas ownership fixes the
            // order reliably.
            _settingsForm = new SettingsForm(this);
            _settingsForm.FormClosed += (s, e) => { _settingsForm = null; FlushSettings(); };
            _settingsForm.Show(this);
        }

        // Closes the settings window and opens a new one in the same place — after a change of
        // the colour mode, which only newly created controls pick up.
        private void ReopenSettings()
        {
            if (_settingsForm == null || _settingsForm.IsDisposed)
                return;
            Point where = _settingsForm.Location;
            _settingsForm.Close();
            OpenSettings();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.StartPosition = FormStartPosition.Manual;
                _settingsForm.Location = where;
            }
        }

        /// <summary>
        /// Light or dark for everything that is an ordinary Windows control: the settings window
        /// and the right-click / tray menu (dark unless AppSettings.LightMode). The bar and the graphs are
        /// drawn by the app in their own theme and are not affected.
        /// </summary>
        private static void ApplyAppLook(AppSettings settings)
        {
            bool dark = !settings.LightMode;
            // The app's own palette: the menu paints from it at any time, not only while the
            // settings window is open. And the bar's accent colours (disk and network, and the
            // values in "Dynamic with app's theme") follow the theme's gradient.
            // The user's own theme, if there is one, before anything asks for it by name.
            if (settings.CustomTheme is CustomThemeColors own)
            {
                static Color C(string hex) => Color.FromArgb(255, Color.FromArgb(ColorCodec.ParseOrDefault(hex, unchecked((int)0xFF808080))));
                UiPalette.Custom = new UiPalette.Theme(UiPalette.CustomName, C(own.Window), C(own.Card), C(own.Border), C(own.Start), C(own.End), C(own.OnAccent));
            }
            UiPalette.Theme theme = UiPalette.ThemeNamed(settings.AppTheme);
            UiPalette.Current = UiPalette.For(theme.Name, light: !dark);
            BarTheme.SetAccents(theme.Start, theme.End);
            try
            {
#pragma warning disable WFO5001 // WinForms dark mode is flagged experimental in some SDKs.
                Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
            }
            catch (Exception ex)
            {
                Logger.Error("SetColorMode", ex);
            }
        }

        /// <summary>
        /// Applies the appearance settings. The bar position and its tray state are deliberately
        /// excluded: they are governed only by the bar itself (dragging, "Reset Position",
        /// "Minimize to Tray" / "Show on Taskbar"). An open settings window holds a stale
        /// snapshot, and letting it through would overwrite the position or flip the tray-only
        /// mode behind the user's back.
        /// </summary>
        public void ApplySettings(AppSettings incoming)
        {
            ArgumentNullException.ThrowIfNull(incoming);

            var next = incoming.Normalized();
            next.BarLeft = _settings.BarLeft;
            next.BarRight = _settings.BarRight;
            next.BarTop = _settings.BarTop;
            next.TrayOnly = _settings.TrayOnly;
            next.SecondBarLeft = _settings.SecondBarLeft;
            next.SecondBarRight = _settings.SecondBarRight;
            next.SecondBarTop = _settings.SecondBarTop;

            bool rebuildTheme = next.DiffersInAppearance(_settings);
            var previous = _settings;
            _settings = next;

            if (rebuildTheme)
            {
                // Swap the reference first, then dispose the old resources: drawing happens
                // synchronously on this same thread, so a half-drawn frame is impossible.
                var oldTheme = _theme;
                _theme = BarTheme.Create(next);
                _graphOverlay?.ApplyTheme(_theme, next);
                oldTheme.Dispose();
                this.BackColor = _theme.Background;
            }
            else
            {
                _graphOverlay?.ApplyTheme(_theme, next);
            }

            // Both opacities are applied by the repaint below (LayeredWindow).

            // Click-through is a window style (CreateParams); it takes effect as soon as it is
            // re-applied. "Lock position" needs nothing here: WM_NCHITTEST reads it live.
            if (_clickThrough != next.ClickThrough)
            {
                _clickThrough = next.ClickThrough;
                UpdateStyles();
            }

            if (previous.UpdateIntervalMs != next.UpdateIntervalMs)
            {
                _timer.Interval = next.UpdateIntervalMs;
                ApplySmoothingRates(next.UpdateIntervalMs);
            }

            if (previous.ReadGpuSensors != next.ReadGpuSensors)
                ApplyGpuSensors(next.ReadGpuSensors);

            // The custom theme can change without its name changing: its colours were edited.
            bool ownEdited = next.AppTheme == AppThemes.Custom && next.CustomTheme != null && !next.CustomTheme.SameAs(previous.CustomTheme);
            if (previous.LightMode != next.LightMode || previous.AppTheme != next.AppTheme || ownEdited)
            {
                ApplyAppLook(next);
                if (previous.AppTheme != next.AppTheme || ownEdited)
                    ApplyThemedIcon(next.AppTheme);
                // Controls that already exist keep the colours they were created with, so the
                // settings window is opened afresh. Deferred: this runs inside that window's
                // own checkbox handler, and it must not be closed from within it.
                if (_settingsForm != null && !_settingsForm.IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(ReopenSettings));
            }

            // The second bar: created or closed with its box, same click-through, same repaint.
            SyncSecondBar();
            _secondBar?.SetClickThrough(next.ClickThrough);

            this.Invalidate();
            _secondBar?.Invalidate();
            MarkSettingsDirty();
        }

        // --- Second bar ---

        /// <summary>Creates or closes the second bar so that it matches its setting.</summary>
        private void SyncSecondBar()
        {
            bool want = _settings.ShowSecondBar && !IsDisposed;
            if (want && _secondBar == null)
            {
                try
                {
                    _secondBar = new SecondBar(this, _settings.ClickThrough);
                    _secondBar.Show();
                }
                catch (Exception ex)
                {
                    Logger.Error("SecondBar.Show", ex);
                    _secondBar?.Dispose();
                    _secondBar = null;
                }
            }
            else if (!want && _secondBar != null)
            {
                CloseSecondBar();
            }
        }

        private void CloseSecondBar()
        {
            SecondBar? bar = _secondBar;
            _secondBar = null;
            // Graphs hanging on it go back to the main bar.
            if (bar != null && _graphOverlay != null && !_graphOverlay.IsDisposed && _graphOverlay.AnchorBar == bar)
                _graphOverlay.AnchorTo(this);
            if (bar != null && !bar.IsDisposed)
                bar.Close();
        }

        /// <summary>Draws the bar's content into another window — the second bar — and returns the content width.</summary>
        internal int PresentBarOn(Form bar, Graphics reference)
        {
            int width = 0;
            LayeredWindow.Present(bar, reference, _theme.Background,
                _settings.BackgroundOpacity, _settings.Opacity, g => width = DrawBar(g, bar.Height, secondBar: true));
            return width;
        }

        internal bool BarsLocked => _settings.LockPosition;

        internal void BarClicked(Form bar) => OpenGraphOverlay(bar);

        /// <summary>A bar moved: graphs hanging on that bar follow at once.</summary>
        internal void BarMoved(Form bar)
        {
            if (_graphOverlay != null && !_graphOverlay.IsDisposed && _graphOverlay.AnchorBar == bar)
                _graphOverlay.PositionAboveParent();
        }

        // Left edge and top; LegacyRight is the pre-2.3.0 right edge, only there until the second
        // bar has turned it into a left edge (SecondBar.ApplyPendingWidth).
        internal (int? Left, int? LegacyRight, int? Top) SecondBarSaved =>
            (_settings.SecondBarLeft, _settings.SecondBarRight, _settings.SecondBarTop);

        /// <summary>
        /// The second bar was dragged (or its old right-edge position converted): remember its
        /// left edge and top, if they actually changed.
        /// </summary>
        internal void SaveSecondBarPosition(int left, int top)
        {
            if (_settings.SecondBarLeft == left && _settings.SecondBarTop == top && _settings.SecondBarRight == null)
                return;
            _settings.SecondBarLeft = left;
            _settings.SecondBarTop = top;
            _settings.SecondBarRight = null;
            MarkSettingsDirty();
        }

        /// <summary>
        /// "Read graphics card sensors" switched live. Off: the library closes its GPU support,
        /// the readings are zeroed and the availability latches cleared, so the GPU and VRAM
        /// sections disappear at once instead of freezing at their last value. On: the latches
        /// re-arm with the first readings, exactly as at start.
        /// </summary>
        private void ApplyGpuSensors(bool read)
        {
            try
            {
                if (_hardwareSensor != null)
                    _hardwareSensor.GpuEnabled = read;
            }
            catch (Exception ex)
            {
                Logger.Error("HardwareSensor.GpuEnabled", ex);
            }

            if (!read)
            {
                _hasGpu = _hasGpuTemp = _hasGpuVramTemp = _hasGpuVramUsage = false;
                _current.GpuUsage = _current.GpuTemperature = 0f;
                _current.GpuVramTemperature = _current.GpuVramUsage = 0f;
                _current.GpuMemoryUsed = _current.GpuMemoryTotal = 0f;
            }
        }

        /// <summary>
        /// Retunes the smoothing for a new poll step: the base coefficients are calibrated
        /// for 1 s, so without this the indicators would be twice as sluggish at 0.5 s and
        /// jagged at 5 s.
        /// </summary>
        private void ApplySmoothingRates(int intervalMs)
        {
            float netAlpha = SmoothingRates.AlphaForInterval(NetAlphaPerSecond, intervalMs);
            float diskAlpha = SmoothingRates.AlphaForInterval(DiskAlphaPerSecond, intervalMs);
            float decay = SmoothingRates.DecayForInterval(ScaleDecayPerSecond, intervalMs);

            _netDownEma.Alpha = netAlpha;
            _netUpEma.Alpha = netAlpha;
            _diskReadEma.Alpha = diskAlpha;
            _diskWriteEma.Alpha = diskAlpha;
            _netScale.Decay = decay;
            _diskScale.Decay = decay;
        }

        private void MarkSettingsDirty()
        {
            _settingsDirty = true;
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void FlushSettings()
        {
            if (!_settingsDirty)
                return;

            _settingsDirty = false;
            try
            {
                SettingsStore.Save(_settingsPath, _settings);
            }
            catch (Exception ex)
            {
                Logger.Error("SettingsStore.Save", ex);
            }
        }

        // --- Bar position ---

        private void ResetPosition()
        {
            _settings.BarLeft = null;
            _settings.BarRight = null;
            _settings.BarTop = null;
            _legacyRight = null;
            _positionUserDefined = false;
            PositionOnTaskbar();
            // Both bars: the second one goes back to its spot above the first.
            _settings.SecondBarLeft = null;
            _settings.SecondBarRight = null;
            _settings.SecondBarTop = null;
            _secondBar?.Place();
            MarkSettingsDirty();
            FlushSettings();
        }

        /// <summary>
        /// End of a drag. The position is written only when it actually changed — otherwise
        /// every touch of the bar would hit the disk.
        /// </summary>
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (!_positionTrackingReady)
                return;

            if (_settings.BarLeft == this.Left && _settings.BarTop == this.Top)
                return;

            _settings.BarLeft = this.Left;
            _settings.BarTop = this.Top;
            _settings.BarRight = null; // the pre-2.3.0 form, if it was still there
            _legacyRight = null;
            _positionUserDefined = true;
            UpdateBarEdgeFromPosition();
            MarkSettingsDirty();
        }

        /// <summary>
        /// Monitor reconfiguration: the bar may have been left on a screen that is now gone.
        /// If the user never set a position, simply dock back to the taskbar.
        /// </summary>
        private void ReconcilePositionWithScreens()
        {
            if (this.IsDisposed || !this.IsHandleCreated)
                return;

            if (!_positionUserDefined)
            {
                PositionOnTaskbar();
                return;
            }

            var screens = ScreenBounds();
            if (!WindowPlacement.IsUsable(this.Bounds, screens))
            {
                var clamped = WindowPlacement.ClampToScreens(this.Bounds, screens);
                if (WindowPlacement.IsUsable(clamped, screens))
                {
                    this.Location = clamped.Location;
                    _settings.BarLeft = this.Left;
                    _settings.BarTop = this.Top;
                    _settings.BarRight = null;
                    _legacyRight = null;
                    MarkSettingsDirty();
                }
                else
                {
                    Logger.Warn("The bar no longer fits after the monitor change; returning to the taskbar.");
                    PositionOnTaskbar();
                    return;
                }
            }

            UpdateBarEdgeFromPosition();
        }

        // --- Drawing ---

        // The window is layered (CreateParams): each frame is drawn off-screen and handed to the
        // window manager with per-pixel alpha, so the background and the content get their own
        // opacities. Such a window receives no WM_PAINT, so frames are driven from Invalidate()
        // instead — every call raises OnInvalidated — and a burst of invalidations collapses into
        // one frame per message-loop turn.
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

            // The window's own DC supplies the DPI, exactly as a WM_PAINT Graphics would, so
            // every measurement in DrawBar is the same as when drawing on the window itself.
            using var reference = CreateGraphics();
            LayeredWindow.Present(this, reference, _theme.Background,
                _settings.BackgroundOpacity, _settings.Opacity, DrawMainBar);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // A layered window shows nothing until its first frame is presented.
            Invalidate();
        }

        /// <summary>
        /// Only reached with "Lock position" on: the bar is then client area (WM_NCHITTEST), so
        /// clicks arrive as ordinary mouse messages instead of being decoded in SC_MOVE and
        /// WM_NCRBUTTONUP. Same gestures as unlocked: left opens the graphs, right the menu.
        /// </summary>
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left)
                OpenGraphOverlay(this);
            else if (e.Button == MouseButtons.Right)
                ShowBarMenu(this);
        }

        /// <summary>The bar's content. Smoothing and text rendering are set by LayeredWindow.</summary>
        private void DrawMainBar(Graphics g)
        {
            int desiredWidth = DrawBar(g, this.Height, secondBar: false);

            // The content width is known only after measuring at the current DPI (slots are
            // fixed, but their pixel width depends on the monitor, and which sections exist
            // depends on the settings and the latches). The window width is adjusted outside
            // the paint loop, holding the right edge.
            if (desiredWidth != this.Width && _pendingBarWidth != desiredWidth)
            {
                // Coalescing: a single callback is queued and the last measurement wins (on a
                // DPI change the stale value is overwritten before it is applied).
                bool schedule = _pendingBarWidth == 0;
                _pendingBarWidth = desiredWidth;
                if (schedule)
                    BeginInvoke(new Action(ApplyPendingBarWidth));
            }
        }

        // Draws the content for a bar barHeight high and returns the width it needs. Shared by
        // both bars (see PresentBarOn), so it must not read this window's own size.
        private int DrawBar(Graphics g, int barHeight, bool secondBar)
        {
            var s = _settings;
            _gapScale = s.HorizontalSpacingFor(secondBar);

            // The line height is measured on the current Graphics: under PerMonitorV2 it
            // follows the DPI of whichever monitor the window is on, so it cannot be cached.
            int lineHeight = (int)Math.Ceiling(g.MeasureString("100%", _theme.MainFont).Height);

            // Groups separated by dividers, a group's values side by side:
            //   CPU 11% 60°C | GPU 0% 50°C | RAM 43% | VRAM 1% 56°C | FPS 144
            // Values sit right after their label, and the room a slot keeps for its widest
            // value ("100%") lies after the value — so the bar never changes width while the
            // numbers change. Each value goes on the top row, or on the bottom one if it is ticked
            // under "Bottom row" in the settings; the order within a row stays the same.
            var layout = s.LayoutFor(secondBar);
            var cells = new Dictionary<string, BarCell>();
            _look = s.BarLook;

            // One tile with two parts: label, its load, then its temperature — no divider between
            // the two. loadTemplate sizes the load's slot: "100%" unless the value is shown
            // another way (VRAM in GB).
            void Group(string id, string label, bool showLoad, string loadText, Brush loadBrush,
                bool showTemp, float celsius, Brush tempBrush, string loadTemplate = PercentTemplate)
            {
                if (!showLoad && !showTemp)
                    return;

                cells[id] = new BarCell(0, 0, (draw, x, y, _) =>
                {
                    x = DrawLabel(g, draw, label, x, y);
                    if (showLoad)
                    {
                        x = DrawValueSlot(g, draw, loadText, loadTemplate, loadBrush, x, y);
                        if (showTemp)
                            x += Gap(ValueGap);
                    }
                    if (showTemp)
                        x = DrawTemp(g, draw, celsius, tempBrush, x, y);
                    return x;
                });
            }

            BarSlot? cpu = layout.Find(BarItems.Cpu);
            Group(BarItems.Cpu, "CPU", cpu?.Load == true, Formatting.FormatPercent(_current.CpuUsage),
                ValueBrush(ValueKind.Cpu, LoadLevels.FromUsagePercent(_current.CpuUsage)), cpu?.Temp == true && _hasCpuTemp,
                _current.CpuTemperature, ValueBrush(ValueKind.CpuTemp, LoadLevels.FromTemperature(_current.CpuTemperature)));

            BarSlot? gpu = layout.Find(BarItems.Gpu);
            Group(BarItems.Gpu, "GPU", gpu?.Load == true && _hasGpu, Formatting.FormatPercent(_current.GpuUsage),
                ValueBrush(ValueKind.Gpu, LoadLevels.FromUsagePercent(_current.GpuUsage)), gpu?.Temp == true && _hasGpuTemp,
                _current.GpuTemperature, ValueBrush(ValueKind.GpuTemp, LoadLevels.FromTemperature(_current.GpuTemperature)));

            if (layout.Find(BarItems.Ram) != null)
            {
                // With "RAM in GB" the amount in use instead of the percentage, in its own wider
                // slot; the colour still comes from the percentage (how full the memory is).
                Group(BarItems.Ram, "RAM", true,
                    s.RamAsGigabytes ? Formatting.FormatGigabytes(_current.RamUsed, s.DecimalComma) : Formatting.FormatPercent(_current.RamUsage),
                    ValueBrush(ValueKind.Ram, LoadLevels.FromRamPercent(_current.RamUsage)), false, 0f, _theme.Value,
                    s.RamAsGigabytes ? Formatting.GigabytesSlotTemplate : PercentTemplate);
            }

            // VRAM: the percentage, or with "VRAM in GB" the amount in use on the card - coloured
            // by the percentage either way, like RAM.
            // Its temperature is a tile of its own (BarItems.VramTemp), under the same label.
            Group(BarItems.Vram, "VRAM", layout.Find(BarItems.Vram) != null && _hasGpuVramUsage,
                s.VramAsGigabytes ? Formatting.FormatGigabytesFromMegabytes(_current.GpuMemoryUsed, s.DecimalComma)
                                  : Formatting.FormatPercent(_current.GpuVramUsage),
                ValueBrush(ValueKind.Vram, LoadLevels.FromUsagePercent(_current.GpuVramUsage)),
                false, 0f, _theme.Value,
                s.VramAsGigabytes ? Formatting.GigabytesSlotTemplate : PercentTemplate);
            Group(BarItems.VramTemp, "VRAM", false, "", _theme.Value,
                layout.Find(BarItems.VramTemp) != null && _hasGpuVramTemp, _current.GpuVramTemperature,
                ValueBrush(ValueKind.VramTemp, LoadLevels.FromTemperature(_current.GpuVramTemperature)));

            // Power of the processor + graphics card in watts, coloured against the power
            // supply's rating (LoadLevels.FromPower). Latched like the temperatures: a brief
            // dropout reads "0W" instead of shifting the layout.
            if (layout.Find(BarItems.Power) != null && _hasPower)
            {
                string powerText = Formatting.FormatWatts(_current.PowerWatts);
                Brush powerBrush = ValueBrush(ValueKind.Power, LoadLevels.FromPower(_current.PowerWatts, s.PsuWatts));
                cells[BarItems.Power] = new BarCell(0, 0, (draw, x, y, _) =>
                {
                    x = DrawLabel(g, draw, "PWR", x, y);
                    return DrawValueSlot(g, draw, powerText, Formatting.PowerSlotTemplate, powerBrush, x, y);
                });
            }

            // FPS of the app in front, coloured the other way round from a load
            // (LoadLevels.FromFps: 60 or less red, 120 or more green).
            if (layout.Find(BarItems.Fps) != null && _fpsSensor != null)
            {
                bool drawing = _current.Fps >= 0.5f;
                // Nothing to measure: the refresh rate of the monitor THIS bar is on - what a
                // game could reach here. "--" if unknown.
                Form shownOn = secondBar && _secondBar != null && !_secondBar.IsDisposed ? _secondBar : this;
                int hertz = !drawing && s.FpsIdleRefreshRate && shownOn.IsHandleCreated ? Sensors.RefreshRate.For(shownOn.Handle) : 0;
                string fpsText = drawing ? Formatting.FormatFps(_current.Fps) : hertz > 0 ? Formatting.FormatFps(hertz) : "--";
                // The refresh rate is not a load, so it takes the LOW colour of the chosen mode
                // (green / the theme's first colour / "my colours" low) or, with fixed colours,
                // its own one. "--" stays plain.
                Brush fpsBrush = drawing ? ValueBrush(ValueKind.Fps, LoadLevels.FromFps(_current.Fps))
                    : hertz > 0 ? ValueBrush(ValueKind.RefreshRate, LoadLevel.Normal) : _theme.Value;
                cells[BarItems.Fps] = new BarCell(0, 0, (draw, x, y, _) =>
                {
                    x = DrawLabel(g, draw, "FPS", x, y);
                    return DrawValueSlot(g, draw, fpsText, Formatting.FpsSlotTemplate, fpsBrush, x, y);
                });
            }

            // "D" / "N", or "DSK" / "NET" with the longer labels switched on.
            string diskLabel = s.LongDiskNetworkLabels ? "DSK" : "D";
            string netLabel = s.LongDiskNetworkLabels ? "NET" : "N";

            // Disk and network: two bars each, or, with "Numbers instead of bars", the two
            // current rates, whose units switch by themselves (disk in bytes, network in bits
            // per second).
            if (layout.Find(BarItems.Disk) != null && _diskAvailable)
            {
                if (s.DiskShownAsNumbers(secondBar))
                {
                    string read = Formatting.FormatDiskRate(_current.DiskRead, s.DecimalComma);
                    string write = Formatting.FormatDiskRate(_current.DiskWrite, s.DecimalComma);
                    cells[BarItems.Disk] = new BarCell(0, 1, (draw, x, y, stretch) =>
                        DrawDualRates(g, draw, diskLabel, read, write, Formatting.DiskRateSlotTemplate,
                            FlowBrush(FlowKind.DiskRead), FlowBrush(FlowKind.DiskWrite), x, y, lineHeight, stretch));
                }
                else
                {
                    float read = _diskScale.Fraction(_diskReadEma.Value);
                    float write = _diskScale.Fraction(_diskWriteEma.Value);
                    cells[BarItems.Disk] = new BarCell(2, 0, (draw, x, y, stretch) =>
                        DrawDualBars(g, draw, diskLabel, read, write, FlowBrush(FlowKind.DiskRead), FlowBrush(FlowKind.DiskWrite), x, y, lineHeight, stretch));
                }
            }

            if (layout.Find(BarItems.Network) != null)
            {
                if (s.NetworkShownAsNumbers(secondBar))
                {
                    string down = Formatting.FormatNetworkRate(_current.NetDown, s.DecimalComma);
                    string up = Formatting.FormatNetworkRate(_current.NetUp, s.DecimalComma);
                    cells[BarItems.Network] = new BarCell(0, 1, (draw, x, y, stretch) =>
                        DrawDualRates(g, draw, netLabel, down, up, Formatting.NetworkRateSlotTemplate,
                            FlowBrush(FlowKind.NetDown), FlowBrush(FlowKind.NetUp), x, y, lineHeight, stretch));
                }
                else
                {
                    float down = _netScale.Fraction(_netDownEma.Value);
                    float up = _netScale.Fraction(_netUpEma.Value);
                    cells[BarItems.Network] = new BarCell(2, 0, (draw, x, y, stretch) =>
                        DrawDualBars(g, draw, netLabel, down, up, FlowBrush(FlowKind.NetDown), FlowBrush(FlowKind.NetUp), x, y, lineHeight, stretch));
                }
            }

            // The rows, in the order of the layout. A tile whose sensor is missing has no cell
            // and is simply left out. Each tile is as wide as the user made it: its natural
            // width plus its slot's Extra (scaled like the text) - nothing is stretched or lined
            // up automatically any more, and a shorter row just ends earlier (1.1.0).
            float extraScale = (g.DpiX / 96f) * (float)s.FontScale;
            int[] Row(List<BarSlot> slots, List<BarCell> row)
            {
                var extras = new List<int>();
                foreach (BarSlot slot in slots)
                {
                    if (cells.TryGetValue(slot.Id, out BarCell cell))
                    {
                        row.Add(cell);
                        extras.Add((int)Math.Round(slot.Extra * extraScale));
                    }
                }
                // LayoutRow's form: one amount per tile and per gap, alternating; gaps get none.
                var stretch = new int[Math.Max(1, 2 * row.Count - 1)];
                for (int i = 0; i < extras.Count; i++)
                    stretch[2 * i] = extras[i];
                return stretch;
            }

            var first = new List<BarCell>();
            var second = new List<BarCell>();
            int[] stretch1 = Row(layout.Top, first);
            int[] stretch2 = Row(layout.Bottom, second);

            int desiredWidth;
            if (_look == BarLooks.Stacked)
            {
                // Stacked: the bar's two lines hold label and value, so there is no second row -
                // every tile is in ONE row, the top row's tiles and then the bottom row's.
                // (Four lines were tried and were too cramped to read.)
                int topTiles = first.Count;
                first.AddRange(second);
                var stretch = new int[Math.Max(1, 2 * first.Count - 1)];
                for (int i = 0; i < topTiles; i++)
                    stretch[2 * i] = stretch1[2 * i];
                for (int i = 0; i < second.Count; i++)
                    stretch[2 * (topTiles + i)] = stretch2[2 * i];
                TwoRows lines = PlaceTwoRows(g, barHeight);
                desiredWidth = LayoutStacked(g, first, lines.Y1, lines.Y2, stretch) + EdgePad;
            }
            else if (first.Count == 0 || second.Count == 0)
            {
                // One row — nothing on the other one: centred in the bar's height.
                bool top = first.Count > 0;
                int y = (barHeight - lineHeight) / 2;
                desiredWidth = LayoutRow(g, top ? first : second, true, y, 0, y - 2, y + lineHeight, null, top ? stretch1 : stretch2) + EdgePad;
            }
            else
            {
                // Two rows in the same height; the bar is as wide as the wider one.
                TwoRows rows = PlaceTwoRows(g, barHeight);
                // Dividers of the two rows that are nearly under one another snap into line
                // (BarRows.SnapDividers): the tile before the one that lags grows by the
                // difference. Measured first, without drawing, with the widths as set.
                var dividers1 = new List<int>();
                var dividers2 = new List<int>();
                LayoutRow(g, first, false, rows.Y1, 0, 0, 0, dividers1, stretch1);
                LayoutRow(g, second, false, rows.Y2, 0, 0, 0, dividers2, stretch2);
                int tolerance = (int)Math.Round(SnapDistance * extraScale);
                (int[] grow1, int[] grow2) = BarRows.SnapDividers(dividers1, dividers2, tolerance);
                for (int i = 0; i < grow1.Length; i++)
                    stretch1[2 * i] += grow1[i];
                for (int i = 0; i < grow2.Length; i++)
                    stretch2[2 * i] += grow2[i];

                int width1 = LayoutRow(g, first, true, rows.Y1, 0, rows.Divider1Top, rows.Divider1Bottom, null, stretch1) + EdgePad;
                int width2 = LayoutRow(g, second, true, rows.Y2, 0, rows.Divider2Top, rows.Divider2Bottom, null, stretch2) + EdgePad;
                desiredWidth = Math.Max(width1, width2);
            }

            return desiredWidth;
        }

        // One group of the bar, between dividers. Paint draws it at x on a row whose line box
        // starts at y — or only measures it, with draw false — and returns where it ends; its
        // last argument is extra width for the group. Bars counts the bars that can take such
        // width (disk and network as bars: two each); Springs the gaps inside the group that can
        // (disk and network as numbers: one, between the two halves). Plain text has neither.
        private readonly record struct BarCell(int Bars, int Springs, Func<bool, int, int, int, int> Paint);

        // The look of the bar being drawn (AppSettings.BarLook), set at the top of DrawBar.
        // Stacked: DrawLabel does not draw - it leaves the label here for LayoutStacked to put
        // above the tile.
        private string _look = BarLooks.Classic;
        private string? _stackedLabel;

        // Where the two rows go: the top of each row's line box, and how far each row's dividers
        // reach.
        private readonly record struct TwoRows(int Y1, int Y2,
            int Divider1Top, int Divider1Bottom, int Divider2Top, int Divider2Bottom);

        // Draws one row of groups — or only measures it, with draw false — and returns where its
        // last group ends (the row's width is that plus EdgePad). Dividers go between groups
        // only, so a disabled section never leaves a dangling one. 'extra' stretches the row by
        // that many pixels: into its disk/network bars if it has any; otherwise into its gaps —
        // between its groups (a gap grows before its divider, so what follows a divider always starts the same distance after it, in both rows) and inside the
        // groups that have one (disk/network as numbers). A lone group of plain text has no gap
        // at all and simply stays left-aligned.
        // 'dividers', when given, receives the x of every divider. 'aligned', when given,
        // replaces the even split: one amount per group and per gap, alternating group, gap,
        // group, … (BarRows.AlignRows).
        private int LayoutRow(Graphics g, List<BarCell> row, bool draw, int y, int extra, int dividerTop, int dividerBottom,
            List<int>? dividers = null, int[]? aligned = null)
        {
            int bars = 0;
            int springs = 0;
            foreach (BarCell cell in row)
            {
                bars += cell.Bars;
                springs += cell.Springs;
            }
            if (bars == 0)
                springs += row.Count - 1; // the gaps between the groups
            else
                springs = 0;              // the bars take it all

            int x = EdgePad;
            int bar = 0;
            int spring = 0;
            for (int i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    int widen = aligned != null ? aligned[2 * i - 1]
                        : springs > 0 ? BarRows.Share(extra, springs, spring++) : 0;
                    x += Gap(CellGap) + widen;
                    dividers?.Add(x);
                    if (draw)
                        g.DrawLine(_theme.Separator, x, dividerTop, x, dividerBottom);
                    x += Gap(SeparatorGap);
                }

                int stretch = 0;
                if (aligned != null)
                {
                    stretch = aligned[2 * i];
                }
                else if (bars > 0)
                {
                    for (int b = 0; b < row[i].Bars; b++)
                        stretch += BarRows.Share(extra, bars, bar++);
                }
                else
                {
                    for (int sp = 0; sp < row[i].Springs; sp++)
                        stretch += BarRows.Share(extra, springs, spring++);
                }
                x = row[i].Paint(draw, x, y, stretch);
                // Plain text has nothing inside that could take the width: it becomes room after it.
                if (aligned != null && row[i].Bars == 0 && row[i].Springs == 0)
                    x += stretch;
            }
            return x;
        }

        // Two rows in the bar's height, placed by the ink of their digits and capitals rather than
        // by the taller line box (which adds the font's leading above and its descent below):
        // that way "Row spacing" runs from close together (0) to right against the bar's top and
        // bottom edges (1), and both rows fit at any DPI and font size.
        private TwoRows PlaceTwoRows(Graphics g, int barHeight)
        {
            Font font = _theme.MainFont;
            FontFamily family = font.FontFamily;
            float lineSpacing = font.GetHeight(g);
            float em = lineSpacing * family.GetEmHeight(font.Style) / family.GetLineSpacing(font.Style);
            float ascent = lineSpacing * family.GetCellAscent(font.Style) / family.GetLineSpacing(font.Style);
            float ink = em * CapHeightEm;
            float inkOffset = ascent - ink; // from the top of a line box down to its text

            float dpi = g.DpiY / 96f;
            (float top1, float top2) = BarRows.InkTops(barHeight, ink, RowEdgeMargin * dpi, RowMinGap * dpi,
                _settings.RowSpacing);

            // A row's dividers reach a little above and below its text — never past the middle
            // between the two rows, nor out of the bar.
            float reach = RowDividerReach * dpi;
            float middle = (top1 + ink + top2) / 2f;
            return new TwoRows(
                (int)Math.Round(top1 - inkOffset),
                (int)Math.Round(top2 - inkOffset),
                (int)Math.Round(Math.Max(0f, top1 - reach)),
                (int)Math.Round(Math.Min(middle - 1f, top1 + ink + reach)),
                (int)Math.Round(Math.Max(middle + 1f, top2 - reach)),
                (int)Math.Round(Math.Min(barHeight, top2 + ink + reach)));
        }

        // Changes the window width, anchored by the LEFT edge: the bar grows to the right and
        // shrinks back to the left, so a setting that changes its width never moves it off the
        // spot the user dragged it to. Two exceptions: a bar the user never placed is docked to
        // the taskbar again (its right end belongs next to the tray), and a position from a
        // pre-2.3.0 file holds its right edge this once before being saved as a left edge.
        private void ApplyPendingBarWidth()
        {
            int width = _pendingBarWidth;
            _pendingBarWidth = 0;
            if (width <= 0 || width == this.Width || this.IsDisposed || !this.IsHandleCreated)
                return;

            if (!_positionUserDefined)
            {
                this.Width = width;
                PositionOnTaskbar();
                return;
            }

            int left = _legacyRight.HasValue ? _legacyRight.Value - width : this.Left;
            var target = new Rectangle(left, this.Top, width, this.Height);
            // Growing rightwards must not push the bar off the right edge of the screen.
            target = WindowPlacement.ClampTo(target, Screen.FromRectangle(target).Bounds);
            this.SetBounds(target.X, target.Y, target.Width, target.Height);

            if (_legacyRight.HasValue)
            {
                _legacyRight = null;
                _settings.BarLeft = this.Left;
                _settings.BarRight = null;
                MarkSettingsDirty();
            }
        }

        // Disk and network are drawn as a pair of horizontal bars: ▼ read/download,
        // ▲ write/upload. The values are smoothed (EMA), the bar width is fixed and each
        // resource has its own auto-scale — which is why nothing jumps around. 'stretch' (a
        // shorter row widened to the bar's width) is split between the two bars.
        private int DrawDualBars(Graphics g, bool draw, string label, float frac1, float frac2, Brush color1, Brush color2,
            int x, int y, int lineHeight, int stretch)
        {
            float scale = (float)_settings.FontScale;
            int barW = (int)Math.Round(34 * scale);
            int barH = (int)Math.Round(8 * scale);
            int barTop = y + (lineHeight - barH) / 2;

            x = DrawLabel(g, draw, label, x, y);

            x = DrawBar(g, draw, x, barTop, barW + BarRows.Share(stretch, 2, 0), barH, frac1, color1, down: true, scale);
            x += Gap(6);
            x = DrawBar(g, draw, x, barTop, barW + BarRows.Share(stretch, 2, 1), barH, frac2, color2, down: false, scale);

            return x;
        }

        // Disk or network as two numbers (▼ read/download, ▲ write/upload) instead of two bars:
        // the same arrows, each rate in its bar's colour and in a fixed-width slot (template),
        // so the bar keeps its width while the units switch. 'stretch' (a shorter row widened
        // to the bar's width) widens the section. The room after the label — two slots, the gap
        // between them and the stretch — is cut into two equal halves, and each rate (arrow and
        // number together) is CENTRED in its half: both fill the space they have instead of
        // one hugging the label and leaving a hole before the next divider. The section's
        // width never depends on the values, only on the template and the stretch.
        private int DrawDualRates(Graphics g, bool draw, string label, string text1, string text2, string template,
            Brush color1, Brush color2, int x, int y, int lineHeight, int stretch)
        {
            int MinGap = Gap(6); // between the two rates when there is nothing to spare
            float scale = (float)_settings.FontScale;
            int barH = (int)Math.Round(8 * scale);
            int arrowTop = y + (lineHeight - barH) / 2; // where the bars would sit

            x = DrawLabel(g, draw, label, x, y);

            int Width(string text) =>
                (int)Math.Ceiling(g.MeasureString(text, _theme.MainFont, PointF.Empty, Tight).Width);
            int arrow = DrawArrow(g, false, 0, arrowTop, barH, color1, down: true, scale);
            int slot = Width(template);
            int value1 = Width(text1);
            int value2 = Width(text2);
            int total = arrow + Math.Max(slot, value1) + MinGap + stretch + arrow + Math.Max(slot, value2);

            int item1 = arrow + value1;
            int item2 = arrow + value2;
            int half = total / 2;
            int x1 = x + Math.Max(0, (half - item1) / 2);
            int x2 = x + half + Math.Max(0, (total - half - item2) / 2);
            // A value wider than its slot: never overlap, never run past the section.
            x2 = Math.Min(Math.Max(x2, x1 + item1 + MinGap), x + total - item2);

            int text1At = DrawArrow(g, draw, x1, arrowTop, barH, color1, down: true, scale);
            int text2At = DrawArrow(g, draw, x2, arrowTop, barH, color2, down: false, scale);
            if (draw)
            {
                g.DrawString(text1, _theme.MainFont, color1, text1At, y, Tight);
                g.DrawString(text2, _theme.MainFont, color2, text2At, y, Tight);
            }
            return x + total;
        }

        // The coloured ▼ or ▲ in front of a bar or a rate, centred on a band h high from top;
        // returns where the bar or the number starts.
        private static int DrawArrow(Graphics g, bool draw, int x, int top, int h, Brush color, bool down, float scale)
        {
            float ts = 3f * scale;
            if (draw)
            {
                float cx = x + ts;
                float cy = top + h / 2f;
                PointF[] tri = down
                    ? new[] { new PointF(cx - ts, cy - ts), new PointF(cx + ts, cy - ts), new PointF(cx, cy + ts) }
                    : new[] { new PointF(cx - ts, cy + ts), new PointF(cx + ts, cy + ts), new PointF(cx, cy - ts) };
                g.FillPolygon(color, tri);
            }
            return x + (int)(ts * 2) + 4;
        }

        private int DrawBar(Graphics g, bool draw, int x, int top, int w, int h, float fraction, Brush color, bool down, float scale)
        {
            x = DrawArrow(g, draw, x, top, h, color, down, scale);

            if (draw)
            {
                FillRoundRect(g, _theme.Track, x, top, w, h, 3f);
                float fillW = w * fraction;
                if (fillW >= 1f)
                    FillRoundRect(g, color, x, top, fillW, h, 3f);
            }

            return x + w;
        }

        private static void FillRoundRect(Graphics g, Brush brush, float x, float y, float w, float h, float r)
        {
            if (w <= 0f || h <= 0f) return;
            r = Math.Min(r, Math.Min(w, h) / 2f);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            if (r <= 0.5f)
            {
                path.AddRectangle(new RectangleF(x, y, w, h));
            }
            else
            {
                float d = r * 2f;
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
            }
            g.FillPath(brush, path);
        }

        // Text is measured and drawn "typographically": GDI+'s default adds about a sixth of an
        // em of empty margin on both sides of every string (2 px per side at this size), which
        // was most of the slack between labels, values and dividers.
        private static readonly StringFormat Tight = CreateTightFormat();

        private static StringFormat CreateTightFormat()
        {
            var format = (StringFormat)StringFormat.GenericTypographic.Clone();
            format.FormatFlags |= StringFormatFlags.NoWrap;
            return format;
        }

        /// <summary>
        /// A dim label ("CPU"), on the values' baseline; returns where its value starts. With
        /// draw false it only measures, like every Draw* helper of the bar (see LayoutRow).
        /// </summary>

        // The "Stacked" look: one row of tiles, each with its label on the upper line and its
        // values under it on the lower one, both centred in the tile. No dividers. Returns
        // where the last tile ends.
        private int LayoutStacked(Graphics g, List<BarCell> row, int labelY, int valueY, int[] stretch)
        {
            int x = EdgePad;
            for (int i = 0; i < row.Count; i++)
            {
                if (i > 0)
                    x += Gap(CellGap) + Gap(SeparatorGap);

                bool plain = row[i].Bars == 0 && row[i].Springs == 0;
                int inside = plain ? 0 : stretch[2 * i];
                _stackedLabel = null;
                int width = row[i].Paint(false, 0, valueY, inside);   // measures; DrawLabel leaves the label
                string label = _stackedLabel ?? "";
                int labelWidth = (int)Math.Ceiling(g.MeasureString(label, _theme.SmallFont, PointF.Empty, Tight).Width);
                int tile = Math.Max(width, labelWidth) + (plain ? stretch[2 * i] : 0);

                g.DrawString(label, _theme.SmallFont, _theme.Dim, x + (tile - labelWidth) / 2, labelY + LabelBaselineOffset(g), Tight);
                row[i].Paint(true, x + (tile - width) / 2, valueY, inside);
                x += tile;
            }
            return x;
        }

        // The "Icons" look: a small SOLID pictogram in place of the label's text (the owner's
        // pick, "B - solid": filled shapes read at this size where thin outlines did not). Each
        // is one path on a 16-unit grid, filled with the label colour; a figure inside another
        // is a hole (FillMode.Alternate), so the bar's own background shows through - the bar
        // can be translucent, so nothing may be painted "black" to cut a shape out.
        private int DrawLabelIcon(Graphics g, bool draw, string label, int x, int y)
        {
            float line = _theme.MainFont.GetHeight(g);
            float size = (float)Math.Round(line * 0.70f);
            if (draw)
            {
                // The label colour, or with "My icon colours" the icon's own.
                Brush ink = _theme.Dim;
                if (_settings.CustomIconColors)
                {
                    string id = label switch
                    {
                        "CPU" => BarItems.Cpu, "GPU" => BarItems.Gpu, "RAM" => BarItems.Ram, "VRAM" => BarItems.Vram,
                        "PWR" => BarItems.Power, "FPS" => BarItems.Fps, "D" or "DSK" => BarItems.Disk, _ => BarItems.Network,
                    };
                    ink = CustomBrush(_settings.IconColor(id));
                }
                float top = y + (line - size) / 2f + line * 0.02f;
                float u = size / 16f;
                using var path = new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Alternate);
                void Box(float a, float c, float w, float h) => path.AddRectangle(new RectangleF(x + a * u, top + c * u, w * u, h * u));
                void Oval(float a, float c, float w, float h) => path.AddEllipse(x + a * u, top + c * u, w * u, h * u);
                void Poly(params float[] p)
                {
                    var points = new PointF[p.Length / 2];
                    for (int i = 0; i < points.Length; i++)
                        points[i] = new PointF(x + p[2 * i] * u, top + p[2 * i + 1] * u);
                    path.AddPolygon(points);
                }

                var smoothing = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                switch (label)
                {
                    case "CPU": // a chip: body, pins all round, a die in the middle
                        Box(3, 3, 10, 10);
                        foreach (float q in new[] { 4.5f, 7f, 9.5f })
                        {
                            Box(q, 0.5f, 2, 2); Box(q, 13.5f, 2, 2); Box(0.5f, q, 2, 2); Box(13.5f, q, 2, 2);
                        }
                        Box(6, 6, 4, 4);
                        break;
                    case "GPU": // a graphics card with two fans
                        Box(0.5f, 3.5f, 15, 9); Box(0.5f, 12.5f, 2, 2.5f); Box(5, 12.5f, 6, 1.5f);
                        Oval(2.5f, 5, 6, 6); Oval(8.5f, 5, 6, 6); Oval(4.5f, 7, 2, 2); Oval(10.5f, 7, 2, 2);
                        break;
                    case "RAM": // a memory stick: chips on it, contacts under it
                        Box(0.5f, 4, 15, 6.5f);
                        foreach (float q in new[] { 1.5f, 4.5f, 7.5f, 10.5f, 13f })
                            Box(q, 11.5f, 1.8f, 2.5f);
                        foreach (float q in new[] { 2.5f, 6.5f, 10.5f })
                            Box(q, 5.5f, 3, 3.5f);
                        break;
                    case "VRAM": // a graphics card with one fan and two memory chips
                        Box(0.5f, 3.5f, 15, 9); Box(0.5f, 12.5f, 2, 2.5f);
                        Oval(2.5f, 5, 6, 6); Oval(4.5f, 7, 2, 2);
                        Box(10, 5, 4, 2.2f); Box(10, 8.6f, 4, 2.2f);
                        break;
                    case "PWR": // a bolt
                        Poly(10.5f, 0, 3, 9, 7.5f, 9, 5.5f, 16, 13, 6.5f, 8.5f, 6.5f);
                        break;
                    case "FPS": // a screen showing a play triangle
                        Box(0.5f, 2, 15, 10); Box(7, 12, 2, 1); Box(5, 13, 6, 1.6f);
                        Poly(6, 4.2f, 11, 7, 6, 9.8f);
                        break;
                    case "D": case "DSK": // a drive: platter, hub, a light
                        Box(1, 2, 14, 12); Oval(3.5f, 4, 7, 7); Oval(6, 6.5f, 2, 2); Box(11.5f, 10.5f, 2, 2);
                        break;
                    default: // network: a wifi sign on its side (the owner's sketch) - the dot in
                             // the bottom left corner, three waves fanning out to the top right
                    {
                        const float cx = 2.6f, cy = 13.4f;
                        Oval(cx - 1.7f, cy - 1.7f, 3.4f, 3.4f);
                        using var wave = new Pen(ink, 2.3f * u)
                        {
                            StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round
                        };
                        foreach (float r in new[] { 4.6f, 8.4f, 12.2f })
                            g.DrawArc(wave, x + (cx - r) * u, top + (cy - r) * u, 2 * r * u, 2 * r * u, 270, 90);
                        break;
                    }
                }
                g.FillPath(ink, path);
                g.SmoothingMode = smoothing;
            }
            return x + (int)Math.Ceiling(size) + Gap(LabelGap);
        }

        private int DrawLabel(Graphics g, bool draw, string label, int x, int y)
        {
            if (_look == BarLooks.Stacked)
            {
                _stackedLabel = label;
                return x;
            }
            if (_look == BarLooks.Icons)
                return DrawLabelIcon(g, draw, label, x, y);
            if (draw)
                g.DrawString(label, _theme.SmallFont, _theme.Dim, x, y + LabelBaselineOffset(g), Tight);
            return x + (int)Math.Ceiling(g.MeasureString(label, _theme.SmallFont, PointF.Empty, Tight).Width) + Gap(LabelGap);
        }

        // The brush comes from the caller (ValueBrush), which knows which temperature this is;
        // its load level is always computed from Celsius, never from the unit shown.
        private int DrawTemp(Graphics g, bool draw, float celsius, Brush brush, int x, int y)
        {
            bool fahrenheit = _settings.UseFahrenheit;
            string text = Formatting.FormatTemperature(celsius, fahrenheit);
            string template = Formatting.TemperatureSlotTemplate(fahrenheit);
            return DrawValueSlot(g, draw, text, template, brush, x, y);
        }

        // Labels use the small font, values the main one. Drawn from the same top edge, the
        // label's baseline would sit higher than the number's (about 2 px at 100 %); this puts
        // both on one baseline. Computed on the current Graphics, like every other measurement
        // here (DPI, font scale).
        private float LabelBaselineOffset(Graphics g)
        {
            static float Ascent(Graphics g, Font f) =>
                f.GetHeight(g) * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetLineSpacing(f.Style);
            return Ascent(g, _theme.MainFont) - Ascent(g, _theme.SmallFont);
        }

        // Draws a value left-aligned in a fixed-width slot, sized by a template ("100%",
        // "99°C"): the value sits right after its label, and the bar keeps its width while the
        // digits change. A value wider than its template (a 100 °C reading in a "99°C" slot)
        // widens the slot rather than overlap the next cell. The width is measured on the
        // current Graphics: under PerMonitorV2 it follows the DPI, so it must not be cached.
        private int DrawValueSlot(Graphics g, bool draw, string value, string template, Brush brush, int x, int y)
        {
            float templateW = g.MeasureString(template, _theme.MainFont, PointF.Empty, Tight).Width;
            float valueW = g.MeasureString(value, _theme.MainFont, PointF.Empty, Tight).Width;
            // Stacked: the value is centred in its slot, like the label above it.
            float shift = _look == BarLooks.Stacked ? Math.Max(0f, (templateW - valueW) / 2f) : 0f;
            if (draw)
                g.DrawString(value, _theme.MainFont, brush, x + shift, y, Tight);
            return x + (int)Math.Ceiling(Math.Max(templateW, valueW));
        }

        // Three plain steps — green, yellow, red. The thresholds live in Core (LoadLevels) and
        // are decided on the value as shown, so the colour always matches the printed number.
        private static Brush BrushFor(LoadLevel level) => level switch
        {
            LoadLevel.Critical => BarTheme.Red,
            LoadLevel.Elevated => BarTheme.Yellow,
            _ => BarTheme.Green
        };

        /// <summary>
        /// The colour of one value on the bar, by the user's choice (AppSettings.ValueColors):
        /// by its load in green / yellow / red, by its load in the app's own teal / blue /
        /// violet, by its load in three colours the user picked, or one fixed colour the user
        /// picked for that value. The load level is
        /// worked out by the caller with the value's own rule (LoadLevels), so RAM still turns
        /// later than CPU and FPS still runs the other way round.
        /// </summary>
        // The same choices as colours, for the graph pop-up, which writes the values as the bar does.
        internal Color ValueColor(ValueKind kind, LoadLevel level) =>
            (ValueBrush(kind, level) as SolidBrush)?.Color ?? UiPalette.Current.Text;

        internal Color FlowColor(FlowKind kind) =>
            (FlowBrush(kind) as SolidBrush)?.Color ?? UiPalette.Current.Accent;

        private Brush ValueBrush(ValueKind kind, LoadLevel level)
        {
            // The exception that beats every mode: a value in its high state in the alert colour.
            if (level == LoadLevel.Critical && _settings.HighAlert)
                return CustomBrush(_settings.HighAlertColor);

            switch (_settings.ValueColors)
            {
                case ValueColorModes.Theme:
                    return level switch
                    {
                        LoadLevel.Critical => BarTheme.FlowOut,
                        LoadLevel.Elevated => BarTheme.FlowMid,
                        _ => BarTheme.FlowIn
                    };
                case ValueColorModes.DynamicCustom:
                    return CustomBrush(level switch
                    {
                        LoadLevel.Critical => _settings.HighColor,
                        LoadLevel.Elevated => _settings.MediumColor,
                        _ => _settings.LowColor
                    });
                case ValueColorModes.Custom:
                    return CustomBrush(_settings.CustomColor(kind));
                default:
                    return BrushFor(level);
            }
        }

        /// <summary>
        /// The colour of one disk or network reading, by the user's choice
        /// (AppSettings.FlowColors): the app theme's two accents (what comes in / what goes
        /// out), the classic pairs, or the user's own four colours.
        /// </summary>
        private Brush FlowBrush(FlowKind kind)
        {
            switch (_settings.FlowColors)
            {
                case FlowColorModes.Classic:
                    return CustomBrush(AppSettings.ClassicFlowColor(kind));
                case FlowColorModes.Custom:
                    return CustomBrush(_settings.FlowColor(kind));
                default:
                    return kind == FlowKind.DiskRead || kind == FlowKind.NetDown ? BarTheme.FlowIn : BarTheme.FlowOut;
            }
        }

        // One brush per colour ever picked, created on first use. The handful a user picks is
        // nothing; the cap only guards against a runaway (dragging in a colour dialog).
        private readonly Dictionary<int, SolidBrush> _customBrushes = new();

        private Brush CustomBrush(string? hex)
        {
            // With the transparency the colour was picked with (the colour picker, 1.1.0); it
            // comes on top of the bar's own text opacity.
            int argb = ColorCodec.ParseOrDefault(hex, unchecked((int)0xFFE6E6E6));
            if (_customBrushes.TryGetValue(argb, out SolidBrush? brush))
                return brush;
            if (_customBrushes.Count >= 64)
            {
                foreach (SolidBrush old in _customBrushes.Values)
                    old.Dispose();
                _customBrushes.Clear();
            }
            brush = new SolidBrush(Color.FromArgb(argb));
            _customBrushes[argb] = brush;
            return brush;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYSCOMMAND)
            {
                switch ((long)m.WParam & 0xFFF0)
                {
                    case SC_MOVE:
                    {
                        // The system turns a press on the bar into SC_MOVE. The default handler only
                        // returns once the button is released, so this is where the gesture resolves:
                        // if the bar did not move, it was a click (open the graphs).
                        var before = this.Location;
                        base.WndProc(ref m);
                        if (this.Location == before)
                            OpenGraphOverlay(this);
                        return;
                    }

                    case SC_MAXIMIZE:
                        // The bar is sized to fit its content; full screen is never wanted.
                        // Form.MaximizeBox cannot express that: WinForms fills in the title-bar
                        // button styles only when FormBorderStyle != None, so the flag never reaches
                        // the window and the command has to be dropped here.
                        return;

                    case SC_MINIMIZE:
                        // Minimize requests arrive here — normally from the bar's own taskbar
                        // button, which WS_MINIMIZEBOX enables (see CreateParams). The window is
                        // never actually minimized: the taskbar button goes, the bar stays.
                        SetTrayOnly(true);
                        return;
                }
            }

            if (m.Msg == WM_NCLBUTTONDBLCLK)
            {
                // A double-click on the "title bar" would maximize the window. There is nothing to
                // bind to the gesture either: the first click has already toggled the graphs, so
                // the second one is simply dropped.
                return;
            }

            if (m.Msg == WM_NCRBUTTONUP)
            {
                // The system menu of a title bar is useless for the bar (and offers "Maximize" as
                // one more route to the same trap) — show the application menu instead.
                ShowBarMenu(this);
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                // Normally the whole bar is a title bar: drag and click are decoded in SC_MOVE.
                // Locked, it is plain client area instead — no drag loop can start, and the
                // clicks arrive as ordinary mouse messages (OnMouseClick). With click-through on
                // this message never comes at all (WS_EX_TRANSPARENT, CreateParams).
                m.Result = (IntPtr)(_settings.LockPosition ? HTCLIENT : HTCAPTION);
                return;
            }

            if (m.Msg == WM_DISPLAYCHANGE)
            {
                base.WndProc(ref m);
                Sensors.RefreshRate.Reset();
                // Deferred: by the time it runs, the system has refreshed the monitor list.
                if (this.IsHandleCreated && !this.IsDisposed)
                    BeginInvoke(new Action(() => { ReconcilePositionWithScreens(); _secondBar?.Place(); }));
                return;
            }

            if (m.Msg == WM_WINDOWPOSCHANGING)
            {
                // Keep the window above the rest by modifying the z-order in the message
                // itself. This avoids recursion (calling SetWindowPos from the handler).
                var wp = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
                wp.hwndInsertAfter = HWND_TOPMOST;
                wp.flags &= ~SWP_NOZORDER;
                Marshal.StructureToPtr(wp, m.LParam, false);
            }

            base.WndProc(ref m);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            ForceTopMost();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _topmostTimer.Stop();
            _saveTimer.Stop();
            FlushSettings();

            _showBarWait.Unregister(null);
            _showBarSignal.Dispose();
            if (_foregroundHook != IntPtr.Zero)
            {
                UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }
            _taskbarGuard?.Dispose();

            // Before the shared theme goes (OnFormClosed): the second bar draws with it.
            CloseSecondBar();

            if (_settingsForm != null && !_settingsForm.IsDisposed)
                _settingsForm.Close();

            if (_graphOverlay != null && !_graphOverlay.IsDisposed)
                _graphOverlay.Close();

            _cpuSensor?.Dispose();
            _diskSensor?.Dispose();
            _hardwareSensor?.Dispose();
            _fpsSensor?.Dispose(); // also stops the ETW session, which would outlive the process

            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _appIcon.Dispose();

            _timer.Dispose();
            _topmostTimer.Dispose();
            _saveTimer.Dispose();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // Fonts and brushes are released only once the window is destroyed: a WM_PAINT
            // can still arrive between FormClosing and FormClosed.
            _theme.Dispose();
            base.OnFormClosed(e);
        }
    }
}
