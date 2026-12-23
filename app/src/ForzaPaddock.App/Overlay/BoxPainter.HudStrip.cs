using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The one-strip HUD (2026-12-19, the demo's "HUD numa faixa só"): the lap, the time now, the best and the delta (and, when
    /// asked, the race time and the distance left) side by side, each under its small label, with thin lines between. One
    /// painter for the classic look and the card; only the typefaces, the greys and the title differ. What goes where, and
    /// what goes first in a narrow box, is in <see cref="Core.Hud.HudStrip"/>.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The lap's number is this much taller than the times beside it (the demo's 40 px against 28).</summary>
        private const float StripLapShare = 1.35f;
        /// <summary>The lap's total and the "%" beside it, and the air before them, as shares of the times' height.</summary>
        private const float StripSmallShare = 0.72f, StripSmallGap = 0.06f;
        /// <summary>The smallest figures the strip keeps all its cells at, in pixels of their height.</summary>
        private const float StripSmallest = 12f;

        /// <summary>One cell as it is drawn now.</summary>
        private struct StripValue
        {
            public string Tag;
            /// <summary>The label with what it is to ("Delta vs. sessão"), drawn instead of <see cref="Tag"/> where the column has room; null: none.</summary>
            public string? LongTag;
            public string Text;
            /// <summary>The quiet end of the text ("/5", "%").</summary>
            public string Small;
            /// <summary>A text as wide as this one ever gets, so a running clock never moves its neighbours.</summary>
            public string Widest;
            public Color Colour;
            public bool Flagged;
        }

        /// <summary>The cells that fit a box, in one line or two, and how big.</summary>
        private sealed class StripLayout
        {
            public List<HudStripCell> Cells = null!;
            public StripValue[] Values = null!;
            /// <summary>The columns' widths: per pixel of the figures' height, and their labels' least.</summary>
            public float[] Units = null!, Labels = null!;
            public int Lines = 1;
            /// <summary>The figures' height, and the tallest the box's height allows.</summary>
            public float Cap, Most;
            public float Tag, Gap;

            public float Column(int i) => Math.Max(Units[i] * Cap, Labels[i]);
            /// <summary>A cell's height: its label, the air under it and the lap's figures.</summary>
            public float Content => Tag * StripTagRoom + Cap * StripLapShare;
        }

        /// <summary>The label's capitals and the air under them, as a share of its size.</summary>
        private const float StripTagRoom = CardTagCap + 0.7f;

        /// <summary>
        /// Draws the strip. A box too small lets go of the title, then of the cells one by one, the best before the delta; one
        /// nearly as tall as wide takes two lines.
        /// </summary>
        private static void HudStrip(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            var side = _cards ? CardSide(r) : pad + 2f;
            var left = r.Left + side;
            var room = r.Width - side * 2f;
            var floor = r.Bottom - pad * 0.95f;
            var asked = Core.Hud.HudStrip.Cells(Options, f.Hud);

            // With the title; without it when that makes small figures much bigger or keeps a cell more.
            // Under the title as Title() draws it (2026-12-21: from 10 px, at the box's text size; UnderTitle).
            var top = _cards ? CardTop(r) : UnderTitle(r);
            var plan = StripPlan(g, f, asked, room, floor - top);
            var titled = true;
            if (plan.Cap < 20f)
            {
                var bare = r.Top + pad * 0.8f;
                var without = StripPlan(g, f, asked, room, floor - bare);
                if (without.Cells.Count > plan.Cells.Count || (without.Cells.Count == plan.Cells.Count && without.Cap > plan.Cap * 1.15f))
                {
                    plan = without;
                    top = bare;
                    titled = false;
                }
            }
            if (titled) Title(g, r, T.Get("card.HudStrip"));

            var columns = plan.Units.Length;
            var lineH = (floor - top) / plan.Lines;
            // What the columns do not need goes to all of them alike.
            var spare = room - plan.Gap * (columns - 1);
            for (var i = 0; i < columns; i++) spare -= plan.Column(i);
            spare = Math.Max(0f, spare) / columns;
            using (var pen = new Pen(_cards ? CardLine : Border, 1f))
                for (var line = 0; line < plan.Lines; line++)
                {
                    var y = top + line * lineH;
                    if (line > 0) g.DrawLine(pen, left, (float)Math.Round(y), left + room, (float)Math.Round(y));
                    var start = y + Math.Max(0f, lineH - plan.Content) / 2f;
                    var x = left;
                    for (var i = 0; i < columns && line * columns + i < plan.Values.Length; i++)
                    {
                        if (i > 0)
                        {
                            var between = (float)Math.Round(x - plan.Gap / 2f);
                            g.DrawLine(pen, between, start, between, start + plan.Content);
                        }
                        var n = line * columns + i;
                        StripCell(g, plan.Values[n], plan.Cells[n], x, start, plan, plan.Column(i) + spare);
                        x += plan.Column(i) + spare + plan.Gap;
                    }
                }
        }

        /// <summary>The most cells that can be read in a room, in one line or two.</summary>
        private static StripLayout StripPlan(Graphics g, Frame f, List<HudStripCell> cells, float room, float height)
        {
            while (true)
            {
                var plan = StripMeasure(g, f, cells, room, height, 1);
                // Two lines only where they make the figures clearly bigger: a box nearly as tall as wide.
                if (cells.Count > 2 && height > 120f)
                {
                    var two = StripMeasure(g, f, cells, room, height, 2);
                    if (two.Cap > plan.Cap * 1.3f) plan = two;
                }
                if (plan.Cap >= Math.Min(StripSmallest, plan.Most)) return plan;
                var fewer = Core.Hud.HudStrip.Fewer(cells);
                if (fewer == null) return plan;
                cells = fewer;
            }
        }

        private static StripLayout StripMeasure(Graphics g, Frame f, List<HudStripCell> cells, float room, float height, int lines)
        {
            var lineH = height / lines;
            var columns = (cells.Count + lines - 1) / lines;
            var tag = Math.Max(MinWords, SoftCap(lineH * 0.18f, 12f));
            var plan = new StripLayout
            {
                Cells = cells, Lines = lines, Tag = tag,
                Gap = Math.Max(10f, Math.Min(28f, lineH * 0.3f)),
                // Under the label, with the lap taller than the rest; never over half the line, so the strip keeps its air.
                Most = Math.Max(5f, Math.Min(64f, Math.Min(lineH * 0.5f, (lineH * (lines > 1 ? 0.76f : 0.9f) - tag * StripTagRoom) / StripLapShare))),
                Values = new StripValue[cells.Count], Units = new float[columns], Labels = new float[columns],
            };
            const float at = 100f;
            var face = DisplayFace;
            for (var i = 0; i < cells.Count; i++)
            {
                var v = StripValueOf(cells[i], f);
                plan.Values[i] = v;
                // The "!" of a flagged lap stands beside the label, in room kept for it.
                var label = StripTagWidth(g, v.Tag, tag) + (cells[i] == HudStripCell.Now && Options.timesFlag ? tag * 1.6f : 0f);
                var unit = cells[i] != HudStripCell.Lap ? OutlineWidth(face, v.Widest, at, 0f, true, 1f) / at
                    : OutlineWidth(BigFace(at), v.Text, at, 0f, false, 1f) / at * StripLapShare + StripSmallGap + OutlineWidth(face, v.Small, at, 0f, false, 1f) / at * StripSmallShare;
                plan.Units[i % columns] = Math.Max(plan.Units[i % columns], unit);
                plan.Labels[i % columns] = Math.Max(plan.Labels[i % columns], label);
            }
            plan.Cap = Core.Hud.HudStrip.Fit(plan.Units, plan.Labels, room, plan.Gap, plan.Most);
            return plan;
        }

        /// <summary>What a cell says now. The times' decimals, flags and the sprint's target are the times box's options; the delta's reference, decimals and colours the delta bar's.</summary>
        private static StripValue StripValueOf(HudStripCell cell, Frame f)
        {
            var hud = f.Hud;
            var sprint = hud.Circuit == false;
            var muted = _cards ? CardMuted : Muted;
            var v = new StripValue { Small = "", Colour = _cards ? CardText : Text, Widest = "" };
            switch (cell)
            {
                case HudStripCell.Lap:
                    // The game counts laps only on circuits; a sprint, or a route not known yet, shows its progress.
                    var counting = !hud.InEvent || hud.Circuit == true;
                    v.Tag = T.Get(counting ? "strip.lap" : "strip.progress");
                    if (!hud.InEvent)
                    {
                        v.Text = DeltaText.None;
                        v.Colour = muted;
                    }
                    else if (counting)
                    {
                        v.Text = hud.Lap.ToString(CultureInfo.InvariantCulture);
                        // "2/–" while the total is not known, as the laps box writes it (2026-12-21 sweep, T17).
                        v.Small = "/" + (hud.TotalLaps.HasValue ? hud.TotalLaps.Value.ToString(CultureInfo.InvariantCulture) : DeltaText.None);
                    }
                    else
                    {
                        v.Text = Percent(hud.Progress).ToString(CultureInfo.InvariantCulture);
                        v.Small = "%";
                    }
                    break;
                case HudStripCell.Now:
                    // "Volta atual" as on the minimap; in a sprint "Tempo", the minimap's and the Times box's word for the run's
                    // clock (the review of the 2026-12-21 sweep, T16: it said "Atual").
                    v.Tag = T.Get(sprint ? "hud.times.total" : "strip.now");
                    StripTime(ref v, !hud.InEvent ? (float?)null : sprint ? hud.RaceTime : hud.LapTime);
                    v.Flagged = hud.InEvent && Options.timesFlag && Flagged(hud.LapRewound, hud.LapHit);
                    break;
                case HudStripCell.Best:
                    v.Tag = T.Get(sprint ? "hud.times.target" : "hud.times.best");
                    StripTime(ref v, sprint ? hud.Target : hud.EventBest);
                    v.Colour = muted;
                    break;
                case HudStripCell.Total:
                    v.Tag = T.Get("hud.times.total");
                    StripTime(ref v, hud.InEvent ? hud.RaceTime : (float?)null);
                    break;
                case HudStripCell.Left:
                    v.Tag = T.Get("hud.left");
                    v.Widest = ShownUnits.InMiles ? "88.8 mi" : "88.8 km";
                    // The empty mark in the main colour: the slot the player chose, with no value yet (2026-12-21 sweep).
                    v.Text = DeltaText.None;
                    if (hud.InEvent && hud.RemainingMetres.HasValue) v.Text = Distance(hud.RemainingMetres.Value);
                    break;
                default:
                    // The main delta (2026-12-21 sweep, T1/T7): the number the delta bar draws biggest, in its decimals and
                    // colours, and the reference it is to beside the label where the column has room.
                    var look = DeltaLook;
                    var rule = DeltaMainRule.Of(look);
                    var main = Core.Hud.HudStrip.Gap(f.Delta, rule);
                    var gap = main?.Delta ?? float.NaN;
                    v.Tag = T.Get("card.Delta");
                    // All the bar's decimals, so the strip reads exactly the bar's big number (the review of the 2026-12-21 sweep:
                    // "+44.43" beside the bar's "+44.433"); the column is laid out for two figures before the point, and only a
                    // gap of 100 s or more drops decimals to keep within it (HudStrip.GapDecimals).
                    v.Widest = DeltaText.Gap(-88.888f, rule.Decimals, T.Culture);
                    if (main == null || float.IsNaN(gap) || float.IsInfinity(gap))
                    {
                        v.Text = DeltaText.None;
                        break;
                    }
                    v.LongTag = v.Tag + " " + T.Get(DeltaMainRule.TagKey(main.Reference)) + (main.Gap.Mark != ForzaPaddock.Core.Telemetry.ConditionMark.None ? " !" : "");
                    var places = Math.Abs(gap) >= 99.95f ? Core.Hud.HudStrip.GapDecimals(gap, rule.Decimals) : rule.Decimals;
                    v.Text = DeltaText.Gap(gap, places, T.Culture);
                    if (!DeltaText.IsZero(gap, places)) v.Colour = SpeedoPainter.ColourOf(gap < 0f ? look.fasterColour : look.slowerColour);
                    break;
            }
            return v;
        }

        /// <summary>A cell's time, or the dashes of one that does not exist yet; from ten minutes on it takes a figure more.</summary>
        private static void StripTime(ref StripValue v, float? seconds)
        {
            var decimals = Options.timesDecimals;
            v.Text = seconds.HasValue ? HudClock(seconds.Value, decimals, false) : HudDashes(decimals, false);
            v.Widest = HudClock(seconds >= 599.9f ? 5328.888f : 528.888f, decimals, false);
        }

        /// <summary>The label's size in the classic look, whose letters are narrower than the card's capitals.</summary>
        private static Font StripTagFont(float size) => FontOf(size * 1.15f, false);

        private static float StripTagWidth(Graphics g, string tag, float size) =>
            _cards ? CardTagWidth(g, tag, size) : g.MeasureString(tag, StripTagFont(size), PointF.Empty, StringFormat.GenericTypographic).Width;

        private static void StripCell(Graphics g, StripValue v, HudStripCell cell, float x, float top, StripLayout plan, float width)
        {
            var baseline = top + plan.Tag * CardTagCap;
            if (v.LongTag != null && StripTagWidth(g, v.LongTag, plan.Tag) <= width) v.Tag = v.LongTag;
            if (_cards) CardTag(g, v.Tag, plan.Tag, CardMuted, x, baseline);
            else OnBaseline(g, v.Tag, StripTagFont(plan.Tag), Muted, x, baseline);
            if (v.Flagged)
            {
                var chip = plan.Tag * 1.15f;
                FlagChip(g, new RectangleF(x + StripTagWidth(g, v.Tag, plan.Tag) + plan.Tag * 0.45f, baseline - (plan.Tag * CardTagCap + chip) / 2f, chip, chip), Warn,
                         Color.FromArgb(0x16, 0x15, 0x14), 0f, _cards ? chip * 0.22f : 2f);
            }
            var bottom = top + plan.Content;
            if (cell != HudStripCell.Lap)
            {
                Figures(g, DisplayFace, v.Text, plan.Cap, v.Colour, x, bottom);
                return;
            }
            var cap = plan.Cap * StripLapShare;
            var big = BigFace(cap);
            x += BigNumber(g, big, v.Text, cap, v.Colour, x, bottom) + plan.Cap * StripSmallGap;
            Figures(g, DisplayFace, v.Small, plan.Cap * StripSmallShare, _cards ? CardMuted : Muted, x, bottom, tabular: false);
        }
    }
}
