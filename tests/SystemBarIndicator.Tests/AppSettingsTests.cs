using SystemBarIndicator.Configuration;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class AppSettingsTests
    {
        [Theory]
        [InlineData(0.0, AppSettings.MinOpacity)]
        [InlineData(-1.0, AppSettings.MinOpacity)]
        [InlineData(0.5, 0.5)]
        [InlineData(1.0, 1.0)]
        [InlineData(3.0, AppSettings.MaxOpacity)]
        public void Normalized_ClampsOpacity(double value, double expected)
        {
            var s = new AppSettings { Opacity = value }.Normalized();
            Assert.Equal(expected, s.Opacity, 6);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Normalized_ReplacesNonFiniteOpacityWithDefault(double value)
        {
            var s = new AppSettings { Opacity = value }.Normalized();
            Assert.Equal(AppSettings.DefaultOpacity, s.Opacity, 6);
        }

        [Theory]
        [InlineData(0.0, 0.0)]                 // a fully transparent background is allowed
        [InlineData(-1.0, AppSettings.MinBackgroundOpacity)]
        [InlineData(0.25, 0.25)]
        [InlineData(1.0, 1.0)]
        [InlineData(3.0, AppSettings.MaxBackgroundOpacity)]
        public void Normalized_ClampsBackgroundOpacity(double value, double expected)
        {
            var s = new AppSettings { BackgroundOpacity = value }.Normalized();
            Assert.Equal(expected, s.BackgroundOpacity, 6);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Normalized_ReplacesNonFiniteBackgroundOpacityWithDefault(double value)
        {
            var s = new AppSettings { BackgroundOpacity = value }.Normalized();
            Assert.Equal(AppSettings.DefaultBackgroundOpacity, s.BackgroundOpacity, 6);
        }

        [Fact]
        public void BackgroundAndContentOpacityAreIndependent()
        {
            var s = new AppSettings { Opacity = 1.0, BackgroundOpacity = 0.0 }.Normalized();
            Assert.Equal(1.0, s.Opacity, 6);
            Assert.Equal(0.0, s.BackgroundOpacity, 6);
        }

        [Theory]
        [InlineData(0.1, AppSettings.MinFontScale)]
        [InlineData(1.25, 1.25)]
        [InlineData(9.0, AppSettings.MaxFontScale)]
        [InlineData(double.NaN, AppSettings.DefaultFontScale)]
        public void Normalized_ClampsFontScale(double value, double expected)
        {
            var s = new AppSettings { FontScale = value }.Normalized();
            Assert.Equal(expected, s.FontScale, 6);
        }

        [Theory]
        [InlineData(-1.0, 0.0)]
        [InlineData(0.0, 0.0)]      // rows close together in the middle of the bar
        [InlineData(0.3, 0.3)]
        [InlineData(1.0, 1.0)]      // rows against the top and bottom edges
        [InlineData(2.0, 1.0)]
        public void Normalized_ClampsRowSpacing(double value, double expected)
        {
            var s = new AppSettings { RowSpacing = value }.Normalized();
            Assert.Equal(expected, s.RowSpacing, 6);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Normalized_ReplacesNonFiniteRowSpacingWithDefault(double value)
        {
            var s = new AppSettings { RowSpacing = value }.Normalized();
            Assert.Equal(AppSettings.DefaultRowSpacing, s.RowSpacing, 6);
        }

        [Theory]
        [InlineData(500, 500)]
        [InlineData(1000, 1000)]
        [InlineData(5000, 5000)]
        [InlineData(137, 500)]      // closer to 500
        [InlineData(0, 500)]
        [InlineData(-100, 500)]
        [InlineData(1400, 1000)]    // 400 vs 600 — closer to 1000
        [InlineData(1700, 2000)]
        [InlineData(999999, 5000)]  // closer to the maximum
        public void Normalized_SnapsIntervalToAllowed(int value, int expected)
        {
            var s = new AppSettings { UpdateIntervalMs = value }.Normalized();
            Assert.Equal(expected, s.UpdateIntervalMs);
        }

        [Theory]
        [InlineData("Dark", "Dark")]
        [InlineData("Light", "Light")]
        [InlineData("Custom", "Custom")]
        [InlineData("neon", "Dark")]
        [InlineData("", "Dark")]
        [InlineData(null, "Dark")]      // JSON can slip a null into a non-nullable property
        public void Normalized_FallsBackToDarkForUnknownTheme(string? theme, string expected)
        {
            var s = new AppSettings { Theme = theme! }.Normalized();
            Assert.Equal(expected, s.Theme);
        }

        [Fact]
        public void Normalized_RepairsBackgroundColor()
        {
            Assert.Equal(ColorCodec.Default, new AppSettings { BackgroundColor = "not a colour" }.Normalized().BackgroundColor);
            Assert.Equal(ColorCodec.Default, new AppSettings { BackgroundColor = null! }.Normalized().BackgroundColor);
            Assert.Equal("#FF102030", new AppSettings { BackgroundColor = "102030" }.Normalized().BackgroundColor);
        }

        [Fact]
        public void Normalized_KeepsAtLeastOneSectionVisible()
        {
            var s = new AppSettings
            {
                ShowCpu = false,
                ShowCpuTemp = false,
                ShowRam = false,
                ShowGpu = false,
                ShowGpuTemp = false,
                ShowGpuVramUsage = false,
                ShowGpuVramTemp = false,
                ShowDisk = false,
                ShowNetwork = false,
                ShowFps = false
            }.Normalized();

            Assert.True(s.ShowCpu);
        }

        [Fact]
        public void Normalized_DoesNotForceCpuWhenSomethingElseVisible()
        {
            var s = new AppSettings { ShowCpu = false, ShowRam = true }.Normalized();
            Assert.False(s.ShowCpu);
        }

        [Fact]
        public void Normalized_FpsAloneCountsAsVisibleSection()
        {
            var s = new AppSettings
            {
                ShowCpu = false,
                ShowCpuTemp = false,
                ShowRam = false,
                ShowGpu = false,
                ShowGpuTemp = false,
                ShowGpuVramUsage = false,
                ShowGpuVramTemp = false,
                ShowDisk = false,
                ShowNetwork = false,
                ShowFps = true
            }.Normalized();

            Assert.False(s.ShowCpu);
            Assert.True(s.ShowFps);
        }

        [Fact]
        public void Power_IsOffByDefault_WithA750WattSupply()
        {
            var s = new AppSettings();

            Assert.False(s.ShowPower);
            Assert.False(s.PowerOnSecondRow);
            Assert.Equal(750, s.PsuWatts);
            Assert.Equal(750, s.Normalized().PsuWatts);
        }

        [Fact]
        public void Normalized_PowerAloneCountsAsVisibleSection()
        {
            var s = new AppSettings
            {
                ShowCpu = false,
                ShowCpuTemp = false,
                ShowRam = false,
                ShowGpu = false,
                ShowGpuTemp = false,
                ShowGpuVramUsage = false,
                ShowGpuVramTemp = false,
                ShowDisk = false,
                ShowNetwork = false,
                ShowFps = false,
                ShowPower = true
            }.Normalized();

            Assert.False(s.ShowCpu);
            Assert.True(s.ShowPower);
        }

        [Theory]
        [InlineData(0, 750)]        // missing or nonsense: the default
        [InlineData(-200, 750)]
        [InlineData(100, 300)]      // clamped into the range
        [InlineData(650, 650)]
        [InlineData(9000, 2000)]
        public void Normalized_RepairsPsuWatts(int stored, int expected)
        {
            Assert.Equal(expected, new AppSettings { PsuWatts = stored }.Normalized().PsuWatts);
        }

        [Fact]
        public void RamAsGigabytes_IsOffByDefault_AndCloned()
        {
            Assert.False(new AppSettings().RamAsGigabytes);
            Assert.True(new AppSettings { RamAsGigabytes = true }.Clone().RamAsGigabytes);
            Assert.True(new AppSettings { RamAsGigabytes = true }.Normalized().RamAsGigabytes);
            // Laid out anew on every frame: no GDI+ resources to rebuild.
            Assert.False(new AppSettings().DiffersInAppearance(new AppSettings { RamAsGigabytes = true }));
        }

        [Theory]
        [InlineData(1.0, 1.0)]
        [InlineData(0.0, 0.0)]                       // fully compact is allowed
        [InlineData(0.5, 0.5)]
        [InlineData(3.0, 3.0)]
        [InlineData(-1.0, 0.0)]
        [InlineData(9.0, 3.0)]
        [InlineData(double.NaN, 1.0)]
        [InlineData(double.PositiveInfinity, 1.0)]
        public void Normalized_ClampsHorizontalSpacing(double stored, double expected)
        {
            Assert.Equal(expected, new AppSettings { HorizontalSpacing = stored }.Normalized().HorizontalSpacing, 6);
        }

        [Fact]
        public void SecondBarSpacing_FollowsTheMainBarUntilItIsSetSeparately()
        {
            var follows = new AppSettings { HorizontalSpacing = 1.5 };
            Assert.Null(follows.SecondBarHorizontalSpacing);
            Assert.Equal(1.5, follows.HorizontalSpacingFor(secondBar: false), 6);
            Assert.Equal(1.5, follows.HorizontalSpacingFor(secondBar: true), 6);

            var separate = new AppSettings { HorizontalSpacing = 1.5, SecondBarHorizontalSpacing = 0.5 };
            Assert.Equal(1.5, separate.HorizontalSpacingFor(secondBar: false), 6);
            Assert.Equal(0.5, separate.HorizontalSpacingFor(secondBar: true), 6);
            Assert.Equal(0.5, separate.Clone().SecondBarHorizontalSpacing);
        }

        [Fact]
        public void Normalized_ClampsOrDropsTheSecondBarSpacing()
        {
            Assert.Equal(3.0, new AppSettings { SecondBarHorizontalSpacing = 9.0 }.Normalized().SecondBarHorizontalSpacing);
            Assert.Equal(0.0, new AppSettings { SecondBarHorizontalSpacing = -2.0 }.Normalized().SecondBarHorizontalSpacing);
            // Unusable: back to following the main bar.
            Assert.Null(new AppSettings { SecondBarHorizontalSpacing = double.NaN }.Normalized().SecondBarHorizontalSpacing);
            Assert.Null(new AppSettings().Normalized().SecondBarHorizontalSpacing);
        }

        [Fact]
        public void HorizontalSpacing_IsTheStandardLookByDefault()
        {
            var s = new AppSettings();

            Assert.Equal(1.0, s.HorizontalSpacing, 6);
            Assert.Equal(0.5, new AppSettings { HorizontalSpacing = 0.5 }.Clone().HorizontalSpacing, 6);
            // Gaps are measured anew on every frame: no GDI+ resources to rebuild.
            Assert.False(s.DiffersInAppearance(new AppSettings { HorizontalSpacing = 2.0 }));
        }

        [Fact]
        public void Position_IsStoredByTheLeftEdge_TheOldRightEdgeIsKeptForMigration()
        {
            var s = new AppSettings
            {
                BarLeft = 10, BarRight = 414, BarTop = 1035,
                SecondBarLeft = -1080, SecondBarRight = -676, SecondBarTop = 1410
            };

            foreach (AppSettings copy in new[] { s.Clone(), s.Normalized() })
            {
                Assert.Equal(10, copy.BarLeft);
                Assert.Equal(414, copy.BarRight);
                Assert.Equal(1035, copy.BarTop);
                Assert.Equal(-1080, copy.SecondBarLeft);
                Assert.Equal(-676, copy.SecondBarRight);
                Assert.Equal(1410, copy.SecondBarTop);
            }
            Assert.Null(new AppSettings().BarLeft);
            Assert.Null(new AppSettings().SecondBarLeft);
        }

        [Fact]
        public void SecondBar_FollowsTheMainBarUntilItIsChosenSeparately()
        {
            // A settings file from before the split has no second-bar values: both bars look
            // the way the single pair says.
            var old = new AppSettings { DiskAsNumbers = true, NetworkAsNumbers = false };
            Assert.Null(old.SecondBarDiskAsNumbers);
            Assert.True(old.DiskShownAsNumbers(secondBar: false));
            Assert.True(old.DiskShownAsNumbers(secondBar: true));
            Assert.False(old.NetworkShownAsNumbers(secondBar: true));

            // Chosen separately, each bar goes its own way — in both directions.
            var split = new AppSettings
            {
                DiskAsNumbers = true,
                NetworkAsNumbers = false,
                SecondBarDiskAsNumbers = false,
                SecondBarNetworkAsNumbers = true
            };
            Assert.True(split.DiskShownAsNumbers(secondBar: false));
            Assert.False(split.DiskShownAsNumbers(secondBar: true));
            Assert.False(split.NetworkShownAsNumbers(secondBar: false));
            Assert.True(split.NetworkShownAsNumbers(secondBar: true));
        }

        [Fact]
        public void SecondBarNumbers_AreClonedAndKeptByNormalized()
        {
            var s = new AppSettings { SecondBarDiskAsNumbers = false, SecondBarNetworkAsNumbers = true };

            Assert.False(s.Clone().SecondBarDiskAsNumbers);
            Assert.True(s.Clone().SecondBarNetworkAsNumbers);
            Assert.True(s.Normalized().SecondBarNetworkAsNumbers);
            Assert.Null(new AppSettings().Normalized().SecondBarDiskAsNumbers);
            Assert.False(new AppSettings().DiffersInAppearance(s));
        }

        [Fact]
        public void ValueColors_AreDynamicByDefault_AndMyColoursStartAsGreenYellowRed()
        {
            var s = new AppSettings();

            Assert.Equal(ValueColorModes.Dynamic, s.ValueColors);
            // "Dynamic with my colours" looks like plain Dynamic until a colour is picked.
            Assert.Equal("#FF4CAF50", s.LowColor);
            Assert.Equal("#FFFFC107", s.MediumColor);
            Assert.Equal("#FFF44336", s.HighColor);
            Assert.False(s.DiffersInAppearance(new AppSettings { ValueColors = ValueColorModes.Custom, CpuColor = "#FF112233" }));
        }

        [Theory]
        [InlineData(ValueColorModes.Dynamic)]
        [InlineData(ValueColorModes.Theme)]
        [InlineData(ValueColorModes.DynamicCustom)]
        public void Normalized_KeepsEveryKnownColourMode(string mode)
        {
            Assert.True(ValueColorModes.IsKnown(mode));
            Assert.Equal(mode, new AppSettings { ValueColors = mode }.Normalized().ValueColors);
            Assert.Equal(mode, new AppSettings { ValueColors = mode }.Clone().ValueColors);
        }

        [Theory]
        [InlineData("rainbow")]
        [InlineData("")]
        [InlineData(null)]
        public void Normalized_UnknownColourMode_FallsBackToDynamic(string? mode)
        {
            Assert.Equal(ValueColorModes.Dynamic, new AppSettings { ValueColors = mode! }.Normalized().ValueColors);
        }

        [Fact]
        public void CustomColor_ReadsAndWritesEveryValue()
        {
            var s = new AppSettings();
            int i = 0;
            foreach (ValueKind kind in System.Enum.GetValues<ValueKind>())
            {
                string colour = "#FF0000" + (0x10 + i++).ToString("X2");
                s.SetCustomColor(kind, colour);
                Assert.Equal(colour, s.CustomColor(kind));
                Assert.Equal(colour, s.Clone().CustomColor(kind));
            }
            // Ten values (the nine readings and the refresh rate), ten different colours: no
            // two share a property.
            Assert.Equal(10, i);
            Assert.Equal("#FF000010", s.CpuColor);
            Assert.Equal("#FF000018", s.FpsColor);
        }

        [Fact]
        public void Normalized_RepairsColoursToTheirOwnDefaults()
        {
            var defaults = new AppSettings();
            var s = new AppSettings
            {
                LowColor = "not a colour", MediumColor = null!, HighColor = "#abcdef",
                CpuColor = "", RamColor = "#80102030"
            }.Normalized();

            Assert.Equal(defaults.LowColor, s.LowColor);
            Assert.Equal(defaults.MediumColor, s.MediumColor);
            Assert.Equal("#FFABCDEF", s.HighColor);        // six digits: opaque, upper case
            Assert.Equal(defaults.CpuColor, s.CpuColor);   // back to CPU's default, not to black
            Assert.Equal("#80102030", s.RamColor);
            Assert.Equal(defaults.FpsColor, s.FpsColor);
        }

        [Fact]
        public void LightMode_IsOffByDefault_SoTheWindowIsDark()
        {
            Assert.False(new AppSettings().LightMode);
            Assert.True(new AppSettings { LightMode = true }.Clone().LightMode);
            Assert.True(new AppSettings { LightMode = true }.Normalized().LightMode);
            // It recolours the settings window and menus, not the bar's own drawing resources.
            Assert.False(new AppSettings().DiffersInAppearance(new AppSettings { LightMode = true }));
        }

        [Fact]
        public void DecimalComma_IsOffByDefault_AndCloned()
        {
            Assert.False(new AppSettings().DecimalComma);
            Assert.True(new AppSettings { DecimalComma = true }.Clone().DecimalComma);
            Assert.True(new AppSettings { DecimalComma = true }.Normalized().DecimalComma);
            Assert.False(new AppSettings().DiffersInAppearance(new AppSettings { DecimalComma = true }));
        }

        [Fact]
        public void LongDiskNetworkLabels_IsOffByDefault_AndCloned()
        {
            Assert.False(new AppSettings().LongDiskNetworkLabels);
            Assert.True(new AppSettings { LongDiskNetworkLabels = true }.Clone().LongDiskNetworkLabels);
            Assert.True(new AppSettings { LongDiskNetworkLabels = true }.Normalized().LongDiskNetworkLabels);
            Assert.False(new AppSettings().DiffersInAppearance(new AppSettings { LongDiskNetworkLabels = true }));
        }

        [Fact]
        public void Clone_CopiesPowerSettings()
        {
            var copy = new AppSettings { ShowPower = true, PowerOnSecondRow = true, PsuWatts = 1000 }.Clone();

            Assert.True(copy.ShowPower);
            Assert.True(copy.PowerOnSecondRow);
            Assert.Equal(1000, copy.PsuWatts);
        }

        [Fact]
        public void Normalized_GpuSectionsDoNotCountWhileGpuSensorsAreOff()
        {
            // Only GPU sections ticked, but the card is not read: the bar would be empty.
            var s = new AppSettings
            {
                ReadGpuSensors = false,
                ShowCpu = false,
                ShowCpuTemp = false,
                ShowRam = false,
                ShowGpu = true,
                ShowGpuTemp = true,
                ShowGpuVramUsage = false,
                ShowGpuVramTemp = false,
                ShowDisk = false,
                ShowNetwork = false,
                ShowFps = false
            }.Normalized();

            Assert.True(s.ShowCpu);
            Assert.True(s.ShowGpu); // kept for when the sensors are switched back on
        }

        [Fact]
        public void ReadGpuSensors_IsOnByDefault()
        {
            Assert.True(new AppSettings().ReadGpuSensors);
        }

        [Fact]
        public void SecondRow_IsOffByDefault()
        {
            // Nothing moves to a second row until the user asks for it: the bar stays one row.
            var s = new AppSettings();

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
            // ...and the default spacing is one that normalization keeps.
            Assert.Equal(AppSettings.DefaultRowSpacing, s.Normalized().RowSpacing, 6);
        }

        [Fact]
        public void DiskAndNetwork_ShowBarsByDefault()
        {
            // Numbers instead of bars is opt-in: the bars are the original look.
            var s = new AppSettings();

            Assert.False(s.DiskAsNumbers);
            Assert.False(s.NetworkAsNumbers);
        }

        [Fact]
        public void Normalized_DoesNotMutateSource()
        {
            var source = new AppSettings { Opacity = 5.0, UpdateIntervalMs = 137, Theme = "neon" };
            source.Normalized();

            Assert.Equal(5.0, source.Opacity, 6);
            Assert.Equal(137, source.UpdateIntervalMs);
            Assert.Equal("neon", source.Theme);
        }

        [Fact]
        public void Normalized_PreservesPositionAndUnits()
        {
            var s = new AppSettings { BarRight = 1900, BarTop = 1040, UseFahrenheit = true }.Normalized();

            Assert.Equal(1900, s.BarRight);
            Assert.Equal(1040, s.BarTop);
            Assert.True(s.UseFahrenheit);
        }

        [Fact]
        public void Normalized_FixesNonPositiveSchemaVersion()
        {
            Assert.Equal(1, new AppSettings { SchemaVersion = 0 }.Normalized().SchemaVersion);
            Assert.Equal(2, new AppSettings { SchemaVersion = 2 }.Normalized().SchemaVersion);
        }

        [Fact]
        public void SecondBar_IsOffAndUnplacedByDefault()
        {
            var s = new AppSettings().Normalized();

            Assert.False(s.ShowSecondBar);
            Assert.Null(s.SecondBarRight);
            Assert.Null(s.SecondBarTop);
        }

        [Fact]
        public void Clone_CopiesEveryField()
        {
            var source = new AppSettings
            {
                SchemaVersion = 3,
                ShowSecondBar = true,
                SecondBarRight = 300,
                SecondBarTop = 400,
                BarRight = 100,
                BarTop = 200,
                TrayOnly = true,
                LockPosition = true,
                ClickThrough = true,
                ReadGpuSensors = false,
                Opacity = 0.6,
                BackgroundOpacity = 0.15,
                Theme = ThemeNames.Light,
                BackgroundColor = "#FF010203",
                FontScale = 1.5,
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

            var copy = source.Clone();

            Assert.Equal(source.SchemaVersion, copy.SchemaVersion);
            Assert.Equal(source.BarRight, copy.BarRight);
            Assert.Equal(source.BarTop, copy.BarTop);
            Assert.Equal(source.TrayOnly, copy.TrayOnly);
            Assert.Equal(source.ShowSecondBar, copy.ShowSecondBar);
            Assert.Equal(source.SecondBarRight, copy.SecondBarRight);
            Assert.Equal(source.SecondBarTop, copy.SecondBarTop);
            Assert.Equal(source.LockPosition, copy.LockPosition);
            Assert.Equal(source.ClickThrough, copy.ClickThrough);
            Assert.Equal(source.ReadGpuSensors, copy.ReadGpuSensors);
            Assert.Equal(source.Opacity, copy.Opacity, 6);
            Assert.Equal(source.BackgroundOpacity, copy.BackgroundOpacity, 6);
            Assert.Equal(source.Theme, copy.Theme);
            Assert.Equal(source.BackgroundColor, copy.BackgroundColor);
            Assert.Equal(source.FontScale, copy.FontScale, 6);
            Assert.Equal(source.UpdateIntervalMs, copy.UpdateIntervalMs);
            Assert.Equal(source.UseFahrenheit, copy.UseFahrenheit);
            Assert.Equal(source.ShowCpu, copy.ShowCpu);
            Assert.Equal(source.ShowCpuTemp, copy.ShowCpuTemp);
            Assert.Equal(source.ShowRam, copy.ShowRam);
            Assert.Equal(source.ShowGpu, copy.ShowGpu);
            Assert.Equal(source.ShowGpuTemp, copy.ShowGpuTemp);
            Assert.Equal(source.ShowGpuVramUsage, copy.ShowGpuVramUsage);
            Assert.Equal(source.ShowGpuVramTemp, copy.ShowGpuVramTemp);
            Assert.Equal(source.ShowDisk, copy.ShowDisk);
            Assert.Equal(source.ShowNetwork, copy.ShowNetwork);
            Assert.Equal(source.ShowFps, copy.ShowFps);
            Assert.Equal(source.CpuOnSecondRow, copy.CpuOnSecondRow);
            Assert.Equal(source.CpuTempOnSecondRow, copy.CpuTempOnSecondRow);
            Assert.Equal(source.GpuOnSecondRow, copy.GpuOnSecondRow);
            Assert.Equal(source.GpuTempOnSecondRow, copy.GpuTempOnSecondRow);
            Assert.Equal(source.RamOnSecondRow, copy.RamOnSecondRow);
            Assert.Equal(source.VramOnSecondRow, copy.VramOnSecondRow);
            Assert.Equal(source.VramTempOnSecondRow, copy.VramTempOnSecondRow);
            Assert.Equal(source.FpsOnSecondRow, copy.FpsOnSecondRow);
            Assert.Equal(source.DiskOnSecondRow, copy.DiskOnSecondRow);
            Assert.Equal(source.NetworkOnSecondRow, copy.NetworkOnSecondRow);
            Assert.Equal(source.DiskAsNumbers, copy.DiskAsNumbers);
            Assert.Equal(source.NetworkAsNumbers, copy.NetworkAsNumbers);
            Assert.Equal(source.RowSpacing, copy.RowSpacing, 6);
        }

        [Fact]
        public void DiffersInAppearance_ReactsOnlyToDrawingResources()
        {
            var a = new AppSettings();

            Assert.False(a.DiffersInAppearance(a.Clone()));

            // Opacities, interval, mouse behaviour, the second row and numbers instead of bars are
            // applied without recreating any GDI+ resources (the rows are laid out anew on every
            // paint, and the numbers use the existing fonts and brushes).
            var sameLook = a.Clone();
            sameLook.Opacity = 0.4;
            sameLook.BackgroundOpacity = 0.1;
            sameLook.UpdateIntervalMs = 5000;
            sameLook.UseFahrenheit = true;
            sameLook.ShowGpu = false;
            sameLook.LockPosition = true;
            sameLook.ClickThrough = true;
            sameLook.ReadGpuSensors = false;
            sameLook.CpuOnSecondRow = true;
            sameLook.CpuTempOnSecondRow = true;
            sameLook.GpuOnSecondRow = true;
            sameLook.GpuTempOnSecondRow = true;
            sameLook.RamOnSecondRow = true;
            sameLook.VramOnSecondRow = true;
            sameLook.VramTempOnSecondRow = true;
            sameLook.FpsOnSecondRow = true;
            sameLook.DiskOnSecondRow = true;
            sameLook.NetworkOnSecondRow = true;
            sameLook.DiskAsNumbers = true;
            sameLook.NetworkAsNumbers = true;
            sameLook.RowSpacing = 0.1;
            Assert.False(a.DiffersInAppearance(sameLook));

            var otherTheme = a.Clone();
            otherTheme.Theme = ThemeNames.Light;
            Assert.True(a.DiffersInAppearance(otherTheme));

            var otherScale = a.Clone();
            otherScale.FontScale = 1.4;
            Assert.True(a.DiffersInAppearance(otherScale));

            var otherColor = a.Clone();
            otherColor.BackgroundColor = "#FF445566";
            Assert.True(a.DiffersInAppearance(otherColor));
        }
    }
}
