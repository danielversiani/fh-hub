using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>
    /// The typeface that ships inside the app: Barlow Medium, upright and italic (SIL Open Font License
    /// 1.1, Fonts/OFL.txt; the site's typeface, and the closest free one to the game's speedometer, by the
    /// owner's prints of 2026-12-04). Loaded once from the resources. GDI+ reads the fonts' memory while
    /// it draws, so that memory is kept for as long as the app runs. Only whole families: GDI+ does not
    /// reliably find a family with an italic and no upright face (a SemiBold Italic alone came out upright
    /// in some runs), so Legacy makes its heavy numbers from Medium (SpeedoPainter.LegacyWeight).
    /// Each collection is checked after it loads and loaded again when it came out wrong (2026-12-19, <see cref="Loaded"/>).
    /// </summary>
    internal static class EmbeddedFonts
    {
        private static readonly object Lock = new object();
        private static bool _loaded;
        // Kept, like the memory: the families die with the collection.
        private static PrivateFontCollection? _fonts;
        private static FontFamily? _medium;

        /// <summary>Barlow Medium (upright and italic); null when Windows would not load it.</summary>
        public static FontFamily? Barlow()
        {
            lock (Lock)
            {
                if (!_loaded)
                {
                    _loaded = true;
                    try
                    {
                        Load();
                    }
                    catch (Exception e) when (e is IOException || e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidOperationException)
                    {
                        // Without it the speedometer falls back to Windows' own fonts.
                    }
                }
                return _medium;
            }
        }

        private static void Load()
        {
            // Windows names both styles "Barlow Medium": one family, whose upright is not its italic.
            _fonts = Loaded(new[] { "ForzaPaddock.fonts.Barlow-Medium.ttf", "ForzaPaddock.fonts.Barlow-MediumItalic.ttf" }, gdi: false,
                            fonts => fonts.Families.Length == 1 && Leans(fonts.Families[0]));
            foreach (var family in _fonts.Families)
                if (family.Name.IndexOf("Medium", StringComparison.OrdinalIgnoreCase) >= 0) _medium = family;
        }

        /// <summary>Collections that came out wrong: kept, as their memory is (nothing says what GDI+ still holds of them).</summary>
        private static readonly List<PrivateFontCollection> Spoilt = new List<PrivateFontCollection>();

        /// <summary>
        /// A collection of fonts from the resources, checked. In about 4 runs of 100 GDI+ takes a font added from memory for one
        /// of another collection loaded before (2026-12-19: the cards' Barlow came out in italic, its upright taken for the last
        /// Space Mono; the other way round, a typeface was missing). The fonts loaded once more come out right, so a collection
        /// that fails its check is put aside and made again.
        /// </summary>
        /// <param name="gdi">Also for Windows' own text drawing (<see cref="AddFontMemResourceEx"/>).</param>
        private static PrivateFontCollection Loaded(string[] names, bool gdi, Func<PrivateFontCollection, bool> right)
        {
            for (var attempt = 1; ; attempt++)
            {
                var fonts = new PrivateFontCollection();
                var memories = new List<KeyValuePair<IntPtr, int>>();
                foreach (var name in names) AddResource(fonts, name, memories);
                if (attempt < 6 && !right(fonts))
                {
                    Spoilt.Add(fonts);
                    continue;
                }
                // For Windows' own text drawing too (the window's labels, titles and buttons, 2026-12-19): GDI does not see
                // a GDI+ private font. This process only, and gone with it.
                if (gdi)
                    foreach (var memory in memories) AddFontMemResourceEx(memory.Key, (uint)memory.Value, IntPtr.Zero, out _);
                return fonts;
            }
        }

        /// <summary>Whether a family's italic is not its upright: an "l" in italic takes more width.</summary>
        private static bool Leans(FontFamily family)
        {
            if (!family.IsStyleAvailable(FontStyle.Regular) || !family.IsStyleAvailable(FontStyle.Italic)) return false;
            float Width(FontStyle style)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddString("l", family, (int)style, 100f, PointF.Empty, StringFormat.GenericTypographic);
                    return path.GetBounds().Width;
                }
            }
            return Width(FontStyle.Regular) * 1.3f < Width(FontStyle.Italic);
        }

        // The box fonts (Overlay/BoxFonts.cs, the owner's OK of 2026-12-15), all in one collection loaded at the first ask.
        private static readonly string[] BoxFiles =
        {
            "ForzaPaddock.fonts.Rajdhani-SemiBold.ttf", "ForzaPaddock.fonts.Orbitron.ttf",
            "ForzaPaddock.fonts.Oswald.ttf", "ForzaPaddock.fonts.Saira.ttf",
            // The cards' (the owner's OK of 2026-12-19, Overlay/BoxPainter.CardFonts.cs).
            "ForzaPaddock.fonts.Doto.ttf", "ForzaPaddock.fonts.BarlowCondensed-SemiBold.ttf",
            "ForzaPaddock.fonts.SpaceMono-Regular.ttf", "ForzaPaddock.fonts.SpaceMono-Bold.ttf",
        };
        /// <summary>The families the app asks for of them: a collection without one is loaded again.</summary>
        private static readonly string[] BoxFamilies =
        {
            "Rajdhani SemiBold", "Orbitron Medium", "Oswald Medium", "Saira SemiBold", "Doto Black", "Barlow Condensed SemiBold", "Space Mono",
        };
        private static bool _boxLoaded;
        private static PrivateFontCollection? _boxFonts;

        /// <summary>
        /// One of the box fonts by the name Windows gives it, e.g. "Oswald Medium" (Orbitron, Oswald and Saira are variable
        /// fonts: Windows lists each named weight as a family of its own); null when it is not there or would not load.
        /// </summary>
        public static FontFamily? Named(string name)
        {
            lock (Lock)
            {
                if (!_boxLoaded)
                {
                    _boxLoaded = true;
                    try
                    {
                        _boxFonts = Loaded(BoxFiles, gdi: true, fonts => Array.TrueForAll(BoxFamilies, name => FamilyIn(fonts, name) != null));
                    }
                    catch (Exception e) when (e is IOException || e is ArgumentException || e is ExternalException || e is OutOfMemoryException || e is InvalidOperationException)
                    {
                        // Without them the picker's bundled names draw the app's own typefaces.
                    }
                }
                return _boxFonts == null ? null : FamilyIn(_boxFonts, name);
            }
        }

        private static FontFamily? FamilyIn(PrivateFontCollection fonts, string name)
        {
            foreach (var family in fonts.Families)
                if (string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase)) return family;
            return null;
        }

        private static void AddResource(PrivateFontCollection fonts, string name, List<KeyValuePair<IntPtr, int>> memories)
        {
            using (var stream = typeof(EmbeddedFonts).Assembly.GetManifestResourceStream(name))
            {
                if (stream == null) return;
                var bytes = new byte[stream.Length];
                var read = 0;
                while (read < bytes.Length)
                {
                    var n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                // Never freed: the collection draws from it until the app closes.
                var memory = Marshal.AllocCoTaskMem(read);
                Marshal.Copy(bytes, 0, memory, read);
                fonts.AddMemoryFont(memory, read);
                memories.Add(new KeyValuePair<IntPtr, int>(memory, read));
            }
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr font, uint size, IntPtr reserved, out uint count);
    }
}
