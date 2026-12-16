using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using ForzaPaddock.App.Speedo;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The typefaces a box's text can take (the owner, 2026-12-15: "Outras opções de fontes"; his answer the same day: "Lista
    /// + do Windows"): the free ones that ship inside the app, then every family already installed on the player's PC. A
    /// style keeps a family by its name (<see cref="Core.Presets.BoxStyle.font"/>); a name this PC does not have draws the
    /// app's own typefaces, without a word.
    /// </summary>
    internal static class BoxFonts
    {
        /// <summary>
        /// The fonts that ship with the app, by the name the picker shows and the files keep, all under the SIL Open Font License
        /// 1.1 (THIRD_PARTY_NOTICES.md): Barlow Medium (already inside for the speedometers) and, at the owner's OK of
        /// 2026-12-15, Rajdhani, Orbitron, Oswald and Saira, each at a weight close to the app's own Bahnschrift SemiBold
        /// (<see cref="EmbeddedFonts.Named"/>). A new one goes into the resources (Fonts/), its licence into
        /// THIRD_PARTY_NOTICES.md, and one line here.
        /// </summary>
        public static readonly IReadOnlyList<(string Name, Func<FontFamily?> Family)> Bundled = new (string, Func<FontFamily?>)[]
        {
            ("Barlow Medium", EmbeddedFonts.Barlow),
            ("Rajdhani SemiBold", () => EmbeddedFonts.Named("Rajdhani SemiBold")),
            ("Orbitron Medium", () => EmbeddedFonts.Named("Orbitron Medium")),
            ("Oswald Medium", () => EmbeddedFonts.Named("Oswald Medium")),
            ("Saira SemiBold", () => EmbeddedFonts.Named("Saira SemiBold")),
        };

        private static readonly object Lock = new object();
        /// <summary>Each name asked for, found or not (a missing font is not looked for again at every picture).</summary>
        private static readonly Dictionary<string, FontFamily?> Found = new Dictionary<string, FontFamily?>(StringComparer.OrdinalIgnoreCase);
        private static string[]? _installed;

        /// <summary>The family a style's name stands for; null for "" (the app's own) or a name this PC does not have.</summary>
        public static FontFamily? Family(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var key = name!.Trim();
            lock (Lock)
            {
                if (Found.TryGetValue(key, out var known)) return known;
                FontFamily? family = null;
                foreach (var (bundled, of) in Bundled)
                    if (string.Equals(bundled, key, StringComparison.OrdinalIgnoreCase))
                    {
                        family = of();
                        break;
                    }
                if (family == null)
                {
                    try
                    {
                        family = new FontFamily(key);
                    }
                    catch (Exception e) when (e is ArgumentException || e is ExternalException)
                    {
                        // Not on this PC (a preset from another one, a font taken away): the app's own, silently.
                    }
                }
                // A family with none of the four styles cannot draw anything.
                if (family != null && FirstStyle(family) == null) family = null;
                // A handful of names at most (the shared look and the boxes' own); never many.
                if (Found.Count > 64) Found.Clear();
                Found[key] = family;
                return family;
            }
        }

        /// <summary>
        /// The families installed on this PC, by name, sorted, once per run (a font installed meanwhile shows the next time
        /// the app opens). The vertical ones ("@…") are left out.
        /// </summary>
        public static IReadOnlyList<string> Installed()
        {
            lock (Lock)
            {
                if (_installed != null) return _installed;
                try
                {
                    using (var fonts = new InstalledFontCollection())
                        _installed = fonts.Families.Select(f => f.Name).Where(n => n.Length > 0 && n[0] != '@')
                                          .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToArray();
                }
                catch (Exception e) when (e is ArgumentException || e is ExternalException)
                {
                    _installed = new string[0];
                }
                return _installed;
            }
        }

        /// <summary>
        /// The style to draw a family in: bold when asked and it has one, else its regular, else whichever it has (a family
        /// with only an italic draws in italic). Null for a family with none of the four.
        /// </summary>
        public static FontStyle? StyleOf(FontFamily family, bool bold)
        {
            if (bold && family.IsStyleAvailable(FontStyle.Bold)) return FontStyle.Bold;
            return FirstStyle(family);
        }

        private static FontStyle? FirstStyle(FontFamily family)
        {
            foreach (var style in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FontStyle.Bold | FontStyle.Italic })
                if (family.IsStyleAvailable(style)) return style;
            return null;
        }
    }
}
