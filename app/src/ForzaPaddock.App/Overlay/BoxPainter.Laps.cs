using System;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The laps box (the owner's request of 2026-12-10, one box per element of the game's HUD): the lap
    /// counter "2/3" on a circuit ("2/–" while the race's laps are not known, "0/3" on the grid before the
    /// line), or the progress "47%" in a sprint and on the first lap of a route whose kind is not known yet;
    /// a thin bar with the progress and the distance left when a stored lap of the route gives it.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The laps box in the app's look: the title, the big count, the bar and the distance left.</summary>
        private static void Laps(Graphics g, Rectangle r, Frame f)
        {
            var hud = f.Hud;
            var h = (float)r.Height;
            var pad = Pad(r);
            // The game counts laps only on circuits; a sprint, or a route not known yet, shows its progress.
            var counting = !hud.InEvent || hud.Circuit == true;
            Title(g, r, T.Get(counting ? "hud.laps.title" : "hud.laps.progress"));

            // The title's line as Title() draws it (2026-12-21: from 10 px, hidden in a box too low; TitleSize, TitleBottom).
            var titleSize = TitleSize(r);
            var titleBottom = TitleBottom(r);
            var bar = Options.lapsBar ? Math.Max(2f, h * 0.045f) : 0f;
            var barGap = bar > 0f ? Math.Max(3f, h * 0.07f) : 0f;
            var bottom = r.Bottom - pad * 0.8f - bar - barGap;
            var cap = Math.Max(6f, bottom - titleBottom - Math.Max(2f, h * 0.04f));
            // The count in a card's dots, its total in the plain numbers (2026-12-19, as in the demo).
            var bigFace = BigFace(cap);
            var face = DisplayFace;

            string big, small;
            if (!hud.InEvent)
            {
                big = "–";
                small = "";
            }
            else if (counting)
            {
                big = hud.Lap.ToString(CultureInfo.InvariantCulture);
                small = "/" + (hud.TotalLaps.HasValue ? hud.TotalLaps.Value.ToString(CultureInfo.InvariantCulture) : "–");
            }
            else
            {
                big = Percent(hud.Progress).ToString(CultureInfo.InvariantCulture);
                small = "%";
            }

            // The count and its total (smaller, quieter), as big as the box allows.
            const float smallShare = 0.56f;
            var left = r.Left + pad;
            var room = r.Width - pad * 2f;
            // The count changes seldom: its figures keep their own widths (a "1" would leave a gap at one width).
            var width = OutlineWidth(bigFace, big, cap, 0f, false, 1f) + cap * 0.04f + OutlineWidth(face, small, cap * smallShare, 0f, false, 1f);
            if (width > room && width > 0f)
            {
                // Narrowed under the dots' smallest size: the plain numbers (2026-12-19).
                if (cap * room / width < DotsFrom) bigFace = face;
                width = OutlineWidth(bigFace, big, cap, 0f, false, 1f) + cap * 0.04f + OutlineWidth(face, small, cap * smallShare, 0f, false, 1f);
                cap *= Math.Min(1f, room / width);
            }
            var x = left + Figures(g, bigFace, big, cap, hud.InEvent ? Text : Muted, left, bottom, tabular: false) + cap * 0.04f;
            x += Figures(g, face, small, cap * smallShare, Muted, x, bottom, tabular: false);

            // The distance left: beside the count, on its baseline; in the title's row when it does not fit there.
            if (Options.lapsRemaining && hud.InEvent && hud.RemainingMetres.HasValue)
            {
                var text = T.Format("hud.laps.remaining", Distance(hud.RemainingMetres.Value));
                var font = FontOf(Math.Max(7.5f, Math.Min(cap * 0.42f, h * 0.17f)), false);
                var size = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
                var gap = Math.Max(6f, cap * 0.3f);
                if (x + gap + size.Width <= r.Right - pad)
                    OnBaseline(g, text, font, Color.FromArgb(220, Text), r.Right - pad - size.Width, bottom);
                else
                {
                    var titleFont = FontOf(titleSize, false);
                    var titleWidth = _cards
                        ? TrackedWidth(g, CardLabelText(null), CardLabelFont(CardLabelSize(r)), CardLabelSize(r) * TextScale * CardTracking)
                        : g.MeasureString(T.Get(counting ? "hud.laps.title" : "hud.laps.progress"), FontOf(titleSize, true)).Width;
                    var tiny = g.MeasureString(text, titleFont).Width;
                    if (r.Left + pad + titleWidth + gap + tiny <= r.Right - pad)
                        DrawTextRight(g, text, titleFont, Muted, r.Right - pad, r.Top + pad * 0.6f);
                }
            }

            if (bar > 0f) LapsBar(g, new RectangleF(left, r.Bottom - pad * 0.8f - bar, room, bar), hud, counting);
        }

        /// <summary>The bar's colour as last read from its option, so the text is read again only when it changes (one object: never half of each).</summary>
        private sealed class ReadColour
        {
            public ReadColour(string hex, Color colour)
            {
                Hex = hex;
                Colour = colour;
            }

            public string Hex { get; }
            public Color Colour { get; }
        }

        private static ReadColour _lapsBar = new ReadColour("", Accent);

        /// <summary>The bar's colour (its option since 2026-12-15, any "#RRGGBB"): the overlays' lime when it is not one.</summary>
        private static Color LapsBarColour(string? hex)
        {
            hex ??= "";
            var read = _lapsBar;
            if (hex == read.Hex) return read.Colour;
            var colour = Core.Look.AppLook.TryParse(hex, out var rgb) ? Color.FromArgb(255, Color.FromArgb(rgb)) : Accent;
            _lapsBar = new ReadColour(hex, colour);
            return colour;
        }

        /// <summary>
        /// The progress bar: one piece per lap when the race's laps are known (the laps done full, this one
        /// filling), else the lap's (or the sprint's) progress, in the bar's colour (the owner, 2026-12-15).
        /// </summary>
        private static void LapsBar(Graphics g, RectangleF bar, HudReading hud, bool counting)
        {
            var track = Color.FromArgb(_shadow ? 120 : 50, _shadow ? 0 : 255, _shadow ? 0 : 255, _shadow ? 0 : 255);
            var progress = hud.InEvent ? Math.Max(0f, Math.Min(1f, hud.Progress ?? 0f)) : 0f;
            var total = counting && hud.InEvent ? hud.TotalLaps ?? 0 : 0;
            var gap = Math.Max(2f, bar.Height * 0.8f);
            using (var back = new SolidBrush(track))
            using (var fill = new SolidBrush(LapsBarColour(Options.lapsBarColour)))
            {
                if (total >= 2 && (bar.Width - gap * (total - 1)) / total >= 4f)
                {
                    var piece = (bar.Width - gap * (total - 1)) / total;
                    for (var i = 0; i < total; i++)
                    {
                        var x = bar.Left + i * (piece + gap);
                        g.FillRectangle(back, x, bar.Top, piece, bar.Height);
                        // Lap 0 (the grid) fills nothing; lap n has the n − 1 before it done.
                        var share = i < hud.Lap - 1 ? 1f : i == hud.Lap - 1 ? progress : 0f;
                        if (share > 0f) g.FillRectangle(fill, x, bar.Top, piece * share, bar.Height);
                    }
                    return;
                }
                g.FillRectangle(back, bar);
                var whole = total > 0 && hud.RaceProgress.HasValue ? hud.RaceProgress.Value : progress;
                if (counting && hud.Lap == 0) whole = 0f;
                if (whole > 0f) g.FillRectangle(fill, bar.Left, bar.Top, bar.Width * Math.Min(1f, whole), bar.Height);
            }
        }

        /// <summary>A share as the whole percent reached (cut: 100% only at the finish).</summary>
        private static int Percent(float? share) => (int)Math.Floor(Math.Max(0f, Math.Min(1f, share ?? 0f)) * 100f + 1e-4f);

        /// <summary>A text whose baseline sits on <paramref name="baseline"/> (labels beside big figures).</summary>
        private static void OnBaseline(Graphics g, string text, Font font, Color colour, float x, float baseline)
        {
            var family = font.FontFamily;
            var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                var at = new PointF(x, baseline - ascent);
                // The player's own shadow and text colour (2026-12-15), or the app's.
                if (!OwnShadow(g, text, font, new RectangleF(at, SizeF.Empty), format) && _shadow)
                    using (var s = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.DrawString(text, font, s, new PointF(at.X + 1f, at.Y + 1f), format);
                using (var b = new SolidBrush(InkOf(colour))) g.DrawString(text, font, b, at, format);
            }
        }

        /// <summary>
        /// The laps box like the game's own (measured on the owner's print at 3440×1440): heavy italic
        /// figures 74 px tall (0.8 of the box), a small italic "Voltas" 0.44 of their height, its top level
        /// with theirs and its ink 0.38 of it to their right. The count's ink starts at the box's left edge,
        /// as the game's lines up with its rows' plates. No plate, as in the game, so the text always gets
        /// the strong shadow that keeps it legible over a bright sky. The distance left, when known and asked
        /// for, under the label (the game has none).
        /// </summary>
        private static void LapsLegacy(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            var hud = f.Hud;
            var h = (float)r.Height;
            var counting = !hud.InEvent || hud.Circuit == true;
            string text;
            if (!hud.InEvent) text = "–/–";
            else if (counting) text = hud.Lap.ToString(CultureInfo.InvariantCulture) + "/" + (hud.TotalLaps.HasValue ? hud.TotalLaps.Value.ToString(CultureInfo.InvariantCulture) : "–");
            else text = Percent(hud.Progress).ToString(CultureInfo.InvariantCulture) + "%";
            var label = T.Get(counting ? "hud.laps.legacy" : "hud.laps.legacyProgress");
            var face = LegacyFace;
            var words = LegacyWords;
            // No plate even with the box's background, as in the game; the box's background picture (2026-12-14) if it has
            // one, and the soft shadow over it when that is the fill asked.
            BoxBackground.PaintPicture(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            if (style.Fill == BoxFill.Shadow) BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style, picture: false);

            // No room on the left (the count's ink starts at the edge); some on the right and below.
            var inset = Math.Max(2f, h * 0.06f);
            var cap = h * 0.8f;
            // The game's count is wider and heavier than its rows' text.
            const float labelShare = 0.44f, gapShare = 0.45f, numberWeight = 0.075f, numberSqueeze = 0.93f, labelWeight = 0.08f;
            var width = OutlineWidth(face, text, cap, cap * numberWeight, false, numberSqueeze) + cap * gapShare +
                        OutlineWidth(words, label, cap * labelShare, cap * labelShare * labelWeight, false, LegacySqueeze);
            var room = r.Width - inset;
            if (width > room && width > 0f) cap *= room / width;
            var bottom = r.Top + (h + cap) / 2f;
            // Nothing is ever drawn behind it: the strong shadow, whatever the box's fill.
            var shadow = LegacyShadowOf(Color.Empty);
            var offset = Math.Max(1f, cap * 0.035f);
            // Where the count's ink starts from its pen position (its side bearing, and the lean of its foot).
            var weight = cap * numberWeight;
            var x = r.Left - InkLeft(face, text, EmOf(face, cap, weight), weight, numberSqueeze);
            x += Figures(g, face, text, cap, hud.InEvent ? Color.White : Color.FromArgb(160, 164, 168), x, bottom, weight: weight, tabular: false,
                         squeeze: numberSqueeze, shadow: shadow, shadowOffset: offset);
            x += cap * gapShare;
            var labelCap = cap * labelShare;
            // The label's capitals stand level with the count's top.
            var labelBottom = bottom - cap + labelCap;
            Figures(g, words, label, labelCap, Color.White, x, labelBottom, weight: labelCap * labelWeight, tabular: false, squeeze: LegacySqueeze,
                    shadow: shadow, shadowOffset: Math.Max(1f, offset * 0.6f));
            if (Options.lapsRemaining && hud.InEvent && hud.RemainingMetres.HasValue)
            {
                // Under the label, as tall as the box allows; smaller if it would pass the box's end, left out if then unreadable.
                var remaining = T.Format("hud.laps.remaining", Distance(hud.RemainingMetres.Value));
                var small = Math.Min(h * 0.15f, cap * 0.24f);
                var top = labelBottom + labelCap * 0.55f;
                small = Math.Min(small, r.Bottom - inset - top);
                var fits = OutlineWidth(words, remaining, small, small * labelWeight, true, LegacySqueeze);
                var beside = r.Right - inset - x;
                if (fits > beside && fits > 0f) small *= beside / fits;
                if (small >= 7f)
                    Figures(g, words, remaining, small, Color.FromArgb(226, 230, 234), x, top + small, weight: small * labelWeight, squeeze: LegacySqueeze,
                            shadow: shadow, shadowOffset: Math.Max(1f, offset * 0.5f));
            }
        }
    }
}
