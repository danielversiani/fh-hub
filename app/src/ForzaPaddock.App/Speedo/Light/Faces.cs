using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// The light speedometers' typefaces: the free families the app carries (SIL Open Font License), each weight a file of
    /// its own inside the .exe. Measures are taken per letter at one size and scaled, so nothing jumps between sizes.
    /// </summary>
    internal static class Faces
    {
        private sealed class Face
        {
            public SKTypeface Type = SKTypeface.Default;
            public SKFont? Ruler;
            public readonly Dictionary<char, Letter> Letters = new Dictionary<char, Letter>();
        }

        private struct Letter
        {
            public ushort Glyph;
            public double Width, Up, Down;
        }

        private static readonly (string family, int weight)[] Files =
        {
            ("Saira", 300), ("Saira", 400), ("Saira", 500), ("Saira", 600), ("Saira", 700), ("Orbitron", 500), ("Orbitron", 700),
            ("Rajdhani", 300), ("Rajdhani", 400), ("Rajdhani", 500), ("Rajdhani", 600),
            ("Barlow Condensed", 300), ("Barlow Condensed", 400), ("Barlow Condensed", 500), ("Barlow Condensed", 600), ("Barlow Condensed", 700),
            // Model 7's thin, tall speed (2026-12-21): used only when its file is in Fonts/Light (see Has); else model 7 draws Barlow Condensed narrowed.
            ("Big Shoulders Display", 200),
        };

        private static readonly object Lock = new object();
        private static readonly Dictionary<string, Face> Kept = new Dictionary<string, Face>(StringComparer.Ordinal);
        private static readonly Dictionary<string, SKTextBlob?> Blobs = new Dictionary<string, SKTextBlob?>(StringComparer.Ordinal);

        /// <summary>Where a font file comes from, by its name ("Saira-500"): the .exe's resources.</summary>
        public static Func<string, Stream?> Source { get; set; } =
            name => typeof(Faces).Assembly.GetManifestResourceStream("ForzaPaddock.light." + name + ".ttf");

        private static readonly Dictionary<string, bool> Present = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Whether the app carries this family's file of the nearest weight (a family it lists may be left out of a build).</summary>
        public static bool Has(string family, int weight)
        {
            var file = "";
            var near = int.MaxValue;
            foreach (var f in Files)
                if (f.family == family && Math.Abs(f.weight - weight) < near)
                {
                    near = Math.Abs(f.weight - weight);
                    file = f.family.Replace(" ", "") + "-" + f.weight.ToString(CultureInfo.InvariantCulture);
                }
            if (file.Length == 0) return false;
            lock (Lock)
            {
                if (Present.TryGetValue(file, out var known)) return known;
                using (var s = Source(file)) return Present[file] = s != null;
            }
        }

        private static Face Of(string family, int weight)
        {
            var key = family + weight.ToString(CultureInfo.InvariantCulture);
            if (Kept.TryGetValue(key, out var face)) return face;
            // The nearest weight there is; a family the app does not carry comes out as Saira.
            var file = "Saira-500";
            var near = int.MaxValue;
            foreach (var f in Files)
                if (f.family == family && Math.Abs(f.weight - weight) < near)
                {
                    near = Math.Abs(f.weight - weight);
                    file = f.family.Replace(" ", "") + "-" + f.weight.ToString(CultureInfo.InvariantCulture);
                }
            face = new Face();
            using (var s = Source(file))
                if (s != null)
                    using (var data = SKData.Create(s))
                        face.Type = SKTypeface.FromData(data) ?? SKTypeface.Default;
            face.Ruler = new SKFont(face.Type, 1000) { Hinting = SKFontHinting.None, Subpixel = true, LinearMetrics = true };
            return Kept[key] = face;
        }

        private static Letter Of(Face f, char ch)
        {
            if (f.Letters.TryGetValue(ch, out var l)) return l;
            var glyph = f.Type.GetGlyph(ch);
            var widths = f.Ruler!.GetGlyphWidths(new[] { glyph }, out var boxes);
            l = new Letter { Glyph = glyph, Width = widths[0] / 1000.0, Up = -boxes[0].Top / 1000.0, Down = boxes[0].Bottom / 1000.0 };
            return f.Letters[ch] = l;
        }

        /// <summary>The width of a text at size 1.</summary>
        public static double Width(string family, int weight, string text) => Sum(family, weight, text, (a, l) => a + l.Width);
        public static double Ascent(string family, int weight, string text) => Sum(family, weight, text, (a, l) => Math.Max(a, l.Up));
        public static double Descent(string family, int weight, string text) => Sum(family, weight, text, (a, l) => Math.Max(a, l.Down));

        private static double Sum(string family, int weight, string text, Func<double, Letter, double> add)
        {
            lock (Lock)
            {
                var f = Of(family, weight);
                double v = 0;
                foreach (var ch in text) v = add(v, Of(f, ch));
                return v;
            }
        }

        /// <summary>A text laid out, kept while in use.</summary>
        public static SKTextBlob? Blob(string family, int weight, double size, double spacing, string text)
        {
            lock (Lock)
            {
                var key = string.Concat(family, weight.ToString(CultureInfo.InvariantCulture), "|" + size.ToString("R", CultureInfo.InvariantCulture),
                                        "|" + spacing.ToString("R", CultureInfo.InvariantCulture) + "|" + text);
                if (Blobs.TryGetValue(key, out var blob)) return blob;
                if (Blobs.Count > 1500)
                {
                    foreach (var b in Blobs.Values) b?.Dispose();
                    Blobs.Clear();
                }
                var f = Of(family, weight);
                var glyphs = new ushort[text.Length];
                var places = new SKPoint[text.Length];
                double x = 0;
                for (var i = 0; i < text.Length; i++)
                {
                    var l = Of(f, text[i]);
                    glyphs[i] = l.Glyph;
                    places[i] = new SKPoint((float)x, 0);
                    x += l.Width * size + spacing;
                }
                using (var font = new SKFont(f.Type, (float)size) { Hinting = SKFontHinting.None, Subpixel = true, LinearMetrics = true, Edging = SKFontEdging.Antialias })
                using (var make = new SKTextBlobBuilder())
                {
                    make.AddPositionedRun(glyphs, font, places);
                    blob = make.Build();
                }
                return Blobs[key] = blob;
            }
        }
    }
}
