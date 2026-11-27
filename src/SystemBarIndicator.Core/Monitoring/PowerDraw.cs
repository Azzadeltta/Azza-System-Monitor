using System;
using System.Collections.Generic;

namespace SystemBarIndicator.Monitoring
{
    /// <summary>
    /// Power draw in watts, from the power sensors a device reports. Kept out of the sensor
    /// class so the picking rule can be tested without hardware.
    ///
    /// A device files several power readings under similar names, and most of them are PARTS
    /// of another one: a processor reports "CPU Package" (everything) next to "CPU Cores" and
    /// "CPU Graphics" (both inside the package); a graphics card "GPU Package" next to
    /// "GPU Core" and "GPU SoC". Adding them up would count the same watts twice.
    /// </summary>
    public static class PowerDraw
    {
        /// <summary>
        /// The draw of one device: its "Package" reading (the whole chip or card) when it has
        /// one, otherwise the largest reading — a part can only under-report the whole, so the
        /// largest is the closest. Null when the device reports no usable power at all.
        /// </summary>
        public static float? OfDevice(IEnumerable<(string Name, float? Value)> powerSensors)
        {
            if (powerSensors is null)
                return null;

            float? package = null;
            float? largest = null;
            foreach (var (name, value) in powerSensors)
            {
                if (!IsUsable(value))
                    continue;
                float watts = value!.Value;

                if (name != null && name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                    package = package.HasValue ? Math.Max(package.Value, watts) : watts;
                largest = largest.HasValue ? Math.Max(largest.Value, watts) : watts;
            }
            return package ?? largest;
        }

        /// <summary>
        /// The sum over devices (the processor plus every graphics card). Null only when no
        /// device reported anything — the section is then unavailable rather than "0 W".
        /// </summary>
        public static float? Total(IEnumerable<float?> devices)
        {
            if (devices is null)
                return null;

            float? total = null;
            foreach (float? watts in devices)
            {
                if (IsUsable(watts))
                    total = (total ?? 0f) + watts!.Value;
            }
            return total;
        }

        // A sensor that exists but has no reading yet is null; a broken one can be NaN or
        // negative. None of them may reach the sum.
        private static bool IsUsable(float? watts) =>
            watts.HasValue && !float.IsNaN(watts.Value) && !float.IsInfinity(watts.Value) && watts.Value >= 0f;
    }
}
