using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Garage
{
    /// <summary>
    /// Whether two tune names are the same tune, strictly enough to tell which car a number is
    /// (2026-12-11). Tuners reuse one name on many cars, changing only a number or a word: "Road Handling
    /// 54.8 Shira Clean (buffed meta)" on one car and "Road Allround 54.3 Shira Clean (buffed meta)" on
    /// another were taken as one tune by <see cref="Catalog.TuneCatalog.NameSimilarity"/>, which splits
    /// "54.8" into "54" and "8" (6 of 8 words alike), and a number got the wrong car. So the numbers must
    /// be the same, and the words too, but for a slip of a letter or two (the OCR, a sheet that fixed a
    /// typo): another word, a word more or less, or another class letter ("A Road" and "B Road") is
    /// another tune.
    /// </summary>
    public static class TuneNames
    {
        /// <summary>A number in a name: "54.8", "54,8" (the OCR), "0:54.8", "1.1" in "V1.1".</summary>
        private static readonly Regex Number = new Regex("[0-9]+(?:[.,:][0-9]+)*", RegexOptions.CultureInvariant);

        /// <summary>A name taken apart once, to compare it with many.</summary>
        public sealed class Parsed
        {
            internal Parsed(IReadOnlyList<string> numbers, IReadOnlyList<string> words)
            {
                Numbers = numbers;
                Words = words;
            }

            /// <summary>Each number's digits only ("54.8" is "548"), sorted.</summary>
            public IReadOnlyList<string> Numbers { get; }

            /// <summary>The words made of letters only, normalized (<see cref="ScreenParser.Normalize"/>), in their order.</summary>
            public IReadOnlyList<string> Words { get; }

            public bool Empty => Numbers.Count == 0 && Words.Count == 0;
        }

        public static Parsed Parse(string? name)
        {
            var text = name ?? "";
            var numbers = new List<string>();
            foreach (Match m in Number.Matches(text))
            {
                var digits = new StringBuilder(m.Value.Length);
                foreach (var c in m.Value)
                    if (c >= '0' && c <= '9') digits.Append(c);
                numbers.Add(digits.ToString());
            }
            numbers.Sort(StringComparer.Ordinal);
            var rest = Number.Replace(text, " ");
            var words = ScreenParser.Normalize(rest)
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.All(char.IsLetter))
                .ToList();
            return new Parsed(numbers, words);
        }

        /// <summary>
        /// The same tune: the same numbers (as many of each; 54.8 is never 54.3, V1.1 never V1.2) and the same
        /// words but for a slip (<see cref="SameWords"/>). An empty name is no tune.
        /// </summary>
        public static bool SameTune(string? a, string? b) => SameTune(Parse(a), Parse(b));

        public static bool SameTune(Parsed a, Parsed b)
        {
            if (a.Empty || b.Empty) return false;
            if (!a.Numbers.SequenceEqual(b.Numbers, StringComparer.Ordinal)) return false;
            return SameWords(a.Words, b.Words);
        }

        /// <summary>
        /// The same words, in any order, but for a slip: the words of each name that the other does not have,
        /// put together in their order, are the same letters (only the spaces differ: "SHIRACLEAN") or differ
        /// by one letter (two when both are 10 letters or more; none under 5), and none of them is a single
        /// letter, which is a class ("A Road" is never "B Road"). So "useable" is "usable", and "Handling" is
        /// never "Allround", "Road" never "Dirt", and a word more or less is another tune.
        /// </summary>
        public static bool SameWords(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            var onlyA = Without(a, b);
            var onlyB = Without(b, a);
            if (onlyA.Count == 0 && onlyB.Count == 0) return true;
            var x = string.Concat(onlyA);
            var y = string.Concat(onlyB);
            if (x == y) return true;
            if (onlyA.Any(w => w.Length == 1) || onlyB.Any(w => w.Length == 1)) return false;
            var shorter = Math.Min(x.Length, y.Length);
            var allowed = shorter >= 10 ? 2 : shorter >= 5 ? 1 : 0;
            return allowed > 0 && Distance(x, y) <= allowed;
        }

        /// <summary>The words of <paramref name="a"/> that <paramref name="b"/> does not have (as many of each), in their order.</summary>
        private static List<string> Without(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            var left = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var w in b) left[w] = left.TryGetValue(w, out var n) ? n + 1 : 1;
            var rest = new List<string>();
            foreach (var w in a)
            {
                if (left.TryGetValue(w, out var n) && n > 0) left[w] = n - 1;
                else rest.Add(w);
            }
            return rest;
        }

        /// <summary>How many letters must be added, taken out or changed to make one text the other (Levenshtein).</summary>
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
    }
}
