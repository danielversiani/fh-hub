using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// What is behind the window's controls (2026-12-19): the cards' gradient, seamless under everything inside a card, and
    /// the soft shadow under each card. Windows' controls each paint their own back, so a control inside a card paints the
    /// slice of the gradient it covers (<see cref="Paint(Graphics, Control)"/> in place of a fill with BackColor). A control
    /// that moves inside its card, or whose card grows, is drawn again (<see cref="Watch"/>): its slice is another one.
    /// </summary>
    internal static class CardGround
    {
        /// <summary>
        /// Fills the control with what is behind it: the card's gradient when it has the cards' BackColor
        /// (<see cref="Theme.Surface"/>) and sits in a card, else its BackColor.
        /// </summary>
        public static void Paint(Graphics g, Control c) => Paint(g, c, c.ClientRectangle);

        /// <summary>The same for a part of the control.</summary>
        public static void Paint(Graphics g, Control c, Rectangle part)
        {
            // To the pixel, whatever the control draws with: half a pixel off, a see-through card lost its first row.
            var offset = g.PixelOffsetMode;
            g.PixelOffsetMode = PixelOffsetMode.None;
            Ground(g, c, part);
            g.PixelOffsetMode = offset;
        }

        private static void Ground(Graphics g, Control c, Rectangle part)
        {
            if (c.BackColor.ToArgb() == Theme.Surface.ToArgb())
            {
                var top = 0;
                for (Control? p = c; p != null; p = p.Parent)
                {
                    if (p is Card card)
                    {
                        // The glass behind a card that is not solid.
                        if (Theme.CardAlpha < 255 && !Glass.Slice(g, c, part)) Flat(g, part, Theme.Bg);
                        Bands(g, part, top, card.Height - Theme.CardShadow);
                        return;
                    }
                    top += p.Top;
                }
            }
            // On the page: the glass behind the control (Glass, 2026-12-22).
            if (Theme.OnPage(c.BackColor) && Glass.Slice(g, c, part)) return;
            Flat(g, part, c.BackColor);
        }

        /// <summary>A flat fill, to the pixel.</summary>
        public static void Flat(Graphics g, Rectangle r, Color colour)
        {
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            g.FillRectangle(BrushOf(colour), r);
            g.SmoothingMode = smoothing;
        }

        /// <summary>
        /// The gradient of a card <paramref name="height"/> tall, in the rectangle <paramref name="r"/> whose y = 0 is
        /// <paramref name="top"/> pixels down the card. In bands of one colour each: there are about thirty between the two ends,
        /// and the same row always gets the same one, whoever paints it.
        /// </summary>
        public static void Bands(Graphics g, Rectangle r, int top, int height)
        {
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            var clip = Rectangle.Intersect(r, Rectangle.Ceiling(g.VisibleClipBounds));
            var y = clip.Top;
            while (y < clip.Bottom)
            {
                var colour = At(y + top, height);
                var end = y + 1;
                while (end < clip.Bottom && At(end + top, height).ToArgb() == colour.ToArgb()) end++;
                g.FillRectangle(BrushOf(colour), r.Left, y, r.Width, end - y);
                y = end;
            }
            g.SmoothingMode = smoothing;
        }

        private static Color At(int y, int height)
        {
            var t = Math.Max(0f, Math.Min(1f, (y + 0.5f) / Math.Max(1, height)));
            Color a = Theme.CardTop, b = Theme.CardFoot;
            return Color.FromArgb(Theme.CardAlpha, (int)(a.R + (b.R - a.R) * t + 0.5f), (int)(a.G + (b.G - a.G) * t + 0.5f), (int)(a.B + (b.B - a.B) * t + 0.5f));
        }

        private static readonly Dictionary<int, SolidBrush> Brushes = new Dictionary<int, SolidBrush>();

        private static SolidBrush BrushOf(Color colour)
        {
            if (Brushes.TryGetValue(colour.ToArgb(), out var brush)) return brush;
            if (Brushes.Count > 200)
            {
                foreach (var old in Brushes.Values) old.Dispose();
                Brushes.Clear();
            }
            return Brushes[colour.ToArgb()] = new SolidBrush(colour);
        }

        /// <summary>Has a control, and all that comes into it, drawn again when it moves inside its card.</summary>
        public static void Watch(Control c)
        {
            c.LocationChanged += Moved;
            c.ControlAdded += Added;
            foreach (Control child in c.Controls) Watch(child);
        }

        private static void Moved(object? sender, EventArgs e) => (sender as Control)?.Invalidate(true);

        private static void Added(object? sender, ControlEventArgs e) => Watch(e.Control);

        /// <summary>The card itself: the shadow's beginning, the gradient, the hairline and the light on its top edge.</summary>
        public static void Card(Graphics g, Rectangle r, Color back, bool lit, Control? on = null)
        {
            var whole = new Rectangle(r.Left, r.Top, r.Width + Theme.CardShadow, r.Height + Theme.CardShadow);
            if (on == null || !Theme.OnPage(back) || !Glass.Slice(g, on, whole)) Flat(g, whole, back);
            if (r.Width < 4 || r.Height < 4) return;
            // Not under the card itself: one that is not solid would show it.
            var outside = g.Save();
            if (Theme.CardAlpha < 255) g.ExcludeClip(new Rectangle(r.Left, r.Top, r.Width, r.Height));
            Shadow(g, r);
            g.Restore(outside);
            var radius = Theme.CardCorner;
            var box = new RectangleF(r.Left, r.Top, r.Width, r.Height);
            using (var path = Theme.Round(box, radius))
            using (var fill = new LinearGradientBrush(new RectangleF(r.Left, r.Top - 1, r.Width, r.Height + 2), Color.FromArgb(Theme.CardAlpha, Theme.CardTop), Color.FromArgb(Theme.CardAlpha, Theme.CardFoot), 90f))
            {
                // The rounded ends, and between them the very bands the card's controls paint; never one over the other.
                var state = g.Save();
                var tall = (int)Math.Ceiling(radius);
                if (r.Height > tall * 2) g.ExcludeClip(new Rectangle(r.Left, r.Top + tall, r.Width, r.Height - tall * 2));
                g.FillPath(fill, path);
                g.Restore(state);
            }
            var corner = (int)Math.Ceiling(radius);
            if (r.Height > corner * 2) Bands(g, new Rectangle(r.Left, r.Top + corner, r.Width, r.Height - corner * 2), -r.Top, r.Height);
            var edge = new RectangleF(box.Left + 0.5f, box.Top + 0.5f, box.Width - 1f, box.Height - 1f);
            if (lit) Theme.Line(g, edge, radius - 0.5f, Theme.AccentLine, 1.4f);
            else
                using (var path = Theme.Round(edge, radius - 0.5f))
                using (var pen = new Pen(Color.FromArgb(Theme.LightCards ? 90 : 20 + (255 - Theme.CardAlpha) / 8, 255, 255, 255), Math.Max(1f, Theme.K)))
                {
                    g.DrawPath(pen, path);
                    // The top edge catches the light (the demo's inset highlight), fading down the corners.
                    var state = g.Save();
                    g.SetClip(new RectangleF(r.Left, r.Top, r.Width, corner));
                    using (var shine = new LinearGradientBrush(new RectangleF(r.Left, r.Top - 1, r.Width, corner + 2), Color.FromArgb(Theme.LightCards ? 120 : 30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    using (var shinePen = new Pen(shine, Math.Max(1f, Theme.K)))
                        g.DrawPath(shinePen, path);
                    g.Restore(state);
                }
        }

        /// <summary>
        /// The shadows that fall from the cards onto the page between them: a container of cards calls this when it paints (a
        /// stack, columns, a grid), for the cards right in it or in a container of its own.
        /// </summary>
        public static void Shadows(Graphics g, Control container)
        {
            if (Theme.Shadows && Theme.OnPage(container.BackColor)) Shadows(g, container, 0, 0);
        }

        private static void Shadows(Graphics g, Control container, int x, int y)
        {
            foreach (Control c in container.Controls)
            {
                if (!c.Visible) continue;
                if (c is Card) Shadow(g, new Rectangle(x + c.Left, y + c.Top, c.Width - Theme.CardShadow, c.Height - Theme.CardShadow));
                else if (c is Stack || c is Columns || c is CardGrid) Shadows(g, c, x + c.Left, y + c.Top);
            }
        }

        private static Bitmap? _shadow;
        private static float _shadowK;
        private static int _shadowAlpha;

        /// <summary>
        /// The demo's shadow (0 24px 40px -24px rgba(0,0,0,.9)): under the card only, narrower than it, gone before the next card.
        /// Kept as a small picture whose middle column is stretched.
        /// </summary>
        private static void Shadow(Graphics g, Rectangle card)
        {
            if (!Theme.Shadows) return;
            var end = Theme.S(56);
            var radius = Theme.S(24);
            var fall = Theme.S(21);
            if (card.Width < end * 2) return;
            var below = new Rectangle(card.Left, card.Bottom - radius, card.Width, radius + fall);
            if (!g.VisibleClipBounds.IntersectsWith(below)) return;
            if (_shadow == null || Math.Abs(_shadowK - Theme.K) > 0.001f || _shadowAlpha != Theme.CardAlpha)
            {
                _shadow?.Dispose();
                _shadowK = Theme.K;
                _shadowAlpha = Theme.CardAlpha;
                // The glass throws less of it, and would show it through itself.
                var strong = _shadowAlpha / 255f;
                strong *= strong * (Theme.LightCards ? 70 : 130);
                _shadow = new Bitmap(end * 2 + 1, radius + fall, PixelFormat.Format32bppPArgb);
                for (var y = 0; y < _shadow.Height; y++)
                {
                    var down = y < radius ? 1f : 1f - (y - radius + 0.5f) / fall;
                    for (var x = 0; x < _shadow.Width; x++)
                    {
                        var inside = Math.Min(1f, (Math.Min(x, _shadow.Width - 1 - x) + 0.5f) / end);
                        inside = inside * inside * (3f - 2f * inside);
                        _shadow.SetPixel(x, y, Color.FromArgb((int)(strong * down * down * inside), 0, 0, 0));
                    }
                }
            }
            var mode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(_shadow, new Rectangle(below.Left, below.Top, end, below.Height), 0, 0, end, below.Height, GraphicsUnit.Pixel);
            g.DrawImage(_shadow, new Rectangle(below.Left + end, below.Top, below.Width - end * 2, below.Height), end, 0, 1, below.Height, GraphicsUnit.Pixel);
            g.DrawImage(_shadow, new Rectangle(below.Right - end, below.Top, end, below.Height), end + 1, 0, end, below.Height, GraphicsUnit.Pixel);
            g.InterpolationMode = mode;
        }
    }
}
