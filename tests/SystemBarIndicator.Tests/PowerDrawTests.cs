using System;
using SystemBarIndicator.Monitoring;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class PowerDrawTests
    {
        private static (string Name, float? Value)[] Sensors(params (string Name, float? Value)[] sensors) => sensors;

        [Fact]
        public void OfDevice_PrefersThePackageOverItsParts()
        {
            // "CPU Cores" and "CPU Graphics" are inside the package: never added, never preferred.
            var cpu = Sensors(("CPU Cores", 61f), ("CPU Package", 74.5f), ("CPU Graphics", 2f));

            Assert.Equal(74.5f, PowerDraw.OfDevice(cpu));
        }

        [Fact]
        public void OfDevice_PackageWinsEvenWhenAPartReadsHigher()
        {
            // The order of sensors is not guaranteed and readings are not taken at one instant.
            var gpu = Sensors(("GPU Core", 210f), ("GPU Package", 205f));

            Assert.Equal(205f, PowerDraw.OfDevice(gpu));
        }

        [Fact]
        public void OfDevice_MatchesPackageInAnyCase()
        {
            Assert.Equal(88f, PowerDraw.OfDevice(Sensors(("Cores", 70f), ("package", 88f))));
        }

        [Fact]
        public void OfDevice_WithoutAPackage_TakesTheLargestReading()
        {
            var gpu = Sensors(("GPU SoC", 12f), ("GPU Power", 143f), ("GPU Core", 120f));

            Assert.Equal(143f, PowerDraw.OfDevice(gpu));
        }

        [Fact]
        public void OfDevice_SkipsUnusableReadings()
        {
            var cpu = Sensors(("CPU Package", null), ("CPU Cores", float.NaN), ("CPU Memory", -3f), ("CPU Graphics", 4f));

            Assert.Equal(4f, PowerDraw.OfDevice(cpu));
        }

        [Fact]
        public void OfDevice_WithNothingUsable_IsNull()
        {
            Assert.Null(PowerDraw.OfDevice(Sensors()));
            Assert.Null(PowerDraw.OfDevice(Sensors(("CPU Package", null), ("CPU Cores", float.PositiveInfinity))));
            Assert.Null(PowerDraw.OfDevice(null!));
        }

        [Fact]
        public void OfDevice_AnIdleDeviceReadsZero_NotNull()
        {
            Assert.Equal(0f, PowerDraw.OfDevice(Sensors(("GPU Package", 0f))));
        }

        [Fact]
        public void Total_AddsTheDevices()
        {
            Assert.Equal(312f, PowerDraw.Total(new float?[] { 92f, 220f }));
        }

        [Fact]
        public void Total_IgnoresDevicesWithoutAReading()
        {
            // The graphics card's sensors are off, or the CPU's need the driver: what is left counts.
            Assert.Equal(92f, PowerDraw.Total(new float?[] { 92f, null }));
            Assert.Equal(220f, PowerDraw.Total(new float?[] { null, 220f, float.NaN }));
        }

        [Fact]
        public void Total_WithNoReadingAtAll_IsNull()
        {
            Assert.Null(PowerDraw.Total(Array.Empty<float?>()));
            Assert.Null(PowerDraw.Total(new float?[] { null, null }));
            Assert.Null(PowerDraw.Total(null!));
        }
    }
}
