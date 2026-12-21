using System.Collections.Generic;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// Letters and digits as a matrix of dots, seven lines tall (five columns for most, narrower for the punctuation), the
    /// way the big numbers of the cards look (the owner, 2026-12-19: the pixel-art cards). The app draws them itself, dot by
    /// dot, so no font file travels with it; a sign it does not know is drawn as a blank of five columns. Text in the game's
    /// language goes through the usual fonts: this is for numbers and short upper-case labels.
    /// </summary>
    public static class DotMatrix
    {
        /// <summary>Every glyph is this many dots tall.</summary>
        public const int Lines = 7;
        /// <summary>The usual glyph is this many dots wide (a blank for an unknown sign too).</summary>
        public const int Columns = 5;
        /// <summary>Empty columns between two glyphs.</summary>
        public const int Gap = 1;

        /// <summary>Each glyph, line by line from the top: '1' is a dot, '0' is not.</summary>
        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['0'] = new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" },
            ['1'] = new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" },
            ['2'] = new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" },
            ['3'] = new[] { "11111", "00010", "00100", "00010", "00001", "10001", "01110" },
            ['4'] = new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" },
            ['5'] = new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" },
            ['6'] = new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" },
            ['7'] = new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" },
            ['8'] = new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" },
            ['9'] = new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" },
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" },
            ['D'] = new[] { "11100", "10010", "10001", "10001", "10001", "10010", "11100" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
            ['G'] = new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01111" },
            ['H'] = new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['I'] = new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" },
            ['J'] = new[] { "00111", "00010", "00010", "00010", "00010", "10010", "01100" },
            ['K'] = new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" },
            ['L'] = new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" },
            ['M'] = new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" },
            ['N'] = new[] { "10001", "10001", "11001", "10101", "10011", "10001", "10001" },
            ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['P'] = new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" },
            ['Q'] = new[] { "01110", "10001", "10001", "10001", "10101", "10010", "01101" },
            ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
            ['S'] = new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" },
            ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            ['U'] = new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" },
            ['V'] = new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" },
            ['W'] = new[] { "10001", "10001", "10001", "10101", "10101", "10101", "01010" },
            ['X'] = new[] { "10001", "10001", "01010", "00100", "01010", "10001", "10001" },
            ['Y'] = new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" },
            ['Z'] = new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" },
            ['-'] = new[] { "000", "000", "000", "111", "000", "000", "000" },
            ['+'] = new[] { "000", "010", "010", "111", "010", "010", "000" },
            [':'] = new[] { "00", "00", "11", "00", "00", "11", "00" },
            ['.'] = new[] { "00", "00", "00", "00", "00", "11", "11" },
            [','] = new[] { "00", "00", "00", "00", "01", "01", "10" },
            ['/'] = new[] { "00001", "00001", "00010", "00100", "01000", "10000", "10000" },
            ['%'] = new[] { "11001", "11010", "00010", "00100", "01000", "01011", "10011" },
            ['°'] = new[] { "010", "101", "010", "000", "000", "000", "000" },
            ['\''] = new[] { "01", "01", "10", "00", "00", "00", "00" },
            [' '] = new[] { "00", "00", "00", "00", "00", "00", "00" },
        };

        /// <summary>The minus sign as the app writes gaps (U+2212) draws as the hyphen.</summary>
        private static char Normalise(char c)
        {
            if (c == '\u2212' || c == '\u2013') return '-';
            return char.ToUpperInvariant(c);
        }

        /// <summary>The glyph's lines, or null for a sign the matrix does not know.</summary>
        public static IReadOnlyList<string>? Rows(char c) => Glyphs.TryGetValue(Normalise(c), out var rows) ? rows : null;

        /// <summary>Whether a dot is lit at a glyph's column and line (false outside it, and for every unknown sign).</summary>
        public static bool Lit(char c, int column, int line)
        {
            var rows = Rows(c);
            if (rows == null || line < 0 || line >= Lines || column < 0 || column >= rows[line].Length) return false;
            return rows[line][column] == '1';
        }

        /// <summary>How many columns a glyph takes (an unknown sign: a blank of <see cref="Columns"/>).</summary>
        public static int WidthOf(char c) => Rows(c)?[0].Length ?? Columns;

        /// <summary>How many columns a text takes, gaps between the glyphs included (0 for an empty text).</summary>
        public static int WidthOf(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var width = 0;
            foreach (var c in text) width += WidthOf(c) + Gap;
            return width - Gap;
        }

        /// <summary>The signs the matrix knows, for the checks.</summary>
        public static IEnumerable<char> Known => Glyphs.Keys;
    }
}
