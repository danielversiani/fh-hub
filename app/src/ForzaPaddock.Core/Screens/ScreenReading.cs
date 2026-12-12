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
        /// <summary>The chosen card's class and PI ("A 678"), when read.</summary>
        public string? CardClass;
        public int? CardPi;
        /// <summary>
        /// A car grid with a frame around a card whose name the OCR missed (a short model such as "M2",
        /// or the year line, dropped): the card is to be read again on its own, closer. Never the top
        /// bar's car instead: that is the car driven, not the one chosen (the owner, 2026-12-08).
        /// </summary>
        public bool CardUnread;
        /// <summary>Where the chosen card is, for that second reading.</summary>
        public Box? Card;
        /// <summary>
        /// Only the year and the make were read, on a card or on the tunes screen: the Windows OCR leaves
        /// out a model of two characters ("M2", "M3") however large it is (2026-12-08). <see cref="CarText"/>
        /// is the make then.
        /// </summary>
        public bool ModelMissing;
        /// <summary>The card's rarity as the game writes it ("RARE", "FORZA EDITION"), when read.</summary>
        public string? CardRarity;
        /// <summary>
        /// The catalog id of the car chosen last on a car grid, given to a tunes screen whose model was
        /// not read: it picks between cars of the same year and make (the 2008 M3 and Z4 M Coupé).
        /// </summary>
        public string? ChosenCar;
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

        /// <summary>The garage's title (English, then a Portuguese guess): not the car choice before an event.</summary>
        private static readonly string[] GarageTitles = { "MY CARS", "MEUS CARROS" };

        /// <summary>
        /// The garage ("My Cars") is on screen: its title near the top. A championship that has started
        /// is over then (ADR-0030; the owner, 2026-12-08).
        /// </summary>
        public static bool IsGarage(IReadOnlyList<OcrLine> lines, int height) =>
            lines.Any(l => l.Box.Y < height * 0.2f && GarageTitles.Contains(Normalize(l.Text)));

        /// <summary>
        /// The top bar: class and PI, then the current car ("A' 700 2010 Lamborghini …"). The class sits
        /// on a coloured badge that the OCR often reads as a line of its own ("A'"), or not at all: the
        /// line can start with the PI (2026-12-08, the owner's prints: no car was ever learned so).
        /// </summary>
        private static readonly Regex TopBar = new Regex(@"^\W*(?:(S1|S2|Sl|SI|D|C|B|A|R|X)[\W_lI|]{0,2}\s+)?(\d{3})\s+((?:19|20)\d{2})\s+(\S.*)$", RegexOptions.CultureInvariant);

        /// <summary>The rarities the cards show (English; normalised).</summary>
        private static readonly string[] Rarities = { "COMMON", "RARE", "EPIC", "LEGENDARY", "FORZA EDITION" };

        /// <summary>A class and PI alone ("A' 678", "Sl 711", "Bl 595"), or a class letter alone ("A'").</summary>
        private static readonly Regex ClassPi = new Regex(@"^\W*(S1|S2|Sl|SI|D|C|B|A|R|X)?[\W_lI|]{0,2}\s*(\d{3})?\W*$", RegexOptions.CultureInvariant);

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
            var top = lines.Where(l => l.Box.Y < height * 0.1f).OrderBy(l => l.Box.X).ToList();
            foreach (var line in top)
            {
                var m = TopBar.Match(line.Text);
                if (!m.Success) continue;
                info.CurrentClass = m.Groups[1].Success ? ClassOf(m.Groups[1].Value) : ClassBefore(top, line);
                info.CurrentPi = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                info.CurrentYear = int.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                info.CurrentText = m.Groups[4].Value;
                return;
            }
        }

        /// <summary>The class letter read on its own just left of a line, on the same row, or null.</summary>
        private static string? ClassBefore(List<OcrLine> lines, OcrLine line)
        {
            foreach (var l in lines)
            {
                if (l == line || l.Box.X >= line.Box.X || line.Box.X - l.Box.Right > line.Box.Height * 2.5f) continue;
                if (Math.Abs(l.Box.CenterY - line.Box.CenterY) > line.Box.Height) continue;
                var m = ClassPi.Match(l.Text);
                if (m.Success && m.Groups[1].Success && !m.Groups[2].Success) return ClassOf(m.Groups[1].Value);
            }
            return null;
        }

        /// <summary>The class as the game names it, from what the OCR read ("Sl" is S1).</summary>
        private static string ClassOf(string read) => read == "Sl" || read == "SI" ? "S1" : read;

        /// <summary>
        /// On the tunes screen, a line at most this many times the year line's height above it belongs to
        /// the car's name (the prints: the model 0.6 above, the tune's name 2 above the model).
        /// </summary>
        private const float ModelGap = 1.2f;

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
            if (yearIndex < 0) return null;
            var yearLine = column[yearIndex];
            var year = YearAndName.Match(yearLine.Text);
            // The model sits just above the year (on one line or two); the tune's name is in the bar higher
            // up. The OCR leaves out a model of two characters ("M3", "M2"): the line above the year is then
            // the tune's name, which was taken for the model (the 1997 M3, the owner, 2026-12-08).
            var top = yearIndex;
            var near = Math.Max(yearLine.Box.Height, 1f) * ModelGap;
            while (top > 0 && yearIndex - top < 2 && column[top].Box.Y - (column[top - 1].Box.Y + column[top - 1].Box.Height) <= near) top--;
            var model = string.Join(" ", column.Skip(top).Take(yearIndex - top).Select(l => l.Text));
            var info = new ScreenInfo
            {
                Kind = ScreenKind.Tunes,
                CarYear = int.Parse(year.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                CarText = model.Length == 0 ? year.Groups[2].Value : year.Groups[2].Value + " " + model,
                ModelMissing = model.Length == 0,
                TuneName = top >= 1 ? column[top - 1].Text : null,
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
            var title = lines.FirstOrDefault(l => CarListTitles.Contains(Normalize(l.Text)) && l.Box.Y < height * 0.2f);
            if (highlight.HasValue)
            {
                var info = new ScreenInfo { Kind = ScreenKind.CarList, Card = highlight };
                var card = lines.Where(l => highlight.Value.Contains(l.Box.CenterX, l.Box.CenterY)).ToList();
                if (ReadCard(card, info)) return info;
                // A frame on a car grid, the name not read: read the card again, never the top bar's car.
                if (title != null || info.CardPi.HasValue)
                {
                    info.CardUnread = true;
                    return info;
                }
            }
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

        /// <summary>
        /// The chosen card's lines (in any order): the model, then the year and make under it, and the
        /// class and PI. True when the car's name was read.
        /// </summary>
        public static bool ReadCard(IReadOnlyList<OcrLine> lines, ScreenInfo info)
        {
            var card = lines.OrderBy(l => l.Box.Y).ToList();
            foreach (var line in card)
            {
                var pi = ClassPi.Match(line.Text);
                if (!pi.Success || !pi.Groups[2].Success) continue;
                info.CardPi = int.Parse(pi.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                info.CardClass = pi.Groups[1].Success ? ClassOf(pi.Groups[1].Value) : null;
                break;
            }
            var rarity = card.Select(l => Normalize(l.Text)).FirstOrDefault(t => Rarities.Contains(t));
            if (rarity != null) info.CardRarity = rarity;
            var yearIndex = card.FindIndex(l => YearAndName.Match(l.Text) is var m && m.Success && m.Index == 0);
            if (yearIndex < 0) return false;
            var year = YearAndName.Match(card[yearIndex].Text);
            info.CarYear = int.Parse(year.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (yearIndex == 0)
            {
                // The model above it was not read.
                info.CarText = year.Groups[2].Value;
                info.ModelMissing = true;
                return false;
            }
            info.CarText = year.Groups[2].Value + " " + card[yearIndex - 1].Text;
            info.ModelMissing = false;
            info.CardUnread = false;
            return true;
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
        public static Box? Find(byte[] bgra, int width, int height, int stride) => Find(bgra, width, height, stride, width, height);

        /// <summary>
        /// The same in a part of a screen (the band around the highlighted card, 2026-12-12), in the part's
        /// pixels: the sizes a frame must have are the whole screen's (<paramref name="screenWidth"/>,
        /// <paramref name="screenHeight"/>), so the part finds what the whole screen would.
        /// </summary>
        public static Box? Find(byte[] bgra, int width, int height, int stride, int screenWidth, int screenHeight)
        {
            const int step = 2;
            var minSide = (int)(screenHeight * 0.12f);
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
            var tolerance = Math.Max(6, screenHeight / 100);
            foreach (var left in runs)
            {
                foreach (var right in runs)
                {
                    var w = right.x - left.x;
                    if (w < screenHeight * 0.15f || w > screenWidth * 0.5f) continue;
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
