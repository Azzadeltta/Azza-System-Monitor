using System;
using System.Collections.Generic;

namespace SystemBarIndicator.Configuration
{
    /// <summary>
    /// The tiles a bar is made of. A tile is what the layout editor moves about: CPU and GPU
    /// carry their temperature with them (one joined tile - the owner's choice), the others
    /// are a single value. VRAM usage and VRAM temperature are two tiles (also the owner's
    /// choice: the usage is often shown in GB, and the two are placed apart).
    /// </summary>
    public static class BarItems
    {
        public const string Cpu = "Cpu";
        public const string Gpu = "Gpu";
        public const string Ram = "Ram";
        public const string Vram = "Vram";
        public const string VramTemp = "VramTemp";
        public const string Power = "Power";
        public const string Fps = "Fps";
        public const string Disk = "Disk";
        public const string Network = "Network";

        /// <summary>Every tile, in the default order of the bar.</summary>
        public static readonly string[] All = { Cpu, Gpu, Ram, Vram, VramTemp, Power, Fps, Disk, Network };

        public static bool IsKnown(string? id) => id != null && Array.IndexOf(All, id) >= 0;

        /// <summary>Whether the tile has two parts, a load and its temperature.</summary>
        public static bool HasTemperature(string id) => id == Cpu || id == Gpu;
    }

    /// <summary>One tile in a row of a bar.</summary>
    public sealed class BarSlot
    {
        /// <summary>The widest a tile can be stretched, in pixels at 100 % scale.</summary>
        public const int MaxExtra = 600;

        /// <summary>One of <see cref="BarItems"/>.</summary>
        public string Id { get; set; } = BarItems.Cpu;

        /// <summary>
        /// Width added to the tile's natural one, in pixels at 96 DPI and 100 % font size
        /// (scaled with both when drawn): longer bars for disk and network, room after the
        /// text for the others. 0 = natural width. Never negative.
        /// </summary>
        public int Extra { get; set; }

        /// <summary>CPU and GPU only: show the load part.</summary>
        public bool Load { get; set; } = true;

        /// <summary>CPU and GPU only: show the temperature part.</summary>
        public bool Temp { get; set; } = true;

        public BarSlot Clone() => new BarSlot { Id = Id, Extra = Extra, Load = Load, Temp = Temp };
    }

    /// <summary>
    /// What one bar shows and where: the tiles of its top row and of its bottom row, each in
    /// order. A tile in neither row is not shown. Edited by dragging in the settings window
    /// (1.1.0); it replaces the Show* and *OnSecondRow flags, which are still written - derived
    /// from the main bar's layout - for the parts of the app that only ask "is CPU shown".
    /// </summary>
    public sealed class BarLayout
    {
        public List<BarSlot> Top { get; set; } = new();
        public List<BarSlot> Bottom { get; set; } = new();

        public BarLayout Clone()
        {
            var copy = new BarLayout();
            foreach (BarSlot slot in Top)
                copy.Top.Add(slot.Clone());
            foreach (BarSlot slot in Bottom)
                copy.Bottom.Add(slot.Clone());
            return copy;
        }

        /// <summary>The tile's slot, or null when it is not shown.</summary>
        public BarSlot? Find(string id) => FindIn(Top, id) ?? FindIn(Bottom, id);

        public bool OnBottom(string id) => FindIn(Bottom, id) != null;

        public bool IsEmpty => Top.Count == 0 && Bottom.Count == 0;

        private static BarSlot? FindIn(List<BarSlot>? row, string id)
        {
            if (row == null)
                return null;
            foreach (BarSlot slot in row)
            {
                if (slot != null && slot.Id == id)
                    return slot;
            }
            return null;
        }

        /// <summary>
        /// A repaired copy, whatever the file held: null rows and slots, unknown ids and
        /// duplicates (the first one wins, the top row before the bottom) are dropped, widths
        /// are clamped, and a two-part tile with both parts off gets its load back - a tile
        /// showing nothing is hidden by taking it out of the rows instead.
        /// </summary>
        public BarLayout Normalized()
        {
            var seen = new HashSet<string>();
            var copy = new BarLayout();
            Fill(copy.Top, Top, seen);
            Fill(copy.Bottom, Bottom, seen);
            return copy;
        }

        private static void Fill(List<BarSlot> target, List<BarSlot>? source, HashSet<string> seen)
        {
            if (source == null)
                return;
            foreach (BarSlot slot in source)
            {
                if (slot == null || !BarItems.IsKnown(slot.Id) || !seen.Add(slot.Id))
                    continue;
                bool twoParts = BarItems.HasTemperature(slot.Id);
                target.Add(new BarSlot
                {
                    Id = slot.Id,
                    Extra = Math.Clamp(slot.Extra, 0, BarSlot.MaxExtra),
                    Load = !twoParts || slot.Load || !slot.Temp,
                    Temp = !twoParts || slot.Temp,
                });
            }
        }

        /// <summary>
        /// The layout a settings file from before 1.1.0 describes with its Show* and
        /// *OnSecondRow flags, in the fixed order the bar had then. A load and its temperature
        /// are one tile now, so they share a row: the load's, or the temperature's when only
        /// that is shown.
        /// </summary>
        public static BarLayout FromFlags(AppSettings s)
        {
            var layout = new BarLayout();

            void Pair(string id, bool load, bool loadBottom, bool temp, bool tempBottom)
            {
                if (!load && !temp)
                    return;
                bool bottom = load ? loadBottom : tempBottom;
                (bottom ? layout.Bottom : layout.Top).Add(new BarSlot { Id = id, Load = load, Temp = temp });
            }

            void Single(string id, bool show, bool bottom)
            {
                if (show)
                    (bottom ? layout.Bottom : layout.Top).Add(new BarSlot { Id = id });
            }

            Pair(BarItems.Cpu, s.ShowCpu, s.CpuOnSecondRow, s.ShowCpuTemp, s.CpuTempOnSecondRow);
            Pair(BarItems.Gpu, s.ShowGpu, s.GpuOnSecondRow, s.ShowGpuTemp, s.GpuTempOnSecondRow);
            Single(BarItems.Ram, s.ShowRam, s.RamOnSecondRow);
            Single(BarItems.Vram, s.ShowGpuVramUsage, s.VramOnSecondRow);
            Single(BarItems.VramTemp, s.ShowGpuVramTemp, s.VramTempOnSecondRow);
            Single(BarItems.Power, s.ShowPower, s.PowerOnSecondRow);
            Single(BarItems.Fps, s.ShowFps, s.FpsOnSecondRow);
            Single(BarItems.Disk, s.ShowDisk, s.DiskOnSecondRow);
            Single(BarItems.Network, s.ShowNetwork, s.NetworkOnSecondRow);
            return layout;
        }

        /// <summary>
        /// Writes this layout back into the Show* and *OnSecondRow flags of
        /// <paramref name="s"/> - the main bar's layout only - so that charts and the rest of
        /// the app keep one simple question to ask.
        /// </summary>
        public void WriteFlags(AppSettings s)
        {
            BarSlot? Slot(string id) => Find(id);

            BarSlot? cpu = Slot(BarItems.Cpu), gpu = Slot(BarItems.Gpu);
            s.ShowCpu = cpu?.Load ?? false;
            s.ShowCpuTemp = cpu?.Temp ?? false;
            s.CpuOnSecondRow = s.CpuTempOnSecondRow = OnBottom(BarItems.Cpu);
            s.ShowGpu = gpu?.Load ?? false;
            s.ShowGpuTemp = gpu?.Temp ?? false;
            s.GpuOnSecondRow = s.GpuTempOnSecondRow = OnBottom(BarItems.Gpu);
            s.ShowGpuVramUsage = Slot(BarItems.Vram) != null;
            s.VramOnSecondRow = OnBottom(BarItems.Vram);
            s.ShowGpuVramTemp = Slot(BarItems.VramTemp) != null;
            s.VramTempOnSecondRow = OnBottom(BarItems.VramTemp);
            s.ShowRam = Slot(BarItems.Ram) != null;
            s.RamOnSecondRow = OnBottom(BarItems.Ram);
            s.ShowPower = Slot(BarItems.Power) != null;
            s.PowerOnSecondRow = OnBottom(BarItems.Power);
            s.ShowFps = Slot(BarItems.Fps) != null;
            s.FpsOnSecondRow = OnBottom(BarItems.Fps);
            s.ShowDisk = Slot(BarItems.Disk) != null;
            s.DiskOnSecondRow = OnBottom(BarItems.Disk);
            s.ShowNetwork = Slot(BarItems.Network) != null;
            s.NetworkOnSecondRow = OnBottom(BarItems.Network);
        }
    }
}
