using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The dot matrix typeface's outlines as the boxes draw them (2026-12-19). Doto makes "." and each half of ":" a little
    /// cross of five dots, which in a time reads as a plus sign: here each is one plain square, at the cross's place and a
    /// little bigger than a dot of the figures. Nothing else changes, nor do the widths. Only outlines are made here; the
    /// painters keep them (BoxPainter.KeptGlyph, DeltaBarPainter's Shape).
    /// </summary>
    internal static class DotFace
    {
        private static readonly char[] Marks = { '.', ':' };

        /// <summary>The square's side, as a share of the matrix's step (the agent's choice, from a sample sheet).</summary>
        private const float Side = 1.6f;

        /// <summary>Where the marks go, per em, from the top left of the line; measured once on the typeface itself.</summary>
        private sealed class Places
        {
            public float Advance, Middle, Upper, Bottom, Side;
        }

        private static Places? _places;

        public static bool Is(FontFamily family) => family.Name.StartsWith("Doto", StringComparison.OrdinalIgnoreCase);

        /// <summary>Adds a text's outline, as GraphicsPath.AddString does from <paramref name="origin"/>, with the plain marks when the family is the dot matrix.</summary>
        public static void AddString(GraphicsPath path, string text, FontFamily family, FontStyle style, float em, PointF origin)
        {
            var format = StringFormat.GenericTypographic;
            if (text.IndexOfAny(Marks) < 0 || !Is(family))
            {
                path.AddString(text, family, (int)style, em, origin, format);
                return;
            }
            // Every sign of the matrix is as wide as a space, so the others stay where they were.
            var others = text.Replace('.', ' ').Replace(':', ' ');
            if (others.Trim().Length > 0) path.AddString(others, family, (int)style, em, origin, format);
            var p = _places ??= Measure(family, style);
            var side = p.Side * em;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != '.' && text[i] != ':') continue;
                var x = origin.X + (i * p.Advance + p.Middle) * em - side / 2f;
                path.AddRectangle(new RectangleF(x, origin.Y + p.Bottom * em - side, side, side));
                if (text[i] == ':') path.AddRectangle(new RectangleF(x, origin.Y + p.Upper * em - side / 2f, side, side));
            }
        }

        private static Places Measure(FontFamily family, FontStyle style)
        {
            const float em = 1000f;
            RectangleF Ink(string text)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddString(text, family, (int)style, em, PointF.Empty, StringFormat.GenericTypographic);
                    return path.GetBounds();
                }
            }
            var figure = Ink("0");
            var point = Ink(".");
            var advance = Ink("00").Width - figure.Width;
            return new Places
            {
                Advance = advance / em,
                Middle = (point.Left + point.Width / 2f) / em,
                // The upper cross is as tall as the point's: its middle is that far under the colon's top.
                Upper = (Ink(":").Top + point.Height / 2f) / em,
                Bottom = figure.Bottom / em,
                // Six steps of the matrix to a sign.
                Side = advance / 6f * Side / em,
            };
        }
    }
}
