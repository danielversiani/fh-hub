using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// What the boxes share in the cards' language (the owner, 2026-12-19, after the demo in the look of the pixel-art
    /// cards: "dá pra ter esses que vc criou como uma opção a mais"): the flag set per box drawn, the numbered small label
    /// in place of the title, the dotted meters in place of the bars, and the dotted pens. The frame itself is drawn by
    /// <see cref="BoxBackground"/>. The classic look draws exactly as before.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The box being drawn is a card (<see cref="BoxStyle.IsCards"/> of its style); set by <see cref="Begin"/>.</summary>
        [ThreadStatic] private static bool _cards;
        /// <summary>The kind of the box being drawn (for its label's number); set by <see cref="Paint"/>.</summary>
        [ThreadStatic] private static BoxKind _kind;

        /// <summary>The cards' warm grey on their own black (the demo's #a39d95).</summary>
        public static readonly Color CardGrey = Color.FromArgb(0xa3, 0x9d, 0x95);
        /// <summary>The same where the game shows through the card (the lead's review of 2026-12-19: the labels were lost in a bright sky).</summary>
        private static readonly Color CardGreyOverGame = Color.FromArgb(0xd6, 0xd1, 0xc9);
        /// <summary>
        /// The cards' quiet text, for the labels, the small words and the quiet numbers: the warm grey, lighter in a box that
        /// is see-through or has no background. One rule for every card.
        /// </summary>
        private static Color CardMuted => _shadow ? CardGreyOverGame : CardGrey;
        /// <summary>
        /// The cards' one accent, for decoration only (the dot of a pill, the place, a mark); the meanings keep their own
        /// colours. It is the window's accent (Ajustes › Aparência: "vale para a janela, as caixas e o velocímetro", the demo),
        /// written by Theme.Apply; the demo's orange until then.
        /// </summary>
        public static Color CardAccent { get; set; } = Color.FromArgb(0xff, 0x4d, 0x1f);

        /// <summary>The cards' hairlines and the frames of small parts (the demo's rgba(255,255,255,.14)).</summary>
        private static readonly Color CardLine = Color.FromArgb(36, 255, 255, 255);

        /// <summary>
        /// The demo's pill, its right edge at <paramref name="right"/> and centred on <paramref name="middle"/>: a thin rounded
        /// frame, a dot and a few capitals in Space Mono. Returns its left edge, for what sits beside it.
        /// </summary>
        private static float CardPill(Graphics g, float right, float middle, string text, Color dot, float size, Color? frame = null)
        {
            var font = CardLabelFont(size);
            var tracking = size * 0.1f;
            var label = text.ToUpper(T.Culture);
            var width = TrackedWidth(g, label, font, tracking);
            var d = size * 0.7f;
            var height = size * 1.9f;
            var box = new RectangleF(right - width - d - size * 2.5f, middle - height / 2f, width + d + size * 2.5f, height);
            using (var path = Corners(box, height / 2f))
            using (var pen = new Pen(frame ?? Color.FromArgb(56, 255, 255, 255), 1f))
                g.DrawPath(pen, path);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, box.Left + size * 0.9f, middle - d / 2f, d, d);
            TrackedText(g, label, font, CardText, box.Left + size * 1.6f + d, middle - font.GetHeight(g) / 2f, tracking);
            return box.Left;
        }

        /// <summary>
        /// The demo's class badge at (<paramref name="x"/>, <paramref name="y"/>): the class on its colour and, when known, the
        /// PI on black, one rounded chip <paramref name="height"/> tall. The app's own drawing; the game's badge art is never
        /// copied. Returns its right edge.
        /// </summary>
        private static float CardBadge(Graphics g, float x, float y, float height, string cls, int? pi)
        {
            if (!ClassColors.TryGetValue(cls, out var colour)) colour = Color.FromArgb(0x5c, 0x57, 0x50);
            var font = CardFont("Barlow Condensed SemiBold", height * 0.68f, false) ?? FontOf(height * 0.58f, true);
            var pad = height * 0.26f;
            float Width(string s) => TrackedWidth(g, s, font, 0f) + pad * 2f;
            var first = Math.Max(height * 0.9f, Width(cls));
            var number = pi.HasValue ? pi.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            var second = number.Length > 0 ? Width(number) : 0f;
            var box = new RectangleF(x, y, first + second, height);
            using (var path = Corners(box, Math.Min(7f, height * 0.23f)))
            {
                using (var b = new SolidBrush(Color.Black)) g.FillPath(b, path);
                var clip = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var b = new SolidBrush(colour)) g.FillRectangle(b, box.Left - 1f, box.Top - 1f, first + 1f, box.Height + 2f);
                g.Restore(clip);
            }
            DrawCentered(g, cls, font, Color.White, new RectangleF(box.Left, box.Top, first, height), onChip: true);
            if (second > 0f) DrawCentered(g, number, font, Color.White, new RectangleF(box.Left + first, box.Top, second, height), onChip: true);
            return box.Right;
        }
        /// <summary>The cards' light text (the demo's #f2efe9).</summary>
        public static readonly Color CardText = Color.FromArgb(0xf2, 0xef, 0xe9);
        /// <summary>A dotted meter's unlit cells.</summary>
        private static readonly Color CardTrack = Color.FromArgb(46, 255, 255, 255);

        /// <summary>The label's letter spacing, as a share of its size (the demo's .14em).</summary>
        private const float CardTracking = 0.14f;

        /// <summary>
        /// The label's height in a box: what a painter leaves above its content (the title's band of the classic look). It
        /// follows the box (2026-12-21: no 11 px ceiling, <see cref="SoftCap"/>), never under <see cref="MinWords"/>; in a box too
        /// short for that (<see cref="CardLabelShown"/>) the label hides and the band keeps its old 7.5 px, so the content
        /// keeps its room.
        /// </summary>
        private static float CardLabelSize(Rectangle r) => CardLabelShown(r) ? Math.Max(MinWords, SoftCap(r.Height * 0.11f, 11f)) * TitleScale : 7.5f;

        /// <summary>Whether the box is tall enough for its label (about 55 px).</summary>
        private static bool CardLabelShown(Rectangle r) => r.Height * 0.11f >= MinWords * 0.6f;

        /// <summary>
        /// The card's label at the top left: the box's number and its short name in tracked small capitals (the demo's
        /// "01 VOLTAS"), the quiet grey, or the player's text colour. <paramref name="text"/> given replaces the name.
        /// Returns the label's right edge, for what sits beside it.
        /// </summary>
        /// <param name="limit">Where something drawn at the right of the same row starts (0 for nothing): the label ends before it.</param>
        private static float CardLabel(Graphics g, Rectangle r, string? text = null, float limit = 0f)
        {
            var pad = Pad(r);
            if (!CardLabelShown(r)) return r.Left + pad;
            var size = CardLabelSize(r);
            var label = CardLabelText(text);
            var font = CardLabelFont(size);
            // The label grows with the box's text size (2026-12-20), its air too; what lies under it moves down with it
            // (CardTop, CardLabelBase).
            var tracking = size * TextScale * CardTracking;
            var width = TrackedWidth(g, label, font, tracking);
            var room = (limit > 0f ? Math.Min(limit, r.Right - pad) : r.Right - pad) - r.Left - pad;
            if (width > room && room > 0f)
            {
                // Space Mono is wide: in a narrow box the label loses its air first, then shrinks, down to the smallest
                // readable size (2026-12-21, MinWords; it was 6 px), and hides when even that does not fit.
                tracking = 0f;
                width = TrackedWidth(g, label, font, tracking);
                if (width > room)
                {
                    var least = Math.Min(size, MinWords);
                    if (size * room / width < least) return r.Left + pad;
                    font = CardLabelFont(size * room / width);
                    width = TrackedWidth(g, label, font, tracking);
                }
            }
            TrackedText(g, label, font, CardMuted, r.Left + pad, r.Top + pad * 0.6f, tracking);
            return r.Left + pad + width;
        }

        private static string CardLabelText(string? text) => CardLabels.Number(_kind) + "  " + (text ?? T.Get("card." + _kind)).ToUpper(T.Culture);

        /// <summary>
        /// Text drawn sign by sign with air between them (letter spacing), left to right from a point. The signs' widths
        /// come from <see cref="Advances"/>, measured once per text and font (the review of 2026-12-19: a label is drawn
        /// up to 60 times a second, and measuring eight signs each time cost more than the classic title).
        /// </summary>
        private static void TrackedText(Graphics g, string text, Font font, Color colour, float x, float y, float tracking)
        {
            var advances = Advances(g, text, font);
            using (var b = new SolidBrush(InkOf(colour)))
                for (var i = 0; i < text.Length; i++)
                {
                    if (text[i] != ' ')
                    {
                        var s = text[i].ToString();
                        ShadowOf(g, s, font, new RectangleF(x, y, 0f, 0f));
                        g.DrawString(s, font, b, x, y);
                    }
                    x += advances[i] + tracking;
                }
        }

        /// <summary>The width a tracked text takes.</summary>
        private static float TrackedWidth(Graphics g, string text, Font font, float tracking)
        {
            if (text.Length == 0) return 0f;
            var width = 0f;
            foreach (var advance in Advances(g, text, font)) width += advance + tracking;
            return Math.Max(0f, width - tracking);
        }

        /// <summary>
        /// Each sign's width in a text, measured once per text, font and size (every box is drawn in pixel units with the
        /// same text rendering, so a measure serves every paint). Kept under a lock: the screen and OBS paint on other
        /// threads. Cleared past a limit, which a running app never reaches (a few labels per box kind and language).
        /// </summary>
        private static float[] Advances(Graphics g, string text, Font font)
        {
            var key = (text, font.Name, font.Size, (int)font.Style);
            lock (KeptAdvances)
            {
                if (KeptAdvances.TryGetValue(key, out var kept)) return kept;
                if (KeptAdvances.Count >= MaxAdvances) KeptAdvances.Clear();
                var advances = new float[text.Length];
                using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
                {
                    format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                    for (var i = 0; i < text.Length; i++) advances[i] = g.MeasureString(text[i].ToString(), font, PointF.Empty, format).Width;
                }
                KeptAdvances[key] = advances;
                return advances;
            }
        }

        private static readonly Dictionary<(string, string, float, int), float[]> KeptAdvances = new Dictionary<(string, string, float, int), float[]>();

        private const int MaxAdvances = 512;

        /// <summary>
        /// A meter made of round dots (the cards' bars): whole cells along the bar, the lit ones in <paramref name="colour"/>
        /// from the start (the bottom, upright), the rest faint. The cell is the bar's thickness, so the dots are round.
        /// </summary>
        private static void DotMeter(Graphics g, RectangleF r, float value, Color colour, bool horizontal)
        {
            var cell = horizontal ? r.Height : r.Width;
            if (cell < 1.5f) return;
            var length = horizontal ? r.Width : r.Height;
            var count = Math.Max(1, (int)Math.Floor(length / cell));
            var span = count * cell;
            var start = horizontal ? r.Left + (r.Width - span) / 2f : r.Bottom - (r.Height - span) / 2f;
            var lit = (int)Math.Round(Math.Max(0f, Math.Min(1f, value)) * count);
            var dot = cell * DotText.DotShare;
            var inset = (cell - dot) / 2f;
            using (var on = new SolidBrush(colour))
            using (var off = new SolidBrush(CardTrack))
                for (var i = 0; i < count; i++)
                {
                    var brush = i < lit ? on : off;
                    if (horizontal) g.FillEllipse(brush, start + i * cell + inset, r.Top + inset, dot, dot);
                    else g.FillEllipse(brush, r.Left + inset, start - (i + 1) * cell + inset, dot, dot);
                }
        }

        /// <summary>A pen that draws a line as round dots of <paramref name="dot"/> pixels, a little over two dots apart.</summary>
        private static Pen DottedPen(Color colour, float dot)
        {
            var width = Math.Max(1f, dot);
            return new Pen(colour, width) { DashPattern = new[] { 0.01f, 2.4f }, DashCap = DashCap.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        }
    }
}
