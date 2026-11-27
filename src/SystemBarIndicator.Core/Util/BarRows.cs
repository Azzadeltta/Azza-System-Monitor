using System;
using System.Collections.Generic;

namespace SystemBarIndicator.Util
{
    /// <summary>
    /// Layout arithmetic for the bar's optional second row (drawn by the app's DrawBar): where
    /// the two rows sit vertically, and how a shorter row is stretched to the width of the
    /// longer one.
    /// </summary>
    public static class BarRows
    {
        /// <summary>
        /// Snapping (1.1.0): the user sets every tile's width by hand, and two dividers - one
        /// in each row - that end up NEARLY under one another are meant to be exactly so.
        /// Given the divider positions of both rows (left to right), returns how much the
        /// tile BEFORE each divider must grow for every such pair to share one x. Walking
        /// from the left, a pair no further apart than <paramref name="tolerance"/> is closed
        /// by growing the row whose divider lags behind; that moves the rest of that row, which
        /// is carried along. Nothing ever shrinks, and dividers further apart are left alone.
        /// </summary>
        public static (int[] First, int[] Second) SnapDividers(IReadOnlyList<int> first, IReadOnlyList<int> second, int tolerance)
        {
            var growFirst = new int[first.Count];
            var growSecond = new int[second.Count];
            if (tolerance <= 0)
                return (growFirst, growSecond);

            int i = 0, j = 0, shiftFirst = 0, shiftSecond = 0;
            while (i < first.Count && j < second.Count)
            {
                int a = first[i] + shiftFirst, b = second[j] + shiftSecond;
                int gap = a - b;
                if (Math.Abs(gap) <= tolerance)
                {
                    if (gap > 0)
                    {
                        growSecond[j] = gap;
                        shiftSecond += gap;
                    }
                    else if (gap < 0)
                    {
                        growFirst[i] = -gap;
                        shiftFirst -= gap;
                    }
                    i++;
                    j++;
                }
                else if (a < b)
                {
                    i++;
                }
                else
                {
                    j++;
                }
            }
            return (growFirst, growSecond);
        }

        /// <summary>
        /// The top of each row's text — its digits and capitals (the ink), not the taller line
        /// box around them — in a bar <paramref name="barHeight"/> high. The pair is centred, and
        /// <paramref name="spacing"/> (0..1) moves the rows apart: at 0 they are
        /// <paramref name="minGap"/> apart, at 1 they sit against the bar's top and bottom
        /// edges, <paramref name="margin"/> inside them. In a bar too low for even that, the rows
        /// stay centred and as close as they must (touching at worst).
        /// </summary>
        public static (float First, float Second) InkTops(
            float barHeight, float inkHeight, float margin, float minGap, double spacing)
        {
            float maxGap = barHeight - 2f * inkHeight - 2f * margin;
            float t = double.IsNaN(spacing) ? 0.5f : (float)Math.Clamp(spacing, 0.0, 1.0);
            float gap = maxGap <= minGap
                ? Math.Max(maxGap, 0f)
                : minGap + (maxGap - minGap) * t;
            float top = (barHeight - (2f * inkHeight + gap)) / 2f;
            return (top, top + inkHeight + gap);
        }

        /// <summary>
        /// The share of <paramref name="extra"/> pixels that place <paramref name="index"/> of
        /// <paramref name="count"/> gets: an even split, the remainder one pixel each to the
        /// first places. The shares always add up to exactly <paramref name="extra"/>, so a
        /// stretched row ends on the very pixel the longer row does. 0 when there is nothing to
        /// share or no such place.
        /// </summary>
        public static int Share(int extra, int count, int index)
        {
            if (extra <= 0 || count <= 0 || index < 0 || index >= count)
                return 0;
            int share = extra / count;
            return index < extra % count ? share + 1 : share;
        }

        /// <summary>
        /// How a shorter row's <paramref name="extra"/> pixels are split so that its dividers
        /// line up with the other row's, instead of landing just beside them.
        ///
        /// The row is groups with a gap (holding a divider) between each two.
        /// <paramref name="weights"/> says how much each group can grow — its number of
        /// stretchable places (bars, or the spring between two numbers); 0 = it cannot.
        /// <paramref name="gapsStretch"/> says whether the gaps between groups widen too (a row
        /// without bars). A widened gap grows BEFORE its divider only: whatever follows a
        /// divider starts the same distance after it in both rows, so two dividers on one x
        /// also put the two labels after them on one x — centred in its gap, the divider
        /// lined up but the label behind it did not.
        /// <paramref name="dividers"/> is the x of each divider measured without any stretch,
        /// <paramref name="targets"/> the other row's divider positions.
        ///
        /// The start is the even split (<see cref="Share"/> per place). Each target is then
        /// offered to the one divider that the even split puts nearest to it; left to right, a
        /// divider moves onto the nearest target offered to it that it can reach — by growing
        /// the group before it, or, when that group cannot grow, the gap it sits in. Nothing
        /// ever shrinks, nothing takes more than is left, and whatever is left after a divider
        /// is again split evenly over the places after it. A divider with no reachable target
        /// keeps its even-split place.
        ///
        /// The result alternates group, gap, group, … (2 × groups − 1 entries) and always adds
        /// up to exactly <paramref name="extra"/> when anything can stretch at all, so the row
        /// still ends on the same pixel as the other one. Without targets it is the even split.
        /// </summary>
        /// <param name="onlyDivider">
        /// When 0 or more: every target is offered to this divider alone, and nothing before
        /// it stretches (so it starts from its unstretched place). Used by
        /// <see cref="AlignRows"/> to put one chosen divider on one chosen position.
        /// </param>
        public static int[] AlignRow(IReadOnlyList<int> weights, bool gapsStretch, IReadOnlyList<int> dividers,
            int extra, IReadOnlyList<int> targets, int onlyDivider = -1)
        {
            ArgumentNullException.ThrowIfNull(weights);
            ArgumentNullException.ThrowIfNull(dividers);
            ArgumentNullException.ThrowIfNull(targets);

            int groups = weights.Count;
            var stretch = new int[Math.Max(2 * groups - 1, 0)];
            if (groups == 0 || extra <= 0)
                return stretch;

            int gapWeight = gapsStretch ? 1 : 0;
            int total = gapWeight * (groups - 1);
            for (int i = 0; i < groups; i++)
                total += Math.Max(weights[i], 0);
            if (total == 0)
                return stretch; // nothing can stretch

            int dividerCount = Math.Min(dividers.Count, groups - 1);

            // Where the plain even split puts each divider — only to decide which divider a
            // target belongs to, so that a far divider does not grab the target of a near one.
            var evenAt = new int[dividerCount];
            {
                int place = 0;
                int before = 0;
                for (int i = 0; i < dividerCount; i++)
                {
                    for (int k = Math.Max(weights[i], 0); k > 0; k--)
                        before += Share(extra, total, place++);
                    int gap = gapWeight > 0 ? Share(extra, total, place++) : 0;
                    evenAt[i] = dividers[i] + before + gap;
                    before += gap;
                }
            }
            var owner = new int[targets.Count];
            for (int t = 0; t < targets.Count; t++)
            {
                owner[t] = onlyDivider >= 0 ? onlyDivider : -1;
                int nearest = int.MaxValue;
                for (int i = 0; onlyDivider < 0 && i < dividerCount; i++)
                {
                    int distance = Math.Abs(evenAt[i] - targets[t]);
                    if (distance < nearest)
                    {
                        nearest = distance;
                        owner[t] = i;
                    }
                }
            }

            int given = 0;          // pixels handed out so far
            int placesLeft = total; // stretchable places from this group on
            for (int i = 0; i < groups; i++)
            {
                int own = Math.Max(weights[i], 0);
                int gapPlaces = i < groups - 1 ? gapWeight : 0;
                int left = extra - given;

                // The even split of what is left, over the places that are left.
                int groupShare = 0;
                for (int k = 0; k < own; k++)
                    groupShare += Share(left, placesLeft, k);
                int gapShare = gapPlaces > 0 ? Share(left, placesLeft, own) : 0;
                int later = placesLeft - own - gapPlaces;

                // Before the one chosen divider nothing stretches (see onlyDivider).
                if (onlyDivider >= 0 && i < onlyDivider)
                {
                    groupShare = 0;
                    gapShare = 0;
                }
                else if (i < dividerCount && own + gapPlaces > 0)
                {
                    int evenGap = gapShare;
                    int unstretched = dividers[i] + given;
                    int evenPosition = unstretched + groupShare + gapShare;
                    int nearest = int.MaxValue;
                    for (int t = 0; t < targets.Count; t++)
                    {
                        if (owner[t] != i)
                            continue;
                        int need = targets[t] - unstretched; // how far right the divider must go
                        if (need < 0)
                            continue;                        // nothing can shrink

                        int gapPart, groupPart;
                        if (own > 0)
                        {
                            // The gap keeps its even share where that fits; the group takes
                            // the rest of the way.
                            gapPart = Math.Min(evenGap, need);
                            groupPart = need - gapPart;
                        }
                        else
                        {
                            // Only the gap can widen; the divider sits at its end.
                            gapPart = need;
                            groupPart = 0;
                        }
                        if (groupPart + gapPart > left)
                            continue;                        // more than there is
                        // With nothing stretchable after it, this group and gap must take
                        // exactly what is left, or the row would end short.
                        if (later == 0 && groupPart + gapPart != left)
                            continue;

                        int distance = Math.Abs(targets[t] - evenPosition);
                        if (distance < nearest)
                        {
                            nearest = distance;
                            groupShare = groupPart;
                            gapShare = gapPart;
                        }
                    }
                }

                stretch[2 * i] = groupShare;
                if (i < groups - 1)
                    stretch[2 * i + 1] = gapShare;
                given += groupShare + gapShare;
                placesLeft = later;
            }
            return stretch;
        }

        /// <summary>
        /// One row as <see cref="AlignRows"/> sees it: what <see cref="AlignRow"/> needs, plus
        /// the row's width without any stretch.
        /// </summary>
        public readonly record struct Row(IReadOnlyList<int> Weights, bool GapsStretch, IReadOnlyList<int> Dividers, int Width);

        /// <summary>
        /// The width of a two-row bar and each row's stretch (as <see cref="AlignRow"/> returns
        /// it), with a divider of one row on a divider of the other wherever that is possible.
        ///
        /// First the bar is as wide as the wider row and the other row is stretched into it,
        /// its dividers moved onto the wider row's where the slack reaches. If that leaves no
        /// two dividers on one x — two rows of nearly the same width have little slack — the
        /// bar may grow, by at most <paramref name="maxGrowth"/> pixels: of all pairs of one
        /// divider from each row, the one that needs the narrowest bar (then the smallest move)
        /// is put on the right-hand one of its two positions, the growth going after those
        /// dividers in both rows. Too far apart for that, the rows stay as the first step left
        /// them.
        /// </summary>
        public static (int Width, int[] First, int[] Second) AlignRows(Row first, Row second, int maxGrowth)
        {
            int width = Math.Max(first.Width, second.Width);
            int[] stretch1 = AlignRow(first.Weights, first.GapsStretch, first.Dividers, width - first.Width, second.Dividers);
            int[] stretch2 = AlignRow(second.Weights, second.GapsStretch, second.Dividers, width - second.Width, first.Dividers);

            int count1 = Math.Min(first.Dividers.Count, first.Weights.Count - 1);
            int count2 = Math.Min(second.Dividers.Count, second.Weights.Count - 1);
            if (maxGrowth <= 0 || count1 <= 0 || count2 <= 0)
                return (width, stretch1, stretch2);

            for (int i = 0; i < count1; i++)
            {
                for (int j = 0; j < count2; j++)
                {
                    if (DividerAt(first, stretch1, i) == DividerAt(second, stretch2, j))
                        return (width, stretch1, stretch2); // already lined up somewhere
                }
            }

            int bestWidth = int.MaxValue;
            int bestMove = int.MaxValue;
            int[]? best1 = null;
            int[]? best2 = null;
            for (int i = 0; i < count1; i++)
            {
                for (int j = 0; j < count2; j++)
                {
                    int x = Math.Max(first.Dividers[i], second.Dividers[j]);
                    int move1 = x - first.Dividers[i];
                    int move2 = x - second.Dividers[j];
                    int cost1 = MoveCost(first, i, move1);
                    int cost2 = MoveCost(second, j, move2);
                    if (cost1 < 0 || cost2 < 0)
                        continue; // that divider cannot move at all

                    int needed = Math.Max(width, Math.Max(first.Width + cost1, second.Width + cost2));
                    int move = move1 + move2;
                    if (needed - width > maxGrowth ||
                        needed > bestWidth || (needed == bestWidth && move >= bestMove))
                    {
                        continue;
                    }

                    var target = new[] { x };
                    int[] try1 = AlignRow(first.Weights, first.GapsStretch, first.Dividers, needed - first.Width, target, i);
                    int[] try2 = AlignRow(second.Weights, second.GapsStretch, second.Dividers, needed - second.Width, target, j);
                    // Both dividers really on x, and both rows really filling the new width.
                    if (DividerAt(first, try1, i) != x || DividerAt(second, try2, j) != x ||
                        Sum(try1) != needed - first.Width || Sum(try2) != needed - second.Width)
                    {
                        continue;
                    }

                    bestWidth = needed;
                    bestMove = move;
                    best1 = try1;
                    best2 = try2;
                }
            }

            return best1 != null && best2 != null ? (bestWidth, best1, best2) : (width, stretch1, stretch2);
        }

        // Where divider 'index' ends up: its unstretched x, plus everything stretched before
        // its gap, plus what its own gap was widened by (the gap grows before the divider).
        private static int DividerAt(Row row, int[] stretch, int index)
        {
            int x = row.Dividers[index];
            for (int e = 0; e < 2 * index + 1; e++)
                x += stretch[e];
            return x + stretch[2 * index + 1];
        }

        // The pixels a row must be stretched by to move one divider 'move' to the right: that
        // many when the group before it can grow or its gap can widen, -1 when neither can.
        private static int MoveCost(Row row, int index, int move)
        {
            if (move == 0)
                return 0;
            if (Math.Max(row.Weights[index], 0) > 0)
                return move;
            return row.GapsStretch ? move : -1;
        }

        private static int Sum(int[] values)
        {
            int sum = 0;
            foreach (int value in values)
                sum += value;
            return sum;
        }
    }
}
