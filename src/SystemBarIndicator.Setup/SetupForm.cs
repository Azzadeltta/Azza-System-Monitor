using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator.Setup
{
    internal static class SetupProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);

            // For looking at the window while working on it: "--light", and "--page installing",
            // "--page done" or "--page failed" to open on that page (nothing is installed).
            var state = new SetupState { Light = Array.IndexOf(args, "--light") >= 0 };
            int page = Array.IndexOf(args, "--page");
            if (page >= 0 && page + 1 < args.Length)
                state.PreviewPage = args[page + 1];

            // The sun / moon switch re-creates the window in the other colours: controls keep
            // the colours they were made with (the settings window does the same).
            while (true)
            {
                try
                {
#pragma warning disable WFO5001 // WinForms dark mode is flagged experimental in some SDKs.
                    Application.SetColorMode(state.Light ? SystemColorMode.Classic : SystemColorMode.Dark);
#pragma warning restore WFO5001
                }
                catch (Exception)
                {
                    // Tooltips and the title bar buttons keep their colours; everything else is ours.
                }
                using var form = new SetupForm(state);
                Application.Run(form);
                if (!form.Restart)
                    break;
                state = form.State;
            }
        }
    }

    /// <summary>What the setup window carries over when it is re-created in the other colours.</summary>
    internal sealed class SetupState
    {
        public bool Light { get; set; }
        public string? Folder { get; set; }
        public bool Autostart { get; set; } = true;
        public bool Temperatures { get; set; } = true;
        public bool DesktopIcon { get; set; }
        public Point? Location { get; set; }
        public string? PreviewPage { get; set; }
    }

    /// <summary>
    /// The setup window: a branding panel with the steps on the left, and on the right the
    /// options, then the progress, then the result. It does not install anything itself: it
    /// unpacks the Inno Setup program it carries ("payload.exe") and runs that silently with
    /// the options as its /TASKS, which is also what asks for administrator rights - once.
    /// </summary>
    internal sealed class SetupForm : Form
    {
        // The task names of installer/AzzaSystemMonitor.iss, [Tasks].
        private const string TaskAutostart = "autostart";
        private const string TaskTemperatures = "temps";
        private const string TaskDesktopIcon = "desktopicon";

        private static readonly Font TitleFont = new("Segoe UI Semibold", 15f);
        private static readonly Font OptionFont = new("Segoe UI Semibold", 9.5f);

        private readonly SidePanel _side;
        private readonly Panel _optionsPage = new();
        private readonly Panel _installingPage = new();
        private readonly Panel _donePage = new();

        private readonly ModernCheckBox _autostart = new();
        private readonly ModernCheckBox _temperatures = new();
        private readonly ModernCheckBox _desktopIcon = new();
        private readonly Label _notice = new();
        private readonly ModernButton _install = new();

        private readonly Label _doneTitle = new();
        private readonly Label _doneText = new();
        private readonly ModernCheckBox _launch = new();
        private readonly ModernButton _finish = new();
        private bool _installed;
        private bool _busy;

        private readonly ThemeToggle _modeToggle = new();
        private readonly PathBox _folderBox = new();
        private readonly ModernButton _browse = new();
        private readonly bool _light;
        private readonly string? _previewPage;
        // The folder of a copy that is already installed: Setup updates it where it is.
        private readonly string? _existingFolder = FindInstalledFolder();
        private string _folder;

        /// <summary>True when the window closed only to be opened again in the other colours.</summary>
        public bool Restart { get; private set; }

        public SetupState State => new()
        {
            Light = _modeToggle.Light,
            Folder = _folder,
            Autostart = _autostart.Checked,
            Temperatures = _temperatures.Checked,
            DesktopIcon = _desktopIcon.Checked,
            Location = Location,
            PreviewPage = _previewPage
        };

        private static string DefaultFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), AppIdentity.Id);

        // The uninstall entry Inno Setup writes for installer/AzzaSystemMonitor.iss (its AppId).
        private const string UninstallKey =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{3D7A5E2C-91B4-4F6A-8C0D-5E2B7A94C1F3}_is1";

        private static string? FindInstalledFolder()
        {
            try
            {
                using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using RegistryKey? key = machine.OpenSubKey(UninstallKey);
                string? folder = (key?.GetValue("InstallLocation") as string)?.TrimEnd('\\', '/');
                return !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder) ? folder : null;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                return null;
            }
        }

        public SetupForm(SetupState state)
        {
            _light = state.Light;
            _previewPage = state.PreviewPage;
            _folder = _existingFolder ?? state.Folder ?? DefaultFolder;
            // Always the Aurora colours, whatever theme the app itself uses (the owner's choice).
            UiPalette.Current = _light ? UiPalette.Light : UiPalette.Dark;
            UiPalette p = UiPalette.Current;

            Text = AppIdentity.DisplayName + " Setup";
            Icon = LoadIcon(32);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            if (state.Location is Point at)
            {
                StartPosition = FormStartPosition.Manual;
                Location = at;
            }
            else
            {
                StartPosition = FormStartPosition.CenterScreen;
            }
            ClientSize = new Size(780, 500);
            BackColor = p.Window;
            ForeColor = p.Text;
            Font = SystemFonts.MessageBoxFont ?? Font;

            _side = new SidePanel(LoadIcon(256), Version) { Bounds = new Rectangle(0, 0, 250, 500) };
            Controls.Add(_side);

            foreach (Panel page in new[] { _optionsPage, _installingPage, _donePage })
            {
                page.Bounds = new Rectangle(250, 0, 530, 500);
                page.BackColor = p.Window;
                page.Visible = false;
                Controls.Add(page);
            }
            BuildOptionsPage();
            BuildInstallingPage();
            BuildDonePage();
            _autostart.Checked = state.Autostart;
            _temperatures.Checked = state.Temperatures;
            _desktopIcon.Checked = state.DesktopIcon;

            if (_previewPage == "installing")
                ShowPage(_installingPage, step: 1);
            else if (_previewPage == "done")
                ShowResult(null);
            else if (_previewPage == "failed")
                ShowResult("The installer stopped with code 5. Nothing may have been changed; run Setup again to retry.");
            else
                ShowPage(_optionsPage, step: 0);
        }

        private static string Version
        {
            get
            {
                string version = Application.ProductVersion;
                int plus = version.IndexOf('+'); // "2.3.1+<commit>"
                return plus > 0 ? version.Substring(0, plus) : version;
            }
        }

        private static Icon LoadIcon(int size)
        {
            using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("appicon.ico");
            return stream != null ? new Icon(stream, size, size) : SystemIcons.Application;
        }

        // The title bar in the window's own colour (Windows 11), as in the settings window.
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiPalette p = UiPalette.Current;
            SetDwmColor(35 /* caption */, _light ? p.Window : Color.FromArgb(26, 33, 66));
            SetDwmColor(36 /* text */, p.Text);
            SetDwmColor(34 /* border */, p.CardBorder);
        }

        private void SetDwmColor(int attribute, Color color)
        {
            try
            {
                int colorRef = ColorTranslator.ToWin32(color);
                _ = DwmSetWindowAttribute(Handle, attribute, ref colorRef, sizeof(int));
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private static Label Caption(string text, Font? font, Color color, int x, int y, int width = 0)
        {
            var label = new Label
            {
                Text = text, ForeColor = color, BackColor = UiPalette.Current.Window,
                Location = new Point(x, y), AutoSize = width == 0, UseMnemonic = false
            };
            if (font != null)
                label.Font = font;
            if (width > 0)
                label.Size = new Size(width, 40);
            return label;
        }

        // --- Page 1: the options ---

        private void BuildOptionsPage()
        {
            UiPalette p = UiPalette.Current;
            _optionsPage.Controls.Add(Caption("Choose your options", TitleFont, p.Text, 30, 34));
            _optionsPage.Controls.Add(Caption("You can change all of these later in Settings.", null, p.TextDim, 32, 72));

            var card = new Card { Bounds = new Rectangle(30, 112, 470, 196) };
            AddOption(card, _autostart, 20, "Start with Windows", "Launches the bar when you sign in.", ticked: true);
            AddOption(card, _temperatures, 76, "Temperatures, FPS and power",
                "Runs as administrator through a scheduled task - no prompt on each start.", ticked: true);
            AddOption(card, _desktopIcon, 132, "Desktop shortcut", "Adds an icon to your desktop.", ticked: false);
            _optionsPage.Controls.Add(card);

            // Where it goes: the folder and a Browse button. A copy that is already installed is
            // updated where it is - moving it would leave the old files behind - so the choice
            // is then fixed.
            _optionsPage.Controls.Add(Caption("Install to", null, p.TextDim, 32, 330));
            _folderBox.Bounds = new Rectangle(104, 322, 298, 32);
            _folderBox.Text = _folder;
            _optionsPage.Controls.Add(_folderBox);
            _browse.Text = "Browse...";
            _browse.Bounds = new Rectangle(410, 322, 90, 32);
            _browse.Enabled = _existingFolder == null;
            _browse.Click += (s, e) => BrowseFolder();
            _optionsPage.Controls.Add(_browse);
            if (_existingFolder != null)
                _optionsPage.Controls.Add(Caption("Already installed here - Setup updates that copy.", null, p.TextDim, 104, 358));
            // A line for what the user must know: a setup without its payload (a developer
            // build), or that the permission prompt was declined. An older "SystemBar Indicator"
            // install is NOT announced here: the installer removes it silently (the owner's
            // choice), and the settings carry over by themselves.
            _notice.ForeColor = p.Accent;
            _notice.BackColor = p.Window;
            _notice.Bounds = new Rectangle(32, 382, 468, 44);
            _notice.UseMnemonic = false;
            _notice.Text = HasPayload
                ? ""
                : "This is a preview build of the setup window: it carries no installer and cannot install.";
            _optionsPage.Controls.Add(_notice);

            var cancel = new ModernButton { Text = "Cancel", Bounds = new Rectangle(30, 440, 100, 34) };
            cancel.Click += (s, e) => Close();
            _optionsPage.Controls.Add(cancel);

            // Light or dark, as in the settings window. The window is opened afresh in the
            // other colours, keeping the choices made so far.
            _modeToggle.Bounds = new Rectangle(140, 442, 64, 30);
            _modeToggle.Light = _light;
            _modeToggle.Toggled += (s, e) =>
            {
                if (_busy)
                    return;
                Restart = true;
                Close();
            };
            _optionsPage.Controls.Add(_modeToggle);

            _install.Text = _existingFolder != null ? "Update" : "Install";
            _install.Primary = true;
            _install.Bounds = new Rectangle(360, 440, 140, 34);
            _install.Enabled = HasPayload;
            _install.Click += async (s, e) => await InstallAsync();
            _optionsPage.Controls.Add(_install);
            AcceptButton = _install;
            CancelButton = cancel;
        }

        // The folder dialog picks where the app's own folder goes: choosing "D:\Apps" installs
        // to "D:\Apps\AzzaSystemMonitor", unless the chosen folder already carries that name.
        private void BrowseFolder()
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Choose where to install " + AppIdentity.DisplayName,
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };
            string? parent = Path.GetDirectoryName(_folder);
            if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                dialog.SelectedPath = parent;
            if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
                return;

            string chosen = dialog.SelectedPath.TrimEnd('\\', '/');
            if (chosen.Length == 2 && chosen[1] == ':')
                chosen += "\\"; // a drive itself: "D:" -> "D:\"
            _folder = string.Equals(Path.GetFileName(chosen), AppIdentity.Id, StringComparison.OrdinalIgnoreCase)
                ? chosen
                : Path.Combine(chosen, AppIdentity.Id);
            _folderBox.Text = _folder;
            _notice.Text = HasPayload ? "" : _notice.Text;
        }

        private static void AddOption(Card card, ModernCheckBox box, int y, string title, string description, bool ticked)
        {
            UiPalette p = UiPalette.Current;
            box.Text = title;
            box.Font = OptionFont;
            box.AutoSize = true;
            box.Location = new Point(20, y);
            box.Checked = ticked;
            card.Controls.Add(box);
            card.Controls.Add(new Label
            {
                Text = description, ForeColor = p.TextDim, BackColor = p.Card, UseMnemonic = false,
                Bounds = new Rectangle(47, y + 24, 410, 18)
            });
        }

        // --- Page 2: installing ---

        private void BuildInstallingPage()
        {
            UiPalette p = UiPalette.Current;
            _installingPage.Controls.Add(Caption("Installing", TitleFont, p.Text, 30, 34));
            _installingPage.Controls.Add(Caption("This takes a few seconds. Windows asks once for permission to install.", null, p.TextDim, 32, 72));
            _installingPage.Controls.Add(new BusyBar { Bounds = new Rectangle(32, 150, 466, 8) });
        }

        // --- Page 3: the result ---

        private void BuildDonePage()
        {
            UiPalette p = UiPalette.Current;
            _doneTitle.Font = TitleFont;
            _doneTitle.ForeColor = p.Text;
            _doneTitle.BackColor = p.Window;
            _doneTitle.AutoSize = true;
            _doneTitle.Location = new Point(30, 34);
            _doneTitle.UseMnemonic = false;
            _donePage.Controls.Add(_doneTitle);

            _doneText.ForeColor = p.TextDim;
            _doneText.BackColor = p.Window;
            _doneText.Bounds = new Rectangle(32, 72, 468, 90);
            _doneText.UseMnemonic = false;
            _donePage.Controls.Add(_doneText);

            _launch.Text = "Start " + AppIdentity.DisplayName + " now";
            _launch.Font = OptionFont;
            _launch.AutoSize = true;
            _launch.Location = new Point(32, 176);
            _launch.Checked = true;
            _donePage.Controls.Add(_launch);

            _finish.Text = "Finish";
            _finish.Primary = true;
            _finish.Bounds = new Rectangle(360, 440, 140, 34);
            _finish.Click += (s, e) =>
            {
                if (_installed && _launch.Checked)
                    LaunchApp();
                Close();
            };
            _donePage.Controls.Add(_finish);
        }

        private void ShowPage(Panel page, int step)
        {
            foreach (Panel other in new[] { _optionsPage, _installingPage, _donePage })
                other.Visible = other == page;
            _side.Step = step;
            if (page == _donePage)
            {
                AcceptButton = _finish;
                CancelButton = _finish;
                _finish.Focus();
            }
        }

        // Nothing must be left half-done by closing the window while the installer runs.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy)
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        // --- Installing ---

        private static bool HasPayload =>
            Assembly.GetExecutingAssembly().GetManifestResourceInfo("payload.exe") != null;

        private async Task InstallAsync()
        {
            if (_busy)
                return;
            _busy = true;
            ShowPage(_installingPage, step: 1);

            var tasks = new List<string>();
            if (_autostart.Checked) tasks.Add(TaskAutostart);
            if (_temperatures.Checked) tasks.Add(TaskTemperatures);
            if (_desktopIcon.Checked) tasks.Add(TaskDesktopIcon);
            // /TASKS selects exactly these and nothing else; an empty list is a valid choice.
            string arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS=\"" + string.Join(",", tasks) + "\"";
            // The folder, for a first install only: an update stays where the copy is (the
            // installer remembers that by itself). No quote can occur in a path, and the
            // trailing backslash is gone, so the quoting is safe.
            if (_existingFolder == null && Path.IsPathFullyQualified(_folder))
                arguments += " /DIR=\"" + _folder.TrimEnd('\\') + "\"";

            string? payload = null;
            string? failure = null;
            bool declined = false;
            try
            {
                payload = ExtractPayload();
                int exitCode = await Task.Run(() =>
                {
                    // UseShellExecute: the payload asks for administrator rights itself (UAC).
                    using Process? process = Process.Start(new ProcessStartInfo(payload, arguments) { UseShellExecute = true });
                    if (process == null)
                        return -1;
                    process.WaitForExit();
                    return process.ExitCode;
                });
                if (exitCode != 0)
                    failure = "The installer stopped with code " + exitCode + ". Nothing may have been changed; run Setup again to retry.";
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) // the UAC prompt was declined
            {
                declined = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
            {
                failure = "The installer could not be started: " + ex.Message;
            }
            finally
            {
                TryDelete(payload);
                _busy = false;
            }

            if (declined)
            {
                _notice.Text = "Windows was not given permission to install. Click Install to try again.";
                ShowPage(_optionsPage, step: 0);
                AcceptButton = _install;
                return;
            }

            ShowResult(failure);
        }

        private void ShowResult(string? failure)
        {
            _installed = failure == null;
            _doneTitle.Text = _installed ? "All set" : "Setup did not finish";
            _doneText.Text = _installed
                ? AppIdentity.DisplayName + " " + Version + " is installed. You will find it in the Start menu, and its icon by the clock while it runs."
                : failure;
            _launch.Visible = _installed;
            _finish.Text = _installed ? "Finish" : "Close";
            ShowPage(_donePage, step: 2);
        }

        private static string ExtractPayload()
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.exe")
                ?? throw new InvalidOperationException("This build of Setup carries no installer.");
            // Windows shows this file's NAME in its permission prompt, so the name is the
            // app's and the random part - needed so two runs cannot collide - is the folder's.
            string folder = Path.Combine(Path.GetTempPath(), AppIdentity.Id + "-Setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, AppIdentity.DisplayName + " Setup.exe");
            using (FileStream file = File.Create(path))
                stream.CopyTo(file);
            return path;
        }

        private static void TryDelete(string? path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
                // And the folder made for it, if it is now empty.
                string? folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder) &&
                    Path.GetFileName(folder).StartsWith(AppIdentity.Id + "-Setup-", StringComparison.Ordinal))
                    Directory.Delete(folder, recursive: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A leftover in the temp folder; Windows cleans that up.
            }
        }

        // Through the hidden launcher when the scheduled task was set up (the app then starts
        // with administrator rights and no prompt), otherwise the exe itself.
        private void LaunchApp()
        {
            if (_previewPage != null)
                return;
            string InstallFolder = _folder;
            try
            {
                string launcher = Path.Combine(InstallFolder, "launch.vbs");
                string exe = Path.Combine(InstallFolder, AppIdentity.Id + ".exe");
                if (File.Exists(launcher))
                {
                    Process.Start(new ProcessStartInfo(
                        Path.Combine(Environment.SystemDirectory, "wscript.exe"), "\"" + launcher + "\"")
                    { UseShellExecute = false, WorkingDirectory = InstallFolder })?.Dispose();
                }
                else if (File.Exists(exe))
                {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = InstallFolder })?.Dispose();
                }
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
                // Installed all the same; the Start menu entry is there.
            }
        }

        /// <summary>
        /// The left side: the app's icon and name on a navy gradient, and the three steps with
        /// the current one marked.
        /// </summary>
        private sealed class SidePanel : Control
        {
            private static readonly string[] Steps = { "Options", "Installing", "Done" };
            private readonly Bitmap _icon;
            private readonly string _version;
            private int _step;

            public SidePanel(Icon icon, string version)
            {
                _icon = icon.ToBitmap();
                _version = version;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public int Step
            {
                get => _step;
                set { _step = value; Invalidate(); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                UiPalette p = UiPalette.Current;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                var all = new RectangleF(0, -1, Width, Height + 2);
                // Dark: a lighter navy fading into the window. Light: the same idea in the
                // accent's own tint, so the side still reads as a panel of its own.
                Color top = p == UiPalette.Light ? UiPalette.Mix(p.Window, p.Accent2, 0.22f) : Color.FromArgb(36, 46, 92);
                using (var back = new LinearGradientBrush(all, top, p.Window, LinearGradientMode.Vertical))
                    g.FillRectangle(back, all);

                g.DrawImage(_icon, new Rectangle((Width - 96) / 2, 88, 96, 96));

                using var centre = new StringFormat { Alignment = StringAlignment.Center };
                using var text = new SolidBrush(p.Text);
                using var dim = new SolidBrush(p.TextDim);
                // The name on two lines, split at its first space: "Azza's" / "System Monitor".
                string name = AppIdentity.DisplayName;
                int space = name.IndexOf(' ');
                g.DrawString(space > 0 ? name.Substring(0, space) : name, TitleFont, text, new RectangleF(0, 204, Width, 32), centre);
                if (space > 0)
                    g.DrawString(name.Substring(space + 1), TitleFont, text, new RectangleF(0, 232, Width, 32), centre);
                UiPalette.FillRoundGradient(g, new RectangleF((Width - 60) / 2f, 278, 60, 4), 2f, p.Accent2, p.Accent);
                g.DrawString("Version " + _version, Font, dim, new RectangleF(0, 292, Width, 22), centre);

                for (int i = 0; i < Steps.Length; i++)
                {
                    float y = 372 + i * 30;
                    var dot = new RectangleF(60, y + 3, 12, 12);
                    if (i == _step)
                        UiPalette.FillRoundGradient(g, dot, 6f, p.Accent, p.Accent2);
                    else if (i < _step)
                        UiPalette.FillRound(g, p.Accent, dot, 6f);
                    else
                        UiPalette.StrokeRound(g, p.ControlBorder, dot, 6f);
                    g.DrawString(Steps[i], i == _step ? OptionFont : Font, i == _step ? text : dim, 84, y);
                }
            }
        }

        /// <summary>The install folder as a rounded box: the path, shortened in the middle when it is too long.</summary>
        private sealed class PathBox : Control
        {
            public PathBox()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                UiPalette p = UiPalette.Current;
                Graphics g = e.Graphics;
                g.Clear(UiPalette.Behind(Parent));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                UiPalette.FillRound(g, p.Control, box, 8f);
                UiPalette.StrokeRound(g, p.ControlBorder, box, 8f);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(10, 0, Width - 20, Height), p.Text, p.Control,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        /// <summary>
        /// A progress bar that only says "working": the accent gradient sliding along a track.
        /// The silent installer reports no percentage, and it is done in seconds.
        /// </summary>
        private sealed class BusyBar : Control
        {
            private readonly Timer _timer = new() { Interval = 25 };
            private float _position;

            public BusyBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _timer.Tick += (s, e) =>
                {
                    _position += 0.012f;
                    if (_position > 1.35f)
                        _position = -0.35f;
                    if (Visible)
                        Invalidate();
                };
                _timer.Start();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    _timer.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                UiPalette p = UiPalette.Current;
                Graphics g = e.Graphics;
                g.Clear(p.Window);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var track = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                UiPalette.FillRound(g, p.Track, track, track.Height / 2f);

                float segment = Width * 0.35f;
                float left = Math.Max(0f, _position * Width);
                float right = Math.Min(Width, _position * Width + segment);
                if (right - left > track.Height)
                {
                    UiPalette.FillRoundGradient(g, new RectangleF(left, 0.5f, right - left, Height - 1f),
                        track.Height / 2f, p.Accent2, p.Accent);
                }
            }
        }
    }
}
