using System;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The race HUD as cards (2026-12-19, after the demo the owner approved): laps, position, times and compass, each with its
    /// numbered label, its one big number in dots and the running ones condensed. They honour every option of the classic
    /// painters (BoxPainter.Laps.cs … .Compass.cs). The compass was not in the demo: its card follows the demo's radar (dots,
    /// the accent for the one mark), the agent's suggestion.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>Draws a HUD box as its card; false leaves it to the classic painter (and the strip to its own, which draws both looks).</summary>
        private static bool CardHud(BoxKind kind, Graphics g, Rectangle r, Frame f)
        {
            switch (kind)
            {
                case BoxKind.Laps:
                    CardLaps(g, r, f.Hud);
                    return true;
                case BoxKind.Position:
                    CardPosition(g, r, f.Hud);
                    return true;
                case BoxKind.Times:
                    CardTimes(g, r, f.Hud);
                    return true;
                case BoxKind.Compass:
                    if (Options.Compass == CompassModel.Ring) CardCompassRing(g, r, f.Hud);
                    else CardCompassTape(g, r, f.Hud);
                    return true;
                default:
                    return false;
            }
        }

        // ---- Shared by the HUD's cards ----

        /// <summary>How far in a card's content starts: where the numbered label's ink does (GDI+ leaves a sixth of its size before it).</summary>
        private static float CardSide(Rectangle r) => Pad(r) + CardLabelSize(r) * TextScale / 6f;

        /// <summary>Where the content under the numbered label starts.</summary>
        private static float CardTop(Rectangle r) => r.Top + Pad(r) * 0.6f + CardLabelSize(r) * TextScale * 1.4f + Math.Max(2f, r.Height * 0.03f);

        /// <summary>Where the content of a card ends.</summary>
        private static float CardFloor(Rectangle r) => r.Bottom - Pad(r) * 0.95f;

        /// <summary>A small label's capitals are this share of its size (Space Mono).</summary>
        private const float CardTagCap = 0.7f;

        /// <summary>The air between a small label's letters, as a share of its size (the demo's 9 px labels).</summary>
        private const float CardTagTracking = 0.1f;

        /// <summary>The width of one of the cards' small labels, as <see cref="CardTag"/> draws it.</summary>
        private static float CardTagWidth(Graphics g, string text, float size) => TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(size), size * CardTagTracking);

        /// <summary>
        /// One of the cards' small labels ("ATUAL"): capitals standing on a baseline, their ink starting at <paramref name="x"/>,
        /// or ending there when <paramref name="right"/>. In less room than it needs it shrinks, down to 6 px. Returns its width.
        /// </summary>
        private static float CardTag(Graphics g, string text, float size, Color colour, float x, float baseline, float room = 0f, bool right = false)
        {
            text = text.ToUpper(T.Culture);
            var font = CardLabelFont(size);
            var width = TrackedWidth(g, text, font, size * CardTagTracking);
            if (room > 0f && width > room)
            {
                size = Math.Max(6f, size * room / width);
                font = CardLabelFont(size);
                width = TrackedWidth(g, text, font, size * CardTagTracking);
            }
            var ascent = font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
            TrackedText(g, text, font, colour, (right ? x - width : x) - font.Size / 6f, baseline - ascent, size * CardTagTracking);
            return width;
        }

        /// <summary>A card's big number with its ink starting at <paramref name="x"/>, not its side bearing. Returns how far it goes.</summary>
        private static float BigNumber(Graphics g, Face face, string text, float cap, Color colour, float x, float bottom)
        {
            var sized = Sized(face, cap);
            var bearing = Math.Max(0f, InkLeft(sized, text, EmOf(sized, cap, 0f), 0f, 1f));
            return Figures(g, face, text, cap, colour, x - bearing, bottom, tabular: false) - bearing;
        }

        /// <summary>The height at which a text as wide as <paramref name="wide"/> says fits the room, at most <paramref name="cap"/>.</summary>
        private static float Fitted(Func<float, float> wide, float cap, float room)
        {
            // Twice: narrowed under the dots' smallest size, the plain numbers have another width.
            for (var i = 0; i < 2; i++)
            {
                var width = wide(cap);
                if (width <= room || width <= 0f) break;
                cap *= Math.Max(0.02f, room / width);
            }
            return cap;
        }

        // ---- Laps ----

        /// <summary>
        /// The laps card: the lap in dots with the quiet total beside it ("3 /5"; a sprint, "47 %"), the distance left at the
        /// right, or on a line of its own over the meter where the box is narrow, and the progress in dots along the bottom.
        /// </summary>
        private static void CardLaps(Graphics g, Rectangle r, HudReading hud)
        {
            var h = (float)r.Height;
            // The game counts laps only on circuits; a sprint, or a route not known yet, shows its progress.
            var counting = !hud.InEvent || hud.Circuit == true;
            CardLabel(g, r, counting ? null : T.Get("hud.laps.progress"));
            var side = CardSide(r);
            var left = r.Left + side;
            var right = r.Right - side;
            var room = right - left;
            var top = CardTop(r);
            var bottom = CardFloor(r);
            if (Options.lapsBar)
            {
                var cell = Math.Max(3.5f, Math.Min(10f, h * 0.068f));
                CardLapsBar(g, new RectangleF(left, bottom - cell, room, cell), hud, counting);
                bottom -= cell + Math.Max(3f, h * 0.065f);
            }

            string big, small;
            if (!hud.InEvent)
            {
                big = "–";
                small = "";
            }
            else if (counting)
            {
                big = hud.Lap.ToString(CultureInfo.InvariantCulture);
                small = "/" + (hud.TotalLaps.HasValue ? hud.TotalLaps.Value.ToString(CultureInfo.InvariantCulture) : "–");
            }
            else
            {
                big = Percent(hud.Progress).ToString(CultureInfo.InvariantCulture);
                small = "%";
            }
            const float smallShare = 0.52f, smallGap = 0.06f;
            var face = DisplayFace;
            float Wide(float c) => OutlineWidth(BigFace(c), big, c, 0f, false, 1f) + c * smallGap + OutlineWidth(face, small, c * smallShare, 0f, false, 1f);

            var most = Math.Max(6f, bottom - top);
            var cap = Fitted(Wide, most, room);
            if (Options.lapsRemaining && hud.InEvent && hud.RemainingMetres.HasValue)
            {
                var tag = T.Get("hud.left");
                var distance = Distance(hud.RemainingMetres.Value);
                var tagSize = Math.Max(MinWords, SoftCap(h * 0.085f, 11f));
                var valueCap = Math.Max(8f, Math.Min(cap * 0.46f, 30f));
                var line = Math.Max(7f, Math.Min(13f, h * 0.085f));
                // Measured with the longest distance, so it does not jump from one place to the other as the race goes.
                var pair = Math.Max(CardTagWidth(g, tag, tagSize), OutlineWidth(face, ShownUnits.InMiles ? "88.8 mi" : "88.8 km", valueCap, 0f, false, 1f));
                if (Wide(cap) + Math.Max(10f, cap * 0.3f) + pair <= room)
                {
                    Figures(g, face, distance, valueCap, CardText, right, bottom, right: true, tabular: false);
                    CardTag(g, tag, tagSize, CardMuted, right, bottom - valueCap - tagSize * 0.75f, right: true);
                }
                else if (most - line * 1.7f >= Math.Max(14f, cap * 0.6f))
                {
                    // The word may shrink to 7 px; the distance keeps clear of it.
                    var least = CardTagWidth(g, tag, 7f) + line * 0.5f;
                    var value = Fitted(c => OutlineWidth(face, distance, c, 0f, false, 1f), line * 0.95f, Math.Max(1f, room - least));
                    var width = Figures(g, face, distance, value, CardText, right, bottom, right: true, tabular: false);
                    CardTag(g, tag, line, CardMuted, left, bottom, room - width - line * 0.5f);
                    bottom -= line * 1.8f;
                    cap = Fitted(Wide, Math.Min(cap, bottom - top), room);
                }
            }
            // A count the box's width holds back sits in the middle of its height.
            bottom -= Math.Max(0f, bottom - top - cap) / 2f;
            var x = left + BigNumber(g, BigFace(cap), big, cap, hud.InEvent ? CardText : CardMuted, left, bottom) + cap * smallGap;
            Figures(g, face, small, cap * smallShare, CardMuted, x, bottom, tabular: false);
        }

        /// <summary>The progress in dots, counted as <see cref="LapsBar"/> does: a group per lap when the race's laps are known, else one run.</summary>
        private static void CardLapsBar(Graphics g, RectangleF bar, HudReading hud, bool counting)
        {
            var progress = hud.InEvent ? Math.Max(0f, Math.Min(1f, hud.Progress ?? 0f)) : 0f;
            // Lap 0 is the grid behind the line: nothing done.
            if (counting && hud.Lap == 0) progress = 0f;
            var pieces = counting && hud.InEvent ? Math.Max(1, hud.TotalLaps ?? 1) : 1;
            var done = pieces > 1 ? Math.Max(0, hud.Lap - 1) : 0;
            var cell = bar.Height;
            var gap = cell * 0.9f;
            // A group of fewer than three dots says nothing of its lap: one run over the whole race then.
            if (pieces > 1 && (bar.Width - gap * (pieces - 1)) / pieces < cell * 3f)
            {
                progress = Math.Min(1f, (done + progress) / pieces);
                done = 0;
                pieces = 1;
            }
            if (pieces == 1) gap = 0f;
            var piece = (bar.Width - gap * (pieces - 1)) / pieces;
            var dots = Math.Max(1, (int)Math.Floor(piece / cell + 0.02f));
            var dot = cell * DotText.DotShare;
            // Stretched a little, so the first dot starts at its group's left edge and the last one ends at its right.
            var step = dots > 1 ? (piece - dot) / (dots - 1) : 0f;
            var top = bar.Top + (cell - dot) / 2f;
            using (var on = new SolidBrush(LapsBarColour(Options.lapsBarColour)))
            using (var off = new SolidBrush(_shadow ? Color.FromArgb(110, 0, 0, 0) : CardTrack))
                for (var i = 0; i < pieces; i++)
                {
                    var lit = i < done ? dots : i == done ? (int)Math.Round(progress * dots) : 0;
                    for (var n = 0; n < dots; n++)
                        g.FillEllipse(n < lit ? on : off, bar.Left + i * (piece + gap) + n * step, top, dot, dot);
                }
        }

        // ---- Position ----

        /// <summary>
        /// The position card: "P4" in the accent, in dots when big (the demo's). The places just won or lost stand at its right,
        /// the arrow over the number, in room kept for them, so the place never changes size. In a wide, short box (the HUD
        /// preset's) one row: the numbered label, the change, the place.
        /// </summary>
        private static void CardPosition(Graphics g, Rectangle r, HudReading hud)
        {
            var known = hud.InEvent && hud.Position > 0;
            var place = known ? "P" + hud.Position.ToString(CultureInfo.InvariantCulture) : "–";
            var colour = known ? CardAccent : CardMuted;
            var change = known && Options.positionChange && hud.PositionChangedRecently ? hud.PositionChange : 0;
            var changeText = change == 0 ? "" : (change > 0 ? "+" : "−") + Math.Abs(change).ToString(CultureInfo.InvariantCulture);
            var changeColour = change > 0 ? Good : Bad;
            var h = (float)r.Height;
            if (r.Width >= h * 3f)
            {
                CardPositionRow(g, r, place, colour, change, changeText, changeColour);
                return;
            }

            CardLabel(g, r);
            var side = CardSide(r);
            var left = r.Left + side;
            var room = r.Width - side * 2f;
            var top = CardTop(r);
            var bottom = CardFloor(r);
            // The change's column: the arrow over its number, both within the place's height.
            const float columnGap = 0.2f, columnWidth = 0.5f;
            var column = Options.positionChange ? columnGap + columnWidth : 0f;
            var cap = Fitted(c => OutlineWidth(BigFace(c), place, c, 0f, false, 1f) + c * column, Math.Max(6f, bottom - top), room);
            bottom -= Math.Max(0f, bottom - top - cap) / 2f;
            var x = left + BigNumber(g, BigFace(cap), place, cap, colour, left, bottom);
            if (change == 0) return;
            var middle = x + cap * (columnGap + columnWidth / 2f);
            Triangle(g, new PointF(middle, bottom - cap * 0.78f), cap * 0.46f, change > 0, changeColour);
            var number = Fitted(c => OutlineWidth(DisplayFace, changeText, c, 0f, false, 1f), cap * 0.42f, cap * 0.66f);
            Figures(g, DisplayFace, changeText, number, changeColour, middle - OutlineWidth(DisplayFace, changeText, number, 0f, false, 1f) / 2f, bottom, tabular: false);
        }

        private static void CardPositionRow(Graphics g, Rectangle r, string place, Color colour, int change, string changeText, Color changeColour)
        {
            var h = (float)r.Height;
            // As far in as the times card over it in the HUD preset.
            var side = Math.Max(CardSide(r), Math.Min(15.5f, h * 0.3f));
            var left = r.Left + side;
            var right = r.Right - side;
            var cap = Math.Max(6f, h * 0.52f);
            var middle = r.Top + h / 2f;
            var big = BigFace(cap);
            Figures(g, big, place, cap, colour, right, middle + cap / 2f, right: true, tabular: false);
            var end = right - OutlineWidth(big, place, cap, 0f, false, 1f) - cap * 0.35f;
            if (change != 0)
            {
                var changeCap = cap * 0.66f;
                end -= Figures(g, DisplayFace, changeText, changeCap, changeColour, end, middle + changeCap / 2f, right: true, tabular: false) + cap * 0.12f;
                Triangle(g, new PointF(end - cap * 0.3f, middle), cap * 0.6f, change > 0, changeColour);
                end -= cap * 0.95f;
            }
            // The numbered label follows the box from 10 px (2026-12-21, T3: no 12 px ceiling), and hides rather than shrink
            // under that in a narrow row.
            var size = Math.Max(MinWords, SoftCap(h * 0.21f, 12f));
            if (end - left > size * 5f)
            {
                var label = CardLabelText(null);
                var fits = Math.Min(size, size * (end - left) / Math.Max(1f, CardTagWidth(g, label, size)));
                if (fits >= Math.Min(size, MinWords)) CardTag(g, label, fits, CardMuted, left, middle + fits * CardTagCap / 2f, end - left);
            }
        }

        // ---- Times ----

        /// <summary>
        /// Where a times card's rows go for <paramref name="rows"/> rows: the first one's top, each one's height, whether the
        /// numbered label has room above them (not in a box too low), and the margin under the last one.
        /// </summary>
        private static void CardTimesRows(Rectangle r, int rows, out float top, out float rowH, out bool label, out float margin)
        {
            var pad = Pad(r);
            margin = pad * (rows > 2 ? 0.55f : 0.8f);
            var floor = r.Bottom - margin;
            top = CardTop(r);
            rowH = (floor - top) / rows;
            label = rowH >= 14.5f;
            if (label) return;
            top = r.Top + pad * 0.55f;
            rowH = (floor - top) / rows;
        }

        /// <summary>
        /// The times card: the numbered label, then the rows asked for. Each row is its small label at the left and the time at
        /// the right, with hairlines between; with one or two rows, or in a narrow box, the demo's look: the label over a bigger
        /// time. This event's best is quiet, as in the demo. A box too low for its rows and the numbered label drops the label.
        /// A sprint shows only its rows, where a circuit has them, and the card ends under them (see TimesHeight).
        /// </summary>
        private static void CardTimes(Graphics g, Rectangle r, HudReading hud)
        {
            var asked = TimesRows(hud, out var shown);
            if (asked == 0)
            {
                CardLabel(g, r);
                DrawCentered(g, "–", FontOf(Math.Max(8f, r.Height * 0.2f), false), CardMuted, r);
                return;
            }
            // Every row asked for has its share of the height, in a sprint too: the rows a sprint shows keep the size, the look
            // and the place from the top they have in a circuit, and the card ends under them (TimesHeight). Before 2026-12-20
            // a sprint's two rows shared the whole card and their times grew giant (the owner's word).
            CardTimesRows(r, asked, out var top, out var rowH, out var numbered, out _);
            if (numbered) CardLabel(g, r);
            var side = CardSide(r);
            var left = r.Left + side;
            var right = r.Right - side;
            var room = right - left;
            if (shown == 0)
            {
                // A sprint with only the laps' rows asked for: none has a time, so one row's room with a dash.
                DrawCentered(g, "–", FontOf(Math.Max(8f, Math.Min(18f, rowH * 0.4f)), false), CardMuted, new RectangleF(left, top, room, rowH));
                return;
            }
            var rows = asked;

            var face = DisplayFace;
            var decimals = Options.timesDecimals;
            // The widest row for every pixel of the figures' height: its time, a figure more from ten minutes on, and the "!" a
            // lap may get. That mark's room holds the race time past ten minutes, so it seldom changes the size. The laps' rows
            // a sprint hides count too, so its times are as big as a circuit's.
            float Wide(bool tenMinutes) => OutlineWidth(face, HudClock(tenMinutes ? 5328.888f : 528.888f, decimals, false), 100f, 0f, true, 1f) / 100f;
            float shortTime = Wide(false), longTime = Wide(true), wide = shortTime;
            foreach (var row in HudRows)
            {
                if (!Asked(row)) continue;
                var lap = row == HudRow.Lap || row == HudRow.Last || row == HudRow.Best;
                var value = Shows(row, hud) ? RowValue(row, hud, out _, out _) : null;
                wide = Math.Max(wide, (value >= 599.9f ? longTime : shortTime) + (lap && Options.timesFlag ? 1.45f : 0f));
            }
            // Side by side...
            var tag = Math.Max(MinWords, SoftCap(rowH * 0.34f, 13f));
            var tagRoom = 0f;
            foreach (var row in HudRows)
                if (Asked(row)) tagRoom = Math.Max(tagRoom, CardTagWidth(g, RowLabel(row), tag));
            var cap = Math.Min(rowH * 0.56f, (room - tagRoom - tag) / wide);
            // ...or one over the other, where that makes the times as big or bigger.
            const float tagAir = CardTagCap + 0.5f;
            var stackTag = Math.Max(MinWords, SoftCap(rowH * 0.22f, 12f));
            var stackCap = Math.Min(64f, Math.Min(rowH * (rows <= 2 ? 0.82f : 0.78f) - stackTag * tagAir, room / wide));
            var stacked = stackCap >= cap * (rows <= 2 ? 0.8f : 1.1f);
            if (stacked)
            {
                cap = stackCap;
                tag = stackTag;
            }
            cap = Math.Max(6f, cap);

            var n = 0;
            using (var line = new Pen(CardLine, 1f))
                foreach (var row in HudRows)
                {
                    if (!Shows(row, hud)) continue;
                    var y = top + n * rowH;
                    if (n > 0 && !(stacked && rows <= 2)) g.DrawLine(line, left, (float)Math.Round(y), right, (float)Math.Round(y));
                    n++;
                    var value = RowValue(row, hud, out var flagged, out var best);
                    var text = value.HasValue ? HudClock(value.Value, decimals, false) : HudDashes(decimals, false);
                    var colour = !value.HasValue || row == HudRow.Best ? CardMuted : best && row == HudRow.Last ? Good : CardText;
                    var middle = y + rowH / 2f;
                    float chipX, bottom;
                    var chip = cap * 1.05f;
                    if (stacked)
                    {
                        var content = tag * tagAir + cap;
                        bottom = middle + content / 2f;
                        CardTag(g, RowLabel(row), tag, CardMuted, left, middle - content / 2f + tag * CardTagCap);
                        chipX = left + Figures(g, face, text, cap, colour, left, bottom) + cap * 0.35f;
                    }
                    else
                    {
                        // The label in the middle of the figures' height: small capitals beside tall numbers.
                        bottom = middle + cap / 2f;
                        CardTag(g, RowLabel(row), tag, CardMuted, left, middle + tag * CardTagCap / 2f);
                        chipX = right - Figures(g, face, text, cap, colour, right, bottom, right: true) - cap * 0.35f - chip;
                    }
                    if (flagged) FlagChip(g, new RectangleF(chipX, bottom - (cap + chip) / 2f, chip, chip), Warn, Color.FromArgb(0x16, 0x15, 0x14), 0f, chip * 0.22f);
                }
        }

        // ---- Compass ----

        /// <summary>A point's colour on a card: north in the accent, the other cardinal points light, the ones between quiet.</summary>
        private static Color CardPointColour(int index) => index == 0 ? CardAccent : index % 2 == 0 ? CardText : CardMuted;

        /// <summary>The letters beside the degrees, and the air between them, as shares of the degrees' height.</summary>
        private const float PointShare = 0.72f, PointGap = 0.14f;

        /// <summary>The widest a heading gets at a height ("242°" and two letters).</summary>
        private static float HeadingWidth(float cap) =>
            OutlineWidth(BigFace(cap), "888°", cap, 0f, true, 1f) + cap * PointGap + WidestPoint(cap * PointShare);

        private static float WidestPoint(float cap)
        {
            var widest = 0f;
            for (var i = 1; i < 8; i += 2) widest = Math.Max(widest, OutlineWidth(DisplayFace, CompassPoint(i), cap, 0f, false, 1f));
            return widest;
        }

        /// <summary>
        /// The heading: the nearest of the eight points, then the degrees, in dots when big ("SO 242°"), standing on
        /// <paramref name="bottom"/>. The degrees end at a fixed place in <see cref="HeadingWidth"/>, the point's letters start
        /// it, so neither moves as the digits change. With <paramref name="pointAt"/> the degrees come first and the letters end
        /// there (beside the ring of a wide box).
        /// </summary>
        private static void CardHeading(Graphics g, HudReading hud, float x, float bottom, float cap, float pointAt = 0f)
        {
            var face = BigFace(cap);
            if (!hud.HasHeading)
            {
                Figures(g, face, "–", cap, CardMuted, x, bottom, tabular: false);
                return;
            }
            var whole = (int)Math.Floor(hud.Heading + 0.5f) % 360;
            var point = (int)Math.Floor((whole + 22.5f) / 45f) % 8;
            if (pointAt > 0f)
            {
                Figures(g, face, whole.ToString(CultureInfo.InvariantCulture) + "°", cap, CardText, x, bottom);
                Figures(g, DisplayFace, CompassPoint(point), cap, CardPointColour(point), pointAt, bottom, right: true, tabular: false);
                return;
            }
            Figures(g, DisplayFace, CompassPoint(point), cap * PointShare, CardPointColour(point), x, bottom, tabular: false);
            Figures(g, face, whole.ToString(CultureInfo.InvariantCulture) + "°", cap, CardText, x + HeadingWidth(cap), bottom, right: true);
        }

        /// <summary>
        /// The compass card's strip: every 15° a column of dots, taller at the eight points with their letters under it, and
        /// the accent's mark in the middle, where the car faces. The heading in dots stands at the left under the numbered
        /// label in a wide box, at the right of the label's row in a taller one, or under the strip in one nearly square.
        /// </summary>
        private static void CardCompassTape(Graphics g, Rectangle r, HudReading hud)
        {
            var h = (float)r.Height;
            var pad = Pad(r);
            var side = CardSide(r);
            var labelled = h >= 44f;
            if (Options.compassDegrees && h >= r.Width * 0.55f && h >= 90f)
            {
                CardCompassTall(g, r, hud);
                return;
            }
            var area = new RectangleF(r.Left + side, r.Top + pad * 0.8f, r.Width - side * 2f, h - pad * 1.6f);
            if (Options.compassDegrees && r.Width >= h * 3.6f)
            {
                var top = labelled ? CardTop(r) : r.Top + h * 0.22f;
                var bottom = r.Bottom - (labelled ? pad * 1.1f : h * 0.22f);
                var cap = Fitted(HeadingWidth, Math.Min(bottom - top, h * 0.52f), area.Width * 0.45f);
                var width = HeadingWidth(cap);
                var labelEnd = labelled ? CardLabel(g, r) : area.Left;
                CardHeading(g, hud, area.Left, (top + bottom) / 2f + cap / 2f, cap);
                var x = Math.Max(area.Left + width, labelEnd) + Math.Max(8f, h * 0.2f);
                using (var line = new Pen(CardLine, 1f)) g.DrawLine(line, (float)Math.Round(x), r.Top + h * 0.2f, (float)Math.Round(x), r.Bottom - h * 0.2f);
                area = RectangleF.FromLTRB(x + Math.Max(6f, h * 0.14f), r.Top + h * 0.12f, area.Right, r.Bottom - h * 0.14f);
            }
            else if (labelled)
            {
                var top = CardTop(r);
                if (Options.compassDegrees)
                {
                    // At the end of the label's row; the label's name ends before it.
                    var size = CardLabelSize(r);
                    var label = TrackedWidth(g, CardLabelText(null), CardLabelFont(size), size * TextScale * CardTracking);
                    var cap = Math.Max(size * 0.8f, Fitted(HeadingWidth, Math.Min(h * 0.26f, 40f), Math.Max(area.Width * 0.4f, area.Width - label - size)));
                    var width = HeadingWidth(cap);
                    CardLabel(g, r, null, area.Right - width - size * 0.6f);
                    CardHeading(g, hud, area.Right - width, r.Top + pad * 0.8f + cap, cap);
                    top = Math.Max(top, r.Top + pad * 0.8f + cap + h * 0.05f);
                }
                else CardLabel(g, r);
                area = RectangleF.FromLTRB(area.Left, top, area.Right, r.Bottom - pad * 0.7f);
            }
            CompassStrip(g, area, hud);
        }

        /// <summary>The tall card: the numbered label, the strip, and the heading big in the middle under it.</summary>
        private static void CardCompassTall(Graphics g, Rectangle r, HudReading hud)
        {
            CardLabel(g, r);
            var side = CardSide(r);
            var top = CardTop(r);
            var bottom = CardFloor(r);
            var room = r.Width - side * 2f;
            var cap = Fitted(HeadingWidth, Math.Min((bottom - top) * 0.3f, 64f), room * 0.9f);
            var strip = Math.Min(bottom - top - cap * 1.5f, room * 0.45f);
            var start = top + Math.Max(0f, bottom - top - strip - cap * 1.5f) / 2f;
            CompassStrip(g, new RectangleF(r.Left + side, start, room, strip), hud);
            var width = hud.HasHeading ? HeadingWidth(cap) : OutlineWidth(BigFace(cap), "–", cap, 0f, false, 1f);
            CardHeading(g, hud, r.Left + (r.Width - width) / 2f, start + strip + cap * 1.5f, cap);
        }

        /// <summary>The strip of the horizon in an area: the dotted columns, the letters and the mark.</summary>
        private static void CompassStrip(Graphics g, RectangleF area, HudReading hud)
        {
            if (area.Width < 20f || area.Height < 12f) return;
            var has = hud.HasHeading;
            var heading = has ? hud.Heading : 0f;
            // Never much taller than a little under half its width: in a tall box the strip stays in the middle of its room.
            var h = Math.Min(area.Height, area.Width * 0.45f);
            var y = area.Top + (area.Height - h) / 2f;
            var half = area.Width / 2f;
            var mid = area.Left + half;
            // Like the classic tape, a wider box shows more of the horizon.
            var span = Math.Max(100f, Math.Min(200f, area.Width / h * 34f));
            var perDegree = area.Width / span;
            var cell = Math.Max(2.4f, h * 0.125f);
            var dot = cell * 0.8f;
            var mark = Math.Max(4f, h * 0.17f);
            var line = y + mark * 1.25f;
            var bottom = y + h;
            var cap = Math.Max(6f, h * 0.28f);
            var face = DisplayFace;
            using (var brush = new SolidBrush(CardText))
            using (var dark = new SolidBrush(Color.Black))
                for (var i = (int)Math.Ceiling((heading - span / 2f) / 7.5f); i * 7.5f <= heading + span / 2f; i++)
                {
                    var x = mid + (i * 7.5f - heading) * perDegree;
                    if (x < area.Left + dot / 2f || x > area.Right - dot / 2f) continue;
                    var fade = Fade(Math.Abs(x - mid) / half) * (has ? 1f : 0.5f);
                    var step = ((i % 48) + 48) % 48;
                    var isPoint = step % 6 == 0;
                    // A dot every 7.5°, two every 15°, three and the letters at the points.
                    var dots = isPoint ? 3 : step % 2 == 0 ? 2 : 1;
                    var index = step / 6;
                    brush.Color = Color.FromArgb((int)(255 * fade * (isPoint ? 1f : 0.5f)), isPoint && index == 0 ? CardAccent : CardText);
                    dark.Color = Color.FromArgb((int)(150 * fade), 0, 0, 0);
                    for (var n = 0; n < dots; n++)
                    {
                        if (_shadow) g.FillEllipse(dark, x - dot / 2f + 1f, line + n * cell + 1f, dot, dot);
                        g.FillEllipse(brush, x - dot / 2f, line + n * cell, dot, dot);
                    }
                    if (!isPoint) continue;
                    var letters = CompassPoint(index);
                    var tall = index % 2 == 0 ? cap : cap * 0.82f;
                    var width = OutlineWidth(face, letters, tall, 0f, false, 1f);
                    // Sixteen shades of the fade at most: each one is a kept picture of the letters.
                    var shade = (int)Math.Round(fade * 15f) * 17;
                    if (shade > 0 && x - width / 2f >= area.Left && x + width / 2f <= area.Right)
                        Figures(g, face, letters, tall, Color.FromArgb(shade, CardPointColour(index)), x - width / 2f, bottom, tabular: false);
                }
            using (var b = new SolidBrush(CardAccent))
                g.FillPolygon(b, new[] { new PointF(mid - mark * 0.55f, y), new PointF(mid + mark * 0.55f, y), new PointF(mid, y + mark * 0.85f) });
        }

        /// <summary>
        /// The compass card's ring, dotted like the demo's radar: the way the car faces is up, N in the accent on the ring, the
        /// car's arrow in the middle. In a wide box it stands at the right beside the point's letters, with the numbered label and
        /// the degrees in dots at the left; otherwise the label is at the top and the heading under the ring.
        /// </summary>
        private static void CardCompassRing(Graphics g, Rectangle r, HudReading hud)
        {
            var h = (float)r.Height;
            var pad = Pad(r);
            var side = CardSide(r);
            var left = r.Left + side;
            var labelled = h >= 44f;
            if (r.Width >= h * 1.8f)
            {
                var ring = h / 2f - Math.Max(6f, h * 0.14f);
                var c = new PointF(r.Right - side - ring * 1.15f, r.Top + h / 2f);
                var end = c.X - ring * 1.4f;
                if (labelled) CardLabel(g, r, null, end);
                if (Options.compassDegrees)
                {
                    var from = labelled ? CardTop(r) : r.Top + h * 0.22f;
                    var to = r.Bottom - (labelled ? pad * 1.1f : h * 0.22f);
                    var tall = Fitted(c => HeadingWidth(c) + WidestPoint(c) * (1f - PointShare), Math.Min(to - from, h * 0.56f), end - left);
                    if (tall >= 6f) CardHeading(g, hud, left, (from + to + tall) / 2f, tall, end);
                }
                CompassRingDots(g, c, ring, hud);
                return;
            }
            var top = labelled ? CardTop(r) : r.Top + pad;
            if (labelled) CardLabel(g, r);
            var bottom = r.Bottom - pad;
            var cap = Options.compassDegrees ? Math.Max(8f, Fitted(HeadingWidth, (bottom - top) * 0.17f, r.Width - side * 2f)) : 0f;
            // N's disc stands a little out of the ring.
            const float outer = 1.18f;
            var under = cap * 1.45f;
            var radius = Math.Max(6f, Math.Min(bottom - top - under, r.Width - side * 2f) / 2f / outer);
            var content = radius * outer * 2f + under;
            var start = top + Math.Max(0f, bottom - top - content) / 2f;
            var centre = r.Left + r.Width / 2f;
            CompassRingDots(g, new PointF(centre, start + radius * outer), radius, hud);
            if (cap > 0f) CardHeading(g, hud, centre - HeadingWidth(cap) / 2f, start + content, cap);
        }

        private static void CompassRingDots(Graphics g, PointF c, float radius, HudReading hud)
        {
            var heading = hud.HasHeading ? hud.Heading : 0f;
            var dim = hud.HasHeading ? 1f : 0.5f;
            var face = DisplayFace;
            // A dot every 5° of bearing, fewer on a smaller ring; bigger at the eight points.
            var every = radius < 34f ? 15 : radius < 60f ? 9 : 5;
            var small = Math.Max(1.6f, radius * (every == 15 ? 0.09f : every == 9 ? 0.06f : 0.045f));
            using (var brush = new SolidBrush(CardText))
            using (var dark = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
            {
                void Disc(int bearing, float distance, float d, Color colour)
                {
                    var angle = (bearing - heading) * Math.PI / 180.0;
                    var x = c.X + (float)Math.Sin(angle) * distance - d / 2f;
                    var y = c.Y - (float)Math.Cos(angle) * distance - d / 2f;
                    if (_shadow) g.FillEllipse(dark, x + 1f, y + 1f, d, d);
                    brush.Color = Color.FromArgb((int)(colour.A * dim), colour);
                    g.FillEllipse(brush, x, y, d, d);
                }
                void Letters(int point, float distance, float cap, Color colour, bool onDisc)
                {
                    var angle = (point * 45 - heading) * Math.PI / 180.0;
                    var text = CompassPoint(point);
                    // A shadow all but clear asks for none, on the lit disc.
                    Figures(g, face, text, cap, colour, c.X + (float)Math.Sin(angle) * distance - OutlineWidth(face, text, cap, 0f, false, 1f) / 2f,
                            c.Y - (float)Math.Cos(angle) * distance + cap / 2f, tabular: false, shadow: onDisc ? Color.FromArgb(1, 0, 0, 0) : default);
                }
                for (var bearing = every; bearing < 360; bearing += every)
                {
                    var cardinal = bearing % 90 == 0;
                    Disc(bearing, radius, cardinal ? small * 1.9f : bearing % 45 == 0 ? small * 1.4f : small, Color.FromArgb(cardinal ? 255 : 150, CardText));
                }
                // The other three cardinal points' letters inside a ring with room for them.
                if (radius >= 34f)
                    for (var i = 2; i < 8; i += 2) Letters(i, radius * 0.74f, radius * 0.19f, CardMuted, false);

                var a = radius * 0.32f;
                var arrow = new[] { new PointF(c.X, c.Y - a), new PointF(c.X + a * 0.72f, c.Y + a * 0.78f), new PointF(c.X, c.Y + a * 0.4f), new PointF(c.X - a * 0.72f, c.Y + a * 0.78f) };
                if (_shadow) g.FillPolygon(dark, Array.ConvertAll(arrow, p => new PointF(p.X + 1f, p.Y + 1f)));
                brush.Color = Color.FromArgb((int)(255 * dim), CardText);
                g.FillPolygon(brush, arrow);

                var disc = Math.Max(5f, radius * 0.17f);
                Disc(0, radius, disc * 2f, CardAccent);
                Letters(0, radius, disc * 1.05f, Color.FromArgb(0x10, 0x10, 0x10), true);
            }
        }
    }
}
