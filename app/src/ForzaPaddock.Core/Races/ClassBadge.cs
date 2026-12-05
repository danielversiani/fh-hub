using System;
using ForzaPaddock.Core.Screens;

namespace ForzaPaddock.Core.Races
{
    /// <summary>
    /// The class of a championship at the sign-up (ADR-0030, item 6): the game shows it only as a
    /// letter on a coloured square at the top right of the event's card, and the OCR does not read
    /// that letter. The square's colour says the class, in any language. Found in the owner's print
    /// of 2026-12-04 (2000×1124): the red "A" square, 47 px, about 1.03 to 1.08 of the height to the
    /// right of the "Joining … 2/3" line and level with it. Only red (A) was seen in a print: the other
    /// colours are the game's usual ones and wait for a print.
    /// </summary>
    public static class ClassBadge
    {
        private const int White = 1;

        /// <summary>The classes by colour bucket (index = bucket − 2).</summary>
        private static readonly string[] Classes = { "D", "C", "B", "A", "S1", "S2", "R", "X" };

        /// <summary>The class letter of the square near the header, or null when no square is clear.</summary>
        public static string? Find(byte[] bgra, int width, int height, int stride, Box header)
        {
            var h = (float)height;
            var x0 = Clamp((int)(header.X + 0.95f * h), 0, width);
            var x1 = Clamp((int)(header.X + 1.13f * h), 0, width);
            var y0 = Clamp((int)(header.Y - 0.02f * h), 0, height);
            var y1 = Clamp((int)(header.Y + 0.08f * h), 0, height);
            var side = Math.Max(6, (int)(0.034f * h));
            int w = x1 - x0, hh = y1 - y0;
            if (w < side || hh < side) return null;

            // One sum table per colour bucket: how many pixels of it in any square, at once.
            const int buckets = 10;
            var sums = new int[buckets, hh + 1, w + 1];
            for (var y = 0; y < hh; y++)
            {
                var row = (y0 + y) * stride;
                for (var x = 0; x < w; x++)
                {
                    var i = row + (x0 + x) * 4;
                    if (i + 2 >= bgra.Length) break;
                    var bucket = Bucket(bgra[i + 2], bgra[i + 1], bgra[i]);
                    for (var b = 0; b < buckets; b++)
                        sums[b, y + 1, x + 1] = sums[b, y, x + 1] + sums[b, y + 1, x] - sums[b, y, x] + (b == bucket ? 1 : 0);
                }
            }

            string? best = null;
            var bestScore = 0.0;
            var area = (double)side * side;
            for (var y = 0; y + side <= hh; y += 2)
            {
                for (var x = 0; x + side <= w; x += 2)
                {
                    var white = Count(sums, White, x, y, side) / area;
                    if (white < 0.06 || white > 0.45) continue;
                    for (var b = 2; b < buckets; b++)
                    {
                        var colour = Count(sums, b, x, y, side) / area;
                        if (colour < 0.5 || colour + white < 0.85) continue;
                        var score = colour + white;
                        if (score <= bestScore) continue;
                        bestScore = score;
                        best = Classes[b - 2];
                    }
                }
            }
            return best;
        }

        private static int Count(int[,,] sums, int b, int x, int y, int side) =>
            sums[b, y + side, x + side] - sums[b, y, x + side] - sums[b, y + side, x] + sums[b, y, x];

        /// <summary>0 = nothing, 1 = white, 2–9 = a class colour (D, C, B, A, S1, S2, R, X).</summary>
        internal static int Bucket(byte r, byte g, byte b)
        {
            int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            if (min >= 200 && max - min <= 40) return White;
            if (max < 110 || max - min < max * 0.45) return 0;
            double hue;
            var d = (double)(max - min);
            if (max == r) hue = 60 * (((g - b) / d) % 6);
            else if (max == g) hue = 60 * ((b - r) / d + 2);
            else hue = 60 * ((r - g) / d + 4);
            if (hue < 0) hue += 360;
            if (hue < 12 || hue >= 345) return 5;   // A: red
            if (hue >= 15 && hue < 38) return 4;    // B: orange
            if (hue >= 40 && hue < 62) return 3;    // C: yellow
            if (hue >= 85 && hue < 160) return 9;   // X: green
            if (hue >= 180 && hue < 205) return 2;  // D: light blue
            if (hue >= 205 && hue < 240) return 7;  // S2: blue
            if (hue >= 255 && hue < 295) return 6;  // S1: purple
            if (hue >= 300 && hue < 340) return 8;  // R: pink
            return 0;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
