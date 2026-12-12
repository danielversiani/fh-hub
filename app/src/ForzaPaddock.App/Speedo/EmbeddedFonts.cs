using System;
using System.Drawing;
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
                    catch (Exception e) when (e is IOException || e is ArgumentException || e is ExternalException || e is OutOfMemoryException)
                    {
                        // Without it the speedometer falls back to Windows' own fonts.
                    }
                }
                return _medium;
            }
        }

        private static void Load()
        {
            var fonts = new PrivateFontCollection();
            _fonts = fonts;
            foreach (var name in new[] { "ForzaPaddock.fonts.Barlow-Medium.ttf", "ForzaPaddock.fonts.Barlow-MediumItalic.ttf" })
            {
                using (var stream = typeof(EmbeddedFonts).Assembly.GetManifestResourceStream(name))
                {
                    if (stream == null) continue;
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
                }
            }
            // Windows names both styles "Barlow Medium".
            foreach (var family in _fonts.Families)
                if (family.Name.IndexOf("Medium", StringComparison.OrdinalIgnoreCase) >= 0) _medium = family;
        }
    }
}
