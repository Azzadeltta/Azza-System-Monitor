namespace SystemBarIndicator.Configuration
{
    /// <summary>
    /// The per-user "start with Windows" entry: a value under the HKCU Run key. The registry
    /// itself is the record of whether autostart is on — the setting is deliberately not kept
    /// in <see cref="AppSettings"/>, so a change made in Task Manager's Startup apps page is
    /// reflected instead of being overwritten by a stale copy.
    /// The installer writes the same value in the same shape (installer/AzzaSystemMonitor.iss).
    /// </summary>
    public static class StartupCommand
    {
        /// <summary>Name of the value under both <see cref="RunKeyPath"/> and <see cref="ApprovedKeyPath"/>.</summary>
        public const string ValueName = AppIdentity.Id;

        /// <summary>
        /// The hidden launcher written next to the exe when the elevated scheduled task is set
        /// up (by the installer or deploy/Install.ps1). Starting through it gives the app
        /// administrator rights without a UAC prompt, which temperatures need.
        /// </summary>
        public const string LauncherFileName = "launch.vbs";

        public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>Where Task Manager records that the user disabled a Run entry.</summary>
        public const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        /// <summary>
        /// What the Run value passes to the exe when a launcher exists: the app, started
        /// without administrator rights, then hands over to the launcher and exits.
        /// </summary>
        public const string AutostartArgument = "--autostart";

        /// <summary>
        /// The launcher as a program and its arguments: <c>wscript.exe "launch.vbs"</c>.
        /// </summary>
        public static (string FileName, string Arguments) LauncherCommand(string launcherPath, string systemDirectory) =>
            (systemDirectory.TrimEnd('\\') + @"\wscript.exe", Quote(launcherPath));

        /// <summary>
        /// The command line stored in the Run value. It always names the app's own exe, so
        /// Task Manager's Startup apps page lists the app by its name and icon (through
        /// <c>wscript.exe</c>, as up to 1.0.0's first build, it listed "wscript.exe"). With a
        /// launcher the exe gets <see cref="AutostartArgument"/> and passes the start on to it
        /// (elevated, via the scheduled task); without one it simply starts
        /// (unelevated — everything but temperatures works). The path is quoted:
        /// the default install directory contains no spaces, but a user-chosen one may.
        /// Backslashes are joined by hand rather than with Path.Combine, which would use '/'
        /// when the tests run on another OS.
        /// </summary>
        public static string Build(string exePath, string? launcherPath, string systemDirectory)
        {
            if (string.IsNullOrWhiteSpace(exePath))
                throw new System.ArgumentException("The exe path is required.", nameof(exePath));

            if (!string.IsNullOrWhiteSpace(launcherPath))
            {
                return Quote(exePath) + " " + AutostartArgument;
            }

            return Quote(exePath);
        }

        /// <summary>
        /// Whether Task Manager leaves the entry enabled. It writes a small binary value whose
        /// first byte is even when enabled (0x02, 0x06) and odd when disabled (0x03, 0x07); a
        /// missing value means the user never touched it, which also counts as enabled.
        /// </summary>
        public static bool IsApproved(byte[]? startupApprovedValue) =>
            startupApprovedValue is null ||
            startupApprovedValue.Length == 0 ||
            (startupApprovedValue[0] & 1) == 0;

        private static string Quote(string path) => "\"" + path.Trim('"') + "\"";
    }
}
