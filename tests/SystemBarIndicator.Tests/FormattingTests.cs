using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using SystemBarIndicator.Util;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class FormattingTests
    {
        [Theory]
        [InlineData(0f, "0B/s")]
        [InlineData(0.5f, "512B/s")]    // 0.5 * 1024
        [InlineData(1f, "1KB/s")]
        [InlineData(512f, "512KB/s")]
        [InlineData(1023f, "1023KB/s")]
        [InlineData(1024f, "1.0MB/s")]
        [InlineData(1536f, "1.5MB/s")]  // 1.5 * 1024
        [InlineData(2048f, "2.0MB/s")]
        public void FormatSpeed_SelectsUnitAndPrecision(float kbps, string expected)
        {
            Assert.Equal(expected, Formatting.FormatSpeed(kbps));
        }

        [Fact]
        public void FormatSpeed_UsesInvariantDecimalPoint()
        {
            // Independent of the current culture — always a dot, never a comma.
            Assert.Equal("1.5MB/s", Formatting.FormatSpeed(1536f));
        }

        [Theory]
        [InlineData(0f, "0%")]
        [InlineData(7.4f, "7%")]
        [InlineData(99.9f, "100%")]
        [InlineData(100f, "100%")]
        [InlineData(150f, "100%")]          // clamped above: never wider than the "100%" slot
        [InlineData(-5f, "0%")]             // clamped below
        [InlineData(float.NaN, "0%")]
        [InlineData(float.PositiveInfinity, "100%")]
        public void FormatPercent_ClampsAndFormats(float value, string expected)
        {
            Assert.Equal(expected, Formatting.FormatPercent(value));
        }

        [Theory]
        [InlineData(0f, "0")]
        [InlineData(59.4f, "59")]
        [InlineData(59.6f, "60")]
        [InlineData(143.7f, "144")]
        [InlineData(144f, "144")]
        [InlineData(999f, "999")]
        [InlineData(999.5f, "999")]         // clamped BEFORE rounding: would otherwise read "1000"
        [InlineData(1500f, "999")]          // clamped above: never wider than the "999" slot
        [InlineData(-5f, "0")]              // clamped below
        [InlineData(float.NaN, "0")]
        [InlineData(float.PositiveInfinity, "999")]
        [InlineData(float.NegativeInfinity, "0")]
        public void FormatFps_ClampsAndFormats(float value, string expected)
        {
            Assert.Equal(expected, Formatting.FormatFps(value));
        }

        [Fact]
        public void FormatFps_NegativeZeroReadsZero()
        {
            // A plain clamp passes -0 through unchanged, and "F0" formats it as "-0".
            Assert.Equal("0", Formatting.FormatFps(float.NegativeZero));
        }

        [Theory]
        [InlineData(0f, "0W")]
        [InlineData(8.4f, "8W")]
        [InlineData(311.6f, "312W")]
        [InlineData(999f, "999W")]
        [InlineData(999.5f, "999W")]        // clamped BEFORE rounding: would otherwise read "1000W"
        [InlineData(1500f, "999W")]
        [InlineData(-5f, "0W")]
        [InlineData(float.NaN, "0W")]
        [InlineData(float.PositiveInfinity, "999W")]
        [InlineData(float.NegativeInfinity, "0W")]
        public void FormatWatts_ClampsAndFormats(float value, string expected)
        {
            Assert.Equal(expected, Formatting.FormatWatts(value));
        }

        [Theory]
        [InlineData(0L, "0.0GB")]
        [InlineData(-5L, "0.0GB")]
        [InlineData(1073741824L, "1.0GB")]            // exactly 1 GB of 1024^3 bytes
        [InlineData(16428456346L, "15.3GB")]
        [InlineData(34359738368L, "32.0GB")]
        [InlineData(107266808218L, "99.9GB")]
        [InlineData(137438953472L, "128.0GB")]        // wider than the slot: drawn anyway
        [InlineData(long.MaxValue, "999.9GB")]        // clamped before rounding
        public void FormatGigabytes_OneDecimal(long bytes, string expected)
        {
            Assert.Equal(expected, Formatting.FormatGigabytes(bytes));
        }

        [Fact]
        public void DecimalComma_SwapsOnlyTheSeparator()
        {
            Assert.Equal("15,3GB", Formatting.FormatGigabytes(16428456346L, decimalComma: true));
            Assert.Equal("15.3GB", Formatting.FormatGigabytes(16428456346L, decimalComma: false));
            // Rates: only the forms that have a decimal change; the units keep their slash.
            Assert.Equal("1,5MB/s", Formatting.FormatDiskRate(1.5f, decimalComma: true));
            Assert.Equal("1.5MB/s", Formatting.FormatDiskRate(1.5f));
            Assert.Equal("0,5MB/s", Formatting.FormatDiskRate(0.5f, decimalComma: true));
            Assert.Equal(Formatting.FormatNetworkRate(200f).Replace('.', ','),
                Formatting.FormatNetworkRate(200f, decimalComma: true));
            Assert.Contains(",", Formatting.FormatNetworkRate(200f, decimalComma: true)); // 1.6Mb/s
        }

        [Theory]
        [InlineData("AMD Ryzen 5 7600", "AMD Ryzen 5 7600")]
        [InlineData("AMD Ryzen 5 7600 6-Core Processor              ", "AMD Ryzen 5 7600")]
        [InlineData("AMD Ryzen 9 7950X 16-Core Processor", "AMD Ryzen 9 7950X")]
        [InlineData("Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz", "Intel Core i7-9700K")]
        [InlineData("13th Gen Intel(R) Core(TM) i5-13600K", "13th Gen Intel Core i5-13600K")]
        [InlineData("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
        [InlineData("AMD Radeon RX 7600", "AMD Radeon RX 7600")]
        [InlineData("NVIDIA GeForce RTX 4070 SUPER", "NVIDIA GeForce RTX 4070 SUPER")]
        [InlineData("Intel® Arc™ A770 Graphics", "Intel Arc A770 Graphics")]
        public void CleanHardwareName_DropsMarksCoreCountAndClock(string raw, string expected)
        {
            Assert.Equal(expected, Formatting.CleanHardwareName(raw));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("(R) (TM) CPU Processor")]   // nothing but noise
        public void CleanHardwareName_WithNothingToShow_IsNull(string? raw)
        {
            Assert.Null(Formatting.CleanHardwareName(raw));
        }

        [Theory]
        [InlineData(33_393_000_000L, "32 GB")]   // 31.1 GB usable of 32 installed
        [InlineData(34_359_738_368L, "32 GB")]   // exactly 32
        [InlineData(17_010_000_000L, "16 GB")]   // 15.8
        [InlineData(8_300_000_000L, "8 GB")]     // 7.7
        [InlineData(68_500_000_000L, "64 GB")]   // 63.8
        [InlineData(25_600_000_000L, "24 GB")]   // 23.8
        [InlineData(1_050_000_000L, "1 GB")]
        public void InstalledMemoryLabel_RoundsUpToWhatIsSold(long usableBytes, string expected)
        {
            Assert.Equal(expected, Formatting.InstalledMemoryLabel(usableBytes));
        }

        [Fact]
        public void InstalledMemoryLabel_WithNoMemoryReported_IsNull()
        {
            Assert.Null(Formatting.InstalledMemoryLabel(0));
            Assert.Null(Formatting.InstalledMemoryLabel(-1));
        }

        [Fact]
        public void GigabytesSlotTemplate_FitsOrdinaryAmounts()
        {
            foreach (long gb in new long[] { 0, 4, 8, 16, 32, 64, 96 })
                Assert.True(Formatting.FormatGigabytes(gb * 1073741824L).Length <= Formatting.GigabytesSlotTemplate.Length);
        }

        [Fact]
        public void PowerSlotTemplate_FitsAnyFormattedValue()
        {
            foreach (float watts in new[] { 0f, 9f, 75f, 312f, 999f, 999.5f, 5000f, float.NaN, float.PositiveInfinity, float.NegativeZero })
                Assert.True(Formatting.FormatWatts(watts).Length <= Formatting.PowerSlotTemplate.Length);
            Assert.Equal("0W", Formatting.FormatWatts(float.NegativeZero));
        }

        [Fact]
        public void FpsSlotTemplate_FitsAnyFormattedValue()
        {
            foreach (float fps in new[] { 0f, 9f, 60f, 144f, 999f, 999.5f, 5000f, float.NaN, float.PositiveInfinity, float.NegativeZero })
                Assert.True(Formatting.FormatFps(fps).Length <= Formatting.FpsSlotTemplate.Length);
        }

        [Theory]
        [InlineData(0f, "0°C")]
        [InlineData(45.6f, "46°C")]
        [InlineData(105f, "105°C")]
        [InlineData(1500f, "999°C")]       // clamped above: never wider than the "999°C" slot
        [InlineData(-10f, "0°C")]          // clamped below
        [InlineData(float.NaN, "0°C")]
        public void FormatTemperature_ClampsAndFormats(float value, string expected)
        {
            Assert.Equal(expected, Formatting.FormatTemperature(value));
        }

        [Theory]
        [InlineData(0f, "32°F")]
        [InlineData(100f, "212°F")]
        [InlineData(45.6f, "114°F")]       // 45.6C = 114.08F
        [InlineData(600f, "999°F")]        // clamped above AFTER the conversion
        [InlineData(-10f, "32°F")]         // clamped below to 0C, then converted
        [InlineData(float.NaN, "32°F")]
        public void FormatTemperature_Fahrenheit_ConvertsAndClamps(float celsius, string expected)
        {
            Assert.Equal(expected, Formatting.FormatTemperature(celsius, fahrenheit: true));
        }

        [Fact]
        public void FormatTemperature_CelsiusOverloadMatchesExplicitCelsius()
        {
            Assert.Equal(Formatting.FormatTemperature(63f), Formatting.FormatTemperature(63f, fahrenheit: false));
        }

        [Fact]
        public void TemperatureSlotTemplate_FitsEveryRealisticValue()
        {
            // Celsius: two digits — a working PC stays below 100 °C. (A wider reading widens its
            // slot when drawn; the bar does not cut it off.)
            string celsius = Formatting.TemperatureSlotTemplate(fahrenheit: false);
            Assert.Equal("99°C", celsius);
            foreach (float c in new[] { 0f, 9f, 42f, 99f, 99.4f, float.NaN })
                Assert.True(Formatting.FormatTemperature(c).Length <= celsius.Length);

            // Fahrenheit: three digits are ordinary (60 °C = 140 °F), so the slot keeps them.
            string fahrenheit = Formatting.TemperatureSlotTemplate(fahrenheit: true);
            Assert.Equal("999°F", fahrenheit);
            foreach (float c in new[] { 0f, 9f, 42f, 99f, 150f, 999f, float.NaN })
                Assert.True(Formatting.FormatTemperature(c, fahrenheit: true).Length <= fahrenheit.Length);
        }

        [Theory]
        // Megabits at the least. The sensor reports KB/s: x 1024 x 8 bits, / 1000 / 1000, so
        // 1 KB/s is 0.008192 Mb/s.
        [InlineData(0f, "0.0Mb/s")]
        [InlineData(0.05f, "0.0Mb/s")]              // 0.0004 Mb
        [InlineData(6.2f, "0.1Mb/s")]               // 0.0508 Mb: the first to show
        [InlineData(1f, "0.0Mb/s")]                 // 0.008 Mb
        [InlineData(100f, "0.8Mb/s")]               // 0.8192 Mb
        [InlineData(122f, "1.0Mb/s")]               // 0.999424 Mb
        // Megabits: one decimal below 10, whole numbers from there on.
        [InlineData(122.05f, "1.0Mb/s")]
        [InlineData(1024f, "8.4Mb/s")]              // 1 MB/s = 8.388608 Mb
        [InlineData(1218f, "10Mb/s")]               // 9.977856 Mb: "10", never "10.0"
        [InlineData(12_207.03125f, "100Mb/s")]      // exactly 100 Mb
        [InlineData(121_948f, "999Mb/s")]           // 998.998 Mb: as wide as the slot template
        // Gigabits, the same way, held at 999.
        [InlineData(122_050f, "1.0Gb/s")]           // 999.83 Mb, which would round to "1000Mb/s"
        [InlineData(122_070.3125f, "1.0Gb/s")]      // exactly 1 Gb
        [InlineData(305_175.78125f, "2.5Gb/s")]     // exactly 2.5 Gb
        [InlineData(1_218_000f, "10Gb/s")]          // 9.977856 Gb
        [InlineData(1_220_703.125f, "10Gb/s")]      // exactly 10 Gb
        [InlineData(122_021_488f, "999Gb/s")]       // 999.6 Gb: held, not "1000Gb/s"
        [InlineData(float.MaxValue, "999Gb/s")]
        [InlineData(float.PositiveInfinity, "999Gb/s")]
        // No traffic, or a reading that makes no sense.
        [InlineData(-5f, "0.0Mb/s")]
        [InlineData(float.NegativeInfinity, "0.0Mb/s")]
        [InlineData(float.NaN, "0.0Mb/s")]
        public void FormatNetworkRate_SelectsUnitAndPrecision(float kilobytesPerSecond, string expected)
        {
            Assert.Equal(expected, Formatting.FormatNetworkRate(kilobytesPerSecond));
        }

        [Fact]
        public void FormatNetworkRate_SwitchesUnitBeforeAFourthDigit()
        {
            // Each switch in the code, turned back into the sensor's KB/s (x 8192 bits, then
            // / 1000 per step), checked with the floats on either side of it.

            // There is no kilobit form: just under a megabit already reads "1.0Mb/s".
            float nearlyOne = 999_500f / 8192f;
            Assert.Equal("1.0Mb/s", Formatting.FormatNetworkRate(MathF.BitDecrement(nearlyOne)));
            Assert.Equal("1.0Mb/s", Formatting.FormatNetworkRate(nearlyOne));

            // One decimal -> whole megabits at 9.95 Mb = 1214.599609375 KB/s, exactly a float.
            float wholeM = 9_950_000f / 8192f;
            Assert.Equal("9.9Mb/s", Formatting.FormatNetworkRate(MathF.BitDecrement(wholeM)));
            Assert.Equal("10Mb/s", Formatting.FormatNetworkRate(wholeM));

            // M -> G at 999.5 Mb = 122009.27734375 KB/s, which falls between two floats:
            // 999.499968 Mb below, 999.500032 Mb above.
            float belowG = 122_009.2734375f;
            Assert.Equal("999Mb/s", Formatting.FormatNetworkRate(belowG));
            Assert.Equal("1.0Gb/s", Formatting.FormatNetworkRate(MathF.BitIncrement(belowG)));

            // One decimal -> whole gigabits at 9.95 Gb = 1214599.609375 KB/s, again between two
            // floats: 9.949999 Gb below, 9.950000 Gb above.
            float belowWholeG = 1_214_599.5f;
            Assert.Equal("9.9Gb/s", Formatting.FormatNetworkRate(belowWholeG));
            Assert.Equal("10Gb/s", Formatting.FormatNetworkRate(MathF.BitIncrement(belowWholeG)));
        }

        [Theory]
        // Megabytes at the least. The sensor reports MB/s, and every step is 1024 (like Task Manager).
        [InlineData(0f, "0.0MB/s")]
        [InlineData(0.0001f, "0.0MB/s")]
        [InlineData(0.05f, "0.1MB/s")]              // the first to show (0.05 rounds up)
        [InlineData(0.5f, "0.5MB/s")]
        [InlineData(0.94f, "0.9MB/s")]
        // Megabytes: one decimal below 10, whole numbers from there on.
        [InlineData(0.9763f, "1.0MB/s")]
        [InlineData(1f, "1.0MB/s")]
        [InlineData(1.5f, "1.5MB/s")]
        [InlineData(9.9f, "9.9MB/s")]
        [InlineData(9.97f, "10MB/s")]               // "10", never "10.0"
        [InlineData(512f, "512MB/s")]
        [InlineData(999f, "999MB/s")]               // as wide as the slot template
        // Gigabytes, the same way, held at 999.
        [InlineData(999.7f, "1.0GB/s")]             // would round to "1000MB/s"
        [InlineData(1000f, "1.0GB/s")]              // 0.977 GB
        [InlineData(1536f, "1.5GB/s")]
        [InlineData(7000f, "6.8GB/s")]              // 6.836 GB
        [InlineData(10_200f, "10GB/s")]             // 9.961 GB
        [InlineData(10_240f, "10GB/s")]
        [InlineData(1_023_900f, "999GB/s")]         // 999.9 GB: held, not "1000GB/s"
        [InlineData(float.MaxValue, "999GB/s")]
        [InlineData(float.PositiveInfinity, "999GB/s")]
        // No activity, or a reading that makes no sense.
        [InlineData(-5f, "0.0MB/s")]
        [InlineData(float.NegativeInfinity, "0.0MB/s")]
        [InlineData(float.NaN, "0.0MB/s")]
        public void FormatDiskRate_SelectsUnitAndPrecision(float megabytesPerSecond, string expected)
        {
            Assert.Equal(expected, Formatting.FormatDiskRate(megabytesPerSecond));
        }

        [Fact]
        public void FormatDiskRate_SwitchesUnitBeforeAFourthDigit()
        {
            // K is MB/s x 1024, M the MB/s themselves, G MB/s / 1024 — exact in floating point,
            // so each switch in the code lands on a float or between two neighbouring ones.

            // There is no kilobyte form: just under a megabyte already reads "1.0MB/s".
            float nearlyOne = 999.5f / 1024f;
            Assert.Equal("1.0MB/s", Formatting.FormatDiskRate(MathF.BitDecrement(nearlyOne)));
            Assert.Equal("1.0MB/s", Formatting.FormatDiskRate(nearlyOne));

            // One decimal -> whole megabytes at 9.95 MB, which no float hits: 9.95f is
            // 9.9499998, the last value to keep its decimal, and the next float up the first
            // to drop it.
            Assert.Equal("9.9MB/s", Formatting.FormatDiskRate(9.95f));
            Assert.Equal("10MB/s", Formatting.FormatDiskRate(MathF.BitIncrement(9.95f)));

            // M -> G at 999.5 MB, exactly a float.
            Assert.Equal("999MB/s", Formatting.FormatDiskRate(MathF.BitDecrement(999.5f)));
            Assert.Equal("1.0GB/s", Formatting.FormatDiskRate(999.5f));

            // One decimal -> whole gigabytes at 9.95 GB: the same two floats, x 1024.
            Assert.Equal("9.9GB/s", Formatting.FormatDiskRate(9.95f * 1024f));
            Assert.Equal("10GB/s", Formatting.FormatDiskRate(MathF.BitIncrement(9.95f) * 1024f));

            // Whole gigabytes are held at 999: 999.5 GB would otherwise round to "1000GB/s".
            Assert.Equal("999GB/s", Formatting.FormatDiskRate(999.5f * 1024f));
        }

        [Fact]
        public void FormatRates_NegativeZeroReadsZero()
        {
            // A plain clamp passes -0 through unchanged, and "F0" formats it as "-0".
            Assert.Equal("0.0Mb/s", Formatting.FormatNetworkRate(float.NegativeZero));
            Assert.Equal("0.0MB/s", Formatting.FormatDiskRate(float.NegativeZero));
        }

        [Fact]
        public void FormatRates_UseInvariantDecimalPoint()
        {
            // A German Windows writes "8,4" — the bar always shows a dot.
            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal("8.4Mb/s", Formatting.FormatNetworkRate(1024f));
                Assert.Equal("1.5GB/s", Formatting.FormatDiskRate(1536f));
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }

        [Fact]
        public void RateSlotTemplates_FitEveryRateFromZeroToBeyondTheCap()
        {
            // From nothing to far past the 999 G cap in steps of 0.02 % — finer than the narrowest
            // stretch where a unit switched too late would print a fourth digit (999.5 to 1000 is
            // 0.05 % wide). Every string must fit its slot, read as d.d or whole M or
            // G, show three digits at most, and never drop while the rate rises.
            Assert.Equal("999Mb/s", Formatting.NetworkRateSlotTemplate);
            Assert.Equal("999MB/s", Formatting.DiskRateSlotTemplate);
            var network = new Regex(@"^(?:\d\.\d|[1-9]\d{1,2})[MG]b/s$");
            var disk = new Regex(@"^(?:\d\.\d|[1-9]\d{1,2})[MG]B/s$");
            double lastNetwork = 0, lastDisk = 0;

            foreach (float rate in RatesFromZero(upTo: 1e9))
            {
                lastNetwork = CheckRate(Formatting.FormatNetworkRate(rate), Formatting.NetworkRateSlotTemplate,
                    network, step: 1000, lastNetwork);
                lastDisk = CheckRate(Formatting.FormatDiskRate(rate), Formatting.DiskRateSlotTemplate,
                    disk, step: 1024, lastDisk);
            }

            // The sweep went past both caps.
            Assert.Equal(999e9, lastNetwork);
            Assert.Equal(999.0 * 1024 * 1024 * 1024, lastDisk);
        }

        // 0, then from 1e-4 upwards in steps of 0.02 %.
        private static IEnumerable<float> RatesFromZero(double upTo)
        {
            yield return 0f;
            for (double v = 1e-4; v <= upTo; v *= 1.0002)
                yield return (float)v;
        }

        // Checks one formatted rate and returns the rate it shows, in bits or bytes per second —
        // which may not be less than what the previous, lower rate showed.
        private static double CheckRate(string text, string template, Regex pattern, double step, double previous)
        {
            Assert.True(text.Length <= template.Length, text);
            Assert.Matches(pattern, text);
            Assert.True(text.Count(char.IsDigit) <= 3, text);

            // "999Mb/s": the unit letter is always fourth from the end, the number before it.
            char unit = text[^4];
            double number = double.Parse(text.AsSpan(0, text.Length - 4), NumberStyles.Float, CultureInfo.InvariantCulture);
            double shown = number * (unit == 'K' ? step : unit == 'M' ? step * step : step * step * step);
            if (shown < previous)
                Assert.Fail($"\"{text}\" shows less than a lower rate did");
            return shown;
        }
    
        [Theory]
        [InlineData(2890f, "2.8GB")]
        [InlineData(8176f, "8.0GB")]
        [InlineData(512f, "0.5GB")]
        [InlineData(0f, "0.0GB")]
        [InlineData(-5f, "0.0GB")]
        [InlineData(float.NaN, "0.0GB")]
        public void FormatGigabytesFromMegabytes_ConvertsVideoMemory(float megabytes, string expected)
        {
            Assert.Equal(expected, Formatting.FormatGigabytesFromMegabytes(megabytes));
        }

        [Fact]
        public void FormatGigabytesFromMegabytes_HonoursDecimalComma()
        {
            Assert.Equal("2,8GB", Formatting.FormatGigabytesFromMegabytes(2890f, decimalComma: true));
        }

        [Fact]
        public void VramAsGigabytes_IsOffByDefault_AndSurvivesClone()
        {
            Assert.False(new SystemBarIndicator.Configuration.AppSettings().VramAsGigabytes);
            var s = new SystemBarIndicator.Configuration.AppSettings { VramAsGigabytes = true };
            Assert.True(s.Clone().VramAsGigabytes);
        }
    }
}
