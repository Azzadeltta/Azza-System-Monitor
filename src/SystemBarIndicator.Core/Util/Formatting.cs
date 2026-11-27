using System;
using System.Globalization;

namespace SystemBarIndicator.Util
{
    /// <summary>
    /// Platform-independent formatting of values for display.
    /// </summary>
    public static class Formatting
    {
        /// <summary>
        /// A hardware model name tidied for display: trademark marks, "Processor" / "CPU",
        /// the core count and the clock speed dropped, spaces collapsed —
        /// "AMD Ryzen 5 7600 6-Core Processor" → "AMD Ryzen 5 7600",
        /// "Intel(R) Core(TM) i7-9700K CPU @ 3.60GHz" → "Intel Core i7-9700K",
        /// "AMD Radeon(TM) Graphics" → "AMD Radeon Graphics". Null or blank → null.
        /// </summary>
        public static string? CleanHardwareName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            string text = name;
            int at = text.IndexOf('@');          // "@ 3.60GHz" and whatever follows
            if (at >= 0)
                text = text.Substring(0, at);
            foreach (string mark in new[] { "(R)", "(r)", "(TM)", "(tm)", "®", "™" })
                text = text.Replace(mark, " ", StringComparison.Ordinal);

            var words = new System.Collections.Generic.List<string>();
            foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                bool noise = word.Equals("Processor", StringComparison.OrdinalIgnoreCase) ||
                             word.Equals("CPU", StringComparison.OrdinalIgnoreCase) ||
                             IsCoreCount(word);
                if (!noise)
                    words.Add(word);
            }
            return words.Count == 0 ? null : string.Join(' ', words);
        }

        // "6-Core", "16-Core": digits, then "-Core".
        private static bool IsCoreCount(string word)
        {
            const string suffix = "-Core";
            if (!word.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || word.Length == suffix.Length)
                return false;
            for (int i = 0; i < word.Length - suffix.Length; i++)
            {
                if (!char.IsDigit(word[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// The installed memory as it is sold, from the bytes Windows can use: a little of
        /// every module is reserved for hardware, so 32 GB reads as 31.1 — rounded up to the
        /// next even number of gigabytes, "32 GB". Below 2 GB the plain rounded figure; none
        /// → null.
        /// </summary>
        public static string? InstalledMemoryLabel(long usableBytes)
        {
            if (usableBytes <= 0)
                return null;
            double gb = usableBytes / (1024.0 * 1024.0 * 1024.0);
            long shown = gb < 2.0 ? (long)Math.Max(1, Math.Round(gb)) : (long)Math.Ceiling(gb / 2.0) * 2;
            return shown.ToString(CultureInfo.InvariantCulture) + " GB";
        }

        /// <summary>
        /// Load percentage for the bar: NaN and negatives → "0%", above 100 → "100%".
        /// Clamping guarantees the string is never wider than the "100%" slot template.
        /// </summary>
        public static string FormatPercent(float percent)
        {
            float p = float.IsNaN(percent) ? 0f : Math.Clamp(percent, 0f, 100f);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}%", p);
        }

        /// <summary>
        /// Frame rate for the bar, without decimals: NaN and negatives → "0", above 999 → "999".
        /// The value is clamped BEFORE it is rounded, so the string is never wider than the
        /// <see cref="FpsSlotTemplate"/> slot — 999.5 would otherwise round up to "1000".
        /// </summary>
        public static string FormatFps(float fps)
        {
            // "fps > 0" is false for NaN too, and it turns -0 into 0: a plain clamp would let -0
            // through, and that formats as "-0".
            float f = fps > 0f ? Math.Min(fps, 999f) : 0f;
            return f.ToString("F0", CultureInfo.InvariantCulture);
        }

        /// <summary>The widest possible frame-rate string — the fixed-width slot template.</summary>
        public const string FpsSlotTemplate = "999";

        /// <summary>
        /// Memory in use for the bar, in gigabytes (of 1024³ bytes, as Task Manager counts
        /// them) with one decimal: "15.3GB", or "15,3GB" with <paramref name="decimalComma"/>
        /// (AppSettings.DecimalComma — the app's own setting, never the system's regional
        /// one). Negatives → "0.0GB"; clamped BEFORE rounding to 999.9 so it never grows a
        /// fifth digit.
        /// </summary>
        public static string FormatGigabytes(long bytes, bool decimalComma = false)
        {
            double gb = bytes > 0 ? Math.Min(bytes / (1024.0 * 1024.0 * 1024.0), 999.9) : 0.0;
            return WithSeparator(gb.ToString("F1", CultureInfo.InvariantCulture) + "GB", decimalComma);
        }

        /// <summary>
        /// <see cref="FormatGigabytes"/> for an amount given in megabytes (of 1024² bytes), which
        /// is how the graphics card reports its video memory: 2890 → "2.8GB". NaN and
        /// negatives → "0.0GB".
        /// </summary>
        public static string FormatGigabytesFromMegabytes(float megabytes, bool decimalComma = false)
        {
            if (float.IsNaN(megabytes) || megabytes <= 0f)
                return FormatGigabytes(0, decimalComma);
            double bytes = Math.Min(megabytes * 1024.0 * 1024.0, long.MaxValue / 2.0);
            return FormatGigabytes((long)bytes, decimalComma);
        }

        // The numbers are always formatted with the invariant dot first; the bar's units and
        // labels contain no dot of their own, so swapping it afterwards is safe.
        private static string WithSeparator(string text, bool decimalComma) =>
            decimalComma ? text.Replace('.', ',') : text;

        /// <summary>
        /// The fixed-width slot for <see cref="FormatGigabytes"/>: the widest REALISTIC value,
        /// like the temperature slot — two digits before the separator covers up to 99.9 GB in
        /// use. A machine using more widens the slot when drawn rather than being cut off (as
        /// would a comma, should a font ever draw it wider than the dot).
        /// </summary>
        public const string GigabytesSlotTemplate = "99.9GB";

        /// <summary>
        /// Power draw for the bar, in whole watts: NaN and negatives → "0W", above 999 → "999W".
        /// Clamped BEFORE rounding, like <see cref="FormatFps"/>, so the string never outgrows
        /// the <see cref="PowerSlotTemplate"/> slot.
        /// </summary>
        public static string FormatWatts(float watts)
        {
            float w = watts > 0f ? Math.Min(watts, 999f) : 0f; // false for NaN, and turns -0 into 0
            return w.ToString("F0", CultureInfo.InvariantCulture) + "W";
        }

        /// <summary>The widest possible power string — the fixed-width slot template.</summary>
        public const string PowerSlotTemplate = "999W";

        /// <summary>
        /// Temperature for the bar: NaN and negatives → "0°C", above 999 → "999°C".
        /// </summary>
        public static string FormatTemperature(float celsius) => FormatTemperature(celsius, fahrenheit: false);

        /// <summary>
        /// Temperature for the bar in the chosen unit. The value is clamped to 0..999 AFTER
        /// conversion, so it never has more than three digits.
        /// </summary>
        public static string FormatTemperature(float celsius, bool fahrenheit)
        {
            float t = float.IsNaN(celsius) ? 0f : Math.Clamp(celsius, 0f, 999f);
            if (fahrenheit)
                t = Math.Clamp(t * 9f / 5f + 32f, 0f, 999f);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}{1}{2}", t, Degree, fahrenheit ? 'F' : 'C');
        }

        /// <summary>
        /// The fixed-width slot a temperature is drawn in: the widest REALISTIC value, not the
        /// widest possible one. Celsius stays below 100 on a working PC, so two digits; ordinary
        /// Fahrenheit readings reach three (140 °F). A rarer, wider value widens its slot when
        /// drawn rather than being cut off.
        /// </summary>
        public static string TemperatureSlotTemplate(bool fahrenheit) =>
            fahrenheit ? "999" + Degree + "F" : "99" + Degree + "C";

        // Written as an escape so the source file's encoding can never turn it into mojibake.
        private const char Degree = '\u00B0';

        /// <summary>
        /// Network rate for the bar, from KB/s as the sensor measures it, in BITS per second —
        /// the way connection speeds are quoted, megabits at the least: "0.0Mb/s"…"9.9Mb/s",
        /// "10Mb/s"…"999Mb/s", then Gb/s (decimal steps of 1000). Never wider than
        /// <see cref="NetworkRateSlotTemplate"/>; NaN and negatives → "0.0Mb/s".
        /// </summary>
        public static string FormatNetworkRate(float kilobytesPerSecond, bool decimalComma = false) =>
            WithSeparator(FormatRate(kilobytesPerSecond * 1024.0 * 8.0, 1000.0, "b/s"), decimalComma);

        /// <summary>
        /// Disk rate for the bar, from MB/s as the sensor measures it, in BYTES per second —
        /// the way disk speeds are quoted, megabytes at the least: "0.0MB/s"…"9.9MB/s",
        /// "10MB/s"…"999MB/s", then GB/s (binary steps of 1024, like Task Manager). Never wider
        /// than <see cref="DiskRateSlotTemplate"/>; NaN and negatives → "0.0MB/s".
        /// </summary>
        public static string FormatDiskRate(float megabytesPerSecond, bool decimalComma = false) =>
            WithSeparator(FormatRate(megabytesPerSecond * 1024.0 * 1024.0, 1024.0, "B/s"), decimalComma);

        /// <summary>The widest network-rate string ("M" is the widest unit letter) — its fixed-width slot.</summary>
        public const string NetworkRateSlotTemplate = "999Mb/s";

        /// <summary>The widest disk-rate string — its fixed-width slot.</summary>
        public const string DiskRateSlotTemplate = "999MB/s";

        // Three significant digits at most: one decimal below 10 and
        // whole numbers up to 999 in mega and giga. Each step switches BEFORE rounding could
        // add a digit (999.5 would print as "1000"), so the width stays within the template.
        private static string FormatRate(double unitsPerSecond, double step, string suffix)
        {
            // Mega is the smallest unit: anything less reads "0.0M" … "0.9M" rather than
            // switching to kilo — a few hundred kilobits is "nothing much" on this bar, and one
            // unit less to read.
            double m = unitsPerSecond > 0 ? unitsPerSecond / step / step : 0; // NaN fails "> 0" too
            if (m < 9.95)
                return string.Format(CultureInfo.InvariantCulture, "{0:F1}M{1}", m, suffix);
            if (m < 999.5)
                return string.Format(CultureInfo.InvariantCulture, "{0:F0}M{1}", m, suffix);
            double gUnits = m / step;
            if (gUnits < 9.95)
                return string.Format(CultureInfo.InvariantCulture, "{0:F1}G{1}", gUnits, suffix);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}G{1}", Math.Min(gUnits, 999.0), suffix);
        }

        /// <summary>
        /// Formats a transfer rate given in KB/s, picking the unit:
        /// B/s (&lt; 1 KB/s), KB/s (&lt; 1 MB/s) or MB/s.
        /// </summary>
        public static string FormatSpeed(float kbps)
        {
            if (kbps >= 1024f)
                return string.Format(CultureInfo.InvariantCulture, "{0:F1}MB/s", kbps / 1024f);
            if (kbps >= 1f)
                return string.Format(CultureInfo.InvariantCulture, "{0:F0}KB/s", kbps);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}B/s", kbps * 1024f);
        }
    }
}
