using SystemBarIndicator.Monitoring;
using SystemBarIndicator.Util;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class LoadLevelTests
    {
        [Theory]
        [InlineData(0f, LoadLevel.Normal)]
        [InlineData(59f, LoadLevel.Normal)]
        [InlineData(59.4f, LoadLevel.Normal)]     // shown as "59%"
        [InlineData(59.5f, LoadLevel.Elevated)]   // shown as "60%"
        [InlineData(60f, LoadLevel.Elevated)]
        [InlineData(79f, LoadLevel.Elevated)]
        [InlineData(80f, LoadLevel.Critical)]
        [InlineData(100f, LoadLevel.Critical)]
        [InlineData(float.NaN, LoadLevel.Normal)]
        public void FromUsagePercent_MapsThresholds(float percent, LoadLevel expected)
        {
            Assert.Equal(expected, LoadLevels.FromUsagePercent(percent));
        }

        [Theory]
        [InlineData(0f, LoadLevel.Normal)]
        [InlineData(59f, LoadLevel.Normal)]
        [InlineData(60f, LoadLevel.Elevated)]
        [InlineData(80f, LoadLevel.Elevated)]     // ordinary for RAM, unlike CPU/GPU
        [InlineData(89f, LoadLevel.Elevated)]
        [InlineData(89.5f, LoadLevel.Critical)]   // shown as "90%"
        [InlineData(90f, LoadLevel.Critical)]
        [InlineData(100f, LoadLevel.Critical)]
        public void FromRamPercent_MapsThresholds(float percent, LoadLevel expected)
        {
            Assert.Equal(expected, LoadLevels.FromRamPercent(percent));
        }

        [Theory]
        [InlineData(0f, LoadLevel.Normal)]
        [InlineData(59f, LoadLevel.Normal)]
        [InlineData(59.6f, LoadLevel.Elevated)]   // shown as "60°C"
        [InlineData(60f, LoadLevel.Elevated)]
        [InlineData(79f, LoadLevel.Elevated)]
        [InlineData(80f, LoadLevel.Critical)]
        [InlineData(105f, LoadLevel.Critical)]
        [InlineData(float.NaN, LoadLevel.Normal)]
        public void FromTemperature_MapsThresholds(float celsius, LoadLevel expected)
        {
            Assert.Equal(expected, LoadLevels.FromTemperature(celsius));
        }

        [Theory]
        [InlineData(0f, LoadLevel.Critical)]
        [InlineData(30f, LoadLevel.Critical)]
        [InlineData(60f, LoadLevel.Critical)]      // "60 or less" is red
        [InlineData(60.4f, LoadLevel.Critical)]    // shown as "60"
        [InlineData(60.5f, LoadLevel.Elevated)]    // shown as "61"
        [InlineData(90f, LoadLevel.Elevated)]
        [InlineData(119f, LoadLevel.Elevated)]
        [InlineData(119.5f, LoadLevel.Normal)]     // shown as "120"
        [InlineData(120f, LoadLevel.Normal)]
        [InlineData(240f, LoadLevel.Normal)]
        public void FromFps_MoreIsBetter(float fps, LoadLevel expected)
        {
            Assert.Equal(expected, LoadLevels.FromFps(fps));
        }

        [Theory]
        [InlineData(0f, LoadLevel.Normal)]
        [InlineData(299f, LoadLevel.Normal)]
        [InlineData(299.4f, LoadLevel.Normal)]     // shown as "299W"
        [InlineData(299.5f, LoadLevel.Elevated)]   // shown as "300W"
        [InlineData(300f, LoadLevel.Elevated)]     // 300 + 75 = half of 750
        [InlineData(524f, LoadLevel.Elevated)]
        [InlineData(525f, LoadLevel.Critical)]     // 525 + 75 = 80 % of 750
        [InlineData(900f, LoadLevel.Critical)]
        [InlineData(float.NaN, LoadLevel.Normal)]
        public void FromPower_750WattSupply(float watts, LoadLevel expected)
        {
            Assert.Equal(expected, LoadLevels.FromPower(watts, 750));
        }

        [Theory]
        [InlineData(750, 300f, 525f)]
        [InlineData(1000, 425f, 725f)]
        [InlineData(550, 200f, 365f)]
        public void PowerThresholds_FollowTheSupplyRating(int psuWatts, float yellowAt, float redAt)
        {
            Assert.Equal(yellowAt, LoadLevels.PowerYellowAt(psuWatts));
            Assert.Equal(redAt, LoadLevels.PowerRedAt(psuWatts));
        }

        [Fact]
        public void FromPower_ABiggerSupplyTurnsRedLater()
        {
            Assert.Equal(LoadLevel.Critical, LoadLevels.FromPower(600f, 750));
            Assert.Equal(LoadLevel.Elevated, LoadLevels.FromPower(600f, 1000));
        }

        [Theory]
        [InlineData(59.4f)]
        [InlineData(59.5f)]
        [InlineData(79.5f)]
        [InlineData(80.4f)]
        public void Colour_AgreesWithTheShownTemperature(float celsius)
        {
            // Whatever number the bar prints, the colour is decided by that same number.
            int shown = int.Parse(Formatting.FormatTemperature(celsius).TrimEnd('C', '°'));
            Assert.Equal(LoadLevels.FromTemperature(shown), LoadLevels.FromTemperature(celsius));
        }
    }
}
