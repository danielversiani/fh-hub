using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// What the boxes that stand in for the game's HUD share (laps, times, position, compass; the owner's
    /// request of 2026-12-10): numbers drawn as outlines placed by their ink, with every figure as wide as
    /// the widest so a running clock never jitters (neither Bahnschrift's nor Barlow's figures are all one
    /// width), each glyph made once and kept as a small picture (filling heavy letters is slow in GDI+);
    /// the times and distances as written in them; the "!" of a lap with a rewind; and the game-like
    /// look's plates.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// A typeface as these boxes draw it, measured once: the height of a figure's ink, where it ends
        /// below the baseline, and each sign's advance (all per em).
        /// </summary>
        private sealed class Face
        {
            private readonly object _lock = new object();
            private readonly Dictionary<char, float> _advances = new Dictionary<char, float>();
            private readonly Font _sample;
            public readonly FontFamily Family;
            public readonly FontStyle Style;
            /// <summary>How far the outlines are leant (x per unit up) when the family has no italic of its own; 0 otherwise.</summary>
            public readonly float Lean;
            public readonly float Ascent, Cap, Below, Figure;

            public Face(FontFamily family, FontStyle style, float lean)
            {
                Family = family;
                Style = style;
                Lean = lean;
                _sample = new Font(family, 100f, style, GraphicsUnit.Pixel);
                Ascent = family.GetCellAscent(style) / (float)family.GetEmHeight(style);
                using (var path = new GraphicsPath())
                {
                    path.AddString("0", family, (int)style, 100f, new PointF(0f, -Ascent * 100f), StringFormat.GenericTypographic);
                    var ink = path.GetBounds();
                    Cap = Math.Max(0.1f, ink.Height / 100f);
                    Below = ink.Bottom / 100f;
                }
                var widest = 0f;
                foreach (var c in "0123456789") widest = Math.Max(widest, Advance(c));
                Figure = widest;
            }

            /// <summary>A sign's advance, per em.</summary>
            public float Advance(char c)
            {
                lock (_lock)
                {
                    if (_advances.TryGetValue(c, out var a)) return a;
                    using (var bitmap = new Bitmap(1, 1))
                    using (var g = Graphics.FromImage(bitmap))
                    using (var format = new StringFormat(StringFormat.GenericTypographic))
                    {
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                        a = g.MeasureString(c.ToString(), _sample, PointF.Empty, format).Width / 100f;
                    }
                    _advances[c] = a;
                    return a;
                }
            }
        }

        private static readonly object FacesLock = new object();
        private static Face? _displayFace, _legacyFace;

        /// <summary>The boxes' numbers: Bahnschrift SemiBold, like <see cref="Display"/>; the player's typeface when the box has one (2026-12-15).</summary>
        private static Face DisplayFace
        {
            get
            {
                if (_ink?.Display is Face look) return look;
                return UsualFace;
            }
        }

        /// <summary>The numbers' face without the player's: a card's own, or Bahnschrift.</summary>
        private static Face UsualFace
        {
            get
            {
                // A card's own (2026-12-19, BoxPainter.CardFonts.cs).
                if (CardNumbers is Face card) return card;
                lock (FacesLock) return _displayFace ??= new Face(FamilyOr("Bahnschrift SemiBold"), FontStyle.Regular, 0f);
            }
        }

        /// <summary>
        /// The game-like look's type: Barlow Medium Italic, the Legacy speedometer's (embedded, SIL OFL),
        /// made heavier by a line around it; Bahnschrift leant when Barlow would not load.
        /// </summary>
        private static Face LegacyFace
        {
            get
            {
                // The player's typeface (2026-12-15): its italic, or leant.
                if (_ink?.Legacy is Face look) return look;
                return UsualLegacyFace;
            }
        }

        /// <summary>The game-like look's words: the same type, but never in dots, which only the numbers take (2026-12-19).</summary>
        private static Face LegacyWords => _ink is Ink ink && ink.Dots ? UsualLegacyFace : LegacyFace;

        /// <summary>The game-like look's type without the player's.</summary>
        private static Face UsualLegacyFace
        {
            get
            {
                lock (FacesLock)
                {
                    if (_legacyFace != null) return _legacyFace;
                    var barlow = EmbeddedFonts.Barlow();
                    _legacyFace = barlow != null && barlow.IsStyleAvailable(FontStyle.Italic)
                        ? new Face(barlow, FontStyle.Italic, 0f)
                        : new Face(FamilyOr("Bahnschrift SemiBold"), FontStyle.Regular, 0.2f);
                    return _legacyFace;
                }
            }
        }

        private static FontFamily FamilyOr(string name)
        {
            try
            {
                return new FontFamily(name);
            }
            catch (ArgumentException)
            {
                return FontFamily.GenericSansSerif;
            }
        }

        private static readonly string[] Signs = new string[128];
        private static readonly Dictionary<char, string> OtherSigns = new Dictionary<char, string>();

        /// <summary>A sign as a string, made once ("–", "º" and "°" too), so drawing a clock makes none.</summary>
        private static string Sign(char c)
        {
            if (c < 128) return Signs[c] ??= c.ToString();
            lock (OtherSigns)
            {
                if (!OtherSigns.TryGetValue(c, out var s)) OtherSigns[c] = s = c.ToString();
                return s;
            }
        }

        /// <summary>A glyph's (or a word's) outline, kept: its fill, and the line that makes it heavier (null when none).</summary>
        private sealed class Glyph
        {
            public GraphicsPath Fill = null!;
            public GraphicsPath? Line;
            /// <summary>Where its ink starts from its pen position, once asked (<see cref="InkLeft"/>).</summary>
            public float? Left;
        }

        private static readonly object GlyphsLock = new object();
        private static readonly Dictionary<(Face, string, int, int, int), Glyph> Glyphs = new Dictionary<(Face, string, int, int, int), Glyph>();
        /// <summary>Kept outlines at most (a few sizes of the signs and words in the boxes); all made again past it.</summary>
        private const int MaxGlyphs = 600;

        /// <summary>
        /// The em that gives a figure's ink <paramref name="cap"/> tall with the line around it, in quarter pixels (so outlines can
        /// be kept), times the box's text size (2026-12-20, <see cref="TextScale"/>): every figure drawn as outlines, and every
        /// width measured for one, follows it.
        /// </summary>
        private static float EmOf(Face face, float cap, float weight) => (float)Math.Max(1.0, Math.Round((cap - weight) * TextScale / face.Cap * 4f) / 4.0);

        /// <summary>
        /// A text's outline at <paramref name="em"/>, its baseline at y = 0 and its start at x = 0, narrowed and
        /// leant as its face asks, with the line that makes it <paramref name="weight"/> heavier already widened:
        /// made once and kept, since widening a line around letters is the slow part of drawing them.
        /// </summary>
        private static Glyph KeptGlyph(Face face, string text, float em, float weight, float squeeze)
        {
            var key = (face, text, (int)Math.Round(em * 4f), (int)Math.Round(weight * 20f), (int)Math.Round(squeeze * 1000f));
            lock (GlyphsLock)
            {
                if (Glyphs.TryGetValue(key, out var glyph)) return glyph;
                if (Glyphs.Count >= MaxGlyphs)
                {
                    foreach (var old in Glyphs.Values)
                    {
                        old.Fill.Dispose();
                        old.Line?.Dispose();
                    }
                    Glyphs.Clear();
                }
                weight = key.Item4 / 20f;
                // Winding: Bahnschrift's figures are made of overlapping strokes, which the default fill would cut out.
                var fill = new GraphicsPath(FillMode.Winding);
                DotFace.AddString(fill, text, face.Family, face.Style, em, new PointF(0f, -face.Ascent * em));
                if (squeeze != 1f || face.Lean != 0f)
                    using (var m = new Matrix(squeeze, 0f, -face.Lean, 1f, 0f, 0f))
                        fill.Transform(m);
                GraphicsPath? line = null;
                if (weight > 0f && fill.PointCount > 0)
                {
                    line = (GraphicsPath)fill.Clone();
                    line.FillMode = FillMode.Winding;
                    using (var pen = new Pen(Color.Black, weight) { LineJoin = LineJoin.Round })
                        line.Widen(pen);
                }
                glyph = new Glyph { Fill = fill, Line = line };
                Glyphs[key] = glyph;
                return glyph;
            }
        }

        /// <summary>
        /// Where a text drawn whole by <see cref="Figures"/> (not tabular) starts its ink, from its pen
        /// position: its side bearing, a leant foot, the line around it. Kept with its outline.
        /// </summary>
        private static float InkLeft(Face face, string text, float em, float weight, float squeeze)
        {
            lock (GlyphsLock)
            {
                var glyph = KeptGlyph(face, text, em, weight, squeeze);
                if (glyph.Left == null)
                {
                    var left = glyph.Fill.PointCount > 0 ? glyph.Fill.GetBounds().Left : 0f;
                    if (glyph.Line != null) left = Math.Min(left, glyph.Line.GetBounds().Left);
                    glyph.Left = left;
                }
                return glyph.Left.Value;
            }
        }

        /// <summary>The advance of a text drawn by <see cref="Figures"/>, without drawing it.</summary>
        private static float OutlineWidth(Face face, string text, float cap, float weight, bool tabular, float squeeze)
        {
            face = Sized(face, cap);
            var em = EmOf(face, cap, weight);
            var x = 0f;
            foreach (var c in text) x += (tabular && c >= '0' && c <= '9' ? face.Figure : face.Advance(c)) * em;
            return x * squeeze;
        }

        private static void Fill(Graphics g, Glyph glyph, Brush brush, float x, float y)
        {
            g.TranslateTransform(x, y);
            g.FillPath(brush, glyph.Fill);
            if (glyph.Line != null) g.FillPath(brush, glyph.Line);
            g.TranslateTransform(-x, -y);
        }

        /// <summary>The offsets (in spreads) of a soft shadow's passes under a glyph: the middle, then two rings of eight.</summary>
        private static readonly PointF[] SoftRings = MakeSoftRings();

        private static PointF[] MakeSoftRings()
        {
            var points = new List<PointF> { new PointF(0f, 0f) };
            foreach (var ring in new[] { 0.5f, 1f })
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Math.PI / 4.0 + (ring < 1f ? Math.PI / 8.0 : 0.0);
                    points.Add(new PointF((float)Math.Cos(a) * ring, (float)Math.Sin(a) * ring));
                }
            return points.ToArray();
        }

        /// <summary>
        /// A glyph's soft shadow (2026-12-15): faint copies spread around (x, y), as strong as <paramref name="shadow"/> where
        /// they all overlap. Drawn once into the glyph's kept picture, so its cost is paid once per sign, size and colour.
        /// </summary>
        private static void SoftFill(Graphics g, Glyph glyph, Color shadow, float x, float y, float blur)
        {
            var passes = SoftRings.Length;
            var alpha = 255f * (1f - (float)Math.Pow(1f - shadow.A / 255f, 1.0 / passes));
            if (alpha < 1f) alpha = 1f;
            using (var b = new SolidBrush(Color.FromArgb((int)Math.Round(alpha), shadow.R, shadow.G, shadow.B)))
                foreach (var p in SoftRings) Fill(g, glyph, b, x + p.X * blur, y + p.Y * blur);
        }

        /// <summary>A glyph or a word drawn once, shadow and all, into a picture of its own: where its pen position falls in it.</summary>
        private sealed class Sprite
        {
            public Bitmap? Picture;
            public int Left, Top;
            /// <summary>When it was last drawn (<see cref="_spriteClock"/>).</summary>
            public long Used;
        }

        private static readonly object SpritesLock = new object();
        private static readonly Dictionary<(Face, string, int, int, int, int, int, int, int), Sprite> Sprites = new Dictionary<(Face, string, int, int, int, int, int, int, int), Sprite>();
        /// <summary>Kept pictures at most (the signs of a few sizes and colours, at four places within a pixel); past it, the quarter drawn longest ago goes.</summary>
        private const int MaxSprites = 500;

        private static long _spriteClock;

        /// <summary>
        /// Lets go of the quarter of the pictures drawn longest ago (2026-12-19: the compass card's letters, kept per shade of
        /// their fade, filled the cache at two sizes, and throwing it all away made every box's glyphs be drawn again at once).
        /// Called under the cache's lock.
        /// </summary>
        private static void DropOldSprites()
        {
            var keys = new (Face, string, int, int, int, int, int, int, int)[Sprites.Count];
            var used = new long[Sprites.Count];
            var n = 0;
            foreach (var pair in Sprites)
            {
                keys[n] = pair.Key;
                used[n++] = pair.Value.Used;
            }
            Array.Sort(used, keys);
            for (var i = 0; i < Math.Max(1, n / 4); i++)
            {
                Sprites[keys[i]].Picture?.Dispose();
                Sprites.Remove(keys[i]);
            }
        }

        /// <summary>
        /// Draws a kept glyph's picture with its pen position at (x, y): y to the whole pixel, x to a quarter
        /// (four pictures per glyph), so figures keep their spacing. Filling letters is slow in GDI+ (about
        /// 20 µs a heavy glyph); copying a small picture is not (about 2 µs).
        /// </summary>
        /// <param name="soft">The shadow blurred (the player's soft shadow, 2026-12-15), made once with the glyph's picture.</param>
        private static void Blit(Graphics g, Face face, string text, float em, float weight, float squeeze, Color colour, Color shadow, float shadowOffset, float x, float y,
                                 bool soft = false)
        {
            var whole = (int)Math.Floor(x);
            var phase = (int)Math.Round((x - whole) * 4f);
            if (phase == 4)
            {
                whole++;
                phase = 0;
            }
            var row = (int)Math.Round(y);
            var key = (face, text, (int)Math.Round(em * 4f), (int)Math.Round(weight * 20f), (int)Math.Round(squeeze * 1000f), colour.ToArgb(),
                       shadow.A > 0 ? shadow.ToArgb() : 0, shadow.A > 0 ? (int)Math.Round(shadowOffset * 4f) + (soft ? 1 << 20 : 0) : 0, phase);
            // Drawn under the lock too: a picture is never thrown away while another thread copies it.
            lock (SpritesLock)
            {
                if (!Sprites.TryGetValue(key, out var sprite))
                {
                    if (Sprites.Count >= MaxSprites) DropOldSprites();
                    sprite = MakeSprite(KeptGlyph(face, text, em, weight, squeeze), phase / 4f, colour, shadow, shadow.A > 0 ? (key.Item8 & 0xFFFFF) / 4f : 0f, soft);
                    Sprites[key] = sprite;
                }
                sprite.Used = ++_spriteClock;
                var picture = sprite.Picture;
                if (picture == null) return;
                var mode = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(picture, new Rectangle(whole + sprite.Left, row + sprite.Top, picture.Width, picture.Height), 0, 0, picture.Width, picture.Height,
                            GraphicsUnit.Pixel);
                g.InterpolationMode = mode;
            }
        }

        private static Sprite MakeSprite(Glyph glyph, float phase, Color colour, Color shadow, float offset, bool soft = false)
        {
            var ink = glyph.Fill.GetBounds();
            if (glyph.Line != null) ink = RectangleF.Union(ink, glyph.Line.GetBounds());
            if (ink.Width <= 0f || ink.Height <= 0f) return new Sprite();
            var blur = soft ? SoftBlur(offset) : 0f;
            if (shadow.A > 0) ink = RectangleF.Union(ink, RectangleF.Inflate(new RectangleF(ink.X + offset, ink.Y + offset, ink.Width, ink.Height), blur, blur));
            var left = (int)Math.Floor(ink.Left + phase) - 2;
            var top = (int)Math.Floor(ink.Top) - 2;
            var width = (int)Math.Ceiling(ink.Right + phase) + 2 - left;
            var height = (int)Math.Ceiling(ink.Bottom) + 2 - top;
            var picture = new Bitmap(Math.Max(1, width), Math.Max(1, height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(picture))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (shadow.A > 0 && soft) SoftFill(g, glyph, shadow, phase - left + offset, -top + offset, blur);
                else if (shadow.A > 0)
                    using (var b = new SolidBrush(shadow)) Fill(g, glyph, b, phase - left + offset, -top + offset);
                using (var b = new SolidBrush(colour)) Fill(g, glyph, b, phase - left, -top);
            }
            return new Sprite { Picture = picture, Left = left, Top = top };
        }

        /// <summary>
        /// Draws a text as outlines with its figures' ink <paramref name="cap"/> tall standing on
        /// <paramref name="bottom"/>, starting at <paramref name="x"/> (or ending there when
        /// <paramref name="right"/>), heavier by a line <paramref name="weight"/> wide, over a dark copy moved by
        /// <paramref name="shadowOffset"/> when <paramref name="shadow"/> has any alpha. With
        /// <paramref name="tabular"/>, every figure takes the widest one's room, centred in it (a running clock
        /// never jitters); otherwise the text keeps its own spacing. Returns its advance.
        /// </summary>
        private static float Figures(Graphics g, Face face, string text, float cap, Color colour, float x, float bottom, bool right = false,
                                     float weight = 0f, bool tabular = true, float squeeze = 1f, Color shadow = default, float shadowOffset = 0f)
        {
            if (text.Length == 0 || cap < 1f) return 0f;
            face = Sized(face, cap);
            var em = EmOf(face, cap, weight);
            var width = OutlineWidth(face, text, cap, weight, tabular, squeeze);
            if (right) x -= width;
            var y = bottom - face.Below * em - weight / 2f;
            // The player's text colour (2026-12-15) on the plain text.
            colour = InkOf(colour);
            var ink = _ink;
            var soft = false;
            if (ink != null && ink.OwnShadow && shadow.A != 1)
            {
                // The player's shadow in place of the app's (and of the game-like look's): none, hard or soft. A shadow given
                // all but clear (alpha 1) is a caller's way of asking for none, kept.
                shadow = ink.Shadow == ShadowLook.None ? Color.Empty
                    : Color.FromArgb(ink.ShadowColour.A * colour.A / 255, ink.ShadowColour.R, ink.ShadowColour.G, ink.ShadowColour.B);
                shadowOffset = ink.Distance;
                soft = ink.Shadow == ShadowLook.Soft;
            }
            // The paddock look's text gets the app's shadow when the box behind is light or missing.
            else if (shadow.A == 0 && _shadow && IsBoxFace(face))
            {
                shadow = Color.FromArgb(190, 0, 0, 0);
                shadowOffset = Math.Max(1f, cap * 0.06f);
            }
            bool plain;
            using (var transform = g.Transform) plain = transform.IsIdentity;
            if (plain)
            {
                // Over the game and in the pictures: each glyph (or the word) from its kept picture.
                if (!tabular) Blit(g, face, text, em, weight, squeeze, colour, shadow, shadowOffset, x, y, soft);
                else
                {
                    var at = x;
                    foreach (var c in text)
                    {
                        var own = face.Advance(c);
                        var room = c >= '0' && c <= '9' ? face.Figure : own;
                        Blit(g, face, Sign(c), em, weight, squeeze, colour, shadow, shadowOffset, at + (room - own) * em * squeeze / 2f, y, soft);
                        at += room * em * squeeze;
                    }
                }
                return width;
            }
            // Drawn turned or scaled: the outlines themselves.
            using (var b = new SolidBrush(colour))
            using (var dark = new SolidBrush(shadow))
            {
                // The shadows first, so no letter's shadow lies over the one before it.
                for (var pass = shadow.A > 0 ? 0 : 1; pass < 2; pass++)
                {
                    var brush = pass == 0 ? dark : b;
                    var o = pass == 0 ? shadowOffset : 0f;
                    if (!tabular)
                    {
                        if (pass == 0 && soft) SoftFill(g, KeptGlyph(face, text, em, weight, squeeze), shadow, x + o, y + o, SoftBlur(o));
                        else Fill(g, KeptGlyph(face, text, em, weight, squeeze), brush, x + o, y + o);
                        continue;
                    }
                    var at = x;
                    foreach (var c in text)
                    {
                        var own = face.Advance(c);
                        var room = c >= '0' && c <= '9' ? face.Figure : own;
                        var glyph = KeptGlyph(face, Sign(c), em, weight, squeeze);
                        if (pass == 0 && soft) SoftFill(g, glyph, shadow, at + (room - own) * em * squeeze / 2f + o, y + o, SoftBlur(o));
                        else Fill(g, glyph, brush, at + (room - own) * em * squeeze / 2f + o, y + o);
                        at += room * em * squeeze;
                    }
                }
            }
            return width;
        }

        // ---- Values as the boxes write them ----

        /// <summary>
        /// A time as the boxes write it: "0:42.531", or "00:42.531" in the game's look (two-figure minutes); with a comma
        /// in Portuguese (2026-12-21). The rule lives in Core (<see cref="DeltaText.Clock"/>), shared with every box.
        /// </summary>
        private static string HudClock(float seconds, int decimals, bool twoFigureMinutes) =>
            DeltaText.Clock(seconds, decimals, T.Culture, twoFigureMinutes);

        /// <summary>A time that does not exist yet: "-:--.---", or the game's "--:--.---" (<see cref="DeltaText.Dashes"/>).</summary>
        private static string HudDashes(int decimals, bool twoFigureMinutes) => DeltaText.Dashes(decimals, T.Culture, twoFigureMinutes);

        /// <summary>A distance in the app's distance unit (Settings › Unidades): "2,4 km" / "850 m", or "1.5 mi" / "900 ft" (the app's language decides the comma).</summary>
        private static string Distance(float metres) => Core.Measure.UnitText.Distance(metres, ShownUnits.distance, T.Culture);

        /// <summary>A place's ending: "º" in Portuguese; "st", "nd", "rd" or "th" in English.</summary>
        private static string Ordinal(int n)
        {
            if (T.Portuguese) return "º";
            var tens = n % 100;
            if (tens >= 11 && tens <= 13) return "th";
            switch (n % 10)
            {
                case 1: return "st";
                case 2: return "nd";
                case 3: return "rd";
                default: return "th";
            }
        }

        // ---- Shapes ----

        /// <summary>
        /// The "!" of a lap with a rewind or a hit (the game flags it; hits are estimated, Auto Drive cannot be seen in
        /// the telemetry): a filled square with a dark "!" drawn as a bar and a dot.
        /// </summary>
        private static void FlagChip(Graphics g, RectangleF chip, Color fill, Color mark, float lean, float corner)
        {
            using (var path = Corners(chip, corner))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);
            var s = chip.Height;
            var cx = chip.Left + chip.Width / 2f;
            var bar = Math.Max(1.2f, s * 0.17f);
            var top = chip.Top + s * 0.17f;
            var end = chip.Top + s * 0.6f;
            var dot = chip.Top + s * 0.7f;
            var dotEnd = chip.Top + s * 0.84f;
            // Leant like the game's italic when asked: x moves right as y goes up.
            float X(float x, float y) => x + (chip.Top + s / 2f - y) * lean;
            using (var b = new SolidBrush(mark))
            {
                g.FillPolygon(b, new[]
                {
                    new PointF(X(cx - bar / 2f, top), top), new PointF(X(cx + bar / 2f, top), top),
                    new PointF(X(cx + bar * 0.38f, end), end), new PointF(X(cx - bar * 0.38f, end), end),
                });
                g.FillPolygon(b, new[]
                {
                    new PointF(X(cx - bar / 2f, dot), dot), new PointF(X(cx + bar / 2f, dot), dot),
                    new PointF(X(cx + bar / 2f, dotEnd), dotEnd), new PointF(X(cx - bar / 2f, dotEnd), dotEnd),
                });
            }
        }

        /// <summary>A rectangle with corners of a given radius (the game-like plates' are rounder than the site's 2 px).</summary>
        private static GraphicsPath Corners(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d < 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>An up (gained places) or down (lost) triangle, its middle at <paramref name="c"/>.</summary>
        private static void Triangle(Graphics g, PointF c, float size, bool up, Color colour)
        {
            var h = size * 0.86f;
            var points = up
                ? new[] { new PointF(c.X, c.Y - h / 2f), new PointF(c.X + size / 2f, c.Y + h / 2f), new PointF(c.X - size / 2f, c.Y + h / 2f) }
                : new[] { new PointF(c.X, c.Y + h / 2f), new PointF(c.X - size / 2f, c.Y - h / 2f), new PointF(c.X + size / 2f, c.Y - h / 2f) };
            if (_shadow)
            {
                var o = Math.Max(1f, size * 0.08f);
                using (var s = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                    g.FillPolygon(s, Array.ConvertAll(points, p => new PointF(p.X + o, p.Y + o)));
            }
            using (var b = new SolidBrush(colour)) g.FillPolygon(b, points);
        }

        // ---- The game-like look (Legacy) ----

        /// <summary>
        /// The game's plates, measured on the owner's print at 3440×1440: a light grey (about 122,124,118)
        /// at about 80%, 42 px tall, 3 px corners, rows 45 px apart; the text's figures 22 px tall (0.53 of the
        /// plate), the label's ink 10 px in, the time's 11 px from the right end, the chip 7 px before it.
        /// </summary>
        private static readonly Color LegacyPlate = Color.FromArgb(122, 124, 118);
        /// <summary>The game's "!" chip: yellow, a black mark.</summary>
        private static readonly Color LegacyYellow = Color.FromArgb(240, 236, 0);
        private const float LegacyGap = 0.08f, LegacyCap = 0.53f, LegacyLeftIn = 0.1f, LegacyRightIn = 0.3f, LegacyCorner = 0.07f;
        /// <summary>
        /// How much narrower the game-like type is than Barlow Medium Italic (its words; its figures a little
        /// less), and how much heavier (a line this share of its height).
        /// </summary>
        private const float LegacySqueeze = 0.9f, LegacyFigureSqueeze = 0.94f, LegacyWeight = 0.075f, LegacyLean = 0.2f;

        /// <summary>
        /// The plates' fill: the box's own background opacity (the game's 80% at the app's default 88%); none
        /// without a box (then the text needs its shadow, as for the other boxes).
        /// </summary>
        private static Color LegacyPlateOf(BoxStyle style) =>
            style.Fill == BoxFill.Box ? Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255f * style.opacity * 0.92f))), LegacyPlate) : Color.Empty;

        /// <summary>The game-like text's shadow: soft on a plate (as in the game), stronger with none.</summary>
        private static Color LegacyShadowOf(Color plate) => Color.FromArgb(plate.A >= 140 ? 110 : 190, 0, 0, 0);

        /// <summary>One plate of the game-like look.</summary>
        private static void Plate(Graphics g, RectangleF r, Color fill)
        {
            if (fill.A == 0) return;
            using (var path = Corners(r, r.Height * LegacyCorner))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, path);
        }

        /// <summary>
        /// One row of plates in the game's look: the label on the left, the value on the right (a time, a
        /// place), with the "!" chip before it when flagged; <paramref name="cap"/> is the figures' height.
        /// </summary>
        private static void LegacyRow(Graphics g, RectangleF plate, float cap, Color fill, string label, string value, bool flag, Color valueColour,
                                      bool tabular = true)
        {
            Plate(g, plate, fill);
            var face = LegacyFace;
            var shadow = LegacyShadowOf(fill);
            var offset = Math.Max(1f, cap * 0.07f);
            var weight = cap * LegacyWeight;
            var bottom = plate.Top + (plate.Height + cap) / 2f;
            Figures(g, LegacyWords, label, cap, Color.White, plate.Left + plate.Height * LegacyLeftIn, bottom, weight: weight, tabular: false, squeeze: LegacySqueeze, shadow: shadow, shadowOffset: offset);
            var right = plate.Right - plate.Height * LegacyRightIn;
            var width = Figures(g, face, value, cap, valueColour, right, bottom, right: true, weight: weight, tabular: tabular, squeeze: LegacyFigureSqueeze, shadow: shadow,
                                shadowOffset: offset);
            if (!flag) return;
            // The chip is as tall as the figures and a quarter wider, a fifth of their height before them.
            var chip = new RectangleF(right - width - cap * 0.2f - cap * 1.25f, bottom - cap, cap * 1.25f, cap);
            FlagChip(g, chip, LegacyYellow, Color.Black, LegacyLean * 0.5f, cap * 0.06f);
        }
    }
}
