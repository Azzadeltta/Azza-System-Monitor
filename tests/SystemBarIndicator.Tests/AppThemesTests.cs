using System.Linq;
using SystemBarIndicator.Configuration;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class AppThemesTests
    {
        [Fact]
        public void Names_AreThirteenDistinctThemes_AuroraFirst()
        {
            Assert.Equal(13, AppThemes.Names.Length);
            Assert.Equal(13, AppThemes.Names.Distinct().Count());
            Assert.Equal("Aurora", AppThemes.Names[0]);
        }

        [Theory]
        [InlineData("Sunset", "Sunset")]
        [InlineData("Rose Gold", "Rose Gold")]
        [InlineData(null, "Aurora")]
        [InlineData("", "Aurora")]
        [InlineData("No such theme", "Aurora")]
        public void Normalize_KeepsKnownNames_AndFallsBackToAurora(string? input, string expected)
        {
            Assert.Equal(expected, AppThemes.Normalize(input));
        }

        [Fact]
        public void AppTheme_DefaultsToAurora()
        {
            Assert.Equal("Aurora", new AppSettings().AppTheme);
        }

        [Fact]
        public void AppTheme_SurvivesCloneAndNormalize()
        {
            var settings = new AppSettings { AppTheme = "Ocean" };
            Assert.Equal("Ocean", settings.Clone().AppTheme);
            Assert.Equal("Ocean", settings.Normalized().AppTheme);
        }

        [Fact]
        public void Normalized_RepairsAnUnknownTheme()
        {
            var settings = new AppSettings { AppTheme = "Bogus" };
            Assert.Equal("Aurora", settings.Normalized().AppTheme);
        }

        [Fact]
        public void FlowColors_DefaultToTheme_WithClassicColoursAsTheStartingCustomOnes()
        {
            var settings = new AppSettings();
            Assert.Equal(FlowColorModes.Theme, settings.FlowColors);
            foreach (FlowKind kind in System.Enum.GetValues<FlowKind>())
                Assert.Equal(AppSettings.ClassicFlowColor(kind), settings.FlowColor(kind));
        }

        [Fact]
        public void FlowColors_SurviveClone_AndNormalizeRepairsBadValues()
        {
            var settings = new AppSettings { FlowColors = FlowColorModes.Custom, NetUpColor = "#FF112233" };
            AppSettings copy = settings.Clone();
            Assert.Equal(FlowColorModes.Custom, copy.FlowColors);
            Assert.Equal("#FF112233", copy.FlowColor(FlowKind.NetUp));

            var broken = new AppSettings { FlowColors = "Bogus", DiskReadColor = "not a colour" }.Normalized();
            Assert.Equal(FlowColorModes.Theme, broken.FlowColors);
            Assert.Equal(AppSettings.ClassicDiskReadColor, broken.DiskReadColor);
        }

        [Fact]
        public void FpsIdleRefreshRate_IsOnByDefault_AndSurvivesClone()
        {
            Assert.True(new AppSettings().FpsIdleRefreshRate);
            Assert.False(new AppSettings { FpsIdleRefreshRate = false }.Clone().FpsIdleRefreshRate);
        }

        [Fact]
        public void RefreshRateColor_IsItsOwnValue_WhiteByDefault()
        {
            var settings = new AppSettings();
            Assert.Equal("#FFE6E6E6", settings.CustomColor(ValueKind.RefreshRate));
            settings.SetCustomColor(ValueKind.RefreshRate, "#FF00FF00");
            Assert.Equal("#FF00FF00", settings.RefreshRateColor);
            Assert.NotEqual(settings.FpsColor, settings.RefreshRateColor);
            Assert.Equal("#FF00FF00", settings.Clone().RefreshRateColor);
        }

        [Fact]
        public void HighAlert_IsOffAndRedByDefault_SurvivesClone_AndRepairsABadColour()
        {
            var settings = new AppSettings();
            Assert.False(settings.HighAlert);
            Assert.Equal("#FFFF0000", settings.HighAlertColor);

            AppSettings copy = new AppSettings { HighAlert = true, HighAlertColor = "#FF123456" }.Clone();
            Assert.True(copy.HighAlert);
            Assert.Equal("#FF123456", copy.HighAlertColor);

            Assert.Equal("#FFFF0000", new AppSettings { HighAlertColor = "nope" }.Normalized().HighAlertColor);
        }

        [Fact]
        public void SetFlowColor_SetsOnlyThatReading()
        {
            var settings = new AppSettings();
            settings.SetFlowColor(FlowKind.DiskWrite, "#FF010203");
            Assert.Equal("#FF010203", settings.DiskWriteColor);
            Assert.Equal(AppSettings.ClassicDiskReadColor, settings.DiskReadColor);
            Assert.Equal(AppSettings.ClassicNetDownColor, settings.NetDownColor);
        }
    }
}
