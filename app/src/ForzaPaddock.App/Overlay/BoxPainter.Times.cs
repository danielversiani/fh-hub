using System;
using System.Drawing;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The times box (the owner's request of 2026-12-10): the game's timing rows, each one an option —
    /// the target (the chosen reference's lap), this lap, the last one (the game has no such row), this
    /// event's best and the race clock. A sprint has only the target and the clock, as in the game. A lap
    /// with a rewind, or since 2026-12-15 with a wall or car hit at least as big as the box's option asks
    /// (estimated: <see cref="HitJudge"/>), gets one "!" before its time, as the game flags a lap; Auto Drive,
    /// which the game also flags, does not show in the telemetry.
    /// </summary>
    internal static partial class BoxPainter
    {
        private enum HudRow { Target, Lap, Last, Best, Total }

        private static readonly HudRow[] HudRows = { HudRow.Target, HudRow.Lap, HudRow.Last, HudRow.Best, HudRow.Total };

        /// <summary>The row is asked for (it takes its room even when this moment has no value for it).</summary>
        private static bool Asked(HudRow row)
        {
            var o = Options;
            switch (row)
            {
                case HudRow.Target: return o.timesRowTarget && o.TimesTarget != HudTarget.None;
                case HudRow.Lap: return o.timesRowLap;
                case HudRow.Last: return o.timesRowLast;
                case HudRow.Best: return o.timesRowBest;
                default: return o.timesRowTotal;
            }
        }

        /// <summary>The row shows now: asked for, and not a lap's row in a sprint (one run, no laps).</summary>
        private static bool Shows(HudRow row, HudReading hud) =>
            Asked(row) && !(hud.Circuit == false && (row == HudRow.Lap || row == HudRow.Last || row == HudRow.Best));

        /// <summary>A row's time (null: none yet), whether it is flagged (a rewind or a hit), and whether it is this event's best.</summary>
        private static float? RowValue(HudRow row, HudReading hud, out bool flagged, out bool best)
        {
            flagged = false;
            best = false;
            float? value;
            switch (row)
            {
                case HudRow.Target:
                    value = hud.Target;
                    break;
                case HudRow.Lap:
                    value = hud.InEvent ? hud.LapTime : (float?)null;
                    flagged = Flagged(hud.LapRewound, hud.LapHit);
                    break;
                case HudRow.Last:
                    value = hud.LastLap;
                    flagged = Flagged(hud.LastRewound, hud.LastHit);
                    best = hud.LastWasEventBest;
                    break;
                case HudRow.Best:
                    value = hud.EventBest;
                    flagged = Flagged(hud.EventBestRewound, hud.EventBestHit);
                    break;
                default:
                    value = hud.InEvent ? hud.RaceTime : (float?)null;
                    break;
            }
            flagged = flagged && value.HasValue && Options.timesFlag;
            return value;
        }

        /// <summary>One mark for a lap, like the game's: a rewind, or a hit from the size the box's option asks (when hits count).</summary>
        private static bool Flagged(bool rewound, HitSize hit) =>
            rewound || (hit != HitSize.None && Options.timesHits && HitJudge.Flags(hit, Options.TimesHitMin));

        private static string RowLabel(HudRow row) => T.Get("hud.times." + (row == HudRow.Total ? "total" : row.ToString().ToLowerInvariant()));

        /// <summary>How many rows are asked for, and how many of them show now.</summary>
        private static int TimesRows(HudReading hud, out int shown)
        {
            var asked = 0;
            shown = 0;
            foreach (var row in HudRows)
            {
                if (!Asked(row)) continue;
                asked++;
                if (Shows(row, hud)) shown++;
            }
            return asked;
        }

        /// <summary>
        /// How tall the times box's background is: the whole box, but in a sprint (known as one), which shows fewer rows, only
        /// as far down as its rows go (one row's room for the "–" when none of the rows asked for shows). The rows keep the size
        /// and place the rows asked for give them, as in a circuit, so the box never grows nor jumps: the owner, 2026-12-20,
        /// saw a sprint's times grow giant ("a caixa ... se redimensiona e fica gigante"). The top-left corner stays where the
        /// player put it; under the rows the game shows through. The kind is known for the whole event once found. While the
        /// boxes are placed, the whole box: the player sees its full size, and a click on its lower part still takes it (a
        /// see-through pixel lets the click through to the game).
        /// </summary>
        private static float TimesHeight(Rectangle r, HudReading hud)
        {
            var asked = TimesRows(hud, out var shown);
            if (Editing || asked == 0 || hud.Circuit != false || shown == asked) return r.Height;
            var rows = Math.Max(1, shown);
            float bottom;
            if (_cards)
            {
                CardTimesRows(r, asked, out var top, out var rowH, out _, out var margin);
                bottom = top + rows * rowH + margin;
            }
            else
            {
                var pad = Pad(r);
                bottom = r.Top + pad + rows * (r.Height - pad) / asked;
            }
            return Math.Min(r.Height, (float)Math.Ceiling(bottom - r.Top));
        }

        /// <summary>The times box in the app's look: a quiet label on the left, the time on the right, thin lines between the rows.</summary>
        private static void Times(Graphics g, Rectangle r, Frame f)
        {
            var hud = f.Hud;
            var pad = Pad(r);
            var asked = TimesRows(hud, out var shown);
            var face = DisplayFace;
            var decimals = Options.timesDecimals;
            if (asked == 0)
            {
                DrawCentered(g, "–", FontOf(Math.Max(8f, r.Height * 0.2f), false), Muted, r);
                return;
            }
            // Every row asked for has its share of the height, in a sprint too: the rows a sprint shows keep the size and the
            // place from the top they have in a circuit, and the box's background ends under them (TimesHeight). Before
            // 2026-12-20 a sprint's rows shared the whole height and spread out (as a card, they grew giant).
            var top = r.Top + pad * 0.5f;
            var rowH = (r.Height - pad) / asked;
            var left = r.Left + pad;
            var right = r.Right - pad;
            var label = FontOf(Math.Max(7f, Math.Min(18f, rowH * 0.36f)), false);
            var cap = Math.Max(6f, rowH * 0.46f);
            if (shown == 0)
            {
                // A sprint with only the laps' rows asked for: none has a time, so one row's room with a dash.
                DrawCentered(g, "–", label, Muted, new RectangleF(left, top, right - left, rowH));
                return;
            }
            // The longest time, a chip and the longest label must fit side by side; if not, the figures get
            // smaller, down to half their size.
            var sample = HudClock(5999.999f, decimals, false);
            var timeWidth = OutlineWidth(face, sample.Substring(1), cap, 0f, true, 1f);
            var labelRoom = LabelRoom(g, label);
            var needed = labelRoom + cap * 1.6f + timeWidth;
            if (needed > right - left && needed > labelRoom)
                cap = Math.Max(0.5f * cap, cap * (right - left - labelRoom) / (needed - labelRoom));

            var n = 0;
            using (var line = new Pen(Border, 1f))
            {
                foreach (var row in HudRows)
                {
                    if (!Shows(row, hud)) continue;
                    var y = top + n * rowH;
                    if (n > 0) g.DrawLine(line, left, y, right, y);
                    var mid = y + rowH / 2f;
                    var bottom = mid + cap / 2f;
                    // The label stands on the time's baseline, as in the game's rows.
                    OnBaseline(g, RowLabel(row), label, Muted, left, bottom);
                    var value = RowValue(row, hud, out var flagged, out var best);
                    var text = value.HasValue ? HudClock(value.Value, decimals, false) : HudDashes(decimals, false);
                    var colour = !value.HasValue ? Muted : best && row == HudRow.Last ? Good : Text;
                    var width = Figures(g, face, text, cap, colour, right, bottom, right: true);
                    if (flagged)
                    {
                        var s = cap * 1.08f;
                        FlagChip(g, new RectangleF(right - width - cap * 0.35f - s, bottom - cap / 2f - s / 2f, s, s), Warn, Color.FromArgb(0x16, 0x19, 0x1b), 0f, 2f);
                    }
                    n++;
                }
            }
        }

        /// <summary>The widest label of the rows asked for (also those a sprint hides, so its times stand where a circuit's do).</summary>
        private static float LabelRoom(Graphics g, Font label)
        {
            var room = 0f;
            foreach (var row in HudRows)
                if (Asked(row)) room = Math.Max(room, g.MeasureString(RowLabel(row), label).Width);
            return room;
        }

        /// <summary>
        /// The times box like the game's own: a grey plate per row, the label in italic on the left, the
        /// time "00:42.531" on the right, the yellow "!" before a flagged lap's time (the owner's print at
        /// 3440×1440; see <see cref="LegacyPlate"/>). Rows stack from the top, each as tall as the box and
        /// its width allow for the rows asked for.
        /// </summary>
        private static void TimesLegacy(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            var hud = f.Hud;
            var asked = 0;
            foreach (var row in HudRows)
                if (Asked(row)) asked++;
            if (asked == 0) return;
            var fill = LegacyPlateOf(style);
            var decimals = Options.timesDecimals;
            var face = LegacyFace;

            // As tall as the rows fit; then narrower if the widest label and time would not fit the plate.
            var plateH = r.Height / (asked * (1f + LegacyGap) - LegacyGap);
            var cap = plateH * LegacyCap;
            var labelWidth = 0f;
            foreach (var row in HudRows)
                if (Asked(row)) labelWidth = Math.Max(labelWidth, OutlineWidth(LegacyWords, RowLabel(row), cap, cap * LegacyWeight, false, LegacySqueeze));
            // A clock made of figures: a dash is much narrower than a figure, so measuring the dashes would leave
            // the "!" chip on the label.
            var timeWidth = OutlineWidth(face, HudClock(5999.999f, decimals, true), cap, cap * LegacyWeight, true, LegacyFigureSqueeze);
            var needed = plateH * (LegacyLeftIn + LegacyRightIn) + labelWidth + cap * 1.9f + timeWidth;
            if (needed > r.Width && needed > 0f)
            {
                plateH *= r.Width / needed;
                cap = plateH * LegacyCap;
            }

            // The box's background picture (2026-12-14) under the whole box; the soft shadow, when that is the fill asked,
            // behind the rows shown (a sprint shows fewer).
            BoxBackground.PaintPicture(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            if (style.Fill == BoxFill.Shadow)
            {
                var shown = 0;
                foreach (var row in HudRows)
                    if (Shows(row, hud)) shown++;
                if (shown > 0) BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, Math.Min(r.Height, shown * plateH * (1f + LegacyGap) - plateH * LegacyGap)), style, picture: false);
            }
            var n = 0;
            foreach (var row in HudRows)
            {
                if (!Shows(row, hud)) continue;
                var plate = new RectangleF(r.Left, r.Top + n * plateH * (1f + LegacyGap), r.Width, plateH);
                var value = RowValue(row, hud, out var flagged, out _);
                var text = value.HasValue ? HudClock(value.Value, decimals, true) : HudDashes(decimals, true);
                LegacyRow(g, plate, cap, fill, RowLabel(row), text, flagged, Color.White);
                n++;
            }
        }
    }
}
