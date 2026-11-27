using System;
using System.IO;
using Microsoft.Win32;
using SystemBarIndicator.Configuration;

namespace SystemBarIndicator
{
    /// <summary>
    /// Turns "start with Windows" on and off through a value under the per-user Run key
    /// (HKCU, so no administrator rights are needed). The registry is the single source of
    /// truth — nothing is kept in <see cref="AppSettings"/> — so a change made in Task
    /// Manager's Startup apps page shows up in the settings window instead of being
    /// overwritten by a stale copy, and the settings "Defaults" button, which resets
    /// <see cref="AppSettings"/>, never turns autostart off. The installer writes the same
    /// value in the same shape (<see cref="StartupCommand"/>), so an entry it made is
    /// recognised here and can be removed from the settings window.
    /// </summary>
    internal static class StartupRegistration
    {
        /// <summary>
        /// Whether Windows will start the app at sign-in: our Run value is present and Task
        /// Manager has not disabled it. Never throws — the settings window asks while it opens,
        /// and an unreadable registry must not keep it from opening.
        /// </summary>
        public static bool IsEnabled()
        {
            try
            {
                using RegistryKey? run = Registry.CurrentUser.OpenSubKey(StartupCommand.RunKeyPath);
                if (run?.GetValue(StartupCommand.ValueName) is not string command || string.IsNullOrWhiteSpace(command))
                    return false;

                using RegistryKey? approved = Registry.CurrentUser.OpenSubKey(StartupCommand.ApprovedKeyPath);
                return StartupCommand.IsApproved(approved?.GetValue(StartupCommand.ValueName) as byte[]);
            }
            catch (Exception ex)
            {
                Logger.Error("StartupRegistration.IsEnabled", ex);
                return false;
            }
        }

        /// <summary>Writes or removes the Run entry. Returns false (and logs why) when the registry refused.</summary>
        public static bool TrySetEnabled(bool enabled)
        {
            try
            {
                if (enabled)
                {
                    string command = BuildCommand();
                    using (RegistryKey run = Registry.CurrentUser.CreateSubKey(StartupCommand.RunKeyPath))
                        run.SetValue(StartupCommand.ValueName, command, RegistryValueKind.String);

                    // Ticking the box is an explicit "yes": an earlier "Disable" in Task Manager
                    // would otherwise keep Windows from running the entry just written, and the
                    // box would show unticked the next time the window opens.
                    DeleteApproval();
                    Logger.Warn($"startup: Run entry set to {command}");
                }
                else
                {
                    using (RegistryKey? run = Registry.CurrentUser.OpenSubKey(StartupCommand.RunKeyPath, writable: true))
                        run?.DeleteValue(StartupCommand.ValueName, throwOnMissingValue: false);

                    // Without its Run value the approval record is an orphan; dropping it means a
                    // later re-enable starts from a clean slate.
                    DeleteApproval();
                    Logger.Warn("startup: Run entry removed");
                }

                return true;
            }
            catch (Exception ex)
            {
                Logger.Error("StartupRegistration.TrySetEnabled", ex);
                return false;
            }
        }

        // The launcher only exists when the elevated scheduled task was set up; starting through
        // it gives the app administrator rights without a UAC prompt, which temperatures need.
        // Without it the exe is started directly and runs unelevated.
        private static string BuildCommand()
        {
            string exePath = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, AppIdentity.Id + ".exe");
            string launcher = Path.Combine(AppContext.BaseDirectory, StartupCommand.LauncherFileName);
            return StartupCommand.Build(exePath, File.Exists(launcher) ? launcher : null, Environment.SystemDirectory);
        }

        private static void DeleteApproval()
        {
            using RegistryKey? approved = Registry.CurrentUser.OpenSubKey(StartupCommand.ApprovedKeyPath, writable: true);
            approved?.DeleteValue(StartupCommand.ValueName, throwOnMissingValue: false);
        }
    }
}
