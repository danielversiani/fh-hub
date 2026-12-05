using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Races
{
    /// <summary>
    /// Finds the route a name read on the screen is, among the app's routes (ADR-0030, item 2): the
    /// whole name first, then the name with a few OCR mistakes, then only the route's own words
    /// ("Daikoku" in "Daikoku Circuit"), so a game in another language that translates "Circuit" still
    /// matches. A name that contains another (Legend Island Circuit, Legend Island Cross Country
    /// Circuit) goes to the longest route that matches whole.
    /// </summary>
    public sealed class RouteNames
    {
        /// <summary>Words that say a route's kind; a game in another language may translate them.</summary>
        private static readonly HashSet<string> KindWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "CIRCUIT", "SPRINT", "STREET", "RACE", "ROAD", "TRAIL", "SCRAMBLE", "TOUGE", "CROSS", "COUNTRY", "DRAG", "STRIP",
        };

        /// <summary>Small words of several languages, left out on both sides.</summary>
        private static readonly HashSet<string> SmallWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "THE", "OF", "DE", "DA", "DO", "DAS", "DOS", "DI", "DEL", "DU", "DES", "LA", "LE", "LES", "EL", "LOS", "DER", "DIE", "VON", "UND", "AND",
        };

        /// <summary>A whole name this close to a route's name (0 to 1, by letters) is that route.</summary>
        public const double CloseEnough = 0.85;

        private readonly List<Entry> _routes;

        public RouteNames(IEnumerable<RouteShape> routes)
        {
            _routes = routes
                .Where(r => r.name.Length > 0)
                .Select(r => new Entry(r))
                .ToList();
        }

        public int Count => _routes.Count;

        /// <summary>
        /// The route this text names, or null. <paramref name="circuit"/> is the kind the screen says
        /// (laps shown = a circuit), when it says one: it decides only when the name alone does not.
        /// </summary>
        public RouteShape? Find(string text, bool? circuit = null) => Match(text, circuit)?.Route;

        /// <summary>The route and how sure the match is (higher is surer); null when none.</summary>
        public RouteMatch? Match(string text, bool? circuit = null)
        {
            var normal = ScreenParser.Normalize(text);
            if (normal.Length < 3 || !normal.Any(char.IsLetter)) return null;
            var exact = _routes.FirstOrDefault(r => r.Normal == normal);
            if (exact != null) return new RouteMatch(exact.Route, 3.0);

            // The whole name with a few letters read wrong.
            Entry? best = null;
            var bestRatio = 0.0;
            foreach (var r in _routes)
            {
                var ratio = Similarity(normal, r.Normal);
                if (ratio > bestRatio || (ratio == bestRatio && best != null && r.Normal.Length > best.Normal.Length))
                {
                    bestRatio = ratio;
                    best = r;
                }
            }
            if (best != null && bestRatio >= CloseEnough) return new RouteMatch(best.Route, 2.0 + bestRatio);

            // Only the route's own words, with the kind the screen says.
            var words = Words(normal);
            if (words.Count == 0) return null;
            var found = new List<(Entry route, int own, int kind)>();
            foreach (var r in _routes)
            {
                if (r.Own.Count == 0) continue;
                if (circuit.HasValue && r.Route.IsCircuit != circuit.Value) continue;
                if (!r.Own.All(w => words.Any(x => SameWord(x, w)))) continue;
                var present = r.Kind.Count(w => words.Any(x => SameWord(x, w)));
                // Most of what was read is the route's words (a translated kind word is the rest).
                if ((r.Own.Count + present) * 2 < words.Count) continue;
                found.Add((r, r.Own.Count, present * 2 - r.Kind.Count));
            }
            if (found.Count == 0) return null;
            var top = found.OrderByDescending(f => f.own).ThenByDescending(f => f.kind).ToList();
            if (top.Count > 1 && top[1].own == top[0].own && top[1].kind == top[0].kind) return null;
            return new RouteMatch(top[0].route.Route, 1.0 + top[0].own * 0.1);
        }

        /// <summary>The words that count: no numbers, no single letters, no small words.</summary>
        private static List<string> Words(string normal) =>
            normal.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 1 && w.Any(char.IsLetter) && !SmallWords.Contains(w))
                .ToList();

        /// <summary>The same word, allowing one wrong letter in a long word and two in a very long one.</summary>
        internal static bool SameWord(string read, string word)
        {
            if (read == word) return true;
            var allowed = word.Length >= 8 ? 2 : word.Length >= 5 ? 1 : 0;
            if (allowed == 0 || Math.Abs(read.Length - word.Length) > allowed + 1) return false;
            return Distance(read, word) <= allowed;
        }

        /// <summary>1 for the same text, 0 for nothing in common (by the edits between them).</summary>
        public static double Similarity(string a, string b)
        {
            var longest = Math.Max(a.Length, b.Length);
            return longest == 0 ? 1.0 : 1.0 - (double)Distance(a, b) / longest;
        }

        /// <summary>Levenshtein distance: letters to add, remove or change to go from one to the other.</summary>
        public static int Distance(string a, string b)
        {
            var previous = new int[b.Length + 1];
            var current = new int[b.Length + 1];
            for (var j = 0; j <= b.Length; j++) previous[j] = j;
            for (var i = 1; i <= a.Length; i++)
            {
                current[0] = i;
                for (var j = 1; j <= b.Length; j++)
                {
                    var change = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                    current[j] = Math.Min(change, Math.Min(previous[j] + 1, current[j - 1] + 1));
                }
                var swap = previous;
                previous = current;
                current = swap;
            }
            return previous[b.Length];
        }

        private sealed class Entry
        {
            public Entry(RouteShape route)
            {
                Route = route;
                Normal = ScreenParser.Normalize(route.name);
                var words = Words(Normal);
                Own = words.Where(w => !KindWords.Contains(w)).ToList();
                Kind = words.Where(w => KindWords.Contains(w)).ToList();
            }

            public RouteShape Route { get; }
            public string Normal { get; }
            public List<string> Own { get; }
            public List<string> Kind { get; }
        }
    }

    /// <summary>A route found by its name, and how sure: 3 = the exact name, 2–3 = close, 1–2 = its own words.</summary>
    public sealed class RouteMatch
    {
        public RouteMatch(RouteShape route, double sure)
        {
            Route = route;
            Sure = sure;
        }

        public RouteShape Route { get; }
        public double Sure { get; }
    }

    /// <summary>What the routes of <c>routes.json</c> can be drawn as.</summary>
    public static class RouteDrawing
    {
        /// <summary>
        /// The route's points are in order along the road (no jump longer than 2% of the route's
        /// size), so they draw as a line. Only 14 of the 91 routes were, on 2026-12-04; the others
        /// are points traced from pictures, fine to recognise a route and not to draw it.
        /// </summary>
        public static bool InOrder(RouteShape route)
        {
            var pts = route.shape.Where(p => p.Length >= 2).ToList();
            if (pts.Count < 10) return false;
            double minX = pts.Min(p => p[0]), maxX = pts.Max(p => p[0]), minY = pts.Min(p => p[1]), maxY = pts.Max(p => p[1]);
            var size = Math.Sqrt((maxX - minX) * (maxX - minX) + (maxY - minY) * (maxY - minY));
            if (size <= 0) return false;
            for (var i = 1; i < pts.Count; i++)
            {
                double dx = pts[i][0] - pts[i - 1][0], dy = pts[i][1] - pts[i - 1][1];
                if (Math.Sqrt(dx * dx + dy * dy) > size * 0.02) return false;
            }
            return true;
        }
    }
}
