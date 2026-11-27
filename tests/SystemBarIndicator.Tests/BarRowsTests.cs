using SystemBarIndicator.Util;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class BarRowsTests
    {
        // Positions come out of float arithmetic; a ten-thousandth of a pixel is far below
        // anything that could show.
        private const float Eps = 1e-4f;

        private static readonly double[] Spacings = { 0.0, 0.1, 0.25, 0.5, 0.75, 0.9, 1.0 };

        /// <summary>Space between the rows: from the bottom of the first row's ink to the top of the second's.</summary>
        private static float Gap((float First, float Second) tops, float inkHeight) =>
            tops.Second - (tops.First + inkHeight);

        /// <summary>Space between the bottom of the second row's ink and the bottom of the bar.</summary>
        private static float SpaceBelow((float First, float Second) tops, float barHeight, float inkHeight) =>
            barHeight - (tops.Second + inkHeight);

        // --- InkTops ---

        [Theory]
        [InlineData(44f, 8.4f, 3f, 2f)]
        [InlineData(40f, 10f, 2f, 3f)]
        [InlineData(60f, 12f, 4f, 1.5f)]
        [InlineData(30f, 7f, 1f, 0f)]
        public void InkTops_SpacingZero_PutsRowsMinGapApart(float barHeight, float inkHeight, float margin, float minGap)
        {
            var tops = BarRows.InkTops(barHeight, inkHeight, margin, minGap, 0.0);

            Assert.Equal(minGap, Gap(tops, inkHeight), Eps);
        }

        [Theory]
        [InlineData(44f, 8.4f, 3f, 2f)]
        [InlineData(40f, 10f, 2f, 3f)]
        [InlineData(60f, 12f, 4f, 1.5f)]
        [InlineData(30f, 7f, 1f, 0f)]
        public void InkTops_SpacingOne_PutsRowsAgainstTheEdges(float barHeight, float inkHeight, float margin, float minGap)
        {
            var tops = BarRows.InkTops(barHeight, inkHeight, margin, minGap, 1.0);

            Assert.Equal(margin, tops.First, Eps);                          // margin below the top
            Assert.Equal(barHeight - margin, tops.Second + inkHeight, Eps); // margin above the bottom
        }

        [Theory]
        [InlineData(44f, 8.4f, 3f, 2f)]
        [InlineData(40f, 10f, 2f, 3f)]
        [InlineData(24f, 8f, 3f, 4f)]  // too low for the minimum gap
        [InlineData(18f, 8f, 3f, 2f)]  // too low even for the margins
        public void InkTops_KeepsThePairCentred(float barHeight, float inkHeight, float margin, float minGap)
        {
            foreach (double spacing in Spacings)
            {
                var tops = BarRows.InkTops(barHeight, inkHeight, margin, minGap, spacing);

                // As much space above the first row as below the second.
                Assert.Equal(tops.First, SpaceBelow(tops, barHeight, inkHeight), Eps);
            }
        }

        [Theory]
        [InlineData(44f, 8.4f, 3f, 2f)]
        [InlineData(40f, 10f, 2f, 3f)]
        [InlineData(24f, 8f, 3f, 4f)]  // too low for the minimum gap: the rows stay put
        [InlineData(18f, 8f, 3f, 2f)]  // too low even for the margins: likewise
        public void InkTops_HigherSpacingNeverBringsRowsCloser(float barHeight, float inkHeight, float margin, float minGap)
        {
            var previous = BarRows.InkTops(barHeight, inkHeight, margin, minGap, 0.0);
            for (int step = 1; step <= 20; step++)
            {
                double spacing = step / 20.0;
                var current = BarRows.InkTops(barHeight, inkHeight, margin, minGap, spacing);

                Assert.True(Gap(current, inkHeight) >= Gap(previous, inkHeight), $"the rows came closer at spacing {spacing}");
                Assert.True(current.First <= previous.First, $"the first row moved down at spacing {spacing}");
                Assert.True(current.Second >= previous.Second, $"the second row moved up at spacing {spacing}");
                previous = current;
            }
        }

        [Theory]
        [InlineData(-1.0, 0.0)]
        [InlineData(-0.01, 0.0)]
        [InlineData(double.NegativeInfinity, 0.0)]
        [InlineData(1.01, 1.0)]
        [InlineData(2.0, 1.0)]
        [InlineData(double.PositiveInfinity, 1.0)]
        public void InkTops_ClampsSpacingIntoTheRange(double spacing, double clamped)
        {
            Assert.Equal(
                BarRows.InkTops(44f, 8.4f, 3f, 2f, clamped),
                BarRows.InkTops(44f, 8.4f, 3f, 2f, spacing));
        }

        [Fact]
        public void InkTops_NaNSpacingBehavesLikeTheMiddle()
        {
            Assert.Equal(
                BarRows.InkTops(44f, 8.4f, 3f, 2f, 0.5),
                BarRows.InkTops(44f, 8.4f, 3f, 2f, double.NaN));
        }

        [Theory]
        // 2 px left between the margins, less than the 4 px minimum: the rows keep the margins
        // and get only what is left between them.
        [InlineData(24f, 8f, 3f, 4f, 2f, 3f)]
        // Exactly the minimum left.
        [InlineData(24f, 8f, 3f, 2f, 2f, 3f)]
        // Not even the margins fit: the rows touch and give up the margins equally.
        [InlineData(20f, 8f, 3f, 2f, 0f, 2f)]
        [InlineData(18f, 8f, 3f, 2f, 0f, 1f)]
        // Lower than the two rows themselves: still touching (never overlapping), still centred.
        [InlineData(14f, 8f, 3f, 2f, 0f, -1f)]
        public void InkTops_BarTooLow_ShrinksTheGapAndStaysCentred(
            float barHeight, float inkHeight, float margin, float minGap, float expectedGap, float expectedFirst)
        {
            // There is no room to move the rows apart, so the spacing makes no difference.
            foreach (double spacing in Spacings)
            {
                var tops = BarRows.InkTops(barHeight, inkHeight, margin, minGap, spacing);

                Assert.Equal(expectedGap, Gap(tops, inkHeight), Eps);
                Assert.Equal(expectedFirst, tops.First, Eps);
                Assert.Equal(tops.First, SpaceBelow(tops, barHeight, inkHeight), Eps);
            }
        }

        [Theory]
        [InlineData(0.0, 12.6f, 23.0f)]  // 2 px apart, in the middle of the bar
        [InlineData(0.5, 7.8f, 27.8f)]   // the default: 11.6 px apart
        [InlineData(1.0, 3.0f, 32.6f)]   // 3 px below the top, ending 3 px above the bottom (at 41)
        public void InkTops_RealisticBar(double spacing, float expectedFirst, float expectedSecond)
        {
            // A 44 px bar, digits 8.4 px tall, 3 px margins, at least 2 px between the rows.
            var tops = BarRows.InkTops(44f, 8.4f, 3f, 2f, spacing);

            Assert.Equal(expectedFirst, tops.First, Eps);
            Assert.Equal(expectedSecond, tops.Second, Eps);
        }

        // --- Share ---

        [Theory]
        [InlineData(0, 3)]
        [InlineData(1, 1)]
        [InlineData(1, 4)]
        [InlineData(2, 5)]
        [InlineData(7, 3)]
        [InlineData(10, 5)]
        [InlineData(11, 4)]
        [InlineData(37, 12)]
        [InlineData(100, 7)]
        public void Share_AddsUpToExactlyTheExtra(int extra, int count)
        {
            // Otherwise the stretched row would end a pixel or two off the longer one.
            int sum = 0;
            for (int index = 0; index < count; index++)
                sum += BarRows.Share(extra, count, index);

            Assert.Equal(extra, sum);
        }

        [Theory]
        [InlineData(7, 3, new[] { 3, 2, 2 })]
        [InlineData(11, 4, new[] { 3, 3, 3, 2 })]
        [InlineData(2, 5, new[] { 1, 1, 0, 0, 0 })]
        [InlineData(10, 5, new[] { 2, 2, 2, 2, 2 })]
        [InlineData(5, 1, new[] { 5 })]
        public void Share_GivesTheRemainderToTheFirstPlaces(int extra, int count, int[] expected)
        {
            var shares = new int[count];
            for (int index = 0; index < count; index++)
                shares[index] = BarRows.Share(extra, count, index);

            Assert.Equal(expected, shares);
        }

        [Theory]
        [InlineData(0, 3, 0)]    // nothing to share
        [InlineData(-5, 3, 0)]
        [InlineData(5, 0, 0)]    // no places
        [InlineData(5, -2, 0)]
        [InlineData(5, 3, -1)]   // no such place
        [InlineData(5, 3, 3)]
        [InlineData(5, 3, 99)]
        public void Share_IsZeroWithNothingToShareOrNoSuchPlace(int extra, int count, int index)
        {
            Assert.Equal(0, BarRows.Share(extra, count, index));
        }

        private static readonly int[] NoTargets = System.Array.Empty<int>();

        // A row stretched through its bars: only the groups grow, so only they are compared.
        private static int[] BarsRow(int[] bars, int[] dividers, int extra, int[] targets)
        {
            int[] all = BarRows.AlignRow(bars, gapsStretch: false, dividers, extra, targets);
            var groups = new int[bars.Length];
            for (int i = 0; i < groups.Length; i++)
                groups[i] = all[2 * i];
            for (int i = 0; i < groups.Length - 1; i++)
                Assert.Equal(0, all[2 * i + 1]); // the gaps of a row with bars never widen
            return groups;
        }

        [Theory]
        [InlineData(12, new[] { 6, 6 })]
        [InlineData(10, new[] { 6, 4 })]   // per bar 3,3,2,2 — exactly what Share gives
        [InlineData(7, new[] { 4, 3 })]    // per bar 2,2,2,1
        public void AlignRow_Bars_WithoutTargets_IsTheEvenSplit(int extra, int[] expected)
        {
            Assert.Equal(expected, BarsRow(new[] { 2, 2 }, new[] { 180 }, extra, NoTargets));
        }

        [Fact]
        public void AlignRow_Bars_MovesADividerOntoTheOtherRows()
        {
            // "D ... | N ..." under "CPU | GPU | RAM | PWR | FPS": the even split would put the
            // divider at 197, just left of the one between GPU and RAM at 213.
            int[] stretch = BarsRow(new[] { 2, 2 }, new[] { 180 }, 34, new[] { 108, 213, 281, 346 });

            Assert.Equal(new[] { 33, 1 }, stretch);
            Assert.Equal(213, 180 + stretch[0]);
        }

        [Fact]
        public void AlignRow_Bars_PicksTheNearestReachableTarget()
        {
            // Even split: 120. 130 is nearer than 105.
            Assert.Equal(new[] { 30, 10 }, BarsRow(new[] { 2, 2 }, new[] { 100 }, 40, new[] { 105, 130 }));
        }

        [Theory]
        [InlineData(170)]   // left of where the divider already is: a group cannot shrink
        [InlineData(300)]   // further right than all the extra width reaches
        public void AlignRow_Bars_UnreachableTarget_KeepsTheEvenSplit(int target)
        {
            Assert.Equal(new[] { 10, 10 }, BarsRow(new[] { 2, 2 }, new[] { 180 }, 20, new[] { target }));
        }

        [Fact]
        public void AlignRow_Bars_AGroupWithoutBars_DoesNotGrow()
        {
            Assert.Equal(new[] { 10, 0, 10 }, BarsRow(new[] { 2, 0, 2 }, new[] { 100, 150 }, 20, new[] { 110, 160 }));
        }

        [Fact]
        public void AlignRow_Bars_WhatIsLeftAfterADividerIsSplitEvenly()
        {
            // The first divider takes 25 of the 30 to reach its target; the remaining 5 go
            // evenly over the four bars after it (2,1 and 1,1).
            Assert.Equal(new[] { 25, 3, 2 }, BarsRow(new[] { 2, 2, 2 }, new[] { 100, 200 }, 30, new[] { 125 }));
        }

        [Fact]
        public void AlignRow_Numbers_WithoutTargets_IsTheEvenSplit()
        {
            // Two groups with a spring each, and the gap between them: three places.
            Assert.Equal(new[] { 10, 10, 10 },
                BarRows.AlignRow(new[] { 1, 1 }, gapsStretch: true, new[] { 190 }, 30, NoTargets));
        }

        [Theory]
        // A widened gap grows before its divider: 190 + group + gap.
        [InlineData(212, new[] { 12, 10, 8 })]   // right of the even 210: the first group grows
        [InlineData(198, new[] { 0, 8, 22 })]    // left of it: the gap alone, narrower than its share
        [InlineData(192, new[] { 0, 2, 28 })]    // barely right of where it starts
        public void AlignRow_Numbers_MovesTheDividerOntoTheTarget(int target, int[] expected)
        {
            int[] stretch = BarRows.AlignRow(new[] { 1, 1 }, gapsStretch: true, new[] { 190 }, 30, new[] { target });

            Assert.Equal(expected, stretch);
            Assert.Equal(target, 190 + stretch[0] + stretch[1]);
        }

        [Fact]
        public void AlignRow_Text_WidensTheGapTheDividerSitsIn()
        {
            // Five plain-text groups: only the four gaps stretch, 10 each when split evenly,
            // which puts the second divider at 210. The other row's divider is at 212.
            int[] stretch = BarRows.AlignRow(new[] { 0, 0, 0, 0, 0 }, gapsStretch: true,
                new[] { 100, 190, 260, 340 }, 40, new[] { 212 });

            Assert.Equal(new[] { 0, 10, 0, 12, 0, 9, 0, 9, 0 }, stretch);
            Assert.Equal(212, 190 + stretch[1] + stretch[3]);
        }

        [Fact]
        public void AlignRow_Text_ATargetGoesToTheDividerNearestToIt()
        {
            // 112 is nearest to the first divider (110 when even), so the second one, at 210,
            // is not dragged anywhere and what is left is split evenly behind the first.
            int[] stretch = BarRows.AlignRow(new[] { 0, 0, 0, 0, 0 }, gapsStretch: true,
                new[] { 100, 190, 260, 340 }, 40, new[] { 112 });

            Assert.Equal(new[] { 0, 12, 0, 10, 0, 9, 0, 9, 0 }, stretch);
            Assert.Equal(112, 100 + stretch[1]);
        }

        [Theory]
        [InlineData(1, false)]
        [InlineData(13, false)]
        [InlineData(34, true)]
        [InlineData(250, false)]
        [InlineData(250, true)]
        public void AlignRow_AlwaysHandsOutExactlyTheExtra(int extra, bool gapsStretch)
        {
            int[] stretch = BarRows.AlignRow(new[] { 2, 0, 2, 2 }, gapsStretch, new[] { 90, 140, 230 }, extra,
                new[] { 60, 95, 150, 240, 400 });

            int sum = 0;
            foreach (int s in stretch)
            {
                Assert.True(s >= 0);
                sum += s;
            }
            Assert.Equal(extra, sum);
            Assert.Equal(0, stretch[2]); // the group that cannot grow
        }

        [Fact]
        public void AlignRow_NothingToStretch_IsAllZero()
        {
            Assert.Equal(new[] { 0, 0, 0 }, BarRows.AlignRow(new[] { 2, 2 }, false, new[] { 180 }, 0, new[] { 213 }));
            Assert.Equal(new[] { 0, 0, 0 }, BarRows.AlignRow(new[] { 0, 0 }, false, new[] { 180 }, 34, new[] { 213 }));
            Assert.Equal(new[] { 0 }, BarRows.AlignRow(new[] { 0 }, true, NoTargets, 34, NoTargets));
            Assert.Empty(BarRows.AlignRow(NoTargets, true, NoTargets, 34, NoTargets));
        }

        // "CPU | GPU | RAM | PWR | FPS" in plain values over "DSK | NET" as numbers: the rows
        // are nearly the same width, so the stretched one has too little slack to line up.
        private static readonly BarRows.Row TextRow =
            new(new[] { 0, 0, 0, 0, 0 }, GapsStretch: true, new[] { 108, 198, 288, 362 }, Width: 430);
        private static readonly BarRows.Row NumbersRow =
            new(new[] { 1, 1 }, GapsStretch: true, new[] { 260 }, Width: 440);

        [Fact]
        public void AlignRows_WithoutEnoughSlack_GrowsTheBarToLineOnePairUp()
        {
            var (width, first, second) = BarRows.AlignRows(TextRow, NumbersRow, maxGrowth: 64);

            // The cheapest pair: the numbers row's divider moves 28 px right onto the one
            // between RAM and PWR, by growing its gap and the group before it; the bar grows by those 28.
            Assert.Equal(468, width);
            Assert.Equal(new[] { 19, 9, 0 }, second);
            Assert.Equal(288, 260 + second[0] + second[1]);
            // The values row keeps that divider where it is: its extra goes after it.
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 38, 0 }, first);
        }

        [Fact]
        public void AlignRows_SameResultWhicheverRowIsOnTop()
        {
            var (width, first, second) = BarRows.AlignRows(NumbersRow, TextRow, maxGrowth: 64);

            Assert.Equal(468, width);
            Assert.Equal(new[] { 19, 9, 0 }, first);
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 38, 0 }, second);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(27)]   // one pixel short of what the cheapest pair needs
        public void AlignRows_GrowthBeyondTheLimit_LeavesTheEvenSplit(int maxGrowth)
        {
            var (width, first, second) = BarRows.AlignRows(TextRow, NumbersRow, maxGrowth);

            Assert.Equal(440, width);
            Assert.Equal(new[] { 0, 3, 0, 3, 0, 2, 0, 2, 0 }, first);
            Assert.Equal(new[] { 0, 0, 0 }, second);
        }

        [Fact]
        public void AlignRows_AlreadyLinedUpThroughTheSlack_DoesNotGrow()
        {
            // The bars row has slack to spare: its divider reaches 213 without widening the bar.
            var values = new BarRows.Row(new[] { 0, 0, 0, 0, 0 }, GapsStretch: true, new[] { 108, 213, 281, 346 }, Width: 430);
            var bars = new BarRows.Row(new[] { 2, 2 }, GapsStretch: false, new[] { 180 }, Width: 396);

            var (width, first, second) = BarRows.AlignRows(values, bars, maxGrowth: 64);

            Assert.Equal(430, width);
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0 }, first);
            Assert.Equal(new[] { 33, 0, 1 }, second);
        }

        [Fact]
        public void AlignRows_ARowWithoutDividers_IsJustStretched()
        {
            var lone = new BarRows.Row(new[] { 2 }, GapsStretch: false, NoTargets, Width: 100);

            var (width, first, second) = BarRows.AlignRows(TextRow, lone, maxGrowth: 64);

            Assert.Equal(430, width);
            Assert.Equal(new[] { 330 }, second);
            Assert.All(first, s => Assert.Equal(0, s));
        }
    }
}
