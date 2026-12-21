using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The player's look for a box's text (the owner, 2026-12-15: "Outras opções de fontes, possibilidade de mudar as cores
    /// das fontes (RGB), com ou sem sombra, sombra dura ou macia"): the typeface, the colour of the plain text and the
    /// shadow, from the box's style (<see cref="BoxStyle.ForBox"/>: the shared look, or the box's own). Set once per box
    /// drawn (<see cref="Begin"/>); a box with the app's own text in every way draws exactly as before.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>A style's text look, made once per look (fonts, colours and faces kept with it).</summary>
        private sealed class Ink
        {
            /// <summary>What the kept layers add to their key: a layer drawn with another look is drawn again.</summary>
            public string Key = "";
            /// <summary>The family's name as the style keeps it ("" for the app's own).</summary>
            public string FontName = "";
            public FontFamily? Family;
            /// <summary>The dot matrix (2026-12-19): only the numbers take it, and only from <see cref="OwnDotsFrom"/> up.</summary>
            public bool Dots;
            /// <summary>The player's colour for the plain text; null for the app's own.</summary>
            public Color? Text;
            public ShadowLook Shadow;
            public Color ShadowColour;
            public float Distance;
            /// <summary>How far a soft shadow spreads, from its distance (the agent's suggestion: a little more the farther it falls).</summary>
            public float Blur => SoftBlur(Distance);
            /// <summary>A shadow of the player's own (none, hard or soft) in place of the app's rule.</summary>
            public bool OwnShadow => Shadow != ShadowLook.Auto;
            private Face? _display, _legacy;
            private readonly object _lock = new object();

            /// <summary>The numbers' face in the player's family (in place of Bahnschrift).</summary>
            public Face? Display
            {
                get
                {
                    if (Family == null) return null;
                    lock (_lock) return _display ??= FaceOf(Family, italic: false);
                }
            }

            /// <summary>The game-like look's face in the player's family: its italic if it has one, else leant like Bahnschrift is.</summary>
            public Face? Legacy
            {
                get
                {
                    if (Family == null) return null;
                    lock (_lock) return _legacy ??= FaceOf(Family, italic: true);
                }
            }
        }

        /// <summary>The look of the box being drawn on this thread; null for the app's own text.</summary>
        [ThreadStatic] private static Ink? _ink;
        /// <summary>A text on a lit chip is being drawn: no shadow of any kind, the player's neither.</summary>
        [ThreadStatic] private static bool _quiet;
        /// <summary>The box's text size (<see cref="TextScale"/>); 0 on a thread that never began a box.</summary>
        [ThreadStatic] private static float _textScale;

        /// <summary>
        /// The size of the box's text as a share of the app's own (the owner, 2026-12-20: "O que precisa ser possível é a pessoa
        /// controlar o tamanho das letras ali na hora de editar o layout"), set by <see cref="Begin"/> from the box's style. Every
        /// font and figure of the boxes passes through it (<see cref="FontOf"/>, <see cref="Display"/>, <see cref="CardFont"/>,
        /// <see cref="EmOf"/>, the G radar's scale), so all their text follows; the bands of text a box lays out under or
        /// beside its drawings grow with it where they would otherwise overlap (the minimap's times and best lap, the cards'
        /// label). At 1 every size is multiplied by exactly 1: the picture is the same as before, pixel for pixel.
        /// </summary>
        internal static float TextScale => _textScale > 0f ? _textScale : 1f;

        /// <summary>The box's title size (<see cref="TitleScale"/>); 0 on a thread that never began a box.</summary>
        [ThreadStatic] private static float _titleScale;

        /// <summary>
        /// The size of the box's title on top of its text size (the owner, 2026-12-21: "o título está gigante enquanto o texto de
        /// dentro da caixa ficou bom"), set by <see cref="Begin"/>. It goes into the title's size itself (<see cref="TitleSize"/>,
        /// <see cref="CardLabelSize"/>, the radar's and the minimap's own), so the title and the room laid out under it follow.
        /// </summary>
        internal static float TitleScale => _titleScale > 0f ? _titleScale : 1f;

        private static readonly object InksLock = new object();
        private static readonly Dictionary<string, Ink> Inks = new Dictionary<string, Ink>(StringComparer.Ordinal);

        /// <summary>A soft shadow's spread for a distance (also the sprites', which keep the distance in their key).</summary>
        private static float SoftBlur(float distance) => 1.25f + distance * 0.35f;

        /// <summary>
        /// Starts drawing a box with its style (already <see cref="BoxStyle.ForBox"/>): whether its text needs the app's
        /// shadow, and the player's look for it.
        /// </summary>
        private static void Begin(BoxStyle style)
        {
            _shadow = style.TextNeedsShadow;
            _ink = style.PlainText ? null : InkOf(style);
            // The cards' language (2026-12-19, BoxPainter.Cards.cs): the label, the dotted meters and the kept layers follow it.
            _cards = style.IsCards;
            // Its text size (2026-12-20).
            _textScale = style.TextScale;
            // Its title size (2026-12-21).
            _titleScale = style.TitleScale;
        }

        private static Ink InkOf(BoxStyle style)
        {
            var key = string.Concat(style.font, "|", style.textColour, "|", style.textShadow, "|", style.shadowColour, "|",
                                    style.ShadowDistance.ToString("R", CultureInfo.InvariantCulture));
            lock (InksLock)
            {
                if (Inks.TryGetValue(key, out var ink)) return ink;
                ink = new Ink
                {
                    Key = "|look:" + key,
                    FontName = style.font,
                    Family = BoxFonts.Family(style.font),
                    Dots = BoxFonts.IsDots(style.font),
                    Text = SpeedoColour.TryParse(style.textColour, out var text) ? Color.FromArgb(unchecked((int)text)) : (Color?)null,
                    Shadow = style.TextShadow,
                    ShadowColour = SpeedoColour.TryParse(style.shadowColour, out var shadow) ? Color.FromArgb(unchecked((int)shadow)) : Color.FromArgb(190, 0, 0, 0),
                    Distance = style.ShadowDistance,
                };
                // Only a few looks at a time (the shared one and the boxes' own).
                if (Inks.Count >= 32) Inks.Clear();
                Inks[key] = ink;
                return ink;
            }
        }

        /// <summary>
        /// The colour a text is drawn in. With the player's text colour, the plain text (white and the light greys: names,
        /// numbers, labels, the quieter lines) takes it, the greys as a fainter copy; the colours that mean something (green
        /// and red, the warnings, the classes, the ghost, the lime accent) and dark text on a chip stay (the agent's suggestion).
        /// </summary>
        private static Color InkOf(Color colour)
        {
            var chosen = _ink?.Text;
            if (chosen == null || !Plain(colour)) return colour;
            var c = chosen.Value;
            var light = Math.Max(colour.R, Math.Max(colour.G, colour.B));
            // White and the app's near-white keep the colour whole; its greys (0x9A… "Muted") a share as faint as they are grey.
            var share = light >= 0xE6 ? 1f : light / 242f;
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)Math.Round(colour.A * share * c.A / 255f))), c.R, c.G, c.B);
        }

        /// <summary>A white or light grey (no hue to speak of): the text that takes the player's colour.</summary>
        private static bool Plain(Color c)
        {
            var max = Math.Max(c.R, Math.Max(c.G, c.B));
            var min = Math.Min(c.R, Math.Min(c.G, c.B));
            return max >= 0x80 && max - min <= 24;
        }

        /// <summary>
        /// The offsets (in spreads) of a soft shadow's passes over text drawn as text: four faint copies around the shadow's
        /// place, cheap enough for every picture (they overlap in its middle).
        /// </summary>
        private static readonly PointF[] SoftPasses =
        {
            new PointF(-0.7f, -0.7f), new PointF(0.7f, -0.7f), new PointF(-0.7f, 0.7f), new PointF(0.7f, 0.7f),
        };

        /// <summary>
        /// The player's own shadow under a text drawn with GDI+ (in an area, or at a point when <paramref name="area"/> has no
        /// size): none, a sharp copy, or a few faint copies around it. False when the box follows the app's rule (Automática):
        /// the caller then draws the app's own shadow, if any, as before.
        /// </summary>
        private static bool OwnShadow(Graphics g, string text, Font font, RectangleF area, StringFormat? format, int textAlpha = 255)
        {
            var ink = _ink;
            if (ink == null || !ink.OwnShadow) return false;
            if (_quiet || ink.Shadow == ShadowLook.None || text.Length == 0) return true;
            var soft = ink.Shadow == ShadowLook.Soft;
            var passes = soft ? SoftPasses.Length : 1;
            var strength = ink.ShadowColour.A * Math.Max(0, Math.Min(255, textAlpha)) / 255f;
            // Each faint copy so that where they all overlap (inside the letters' shadow) it is as strong as a hard one.
            var alpha = soft ? 255f * (1f - (float)Math.Pow(1f - strength / 255f, 1.0 / passes)) : strength;
            if (alpha < 1f) return true;
            using (var b = new SolidBrush(Color.FromArgb((int)Math.Round(alpha), ink.ShadowColour.R, ink.ShadowColour.G, ink.ShadowColour.B)))
                for (var i = 0; i < passes; i++)
                {
                    var dx = ink.Distance + (soft ? SoftPasses[i].X * ink.Blur : 0f);
                    var dy = ink.Distance + (soft ? SoftPasses[i].Y * ink.Blur : 0f);
                    var at = new RectangleF(area.X + dx, area.Y + dy, area.Width, area.Height);
                    if (area.Width <= 0f && area.Height <= 0f)
                    {
                        if (format == null) g.DrawString(text, font, b, at.Location);
                        else g.DrawString(text, font, b, at.Location, format);
                    }
                    else if (format == null) g.DrawString(text, font, b, at);
                    else g.DrawString(text, font, b, at, format);
                }
            return true;
        }

        /// <summary>The player's family at a size, bold or not (its own bold when it has one), kept.</summary>
        private static readonly Dictionary<(string, long), Font> LookFonts = new Dictionary<(string, long), Font>();
        private static readonly object LookFontsLock = new object();

        /// <summary>The player's typeface for a text, or null to use the app's own.</summary>
        private static Font? LookFont(float size, bool bold)
        {
            var ink = _ink;
            var family = ink?.Family;
            // The dot matrix is for the numbers (NumberFont): words in dots cannot be read.
            if (family == null || ink!.Dots) return null;
            return KeptFont(ink!.FontName, family, size, bold);
        }

        /// <summary>A family at a size, kept by its name (the player's, and the cards' since 2026-12-19); null when it cannot be made.</summary>
        private static Font? KeptFont(string name, FontFamily family, float size, bool bold)
        {
            var key = (name, (long)(size * 4) * 2 + (bold ? 1 : 0));
            lock (LookFontsLock)
            {
                if (LookFonts.TryGetValue(key, out var font)) return font;
                var style = BoxFonts.StyleOf(family, bold);
                if (style == null) return null;
                try
                {
                    font = new Font(family, (float)Math.Round(size * 4) / 4f, style.Value, GraphicsUnit.Pixel);
                }
                catch (ArgumentException)
                {
                    return null;
                }
                // Many sizes of a few families; all made again past it (they are only a lookup to make). Not disposed here: a
                // box being painted may still hold one it took a moment ago (dragging a corner makes a new size every frame);
                // the collector frees them once nothing does.
                if (LookFonts.Count >= 400) LookFonts.Clear();
                LookFonts[key] = font;
                return font;
            }
        }

        /// <summary>
        /// A face (<see cref="Face"/>) in the player's family: the numbers' (its regular, or bold, or what it has) or the
        /// game-like look's (its italic, else leant as the app leans Bahnschrift). Null when the family cannot be measured.
        /// </summary>
        private static Face? FaceOf(FontFamily family, bool italic)
        {
            try
            {
                if (italic && family.IsStyleAvailable(FontStyle.Italic)) return new Face(family, FontStyle.Italic, 0f);
                var style = BoxFonts.StyleOf(family, false);
                return style == null ? null : new Face(family, style.Value, italic ? LegacyLean : 0f);
            }
            catch (Exception e) when (e is ArgumentException || e is System.Runtime.InteropServices.ExternalException)
            {
                return null;
            }
        }
    }
}
