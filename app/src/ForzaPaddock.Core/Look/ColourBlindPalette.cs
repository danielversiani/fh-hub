using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// A ready set of colours for what the overlays say with colour (faster and slower, hot and cold, good, a
    /// warning and bad, the red zone), safe for the two common red–green colour blindnesses (protanopia and
    /// deuteranopia): Okabe and Ito's palette (2008), each meaning given one of its colours, so no two meanings
    /// that show together are a pair those players confuse. The agent's suggestion (2026-12-18, item A7 of the
    /// UX pass): a starting point, not a mode. It writes the same fields the player edits one by one on each
    /// overlay's tab and in each speedometer's editor, and every colour stays the player's after it.
    /// <see cref="RestoreDefaults(DeltaBarDesign)"/> and its siblings put the shipped colours back.
    /// </summary>
    public static class ColourBlindPalette
    {
        // Okabe and Ito's colours, opaque, as the designs keep colours ("#AARRGGBB").
        public const string SkyBlue = "#FF56B4E9";
        public const string Orange = "#FFE69F00";
        public const string Vermilion = "#FFD55E00";
        public const string BluishGreen = "#FF009E73";
        public const string Yellow = "#FFF0E442";
        public const string Blue = "#FF0072B2";
        public const string ReddishPurple = "#FFCC79A7";

        // The meanings. Faster and cold are blue; slower is orange (lighter than vermilion: the delta bar is read
        // over the sky, where the owner found a deep red hard to read); bad, hot, the limit and the red zone are
        // vermilion; good is bluish green; a warning is yellow. A gradient fill runs from blue to yellow, both apart
        // from the vermilion red zone at its end.
        public const string Faster = SkyBlue;
        public const string Slower = Orange;
        public const string Good = BluishGreen;
        public const string Warn = Yellow;
        public const string Bad = Vermilion;
        public const string Cold = SkyBlue;
        public const string Redline = Vermilion;
        public const string Low = SkyBlue;
        public const string High = Yellow;

        // ---- The delta bar (its colours also light the radar's gap and the minimap's sectors) ----

        public static void Apply(DeltaBarDesign d)
        {
            d.fasterColour = Faster;
            d.slowerColour = Slower;
        }

        public static void RestoreDefaults(DeltaBarDesign d)
        {
            var fresh = new DeltaBarDesign();
            d.fasterColour = fresh.fasterColour;
            d.slowerColour = fresh.slowerColour;
        }

        // ---- The boxes (BoxOptions keeps "#RRGGBB") ----

        public static void Apply(BoxOptions o)
        {
            o.goodColour = Rgb(Good);
            o.badColour = Rgb(Bad);
            o.warnColour = Rgb(Warn);
            o.coldColour = Rgb(Cold);
        }

        public static void RestoreDefaults(BoxOptions o)
        {
            o.goodColour = BoxOptions.DefaultGoodColour;
            o.badColour = BoxOptions.DefaultBadColour;
            o.warnColour = BoxOptions.DefaultWarnColour;
            o.coldColour = BoxOptions.DefaultColdColour;
        }

        // ---- A speedometer design ----

        /// <summary>
        /// The red zone becomes vermilion, and the needle with it when it had the red zone's colour (a red needle
        /// says the same as the red zone; a white one, Legacy's, is the design's own). A fill with a gradient runs
        /// from blue to yellow; a fill of one colour is the design's identity (Legacy's white, the first style's
        /// lime) and stays, apart from the vermilion by lightness. The shift lights take the "Design" colours
        /// (the text's, then the red zone's) instead of green, yellow and red.
        /// </summary>
        public static void Apply(SpeedoDesign d)
        {
            var needleWasRedline = string.Equals(d.needleColour, d.redlineColour, StringComparison.OrdinalIgnoreCase);
            d.redlineColour = Redline;
            if (needleWasRedline) d.needleColour = Redline;
            if (d.gradient)
            {
                d.lowColour = Low;
                d.highColour = High;
            }
            d.lightColours = nameof(SpeedoLightColours.Design);
        }

        /// <summary>
        /// The shipped colours back on the fields <see cref="Apply(SpeedoDesign)"/> touches: a design that is a
        /// built-in style in everything but those fields and its name (a copy made for the palette) takes that
        /// style's; any other takes the class's defaults, the first style's lime and red.
        /// </summary>
        public static void RestoreDefaults(SpeedoDesign d)
        {
            var from = ShippedTwin(d) ?? new SpeedoDesign();
            d.lowColour = from.lowColour;
            d.highColour = from.highColour;
            d.redlineColour = from.redlineColour;
            d.needleColour = from.needleColour;
            d.lightColours = from.lightColours;
        }

        /// <summary>
        /// The built-in style this design differs from only in its name and in the fields the palette writes, or
        /// null. Both go through the files' format, so marks a file gets when read count for neither.
        /// </summary>
        public static SpeedoDesign? ShippedTwin(SpeedoDesign d)
        {
            var key = TwinKey(d);
            return SpeedoStyles.BuiltIn.FirstOrDefault(style => TwinKey(style) == key);
        }

        private static string TwinKey(SpeedoDesign d)
        {
            var copy = d.Copy();
            copy.name = "";
            copy.lowColour = copy.highColour = copy.redlineColour = copy.needleColour = "";
            copy.lightColours = "";
            return Json.Write(copy, indent: false);
        }

        // ---- A preset's snapshot ----

        /// <summary>The snapshot's delta bar and boxes; its speedometers are names, the designs are written by the app.</summary>
        public static void Apply(PresetLooks looks)
        {
            if (looks.DeltaBar != null) Apply(looks.DeltaBar);
            if (looks.Options != null) Apply(looks.Options);
        }

        public static void RestoreDefaults(PresetLooks looks)
        {
            if (looks.DeltaBar != null) RestoreDefaults(looks.DeltaBar);
            if (looks.Options != null) RestoreDefaults(looks.Options);
        }

        /// <summary>The colours that carry a meaning, each once, for a check that no two are the same.</summary>
        public static IReadOnlyList<string> Meanings { get; } = new[] { SkyBlue, Orange, Vermilion, BluishGreen, Yellow };

        /// <summary>"#AARRGGBB" as "#RRGGBB" (BoxOptions keeps its colours opaque, without the alpha).</summary>
        public static string Rgb(string argb)
        {
            var value = SpeedoColour.Parse(argb, 0xFFFFFFFF) & 0x00FFFFFF;
            return "#" + value.ToString("X6", CultureInfo.InvariantCulture);
        }
    }
}
