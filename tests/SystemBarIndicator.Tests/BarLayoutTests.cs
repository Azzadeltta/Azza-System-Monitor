using System.Collections.Generic;
using SystemBarIndicator.Configuration;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class BarLayoutTests
    {
        private static string Ids(List<BarSlot> row) => string.Join(",", row.ConvertAll(s => s.Id));

        [Fact]
        public void FromFlags_Defaults_PutEverythingShownOnTheTopRowInBarOrder()
        {
            var layout = BarLayout.FromFlags(new AppSettings());

            Assert.Equal("Cpu,Gpu,Ram,Vram,VramTemp,Fps,Disk,Network", Ids(layout.Top)); // power is off by default
            Assert.Empty(layout.Bottom);
        }

        [Fact]
        public void FromFlags_KeepsRowsAndParts()
        {
            var s = new AppSettings { ShowCpu = false, CpuTempOnSecondRow = true, DiskOnSecondRow = true, ShowRam = false };

            var layout = BarLayout.FromFlags(s);

            Assert.Equal("Cpu,Disk", Ids(layout.Bottom)); // temperature only: its own row counts
            Assert.False(layout.Find(BarItems.Cpu)!.Load);
            Assert.True(layout.Find(BarItems.Cpu)!.Temp);
            Assert.Null(layout.Find(BarItems.Ram));
        }

        [Fact]
        public void FromFlags_LoadAndTemperatureOnDifferentRows_ShareTheLoadsRow()
        {
            var s = new AppSettings { GpuOnSecondRow = true, GpuTempOnSecondRow = false };

            Assert.True(BarLayout.FromFlags(s).OnBottom(BarItems.Gpu));
        }

        [Fact]
        public void Normalized_DropsUnknownDuplicateAndNullSlots_AndClampsWidths()
        {
            var layout = new BarLayout
            {
                Top = new List<BarSlot> { new() { Id = "Fps", Extra = -5 }, null!, new() { Id = "Nope" }, new() { Id = "Fps" } },
                Bottom = new List<BarSlot> { new() { Id = "Fps" }, new() { Id = "Disk", Extra = 99999 } },
            };

            var n = layout.Normalized();

            Assert.Equal("Fps", Ids(n.Top));
            Assert.Equal("Disk", Ids(n.Bottom));
            Assert.Equal(0, n.Top[0].Extra);
            Assert.Equal(BarSlot.MaxExtra, n.Bottom[0].Extra);
        }

        [Fact]
        public void Normalized_NullRows_AreEmptyRows()
        {
            var n = new BarLayout { Top = null!, Bottom = null! }.Normalized();

            Assert.True(n.IsEmpty);
        }

        [Fact]
        public void Normalized_TwoPartTileWithBothPartsOff_GetsItsLoadBack()
        {
            var layout = new BarLayout { Top = { new BarSlot { Id = BarItems.Cpu, Load = false, Temp = false } } };

            BarSlot cpu = layout.Normalized().Top[0];

            Assert.True(cpu.Load);
            Assert.False(cpu.Temp);
        }

        [Fact]
        public void Settings_Normalized_BuildsTheLayoutFromFlags_AndKeepsAStoredOne()
        {
            var old = new AppSettings { FpsOnSecondRow = true }.Normalized();
            Assert.Equal("Fps", Ids(old.Layout!.Bottom));

            var stored = new AppSettings
            {
                ShowCpu = true, // stale flag: the layout wins
                Layout = new BarLayout { Top = { new BarSlot { Id = BarItems.Network }, new BarSlot { Id = BarItems.Fps } } },
            }.Normalized();

            Assert.Equal("Network,Fps", Ids(stored.Layout!.Top));
            Assert.False(stored.ShowCpu);
            Assert.True(stored.ShowFps);
            Assert.True(stored.ShowNetwork);
        }

        [Fact]
        public void Settings_Normalized_EmptyLayout_KeepsCpu()
        {
            var s = new AppSettings { Layout = new BarLayout() }.Normalized();

            Assert.Equal("Cpu", Ids(s.Layout!.Top));
            Assert.True(s.ShowCpu);
        }

        [Fact]
        public void Settings_Normalized_OnlyGpuTilesWithGpuSensorsOff_KeepsCpu()
        {
            var s = new AppSettings
            {
                ReadGpuSensors = false,
                Layout = new BarLayout { Top = { new BarSlot { Id = BarItems.Gpu } } },
            }.Normalized();

            Assert.Equal("Cpu,Gpu", Ids(s.Layout!.Top));
        }

        [Fact]
        public void SecondBar_FollowsTheMainLayout_UntilItHasItsOwn()
        {
            var s = new AppSettings().Normalized();
            Assert.Same(s.Layout, s.LayoutFor(secondBar: true));

            s.SecondBarLayout = new BarLayout { Top = { new BarSlot { Id = BarItems.Fps } } };
            Assert.Equal("Fps", Ids(s.LayoutFor(secondBar: true).Top));
            Assert.Equal("Cpu,Gpu,Ram,Vram,VramTemp,Fps,Disk,Network", Ids(s.LayoutFor(secondBar: false).Top));

            s.SecondBarLayout = new BarLayout(); // nothing to grab: back to following
            Assert.Null(s.Normalized().SecondBarLayout);
        }

        [Fact]
        public void Layout_SurvivesCloneAndSaveLoad()
        {
            var s = new AppSettings
            {
                Layout = new BarLayout
                {
                    Top = { new BarSlot { Id = BarItems.Cpu, Temp = false } },
                    Bottom = { new BarSlot { Id = BarItems.Disk, Extra = 40 } },
                },
            };

            var copy = s.Clone();
            copy.Layout!.Bottom[0].Extra = 7;
            Assert.Equal(40, s.Layout.Bottom[0].Extra); // a deep copy

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.IO.Path.GetRandomFileName());
            try
            {
                SettingsStore.Save(path, s);
                var loaded = SettingsStore.Load(path, out _);
                Assert.Equal("Cpu", Ids(loaded.Layout!.Top));
                Assert.False(loaded.Layout.Top[0].Temp);
                Assert.Equal(40, loaded.Layout.Bottom[0].Extra);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void SnapDividers_ClosePair_GrowsTheLaggingRow()
        {
            var (first, second) = SystemBarIndicator.Util.BarRows.SnapDividers(new[] { 100, 300 }, new[] { 96, 200 }, 7);

            Assert.Equal(new[] { 0, 0 }, first);
            Assert.Equal(new[] { 4, 0 }, second); // 96 -> 100; 200 (now 204) has no partner
        }

        [Fact]
        public void SnapDividers_CarriesTheShiftAlong_AndWorksBothWays()
        {
            // second's first divider moves +5, so its next one is at 305: 3 ahead of first's 302.
            var (first, second) = SystemBarIndicator.Util.BarRows.SnapDividers(new[] { 100, 302 }, new[] { 95, 300 }, 7);

            Assert.Equal(new[] { 0, 3 }, first);
            Assert.Equal(new[] { 5, 0 }, second);
        }

        [Fact]
        public void SnapDividers_FarApartOrNoTolerance_ChangesNothing()
        {
            var far = SystemBarIndicator.Util.BarRows.SnapDividers(new[] { 100 }, new[] { 140 }, 7);
            Assert.Equal(new[] { 0 }, far.First);
            Assert.Equal(new[] { 0 }, far.Second);

            var off = SystemBarIndicator.Util.BarRows.SnapDividers(new[] { 100 }, new[] { 101 }, 0);
            Assert.Equal(new[] { 0 }, off.Second);

            var none = SystemBarIndicator.Util.BarRows.SnapDividers(new int[0], new[] { 5 }, 7);
            Assert.Empty(none.First);
        }

        [Fact]
        public void BarLook_DefaultsToClassic_AndAnUnknownOneIsRepaired()
        {
            Assert.Equal(BarLooks.Classic, new AppSettings().BarLook);
            Assert.Equal(BarLooks.Classic, new AppSettings { BarLook = "Nope" }.Normalized().BarLook);
            Assert.Equal(BarLooks.Classic, new AppSettings { BarLook = null! }.Normalized().BarLook);
            Assert.Equal(BarLooks.Icons, new AppSettings { BarLook = BarLooks.Icons }.Normalized().Clone().BarLook);
            Assert.Equal(BarLooks.Classic, new AppSettings { BarLook = "LoadLines" }.Normalized().BarLook); // tried and dropped
        }

        [Fact]
        public void IconColors_AreOffByDefault_Repaired_AndCloned()
        {
            var s = new AppSettings().Normalized();
            Assert.False(s.CustomIconColors);
            Assert.Equal(AppSettings.IconColorItems.Length, s.IconColors.Count);
            Assert.Equal(AppSettings.DefaultIconColor(BarItems.Cpu), s.IconColor(BarItems.Cpu));
            Assert.Equal(s.IconColor(BarItems.Vram), s.IconColor(BarItems.VramTemp)); // one icon, one colour

            var broken = new AppSettings { IconColors = null! }.Normalized();
            Assert.Equal(AppSettings.DefaultIconColor(BarItems.Fps), broken.IconColor(BarItems.Fps));

            var odd = new AppSettings();
            odd.IconColors[BarItems.Fps] = "not a colour";
            odd.IconColors[BarItems.Cpu] = "#FF112233";
            odd.IconColors["Nope"] = "#FF000000";
            var fixedUp = odd.Normalized();
            Assert.Equal(AppSettings.DefaultIconColor(BarItems.Fps), fixedUp.IconColor(BarItems.Fps));
            Assert.Equal("#FF112233", fixedUp.IconColor(BarItems.Cpu));
            Assert.False(fixedUp.IconColors.ContainsKey("Nope"));

            var copy = fixedUp.Clone();
            copy.IconColors[BarItems.Cpu] = "#FF445566";
            Assert.Equal("#FF112233", fixedUp.IconColor(BarItems.Cpu));
        }

        [Fact]
        public void NoBoxIsFoldedByDefault_AndFixedColoursAreGone()
        {
            Assert.Empty(new AppSettings().CollapsedCards);
            Assert.Equal(ValueColorModes.Dynamic, new AppSettings { ValueColors = ValueColorModes.Custom }.Normalized().ValueColors);
        }

        [Fact]
        public void CustomTheme_NeedsItsColours_AndRepairsThem()
        {
            // The name alone is not enough.
            Assert.Equal(AppThemes.Default, new AppSettings { AppTheme = AppThemes.Custom }.Normalized().AppTheme);

            var s = new AppSettings
            {
                AppTheme = "custom",
                CustomTheme = new CustomThemeColors { Window = "#80102030", Card = "rubbish" },
            }.Normalized();

            Assert.Equal(AppThemes.Custom, s.AppTheme);
            Assert.Equal("#FF102030", s.CustomTheme!.Window);                 // always opaque
            Assert.Equal(new CustomThemeColors().Card, s.CustomTheme.Card);   // unreadable: the default
            Assert.True(s.Clone().CustomTheme!.SameAs(s.CustomTheme));
            Assert.NotSame(s.CustomTheme, s.Clone().CustomTheme);

            // Removed themes fall back to the default; the custom colours are kept for later.
            var old = new AppSettings { AppTheme = "Lavender", CustomTheme = new CustomThemeColors() }.Normalized();
            Assert.Equal(AppThemes.Default, old.AppTheme);
            Assert.NotNull(old.CustomTheme);
        }
    }
}
