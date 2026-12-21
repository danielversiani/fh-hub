using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Races
{
    public enum RaceScreenKind
    {
        /// <summary>The event sign-up: the championship's routes in order, and the one the player joins.</summary>
        SignUp,
        /// <summary>The screen before the start: this race's route, its number and its laps.</summary>
        Lobby,
    }

    /// <summary>One route of a championship as a screen shows it.</summary>
    public sealed class RaceRow
    {
        /// <summary>The route, when its name matched one of the app's; null otherwise (the name is not kept).</summary>
        public RouteShape? Route;
        /// <summary>The whole race's length (all its laps), in km, when the screen says it.</summary>
        public double? Km;
        /// <summary>The number of laps; null on a sprint, or when not read.</summary>
        public int? Laps;
        /// <summary>The season, time of day and weather on the row's line at the sign-up (2026-12-19); blank where not read.</summary>
        public RaceConditions Conditions;
        /// <summary>Sign-up: where the season's coloured square is, for <see cref="RaceReader.ReadSeasons"/>.</summary>
        internal Box? Square;
    }

    /// <summary>What the sign-up or the screen before the start says about a championship.</summary>
    public sealed class RaceScreen
    {
        public RaceScreenKind Kind;
        /// <summary>The race the player joins (sign-up) or is about to start (lobby), from 1; 0 when not read.</summary>
        public int Number;
        /// <summary>How many races the championship has; 0 when not read.</summary>
        public int Total;
        /// <summary>Sign-up: every race in order. Lobby: only this race.</summary>
        public List<RaceRow> Rows = new List<RaceRow>();
        /// <summary>The class letter ("A", "S1") when read; at the sign-up it comes from the card's colour.</summary>
        public string? Class;
        public int? Pi;
        /// <summary>The line with the fraction ("Joining … 2/3"), to find the class card from (sign-up).</summary>
        public Box? Header;
        /// <summary>
        /// Sign-up: the fraction says more races than the rows read (a row caught sliding in or out, or
        /// missed by the OCR). The rows are then in their places by their height, with empty rows for
        /// the ones not read, and <see cref="Total"/> is the fraction's.
        /// </summary>
        public bool Partial;
        /// <summary>For the races log: a fraction seen above the routes but not taken, and why.</summary>
        public string? Dropped;

        /// <summary>
        /// Nothing is missing: a sign-up with its fraction and every route known, or a screen before the
        /// start with its route. Until then the screen is read again sooner.
        /// </summary>
        public bool Whole => Rows.Count > 0 && Rows.All(r => r.Route != null) && (Kind == RaceScreenKind.Lobby || (Header != null && !Partial));

        /// <summary>One line for the races log: route ids, numbers and the app's own words for the conditions only.</summary>
        public string Describe()
        {
            string Row(RaceRow r) => (r.Route?.id ?? "?")
                + (r.Km.HasValue ? " " + r.Km.Value.ToString("0.0", CultureInfo.InvariantCulture) + " km" : "")
                + (r.Laps.HasValue ? " " + r.Laps.Value + " laps" : "")
                + (r.Conditions.Any ? " " + r.Conditions : "");
            var what = Kind == RaceScreenKind.SignUp
                ? "sign-up " + Number + "/" + Total + " [" + string.Join(", ", Rows.Select(Row)) + "]"
                  + (Header == null ? " (no fraction" + (Dropped != null ? ": " + Dropped : "") + ")" : "") + (Partial ? " (rows missing)" : "")
                : "screen before race " + Number + "/" + Total + " " + string.Join(", ", Rows.Select(Row));
            return what + (Class != null ? " class " + Class : "");
        }
    }

    /// <summary>
    /// Reads the championship screens from the OCR lines (ADR-0030, item 2) without the game's words,
    /// so any language reads the same: the fractions ("2/3"), the numbers before "km" and before the
    /// laps word, the route names, and where the lines are. Three route names stacked, each with a
    /// length under it, and a fraction above them, are the sign-up. One route name with a short
    /// fraction line, and a length line under it, is the screen before the start. The rules come
    /// from the owner's prints of 2026-12-04 (game in English, 16:9); the game's menus scale with the
    /// screen's height, so every distance here is a part of the height.
    /// </summary>
    public static class RaceReader
    {
        /// <summary>A length: "14.2 KM", "2,7 km", "8 mi"; never a speed ("309.4 km/h").</summary>
        private static readonly Regex Length = new Regex(@"(?<![\d.,])(\d{1,3}(?:[.,]\d{1,2})?)\s*(km|mi)\b(?!\s*/)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>A small whole number on its own (the laps).</summary>
        private static readonly Regex Small = new Regex(@"(?<![\d.,])(\d{1,2})(?![\d.,])", RegexOptions.CultureInvariant);

        /// <summary>"2/3"; the OCR reads the slash as 1, l, I, | or \ ("213").</summary>
        private static readonly Regex Fraction = new Regex(@"(?<![\d.,])([1-9])\s*[/1lI|\\]\s*([1-9])(?![\d.,])", RegexOptions.CultureInvariant);

        /// <summary>A class and PI on their own ("A 700"; the OCR adds marks: "A' 700", "All 700").</summary>
        private static readonly Regex ClassPi = new Regex(@"^\W*(S1|S2|D|C|B|A|R|X)[\W_lI|]{0,2}\s*(\d{3})\W*$", RegexOptions.CultureInvariant);

        /// <summary>A route name and the length under it share their left edge within this.</summary>
        private const float SameLeft = 0.012f;
        /// <summary>The length line is at most this far under its route name.</summary>
        private const float UnderName = 0.05f;
        /// <summary>The fraction above the sign-up's first route, at most this far.</summary>
        private const float HeaderAbove = 0.15f;
        /// <summary>
        /// From the fraction's line to the first route's name, and from one route's name to the next, on
        /// the sign-up (prints 78 and 83: 61 and 137.5 pixels of 1,124). Used only to put the rows in
        /// their places when one was not read.
        /// </summary>
        private const float FirstRow = 0.054f, RowStep = 0.1223f;
        /// <summary>A row's name is this close to its place, or the places are not trusted.</summary>
        private const float RowSlack = 0.03f;
        /// <summary>The fraction's line starts at most this far left of the routes (0.11 on the prints).</summary>
        private const float HeaderLeft = 0.16f;
        /// <summary>
        /// The conditions' line under a row's length ("Summer / Late Afternoon / Clear"; prints 78 and 83: 37 pixels of 1,124
        /// under it, starting 121 left of the route's name): between these, its pieces starting no further right than that.
        /// </summary>
        private const float ConditionsFrom = 0.02f, ConditionsTo = 0.052f, ConditionsRight = 0.25f;

        public static RaceScreen? Read(IReadOnlyList<OcrLine> lines, int width, int height, RouteNames routes)
        {
            if (lines.Count == 0 || routes.Count == 0 || height <= 0) return null;
            return ReadSignUp(lines, height, routes) ?? ReadLobby(lines, height, routes);
        }

        /// <summary>
        /// Lines that look like a championship screen not read as one (a length and a fraction): one
        /// still sliding in or out, read again sooner.
        /// </summary>
        public static bool LooksLikeOne(IReadOnlyList<OcrLine> lines) =>
            lines.Any(l => ReadLength(l.Text, out _, out _)) && lines.Any(l => ReadFraction(l.Text, out _, out _));

        /// <summary>The length (km) and laps a line says, or false when it says no length.</summary>
        public static bool ReadLength(string text, out double km, out int? laps)
        {
            km = 0;
            laps = null;
            var m = Length.Match(text);
            if (!m.Success) return false;
            km = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            if (m.Groups[2].Value.Equals("mi", StringComparison.OrdinalIgnoreCase)) km *= 1.609344;
            var rest = text.Remove(m.Index, m.Length);
            var n = Small.Match(rest);
            if (n.Success)
            {
                var value = int.Parse(n.Groups[1].Value, CultureInfo.InvariantCulture);
                if (value >= 1 && value <= 99) laps = value;
            }
            return km > 0;
        }

        /// <summary>A race number and total ("2/3" = 2 of 3), or false.</summary>
        public static bool ReadFraction(string text, out int number, out int total)
        {
            number = total = 0;
            foreach (Match m in Fraction.Matches(text))
            {
                var n = m.Groups[1].Value[0] - '0';
                var t = m.Groups[2].Value[0] - '0';
                if (t < 1 || n > t) continue;
                number = n;
                total = t;
                return true;
            }
            return false;
        }

        private static RaceScreen? ReadSignUp(IReadOnlyList<OcrLine> lines, int height, RouteNames routes)
        {
            var h = (float)height;
            // Each length line with the route name just above it, on the same left edge.
            var rows = new List<(OcrLine name, OcrLine detail, RaceRow row, bool matched)>();
            foreach (var detail in lines)
            {
                if (!ReadLength(detail.Text, out var km, out var laps)) continue;
                var name = lines
                    .Where(l => l != detail && !ReadLength(l.Text, out _, out _)
                        && Math.Abs(l.Box.X - detail.Box.X) <= h * SameLeft
                        && l.Box.Y < detail.Box.Y && detail.Box.Y - l.Box.Y <= h * UnderName)
                    .OrderByDescending(l => l.Box.Y)
                    .FirstOrDefault();
                if (name == null) continue;
                var route = routes.Find(name.Text, laps.HasValue);
                rows.Add((name, detail, new RaceRow { Route = route, Km = km, Laps = RaceSlot.LapsOf(route, laps) }, route != null));
            }
            var matched = rows.Where(r => r.matched).ToList();
            if (matched.Count == 0) return null;
            // The column of routes: the rows on the left edge of the ones that matched.
            var left = matched.Select(r => r.name.Box.X).OrderBy(x => x).ElementAt(matched.Count / 2);
            var column = rows.Where(r => Math.Abs(r.name.Box.X - left) <= h * SameLeft).OrderBy(r => r.name.Box.Y).ToList();

            foreach (var r in column)
            {
                r.row.Conditions = RaceConditions.Read(string.Join(" / ", lines
                    .Where(l => l.Box.Y - r.detail.Box.Y >= h * ConditionsFrom && l.Box.Y - r.detail.Box.Y <= h * ConditionsTo
                        && l.Box.X >= left - h * HeaderLeft && l.Box.X <= left + h * ConditionsRight)
                    .OrderBy(l => l.Box.X)
                    .Select(l => l.Text)));
                r.row.Square = SeasonSquare.Beside(r.name.Box, h);
            }

            var first = column[0].name;
            // The nearest fraction above, starting just left of the routes (prints 78 and 83: 0.11 of
            // the height) and saying at most two races more than were read; a row not read at the top
            // puts it one or two rows further up. Not the car's "A 718" in the top bar (read "7/8").
            var header = lines
                .Where(l => l.Box.Y < first.Box.Y && first.Box.Y - l.Box.Y <= h * (HeaderAbove + 2 * RowStep)
                    && l.Box.X >= left - h * HeaderLeft)
                .Select(l => (line: l, ok: ReadFraction(l.Text, out var n, out var t), n, t))
                .Where(f => f.ok && f.t >= column.Count && f.t - column.Count <= 2)
                .OrderByDescending(f => f.line.Box.Y)
                .FirstOrDefault();
            var result = column.Select(r => r.row).ToList();
            var partial = false;
            string? dropped = null;
            if (header.line != null && header.t == column.Count)
            {
                if (first.Box.Y - header.line.Box.Y > h * HeaderAbove)
                {
                    dropped = header.n + "/" + header.t + " too far above";
                    header = default;
                }
            }
            else if (header.line != null)
            {
                // Fewer rows than the fraction says: each in its place, or none of it is trusted. Until
                // 2026-12-09 such a read made a shorter championship, which replaced the one read whole
                // and left every race after the first unknown (the owner's "Route not read").
                var placed = Place(column.Select(r => r.name).ToList(), header.line, header.t, h);
                if (placed == null)
                {
                    dropped = header.n + "/" + header.t + " with " + column.Count + " rows not in their places";
                    header = default;
                }
                else
                {
                    result = Enumerable.Range(0, header.t).Select(_ => new RaceRow()).ToList();
                    for (var i = 0; i < placed.Length; i++) result[placed[i]] = column[i].row;
                    partial = true;
                }
            }
            var withHeader = header.line != null;
            // One route alone only with its own "1/1": one row of a longer sign-up is too little.
            if (column.Count(r => r.matched) < 2 && !(withHeader && !partial && column.Count == 1)) return null;
            return new RaceScreen
            {
                Kind = RaceScreenKind.SignUp,
                Number = withHeader ? header.n : 0,
                Total = result.Count,
                Rows = result,
                Header = header.line?.Box,
                Partial = partial,
                Dropped = dropped,
            };
        }

        /// <summary>The seasons the OCR did not read, from the colour of their squares (<see cref="SeasonSquare"/>); the picture is the one the lines came from.</summary>
        public static void ReadSeasons(RaceScreen screen, byte[] bgra, int width, int height, int stride)
        {
            foreach (var row in screen.Rows)
                if (row.Conditions.Season == null && row.Square.HasValue)
                    row.Conditions.Season = SeasonSquare.Find(bgra, width, height, stride, row.Square.Value);
        }

        /// <summary>Each route name's place (from 0) under the fraction, or null when one is not near a place.</summary>
        private static int[]? Place(IReadOnlyList<OcrLine> names, OcrLine header, int total, float h)
        {
            var places = new int[names.Count];
            for (var i = 0; i < names.Count; i++)
            {
                var steps = (names[i].Box.Y - header.Box.Y - h * FirstRow) / (h * RowStep);
                var place = (int)Math.Round(steps);
                if (place < 0 || place >= total || Math.Abs(steps - place) * RowStep > RowSlack) return null;
                if (i > 0 && place <= places[i - 1]) return null;
                places[i] = place;
            }
            return places;
        }

        private static RaceScreen? ReadLobby(IReadOnlyList<OcrLine> lines, int height, RouteNames routes)
        {
            var h = (float)height;
            foreach (var detail in lines.OrderByDescending(l => ReadLength(l.Text, out _, out var n) && n.HasValue))
            {
                if (!ReadLength(detail.Text, out var km, out var laps)) continue;
                // "Event 2/3": a short line above the length, on the same side panel.
                var fraction = lines
                    .Where(l => l != detail && l.Box.Y < detail.Box.Y && detail.Box.Y - l.Box.Y <= h * 0.6f
                        && Math.Abs(l.Box.X - detail.Box.X) <= h * 0.05f
                        && l.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length <= 3)
                    .Select(l => (line: l, ok: ReadFraction(l.Text, out var n, out var t), n, t))
                    .Where(f => f.ok && f.t >= 2)
                    .OrderByDescending(f => f.line.Box.Y)
                    .FirstOrDefault();
                if (fraction.line == null) continue;
                // The route's name: a title above the panel's top (never the drivers' list under it).
                var title = lines
                    .Where(l => l.Box.Y < fraction.line.Box.Y + h * 0.02f && l != fraction.line)
                    .Select(l => routes.Match(l.Text, laps.HasValue))
                    .Where(m => m != null)
                    .OrderByDescending(m => m!.Sure)
                    .FirstOrDefault();
                // A number on a sprint's line is not its laps (the length is then one run's).
                laps = RaceSlot.LapsOf(title?.Route, laps);
                var screen = new RaceScreen
                {
                    Kind = RaceScreenKind.Lobby,
                    Number = fraction.n,
                    Total = fraction.t,
                    // The screen before the start says one lap's length: the whole race is all its laps.
                    Rows = { new RaceRow { Route = title?.Route, Km = laps.HasValue ? km * laps.Value : km, Laps = laps } },
                };
                ReadClass(lines, screen);
                return screen;
            }
            return null;
        }

        /// <summary>The class most "A 700" lines say (the class column; only the class and PI are read).</summary>
        private static void ReadClass(IReadOnlyList<OcrLine> lines, RaceScreen screen)
        {
            var votes = lines
                .Select(l => ClassPi.Match(l.Text))
                .Where(m => m.Success)
                .GroupBy(m => (cls: m.Groups[1].Value, pi: int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .OrderByDescending(g => g.Count())
                .FirstOrDefault();
            if (votes == null) return;
            screen.Class = votes.Key.cls;
            screen.Pi = votes.Key.pi;
        }
    }
}
