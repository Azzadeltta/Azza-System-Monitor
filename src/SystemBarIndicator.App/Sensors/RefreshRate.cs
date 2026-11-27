using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SystemBarIndicator.Sensors
{
    /// <summary>
    /// The refresh rate (Hz) of the monitor a window is on - what the bar shows in the FPS cell
    /// while nothing in front is drawing frames. One EnumDisplaySettings call per monitor,
    /// remembered: asked again only after a display change (MainForm calls <see cref="Reset"/>
    /// on WM_DISPLAYCHANGE) or, as a safety net, once a minute. UI thread only.
    /// With a variable refresh rate this is the mode's rate, i.e. the maximum.
    /// </summary>
    internal static class RefreshRate
    {
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const long MaxAgeMs = 60_000;

        private static readonly Dictionary<string, int> Known = new(StringComparer.OrdinalIgnoreCase);
        private static long _readAt;

        /// <summary>Forgets what was read: the monitors or their modes changed.</summary>
        public static void Reset() => Known.Clear();

        /// <summary>The rate of the monitor this window is on, or 0 when Windows does not say.</summary>
        public static int For(IntPtr window)
        {
            long now = Environment.TickCount64;
            if (now - _readAt > MaxAgeMs)
            {
                Known.Clear();
                _readAt = now;
            }

            string device = Screen.FromHandle(window).DeviceName;
            if (Known.TryGetValue(device, out int rate))
                return rate;

            var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
            // 0 and 1 mean "the hardware's default": not a number worth showing.
            rate = EnumDisplaySettings(device, ENUM_CURRENT_SETTINGS, ref mode) && mode.dmDisplayFrequency > 1
                ? mode.dmDisplayFrequency
                : 0;
            Known[device] = rate;
            return rate;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }
    }
}
