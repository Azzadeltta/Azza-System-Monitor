using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SystemBarIndicator.Configuration
{
    /// <summary>
    /// Serialization context for the settings. The source-generated variant is deliberate:
    /// it does not rely on reflection, so it stays correct if the project is ever published
    /// with trimming/AOT (neither of which produces warnings today).
    /// </summary>
    [JsonSourceGenerationOptions(
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip)]
    [JsonSerializable(typeof(AppSettings))]
    internal sealed partial class SettingsJsonContext : JsonSerializerContext
    {
    }

    /// <summary>
    /// Reads and writes the settings file. Loading never throws: any failure (missing file,
    /// corrupt JSON, no permissions) yields the default settings, and the reason is returned
    /// through an out parameter for the caller to log.
    /// </summary>
    public static class SettingsStore
    {
        public const string FileName = "settings.json";

        /// <summary>%LOCALAPPDATA%\AzzaSystemMonitor\settings.json — next to app.log.</summary>
        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppIdentity.Id, FileName);

        /// <summary>Where the settings lived up to 2.3.0, under the app's old name.</summary>
        public static string LegacyDefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppIdentity.LegacyId, FileName);

        /// <summary>
        /// Carries the settings over from an older version's location: if there is no file at
        /// <paramref name="path"/> yet but one at <paramref name="legacyPath"/>, it is copied
        /// (the old one stays, so going back to the old version still works). Never throws
        /// and never overwrites; returns whether a file was copied.
        /// </summary>
        public static bool MigrateLegacy(string path, string legacyPath, out Exception? error)
        {
            error = null;
            try
            {
                if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(legacyPath) ||
                    File.Exists(path) || !File.Exists(legacyPath))
                {
                    return false;
                }

                string? directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                File.Copy(legacyPath, path, overwrite: false);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                error = ex;
                return false;
            }
        }

        /// <summary>Loads normalized settings; on any error, the defaults.</summary>
        public static AppSettings Load(string path, out Exception? error)
        {
            error = null;
            try
            {
                if (!File.Exists(path))
                    return new AppSettings();

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                    return new AppSettings();

                // A file containing "null" is valid JSON that deserializes to null: not an
                // error, but not settings either.
                var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
                return (loaded ?? new AppSettings()).Normalized();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException)
            {
                error = ex;
                return new AppSettings();
            }
        }

        /// <summary>
        /// Saves the settings atomically: write to a temp file alongside, then swap it in.
        /// An interrupted write cannot leave truncated JSON in place of a working file.
        /// Normalized values are always persisted — NaN/infinity are not valid JSON.
        /// </summary>
        public static void Save(string path, AppSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings.Normalized(), SettingsJsonContext.Default.AppSettings);

            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, path, overwrite: true);
        }
    }
}
