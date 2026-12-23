using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Text with air between its letters (the demo's labels and buttons, 2026-12-19), drawn by Windows itself as the app's
    /// other texts are: TextRenderer has no letter spacing, and GDI+ text is softer at 11 px. It takes the same flags as
    /// TextRenderer, without its side margins.
    /// </summary>
    internal static class Track
    {
        /// <summary>The labels' and buttons' spacing: the demo's .1em to .14em of 11 px.</summary>
        public static int Normal => Math.Max(1, (int)Math.Round(Theme.K * Theme.TextScale));

        /// <summary>The window's name in the header, wider.</summary>
        public static int Wide => Math.Max(2, (int)Math.Round(2.6f * Theme.K * Theme.TextScale));

        /// <summary>
        /// Writes the text in the rectangle: one line (cut with "…" when asked), or several with WordBreak; at the left, the
        /// middle or the right, at the top unless centred or at the bottom. Placed here, line by line: DrawText leaves the air
        /// between the letters out of its sums.
        /// </summary>
        public static void Draw(Graphics g, string text, Font font, Rectangle r, Color colour, int spacing, TextFormatFlags flags = TextFormatFlags.Default)
        {
            if (string.IsNullOrEmpty(text) || r.Width <= 0 || r.Height <= 0) return;
            IReadOnlyList<string> lines;
            if ((flags & TextFormatFlags.WordBreak) != 0) lines = Lines(text, font, spacing, r.Width);
            else lines = new[] { (flags & TextFormatFlags.EndEllipsis) != 0 ? Cut(text, font, spacing, r.Width) : text };
            var height = Measure(text, font, 0).Height;
            var y = (flags & TextFormatFlags.VerticalCenter) != 0 ? r.Top + (r.Height - height * lines.Count) / 2
                : (flags & TextFormatFlags.Bottom) != 0 ? r.Bottom - height * lines.Count : r.Top;
            var hdc = g.GetHdc();
            try
            {
                var old = SelectObject(hdc, HandleOf(font));
                SetBkMode(hdc, 1);
                SetTextColor(hdc, colour.R | (colour.G << 8) | (colour.B << 16));
                SetTextCharacterExtra(hdc, spacing);
                var clip = new Rect { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
                foreach (var line in lines)
                {
                    var x = r.Left;
                    if ((flags & TextFormatFlags.HorizontalCenter) != 0) x += (r.Width - WidthOf(line, font, spacing)) / 2;
                    else if ((flags & TextFormatFlags.Right) != 0) x = r.Right - WidthOf(line, font, spacing);
                    ExtTextOutW(hdc, x, y, 4, ref clip, line, line.Length, IntPtr.Zero);
                    y += height;
                }
                SetTextCharacterExtra(hdc, 0);
                SelectObject(hdc, old);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }
        }

        /// <summary>The size the text takes; with a width, broken into lines that fit it.</summary>
        public static Size Measure(string text, Font font, int spacing, int width = 0)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            if (width > 0)
            {
                var lines = Lines(text, font, spacing, width);
                var widest = 0;
                foreach (var line in lines) widest = Math.Max(widest, WidthOf(line, font, spacing));
                return new Size(widest, lines.Count * Measure(text, font, 0).Height);
            }
            if (!Kept.TryGetValue((text, font), out var size))
            {
                var hdc = MeasureDc;
                var old = SelectObject(hdc, HandleOf(font));
                GetTextExtentPoint32W(hdc, text, text.Length, out size);
                SelectObject(hdc, old);
                // The texts of the window are few and come back at every layout.
                if (Kept.Count > 1000) Kept.Clear();
                Kept[(text, font)] = size;
            }
            return new Size(size.Width + spacing * (text.Length - 1), size.Height);
        }

        private static string Cut(string text, Font font, int spacing, int width)
        {
            if (WidthOf(text, font, spacing) <= width) return text;
            for (var n = text.Length - 1; n > 0; n--)
            {
                var cut = text.Substring(0, n).TrimEnd() + "…";
                if (WidthOf(cut, font, spacing) <= width) return cut;
            }
            return "…";
        }

        private static List<string> Lines(string text, Font font, int spacing, int width)
        {
            var lines = new List<string>();
            var line = "";
            foreach (var word in text.Split(' '))
            {
                var longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && WidthOf(longer, font, spacing) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = longer;
            }
            lines.Add(line);
            return lines;
        }

        public static int WidthOf(string text, Font font, int spacing) => Measure(text, font, spacing).Width;

        /// <summary>
        /// Writes one line of capitals that must fit: with its air when there is room, then without it, then smaller, and at last
        /// cut with "…". For the buttons and the menu, whose widths do not follow the text size.
        /// </summary>
        public static void Fit(Graphics g, string text, Rectangle r, Color colour, TextFormatFlags flags, float points = Theme.LabelPoints)
        {
            flags |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            var spacing = Normal;
            var font = Theme.Mono(points);
            while (spacing > 0 && WidthOf(text, font, spacing) > r.Width) spacing--;
            var smallest = points * 0.8f;
            while (spacing == 0 && points > smallest && WidthOf(text, font, 0) > r.Width)
            {
                points -= 0.375f;
                font = Theme.Mono(points);
            }
            Draw(g, text, font, r, colour, spacing, flags | TextFormatFlags.EndEllipsis);
        }

        /// <summary>What buttons, choices, states and tabs are written in since 2026-12-22 (the approved concept): the text's own letters, no capitals.</summary>
        private static Font NameFont(float points = 9.25f) => Theme.BodySemibold(points);

        /// <summary>How wide a button's name is.</summary>
        public static int NameWidth(string text) => WidthOf(text, NameFont(), 0) + 1;

        /// <summary>The least width <see cref="Name"/> keeps it whole in.</summary>
        public static int NameTightest(string text) => WidthOf(text, NameFont(9.25f * 0.88f), 0) + 1;

        /// <summary>Writes a button's name on one line: smaller when it has to, and at last cut with "…".</summary>
        public static void Name(Graphics g, string text, Rectangle r, Color colour, TextFormatFlags flags)
        {
            var points = 9.25f;
            while (points > 9.25f * 0.89f && WidthOf(text, NameFont(points), 0) > r.Width) points -= 0.3f;
            Draw(g, text, NameFont(points), r, colour, 0, flags | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        /// <summary>The width a line of capitals can be squeezed to by <see cref="Fit"/> and still be whole.</summary>
        public static int Tightest(string text, float points = Theme.LabelPoints) => WidthOf(text, Theme.Mono(points * 0.85f), 0) + 1;

        private static readonly Dictionary<(string, Font), Size> Kept = new Dictionary<(string, Font), Size>();

        private static IntPtr _measureDc;

        private static IntPtr MeasureDc => _measureDc != IntPtr.Zero ? _measureDc : _measureDc = CreateCompatibleDC(IntPtr.Zero);

        private static IntPtr HandleOf(Font font) => Handles.GetValue(font, f => new FontHandle(f)).Value;

        private static readonly ConditionalWeakTable<Font, FontHandle> Handles = new ConditionalWeakTable<Font, FontHandle>();

        /// <summary>A font's GDI handle, for as long as the font lives.</summary>
        private sealed class FontHandle
        {
            public FontHandle(Font font)
            {
                Value = font.ToHfont();
            }

            public IntPtr Value { get; }

            ~FontHandle()
            {
                DeleteObject(Value);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool ExtTextOutW(IntPtr hdc, int x, int y, int options, ref Rect clip, string text, int length, IntPtr advances);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetTextExtentPoint32W(IntPtr hdc, string text, int length, out Size size);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr item);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr item);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern int SetTextColor(IntPtr hdc, int colour);

        [DllImport("gdi32.dll")]
        private static extern int SetTextCharacterExtra(IntPtr hdc, int extra);
    }
}
