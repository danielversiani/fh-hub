using System;
using System.Drawing;
using ForzaPaddock.Core.Look;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// Draws text as a matrix of dots (<see cref="DotMatrix"/>): the big numbers of the cards (the owner, 2026-12-19) and
    /// the wide dash's gear and speed. A glyph is seven dots tall; the dots' size comes from the room given, so the text
    /// fits it in height and in width. Cheap enough for every picture: a three-digit speed is about a hundred filled discs.
    /// </summary>
    internal static class DotText
    {
        /// <summary>How much of a cell the dot fills (the demo's dots: round, with air between them).</summary>
        public const float DotShare = 0.78f;

        /// <summary>The cell (one dot's step) that makes <paramref name="text"/> fit <paramref name="area"/>, 0 for an empty text.</summary>
        public static float CellFor(string text, SizeF area)
        {
            var columns = DotMatrix.WidthOf(text);
            if (columns <= 0) return 0f;
            return Math.Max(0f, Math.Min(area.Height / DotMatrix.Lines, area.Width / columns));
        }

        /// <summary>The size a text takes at a cell.</summary>
        public static SizeF Measure(string text, float cell) => new SizeF(DotMatrix.WidthOf(text) * cell, DotMatrix.Lines * cell);

        /// <summary>
        /// Draws the text to fit the area (its cell from <see cref="CellFor"/>), aligned in it horizontally as asked and
        /// centred vertically; <paramref name="cell"/> given draws at that cell instead (the caller keeps a size steady
        /// while the digits change).
        /// </summary>
        public static void Draw(Graphics g, string text, RectangleF area, Color colour, StringAlignment align = StringAlignment.Center, float cell = 0f)
        {
            if (string.IsNullOrEmpty(text) || colour.A == 0) return;
            if (cell <= 0f) cell = CellFor(text, area.Size);
            if (cell < 0.75f) return;
            var size = Measure(text, cell);
            var x = align == StringAlignment.Near ? area.Left : align == StringAlignment.Far ? area.Right - size.Width : area.Left + (area.Width - size.Width) / 2f;
            var y = area.Top + (area.Height - size.Height) / 2f;
            DrawAt(g, text, new PointF(x, y), cell, colour);
        }

        /// <summary>Draws the text with its top left corner at <paramref name="at"/>, at a cell.</summary>
        public static void DrawAt(Graphics g, string text, PointF at, float cell, Color colour)
        {
            if (string.IsNullOrEmpty(text) || cell <= 0f || colour.A == 0) return;
            var dot = cell * DotShare;
            var inset = (cell - dot) / 2f;
            using (var brush = new SolidBrush(colour))
            {
                var x = at.X;
                foreach (var c in text)
                {
                    var width = DotMatrix.WidthOf(c);
                    for (var line = 0; line < DotMatrix.Lines; line++)
                        for (var column = 0; column < width; column++)
                            if (DotMatrix.Lit(c, column, line))
                                g.FillEllipse(brush, x + column * cell + inset, at.Y + line * cell + inset, dot, dot);
                    x += (width + DotMatrix.Gap) * cell;
                }
            }
        }
    }
}
