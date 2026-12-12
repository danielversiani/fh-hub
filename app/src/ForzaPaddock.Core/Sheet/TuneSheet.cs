using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Sheet
{
    /// <summary>
    /// What the tune details show besides the car and the tune (ADR-0033), from the "New" column of
    /// the "Car Stat" table and the "Date Created" line. Each field is null when it was not read.
    /// </summary>
    public sealed class TuneDetails
    {
        /// <summary>"616 hp", without the thousands comma.</summary>
        public string? Power;
        /// <summary>"1432 kg".</summary>
        public string? Weight;
        public string? Suspension;
        public string? Tyres;
        /// <summary>"AWD", "RWD" or "FWD".</summary>
        public string? Drivetrain;
        /// <summary>The day the tune was created, as "yyyy-MM-dd".</summary>
        public string? Created;
    }

    /// <summary>
    /// Reads the tune details screen (the owner's prints of 2026-12-08, the game in English, 2000 wide):
    /// the table's rows are a label at the "Car Stat" column and a value under "New"; the lower rows
    /// (Suspension, Tire Compound, Drivetrain) only show after the table is scrolled.
    /// </summary>
    public static class DetailsReader
    {
        /// <summary>The game in English writes the month first ("12/01/2026" is 1 December).</summary>
        private static readonly Regex DateValue = new Regex(@"(?<!\d)(\d{1,2})/(\d{1,2})/(20\d{2})(?!\d)", RegexOptions.CultureInvariant);
        private static readonly Regex PowerValue = new Regex(@"(?<![\d.,])(\d{1,3}(?:[.,\s]\d{3})+|\d{1,4})\s*(hp|bhp|ps|kw)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex WeightValue = new Regex(@"(?<![\d.,])(\d{1,3}(?:[.,\s]\d{3})+|\d{1,5})\s*(kg|lbs?)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        private static readonly Regex DriveValue = new Regex(@"\b(AWD|RWD|FWD)\b", RegexOptions.CultureInvariant);

        /// <summary>The kinds the game names (the longer first, so "Semi-Slick" is not read as "Slick").</summary>
        private static readonly string[] Kinds = { "Semi-Slick", "Off-Road", "Vintage", "Street", "Sport", "Slick", "Rally", "Race", "Snow", "Drag", "Drift", "Stock" };

        public static TuneDetails Read(IReadOnlyList<OcrLine> lines, int height)
        {
            var details = new TuneDetails { Created = Created(lines) };
            var head = lines.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "CAR STAT");
            if (head == null) return details;
            var row = lines.Where(l => l != head && l.Box.X > head.Box.Right && Math.Abs(l.Box.CenterY - head.Box.CenterY) <= head.Box.Height).ToList();
            var fresh = row.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "NEW");
            if (fresh == null) return details;
            var previous = row.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "PREVIOUS" && l.Box.X < fresh.Box.X);
            // Between the "Previous" column and the "New" one: the values under "New" start to its right.
            var from = previous != null ? (previous.Box.Right + fresh.Box.X) / 2f : fresh.Box.X - fresh.Box.Width * 1.5f;
            var to = fresh.Box.Right + height * 0.25f;
            var labels = lines.Where(l => l.Box.Y > head.Box.Bottom && Math.Abs(l.Box.X - head.Box.X) <= height * 0.03f);
            foreach (var label in labels)
            {
                var value = lines
                    .Where(l => l.Box.X >= from && l.Box.X <= to && Math.Abs(l.Box.CenterY - label.Box.CenterY) <= Math.Max(label.Box.Height, l.Box.Height) * 0.75f)
                    .OrderBy(l => Math.Abs(l.Box.CenterY - label.Box.CenterY))
                    .FirstOrDefault();
                if (value == null) continue;
                switch (ScreenParser.Normalize(label.Text))
                {
                    case "POWER":
                        details.Power = Amount(PowerValue, value.Text) ?? details.Power;
                        break;
                    case "WEIGHT":
                        details.Weight = Amount(WeightValue, value.Text) ?? details.Weight;
                        break;
                    case "SUSPENSION":
                        details.Suspension = Kind(value.Text) ?? details.Suspension;
                        break;
                    case "TIRE COMPOUND":
                    case "TYRE COMPOUND":
                        details.Tyres = Kind(value.Text) ?? details.Tyres;
                        break;
                    case "DRIVETRAIN":
                        var drive = DriveValue.Match(value.Text.ToUpperInvariant());
                        if (drive.Success) details.Drivetrain = drive.Groups[1].Value;
                        break;
                }
            }
            return details;
        }

        /// <summary>The "Date Created" line's date, or null.</summary>
        private static string? Created(IReadOnlyList<OcrLine> lines)
        {
            var label = lines.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "DATE CREATED");
            if (label == null) return null;
            foreach (var line in lines.Where(l => l.Box.X > label.Box.Right && Math.Abs(l.Box.CenterY - label.Box.CenterY) <= label.Box.Height).OrderBy(l => l.Box.X))
            {
                var m = DateValue.Match(line.Text);
                if (!m.Success) continue;
                var a = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                var b = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                var year = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                // Month first, as the game in English writes it; a first number over 12 can only be a day.
                int month = a, day = b;
                if (a > 12 && b <= 12)
                {
                    month = b;
                    day = a;
                }
                if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
                return new DateTime(year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            return null;
        }

        private static string? Amount(Regex pattern, string text)
        {
            var m = pattern.Match(text);
            // The thousands mark as read (",", or "." and a space when the OCR slips) is left out: "1432 kg".
            return m.Success ? Regex.Replace(m.Groups[1].Value, @"\D", "") + " " + m.Groups[2].Value.ToLowerInvariant() : null;
        }

        /// <summary>A kind the game names ("@ Rally" is "Rally": the icon before it is read as a sign).</summary>
        internal static string? Kind(string text)
        {
            var words = " " + ScreenParser.Normalize(text) + " ";
            foreach (var kind in Kinds)
                if (words.Contains(" " + ScreenParser.Normalize(kind) + " ")) return kind;
            // A kind not known yet: the words as read, without the signs and lone letters before them.
            var clean = Regex.Replace(text, @"^\W*(?:\w\W+)?", "").Trim();
            return clean.Length >= 3 && clean.Length <= 24 && clean.All(c => char.IsLetter(c) || c == ' ' || c == '-') ? clean : null;
        }

        /// <summary>
        /// Where the tune's own class and PI are (the badge under "New", left of the table), to read
        /// again larger: the OCR does not read its white letters on red from the whole screen. Null
        /// when the label is not on screen.
        /// </summary>
        public static Box? NewBadge(IReadOnlyList<OcrLine> lines, int width, int height)
        {
            var head = lines.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "CAR STAT");
            if (head == null) return null;
            // "New" or "New O" (the square beside it): the one left of the table, not the table's own.
            var label = lines.FirstOrDefault(l => l.Box.Right < head.Box.X && l.Box.Y > head.Box.Bottom
                                                  && Regex.IsMatch(ScreenParser.Normalize(l.Text), @"^NEW(?: [O0DQ])?$"));
            if (label == null) return null;
            var x0 = Math.Max(0f, label.Box.X - height * 0.06f);
            var x1 = Math.Min(width, label.Box.X + height * 0.07f);
            var y0 = label.Box.Bottom;
            var y1 = Math.Min(height, label.Box.Bottom + height * 0.065f);
            return x1 - x0 < 8 || y1 - y0 < 8 ? (Box?)null : new Box(x0, y0, x1 - x0, y1 - y0);
        }

        /// <summary>A class and PI read on a badge or a card ("A 700", "Al 700"), or null.</summary>
        public static (string? Class, int Pi)? ClassAndPi(IReadOnlyList<OcrLine> lines)
        {
            var info = new ScreenInfo();
            ScreenParser.ReadCard(lines, info);
            if (!info.CardPi.HasValue) return null;
            return (info.CardClass, info.CardPi.Value);
        }
    }

    /// <summary>The share code window (the key P on a tune): the "Share Code" title over the 9 digits.</summary>
    public static class ShareCodeReader
    {
        private static readonly Regex CodeLine = new Regex(@"^\D*(\d{3})\s*(\d{3})\s*(\d{3})\D*$", RegexOptions.CultureInvariant);

        /// <summary>The window's title, when the window is on screen.</summary>
        public static OcrLine? Title(IReadOnlyList<OcrLine> lines) =>
            lines.FirstOrDefault(l => ScreenParser.Normalize(l.Text) == "SHARE CODE");

        /// <summary>The part under the title where the code is, to read again larger.</summary>
        public static Box Area(OcrLine title, int width, int height)
        {
            var x0 = Math.Max(0f, title.Box.X - title.Box.Width);
            var x1 = Math.Min(width, title.Box.Right + title.Box.Width);
            var y0 = title.Box.Bottom;
            var y1 = Math.Min(height, title.Box.Bottom + height * 0.15f);
            return new Box(x0, y0, Math.Max(1f, x1 - x0), Math.Max(1f, y1 - y0));
        }

        /// <summary>The 9 digits under the title ("179646498"), or null when none or more than one code is read.</summary>
        public static string? Read(IReadOnlyList<OcrLine> lines, int width, int height)
        {
            var title = Title(lines);
            if (title == null) return null;
            var area = Area(title, width, height);
            return Code(lines.Where(l => area.Contains(l.Box.CenterX, l.Box.CenterY)));
        }

        /// <summary>The one code among some lines (the area read again on its own), or null.</summary>
        public static string? Code(IEnumerable<OcrLine> lines)
        {
            var codes = lines
                .Select(l => CodeLine.Match(l.Text.Trim()))
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value)
                .Distinct()
                .ToList();
            return codes.Count == 1 ? codes[0] : null;
        }

        /// <summary>"179 646 498", as the sheet writes codes.</summary>
        public static string Spaced(string digits) => digits.Substring(0, 3) + " " + digits.Substring(3, 3) + " " + digits.Substring(6, 3);
    }

    /// <summary>Where a tune goes in the Forza Paddock sheet (ADR-0033, item 4).</summary>
    public static class SheetRules
    {
        public const string Road = "Road", Dirt = "Dirt", CrossCountry = "CC";

        private static readonly string[] DirtWords = { "DIRT", "RALLY", "TRAIL" };
        private static readonly string[] CrossCountryWords = { "CC", "XC", "CROSS COUNTRY", "CROSSCOUNTRY", "OFF ROAD", "OFFROAD" };

        /// <summary>
        /// The surfaces the tune's name says (the owner, 2026-12-08: "the tune's name says when it is for
        /// dirt, CC or both"): Dirt, CC, both, or Road when it says neither.
        /// </summary>
        public static IReadOnlyList<string> Surfaces(string tuneName)
        {
            var words = " " + ScreenParser.Normalize(tuneName) + " ";
            var dirt = DirtWords.Any(w => words.Contains(" " + w + " "));
            var cross = CrossCountryWords.Any(w => words.Contains(" " + w + " "));
            if (dirt && cross) return new[] { Dirt, CrossCountry };
            if (dirt) return new[] { Dirt };
            if (cross) return new[] { CrossCountry };
            return new[] { Road };
        }

        /// <summary>The class of a PI, as the game splits them.</summary>
        public static string? ClassOf(int pi)
        {
            if (pi < 100 || pi > 999) return null;
            if (pi <= 400) return "D";
            if (pi <= 500) return "C";
            if (pi <= 600) return "B";
            if (pi <= 700) return "A";
            if (pi <= 800) return "S1";
            if (pi <= 900) return "S2";
            if (pi <= 998) return "R";
            return "X";
        }

        /// <summary>The tab's name: "A 700 - Road" (the class and its highest PI, then the surface).</summary>
        public static string? Tab(int pi, string surface)
        {
            var cls = ClassOf(pi);
            if (cls == null) return null;
            var top = cls == "D" ? 400 : cls == "C" ? 500 : cls == "B" ? 600 : cls == "A" ? 700 : cls == "S1" ? 800 : cls == "S2" ? 900 : cls == "R" ? 998 : 999;
            return cls + " " + top.ToString(CultureInfo.InvariantCulture) + " - " + surface;
        }
    }

    /// <summary>One row for the sheet, with the names the Apps Script takes (tools/sheet-writer).</summary>
    public sealed class SheetRow
    {
        public string Tab = "";
        public string Manufacturer = "";
        public string Model = "";
        public string Tuner = "";
        public string TuneName = "";
        public string? Drivetrain;
        public string? Power;
        public string? Weight;
        public string? Suspension;
        public string? Tyres;
        /// <summary>"yyyy-MM-dd".</summary>
        public string? Date;
        /// <summary>"179 646 498".</summary>
        public string Code = "";

        /// <summary>Everything in the row, to tell whether a row was already sent as it is.</summary>
        public string Signature => string.Join("\u001f", Tab, Manufacturer, Model, Tuner, TuneName, Drivetrain, Power, Weight, Suspension, Tyres, Date, Code);
    }

    /// <summary>A tune on screen: the car from the catalog, what the screen said, and the class and PI read this time.</summary>
    public sealed class TuneSeen
    {
        public TuneSeen(CatalogCar car, string tuner, string tuneName, TuneDetails details)
        {
            Car = car;
            Tuner = tuner;
            TuneName = tuneName;
            Details = details;
        }

        public CatalogCar Car { get; }
        public string Tuner { get; }
        public string TuneName { get; }
        public TuneDetails Details { get; }
        /// <summary>Each reading of the tune's class and PI this time (the badge under "New", the chosen card).</summary>
        public List<(string? Class, int Pi)> Pis { get; } = new List<(string? Class, int Pi)>();
    }

    /// <summary>What happened to the tune being looked at, for the notice over the game.</summary>
    public enum SheetNews
    {
        None,
        /// <summary>The code was read; it goes to this tune once the tune is seen again after the window.</summary>
        CodeRead,
        /// <summary>The code came with no tune seen just before.</summary>
        CodeWithoutTune,
        /// <summary>Another tune came after the code window: the code is not trusted.</summary>
        CodeDropped,
        /// <summary>The code is the tune's, but something needed is still missing (the class).</summary>
        Waiting,
        /// <summary>The tune's creator asked to be left out of the Forza Paddock.</summary>
        OptedOut,
        /// <summary>Rows to send.</summary>
        Ready,
    }

    public sealed class SheetStep
    {
        public static readonly SheetStep Nothing = new SheetStep(SheetNews.None);

        public SheetStep(SheetNews news, SheetDraft? draft = null, IReadOnlyList<SheetRow>? rows = null)
        {
            News = news;
            Draft = draft;
            Rows = rows ?? new SheetRow[0];
        }

        public SheetNews News { get; }
        public SheetDraft? Draft { get; }
        public IReadOnlyList<SheetRow> Rows { get; }
    }

    /// <summary>
    /// One tune as read across screens (ADR-0033, item 3): the details top, the table after a scroll,
    /// and the share code window. Each field keeps the value read most often.
    /// </summary>
    public sealed class SheetDraft
    {
        private readonly Dictionary<string, Dictionary<string, int>> _fields = new Dictionary<string, Dictionary<string, int>>();
        /// <summary>Each PI read with a class letter that fits it, and how often.</summary>
        private readonly Dictionary<int, int> _lettered = new Dictionary<int, int>();
        /// <summary>Each PI read alone (no class letter), and how often.</summary>
        private readonly Dictionary<int, int> _bare = new Dictionary<int, int>();

        /// <summary>The words of a tune's name that tell tunes apart: classes ("A", "S1") and anything with a digit ("V2", "700").</summary>
        private static readonly string[] ClassWords = { "D", "C", "B", "A", "S1", "S2", "SL", "SI", "R", "X" };

        internal SheetDraft(CatalogCar car, string tuner, string tuneName)
        {
            Car = car;
            Tuner = tuner;
            TuneName = tuneName;
        }

        public CatalogCar Car { get; }
        public string Tuner { get; }
        public string TuneName { get; }
        public DateTime LastSeen { get; internal set; }
        public string? Code { get; internal set; }
        internal string? PendingCode;
        internal DateTime PendingAt;
        internal string? SentSignature;

        internal void Add(TuneSeen seen)
        {
            Vote("name", seen.TuneName);
            Vote("power", seen.Details.Power);
            Vote("weight", seen.Details.Weight);
            Vote("suspension", seen.Details.Suspension);
            Vote("tyres", seen.Details.Tyres);
            Vote("drivetrain", seen.Details.Drivetrain);
            Vote("created", seen.Details.Created);
            foreach (var (cls, pi) in seen.Pis)
            {
                var real = SheetRules.ClassOf(pi);
                // A class letter that does not fit the PI is a misreading: the PI is not taken.
                if (real == null || (cls != null && cls != real)) continue;
                var counts = cls != null ? _lettered : _bare;
                counts.TryGetValue(pi, out var n);
                counts[pi] = n + 1;
            }
        }

        /// <summary>A copy with the same tune and nothing read yet (another code came for it: a twin tune).</summary>
        internal SheetDraft Fresh() => new SheetDraft(Car, Tuner, TuneName) { LastSeen = LastSeen };

        private void Vote(string field, string? value)
        {
            if (value == null) return;
            if (!_fields.TryGetValue(field, out var votes)) _fields[field] = votes = new Dictionary<string, int>();
            votes.TryGetValue(value, out var n);
            votes[value] = n + 1;
        }

        private string? Field(string field) =>
            _fields.TryGetValue(field, out var votes) ? votes.OrderByDescending(v => v.Value).First().Key : null;

        /// <summary>
        /// The tune's PI once it is clear. Only a PI read at least once with its class letter counts
        /// (the card alone once read "100" for "A 700"): it scores 2 for each reading with the letter
        /// and 1 for each without, and needs 3 and twice the score of any other such PI.
        /// </summary>
        public int? Pi
        {
            get
            {
                var ranked = _lettered.Keys
                    .Select(pi => (pi, score: 2 * _lettered[pi] + (_bare.TryGetValue(pi, out var b) ? b : 0)))
                    .OrderByDescending(x => x.score)
                    .ToList();
                if (ranked.Count == 0) return null;
                var next = ranked.Count > 1 ? ranked[1].score : 0;
                return ranked[0].score >= 3 && ranked[0].score >= 2 * next ? ranked[0].pi : (int?)null;
            }
        }

        /// <summary>The class read most often with its letter so far, or null.</summary>
        private string? LetteredClass =>
            _lettered.Count == 0 ? null : SheetRules.ClassOf(_lettered.OrderByDescending(p => p.Value).First().Key);

        /// <summary>The sheet's rows for this tune: one per surface its name says.</summary>
        public List<SheetRow> Rows()
        {
            var rows = new List<SheetRow>();
            var pi = Pi;
            if (pi == null || Code == null) return rows;
            var name = Field("name") ?? TuneName;
            foreach (var surface in SheetRules.Surfaces(name))
            {
                var tab = SheetRules.Tab(pi.Value, surface);
                if (tab == null) continue;
                rows.Add(new SheetRow
                {
                    Tab = tab,
                    Manufacturer = Car.make,
                    Model = Car.year.ToString(CultureInfo.InvariantCulture) + " " + Car.model,
                    Tuner = Tuner,
                    TuneName = name,
                    Drivetrain = Field("drivetrain"),
                    Power = Field("power"),
                    Weight = Field("weight"),
                    Suspension = Field("suspension"),
                    Tyres = Field("tyres"),
                    Date = Field("created"),
                    Code = ShareCodeReader.Spaced(Code),
                });
            }
            return rows;
        }

        /// <summary>
        /// Whether a reading is this same tune. A tuner often has tunes of one car named alike ("A Road -
        /// Allround Meta", "S1 Road - Allround Meta", "A Dirt - …"), so a name that is not the same must
        /// differ only by the OCR: the same surfaces, the same class and number words. And a class read
        /// with its letter that is not this tune's is another tune, whatever its name.
        /// </summary>
        internal bool IsTune(TuneSeen seen)
        {
            if (seen.Car.id != Car.id || !Gamertag.Same(seen.Tuner, Tuner)) return false;
            var known = LetteredClass;
            if (known != null && seen.Pis.Any(p => p.Class != null && SheetRules.ClassOf(p.Pi) == p.Class && p.Class != known)) return false;
            var a = ScreenParser.Normalize(seen.TuneName);
            var b = ScreenParser.Normalize(TuneName);
            if (a == b) return true;
            return TuneCatalog.NameSimilarity(seen.TuneName, TuneName) >= 0.7
                   && SheetRules.Surfaces(seen.TuneName).SequenceEqual(SheetRules.Surfaces(TuneName))
                   && Marks(a) == Marks(b);
        }

        private static string Marks(string normalized) =>
            string.Join(" ", normalized.Split(' ')
                .Where(w => ClassWords.Contains(w) || w.Any(char.IsDigit))
                .Select(w => w == "SL" || w == "SI" ? "S1" : w));
    }

    /// <summary>
    /// The tunes being looked at, with the sheet mode on (ADR-0033). A tune goes to the sheet only
    /// after its share code is shown: the code window does not say whose code it is, so the code is
    /// the tune's seen just before the window, and is trusted once that same tune is seen again after it.
    /// </summary>
    public sealed class SheetBook
    {
        /// <summary>The code goes to a tune seen at most this long before the window.</summary>
        public static readonly TimeSpan CodeFor = TimeSpan.FromMinutes(2);

        private readonly Func<string, bool> _optedOut;
        private readonly Func<string, string> _tunerName;

        /// <param name="optedOut">Whether a tuner asked to be left out (data/manual/opt-out.yaml).</param>
        /// <param name="tunerName">The tuner's name as the site writes it ("K1Z Bard" for the "KIZ Bard" read).</param>
        public SheetBook(Func<string, bool> optedOut, Func<string, string> tunerName)
        {
            _optedOut = optedOut;
            _tunerName = tunerName;
        }

        /// <summary>The tune seen last, or null.</summary>
        public SheetDraft? Current { get; private set; }

        public SheetStep Seen(TuneSeen seen, DateTime now)
        {
            var dropped = false;
            if (Current == null || !Current.IsTune(seen))
            {
                dropped = Current?.PendingCode != null;
                Current = new SheetDraft(seen.Car, _tunerName(seen.Tuner), seen.TuneName);
            }
            var draft = Current;
            draft.Add(seen);
            draft.LastSeen = now;
            if (dropped) return new SheetStep(SheetNews.CodeDropped, draft);
            if (draft.PendingCode != null && now - draft.PendingAt <= CodeFor)
                draft.Code = draft.PendingCode;
            draft.PendingCode = null;
            return Next(draft);
        }

        /// <summary>The share code window was read (twice, the same digits).</summary>
        public SheetStep Code(string digits, DateTime now)
        {
            var draft = Current;
            if (draft == null || now - draft.LastSeen > CodeFor) return new SheetStep(SheetNews.CodeWithoutTune);
            if (draft.Code == digits || draft.PendingCode == digits) return SheetStep.Nothing;
            // Another code for a tune whose row already went: a twin tune (same name and class). What
            // was read of the first one is not taken for it.
            if (draft.Code != null) Current = draft = draft.Fresh();
            draft.PendingCode = digits;
            draft.PendingAt = now;
            return new SheetStep(SheetNews.CodeRead, draft);
        }

        private SheetStep Next(SheetDraft draft)
        {
            if (draft.Code == null) return SheetStep.Nothing;
            if (_optedOut(draft.Tuner)) return draft.SentSignature == "" ? SheetStep.Nothing : Mark(draft, "", SheetNews.OptedOut);
            var rows = draft.Rows();
            if (rows.Count == 0) return draft.SentSignature == "?" ? SheetStep.Nothing : Mark(draft, "?", SheetNews.Waiting);
            var signature = string.Join("\u001e", rows.Select(r => r.Signature));
            if (signature == draft.SentSignature) return SheetStep.Nothing;
            draft.SentSignature = signature;
            return new SheetStep(SheetNews.Ready, draft, rows);
        }

        private static SheetStep Mark(SheetDraft draft, string signature, SheetNews news)
        {
            draft.SentSignature = signature;
            return new SheetStep(news, draft);
        }
    }

    /// <summary>The tuners of data/manual/opt-out.yaml: one "gamertag: note" per line.</summary>
    public static class OptOutList
    {
        public static List<string> Parse(string? yaml)
        {
            var names = new List<string>();
            if (yaml == null) return names;
            foreach (var raw in yaml.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || char.IsWhiteSpace(line[0]) || line[0] == '#' || line[0] == '-') continue;
                var m = Regex.Match(line, @"^(?:'((?:[^']|'')*)'|""((?:[^""\\]|\\.)*)""|([^:#][^:]*?))\s*:");
                if (!m.Success) continue;
                var name = m.Groups[1].Success ? m.Groups[1].Value.Replace("''", "'") : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                if (name.Trim().Length > 0) names.Add(name.Trim());
            }
            return names;
        }

        public static bool Has(IEnumerable<string> list, string tuner) => list.Any(n => Gamertag.Same(n, tuner));
    }
}
