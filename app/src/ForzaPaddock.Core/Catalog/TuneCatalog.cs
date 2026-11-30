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
        /// The car a screen names: same year, and the most words of make and model in common. Cards cut
        /// long names short, so the words read count more than the words missing. Null when unsure.
        /// </summary>
        public CatalogCar? FindCar(int? year, string text)
        {
            var read = Words(text);
            if (read.Count == 0) return null;
            CatalogCar? best = null;
            double bestScore = 0, second = 0;
            foreach (var car in cars)
            {
                if (year.HasValue && car.year != year.Value) continue;
                var words = Words(car.make + " " + car.model);
                var common = read.Count(words.Contains);
                // Mostly how much of what was read belongs to this car, a little how much of the car was read.
                var score = 0.75 * common / read.Count + 0.25 * common / Math.Max(1, words.Count);
                if (score > bestScore)
                {
                    second = bestScore;
                    bestScore = score;
                    best = car;
                }
                else if (score > second)
                {
                    second = score;
                }
            }
            return bestScore >= 0.6 && bestScore - second >= 0.1 ? best : null;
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
            var who = ScreenParser.Normalize(creator!);
            var byTuner = TunesFor(carId).Where(t => ScreenParser.Normalize(t.tunerName) == who).ToList();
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
