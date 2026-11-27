using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using SystemBarIndicator.Configuration;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class SettingsStoreTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _path;

        public SettingsStoreTests()
        {
            // A separate directory per test: the atomic write leaves a .tmp alongside, and
            // GetTempFileName also creates an empty file — we want neither effect here.
            _dir = Path.Combine(Path.GetTempPath(), "sbi-tests-" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, SettingsStore.FileName);
        }

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); }
            catch (IOException) { }
        }

        /// <summary>
        /// The top-level property names in the saved file. Whole names, not a substring search
        /// of the text: that would let "ShowCpu" pass on the strength of "ShowCpuTemp" alone.
        /// </summary>
        private string[] SavedPropertyNames()
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_path));
            return doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        }

        [Fact]
        public void Load_MissingFile_ReturnsDefaultsWithoutError()
        {
            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(AppSettings.DefaultOpacity, s.Opacity, 6);
            Assert.Equal(AppSettings.DefaultBackgroundOpacity, s.BackgroundOpacity, 6);
            Assert.Equal(ThemeNames.Dark, s.Theme);
            Assert.Null(s.BarRight);
            Assert.Null(s.BarTop);
        }

        [Fact]
        public void SaveThenLoad_RoundTripsEveryField()
        {
            var source = new AppSettings
            {
                BarRight = 1885,
                BarTop = 1035,
                TrayOnly = true,
                LockPosition = true,
                ClickThrough = true,
                ReadGpuSensors = false,
                Opacity = 0.71,
                BackgroundOpacity = 0.0,
                Theme = ThemeNames.Custom,
                BackgroundColor = "#FF203040",
                FontScale = 1.25,
                UpdateIntervalMs = 2000,
                UseFahrenheit = true,
                ShowCpu = false,
                ShowCpuTemp = false,
                ShowRam = false,
                ShowGpu = false,
                ShowGpuTemp = false,
                ShowGpuVramUsage = false,
                ShowGpuVramTemp = false,
                ShowDisk = false,
                ShowNetwork = true,
                ShowFps = false,
                CpuOnSecondRow = true,
                CpuTempOnSecondRow = true,
                GpuOnSecondRow = true,
                GpuTempOnSecondRow = true,
                RamOnSecondRow = true,
                VramOnSecondRow = true,
                VramTempOnSecondRow = true,
                FpsOnSecondRow = true,
                DiskOnSecondRow = true,
                NetworkOnSecondRow = true,
                DiskAsNumbers = true,
                NetworkAsNumbers = true,
                RowSpacing = 0.2
            };

            SettingsStore.Save(_path, source);
            var loaded = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(1885, loaded.BarRight);
            Assert.Equal(1035, loaded.BarTop);
            Assert.True(loaded.TrayOnly);
            Assert.True(loaded.LockPosition);
            Assert.True(loaded.ClickThrough);
            Assert.False(loaded.ReadGpuSensors);
            Assert.Equal(0.71, loaded.Opacity, 6);
            Assert.Equal(0.0, loaded.BackgroundOpacity, 6);
            Assert.Equal(ThemeNames.Custom, loaded.Theme);
            Assert.Equal("#FF203040", loaded.BackgroundColor);
            Assert.Equal(1.25, loaded.FontScale, 6);
            Assert.Equal(2000, loaded.UpdateIntervalMs);
            Assert.True(loaded.UseFahrenheit);
            Assert.False(loaded.ShowCpu);
            Assert.False(loaded.ShowCpuTemp);
            Assert.False(loaded.ShowRam);
            Assert.False(loaded.ShowGpu);
            Assert.False(loaded.ShowGpuTemp);
            Assert.False(loaded.ShowGpuVramUsage);
            Assert.False(loaded.ShowGpuVramTemp);
            Assert.False(loaded.ShowDisk);
            Assert.True(loaded.ShowNetwork);
            Assert.False(loaded.ShowFps);
            // Since 1.1.0 the flags are derived from the layout: a hidden value has no row.
            Assert.False(loaded.CpuOnSecondRow);
            Assert.False(loaded.CpuTempOnSecondRow);
            Assert.False(loaded.GpuOnSecondRow);
            Assert.False(loaded.GpuTempOnSecondRow);
            Assert.False(loaded.RamOnSecondRow);
            Assert.False(loaded.VramOnSecondRow);
            Assert.False(loaded.VramTempOnSecondRow);
            Assert.False(loaded.FpsOnSecondRow);
            Assert.False(loaded.DiskOnSecondRow);
            Assert.True(loaded.NetworkOnSecondRow);
            Assert.True(loaded.DiskAsNumbers);
            Assert.True(loaded.NetworkAsNumbers);
            Assert.Equal(0.2, loaded.RowSpacing, 6);
        }

        [Theory]
        [InlineData(nameof(AppSettings.ShowCpu))]
        [InlineData(nameof(AppSettings.ShowCpuTemp))]
        [InlineData(nameof(AppSettings.ShowRam))]
        [InlineData(nameof(AppSettings.ShowGpu))]
        [InlineData(nameof(AppSettings.ShowGpuTemp))]
        [InlineData(nameof(AppSettings.ShowGpuVramUsage))]
        [InlineData(nameof(AppSettings.ShowGpuVramTemp))]
        [InlineData(nameof(AppSettings.ShowDisk))]
        [InlineData(nameof(AppSettings.ShowNetwork))]
        [InlineData(nameof(AppSettings.ShowFps))]
        [InlineData(nameof(AppSettings.ShowPower))]
        [InlineData(nameof(AppSettings.PowerOnSecondRow))]
        [InlineData(nameof(AppSettings.PsuWatts))]
        [InlineData(nameof(AppSettings.RamAsGigabytes))]
        [InlineData(nameof(AppSettings.LongDiskNetworkLabels))]
        [InlineData(nameof(AppSettings.DecimalComma))]
        [InlineData(nameof(AppSettings.HorizontalSpacing))]
        public void Save_WritesEverySectionFlag(string propertyName)
        {
            // The flags must be properties: System.Text.Json would silently skip plain
            // fields, and the section selection would never be persisted at all.
            SettingsStore.Save(_path, new AppSettings());
            Assert.Contains(propertyName, SavedPropertyNames());
        }

        [Theory]
        [InlineData(nameof(AppSettings.CpuOnSecondRow))]
        [InlineData(nameof(AppSettings.CpuTempOnSecondRow))]
        [InlineData(nameof(AppSettings.GpuOnSecondRow))]
        [InlineData(nameof(AppSettings.GpuTempOnSecondRow))]
        [InlineData(nameof(AppSettings.RamOnSecondRow))]
        [InlineData(nameof(AppSettings.VramOnSecondRow))]
        [InlineData(nameof(AppSettings.VramTempOnSecondRow))]
        [InlineData(nameof(AppSettings.FpsOnSecondRow))]
        [InlineData(nameof(AppSettings.DiskOnSecondRow))]
        [InlineData(nameof(AppSettings.NetworkOnSecondRow))]
        [InlineData(nameof(AppSettings.RowSpacing))]
        public void Save_WritesSecondRowSettings(string propertyName)
        {
            // Same trap as the section flags: a plain field would never reach the file.
            SettingsStore.Save(_path, new AppSettings());
            Assert.Contains(propertyName, SavedPropertyNames());
        }

        [Theory]
        [InlineData(nameof(AppSettings.DiskAsNumbers))]
        [InlineData(nameof(AppSettings.NetworkAsNumbers))]
        public void Save_WritesNumbersInsteadOfBars(string propertyName)
        {
            // Same trap as the section flags: a plain field would never reach the file.
            SettingsStore.Save(_path, new AppSettings());
            Assert.Contains(propertyName, SavedPropertyNames());
        }

        [Fact]
        public void Load_PartialJson_KeepsDefaultsForMissingFields()
        {
            File.WriteAllText(_path, "{\"Opacity\": 0.5}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(0.5, s.Opacity, 6);
            Assert.Equal(ThemeNames.Dark, s.Theme);
            Assert.Equal(AppSettings.DefaultIntervalMs, s.UpdateIntervalMs);
            Assert.True(s.ShowNetwork);
        }

        [Fact]
        public void Load_FileWithoutMouseBehaviour_LeavesBothOff()
        {
            // A settings file written before LockPosition/ClickThrough existed: the bar must
            // stay draggable and clickable after an update.
            File.WriteAllText(_path, "{\"SchemaVersion\": 1, \"BarRight\": 1900, \"BarTop\": 1040, \"Opacity\": 0.8}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.False(s.LockPosition);
            Assert.False(s.ClickThrough);
            Assert.True(s.ReadGpuSensors); // older files keep reading the graphics card
            Assert.Equal(1900, s.BarRight);
        }

        [Fact]
        public void Load_FileWithoutShowFps_ShowsFps()
        {
            // A settings file written before the FPS section existed: the section appears after
            // the update, like any default, and the choices that were saved are kept.
            File.WriteAllText(_path, "{\"SchemaVersion\": 1, \"ShowCpu\": true, \"ShowGpu\": false, \"ShowDisk\": false}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.True(s.ShowFps);
            Assert.True(s.ShowCpu);
            Assert.False(s.ShowGpu);
            Assert.False(s.ShowDisk);
        }

        [Fact]
        public void Load_FileWithoutSecondRow_StaysOneRow()
        {
            // A settings file written before the second row existed: after the update the bar
            // is still a single row, the spacing sits at its default, and the choices that were
            // saved are kept.
            File.WriteAllText(_path, "{\"SchemaVersion\": 1, \"BarRight\": 1900, \"FontScale\": 1.25, \"ShowCpu\": true, \"ShowGpu\": false, \"ShowFps\": true}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.False(s.CpuOnSecondRow);
            Assert.False(s.CpuTempOnSecondRow);
            Assert.False(s.GpuOnSecondRow);
            Assert.False(s.GpuTempOnSecondRow);
            Assert.False(s.RamOnSecondRow);
            Assert.False(s.VramOnSecondRow);
            Assert.False(s.VramTempOnSecondRow);
            Assert.False(s.FpsOnSecondRow);
            Assert.False(s.DiskOnSecondRow);
            Assert.False(s.NetworkOnSecondRow);
            Assert.Equal(AppSettings.DefaultRowSpacing, s.RowSpacing, 6);
            Assert.Equal(1900, s.BarRight);
            Assert.Equal(1.25, s.FontScale, 6);
            Assert.False(s.ShowGpu);
        }

        [Fact]
        public void Load_FileFrom206_LeavesNewerSettingsOffAndKeepsTheRest()
        {
            // A settings file as 2.0.6 wrote it: the second row and its spacing, but no row of a
            // temperature's own and no numbers instead of bars. Those load off — disk and network
            // keep their bars, and every temperature sits on the top row (in 2.0.6 it went along
            // with its load) — and everything the file saved is kept.
            File.WriteAllText(_path, """
                {
                  "SchemaVersion": 1,
                  "BarRight": 1900,
                  "BarTop": 1040,
                  "TrayOnly": false,
                  "LockPosition": true,
                  "ClickThrough": false,
                  "ReadGpuSensors": true,
                  "Opacity": 0.85,
                  "BackgroundOpacity": 0.6,
                  "Theme": "Light",
                  "BackgroundColor": "#FF191919",
                  "FontScale": 1.25,
                  "UpdateIntervalMs": 2000,
                  "UseFahrenheit": false,
                  "AutoUpdate": true,
                  "PerfCounterNoticeShown": false,
                  "ShowCpu": true,
                  "ShowCpuTemp": true,
                  "ShowRam": true,
                  "ShowGpu": true,
                  "ShowGpuTemp": true,
                  "ShowGpuVramUsage": true,
                  "ShowGpuVramTemp": true,
                  "ShowDisk": true,
                  "ShowNetwork": true,
                  "ShowFps": false,
                  "CpuOnSecondRow": false,
                  "GpuOnSecondRow": true,
                  "RamOnSecondRow": false,
                  "VramOnSecondRow": true,
                  "FpsOnSecondRow": false,
                  "DiskOnSecondRow": true,
                  "NetworkOnSecondRow": true,
                  "RowSpacing": 0.3
                }
                """);

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            // A temperature is one tile with its load since 1.1.0, so it follows the load's row.
            Assert.False(s.CpuTempOnSecondRow);
            Assert.True(s.GpuTempOnSecondRow);
            Assert.False(s.VramTempOnSecondRow); // VRAM temperature is a tile of its own
            Assert.False(s.DiskAsNumbers);
            Assert.False(s.NetworkAsNumbers);

            Assert.False(s.CpuOnSecondRow);
            Assert.True(s.GpuOnSecondRow);
            Assert.False(s.RamOnSecondRow);
            Assert.True(s.VramOnSecondRow);
            Assert.False(s.FpsOnSecondRow);
            Assert.True(s.DiskOnSecondRow);
            Assert.True(s.NetworkOnSecondRow);
            Assert.Equal(0.3, s.RowSpacing, 6);
            Assert.Equal(1900, s.BarRight);
            Assert.Equal(1040, s.BarTop);
            Assert.True(s.LockPosition);
            Assert.Equal(0.85, s.Opacity, 6);
            Assert.Equal(0.6, s.BackgroundOpacity, 6);
            Assert.Equal(ThemeNames.Light, s.Theme);
            Assert.Equal(1.25, s.FontScale, 6);
            Assert.Equal(2000, s.UpdateIntervalMs);
            Assert.True(s.ShowGpu);
            Assert.False(s.ShowFps);
        }

        [Theory]
        [InlineData(nameof(AppSettings.LockPosition))]
        [InlineData(nameof(AppSettings.ClickThrough))]
        public void Save_WritesMouseBehaviour(string propertyName)
        {
            // Same trap as the section flags: a plain field would never reach the file.
            SettingsStore.Save(_path, new AppSettings());
            Assert.Contains(propertyName, SavedPropertyNames());
        }

        [Fact]
        public void Load_BrokenJson_ReturnsDefaultsAndReportsError()
        {
            File.WriteAllText(_path, "{{{ this is not json");

            var s = SettingsStore.Load(_path, out var error);

            Assert.NotNull(error);
            Assert.Equal(AppSettings.DefaultOpacity, s.Opacity, 6);
        }

        [Fact]
        public void Load_NullDocument_ReturnsDefaults()
        {
            // "null" is valid JSON that yields null: without an explicit check this would
            // be a NullReferenceException.
            File.WriteAllText(_path, "null");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(ThemeNames.Dark, s.Theme);
        }

        [Fact]
        public void Load_EmptyFile_ReturnsDefaults()
        {
            File.WriteAllText(_path, "   ");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(AppSettings.DefaultOpacity, s.Opacity, 6);
        }

        [Fact]
        public void Load_NullStringProperty_DoesNotProduceNullTheme()
        {
            // Nullable annotations do not affect deserialization — null reaches the property.
            File.WriteAllText(_path, "{\"Theme\": null, \"BackgroundColor\": null}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(ThemeNames.Dark, s.Theme);
            Assert.Equal(ColorCodec.Default, s.BackgroundColor);
        }

        [Fact]
        public void Load_OutOfRangeValues_AreNormalized()
        {
            File.WriteAllText(_path, "{\"Opacity\": 42, \"FontScale\": 0.01, \"RowSpacing\": 42, \"UpdateIntervalMs\": 137, \"Theme\": \"neon\"}");

            var s = SettingsStore.Load(_path, out _);

            Assert.Equal(AppSettings.MaxOpacity, s.Opacity, 6);
            Assert.Equal(AppSettings.MinFontScale, s.FontScale, 6);
            Assert.Equal(AppSettings.MaxRowSpacing, s.RowSpacing, 6);
            Assert.Equal(500, s.UpdateIntervalMs);
            Assert.Equal(ThemeNames.Dark, s.Theme);
        }

        [Fact]
        public void Load_UnknownFields_AreIgnored()
        {
            File.WriteAllText(_path, "{\"Opacity\": 0.8, \"BrandNewField\": [1,2,3]}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(0.8, s.Opacity, 6);
        }

        [Fact]
        public void Load_JsonWithCommentsAndTrailingComma_IsAccepted()
        {
            // The file is documented as hand-editable — small liberties must not break it.
            File.WriteAllText(_path, "{\n  // opacity\n  \"Opacity\": 0.6,\n}");

            var s = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(0.6, s.Opacity, 6);
        }

        [Fact]
        public void Save_NonFiniteValues_DoNotThrow()
        {
            // NaN cannot be written to JSON — Save must persist a normalized copy.
            var broken = new AppSettings { Opacity = double.NaN, FontScale = double.PositiveInfinity, RowSpacing = double.NaN };

            SettingsStore.Save(_path, broken);
            var loaded = SettingsStore.Load(_path, out var error);

            Assert.Null(error);
            Assert.Equal(AppSettings.DefaultOpacity, loaded.Opacity, 6);
            Assert.Equal(AppSettings.DefaultFontScale, loaded.FontScale, 6);
            Assert.Equal(AppSettings.DefaultRowSpacing, loaded.RowSpacing, 6);
        }

        [Fact]
        public void Save_OverwritesPreviousFileAndLeavesNoTempBehind()
        {
            SettingsStore.Save(_path, new AppSettings { Opacity = 0.5 });
            SettingsStore.Save(_path, new AppSettings { Opacity = 0.9 });

            var s = SettingsStore.Load(_path, out _);

            Assert.Equal(0.9, s.Opacity, 6);
            Assert.False(File.Exists(_path + ".tmp"));
        }

        [Fact]
        public void Save_CreatesMissingDirectory()
        {
            string nested = Path.Combine(_dir, "sub", "dir", SettingsStore.FileName);

            SettingsStore.Save(nested, new AppSettings());

            Assert.True(File.Exists(nested));
        }

        [Fact]
        public void DefaultPath_PointsNextToApplicationLog()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            Assert.Equal(Path.Combine(local, "AzzaSystemMonitor", SettingsStore.FileName), SettingsStore.DefaultPath);
            // ...and the older versions' file under the app's previous name.
            Assert.Equal(Path.Combine(local, "SystemBarIndicator", SettingsStore.FileName), SettingsStore.LegacyDefaultPath);
        }

        [Fact]
        public void AppIdentity_IdIsUsableAsAFileAndTaskName()
        {
            Assert.Equal("Azza's System Monitor", AppIdentity.DisplayName);
            Assert.Equal("AzzaSystemMonitor", AppIdentity.Id);
            Assert.All(AppIdentity.Id, c => Assert.True(char.IsAsciiLetterOrDigit(c)));
            Assert.NotEqual(AppIdentity.Id, AppIdentity.LegacyId);
        }

        [Fact]
        public void MigrateLegacy_CopiesTheOldSettingsOnce_AndKeepsTheOldFile()
        {
            string root = Path.Combine(Path.GetTempPath(), "sbi-migrate-" + Guid.NewGuid().ToString("N"));
            string legacy = Path.Combine(root, "old", SettingsStore.FileName);
            string current = Path.Combine(root, "new", SettingsStore.FileName);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(legacy)!);
                SettingsStore.Save(legacy, new AppSettings { ShowPower = true, PsuWatts = 850 });

                Assert.True(SettingsStore.MigrateLegacy(current, legacy, out var error));
                Assert.Null(error);
                Assert.True(File.Exists(legacy));
                AppSettings loaded = SettingsStore.Load(current, out _);
                Assert.True(loaded.ShowPower);
                Assert.Equal(850, loaded.PsuWatts);

                // A second start: the new file exists, so the old one is not copied over it.
                SettingsStore.Save(current, new AppSettings { PsuWatts = 1000 });
                Assert.False(SettingsStore.MigrateLegacy(current, legacy, out _));
                Assert.Equal(1000, SettingsStore.Load(current, out _).PsuWatts);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void MigrateLegacy_WithNothingToCarryOver_DoesNothing()
        {
            string root = Path.Combine(Path.GetTempPath(), "sbi-migrate-" + Guid.NewGuid().ToString("N"));
            string current = Path.Combine(root, "new", SettingsStore.FileName);

            Assert.False(SettingsStore.MigrateLegacy(current, Path.Combine(root, "old", SettingsStore.FileName), out var error));
            Assert.Null(error);
            Assert.False(File.Exists(current));
            Assert.False(SettingsStore.MigrateLegacy("", "", out _));
        }
    }
}
