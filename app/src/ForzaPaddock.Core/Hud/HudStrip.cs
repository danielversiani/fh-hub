using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Hud
{
    /// <summary>What the one-strip HUD can show side by side, in its order on the strip.</summary>
    public enum HudStripCell
    {
        /// <summary>The lap ("3/5"), or how much of a sprint is done ("47%").</summary>
        Lap,
        /// <summary>The time running now: the lap's, or the whole run's in a sprint.</summary>
        Now,
        /// <summary>This event's best lap; in a sprint, which has none, the target the times box's option names.</summary>
        Best,
        /// <summary>The main delta (<see cref="DeltaMainRule"/>): the gap the delta bar draws biggest.</summary>
        Delta,
        /// <summary>The race clock.</summary>
        Total,
        /// <summary>The distance left.</summary>
        Left,
    }

    /// <summary>
    /// The one-strip HUD (2026-12-19, after the owner's approved demo, "HUD numa faixa só"): which cells it shows, which go
    /// first when the box is narrow, and how big its figures can be. No drawing here.
    /// </summary>
    public static class HudStrip
    {
        /// <summary>The cells asked for that this event has, in their order.</summary>
        public static List<HudStripCell> Cells(BoxOptions options, HudReading hud)
        {
            var sprint = hud.Circuit == false;
            var cells = new List<HudStripCell>(6) { HudStripCell.Lap, HudStripCell.Now };
            // A sprint is one run: nothing is its best lap, so the target takes the place, unless there is none chosen.
            if (options.stripBest && !(sprint && options.TimesTarget == HudTarget.None)) cells.Add(HudStripCell.Best);
            if (options.stripDelta) cells.Add(HudStripCell.Delta);
            // In a sprint the time now is the race clock already.
            if (options.stripTotal && !sprint) cells.Add(HudStripCell.Total);
            if (options.stripLeft) cells.Add(HudStripCell.Left);
            return cells;
        }

        /// <summary>The order the cells leave a box too narrow for them all; the lap and the time now never do.</summary>
        private static readonly HudStripCell[] Leaving = { HudStripCell.Left, HudStripCell.Total, HudStripCell.Best, HudStripCell.Delta };

        /// <summary>The cells without the next one to leave; null when only the lap and the time now are left.</summary>
        public static List<HudStripCell>? Fewer(List<HudStripCell> cells)
        {
            foreach (var cell in Leaving)
            {
                if (!cells.Contains(cell)) continue;
                var fewer = new List<HudStripCell>(cells);
                fewer.Remove(cell);
                return fewer;
            }
            return null;
        }

        /// <summary>
        /// The gap shown: the main delta, the one the delta bar draws biggest (2026-12-21 sweep, T1/T7: before, the strip took the
        /// upper reference first and the classic bar's big number was the session best's).
        /// </summary>
        public static MainGap? Gap(DeltaState state, DeltaMainRule rule) => rule.Pick(state);

        /// <summary>
        /// A delta's decimals in a cell of fixed width (the speedometers; the strip only from 100 s on): the delta bar's, one fewer
        /// from 10 s and two from 100 s on, so the number keeps its width. The bar itself, which has room, keeps them all.
        /// </summary>
        public static int GapDecimals(float gap, int decimals)
        {
            var size = Math.Abs(gap);
            var spare = size >= 99.95f ? 2 : size >= 9.995f ? 1 : 0;
            return Math.Max(0, decimals - spare);
        }

        /// <summary>
        /// The biggest height of the figures, up to <paramref name="most"/>, at which the cells fit the room side by side: cell
        /// i takes <paramref name="units"/>[i] times the height, and never less than its label, <paramref name="labels"/>[i].
        /// 0 when not even the labels fit.
        /// </summary>
        public static float Fit(float[] units, float[] labels, float room, float gap, float most)
        {
            float Width(float cap)
            {
                var width = gap * Math.Max(0, units.Length - 1);
                for (var i = 0; i < units.Length; i++) width += Math.Max(units[i] * cap, labels[i]);
                return width;
            }
            if (most <= 0f || Width(0f) > room) return 0f;
            if (Width(most) <= room) return most;
            float low = 0f, high = most;
            for (var i = 0; i < 16; i++)
            {
                var middle = (low + high) / 2f;
                if (Width(middle) <= room) low = middle;
                else high = middle;
            }
            return low;
        }
    }
}
