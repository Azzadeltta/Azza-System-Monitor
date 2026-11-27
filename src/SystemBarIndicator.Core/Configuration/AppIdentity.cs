namespace SystemBarIndicator.Configuration
{
    /// <summary>
    /// What the app is called — in one place. Up to 2.3.0 it was "SystemBar Indicator"; the
    /// code's namespaces, projects and solution keep that name (renaming them changes nothing
    /// a user can see), but everything the user or Windows sees comes from here.
    /// </summary>
    public static class AppIdentity
    {
        /// <summary>The name shown to people: window titles, the tray, the installer.</summary>
        public const string DisplayName = "Azza's System Monitor";

        /// <summary>
        /// The same without spaces or punctuation, for everything that is an identifier: the
        /// exe, the install and settings folders, the scheduled task, the startup entry, the
        /// single-instance mutex. The installer and the deploy scripts spell it out themselves
        /// (they cannot read this file) — change them together.
        /// </summary>
        public const string Id = "AzzaSystemMonitor";

        /// <summary>
        /// The identifier up to 2.3.0. Only used to find what an older version left behind:
        /// its settings folder (carried over once, see SettingsStore.MigrateLegacy).
        /// </summary>
        public const string LegacyId = "SystemBarIndicator";
    }
}
