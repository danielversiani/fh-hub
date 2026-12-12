using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Catalog
{
#pragma warning disable IDE1006 // JSON names, as the site's /data/browse.json writes them (src/lib/browse.ts)
    [DataContract]
    public sealed class CatalogCar
    {
        [DataMember] public string id = "";
        [DataMember] public string name = "";
        [DataMember] public int year;
        [DataMember] public string make = "";
        [DataMember] public string model = "";
        /// <summary>"common", "rare", "epic", "legendary", "forza-edition"; null when the site does not know.</summary>
        [DataMember] public string? rarity;
        /// <summary>
        /// The stock class ("A", "S1"…) and PI, from the official roster (src/lib/browse.ts); null and 0 in
        /// a copy of the site's data from before the app read them, or when the site does not know.
        /// </summary>
        [DataMember] public string? cls;
        [DataMember] public int pi;
    }

    [DataContract]
    public sealed class CatalogTune
    {
        [DataMember] public string id = "";
        [DataMember] public string car = "";
        [DataMember] public string? code;
        [DataMember] public string name = "";
        [DataMember] public string tuner = "";
        [DataMember] public string tunerName = "";
        [DataMember] public string? cls;
        [DataMember] public string? surface;
        [DataMember] public string? tier;
        [DataMember] public bool? recommended;
        [DataMember] public string? difficulty;
        [DataMember] public bool fromMeta;
        [DataMember] public double score;
        /// <summary>The ids of the sheets that list it ("kleis", "noa-miyako"…).</summary>
        [DataMember] public List<string>? sources;

        /// <summary>Short names of the sheets, as the owner calls them (2026-11-27).</summary>
        private static readonly Dictionary<string, string> SourceNames = new Dictionary<string, string>
        {
            ["noa-miyako"] = "Noa",
            ["kleis"] = "Kleis",
            ["attax-johnson"] = "Attax Johnson",
            ["letzelu-shirakawa"] = "Letz",
            ["fhstats"] = "fhstats",
            ["k1z-gray"] = "K1Z Gray",
            ["logikj"] = "LogikJ",
            ["logikj-playlist"] = "LogikJ",
            ["forza-paddock"] = "Forza Paddock",
            ["rivals-meta"] = "Rivals Meta",
        };

        /// <summary>Where the tune comes from, e.g. "Noa, Kleis" (a sheet not in the list shows its id).</summary>
        public string Sources() =>
            string.Join(", ", (sources ?? new List<string>()).Select(s => SourceNames.TryGetValue(s, out var name) ? name : s).Distinct());
    }

    /// <summary>The cars and tunes of the site's public data (already without pending sources and opted-out tuners).</summary>
    [DataContract]
    public sealed class TuneCatalog
    {
        [DataMember] public List<CatalogCar> cars = new List<CatalogCar>();
        [DataMember] public List<CatalogTune> tunes = new List<CatalogTune>();
#pragma warning restore IDE1006

        private Dictionary<string, List<CatalogTune>>? _byCar;

        /// <summary>
        /// The car a screen names: same year, and the make and model read. Two measures, the better
        /// counts: the words in common (a word with one letter wrong still counts), and the letters
        /// alone, without spaces and with the letters the OCR mixes up taken as one (O and 0; I, L and
        /// 1), so "M3GTS" is the M3 GTS and "0.114" is nearly "M4". A card cuts a long name short
        /// ("M4 COMPETITION COUP..."): then only the start of each car's name is compared. When the
        /// name read is a car's whole name, that car wins over its special editions (the M4
        /// Competition Coupé was not recognised because of its Welcome Pack, 2026-12-08); a name cut
        /// short that fits a car and its editions alike goes to the one with the card's rarity (a Forza
        /// Edition's card says so), else to the plain car. Null when unsure.
        /// </summary>
        public CatalogCar? FindCar(int? year, string text, string? rarity = null)
        {
            var read = Words(text);
            if (read.Count == 0) return null;
            var trimmed = text.TrimEnd();
            var cut = trimmed.EndsWith("..", StringComparison.Ordinal) || trimmed.EndsWith("…", StringComparison.Ordinal);
            var squashed = Squash(text);
            // A cut name too short says little: only the words count then.
            var letters = squashed.Length >= (cut ? 6 : 3);
            var scored = new List<(CatalogCar car, double score, bool whole, int words)>();
            foreach (var car in cars)
            {
                if (year.HasValue && car.year != year.Value) continue;
                var words = Words(car.make + " " + car.model);
                if (words.Count == 0) continue;
                var common = read.Count(r => words.Any(w => Races.RouteNames.SameWord(r, w)));
                // Mostly how much of what was read belongs to this car, a little how much of the car was read.
                var score = 0.75 * common / read.Count + 0.25 * common / words.Count;
                var name = Squash(car.make + " " + car.model);
                var whole = false;
                if (letters)
                {
                    var against = cut && name.Length > squashed.Length ? name.Substring(0, squashed.Length) : name;
                    var alike = Races.RouteNames.Similarity(squashed, against);
                    score = Math.Max(score, alike);
                    whole = alike >= 1.0;
                }
                scored.Add((car, score, whole, words.Count));
            }
            if (scored.Count == 0) return null;
            var ranked = scored.OrderByDescending(x => x.score).ThenBy(x => x.words).ToList();
            var best = ranked[0];
            if (best.score < 0.6) return null;
            if (ranked.Count == 1) return best.car;
            var second = ranked[1];
            if (best.score - second.score >= 0.1) return best.car;
            // Close: the whole name of one car only, or a plain car against its own special editions.
            var tied = ranked.Where(x => best.score - x.score < 0.1).ToList();
            if (rarity != null && PlainOf(tied.Select(x => x.car).ToList()) != null)
            {
                var wanted = ScreenParser.Normalize(rarity);
                var same = tied.Where(x => ScreenParser.Normalize(x.car.rarity ?? "") == wanted).ToList();
                if (same.Count == 1) return same[0].car;
            }
            var wholes = tied.Where(x => x.whole).ToList();
            if (wholes.Count >= 1)
            {
                var plain = PlainOf(wholes.Select(x => x.car).ToList());
                if (plain != null) return plain;
            }
            return PlainOf(tied.Select(x => x.car).ToList());
        }

        /// <summary>
        /// A card whose model the OCR left out ("M2"): the one car of that year and make with the card's
        /// rarity, or null when there are several (2026-12-08; 556 of the 681 cars are alone so).
        /// </summary>
        public CatalogCar? FindByMake(int? year, string make, string? rarity)
        {
            var found = CarsByMake(year, make, rarity);
            return found.Count == 1 ? found[0] : null;
        }

        /// <summary>The cars of that year and make (and rarity, when given).</summary>
        public List<CatalogCar> CarsByMake(int? year, string make, string? rarity = null)
        {
            var read = Squash(make);
            if (!year.HasValue || read.Length < 2) return new List<CatalogCar>();
            var wanted = rarity == null ? null : ScreenParser.Normalize(rarity);
            return cars
                .Where(c => c.year == year.Value && Races.RouteNames.Similarity(read, Squash(c.make)) >= 0.85)
                .Where(c => wanted == null || ScreenParser.Normalize(c.rarity ?? "") == wanted)
                .ToList();
        }

        /// <summary>
        /// Of cars that are one car and its special editions (each one's words hold the plain car's
        /// words), the plain one; null when they are different cars.
        /// </summary>
        private static CatalogCar? PlainOf(List<CatalogCar> cars)
        {
            if (cars.Count == 0) return null;
            var plain = cars.OrderBy(c => Words(c.make + " " + c.model).Count).First();
            var words = Words(plain.make + " " + plain.model);
            return cars.All(c => c == plain || words.All(Words(c.make + " " + c.model).Contains)) ? plain : null;
        }

        /// <summary>The letters and digits of a name, upper case, with the ones the OCR mixes up made one.</summary>
        internal static string Squash(string text)
        {
            var normal = ScreenParser.Normalize(text);
            var chars = new System.Text.StringBuilder(normal.Length);
            foreach (var c in normal)
            {
                if (c == ' ') continue;
                chars.Append(c == 'O' || c == 'Q' ? '0' : c == 'I' || c == 'L' ? '1' : c);
            }
            return chars.ToString();
        }

        /// <summary>The tunes of a car: the Forza Paddock's picks first, then by tier and score.</summary>
        public IReadOnlyList<CatalogTune> TunesFor(string carId)
        {
            if (_byCar == null)
            {
                _byCar = tunes.GroupBy(t => t.car).ToDictionary(g => g.Key, g => g
                    .OrderByDescending(t => t.recommended == true)
                    .ThenBy(t => TierOrder(t.tier))
                    .ThenByDescending(t => t.score)
                    .ToList());
            }
            return _byCar.TryGetValue(carId, out var list) ? list : (IReadOnlyList<CatalogTune>)Array.Empty<CatalogTune>();
        }

        /// <summary>What the catalog says of a tune on screen: the same tune, or only its tuner.</summary>
        public TuneVerdict Judge(string carId, string? name, string? creator)
        {
            if (string.IsNullOrWhiteSpace(creator)) return new TuneVerdict(TuneMatch.Unknown, null);
            // The OCR mixes up some letters ("KIZ Bard" for "K1Z Bard"): compared without them.
            var byTuner = TunesFor(carId).Where(t => Garage.Gamertag.Same(t.tunerName, creator)).ToList();
            if (byTuner.Count == 0) return new TuneVerdict(TuneMatch.NotListed, null);
            var title = Words(name ?? "");
            var same = byTuner
                .Select(t => (tune: t, words: Words(t.name)))
                .Select(x => (x.tune, score: title.Count == 0 ? 0 : 2.0 * title.Count(x.words.Contains) / (title.Count + x.words.Count)))
                .OrderByDescending(x => x.score)
                .First();
            return same.score >= 0.7
                ? new TuneVerdict(TuneMatch.Listed, same.tune)
                : new TuneVerdict(TuneMatch.TunerListed, byTuner[0]);
        }

        private static int TierOrder(string? tier)
        {
            switch (tier)
            {
                case "meta-plus": return 0;
                case "meta": return 1;
                case "t0.5": return 2;
                case "t1": return 3;
                case "t1.5": return 4;
                case "t2": return 5;
                case "t3": return 6;
                default: return 7;
            }
        }

        /// <summary>
        /// How alike two tune names are, 0 to 1, by words in common (Dice): "useable" in the game and
        /// "usable" in a sheet still make the same tune.
        /// </summary>
        public static double NameSimilarity(string a, string b)
        {
            var x = Words(a);
            var y = Words(b);
            return x.Count + y.Count == 0 ? 0 : 2.0 * x.Count(y.Contains) / (x.Count + y.Count);
        }

        private static List<string> Words(string text) =>
            ScreenParser.Normalize(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
    }

    public enum TuneMatch
    {
        /// <summary>No creator read.</summary>
        Unknown,
        /// <summary>This tune is in the Forza Paddock.</summary>
        Listed,
        /// <summary>This tune is not, but other tunes of the same tuner for this car are.</summary>
        TunerListed,
        /// <summary>Neither the tune nor its tuner, for this car.</summary>
        NotListed,
    }

    public sealed class TuneVerdict
    {
        public TuneVerdict(TuneMatch match, CatalogTune? tune)
        {
            Match = match;
            Tune = tune;
        }

        public TuneMatch Match { get; }
        public CatalogTune? Tune { get; }
    }
}
