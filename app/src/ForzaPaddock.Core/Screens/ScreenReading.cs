using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ForzaPaddock.Core.Screens
{
    /// <summary>A rectangle in screen pixels.</summary>
    public readonly struct Box
    {
        public Box(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float CenterX => X + Width / 2f;
        public float CenterY => Y + Height / 2f;

        public bool Contains(float x, float y) => x >= X && x <= Right && y >= Y && y <= Bottom;
    }

    /// <summary>One line of text the Windows OCR read, with where it is on the screen.</summary>
    public sealed class OcrLine
    {
        public OcrLine(string text, Box box)
        {
            Text = text.Trim();
            Box = box;
        }

        public string Text { get; }
        public Box Box { get; }

        public override string ToString() => Text + " @" + Box.X + "," + Box.Y;
    }

    public enum ScreenKind
    {
        /// <summary>Not a screen the app knows.</summary>
        None,
        /// <summary>A grid of cars with one highlighted (My Cars, and the car choice before an event).</summary>
        CarList,
        /// <summary>The list of tunes for a car, with one tune's details.</summary>
        Tunes,
    }

    /// <summary>What a screen of the game says, as far as the app needs it.</summary>
    public sealed class ScreenInfo
    {
        public static readonly ScreenInfo None = new ScreenInfo();

        public ScreenKind Kind;
        public int? CarYear;
        /// <summary>Make and model as read, e.g. "LAMBORGHINI MURCIÉLAGO LP 670-4 SV" (may be cut short on cards).</summary>
        public string CarText = "";
        public string? TuneName;
        public string? TuneCreator;
        /// <summary>The top bar's current car ("A 700 2010 Lamborghini…"): year, name, class and PI.</summary>
        public int? CurrentYear;
        public string CurrentText = "";
        public string? CurrentClass;
        public int? CurrentPi;
    }

    /// <summary>
    /// Reads the game's screens from the OCR lines (ADR-0025, item 4): only the regions that name the
    /// car and the tune. The rules come from the owner's screenshots of 2026-11-27, with the game in
    /// English; the Portuguese labels are still to be captured.
    /// </summary>
    public static class ScreenParser
    {
        /// <summary>"2010 LAMBORGHINI" on a card, or "A 700 2010 Lamborghini Murciélago LP 670-4 SV" in the top bar.</summary>
        private static readonly Regex YearAndName = new Regex(@"(?:^|\s)((?:19|20)\d{2})\s+(\S.*)$", RegexOptions.CultureInvariant);

        /// <summary>The label under the tune's creator in the tune details (English, then Portuguese guesses).</summary>
        private static readonly string[] TunerRankLabels = { "TUNER RANK" };

        /// <summary>Titles of the car grids: the garage and the car choice before an event.</summary>
        private static readonly string[] CarListTitles = { "MY CARS", "CAR SELECT" };

        /// <summary>The top bar: class and PI, then the current car ("A' 700 2010 Lamborghini …").</summary>
        private static readonly Regex TopBar = new Regex(@"^\W*(D|C|B|A|S1|S2|R|X)\W*\s+(\d{3})\s+((?:19|20)\d{2})\s+(\S.*)$", RegexOptions.CultureInvariant);

        /// <param name="highlight">The lime frame around the chosen card, when the screen has one.</param>
        public static ScreenInfo Read(IReadOnlyList<OcrLine> lines, int width, int height, Box? highlight)
        {
            var info = ReadTunes(lines, height) ?? ReadCarList(lines, height, highlight);
            if (info == null) return ScreenInfo.None;
            ReadTopBar(lines, height, info);
            return info;
        }

        /// <summary>The current car in the top bar, with its class and PI (on car and tune screens).</summary>
        private static void ReadTopBar(IReadOnlyList<OcrLine> lines, int height, ScreenInfo info)
        {
            foreach (var line in lines.Where(l => l.Box.Y < height * 0.1f).OrderBy(l => l.Box.X))
            {
                var m = TopBar.Match(line.Text);
                if (!m.Success) continue;
                info.CurrentClass = m.Groups[1].Value;
                info.CurrentPi = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                info.CurrentYear = int.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                info.CurrentText = m.Groups[4].Value;
                return;
            }
        }

        /// <summary>
        /// The tune details: the tune's name in the panel's header, the car under it (model, then year
        /// and make), and the creator above "Tuner Rank".
        /// </summary>
        private static ScreenInfo? ReadTunes(IReadOnlyList<OcrLine> lines, int height)
        {
            var rank = lines.FirstOrDefault(l => TunerRankLabels.Contains(Normalize(l.Text)));
            if (rank == null) return null;
            // The game's menus scale with the screen's height (the sides grow on a wide screen): the
            // details panel is about 0.4 of the height wide.
            var left = rank.Box.X - height * 0.05f;
            var right = rank.Box.X + height * 0.35f;
            var column = lines
                .Where(l => l != rank && l.Box.X >= left && l.Box.X <= right && l.Box.Y < rank.Box.Y)
                .OrderBy(l => l.Box.Y)
                .ToList();
            var yearIndex = column.FindLastIndex(l => YearAndName.IsMatch(l.Text) && YearAndName.Match(l.Text).Index == 0);
            if (yearIndex < 1) return null;
            var year = YearAndName.Match(column[yearIndex].Text);
            var model = column[yearIndex - 1].Text;
            var info = new ScreenInfo
            {
                Kind = ScreenKind.Tunes,
                CarYear = int.Parse(year.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                CarText = year.Groups[2].Value + " " + model,
                TuneName = yearIndex >= 2 ? column[yearIndex - 2].Text : null,
            };
            // The creator: the last real word line between the car and "Tuner Rank" (the avatar is a picture).
            var creator = column.Skip(yearIndex + 1).LastOrDefault(l => l.Text.Any(char.IsLetter));
            info.TuneCreator = creator?.Text.TrimEnd('♛', ' ');
            return info;
        }

        /// <summary>
        /// A grid of cars: the highlighted card says the model, then the year and make. Without a
        /// highlight, on "My Cars", the top bar names the current car.
        /// </summary>
        private static ScreenInfo? ReadCarList(IReadOnlyList<OcrLine> lines, int height, Box? highlight)
        {
            if (highlight.HasValue)
            {
                var card = lines
                    .Where(l => highlight.Value.Contains(l.Box.CenterX, l.Box.CenterY))
                    .OrderBy(l => l.Box.Y)
                    .ToList();
                var yearIndex = card.FindIndex(l => YearAndName.Match(l.Text) is var m && m.Success && m.Index == 0);
                if (yearIndex >= 1)
                {
                    var m = YearAndName.Match(card[yearIndex].Text);
                    return new ScreenInfo
                    {
                        Kind = ScreenKind.CarList,
                        CarYear = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                        CarText = m.Groups[2].Value + " " + card[yearIndex - 1].Text,
                    };
                }
            }
            var title = lines.FirstOrDefault(l => CarListTitles.Contains(Normalize(l.Text)) && l.Box.Y < height * 0.2f);
            if (title == null) return null;
            var bar = lines.FirstOrDefault(l => l.Box.Y < title.Box.Y && YearAndName.IsMatch(l.Text));
            if (bar == null) return null;
            var match = YearAndName.Match(bar.Text);
            return new ScreenInfo
            {
                Kind = ScreenKind.CarList,
                CarYear = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                CarText = match.Groups[2].Value,
            };
        }

        /// <summary>Upper case, no accents, words separated by single spaces.</summary>
        public static string Normalize(string text)
        {
            var decomposed = text.Normalize(System.Text.NormalizationForm.FormD);
            var chars = new System.Text.StringBuilder(decomposed.Length);
            foreach (var c in decomposed)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                chars.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ');
            }
            return string.Join(" ", chars.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    /// <summary>
    /// Finds the lime frame the game draws around the chosen card, in a screenshot's pixels (BGRA, as
    /// Windows gives them). Pure arithmetic, so it is tested without the game.
    /// </summary>
    public static class Highlight
    {
        /// <summary>The frame's colour, about #c8ff00: strong green and red, almost no blue.</summary>
        public static bool IsLime(byte b, byte g, byte r) => g > 215 && r > 150 && r < 235 && b < 90;

        /// <returns>
        /// The frame's box, or null when there is none. A frame is two lime sides of the same height, a
        /// card's width apart, joined by lime along the top and the bottom: a lime car or a lime stripe
        /// is not one.
        /// </returns>
        public static Box? Find(byte[] bgra, int width, int height, int stride)
        {
            const int step = 2;
            var minSide = (int)(height * 0.12f);
            // Every long vertical run of lime (each column sampled every other pixel).
            var runs = new List<(int x, int top, int bottom)>();
            for (var x = 0; x < width; x += step)
            {
                var start = -1;
                for (var y = 0; y <= height; y += step)
                {
                    var lime = y < height && IsLime(bgra, y * stride + x * 4);
                    if (lime && start < 0) start = y;
                    if (lime || start < 0) continue;
                    if (y - start >= minSide) runs.Add((x, start, y - step));
                    start = -1;
                }
            }
            var tolerance = Math.Max(6, height / 100);
            foreach (var left in runs)
            {
                foreach (var right in runs)
                {
                    var w = right.x - left.x;
                    if (w < height * 0.15f || w > width * 0.5f) continue;
                    if (Math.Abs(left.top - right.top) > tolerance || Math.Abs(left.bottom - right.bottom) > tolerance) continue;
                    // The corners are rounded: the sides start a little below the top edge.
                    var top = Math.Min(left.top, right.top);
                    var bottom = Math.Max(left.bottom, right.bottom);
                    if (LimeShare(bgra, stride, left.x, right.x, top, tolerance) < 0.7 ||
                        LimeShare(bgra, stride, left.x, right.x, bottom, tolerance) < 0.7) continue;
                    // A frame is hollow: a lime patch (a lime car, a badge) is not one.
                    if (LimeShare(bgra, stride, left.x + 8, right.x - 8, (top + bottom) / 2, 0) > 0.3) continue;
                    // The box reaches the top and bottom edges, past the rounded corners.
                    var y0 = top;
                    for (var y = Math.Max(0, top - tolerance); y < top; y++)
                    {
                        if (LimeShare(bgra, stride, left.x, right.x, y, 0) < 0.7) continue;
                        y0 = y;
                        break;
                    }
                    var y1 = bottom;
                    for (var y = Math.Min(height - 1, bottom + tolerance); y > bottom; y--)
                    {
                        if (LimeShare(bgra, stride, left.x, right.x, y, 0) < 0.7) continue;
                        y1 = y;
                        break;
                    }
                    return new Box(left.x, y0, w, y1 - y0);
                }
            }
            return null;
        }

        private static bool IsLime(byte[] bgra, int i) => IsLime(bgra[i], bgra[i + 1], bgra[i + 2]);

        /// <summary>How much of a row between two columns is lime, looking up to <paramref name="range"/> rows up and down.</summary>
        private static float LimeShare(byte[] bgra, int stride, int x0, int x1, int y, int range)
        {
            int lime = 0, total = 0;
            var rows = bgra.Length / stride;
            for (var x = x0; x <= x1; x += 2)
            {
                total++;
                for (var dy = -range; dy <= range; dy++)
                {
                    var yy = y + dy;
                    if (yy < 0 || yy >= rows || !IsLime(bgra, yy * stride + x * 4)) continue;
                    lime++;
                    break;
                }
            }
            return total == 0 ? 0f : (float)lime / total;
        }
    }
}
