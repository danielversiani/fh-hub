using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The upcoming races as a card (the owner, 2026-12-19, after the demo: "o de próximas corridas tem que ter opção de ver o
    /// desenho da pista, e aproveitar pra adicionar aqui através da leitura da tela qual o estado da pista"): the race on now
    /// with its track in dots, its class, what it is and its season, weather and time of day; the others as rows; the car to
    /// pick under a hairline. The three formats keep their meaning: a list, side by side, and the race on now in focus.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The cards' words (the demo's #d6d1c9), between the light text and the muted labels.</summary>
        private static readonly Color CardWordsColour = Color.FromArgb(0xd6, 0xd1, 0xc9);

        // ---- The card ----

        private static void CardRaces(Graphics g, Rectangle r, RacesBoard? board)
        {
            if (board == null)
            {
                CardLabel(g, r);
                return;
            }
            // While its corner is dragged, at every size once and never again: straight to the box, so the pictures kept for
            // the other boxes stay. The same where DrawKept keeps none.
            if (Resizing || !KeepStill || !g.Transform.IsIdentity)
            {
                CardRacesFace(g, r, board);
                return;
            }
            // Nothing in it moves: drawn once, and again when what it shows changes; where its button is goes with the picture.
            DrawKept(g, "races", r, CardRacesKey(r, board), kg =>
            {
                RacesButton = null;
                CardRacesFace(kg, r, board);
                // As many as the pictures kept, at most: a place whose picture went is written again with the next one.
                if (CardButtons.Count >= 64) CardButtons.Clear();
                CardButtons[r.Size] = RacesButton;
            });
            if (!CardButtons.TryGetValue(r.Size, out var button))
            {
                // Its place was cleared with the old ones: drawn once more.
                CardRacesFace(g, r, board);
                CardButtons[r.Size] = button = RacesButton;
            }
            RacesButton = button;
        }

        /// <summary>
        /// Where the "off-meta only" button is in the card last kept at each size (<see cref="DrawKept"/>), null for a card
        /// without one. On the window's thread, like every painting of the boxes, OBS's pictures included.
        /// </summary>
        private static readonly Dictionary<Size, RectangleF?> CardButtons = new Dictionary<Size, RectangleF?>();

        /// <summary>
        /// A line by its points, not by its list: the made-up championship (placing the boxes, the settings' example) comes
        /// with new lists at every picture, and the card was drawn again each time.
        /// </summary>
        private static int LineKey(List<(double x, double y)>? line)
        {
            if (line == null) return 0;
            unchecked
            {
                var hash = 17 + line.Count;
                foreach (var (x, y) in line) hash = (hash * 31 + x.GetHashCode()) * 31 + y.GetHashCode();
                return hash;
            }
        }

        /// <summary>Everything the card's picture depends on, for <see cref="DrawKept"/> (which adds the text's look).</summary>
        private static string CardRacesKey(Rectangle r, RacesBoard board)
        {
            var key = new StringBuilder(400);
            void Add(object? value) => key.Append(value).Append('|');
            Add(r.X);
            Add(r.Y);
            Add(T.Portuguese);
            Add(ShownUnits.distance);
            Add(_shadow);
            Add(Options.races);
            Add(Options.racesTrack);
            Add(Options.racesConditions);
            Add(CardAccent.ToArgb());
            Add(Good.ToArgb());
            Add(Warn.ToArgb());
            Add(board.View.Over);
            Add(board.View.Class);
            Add(board.View.Pi);
            foreach (var tile in board.Tiles)
            {
                var slot = tile.Slot;
                Add(slot.Number);
                Add(slot.Route?.id);
                Add(slot.State);
                Add(slot.Km);
                Add(slot.Laps);
                Add(slot.Conditions);
                Add(tile.Closed);
                Add(tile.Best);
                Add(LineKey(tile.Line));
                Add(tile.Tune?.Name);
                Add(tile.Tune?.OnCar);
            }
            Add(board.ShowPicks);
            if (!board.ShowPicks) return key.ToString();
            Add(board.OffMeta);
            Add(board.Class);
            Add(board.ClassFromCar);
            foreach (var pick in board.Picks)
            {
                Add(pick.Name);
                Add(pick.Meta);
                Add(pick.Guess);
                Add(pick.Unnamed);
                Add(pick.Row.Seconds);
                Add(pick.Row.Gap);
                Add(pick.Row.Routes);
                Add(pick.Row.Of);
            }
            return key.ToString();
        }

        private static void CardRacesFace(Graphics g, Rectangle r, RacesBoard board)
        {
            var pad = Pad(r);
            var labelSize = CardLabelSize(r);
            var middle = r.Top + pad * 0.6f + CardLabelFont(labelSize).GetHeight(g) / 2f;
            // "Read on screen" at the right, or that it is over; a narrow card keeps its label whole instead.
            var pill = T.Get(board.View.Over ? "races.card.over" : "races.card.read");
            var room = r.Width - pad * 1.7f - labelSize * 0.7f - TrackedWidth(g, CardLabelText(null), CardLabelFont(labelSize), labelSize * TextScale * CardTracking);
            var pillSize = labelSize * 0.92f;
            if (CardPillWidth(g, pill, pillSize) > room) pillSize = labelSize * 0.78f;
            // The label gives up the air between its letters first.
            var air = (CardLabelText(null).Length - 1) * labelSize * TextScale * CardTracking;
            var limit = 0f;
            if (CardPillWidth(g, pill, pillSize) <= room + air)
                limit = CardPill(g, r.Right - pad * 0.7f, middle, pill, board.View.Over ? Good : CardAccent, pillSize) - labelSize * 0.7f;
            CardLabel(g, r, limit: limit);

            var top = middle + labelSize * 0.95f + pad * 0.7f;
            var body = new RectangleF(r.Left + pad, top, r.Width - 2 * pad, r.Bottom - pad * 0.9f - top);
            if (board.Tiles.Count == 0 || body.Height < 16f) return;
            // Three columns in a narrow box would cut every text, and in a tall one leave half of it empty. There the same two
            // formats go down the box (the agent's suggestion, 2026-12-19): equal tiles in order, or the race on now over the
            // two beside it. A box too low for that shows the list.
            var tall = body.Width < Math.Min(3, board.Tiles.Count) * 125f || body.Width < body.Height * (board.ShowPicks ? 0.8f : 1.2f);
            var focus = Options.Races == RacesModel.Focus;
            if (Options.Races == RacesModel.List) CardList(g, body, board);
            else if (!tall) CardColumns(g, body, board, focus);
            else if (!(focus && CardNow(board.Tiles) >= 0 && board.Tiles.Count > 1 ? CardFocusDown(g, body, board) : CardTilesDown(g, body, board))) CardList(g, body, board);
        }

        private static float CardPillWidth(Graphics g, string text, float size) =>
            TrackedWidth(g, text.ToUpper(T.Culture), CardLabelFont(size), size * 0.1f) + size * 3.2f;

        private static int CardNow(List<RaceTile> tiles)
        {
            for (var i = 0; i < tiles.Count; i++)
                if (tiles[i].Slot.State == RaceState.Now) return i;
            return -1;
        }

        private static void Hairline(Graphics g, RectangleF area, float y)
        {
            using (var pen = new Pen(CardLine, 1f)) g.DrawLine(pen, area.Left, y, area.Right, y);
        }

        // ---- B: the race on now, and the others as rows ----

        private static void CardList(Graphics g, RectangleF body, RacesBoard board)
        {
            var tiles = board.Tiles;
            var now = CardNow(tiles);
            var picks = board.ShowPicks ? Math.Max(1, Math.Min(CarPick.Shown, board.Picks.Count)) : 0;
            // A low wide card: the race on now at the left, the rest at the right.
            var wide = now >= 0 && body.Width > body.Height * 1.35f && body.Width > 430f;
            var s = wide ? Math.Min(body.Width / 45f, body.Height / 22f) : Math.Min(body.Width / (Options.racesTrack ? 22.5f : 19f), body.Height / (picks > 0 ? 31f : 22f));
            // The card's words follow the box (2026-12-21: from 10 px, no hard ceiling: SoftCap).
            s = Math.Max(MinWords, SoftCap(s, 17f));
            var gap = s * 0.75f;

            // The ones to come in their order, then the ones behind, quieter.
            var order = new List<RaceTile>(tiles.Count);
            foreach (var t in tiles)
                if (t.Slot.State == RaceState.Later) order.Add(t);
            foreach (var t in tiles)
                if (Behind(t.Slot.State)) order.Add(t);

            var area = body;
            if (wide)
            {
                var left = new RectangleF(body.Left, body.Top, (float)Math.Floor(body.Width * 0.42f), body.Height);
                CardStack(g, left, tiles[now], board, s, large: true);
                var x = left.Right + s * 0.9f;
                using (var pen = new Pen(CardLine, 1f)) g.DrawLine(pen, x, body.Top + s * 0.2f, x, body.Bottom);
                area = new RectangleF(x + s * 0.9f, body.Top, body.Right - x - s * 0.9f, body.Height);
            }
            var block = now >= 0 && !wide ? tiles[now] : null;

            // What each part needs at the least; the cars give way first, then the rows, then the block's last lines.
            var drawing = Options.racesTrack ? (float)Math.Floor(area.Width * 0.35f) : 0f;
            var textsLeft = drawing > 0f ? drawing + s * 0.9f : 0f;
            var beside = block == null ? 0f : Math.Max(drawing * 0.68f, CardTexts(g, new RectangleF(0, 0, area.Width - textsLeft, 999f), block, board, s, large: true, draw: false));
            var rowHeight = order.Count > 0 ? CardRowHeight(s, 2) : 0f;
            var rowGap = s * 0.55f;
            var gaps = (block != null && order.Count > 0 ? 2f * gap : 0f) + (picks > 0 ? 2f * gap : 0f) + Math.Max(0, order.Count - 1) * rowGap;
            float Need() => beside + order.Count * rowHeight + gaps + CardPicksHeight(s, picks);
            while (picks > 1 && Need() > area.Height) picks--;
            var spare = area.Height - Need();
            if (spare < 0f && order.Count > 0)
            {
                rowHeight = Math.Max(CardRowHeight(s, 1), rowHeight + spare / order.Count);
                spare = area.Height - Need();
            }
            if (spare < 0f)
            {
                beside = Math.Max(Math.Min(beside, s * 2f), beside + spare);
                spare = 0f;
            }
            // What is left: a third line in the rows, the drawing large over the block, a fourth line, then air.
            void Grow(float height)
            {
                var more = order.Count * (height - rowHeight);
                if (more <= 0f || more > spare + 0.5f) return;
                rowHeight = height;
                spare = Math.Max(0f, spare - more);
            }
            Grow(CardRowHeight(s, 3));
            var blockHeight = beside;
            var stacked = false;
            if (block != null && Options.racesTrack && CardDraws(block))
            {
                var texts = CardTexts(g, new RectangleF(0, 0, area.Width, 999f), block, board, s, large: true, draw: false) + s * 0.8f;
                var room = Math.Min(beside + spare - texts, area.Width * (picks > 0 ? 0.6f : 0.75f));
                if (room >= area.Width * 0.31f)
                {
                    stacked = true;
                    spare -= room + texts - beside;
                    blockHeight = room + texts;
                }
            }
            Grow(CardRowHeight(s, 4));
            if (order.Count > 0 && Options.racesTrack) Grow(Math.Min(rowHeight + spare / order.Count, s * (block == null ? 12f : 8f)));
            var air = Math.Min(s * 0.8f, spare / 6f);

            var y = area.Top;
            if (block != null)
            {
                var box = new RectangleF(area.Left, y, area.Width, blockHeight);
                if (stacked) CardStack(g, box, block, board, s, large: true);
                else
                {
                    if (drawing > 0f) CardRoute(g, new RectangleF(box.Left, box.Top, drawing, box.Height), block, s);
                    var texts = new RectangleF(box.Left + textsLeft, box.Top, box.Width - textsLeft, box.Height);
                    texts.Y += Math.Max(0f, (box.Height - CardTexts(g, texts, block, board, s, large: true, draw: false)) / 2f);
                    texts.Height = box.Bottom - texts.Y;
                    CardTexts(g, texts, block, board, s, large: true, draw: true);
                }
                y += blockHeight;
                if (order.Count > 0)
                {
                    y += gap + air;
                    Hairline(g, area, y);
                    y += gap + air;
                }
            }
            for (var i = 0; i < order.Count; i++)
            {
                CardRow(g, new RectangleF(area.Left, y, area.Width, rowHeight), order[i], board, s);
                y += rowHeight + (i + 1 < order.Count ? rowGap + air * 0.5f : 0f);
            }
            if (picks == 0) return;
            y += gap + air;
            Hairline(g, area, y);
            y += gap;
            CardPicks(g, new RectangleF(area.Left, y, area.Width, area.Bottom - y), board, s, picks);
        }

        // ---- A and C in a tall box ----

        /// <summary>
        /// The races in order as equal tiles, one under the other: the drawing at the left, the texts beside it. False, with
        /// nothing drawn, when the box is too low for them.
        /// </summary>
        private static bool CardTilesDown(Graphics g, RectangleF body, RacesBoard board)
        {
            var tiles = board.Tiles;
            var now = CardNow(tiles);
            var picks = board.ShowPicks ? Math.Max(1, Math.Min(CarPick.Shown, board.Picks.Count)) : 0;
            var s = Math.Max(MinWords, SoftCap(Math.Min(body.Width / (Options.racesTrack ? 22.5f : 19f), body.Height / (tiles.Count * 7.5f + (picks > 0 ? 12f : 0f))), 17f));
            var gap = s * 0.7f;
            var gaps = (tiles.Count - 1 + (picks > 0 ? 1 : 0)) * 2f * gap;
            var heights = new float[tiles.Count];
            var drawing = 0f;
            // The room each tile's texts take beside a drawing of this share of the width.
            float Need(float share)
            {
                drawing = Options.racesTrack ? (float)Math.Floor(body.Width * share) : 0f;
                var all = 0f;
                for (var i = 0; i < tiles.Count; i++)
                    all += heights[i] = CardTexts(g, new RectangleF(0, 0, body.Width - TextsLeft(), 999f), tiles[i], board, s, i == now, draw: false);
                return all;
            }
            float TextsLeft() => drawing > 0f ? drawing + s * 0.9f : 0f;
            float Room() => body.Height - gaps - CardPicksHeight(s, picks);
            var need = Need(0.35f);
            while (picks > 3 && need > Room()) picks--;
            if (Options.racesTrack && Room() - need > tiles.Count * s * 3f)
            {
                need = Need(0.44f);
                if (need > Room()) need = Need(0.35f);
            }
            while (picks > 1 && need * 0.8f > Room()) picks--;
            // Too little even without the last lines of each.
            if (Room() < tiles.Count * s * 4.6f) return false;
            var spare = Room() - need;
            if (spare < 0f)
                for (var i = 0; i < heights.Length; i++) heights[i] += spare / heights.Length;
            else if (Options.racesTrack)
            {
                // What is left goes to the drawings, as far as their width lets them grow, then to air.
                var more = Math.Min(spare / tiles.Count, drawing * 1.15f - need / tiles.Count);
                if (more > 0f)
                {
                    for (var i = 0; i < heights.Length; i++) heights[i] += more;
                    spare -= more * tiles.Count;
                }
            }
            var air = Math.Max(0f, spare) / ((tiles.Count - 1 + (picks > 0 ? 1 : 0)) * 2 + 2);
            var y = body.Top + air;
            for (var i = 0; i < tiles.Count; i++)
            {
                var box = new RectangleF(body.Left, y, body.Width, heights[i]);
                if (drawing > 0f) CardRoute(g, new RectangleF(box.Left, box.Top, drawing, box.Height), tiles[i], s);
                var texts = new RectangleF(box.Left + TextsLeft(), box.Top, box.Width - TextsLeft(), box.Height);
                texts.Y += Math.Max(0f, (box.Height - CardTexts(g, texts, tiles[i], board, s, i == now, draw: false)) / 2f);
                texts.Height = box.Bottom - texts.Y;
                CardTexts(g, texts, tiles[i], board, s, i == now, draw: true);
                y += heights[i] + gap + air;
                if (i + 1 == tiles.Count && picks == 0) break;
                Hairline(g, body, y);
                y += gap + air;
            }
            if (picks > 0) CardPicks(g, new RectangleF(body.Left, y, body.Width, body.Bottom - y), board, s, picks);
            return true;
        }

        /// <summary>
        /// The race on now large across the box, and the two beside it in the championship small under it, side by side. False,
        /// with nothing drawn, when the box is too low for them.
        /// </summary>
        private static bool CardFocusDown(Graphics g, RectangleF body, RacesBoard board)
        {
            var tiles = board.Tiles;
            var now = CardNow(tiles);
            var first = Math.Max(0, Math.Min(tiles.Count - 3, now - 1));
            var beside = new List<RaceTile>(2);
            for (var i = first; i < Math.Min(first + 3, tiles.Count); i++)
                if (i != now) beside.Add(tiles[i]);
            var picks = board.ShowPicks ? Math.Max(1, Math.Min(CarPick.Shown, board.Picks.Count)) : 0;
            var s = Math.Max(MinWords, SoftCap(Math.Min(body.Width / 22.5f, body.Height / (picks > 0 ? 36f : 25f)), 17f));
            var small = Math.Max(MinWords, s * 0.92f);
            var gutter = s * 1.6f;
            var half = (body.Width - gutter) / 2f;
            var gap = s * 0.75f;
            var texts = CardTexts(g, new RectangleF(0, 0, body.Width, 999f), tiles[now], board, s, large: true, draw: false);
            var under = 0f;
            foreach (var tile in beside) under = Math.Max(under, CardTexts(g, new RectangleF(0, 0, half, 999f), tile, board, small, large: false, draw: false));
            float Room() => body.Height - texts - under - 2f * gap - (picks > 0 ? 2f * gap + CardPicksHeight(s, picks) : 0f);
            while (picks > 3 && Room() < (Options.racesTrack ? s * 13f : 0f)) picks--;
            while (picks > 1 && Room() < (Options.racesTrack ? s * 8.5f : 0f)) picks--;
            var room = Room();
            if (room < (Options.racesTrack ? s * 7f : 0f)) return false;
            float large = 0f, little = 0f;
            if (Options.racesTrack)
            {
                // The large drawing about twice the small ones' height, each with air under it.
                little = Math.Min(half * 0.8f, (room - s * 1.6f) * 0.36f);
                large = Math.Min(body.Width * 0.72f, room - s * 1.6f - little);
                room -= large + little + s * 1.6f;
                large += s * 0.8f;
                little += s * 0.8f;
            }
            var air = Math.Max(0f, room) / (picks > 0 ? 6f : 4f);
            var y = body.Top + air;
            CardStack(g, new RectangleF(body.Left, y, body.Width, large + texts), tiles[now], board, s, large: true);
            y += large + texts + gap + air;
            Hairline(g, body, y);
            y += gap + air;
            for (var i = 0; i < beside.Count; i++)
                CardStack(g, new RectangleF(body.Left + i * (half + gutter), y, half, little + under), beside[i], board, small, large: false);
            if (beside.Count > 1)
                using (var pen = new Pen(CardLine, 1f)) g.DrawLine(pen, body.Left + half + gutter / 2f, y, body.Left + half + gutter / 2f, y + little + under);
            y += little + under;
            if (picks == 0) return true;
            y += gap + air;
            Hairline(g, body, y);
            y += gap;
            CardPicks(g, new RectangleF(body.Left, y, body.Width, body.Bottom - y), board, s, picks);
            return true;
        }

        // ---- A and C: columns ----

        /// <summary>The races in order, side by side; in focus, the one on now takes more than double the others' width.</summary>
        private static void CardColumns(Graphics g, RectangleF body, RacesBoard board, bool focus)
        {
            var tiles = board.Tiles;
            var now = CardNow(tiles);
            // In focus only three fit: the one on now with its neighbours, or the two after or before it (the agent's suggestion).
            int first = 0, count = tiles.Count;
            if (focus && count > 3)
            {
                first = Math.Max(0, Math.Min(count - 3, (now < 0 ? count - 1 : now) - 1));
                count = 3;
            }
            var picks = board.ShowPicks ? Math.Max(1, Math.Min(CarPick.Shown, board.Picks.Count)) : 0;
            var weight = focus && now >= 0 ? 2.3f : 1f;
            var units = count - 1 + weight;
            var s = Math.Max(MinWords, SoftCap(Math.Min(body.Width / (units * 15f), body.Height / ((picks > 0 ? 25f : 14f) - (Options.racesTrack ? 0f : 5f))), 17f));
            var gutter = s * 2f;
            var unit = (body.Width - gutter * (count - 1)) / units;
            float Width(int i) => first + i == now ? unit * weight : unit;
            float Size(int i) => focus && first + i != now ? Math.Max(MinWords, s * 0.9f) : s;

            var texts = 0f;
            for (var i = 0; i < count; i++)
                texts = Math.Max(texts, CardTexts(g, new RectangleF(0, 0, Width(i), 999f), tiles[first + i], board, Size(i), first + i == now, draw: false));
            while (picks > 1 && CardPicksHeight(s, picks) > body.Height - texts - s * 1.5f - (Options.racesTrack ? s * 6f : 0f)) picks--;
            var picksHeight = picks > 0 ? CardPicksHeight(s, picks) + s * 1.5f : 0f;
            var height = Math.Min(body.Height - picksHeight, texts + (Options.racesTrack ? s * 0.8f + Math.Min(Width(Math.Max(0, now - first)) * 0.8f, body.Width * 0.4f) : 0f));
            // The air left over goes around the columns.
            var spare = Math.Max(0f, body.Height - picksHeight - height);
            var top = body.Top + Math.Min(s * 1.2f, spare / 3f);

            var x = body.Left;
            for (var i = 0; i < count; i++)
            {
                CardStack(g, new RectangleF(x, top, Width(i), height), tiles[first + i], board, Size(i), first + i == now);
                x += Width(i);
                if (i + 1 == count) break;
                using (var pen = new Pen(CardLine, 1f)) g.DrawLine(pen, x + gutter / 2f, top + s * 0.2f, x + gutter / 2f, top + height);
                x += gutter;
            }
            if (picks == 0) return;
            var y = top + height + s * 0.75f + Math.Min(s * 1.2f, spare / 3f);
            Hairline(g, body, y);
            CardPicks(g, new RectangleF(body.Left, y + s * 0.75f, body.Width, body.Bottom - y - s * 0.75f), board, s, picks);
        }

        // ---- One race ----

        /// <summary>The drawing over the texts, with what the texts leave of the box's height.</summary>
        private static void CardStack(Graphics g, RectangleF box, RaceTile tile, RacesBoard board, float s, bool large)
        {
            var y = box.Top;
            if (Options.racesTrack)
            {
                var room = box.Height - s * 0.8f - CardTexts(g, new RectangleF(0, 0, box.Width, 999f), tile, board, s, large, draw: false);
                if (room >= s * 2.4f)
                {
                    CardRoute(g, new RectangleF(box.Left, y, box.Width, room), tile, s);
                    y += room + s * 0.8f;
                }
            }
            CardTexts(g, new RectangleF(box.Left, y, box.Width, box.Bottom - y), tile, board, s, large, draw: true);
        }

        private static bool Behind(RaceState state) => state == RaceState.Done || state == RaceState.Missed;

        private static string CardStateText(RaceState state)
        {
            switch (state)
            {
                case RaceState.Now: return T.Get("races.card.now");
                case RaceState.Done: return T.Get("races.card.done");
                case RaceState.Missed: return T.Get("races.card.missed");
                default: return T.Get("races.card.later");
            }
        }

        /// <summary>"2ª" ("2nd"): a race's place in the championship.</summary>
        private static string RaceNumber(int n) => n.ToString(CultureInfo.InvariantCulture) + (T.Portuguese ? "ª" : Ordinal(n));

        /// <summary>
        /// A race's lines: its state, its class and name, its length with its surface and laps, its conditions, and the
        /// player's best, with a tune that serves the race on now. What does not fit the box's height is left out: the tune,
        /// the best, then the length, then the conditions.
        /// Returns the height they take; with <paramref name="draw"/> false only that.
        /// </summary>
        private static float CardTexts(Graphics g, RectangleF box, RaceTile tile, RacesBoard board, float s, bool large, bool draw)
        {
            var slot = tile.Slot;
            var behind = Behind(slot.State);
            var small = FontOf(s * (large ? 1f : 0.96f), false);
            var nameFont = FontOf(s * (large ? 1.22f : 1.08f), true);
            var labelSize = Math.Max(8.5f, s * 0.74f);
            var line = small.GetHeight(g) * 1.12f;

            var name = slot.Route?.name ?? T.Get("races.unknown");
            var nameWidth = WordsWidth(g, name, nameFont) + 2f;
            var cls = behind ? null : board.View.Class;
            var badge = s * (large ? 1.75f : 1.45f);
            var badgeWidth = cls == null ? 0f : CardBadgeWidth(g, badge, cls, board.View.Pi) + s * 0.6f;
            // The class beside the name, or up on the state's line when the name needs the room.
            var up = cls != null && badgeWidth + nameWidth > box.Width;
            if (up)
            {
                badge = s * 1.35f;
                badgeWidth = CardBadgeWidth(g, badge, cls!, board.View.Pi);
            }
            var two = (up ? nameWidth : badgeWidth + nameWidth) > box.Width;
            var stateHeight = Math.Max(labelSize * 1.5f, up ? badge : 0f) + s * 0.4f;
            var nameHeight = two ? nameFont.GetHeight(g) * 2f : Math.Max(nameFont.GetHeight(g), cls != null && !up ? badge : 0f);

            var details = CardDetails(g, slot, small, box.Width);
            var conditions = Options.racesConditions && slot.Conditions.Any;
            var best = slot.Route != null;
            var tune = large && slot.State == RaceState.Now ? tile.Tune : null;
            var least = stateHeight + nameHeight + s * 0.3f;
            float Height() => least + ((details.Length > 0 ? 1 : 0) + (conditions ? 1 : 0) + (best ? 1 : 0) + (tune != null ? 1 : 0)) * line;
            if (Height() > box.Height + 2f) tune = null;
            if (Height() > box.Height + 2f) best = false;
            if (conditions && Height() > box.Height + 2f) details = "";
            if (Height() > box.Height + 2f) conditions = false;
            if (Height() > box.Height + 2f) details = "";
            if (!draw) return Height();

            // The state: a dot in the accent on the race on now, a check on the ones done.
            var y = box.Top;
            var labelFont = CardLabelFont(labelSize);
            var stateMiddle = y + (stateHeight - s * 0.4f) / 2f;
            var x = box.Left;
            if (slot.State == RaceState.Now)
            {
                var d = labelSize * 0.75f;
                using (var b = new SolidBrush(CardAccent)) g.FillEllipse(b, x, stateMiddle - d / 2f, d, d);
                x += d + labelSize * 0.7f;
            }
            else if (slot.State == RaceState.Done)
            {
                CheckMark(g, x, stateMiddle, labelSize, Good);
                x += labelSize * 1.8f;
            }
            var word = CardStateText(slot.State).ToUpper(T.Culture);
            var place = slot.State == RaceState.Now ? T.Format("races.card.of", slot.Number, board.Tiles.Count).ToUpper(T.Culture) : RaceNumber(slot.Number);
            var state = slot.State == RaceState.Now ? word + "  " + place : place + "  " + word;
            var limit = (up ? box.Right - badgeWidth - s * 0.5f : box.Right) - x;
            var tracking = labelSize * 0.1f;
            if (TrackedWidth(g, state, labelFont, tracking) > limit) tracking = 0f;
            if (TrackedWidth(g, state, labelFont, tracking) > limit) state = slot.State == RaceState.Now ? word : place;
            TrackedText(g, state, labelFont, slot.State == RaceState.Now ? CardText : CardMuted, x, stateMiddle - labelFont.GetHeight(g) / 2f, tracking);
            if (up) CardBadge(g, box.Right - badgeWidth, stateMiddle - badge / 2f, badge, cls!, board.View.Pi);
            y += stateHeight;

            var colour = slot.Route == null || behind ? CardMuted : CardText;
            if (two) WrappedName(g, name, nameFont, colour, new RectangleF(box.Left, y, box.Width, nameHeight + 2f));
            else
            {
                var left = box.Left;
                if (cls != null && !up)
                {
                    CardBadge(g, left, y + (nameHeight - badge) / 2f, badge, cls, board.View.Pi);
                    left += badgeWidth;
                }
                OneLine(g, name, nameFont, colour, left, y + (nameHeight - nameFont.GetHeight(g)) / 2f, box.Right - left);
            }
            y += nameHeight + s * 0.3f;

            if (details.Length > 0)
            {
                OneLine(g, details, small, behind ? CardMuted : CardWordsColour, box.Left, y, box.Width);
                y += line;
            }
            if (conditions)
            {
                ConditionsLine(g, slot.Conditions, box.Left, y, box.Width, small, behind ? CardMuted : CardWordsColour, behind);
                y += line;
            }
            if (best)
            {
                CardBest(g, tile, small, box.Left, y, box.Width, behind);
                y += line;
            }
            if (tune != null)
            {
                // The demo's line, in the good colour for the tune on the car; another of the site's for it, in the plain words'.
                var text = T.Format(tune.OnCar ? "races.card.tuneOn" : "races.card.tune", tune.Name);
                // Too wide, the name loses its end, never the word that says it serves.
                for (var keep = tune.Name.Length; tune.OnCar && keep > 4 && WordsWidth(g, text, small) > box.Width; keep--)
                    text = T.Format("races.card.tuneShort", keep == tune.Name.Length ? tune.Name : tune.Name.Substring(0, keep).TrimEnd() + "…");
                OneLine(g, text, small, tune.OnCar ? Good : CardWordsColour, box.Left, y, box.Width);
            }
            return Height();
        }

        private static float WordsWidth(Graphics g, string text, Font font) => g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic).Width;

        private static void WrappedName(Graphics g, string name, Font font, Color colour, RectangleF area)
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter })
            {
                ShadowOf(g, name, font, area, format);
                using (var b = new SolidBrush(InkOf(colour))) g.DrawString(name, font, b, area, format);
            }
        }

        /// <summary>The player's best here with the car driven last, or that there is none.</summary>
        private static void CardBest(Graphics g, RaceTile tile, Font font, float x, float y, float width, bool behind)
        {
            var text = tile.Best.HasValue ? T.Format("races.card.best", LapTime((float)tile.Best.Value, 3)) : T.Get(tile.Slot.IsCircuit ? "races.card.noBest" : "races.card.noBestRun");
            if (WordsWidth(g, text, font) > width)
                text = tile.Best.HasValue ? T.Format("races.bestShort", LapTime((float)tile.Best.Value, 3)) : T.Get("races.noBestShort");
            OneLine(g, text, font, tile.Best.HasValue && !behind ? CardText : CardMuted, x, y, width);
        }

        /// <summary>
        /// "9,6 km · Asfalto · 3 voltas": what is known of it. Too wide, the surface goes first, then the length: the laps stay whole.
        /// </summary>
        private static string CardDetails(Graphics g, RaceSlot slot, Font font, float width)
        {
            var km = !slot.Km.HasValue ? "" : RaceLength(slot.Km.Value);
            var kind = RaceSurfaces.Of(slot.Route);
            var surface = kind == RaceSurface.Unknown ? "" : T.Get("races.surface." + kind);
            var laps = slot.Laps.HasValue ? (slot.Laps == 1 ? T.Get("races.oneLap") : T.Format("races.laps", slot.Laps.Value))
                : slot.Route != null ? T.Get(slot.IsCircuit ? "races.circuit" : "races.sprint") : "";
            var text = Join(km, surface, laps);
            if (WordsWidth(g, text, font) <= width) return text;
            text = Join(km, "", laps);
            return WordsWidth(g, text, font) <= width || laps.Length == 0 ? text : laps;
        }

        private static float CardRowHeight(float s, int lines) => s * (1.5f + (lines - 1) * 1.3f);

        /// <summary>
        /// One of the other races as a row, after the demo: its number, a small drawing, its name over its conditions (then
        /// its length and the player's best, as the row's height allows), and the class at the right, or that it is behind.
        /// </summary>
        private static void CardRow(Graphics g, RectangleF row, RaceTile tile, RacesBoard board, float s)
        {
            var slot = tile.Slot;
            var behind = Behind(slot.State);
            var labelSize = Math.Max(8.5f, s * 0.76f);
            var labelFont = CardLabelFont(labelSize);
            var middle = row.Top + row.Height / 2f;
            TrackedText(g, RaceNumber(slot.Number), labelFont, CardMuted, row.Left, middle - labelFont.GetHeight(g) / 2f, 0f);
            var left = row.Left + TrackedWidth(g, RaceNumber(2), labelFont, 0f) + s * 0.6f;
            if (Options.racesTrack)
            {
                var width = Math.Min(row.Width * (row.Height > s * 8f ? 0.32f : 0.24f), Math.Max(s * 3.2f, row.Height * 1.25f));
                CardRoute(g, new RectangleF(left, row.Top, width, row.Height), tile, s);
                left += width + s * 0.75f;
            }
            // At the right, the class, or a check on a race done.
            var cls = behind ? null : board.View.Class;
            var pi = row.Width > s * 27f ? board.View.Pi : null;
            var badge = s * 1.5f;
            var mark = cls != null ? CardBadgeWidth(g, badge, cls, pi) : slot.State == RaceState.Done ? labelSize * 1.1f : 0f;
            var full = row.Right - left;
            var width2 = mark > 0f ? full - mark - s * 0.5f : full;

            var name = slot.Route?.name ?? T.Get("races.unknown");
            var nameFont = FontOf(s * 1.06f, true);
            var small = FontOf(s * 0.94f, false);
            var nameLine = nameFont.GetHeight(g) * 1.08f;
            var line = small.GetHeight(g) * 1.1f;
            var lines = (int)Math.Max(0f, (row.Height - nameLine + line * 0.25f) / line);
            // A race that went on without the player says so where the others say their conditions.
            var missed = slot.State == RaceState.Missed && lines-- > 0;
            var conditions = !missed && Options.racesConditions && slot.Conditions.Any && lines-- > 0;
            var details = CardDetails(g, slot, small, width2);
            var showDetails = details.Length > 0 && lines-- > 0;
            var best = slot.Route != null && lines > 0 && (tile.Best.HasValue || !behind);
            var y = middle - (nameLine + ((missed || conditions ? 1 : 0) + (showDetails ? 1 : 0) + (best ? 1 : 0)) * line) / 2f;

            // The mark in the middle, or beside the short line of the length when the name or the conditions need the width.
            var first = width2;
            var markAt = middle;
            if (showDetails && conditions && mark > 0f
                && (WordsWidth(g, name, nameFont) > width2 || ConditionsWidth(g, slot.Conditions, small) > width2))
            {
                first = full;
                markAt = y + nameLine + line * 1.5f + (best ? line * 0.5f : 0f);
            }
            if (cls != null) CardBadge(g, row.Right - mark, markAt - badge / 2f, badge, cls, pi);
            else if (slot.State == RaceState.Done) CheckMark(g, row.Right - mark, markAt, labelSize * 1.05f, Good);

            OneLine(g, name, nameFont, slot.Route == null || behind ? CardMuted : CardText, left, y, first);
            y += nameLine;
            var words = behind ? CardMuted : CardWordsColour;
            if (missed)
            {
                OneLine(g, CardStateText(slot.State), small, CardMuted, left, y, first);
                y += line;
            }
            if (conditions)
            {
                ConditionsLine(g, slot.Conditions, left, y, first, small, words, behind, joined: true);
                y += line;
            }
            if (showDetails)
            {
                OneLine(g, details, small, conditions ? CardMuted : words, left, y, width2);
                y += line;
            }
            if (best) CardBest(g, tile, small, left, y, width2, behind);
        }

        private static void CheckMark(Graphics g, float x, float middle, float size, Color colour)
        {
            var width = Math.Max(1.4f, size * 0.2f);
            var points = new[]
            {
                new PointF(x, middle + size * 0.05f), new PointF(x + size * 0.38f, middle + size * 0.42f), new PointF(x + size * 1.05f, middle - size * 0.4f),
            };
            if (_shadow)
                using (var dark = new Pen(Color.FromArgb(150, 0, 0, 0), width + 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(dark, points);
            using (var pen = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, points);
        }

        /// <summary>What <see cref="CardBadge"/> will take, with the same font and air.</summary>
        private static float CardBadgeWidth(Graphics g, float height, string cls, int? pi)
        {
            var font = CardFont("Barlow Condensed SemiBold", height * 0.68f, false) ?? FontOf(height * 0.58f, true);
            var air = height * 0.52f;
            var width = Math.Max(height * 0.9f, TrackedWidth(g, cls, font, 0f) + air);
            return pi.HasValue ? width + TrackedWidth(g, pi.Value.ToString(CultureInfo.InvariantCulture), font, 0f) + air : width;
        }

        // ---- The track in dots ----

        private static bool CardDraws(RaceTile tile) => tile.Line != null && tile.Line.Count > 1 || tile.Points != null && tile.Points.Count > 9;

        /// <summary>
        /// The track as the demo's dots, north up, fitted to the box: evenly spaced along the line, a bar in the accent across
        /// its start and a small arrow the way it is driven, a ring at a sprint's end. A route whose points are in no order
        /// still draws, thinned to the same spacing, without a start (nothing says where it is).
        /// </summary>
        private static void CardRoute(Graphics g, RectangleF box, RaceTile tile, float s)
        {
            var state = tile.Slot.State;
            var colour = state == RaceState.Now ? Color.FromArgb(0xe9, 0xe5, 0xde) : Behind(state) ? Color.FromArgb(120, CardMuted) : CardMuted;
            if (!CardDraws(tile))
            {
                // A route not read: a faint dotted frame with a "?".
                var high = Math.Min(box.Height, Math.Min(box.Width / 1.4f, s * 7f)) - 2f;
                var frame = new RectangleF(box.Left + (box.Width - high * 1.4f) / 2f, box.Top + (box.Height - high) / 2f, high * 1.4f, high);
                using (var path = Corners(frame, high * 0.2f))
                using (var pen = DottedPen(Color.FromArgb(90, CardMuted), Math.Max(1.2f, s * 0.12f)))
                    g.DrawPath(pen, path);
                DrawCentered(g, tile.Slot.Route == null ? "?" : "–", CardLabelFont(Math.Max(8f, Math.Min(high * 0.4f, s * 1.5f))), CardMuted, frame);
                return;
            }
            var line = tile.Line;
            var ordered = line != null && line.Count > 1;
            var count = ordered ? line!.Count : tile.Points!.Count;
            double X(int i) => ordered ? line![i].x : tile.Points![i][0];
            double Y(int i) => ordered ? line![i].y : tile.Points![i][1];
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            for (var i = 0; i < count; i++)
            {
                minX = Math.Min(minX, X(i));
                maxX = Math.Max(maxX, X(i));
                minY = Math.Min(minY, Y(i));
                maxY = Math.Max(maxY, Y(i));
            }
            if (maxX - minX <= 0 && maxY - minY <= 0) return;
            var dot = Math.Max(1.5f, Math.Min(4.4f, Math.Min(box.Width, box.Height * 1.5f) * 0.0185f));
            var spacing = dot * 2.05f;
            var inner = RectangleF.Inflate(box, -dot * 2f, -dot * 2f);
            var scale = Math.Min(inner.Width / Math.Max(1e-9, maxX - minX), inner.Height / Math.Max(1e-9, maxY - minY));
            float cx = box.Left + box.Width / 2f, cy = box.Top + box.Height / 2f;
            double mx = (minX + maxX) / 2, my = (minY + maxY) / 2;
            PointF At(int i) => new PointF(cx + (float)((X(i) - mx) * scale), cy + (float)((Y(i) - my) * scale));

            var dots = new List<PointF>(160);
            if (!ordered)
            {
                for (var i = 0; i < count; i++)
                {
                    var p = At(i);
                    var clear = true;
                    for (var k = 0; k < dots.Count && clear; k++) clear = Distance(dots[k], p) >= spacing;
                    if (clear) dots.Add(p);
                }
                TrackDots(g, dots, dot, colour);
                return;
            }

            var points = new PointF[count + (tile.Closed ? 1 : 0)];
            var length = 0f;
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = At(i % count);
                if (i > 0) length += Distance(points[i - 1], points[i]);
            }
            var steps = Math.Max(6, (int)Math.Round(length / spacing));
            // Evenly along the line; a closed one ends where it starts.
            var wanted = tile.Closed ? steps : steps + 1;
            var walked = 0f;
            var segment = 1;
            for (var n = 0; n < wanted; n++)
            {
                var at = n * length / steps;
                var span = Distance(points[segment - 1], points[segment]);
                while (segment < points.Length - 1 && walked + span < at)
                {
                    walked += span;
                    segment++;
                    span = Distance(points[segment - 1], points[segment]);
                }
                var t = span <= 0f ? 0f : Math.Max(0f, Math.Min(1f, (at - walked) / span));
                PointF a = points[segment - 1], b = points[segment];
                dots.Add(new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }

            // The start across the track, and an arrow a few dots on when there is room; their dots are left out.
            const int ArrowAt = 4;
            var arrow = box.Height >= 74f && dots.Count > 12;
            PointF start = dots[0], tip = dots[ArrowAt], end = dots[dots.Count - 1];
            var along = Unit(start, dots[2]);
            var onward = Unit(dots[ArrowAt - 1], dots[ArrowAt + 1]);
            if (!tile.Closed) dots.RemoveAt(dots.Count - 1);
            if (arrow) dots.RemoveAt(ArrowAt);
            dots.RemoveAt(0);
            TrackDots(g, dots, dot, colour);

            var mark = Behind(state) ? CardMuted : CardAccent;
            var reach = dot * 2.1f;
            PointF one = new PointF(start.X - along.Y * reach, start.Y + along.X * reach), other = new PointF(start.X + along.Y * reach, start.Y - along.X * reach);
            var bar = Math.Max(1.8f, dot * 1.15f);
            if (_shadow)
                using (var dark = new Pen(Color.FromArgb(150, 0, 0, 0), bar + 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(dark, one, other);
            using (var pen = new Pen(mark, bar) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, one, other);
            if (arrow)
            {
                var size = dot * 1.7f;
                float bx = tip.X - onward.X * size * 0.75f, by = tip.Y - onward.Y * size * 0.75f;
                using (var b = new SolidBrush(mark))
                    g.FillPolygon(b, new[]
                    {
                        new PointF(tip.X + onward.X * size, tip.Y + onward.Y * size),
                        new PointF(bx - onward.Y * size, by + onward.X * size), new PointF(bx + onward.Y * size, by - onward.X * size),
                    });
            }
            if (!tile.Closed)
                using (var pen = new Pen(colour, Math.Max(1.1f, dot * 0.55f))) g.DrawEllipse(pen, end.X - dot * 1.15f, end.Y - dot * 1.15f, dot * 2.3f, dot * 2.3f);
        }

        private static PointF Unit(PointF a, PointF b)
        {
            var d = Distance(a, b);
            return d <= 0f ? new PointF(1f, 0f) : new PointF((b.X - a.X) / d, (b.Y - a.Y) / d);
        }

        private static void TrackDots(Graphics g, List<PointF> dots, float dot, Color colour)
        {
            var half = dot / 2f;
            if (_shadow)
                using (var dark = new SolidBrush(Color.FromArgb(150 * colour.A / 255, 0, 0, 0)))
                    foreach (var p in dots) g.FillEllipse(dark, p.X - half - 0.2f, p.Y - half - 0.2f, dot + 1.6f, dot + 1.6f);
            using (var b = new SolidBrush(colour))
                foreach (var p in dots) g.FillEllipse(b, p.X - half, p.Y - half, dot, dot);
        }

        // ---- The car to pick ----

        private static float CardPicksHeight(float s, int rows) => rows == 0 ? 0f : s * (2f + 1.35f + 1.5f * rows);

        private static void CardPicks(Graphics g, RectangleF box, RacesBoard board, float s, int rows)
        {
            // The button first, a pill lit when it is on; the title takes what is left of the line.
            var labelSize = Math.Max(8.5f, s * 0.74f);
            var on = board.OffMeta;
            var pillWidth = CardPillWidth(g, T.Get("races.picks.offMeta"), labelSize);
            var pill = new RectangleF(box.Right - pillWidth, box.Top, pillWidth, labelSize * 1.9f);
            var middle = pill.Top + pill.Height / 2f;
            if (on)
                using (var path = Corners(pill, pill.Height / 2f))
                using (var b = new SolidBrush(Color.FromArgb(52, CardAccent))) g.FillPath(b, path);
            CardPill(g, box.Right, middle, T.Get("races.picks.offMeta"), on ? CardAccent : Color.FromArgb(90, 255, 255, 255), labelSize, on ? CardAccent : (Color?)null);
            // A little room around it, so a quick click still lands.
            RacesButton = RectangleF.Inflate(pill, 4f, 4f);

            var title = T.Get("races.picks.title");
            if (board.Class == null) title += " · " + T.Get("races.picks.allClasses");
            else if (board.ClassFromCar) title += " · " + T.Format("races.picks.classCar", board.Class);
            title = title.ToUpper(T.Culture);
            var labelFont = CardLabelFont(labelSize);
            var titleTop = middle - labelFont.GetHeight(g) / 2f;
            var titleRoom = pill.Left - s * 0.5f - box.Left;
            if (TrackedWidth(g, title, labelFont, labelSize * 0.1f) <= titleRoom) TrackedText(g, title, labelFont, CardMuted, box.Left, titleTop, labelSize * 0.1f);
            else OneLine(g, title, labelFont, CardMuted, box.Left, titleTop, titleRoom);

            var small = FontOf(s * 0.9f, false);
            var normal = FontOf(s, false);
            var y = box.Top + s * 2f;
            if (board.Picks.Count == 0)
            {
                Paragraph(g, T.Get(on ? "races.picks.noneOffMeta" : "races.picks.none"), small, CardMuted, box.Left - 2f, y, box.Width, box.Bottom - y + 2f);
                return;
            }
            OneLine(g, T.Format("races.picks.how", board.Picks[0].Row.Of), small, CardMuted, box.Left, y, box.Width);
            y += s * 1.35f;
            var rowHeight = s * 1.5f;
            for (var i = 0; i < Math.Min(rows, board.Picks.Count); i++, y += rowHeight)
            {
                if (y + rowHeight > box.Bottom + s * 0.5f) return;
                var pick = board.Picks[i];
                var row = pick.Row;
                var centre = y + rowHeight / 2f;
                var textY = centre - normal.GetHeight(g) / 2f;
                TrackedText(g, (i + 1).ToString(CultureInfo.InvariantCulture), labelFont, i == 0 ? CardText : CardMuted, box.Left, centre - labelFont.GetHeight(g) / 2f, 0f);
                var left = box.Left + s * 1.2f;
                var right = box.Right;
                if (row.Complete)
                {
                    var cap = s * 0.74f;
                    var time = row.Gap <= 0.0005 ? LapTime((float)row.Seconds) : "+" + row.Gap.ToString("0.0", T.Culture) + " s";
                    right -= Figures(g, DisplayFace, time, cap, i == 0 ? CardText : CardWordsColour, box.Right, centre + cap / 2f, right: true, tabular: false);
                }
                else
                {
                    var text = T.Format("races.picks.routes", row.Routes, row.Of);
                    var width = WordsWidth(g, text, small) + 1f;
                    right -= width;
                    OneLine(g, text, small, CardMuted, right, centre - small.GetHeight(g) / 2f, width + 1f);
                }
                right -= s * 0.6f;
                if (pick.Meta && !on)
                {
                    var tagSize = Math.Max(8f, s * 0.62f);
                    var tagFont = CardLabelFont(tagSize);
                    var tag = T.Get("races.picks.meta");
                    var width = TrackedWidth(g, tag, tagFont, 0f) + tagSize * 1.1f;
                    var tagBox = new RectangleF(right - width, centre - tagSize * 0.85f, width, tagSize * 1.7f);
                    using (var path = Corners(tagBox, tagBox.Height / 2f))
                    using (var pen = new Pen(Color.FromArgb(170, Warn), 1f)) g.DrawPath(pen, path);
                    TrackedText(g, tag, tagFont, Warn, tagBox.Left + tagSize * 0.55f, centre - tagFont.GetHeight(g) / 2f, 0f);
                    right = tagBox.Left - s * 0.4f;
                }
                // Only names the app stands by (2026-12-12), as in the classic look.
                var colour = pick.Unnamed ? CardMuted : i == 0 ? CardText : CardWordsColour;
                var used = OneLine(g, pick.Name, normal, colour, left, textY, right - left - (pick.Guess ? s * 0.8f : 0f));
                if (pick.Guess) TrackedText(g, "?", CardLabelFont(Math.Max(6.5f, s * 0.66f)), CardMuted, left + used + 1f, textY, 0f);
            }
        }
    }
}
