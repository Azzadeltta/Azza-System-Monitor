using System;
using System.Collections.Generic;

namespace SystemBarIndicator.Configuration
{
    /// <summary>Visual theme of the bar.</summary>
    public static class ThemeNames
    {
        public const string Dark = "Dark";
        public const string Light = "Light";
        public const string Custom = "Custom";

        public static bool IsKnown(string? name) =>
            name == Dark || name == Light || name == Custom;
    }

    /// <summary>
    /// The names of the app's colour themes (AppSettings.AppTheme), in the order the picker
    /// shows them. The colours themselves belong to the UI (UiPalette.Themes in the app) -
    /// the two lists must name the same themes.
    /// </summary>
    public static class AppThemes
    {
        public const string Default = "Aurora";

        public static readonly string[] Names =
        {
            "Aurora", "Dusk", "Harbour", "Cyberpunk",
            "Sunset", "Neon", "Ember", "Crimson", "Solar",
            "Ocean", "Emerald", "Rose Gold", "Cyber"
        };

        /// <summary>The name as listed (case put right); anything unknown becomes the default.</summary>
        /// <summary>
        /// The user's own theme: not one of <see cref="Names"/> (it has no swatch in the
        /// picker) but a valid <see cref="AppSettings.AppTheme"/>, with its colours in
        /// <see cref="AppSettings.CustomTheme"/>.
        /// </summary>
        public const string Custom = "Custom";

        public static string Normalize(string? name)
        {
            if (string.Equals(name, Custom, StringComparison.OrdinalIgnoreCase))
                return Custom;
            foreach (string known in Names)
            {
                if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase))
                    return known;
            }
            return Default;
        }
    }

    /// <summary>How the values on the bar are coloured (AppSettings.ValueColors).</summary>
    public static class ValueColorModes
    {
        /// <summary>By load, in green / yellow / red - the original look.</summary>
        public const string Dynamic = "Dynamic";
        /// <summary>By load, in the app's own teal / blue / violet.</summary>
        public const string Theme = "Theme";
        /// <summary>By load, in three colours the user picked (LowColor, MediumColor, HighColor).</summary>
        public const string DynamicCustom = "DynamicCustom";
        /// <summary>One fixed colour per value, whatever its load (the *Color properties).</summary>
        public const string Custom = "Custom";

        public static bool IsKnown(string? name) =>
            name == Dynamic || name == Theme || name == DynamicCustom || name == Custom;
    }

    /// <summary>How disk and network are coloured on the bar (AppSettings.FlowColors).</summary>
    /// <summary>
    /// How the whole bar is drawn (<see cref="AppSettings.BarLook"/>, 1.1.0).
    /// </summary>
    public static class BarLooks
    {
        /// <summary>Labels beside their values, a thin divider between tiles - the default.</summary>
        public const string Classic = "Classic";
        /// <summary>The label above its value, on the bar's two lines - so the bar is ONE row then.</summary>
        public const string Stacked = "Stacked";
        /// <summary>Small pictures in place of the text labels.</summary>
        public const string Icons = "Icons";

        public static readonly string[] All = { Classic, Icons, Stacked };

        public static bool IsKnown(string? name) => name != null && Array.IndexOf(All, name) >= 0;
    }

    /// <summary>
    /// The six colours of the user's own theme (<see cref="AppSettings.CustomTheme"/>), each
    /// "#AARRGGBB": the window, its boxes, their border, the two ends of the accent gradient,
    /// and the text drawn on that gradient.
    /// </summary>
    public sealed class CustomThemeColors
    {
        public string Window { get; set; } = "#FF11162B";
        public string Card { get; set; } = "#FF1B2240";
        public string Border { get; set; } = "#FF303B68";
        public string Start { get; set; } = "#FF7C5CFF";
        public string End { get; set; } = "#FF16D4B4";
        public string OnAccent { get; set; } = "#FFFFFFFF";

        public CustomThemeColors Clone() => new CustomThemeColors
        {
            Window = Window, Card = Card, Border = Border, Start = Start, End = End, OnAccent = OnAccent
        };

        public bool SameAs(CustomThemeColors? other) => other != null &&
            Window == other.Window && Card == other.Card && Border == other.Border &&
            Start == other.Start && End == other.End && OnAccent == other.OnAccent;

        /// <summary>A copy with every colour readable and opaque; garbage goes back to the default.</summary>
        public CustomThemeColors Normalized()
        {
            var d = new CustomThemeColors();
            static string Fix(string? text, string fallback) =>
                ColorCodec.TryParse(text, out int argb) ? ColorCodec.ToHex(argb | unchecked((int)0xFF000000)) : fallback;
            return new CustomThemeColors
            {
                Window = Fix(Window, d.Window), Card = Fix(Card, d.Card), Border = Fix(Border, d.Border),
                Start = Fix(Start, d.Start), End = Fix(End, d.End), OnAccent = Fix(OnAccent, d.OnAccent)
            };
        }
    }

    public static class FlowColorModes
    {
        /// <summary>The app theme's two accent colours: one for read / download, one for write / upload. The default.</summary>
        public const string Theme = "Theme";
        /// <summary>The look up to 2.3.0: disk purple / pink, network orange / cyan.</summary>
        public const string Classic = "Classic";
        /// <summary>Four colours the user picked (DiskReadColor, DiskWriteColor, NetDownColor, NetUpColor).</summary>
        public const string Custom = "Custom";

        public static bool IsKnown(string? name) => name == Theme || name == Classic || name == Custom;
    }

    /// <summary>The four disk and network readings that carry a colour.</summary>
    public enum FlowKind
    {
        DiskRead,
        DiskWrite,
        NetDown,
        NetUp
    }

    /// <summary>The values of the bar that carry a colour of their own.</summary>
    public enum ValueKind
    {
        Cpu,
        CpuTemp,
        Gpu,
        GpuTemp,
        Ram,
        Vram,
        VramTemp,
        Power,
        Fps,
        /// <summary>Not a measurement: the monitor's refresh rate, shown in the FPS cell while no frames are measured.</summary>
        RefreshRate
    }

    /// <summary>
    /// User settings: bar position and appearance.
    /// Stored as JSON (see <see cref="SettingsStore"/>), which is why every member is an
    /// auto-property: System.Text.Json ignores plain fields by default.
    /// </summary>
    public sealed class AppSettings
    {
        /// <summary>File schema version — room for future migrations.</summary>
        public int SchemaVersion { get; set; } = 1;

        // --- Bar position ---
        // The LEFT edge and the top. The window width follows the content (which settings and
        // sensors change), and the bar is anchored by its left edge: it grows to the right and
        // shrinks back to the left, so changing a setting never moves it off the spot the
        // user put it on. null means the user never set a position, so the bar docks to the
        // taskbar (and is re-docked whenever its width changes).
        public int? BarLeft { get; set; }
        public int? BarTop { get; set; }

        /// <summary>
        /// Up to 2.2.1 the bar was anchored by its RIGHT edge and this is what was stored. Only
        /// read now, once: a file that has it but no <see cref="BarLeft"/> is restored by the
        /// right edge one last time, and the left edge it ends up at is saved in its place.
        /// </summary>
        public int? BarRight { get; set; }

        /// <summary>
        /// The bar was minimized to the tray: it stays on screen but has no taskbar button.
        /// Remembered so that a restart (or a Windows sign-in with autostart) comes back the way
        /// the user left it. Like the position, it is governed by the bar alone, never by the
        /// settings window.
        /// </summary>
        public bool TrayOnly { get; set; }

        // --- Second bar ---

        /// <summary>
        /// A second bar: a copy of the first (same content and appearance), placed on its own —
        /// on another monitor, for example. Lock and click-through cover both.
        /// </summary>
        public bool ShowSecondBar { get; set; }

        // Its position, stored like the first bar's (left edge and top). null means the user
        // never placed it: it then sits directly above the first bar, left edges together.
        public int? SecondBarLeft { get; set; }
        public int? SecondBarTop { get; set; }

        /// <summary>The pre-2.3.0 right edge, migrated once like <see cref="BarRight"/>.</summary>
        public int? SecondBarRight { get; set; }

        // --- Horizontal spacing ---

        /// <summary>
        /// Scales the horizontal gaps of the bar — between a label and its value, a value and
        /// its temperature, around the dividers, between two bars or two rates: 1 is the
        /// standard look, less is more compact, more is airier. The text itself, the bars'
        /// length and the padding at the window's edges do not change.
        /// </summary>
        public double HorizontalSpacing { get; set; } = DefaultHorizontalSpacing;

        /// <summary>
        /// The same for the second bar, set on its own. null = never set, which follows the
        /// main bar (like the second bar's bars-or-numbers choice).
        /// </summary>
        public double? SecondBarHorizontalSpacing { get; set; }

        /// <summary>The horizontal spacing of the given bar.</summary>
        public double HorizontalSpacingFor(bool secondBar) =>
            secondBar ? SecondBarHorizontalSpacing ?? HorizontalSpacing : HorizontalSpacing;

        public const double MinHorizontalSpacing = 0.0;
        public const double MaxHorizontalSpacing = 3.0;
        public const double DefaultHorizontalSpacing = 1.0;

        // --- Mouse behaviour ---
        // User preferences, applied from the settings window like the appearance below.

        /// <summary>
        /// The bar cannot be dragged: it stays where it is, on whichever monitor. Clicks (the
        /// graphs) and the right-click menu still work.
        /// </summary>
        public bool LockPosition { get; set; }

        /// <summary>
        /// The bar ignores the mouse entirely and clicks go to whatever is underneath, like an
        /// on-screen display (RTSS/RivaTuner). The tray icon is then the way to the menu and
        /// the settings.
        /// </summary>
        public bool ClickThrough { get; set; }

        /// <summary>
        /// Read the graphics card's sensors (GPU load and temperature, VRAM usage and temperature)
        /// through the vendor library. A compatibility switch: other tools polling the card at the
        /// same time — AMD Adrenalin's own metrics, AIDA64, HWiNFO — have been known to clash on
        /// some drivers (stutter, driver timeouts). Off, the library's GPU support is never even
        /// opened and the GPU/VRAM sections are hidden; FPS is unaffected (it comes from Windows).
        /// </summary>
        public bool ReadGpuSensors { get; set; } = true;

        // --- Appearance ---

        /// <summary>
        /// Opacity of the content — text, load bars, charts. Named before the background got its
        /// own value (when it applied to the whole window); kept for existing settings files.
        /// </summary>
        public double Opacity { get; set; } = DefaultOpacity;

        /// <summary>
        /// Opacity of the window background, independent of <see cref="Opacity"/>: at 0 only the
        /// content is left, floating over whatever is behind the bar.
        /// </summary>
        public double BackgroundOpacity { get; set; } = DefaultBackgroundOpacity;
        public string Theme { get; set; } = ThemeNames.Dark;

        /// <summary>Background colour for the Custom theme, as "#AARRGGBB".</summary>
        public string BackgroundColor { get; set; } = "#FF191919";

        /// <summary>Font scale relative to the base size (9 pt / 7.5 pt).</summary>
        public double FontScale { get; set; } = DefaultFontScale;

        public int UpdateIntervalMs { get; set; } = DefaultIntervalMs;

        /// <summary>Show temperatures in degrees Fahrenheit.</summary>
        public bool UseFahrenheit { get; set; }

        /// <summary>
        /// Internal state, not a user preference: whether the "performance counters are
        /// unavailable" notice has already been shown for the current episode. Without it the
        /// notice would reappear at every logon on a machine whose counters stay off; it is
        /// re-armed as soon as a run finds the counters working again.
        /// </summary>
        public bool PerfCounterNoticeShown { get; set; }

        // --- Which sections to show ---
        public bool ShowCpu { get; set; } = true;
        public bool ShowCpuTemp { get; set; } = true;
        public bool ShowRam { get; set; } = true;
        public bool ShowGpu { get; set; } = true;
        public bool ShowGpuTemp { get; set; } = true;
        public bool ShowGpuVramUsage { get; set; } = true;
        public bool ShowGpuVramTemp { get; set; } = true;
        public bool ShowDisk { get; set; } = true;
        public bool ShowNetwork { get; set; } = true;
        public bool ShowFps { get; set; } = true;

        /// <summary>
        /// Power drawn by the processor and the graphics card together, in watts. Off by
        /// default: it is an estimate of the PC's load-dependent draw, not a wall-socket reading.
        /// </summary>
        public bool ShowPower { get; set; }

        /// <summary>
        /// Rating of the power supply in watts — only used to colour the power value (yellow
        /// from half the rating, red from 80 %; see LoadLevels.FromPower).
        /// </summary>
        public int PsuWatts { get; set; } = DefaultPsuWatts;

        public const int MinPsuWatts = 300;
        public const int MaxPsuWatts = 2000;
        public const int DefaultPsuWatts = 750;

        // --- Bottom row ---
        // A shown value whose flag is set goes on a second row under the first, inside the
        // same bar (it keeps the height of the taskbar); the settings window presents each
        // value as ticked under "Top row" or under "Bottom row" (Show* plus this flag). With
        // nothing on the bottom row — or nothing left on the top one — the bar is a single row,
        // as before. One flag per value: a temperature may sit on the other row than its load,
        // and then gets its own group there under the same label.
        public bool CpuOnSecondRow { get; set; }       // CPU load
        public bool CpuTempOnSecondRow { get; set; }
        public bool GpuOnSecondRow { get; set; }       // GPU load
        public bool GpuTempOnSecondRow { get; set; }
        public bool RamOnSecondRow { get; set; }
        public bool VramOnSecondRow { get; set; }      // VRAM usage
        public bool VramTempOnSecondRow { get; set; }
        public bool FpsOnSecondRow { get; set; }
        public bool PowerOnSecondRow { get; set; }
        public bool DiskOnSecondRow { get; set; }
        public bool NetworkOnSecondRow { get; set; }

        /// <summary>
        /// What the main bar shows and where (1.1.0): its tiles, row by row, in the order and
        /// widths the user dragged them to. Null in a file from before - <see cref="Normalized"/>
        /// then builds it from the Show* and *OnSecondRow flags above, which from there on are
        /// only DERIVED from it (<see cref="BarLayout.WriteFlags"/>).
        /// </summary>
        public BarLayout? Layout { get; set; }

        /// <summary>
        /// The boxes of the settings window that are folded down to their title, by title
        /// ("Live", "Colours", ...). Remembered so the window reopens the way it was left.
        /// </summary>
        public List<string> CollapsedCards { get; set; } = new();

        /// <summary>The second bar's own layout; null = the same as the main bar's.</summary>
        public BarLayout? SecondBarLayout { get; set; }

        /// <summary>The layout of one bar. Never null: without a stored one, the flags' layout.</summary>
        public BarLayout LayoutFor(bool secondBar) =>
            (secondBar ? SecondBarLayout ?? Layout : Layout) ?? BarLayout.FromFlags(this);

        /// <summary>
        /// Disk shown as two numbers — read and write, in MB/s or GB/s — instead of two
        /// bars. Off by default: the bars are the original look.
        /// </summary>
        public bool DiskAsNumbers { get; set; }

        /// <summary>
        /// Network shown as two numbers — download and upload, in Mb/s or Gb/s (bits, the
        /// way connection speeds are quoted) — instead of two bars. Off by default.
        /// </summary>
        public bool NetworkAsNumbers { get; set; }

        /// <summary>
        /// The same two choices for the second bar, made on their own: the main bar can show
        /// bars while the second shows numbers, or the other way round. null = never chosen,
        /// which follows the main bar — so a settings file from before 2.3.0, when one pair
        /// covered both bars, keeps looking the way it did.
        /// </summary>
        public bool? SecondBarDiskAsNumbers { get; set; }
        public bool? SecondBarNetworkAsNumbers { get; set; }

        /// <summary>Whether the given bar shows disk as numbers (see the two pairs above).</summary>
        public bool DiskShownAsNumbers(bool secondBar) =>
            secondBar ? SecondBarDiskAsNumbers ?? DiskAsNumbers : DiskAsNumbers;

        /// <summary>Whether the given bar shows network as numbers.</summary>
        public bool NetworkShownAsNumbers(bool secondBar) =>
            secondBar ? SecondBarNetworkAsNumbers ?? NetworkAsNumbers : NetworkAsNumbers;

        /// <summary>
        /// Decimals in the bar are written with a comma ("15,3GB", "1,5MB/s") instead of a dot.
        /// The app's own choice, independent of Windows' regional settings. Off by default.
        /// </summary>
        public bool DecimalComma { get; set; }

        /// <summary>
        /// While no frames are measured, the FPS cell shows the refresh rate of the monitor the
        /// bar is on (in plain text) instead of "--". On by default.
        /// </summary>
        public bool FpsIdleRefreshRate { get; set; } = true;

        // --- Value colours ---

        /// <summary>How the values are coloured: one of <see cref="ValueColorModes"/>.</summary>
        public string ValueColors { get; set; } = ValueColorModes.Dynamic;

        // The three load colours of ValueColorModes.DynamicCustom, as "#AARRGGBB". Their
        // defaults are the green / yellow / red of the Dynamic mode, so switching to "my
        // colours" changes nothing until one is picked.
        public string LowColor { get; set; } = DefaultLowColor;
        public string MediumColor { get; set; } = DefaultMediumColor;
        public string HighColor { get; set; } = DefaultHighColor;

        public const string DefaultLowColor = "#FF4CAF50";
        public const string DefaultMediumColor = "#FFFFC107";
        public const string DefaultHighColor = "#FFF44336";

        // One fixed colour per value for ValueColorModes.Custom.
        public string CpuColor { get; set; } = "#FF63B3ED";
        public string CpuTempColor { get; set; } = "#FFF48FB1";
        public string GpuColor { get; set; } = "#FF48BB78";
        public string GpuTempColor { get; set; } = "#FFFFA726";
        public string RamColor { get; set; } = "#FF818CF8";
        public string VramColor { get; set; } = "#FF4DB6AC";
        public string VramTempColor { get; set; } = "#FFFFD54F";
        public string PowerColor { get; set; } = "#FFFF7043";
        public string FpsColor { get; set; } = "#FFBA68C8";
        /// <summary>The monitor's refresh rate in the FPS cell (plain white, as it was up to 1.0.0).</summary>
        public string RefreshRateColor { get; set; } = "#FFE6E6E6";

        /// <summary>
        /// An exception on top of whichever <see cref="ValueColors"/> mode is chosen: a value
        /// in its HIGH state (80 C and up, 80 % load and up, ...) is always drawn in
        /// <see cref="HighAlertColor"/>. Off by default.
        /// </summary>
        public bool HighAlert { get; set; }

        /// <summary>The colour of <see cref="HighAlert"/>: pure red unless the user picks another.</summary>
        public string HighAlertColor { get; set; } = DefaultHighAlertColor;

        public const string DefaultHighAlertColor = "#FFFF0000";

        // --- Disk and network colours ---

        /// <summary>How disk and network are coloured: one of <see cref="FlowColorModes"/>.</summary>
        public string FlowColors { get; set; } = FlowColorModes.Theme;

        // The four colours of FlowColorModes.Custom, as "#AARRGGBB". Their defaults are the
        // classic pairs, so switching to "my colours" starts from a known look.
        public string DiskReadColor { get; set; } = ClassicDiskReadColor;
        public string DiskWriteColor { get; set; } = ClassicDiskWriteColor;
        public string NetDownColor { get; set; } = ClassicNetDownColor;
        public string NetUpColor { get; set; } = ClassicNetUpColor;

        public const string ClassicDiskReadColor = "#FFAB47BC";
        public const string ClassicDiskWriteColor = "#FFEC407A";
        public const string ClassicNetDownColor = "#FFED8936";
        public const string ClassicNetUpColor = "#FF26C6DA";

        /// <summary>The classic (up to 2.3.0) colour of one disk or network reading.</summary>
        public static string ClassicFlowColor(FlowKind kind) => kind switch
        {
            FlowKind.DiskRead => ClassicDiskReadColor,
            FlowKind.DiskWrite => ClassicDiskWriteColor,
            FlowKind.NetDown => ClassicNetDownColor,
            _ => ClassicNetUpColor
        };

        /// <summary>The user's own colour of one disk or network reading (FlowColorModes.Custom).</summary>
        public string FlowColor(FlowKind kind) => kind switch
        {
            FlowKind.DiskRead => DiskReadColor,
            FlowKind.DiskWrite => DiskWriteColor,
            FlowKind.NetDown => NetDownColor,
            _ => NetUpColor
        };

        /// <summary>Sets the user's own colour of one disk or network reading.</summary>
        public void SetFlowColor(FlowKind kind, string color)
        {
            switch (kind)
            {
                case FlowKind.DiskRead: DiskReadColor = color; break;
                case FlowKind.DiskWrite: DiskWriteColor = color; break;
                case FlowKind.NetDown: NetDownColor = color; break;
                default: NetUpColor = color; break;
            }
        }

        /// <summary>The fixed colour of one value (ValueColorModes.Custom).</summary>
        public string CustomColor(ValueKind kind) => kind switch
        {
            ValueKind.Cpu => CpuColor,
            ValueKind.CpuTemp => CpuTempColor,
            ValueKind.Gpu => GpuColor,
            ValueKind.GpuTemp => GpuTempColor,
            ValueKind.Ram => RamColor,
            ValueKind.Vram => VramColor,
            ValueKind.VramTemp => VramTempColor,
            ValueKind.Power => PowerColor,
            ValueKind.Fps => FpsColor,
            _ => RefreshRateColor
        };

        /// <summary>Sets the fixed colour of one value.</summary>
        public void SetCustomColor(ValueKind kind, string color)
        {
            switch (kind)
            {
                case ValueKind.Cpu: CpuColor = color; break;
                case ValueKind.CpuTemp: CpuTempColor = color; break;
                case ValueKind.Gpu: GpuColor = color; break;
                case ValueKind.GpuTemp: GpuTempColor = color; break;
                case ValueKind.Ram: RamColor = color; break;
                case ValueKind.Vram: VramColor = color; break;
                case ValueKind.VramTemp: VramTempColor = color; break;
                case ValueKind.Power: PowerColor = color; break;
                case ValueKind.Fps: FpsColor = color; break;
                default: RefreshRateColor = color; break;
            }
        }

        /// <summary>
        /// The settings window and the right-click / tray menu in LIGHT colours. Off by default:
        /// they are dark unless this is set.
        /// The bar and the graphs have their own theme (<see cref="Theme"/>) and ignore this.
        /// </summary>
        public bool LightMode { get; set; }

        /// <summary>
        /// The colour theme of the app - the settings window, the menu, the Live graphs and the
        /// bar's accent colours: one of <see cref="AppThemes.Names"/>. "Aurora" (teal to violet)
        /// is the original look. The setup window always uses Aurora.
        /// </summary>
        public string AppTheme { get; set; } = AppThemes.Default;

        /// <summary>
        /// Disk and network labelled "DSK" and "NET" instead of "D" and "N". Off by default:
        /// the single letters are the original, narrower look.
        /// </summary>
        public bool LongDiskNetworkLabels { get; set; }

        /// <summary>
        /// RAM shown as the amount in use, in gigabytes with one decimal ("15,3GB"), instead of
        /// a percentage. Off by default. The colour still follows the percentage.
        /// </summary>
        public bool RamAsGigabytes { get; set; }

        /// <summary>
        /// VRAM shown as the amount in use on the graphics card, in gigabytes with one decimal
        /// ("2.8GB"), instead of a percentage. Off by default. The colour still follows the
        /// percentage.
        /// </summary>
        public bool VramAsGigabytes { get; set; }

        /// <summary>
        /// The live graphs of the settings window drawn as round gauges - a ring filled up to
        /// the current reading, the value in its middle - instead of history charts. Off by
        /// default.
        /// </summary>
        public bool LiveGraphsAsCircles { get; set; }

        /// <summary>The look of the bars: one of <see cref="BarLooks"/>. Both bars share it.</summary>
        public string BarLook { get; set; } = BarLooks.Classic;

        /// <summary>
        /// The colours of the user's own theme, used while <see cref="AppTheme"/> is
        /// <see cref="AppThemes.Custom"/>; kept when another theme is chosen. Null until one
        /// was made.
        /// </summary>
        public CustomThemeColors? CustomTheme { get; set; }

        /// <summary>How many recently picked colours are remembered.</summary>
        public const int MaxRecentColors = 8;

        /// <summary>The colours picked last in the app's colour picker, newest first.</summary>
        public List<string> RecentColors { get; set; } = new();

        /// <summary>The title of the settings window's box for the icon colours.</summary>
        public const string IconColoursCard = "Icons";

        /// <summary>
        /// The "Icons" look: off (the default), every icon is drawn in the label colour; on,
        /// each in its own colour from <see cref="IconColors"/>.
        /// </summary>
        public bool CustomIconColors { get; set; }

        /// <summary>
        /// The icons' own colours, by tile (<see cref="BarItems"/>; VRAM usage and VRAM
        /// temperature share the VRAM icon and its colour). Missing or unreadable entries are
        /// put back by <see cref="Normalized"/>.
        /// </summary>
        public Dictionary<string, string> IconColors { get; set; } = new();

        /// <summary>The tiles that have an icon colour, in the order the settings list them.</summary>
        public static readonly string[] IconColorItems =
        {
            BarItems.Cpu, BarItems.Gpu, BarItems.Ram, BarItems.Vram,
            BarItems.Power, BarItems.Fps, BarItems.Disk, BarItems.Network
        };

        public static string DefaultIconColor(string id) => id switch
        {
            BarItems.Cpu => "#FF63B3ED",
            BarItems.Gpu => "#FF48BB78",
            BarItems.Ram => "#FF818CF8",
            BarItems.Vram or BarItems.VramTemp => "#FF4DB6AC",
            BarItems.Power => "#FFFF7043",
            BarItems.Fps => "#FFBA68C8",
            BarItems.Disk => "#FFF06292",
            _ => "#FF4DD0E1",
        };

        /// <summary>The colour of a tile's icon; its default when none is stored.</summary>
        public string IconColor(string id)
        {
            if (id == BarItems.VramTemp)
                id = BarItems.Vram;
            return IconColors != null && IconColors.TryGetValue(id, out string? hex) && hex != null ? hex : DefaultIconColor(id);
        }

        /// <summary>
        /// How far apart the two rows are: 0 = close together in the middle of the bar, 1 = up
        /// against its top and bottom edges. A fraction rather than pixels, so both rows stay
        /// inside the bar whatever the taskbar height, DPI and font size.
        /// </summary>
        public double RowSpacing { get; set; } = DefaultRowSpacing;

        public const double MinRowSpacing = 0.0;
        public const double MaxRowSpacing = 1.0;
        public const double DefaultRowSpacing = 0.5;

        public const double MinOpacity = 0.30;
        public const double MaxOpacity = 1.00;
        public const double DefaultOpacity = 0.92;

        // No lower limit worth enforcing: a fully transparent background is a legitimate look.
        // (The window still keeps an invisible 1/255 alpha so it stays clickable — that is a
        // drawing detail, see LayeredWindow in the app.)
        public const double MinBackgroundOpacity = 0.00;
        public const double MaxBackgroundOpacity = 1.00;
        // Same as the content default, so a settings file from before the split looks the same.
        public const double DefaultBackgroundOpacity = DefaultOpacity;

        public const double MinFontScale = 0.75;
        public const double MaxFontScale = 1.75;
        public const double DefaultFontScale = 1.00;

        public const int DefaultIntervalMs = 1000;

        /// <summary>Allowed poll intervals, ms. Anything else is rounded to the nearest one.</summary>
        public static readonly int[] AllowedIntervalsMs = { 500, 1000, 2000, 5000 };

        /// <summary>
        /// Returns a copy with every value clamped into its allowed range. The original is
        /// left untouched. Robust against any file contents: JSON can slip a null into a
        /// non-nullable property and NaN/infinity into a number.
        /// </summary>
        public AppSettings Normalized()
        {
            var s = Clone();

            s.SchemaVersion = s.SchemaVersion <= 0 ? 1 : s.SchemaVersion;

            s.Opacity = double.IsNaN(s.Opacity) || double.IsInfinity(s.Opacity)
                ? DefaultOpacity
                : Math.Clamp(s.Opacity, MinOpacity, MaxOpacity);

            s.BackgroundOpacity = double.IsNaN(s.BackgroundOpacity) || double.IsInfinity(s.BackgroundOpacity)
                ? DefaultBackgroundOpacity
                : Math.Clamp(s.BackgroundOpacity, MinBackgroundOpacity, MaxBackgroundOpacity);

            s.FontScale = double.IsNaN(s.FontScale) || double.IsInfinity(s.FontScale)
                ? DefaultFontScale
                : Math.Clamp(s.FontScale, MinFontScale, MaxFontScale);

            s.RowSpacing = double.IsNaN(s.RowSpacing) || double.IsInfinity(s.RowSpacing)
                ? DefaultRowSpacing
                : Math.Clamp(s.RowSpacing, MinRowSpacing, MaxRowSpacing);

            s.HorizontalSpacing = double.IsNaN(s.HorizontalSpacing) || double.IsInfinity(s.HorizontalSpacing)
                ? DefaultHorizontalSpacing
                : Math.Clamp(s.HorizontalSpacing, MinHorizontalSpacing, MaxHorizontalSpacing);

            if (s.SecondBarHorizontalSpacing is double second)
            {
                // An unusable value is dropped rather than replaced: the bar then follows the main one.
                s.SecondBarHorizontalSpacing = double.IsNaN(second) || double.IsInfinity(second)
                    ? null
                    : Math.Clamp(second, MinHorizontalSpacing, MaxHorizontalSpacing);
            }

            s.UpdateIntervalMs = NearestInterval(s.UpdateIntervalMs);

            // 0 or less is a missing or nonsensical rating, not a small one: back to the default.
            s.PsuWatts = s.PsuWatts <= 0
                ? DefaultPsuWatts
                : Math.Clamp(s.PsuWatts, MinPsuWatts, MaxPsuWatts);

            // Nullable annotations do not affect deserialization (RespectNullableAnnotations
            // is off by default), so strings are checked for null explicitly.
            if (!ThemeNames.IsKnown(s.Theme))
                s.Theme = ThemeNames.Dark;

            s.BackgroundColor = ColorCodec.Normalize(s.BackgroundColor);

            s.AppTheme = AppThemes.Normalize(s.AppTheme);
            s.CustomTheme = s.CustomTheme?.Normalized();
            // The custom theme without its colours is no theme: back to the default.
            if (s.AppTheme == AppThemes.Custom && s.CustomTheme == null)
                s.AppTheme = AppThemes.Default;

            // "Fixed colour per value" (Custom) is no longer offered (1.1.0): a file that still
            // asks for it goes back to the default.
            if (!ValueColorModes.IsKnown(s.ValueColors) || s.ValueColors == ValueColorModes.Custom)
                s.ValueColors = ValueColorModes.Dynamic;
            // A colour that does not parse goes back to that colour's own default, not to black.
            var defaults = new AppSettings();
            s.LowColor = NormalizeColor(s.LowColor, defaults.LowColor);
            s.MediumColor = NormalizeColor(s.MediumColor, defaults.MediumColor);
            s.HighColor = NormalizeColor(s.HighColor, defaults.HighColor);
            foreach (ValueKind kind in Enum.GetValues<ValueKind>())
                s.SetCustomColor(kind, NormalizeColor(s.CustomColor(kind), defaults.CustomColor(kind)));

            s.HighAlertColor = NormalizeColor(s.HighAlertColor, DefaultHighAlertColor);

            if (!FlowColorModes.IsKnown(s.FlowColors))
                s.FlowColors = FlowColorModes.Theme;
            foreach (FlowKind kind in Enum.GetValues<FlowKind>())
                s.SetFlowColor(kind, NormalizeColor(s.FlowColor(kind), defaults.FlowColor(kind)));

            if (!BarLooks.IsKnown(s.BarLook))
                s.BarLook = BarLooks.Classic;

            // Exactly one readable colour per icon, whatever the file held.
            var icons = new Dictionary<string, string>();
            foreach (string id in IconColorItems)
                icons[id] = NormalizeColor(s.IconColor(id), DefaultIconColor(id));
            s.IconColors = icons;

            var recent = new List<string>();
            foreach (string colour in s.RecentColors ?? new List<string>())
            {
                if (recent.Count < MaxRecentColors && ColorCodec.TryParse(colour, out int argb))
                    recent.Add(ColorCodec.ToHex(argb));
            }
            s.RecentColors = recent;

            s.CollapsedCards ??= new List<string>();
            s.CollapsedCards.RemoveAll(string.IsNullOrWhiteSpace);

            // The layout is the truth from 1.1.0 on; an older file only has the flags.
            s.Layout = (s.Layout ?? BarLayout.FromFlags(s)).Normalized();
            // A completely empty bar cannot be grabbed with the mouse — keep at least CPU. GPU and
            // VRAM tiles only count while the card's sensors are read at all.
            if (!ShowsSomething(s.Layout, s.ReadGpuSensors))
                s.Layout.Top.Insert(0, new BarSlot { Id = BarItems.Cpu });
            s.Layout.WriteFlags(s);

            // The second bar: an empty layout of its own would be a bar nobody can grab either,
            // so it goes back to following the main one.
            s.SecondBarLayout = s.SecondBarLayout?.Normalized();
            if (s.SecondBarLayout != null && !ShowsSomething(s.SecondBarLayout, s.ReadGpuSensors))
                s.SecondBarLayout = null;

            return s;
        }

        private static bool ShowsSomething(BarLayout layout, bool readGpu)
        {
            foreach (string id in BarItems.All)
            {
                bool gpuTile = id == BarItems.Gpu || id == BarItems.Vram || id == BarItems.VramTemp;
                if (layout.Find(id) != null && (readGpu || !gpuTile))
                    return true;
            }
            return false;
        }

        private static string NormalizeColor(string? text, string fallback) =>
            ColorCodec.TryParse(text, out int argb) ? ColorCodec.ToHex(argb) : fallback;

        /// <summary>The nearest allowed poll interval.</summary>
        public static int NearestInterval(int ms)
        {
            int best = DefaultIntervalMs;
            int bestDistance = int.MaxValue;
            foreach (int allowed in AllowedIntervalsMs)
            {
                int distance = Math.Abs(allowed - ms);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = allowed;
                }
            }
            return best;
        }

        public AppSettings Clone() => new AppSettings
        {
            Layout = Layout?.Clone(),
            CollapsedCards = CollapsedCards == null ? new List<string>() : new List<string>(CollapsedCards),
            SecondBarLayout = SecondBarLayout?.Clone(),
            SchemaVersion = SchemaVersion,
            BarRight = BarRight,
            BarLeft = BarLeft,
            SecondBarLeft = SecondBarLeft,
            HorizontalSpacing = HorizontalSpacing,
            SecondBarHorizontalSpacing = SecondBarHorizontalSpacing,
            BarTop = BarTop,
            TrayOnly = TrayOnly,
            ShowSecondBar = ShowSecondBar,
            SecondBarRight = SecondBarRight,
            SecondBarTop = SecondBarTop,
            LockPosition = LockPosition,
            ClickThrough = ClickThrough,
            ReadGpuSensors = ReadGpuSensors,
            Opacity = Opacity,
            BackgroundOpacity = BackgroundOpacity,
            Theme = Theme,
            BackgroundColor = BackgroundColor,
            FontScale = FontScale,
            UpdateIntervalMs = UpdateIntervalMs,
            UseFahrenheit = UseFahrenheit,
            PerfCounterNoticeShown = PerfCounterNoticeShown,
            ShowCpu = ShowCpu,
            ShowCpuTemp = ShowCpuTemp,
            ShowRam = ShowRam,
            ShowGpu = ShowGpu,
            ShowGpuTemp = ShowGpuTemp,
            ShowGpuVramUsage = ShowGpuVramUsage,
            ShowGpuVramTemp = ShowGpuVramTemp,
            ShowDisk = ShowDisk,
            ShowNetwork = ShowNetwork,
            ShowFps = ShowFps,
            ShowPower = ShowPower,
            PsuWatts = PsuWatts,
            PowerOnSecondRow = PowerOnSecondRow,
            CpuOnSecondRow = CpuOnSecondRow,
            CpuTempOnSecondRow = CpuTempOnSecondRow,
            GpuOnSecondRow = GpuOnSecondRow,
            GpuTempOnSecondRow = GpuTempOnSecondRow,
            RamOnSecondRow = RamOnSecondRow,
            VramOnSecondRow = VramOnSecondRow,
            VramTempOnSecondRow = VramTempOnSecondRow,
            FpsOnSecondRow = FpsOnSecondRow,
            DiskOnSecondRow = DiskOnSecondRow,
            NetworkOnSecondRow = NetworkOnSecondRow,
            DiskAsNumbers = DiskAsNumbers,
            NetworkAsNumbers = NetworkAsNumbers,
            SecondBarDiskAsNumbers = SecondBarDiskAsNumbers,
            SecondBarNetworkAsNumbers = SecondBarNetworkAsNumbers,
            RamAsGigabytes = RamAsGigabytes,
            VramAsGigabytes = VramAsGigabytes,
            LiveGraphsAsCircles = LiveGraphsAsCircles,
            BarLook = BarLook,
            CustomTheme = CustomTheme?.Clone(),
            RecentColors = RecentColors == null ? new List<string>() : new List<string>(RecentColors),
            CustomIconColors = CustomIconColors,
            IconColors = IconColors == null ? new Dictionary<string, string>() : new Dictionary<string, string>(IconColors),
            LongDiskNetworkLabels = LongDiskNetworkLabels,
            DecimalComma = DecimalComma,
            FpsIdleRefreshRate = FpsIdleRefreshRate,
            ValueColors = ValueColors,
            LowColor = LowColor,
            MediumColor = MediumColor,
            HighColor = HighColor,
            CpuColor = CpuColor,
            CpuTempColor = CpuTempColor,
            GpuColor = GpuColor,
            GpuTempColor = GpuTempColor,
            RamColor = RamColor,
            VramColor = VramColor,
            VramTempColor = VramTempColor,
            PowerColor = PowerColor,
            FpsColor = FpsColor,
            RefreshRateColor = RefreshRateColor,
            HighAlert = HighAlert,
            HighAlertColor = HighAlertColor,
            FlowColors = FlowColors,
            DiskReadColor = DiskReadColor,
            DiskWriteColor = DiskWriteColor,
            NetDownColor = NetDownColor,
            NetUpColor = NetUpColor,
            LightMode = LightMode,
            AppTheme = AppTheme,
            RowSpacing = RowSpacing
        };

        /// <summary>
        /// Whether the settings differ in ways that require recreating the drawing resources
        /// (fonts and brushes). Both opacities and the interval are excluded — they are applied
        /// directly, without rebuilding any GDI+ objects.
        /// </summary>
        public bool DiffersInAppearance(AppSettings other) =>
            other is null ||
            !string.Equals(Theme, other.Theme, StringComparison.Ordinal) ||
            !string.Equals(BackgroundColor, other.BackgroundColor, StringComparison.OrdinalIgnoreCase) ||
            FontScale != other.FontScale;
    }
}
