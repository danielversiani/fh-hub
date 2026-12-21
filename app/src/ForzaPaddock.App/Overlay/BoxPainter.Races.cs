using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The upcoming races box (ADR-0030): the championship's routes in one of three formats (B a list,
    /// the default; A side by side; C the race on now large), each with its line, its state, its
    /// length and the player's best, and at the sign-up the car to pick with its "off-meta only" button.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// Where the "off-meta only" button was drawn in the last races box (box pixels), or null: the
        /// overlay lets the mouse click there and nowhere else (ADR-0030, item 9).
        /// </summary>
        public static RectangleF? RacesButton { get; private set; }

        private static readonly Color TileBack = Color.FromArgb(110, 7, 9, 10);

        private static void Races(Graphics g, Rectangle r, Frame f)
        {
            RacesButton = null;
            var board = f.Races;
            // The cards' own layout (2026-12-19, BoxPainter.CardRaces.cs).
            if (_cards)
            {
                CardRaces(g, r, board);
                return;
            }
            var pad = Pad(r);
            Title(g, r, T.Get("races.title"));
            var titleSize = TitleSize(r);
            // The box's unit follows its size (2026-12-21: no 17 px ceiling, SoftCap), with its small words (0.8 of it) from 10 px.
            var u = Math.Max(MinWords / 0.8f, SoftCap(Math.Min(r.Width / 21f, r.Height / 28f), 17f));
            if (board == null) return;

            // Beside the title: how far the championship is, and its class.
            var right = r.Right - pad;
            var headY = r.Top + pad * 0.6f;
            var total = board.View.Slots.Count;
            var now = board.View.Now;
            // Over: a check and the whole count, short enough for the narrow list.
            var progress = board.View.Over ? "✓ " + total + "/" + total : now != null ? now.Number + "/" + total : total > 0 ? "–/" + total : "";
            var progressFont = FontOf(titleSize * 1.05f, true);
            if (progress.Length > 0)
            {
                var w = g.MeasureString(progress, progressFont).Width;
                DrawText(g, progress, progressFont, board.View.Over ? Good : Accent, right - w, headY - 1f);
                right -= w + titleSize * 0.6f;
            }
            if (board.View.Class != null) ClassChip(g, board.View.Class, right, headY, titleSize * 1.35f);

            var top = headY + titleSize * TextScale * 1.75f;
            var picksHeight = 0f;
            if (board.ShowPicks)
            {
                var rows = Math.Max(1, Math.Min(CarPick.Shown, board.Picks.Count));
                // The title, the line that says what the times are, and the cars.
                picksHeight = u * 3.35f + rows * u * 1.45f + u * 0.3f;
                // Never more than about half the box: fewer cars then.
                while (rows > 1 && picksHeight > (r.Bottom - pad - top) * 0.5f)
                {
                    rows--;
                    picksHeight -= u * 1.45f;
                }
            }
            var area = new RectangleF(r.Left + pad, top, r.Width - 2 * pad, r.Bottom - pad - top - picksHeight);
            var used = area.Bottom;
            if (area.Height > u * 2f && board.Tiles.Count > 0)
            {
                switch (Options.Races)
                {
                    case RacesModel.SideBySide:
                        used = RacesSideBySide(g, area, board.Tiles, u);
                        break;
                    case RacesModel.Focus:
                        used = RacesFocus(g, area, board.Tiles, u);
                        break;
                    default:
                        used = RacesList(g, area, board.Tiles, u);
                        break;
                }
            }
            // The car to pick right under the routes (a tall box leaves its room below).
            if (picksHeight > 0f)
                CarPicks(g, new RectangleF(r.Left + pad, Math.Min(used + u * 0.2f, r.Bottom - pad - picksHeight), r.Width - 2 * pad, picksHeight), board, u);
        }

        /// <summary>The class letter on its colour, its right edge at <paramref name="right"/>.</summary>
        private static void ClassChip(Graphics g, string letter, float right, float y, float height)
        {
            var font = FontOf(height * 0.72f, true);
            var w = Math.Max(height, g.MeasureString(letter, font).Width + height * 0.25f);
            var chip = new RectangleF(right - w, y, w, height);
            var colour = ClassColors.TryGetValue(letter, out var c) ? c : Muted;
            using (var b = new SolidBrush(colour)) g.FillRectangle(b, chip);
            DrawCentered(g, letter, font, Color.White, chip, onChip: true);
        }

        // ---- B: a list ----

        /// <summary>Returns where the list ends.</summary>
        private static float RacesList(Graphics g, RectangleF area, List<RaceTile> tiles, float u)
        {
            var gap = u * 0.45f;
            // The rows fill the box, up to a size where the line and the texts still go together.
            var rowHeight = Math.Min((area.Height - gap * (tiles.Count - 1)) / tiles.Count, Options.racesTrack ? u * 9.5f : TextsHeight(tiles, u, compact: false) + u * 0.6f);
            for (var i = 0; i < tiles.Count; i++)
            {
                var row = new RectangleF(area.Left, area.Top + i * (rowHeight + gap), area.Width, rowHeight);
                var tile = tiles[i];
                TileFrame(g, row, tile.Slot.State);
                var inset = Math.Max(3f, u * 0.3f);
                var side = Math.Min(row.Height - 2 * inset, row.Width * 0.36f);
                var picture = new RectangleF(row.Left + inset, row.Top + (row.Height - side) / 2f, side, side);
                if (Options.racesTrack) RouteLine(g, picture, tile, u);
                var textLeft = Options.racesTrack ? picture.Right + u * 0.6f : row.Left + u * 0.5f;
                TileTexts(g, new RectangleF(textLeft, row.Top + inset, row.Right - inset - textLeft, row.Height - 2 * inset), tile, u, compact: false, narrow: true);
            }
            return area.Top + tiles.Count * (rowHeight + gap) - gap;
        }

        // ---- A: side by side ----

        /// <summary>Returns where the columns end.</summary>
        private static float RacesSideBySide(Graphics g, RectangleF area, List<RaceTile> tiles, float u)
        {
            var gap = u * 0.6f;
            var width = (area.Width - gap * (tiles.Count - 1)) / tiles.Count;
            var textHeight = TextsHeight(tiles, u, compact: false);
            if (!Options.racesTrack) area.Height = Math.Min(area.Height, textHeight + u * 0.7f);
            for (var i = 0; i < tiles.Count; i++)
            {
                var column = new RectangleF(area.Left + i * (width + gap), area.Top, width, area.Height);
                var tile = tiles[i];
                TileFrame(g, column, tile.Slot.State);
                var inset = Math.Max(3f, u * 0.35f);
                var side = !Options.racesTrack ? 0f : Math.Max(0f, Math.Min(width - 2 * inset, column.Height - textHeight - 3 * inset));
                var picture = new RectangleF(column.Left + (width - side) / 2f, column.Top + inset, side, side);
                if (side > u * 2f) RouteLine(g, picture, tile, u);
                var textTop = side > u * 2f ? picture.Bottom + inset : column.Top + inset;
                TileTexts(g, new RectangleF(column.Left + inset, textTop, width - 2 * inset, column.Bottom - inset - textTop), tile, u, compact: false);
            }
            return area.Bottom;
        }

        // ---- C: the race on now large, the one before and the next small ----

        /// <summary>Returns where the tiles end.</summary>
        private static float RacesFocus(Graphics g, RectangleF area, List<RaceTile> tiles, float u)
        {
            var focus = tiles.FindIndex(t => t.Slot.State == RaceState.Now);
            if (focus < 0) focus = tiles.Count - 1;
            if (!Options.racesTrack) area.Height = Math.Min(area.Height, TextsHeight(tiles, u, compact: false) + u * 0.7f);
            var gap = u * 0.6f;
            var sideWidth = (area.Width - 2 * gap) * 0.25f;
            var middle = new RectangleF(area.Left + sideWidth + gap, area.Top, area.Width - 2 * (sideWidth + gap), area.Height);
            FocusTile(g, middle, tiles, focus, u, large: true);
            var small = u * 0.88f;
            var sideHeight = Math.Min(area.Height, (Options.racesTrack ? sideWidth : 0f) + TextsHeight(tiles, small, compact: true) + small);
            var sideTop = area.Top + (area.Height - sideHeight) / 2f;
            if (focus > 0) FocusTile(g, new RectangleF(area.Left, sideTop, sideWidth, sideHeight), tiles, focus - 1, small, large: false);
            if (focus + 1 < tiles.Count) FocusTile(g, new RectangleF(middle.Right + gap, sideTop, sideWidth, sideHeight), tiles, focus + 1, small, large: false);
            return area.Bottom;
        }

        private static void FocusTile(Graphics g, RectangleF box, List<RaceTile> tiles, int index, float u, bool large)
        {
            var tile = tiles[index];
            TileFrame(g, box, tile.Slot.State);
            var inset = Math.Max(3f, u * 0.35f);
            var textHeight = TextsHeight(tiles, u, compact: !large);
            var side = !Options.racesTrack ? 0f : Math.Max(0f, Math.Min(box.Width - 2 * inset, box.Height - textHeight - 3 * inset));
            var picture = new RectangleF(box.Left + (box.Width - side) / 2f, box.Top + inset, side, side);
            if (side > u * 2f) RouteLine(g, picture, tile, u);
            var textTop = side > u * 2f ? picture.Bottom + inset : box.Top + inset;
            TileTexts(g, new RectangleF(box.Left + inset, textTop, box.Width - 2 * inset, box.Bottom - inset - textTop), tile, u, compact: !large);
        }

        // ---- One race ----

        /// <summary>The tile's back, with a lime frame on the race on now.</summary>
        private static void TileFrame(Graphics g, RectangleF box, RaceState state)
        {
            using (var b = new SolidBrush(state == RaceState.Now ? Color.FromArgb(34, Accent) : TileBack)) g.FillRectangle(b, box);
            if (state != RaceState.Now) return;
            using (var pen = new Pen(Accent, 1.6f)) g.DrawRectangle(pen, box.Left + 0.8f, box.Top + 0.8f, box.Width - 1.6f, box.Height - 1.6f);
        }

        private static Color StateColour(RaceState state)
        {
            switch (state)
            {
                case RaceState.Now: return Accent;
                case RaceState.Done: return Good;
                case RaceState.Missed: return Color.FromArgb(0x6b, 0x75, 0x7c);
                default: return Text;
            }
        }

        /// <summary>The room for a tile's texts: a line more when a race's conditions were read (2026-12-19).</summary>
        private static float TextsHeight(List<RaceTile> tiles, float u, bool compact)
        {
            var height = compact ? u * 3.9f : u * 5.2f;
            foreach (var tile in tiles)
                if (Options.racesConditions && tile.Slot.Conditions.Any) return height + u * 1.15f;
            return height;
        }

        /// <summary>
        /// The state, the name, the kind with laps and length, and the player's best. Narrow (the list):
        /// shorter texts, and a long name on two lines when the row has room.
        /// </summary>
        private static void TileTexts(Graphics g, RectangleF box, RaceTile tile, float u, bool compact, bool narrow = false)
        {
            var slot = tile.Slot;
            var y = box.Top;
            var faded = slot.State == RaceState.Done || slot.State == RaceState.Missed;

            // The state, as a small tag.
            var tagFont = FontOf(u * 0.74f, true);
            var tag = T.Get("races.state." + slot.State) + (slot.State == RaceState.Done ? " ✓" : "");
            var tagSize = g.MeasureString(tag, tagFont);
            var tagBox = new RectangleF(box.Left, y, Math.Min(box.Width, tagSize.Width + u * 0.3f), tagSize.Height * 0.95f);
            if (slot.State == RaceState.Now)
            {
                using (var b = new SolidBrush(Accent)) g.FillRectangle(b, tagBox);
                using (var b = new SolidBrush(Color.FromArgb(0x0d, 0x0f, 0x10))) g.DrawString(tag, tagFont, b, tagBox.Left + u * 0.12f, tagBox.Top);
            }
            else
            {
                DrawText(g, tag, tagFont, StateColour(slot.State), box.Left, y);
            }
            var number = "#" + slot.Number;
            var numberFont = FontOf(u * 0.74f, false);
            DrawTextRight(g, number, numberFont, Muted, box.Right, y);
            y += tagSize.Height * 1.08f;
            if (y + u > box.Bottom + u * 0.2f) return;

            // The name.
            var nameFont = FontOf(u * (compact ? 1.0f : 1.12f), true);
            var small = FontOf(u * 0.84f, false);
            var name = slot.Route?.name ?? T.Get("races.unknown");
            var nameColour = slot.Route == null || faded ? Muted : Text;
            var twoLines = narrow && g.MeasureString(name, nameFont).Width > box.Width
                           && box.Bottom - y >= nameFont.Height * 2.2f + small.Height * 2.2f;
            if (twoLines)
            {
                var nameBox = new RectangleF(box.Left, y, box.Width, nameFont.Height * 2.3f);
                using (var b = new SolidBrush(InkOf(nameColour)))
                using (var format = new StringFormat { Trimming = StringTrimming.EllipsisWord })
                {
                    ShadowOf(g, name, nameFont, nameBox, format);
                    g.DrawString(name, nameFont, b, nameBox, format);
                }
                y += nameFont.Height * 2.12f;
            }
            else
            {
                Line(g, name, nameFont, nameColour, box.Left, y, box.Width);
                y += nameFont.Height * 1.12f;
            }
            if (y + u * 0.9f > box.Bottom + u * 0.2f) return;

            // Circuit or sprint, laps and length (in the list, the laps alone say it is a circuit).
            var parts = new List<string>();
            if ((slot.Route != null || slot.Laps.HasValue) && !(narrow && slot.Laps.HasValue)) parts.Add(T.Get(slot.IsCircuit ? "races.circuit" : "races.sprint"));
            if (slot.Laps.HasValue) parts.Add(slot.Laps == 1 ? T.Get("races.oneLap") : T.Format("races.laps", slot.Laps.Value));
            // The length in the app's distance unit (Settings › Unidades), as the HUD boxes write distances.
            if (slot.Km.HasValue) parts.Add(RaceLength(slot.Km.Value));
            var conditions = Options.racesConditions && slot.Conditions.Any;
            // In a list row with no room for their own line and the player's best, only their icons, beside the laps and the
            // length (the review of 2026-12-19: the conditions pushed the best time out under a name of two lines).
            if (conditions && narrow && parts.Count > 0 && slot.Route != null && y + small.Height * 2.24f + u * 0.9f > box.Bottom + u * 0.2f)
            {
                conditions = false;
                var text = string.Join(" · ", parts);
                var icons = ConditionsIconsWidth(g, slot.Conditions, small);
                var used = Math.Min(box.Width - icons - u * 0.5f, g.MeasureString(text, small).Width);
                Line(g, text, small, Muted, box.Left, y, used + 1f);
                ConditionsIcons(g, slot.Conditions, box.Left + used + u * 0.4f, y, small, faded);
                y += small.Height * 1.12f;
            }
            else if (parts.Count > 0)
            {
                Line(g, string.Join(" · ", parts), small, Muted, box.Left, y, box.Width);
                y += small.Height * 1.12f;
            }
            if (y + u * 0.9f > box.Bottom + u * 0.2f) return;

            // The season, the weather and the time of day, when the sign-up said them (2026-12-19).
            if (conditions)
            {
                ConditionsLine(g, slot.Conditions, box.Left + u * 0.14f, y, box.Width - u * 0.14f, small, faded ? Muted : Text, faded);
                y += small.Height * 1.12f;
                if (y + u * 0.9f > box.Bottom + u * 0.2f) return;
            }
            if (slot.Route == null) return;

            // The player's best here with the car driven last.
            var shortText = compact || narrow;
            var best = tile.Best.HasValue
                ? T.Format(shortText ? "races.bestShort" : "races.best", LapTime((float)tile.Best.Value, 3))
                : T.Get(shortText ? "races.noBestShort" : "races.noBest");
            Line(g, best, small, tile.Best.HasValue && !faded ? Text : Muted, box.Left, y, box.Width);
        }

        /// <summary>The route's line fitted in a square, north up, with where it starts and which way it goes.</summary>
        private static void RouteLine(Graphics g, RectangleF box, RaceTile tile, float u)
        {
            using (var b = new SolidBrush(Color.FromArgb(120, 7, 9, 10))) g.FillRectangle(b, box);
            var line = tile.Line;
            if (line == null || line.Count < 2)
            {
                // Not drawable yet: the route's kind, quietly.
                var font = FontOf(u * 0.78f, false);
                var text = tile.Slot.Route == null ? "?" : T.Get(tile.Slot.IsCircuit ? "races.circuit" : "races.sprint");
                DrawCentered(g, text, font, Color.FromArgb(0x6b, 0x75, 0x7c), box);
                return;
            }
            double minX = line.Min(p => p.x), maxX = line.Max(p => p.x), minY = line.Min(p => p.y), maxY = line.Max(p => p.y);
            var spread = Math.Max(maxX - minX, maxY - minY);
            if (spread <= 0) return;
            var inner = Math.Min(box.Width, box.Height) * 0.84f;
            var scale = inner / spread;
            float cx = box.Left + box.Width / 2f, cy = box.Top + box.Height / 2f;
            double mx = (minX + maxX) / 2, my = (minY + maxY) / 2;
            var points = line.Select(p => new PointF(cx + (float)((p.x - mx) * scale), cy + (float)((p.y - my) * scale))).ToList();
            if (tile.Closed) points.Add(points[0]);
            var array = points.ToArray();

            var state = tile.Slot.State;
            var colour = state == RaceState.Now ? Accent
                : state == RaceState.Later ? Color.FromArgb(235, Text)
                : state == RaceState.Done ? Color.FromArgb(200, 0x9a, 0xa1, 0xa9)
                : Color.FromArgb(150, 0x6b, 0x75, 0x7c);
            var width = Math.Max(1.6f, Math.Min(4f, box.Width * 0.028f));
            using (var casing = new Pen(Color.FromArgb(200, 7, 9, 10), width + 2.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(casing, array);
            using (var pen = new Pen(colour, width) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(pen, array);

            // The start, and a small arrow a little further on, the way the route is driven.
            var start = array[0];
            var length = 0f;
            var ahead = start;
            for (var i = 1; i < array.Length && length < inner * 0.12f; i++)
            {
                length += Distance(array[i - 1], array[i]);
                ahead = array[i];
            }
            var dx = ahead.X - start.X;
            var dy = ahead.Y - start.Y;
            var norm = (float)Math.Sqrt(dx * dx + dy * dy);
            if (norm > 0.5f)
            {
                dx /= norm;
                dy /= norm;
                var size = width * 2.2f;
                var tip = new PointF(ahead.X, ahead.Y);
                var arrow = new[]
                {
                    tip,
                    new PointF(tip.X - dx * size - dy * size * 0.6f, tip.Y - dy * size + dx * size * 0.6f),
                    new PointF(tip.X - dx * size + dy * size * 0.6f, tip.Y - dy * size - dx * size * 0.6f),
                };
                using (var b = new SolidBrush(colour)) g.FillPolygon(b, arrow);
            }
            Dot(g, start, width * 1.05f, Color.White, Math.Max(1f, width * 0.45f));
        }

        private static float Distance(PointF a, PointF b)
        {
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // ---- The car to pick ----

        private static void CarPicks(Graphics g, RectangleF box, Core.Races.RacesBoard board, float u)
        {
            using (var pen = new Pen(Border, 1f)) g.DrawLine(pen, box.Left, box.Top + u * 0.35f, box.Right, box.Top + u * 0.35f);
            var y = box.Top + u * 0.65f;

            // The button first, on the right: what is left of the line is the title's.
            var buttonFont = FontOf(u * 0.82f, true);
            var label = T.Get("races.picks.offMeta");
            var labelSize = g.MeasureString(label, buttonFont);
            var check = u * 0.85f;
            var buttonWidth = check + u * 0.45f + labelSize.Width + u * 0.5f;
            var button = new RectangleF(box.Right - buttonWidth, y - u * 0.12f, buttonWidth, Math.Max(check, labelSize.Height) + u * 0.3f);
            using (var b = new SolidBrush(board.OffMeta ? Color.FromArgb(40, Accent) : Color.FromArgb(150, 7, 9, 10))) g.FillRectangle(b, button);
            using (var pen = new Pen(board.OffMeta ? Accent : Color.FromArgb(120, 255, 255, 255), 1.2f)) g.DrawRectangle(pen, button.Left, button.Top, button.Width, button.Height);
            var box2 = new RectangleF(button.Left + u * 0.3f, button.Top + (button.Height - check) / 2f, check, check);
            if (board.OffMeta)
            {
                using (var b = new SolidBrush(Accent)) g.FillRectangle(b, box2);
                using (var pen = new Pen(Color.FromArgb(0x0d, 0x0f, 0x10), Math.Max(1.5f, check * 0.16f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box2.Left + check * 0.2f, box2.Top + check * 0.52f),
                        new PointF(box2.Left + check * 0.42f, box2.Top + check * 0.74f),
                        new PointF(box2.Left + check * 0.8f, box2.Top + check * 0.28f),
                    });
            }
            else
            {
                using (var pen = new Pen(Color.FromArgb(200, 255, 255, 255), 1.2f)) g.DrawRectangle(pen, box2.Left, box2.Top, box2.Width, box2.Height);
            }
            DrawText(g, label, buttonFont, board.OffMeta ? Accent : Text, box2.Right + u * 0.4f, button.Top + (button.Height - labelSize.Height) / 2f);
            // A little room around it, so a quick click still lands.
            RacesButton = RectangleF.Inflate(button, 3f, 3f);

            // The class read on the screen is on the box's top; another one is said here.
            var titleFont = FontOf(u * 0.78f, true);
            var title = T.Get("races.picks.title");
            if (board.Class == null) title += " · " + T.Get("races.picks.allClasses");
            else if (board.ClassFromCar) title += " · " + T.Format("races.picks.classCar", board.Class);
            Line(g, title, titleFont, Muted, box.Left, y + (button.Height - titleFont.Height) / 2f - u * 0.12f, button.Left - u * 0.5f - box.Left);
            y = button.Bottom + u * 0.35f;

            var normal = FontOf(u * 0.95f, false);
            var bold = FontOf(u * 0.95f, true);
            var small = FontOf(u * 0.8f, false);
            if (board.Picks.Count == 0)
            {
                Line(g, T.Get(board.OffMeta ? "races.picks.noneOffMeta" : "races.picks.none"), small, Muted, box.Left, y, box.Width);
                return;
            }
            // What the times are (the owner, 2026-12-08, did not know what "7:08.1" was): each car's best
            // on each route, a circuit's lap times its laps, added up over the championship.
            Line(g, T.Format("races.picks.how", board.Picks[0].Row.Of), small, Muted, box.Left, y, box.Width);
            y += small.Height * 1.2f;
            var rowHeight = u * 1.45f;
            var room = Math.Max(1, (int)((box.Bottom - y + u * 0.2f) / rowHeight));
            for (var i = 0; i < Math.Min(room, board.Picks.Count); i++)
            {
                var pick = board.Picks[i];
                var row = pick.Row;
                var textY = y + (rowHeight - normal.Height) / 2f;
                var rank = (i + 1).ToString(CultureInfo.InvariantCulture);
                DrawText(g, rank, bold, i == 0 ? Accent : Muted, box.Left, textY);
                var left = box.Left + u * 1.3f;
                string time;
                if (!row.Complete) time = T.Format("races.picks.routes", row.Routes, row.Of);
                else if (row.Gap <= 0.0005) time = LapTime((float)row.Seconds);
                else time = "+" + row.Gap.ToString("0.0", T.Culture) + " s";
                var timeFont = row.Complete ? normal : small;
                var timeWidth = g.MeasureString(time, timeFont).Width;
                DrawText(g, time, timeFont, row.Complete ? (i == 0 ? Text : Muted) : Muted, box.Right - timeWidth, y + (rowHeight - timeFont.Height) / 2f);
                var nameRight = box.Right - timeWidth - u * 0.5f;
                if (pick.Meta && !board.OffMeta)
                {
                    var metaFont = FontOf(u * 0.62f, true);
                    var metaText = T.Get("races.picks.meta");
                    var metaSize = g.MeasureString(metaText, metaFont);
                    var metaBox = new RectangleF(nameRight - metaSize.Width - u * 0.2f, y + (rowHeight - metaSize.Height) / 2f, metaSize.Width + u * 0.2f, metaSize.Height);
                    using (var pen = new Pen(Warn, 1f)) g.DrawRectangle(pen, metaBox.Left, metaBox.Top, metaBox.Width, metaBox.Height);
                    DrawText(g, metaText, metaFont, Warn, metaBox.Left + u * 0.1f, metaBox.Top);
                    nameRight = metaBox.Left - u * 0.35f;
                }
                // Only names the app stands by (2026-12-12): a guess from the save's tunes with a small "?",
                // like the car box; a number with no name to trust, muted.
                var nameFont = i == 0 ? bold : normal;
                var nameColor = pick.Unnamed ? Muted : i == 0 ? Text : Color.FromArgb(225, Text);
                if (pick.Guess)
                {
                    var mark = FontOf(u * 0.62f, true);
                    var nameRoom = nameRight - left - g.MeasureString("?", mark).Width;
                    var used = Math.Min(nameRoom, g.MeasureString(pick.Name, nameFont).Width);
                    Line(g, pick.Name, nameFont, nameColor, left, textY, nameRoom);
                    if (nameRoom > 4f) DrawText(g, "?", mark, Muted, left + used, textY + (nameFont.Height - mark.Height) * 0.8f);
                }
                else
                {
                    Line(g, pick.Name, nameFont, nameColor, left, textY, nameRight - left);
                }
                y += rowHeight;
            }
        }
    }
}
