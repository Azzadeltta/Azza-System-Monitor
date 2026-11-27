using System;

namespace SystemBarIndicator.Monitoring
{
    /// <summary>
    /// Load/heat level used for colour coding: green, yellow, red.
    /// </summary>
    public enum LoadLevel
    {
        Normal,
        Elevated,
        Critical
    }

    /// <summary>
    /// Thresholds between load levels. Kept out of the UI so they can be tested
    /// independently of drawing.
    ///
    /// Every classification takes the value in the unit the bar shows (percent, degrees
    /// Celsius) and rounds it the same way the bar's text does, so the colour always agrees
    /// with the number on screen: 59.6 °C reads "60°C" and is yellow, not green.
    /// </summary>
    public static class LoadLevels
    {
        /// <summary>CPU, GPU and VRAM load: yellow from here, in percent.</summary>
        public const float UsageYellowAt = 60f;
        /// <summary>CPU, GPU and VRAM load: red from here, in percent.</summary>
        public const float UsageRedAt = 80f;

        /// <summary>RAM: yellow from here, in percent.</summary>
        public const float RamYellowAt = 60f;
        /// <summary>
        /// RAM: red from here, in percent. Later than the other loads: Windows keeps memory
        /// well filled (caches) as a matter of course, so 80 % is ordinary for RAM.
        /// </summary>
        public const float RamRedAt = 90f;

        /// <summary>Temperatures: yellow from here, in degrees Celsius.</summary>
        public const float TempYellowAt = 60f;
        /// <summary>Temperatures: red from here, in degrees Celsius.</summary>
        public const float TempRedAt = 80f;

        /// <summary>Frame rate: red at or below this.</summary>
        public const float FpsRedAtOrBelow = 60f;
        /// <summary>Frame rate: green from this; in between is yellow.</summary>
        public const float FpsGreenAt = 120f;

        /// <summary>
        /// Level of a frame rate — the other way round from a load: more is better. 60 or less
        /// is red, 120 or more green, anything between yellow. Rounded like the bar prints it.
        /// </summary>
        public static LoadLevel FromFps(float fps)
        {
            if (float.IsNaN(fps))
                return LoadLevel.Critical;
            float shown = MathF.Round(fps, MidpointRounding.AwayFromZero);
            if (shown >= FpsGreenAt) return LoadLevel.Normal;
            if (shown > FpsRedAtOrBelow) return LoadLevel.Elevated;
            return LoadLevel.Critical;
        }

        /// <summary>
        /// What the parts without a power sensor are assumed to draw, in watts: motherboard,
        /// memory, drives, fans. Added to the measured processor + graphics card draw before
        /// it is compared with the power supply — an allowance, not a measurement.
        /// </summary>
        public const float RestOfSystemWatts = 75f;
        /// <summary>Power: yellow from this share of the power supply's rating.</summary>
        public const float PowerYellowAtShare = 0.50f;
        /// <summary>Power: red from this share of the power supply's rating.</summary>
        public const float PowerRedAtShare = 0.80f;

        /// <summary>
        /// The measured draw (processor + graphics card) from which the bar turns yellow, for a
        /// power supply rated <paramref name="psuWatts"/>: half the rating, less the allowance
        /// for the unmeasured parts. A supply is at its most efficient around half load.
        /// 750 W → 300 W.
        /// </summary>
        public static float PowerYellowAt(int psuWatts) =>
            MathF.Round(psuWatts * PowerYellowAtShare - RestOfSystemWatts, MidpointRounding.AwayFromZero);

        /// <summary>
        /// The measured draw from which the bar turns red: 80 % of the rating — the usual
        /// ceiling for sustained load — less the same allowance. 750 W → 525 W.
        /// </summary>
        public static float PowerRedAt(int psuWatts) =>
            MathF.Round(psuWatts * PowerRedAtShare - RestOfSystemWatts, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Level of a power draw in watts, relative to the power supply's rating. Rounded like
        /// the bar prints it, so the colour agrees with the number.
        /// </summary>
        public static LoadLevel FromPower(float watts, int psuWatts) =>
            Classify(watts, PowerYellowAt(psuWatts), PowerRedAt(psuWatts));

        /// <summary>Level of a CPU, GPU or VRAM load, in percent (0..100).</summary>
        public static LoadLevel FromUsagePercent(float percent) =>
            Classify(percent, UsageYellowAt, UsageRedAt);

        /// <summary>Level of RAM usage, in percent (0..100).</summary>
        public static LoadLevel FromRamPercent(float percent) =>
            Classify(percent, RamYellowAt, RamRedAt);

        /// <summary>
        /// Level of a temperature in degrees Celsius — always Celsius, also when the bar shows
        /// Fahrenheit: the display unit must not change the colour.
        /// </summary>
        public static LoadLevel FromTemperature(float celsius) =>
            Classify(celsius, TempYellowAt, TempRedAt);

        private static LoadLevel Classify(float value, float yellowAt, float redAt)
        {
            if (float.IsNaN(value))
                return LoadLevel.Normal;
            // Rounded to a whole number, as the bar prints it. ("F0" and this rounding can only
            // disagree on an exact .5, and with whole-number thresholds that never changes
            // which side of a threshold a value falls on.)
            float shown = MathF.Round(value, MidpointRounding.AwayFromZero);
            if (shown >= redAt) return LoadLevel.Critical;
            if (shown >= yellowAt) return LoadLevel.Elevated;
            return LoadLevel.Normal;
        }
    }
}
