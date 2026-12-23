using System;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The window's top, straight on the ground, outside the glass (2026-12-22): what the app receives at the left, as a dot and
    /// a few words, and the dark bar with the presets at the right (<see cref="PresetChips"/>). It took the place of the
    /// header's name and buttons and of the footer.
    /// </summary>
    internal sealed class TopStrip : Surface
    {
        private readonly PresetChips _bar;
        private readonly Action _open;
        private string _text = "", _more = "";
        private Color _dot = Color.Gray;
        private bool _hover;

        /// <param name="open">What a click on the words opens: the Connection.</param>
        public TopStrip(PresetChips bar, Action open)
        {
            _bar = bar;
            _open = open;
            Controls.Add(bar);
            AccessibleRole = AccessibleRole.StatusBar;
        }

        /// <summary>What the app receives now, in the colour of how that is.</summary>
        public void Set(string text, Color dot)
        {
            if (_text == text && _dot == dot) return;
            _text = text;
            _dot = dot;
            AccessibleName = text;
            Invalidate();
        }

        /// <summary>A newer version, or empty.</summary>
        public string More
        {
            set
            {
                if (_more == value) return;
                _more = value;
                Invalidate();
            }
        }

        /// <summary>Written on the ground itself, which may be of any colour.</summary>
        private static Color GroundInk => Theme.Readable(Theme.Readable(Theme.LightTop ? Color.FromArgb(0x12, 0x17, 0x1a) : Color.FromArgb(0xf3, 0xf6, 0xf5), Theme.FromRgb(Theme.Ground.Middle)), Theme.FromRgb(Theme.Ground.Top));

        private Rectangle Words => new Rectangle(Glass.Margin + Theme.S(8), _bar.Top, Math.Max(0, _bar.Left - Glass.Margin - Theme.S(24)), _bar.Height);

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var right = Width - Glass.Margin;
            var width = _bar.WidthFor(right - Glass.Margin - Theme.S(190));
            _bar.SetBounds(right - width, (Height - PresetChips.Tall) / 2 + Theme.S(1), width, PresetChips.Tall);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = Words.Contains(e.Location);
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            if (hover != _hover)
            {
                _hover = hover;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Words.Contains(e.Location)) _open();
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var words = Words;
            var d = Theme.Sf(9);
            var at = new RectangleF(words.Left, words.Top + (words.Height - d) / 2f, d, d);
            Theme.GlowDot(g, new PointF(at.Left + d / 2f, at.Top + d / 2f), d / 2f, _dot);
            using (var b = new SolidBrush(_dot)) g.FillEllipse(b, at);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            var font = Theme.BodySemibold(9.75f);
            var text = new Rectangle(words.Left + Theme.S(19), words.Top, Math.Max(0, words.Width - Theme.S(19)), words.Height);
            // In a narrow window the words after the comma go first ("Recebendo do jogo, 63 por segundo").
            int Wide(string s) => TextRenderer.MeasureText(s, font, Size.Empty, TextFormatFlags.NoPadding).Width;
            var comma = _text.IndexOf(',');
            var shown = comma > 0 && Wide(_text) > text.Width ? _text.Substring(0, comma) : _text;
            TextRenderer.DrawText(g, shown, font, text, GroundInk, flags);
            if (_more.Length == 0) return;
            var wide = Wide(shown) + Theme.S(18);
            if (wide + TextRenderer.MeasureText(_more, font, Size.Empty, TextFormatFlags.NoPadding).Width > text.Width) return;
            TextRenderer.DrawText(g, _more, font, new Rectangle(text.Left + wide, text.Top, text.Width - wide, text.Height), Theme.Readable(Theme.Accent, Theme.FromRgb(Theme.Ground.Top)), flags);
        }
    }
}
