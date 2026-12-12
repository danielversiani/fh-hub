using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The main menu on the left (the owner, 2026-12-03): the site's logo, then one icon per part of the
    /// app, with Settings at the bottom. The name shows on hover, or next to the icon when the player
    /// asks for it (Settings › Appearance).
    /// </summary>
    internal sealed class SideNav : Control
    {
        private readonly List<(string key, string glyph, string label, bool bottom)> _items = new List<(string, string, string, bool)>();
        private int _hover = -1;

        public SideNav()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Left;
            Width = PreferredWidth;
            Cursor = Cursors.Hand;
        }

        public string Selected { get; private set; } = "";

        public event Action<string>? Chosen;

        /// <summary>The names next to the icons (else only on hover).</summary>
        public bool Names
        {
            get => _names;
            set
            {
                if (_names == value) return;
                _names = value;
                Width = PreferredWidth;
                Invalidate();
            }
        }

        private bool _names;

        public int PreferredWidth => Theme.S(_names ? 184 : 72);

        public void Add(string key, string glyph, string label, bool bottom = false)
        {
            _items.Add((key, glyph, label, bottom));
            Invalidate();
        }

        public void Select(string key)
        {
            Selected = key;
            Invalidate();
        }

        private int ItemSize => Theme.S(48);

        private Rectangle ItemRect(int i)
        {
            var w = _names ? Width - Theme.S(24) : ItemSize;
            var x = (Width - w) / 2;
            if (_items[i].bottom)
            {
                var fromEnd = 0;
                for (var j = _items.Count - 1; j > i; j--) if (_items[j].bottom) fromEnd++;
                return new Rectangle(x, Height - Theme.S(16) - (fromEnd + 1) * (ItemSize + Theme.S(6)) + Theme.S(6), w, ItemSize);
            }
            var top = Theme.S(16) + Theme.S(36) + Theme.S(22);
            var n = 0;
            for (var j = 0; j < i; j++) if (!_items[j].bottom) n++;
            return new Rectangle(x, top + n * (ItemSize + Theme.S(6)), w, ItemSize);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = -1;
            for (var i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(e.Location)) hover = i;
            if (hover != _hover)
            {
                _hover = hover;
                Invalidate();
                if (hover >= 0 && !_names) HelpTip.Show(this, ItemRect(hover), _items[hover].label, beside: true);
                else HelpTip.Hide(this);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            HelpTip.Hide(this);
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (!ItemRect(i).Contains(e.Location)) continue;
                Select(_items[i].key);
                Chosen?.Invoke(_items[i].key);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Theme.Mix(Theme.Bg, Color.Black, 0.25f))) g.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(Theme.Border)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);

            // The site's logo, with the name when the menu is wide.
            var logo = new RectangleF(_names ? Theme.S(24) : (Width - Theme.S(36)) / 2f, Theme.S(16), Theme.S(36), Theme.S(36));
            Theme.Logo(g, logo);
            if (_names)
                TextRenderer.DrawText(g, "PADDOCK", Theme.Display(14f), new Rectangle((int)logo.Right + Theme.S(10), (int)logo.Top, Width, (int)logo.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            for (var i = 0; i < _items.Count; i++)
            {
                var (key, glyph, label, _) = _items[i];
                var r = ItemRect(i);
                var on = key == Selected;
                if (on)
                {
                    Theme.Fill(g, r, Theme.Corner, Theme.AccentSoft);
                    // The bar on the menu's edge, in the two tones of a two-tone theme.
                    Theme.FillAccent(g, new RectangleF(0, r.Top + Theme.S(12), Theme.S(3), r.Height - Theme.S(24)), 0f, vertical: true);
                }
                else if (i == _hover) Theme.Fill(g, r, Theme.Corner, Theme.Surface2);
                var colour = on ? Theme.Accent : (i == _hover ? Theme.Text : Theme.Mix(Theme.Muted, Theme.Faint, 0.3f));
                var iconBox = _names ? new Rectangle(r.Left + Theme.S(12), r.Top, Theme.S(24), r.Height) : r;
                TextRenderer.DrawText(g, glyph, Theme.Icon(15f), iconBox, colour, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (_names)
                    TextRenderer.DrawText(g, label, on ? Theme.BodySemibold(9.5f) : Theme.Body(9.5f), new Rectangle(r.Left + Theme.S(48), r.Top, r.Width - Theme.S(52), r.Height),
                                          on ? Theme.Text : (i == _hover ? Theme.Text : Theme.Muted), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>
    /// The tabs of a part of the app, floating at the bottom (the owner, 2026-12-03: "mantendo a cara de
    /// menu de app de celular, com bordas um pouco arredondadas, mas não muito"). The chosen tab is
    /// filled with the accent.
    /// </summary>
    internal sealed class TabBar : Control
    {
        private readonly List<(string key, string glyph, string label)> _items = new List<(string, string, string)>();
        private int _hover = -1;
        private int _room = int.MaxValue;

        public TabBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
        }

        public string Selected { get; private set; } = "";

        public int Count => _items.Count;

        public event Action<string>? Chosen;

        public void SetItems(IEnumerable<(string key, string glyph, string label)> items, string selected)
        {
            _items.Clear();
            _items.AddRange(items);
            Selected = selected;
            _hover = -1;
            Invalidate();
        }

        public void Select(string key)
        {
            Selected = key;
            Invalidate();
        }

        /// <summary>
        /// Each tab: 92 px, narrower when the window cannot hold them all. The overlays have thirteen since the
        /// Dynamics tab (2026-12-11): at the narrowest window each gets about 48 px (54 px with the twelve of
        /// 2026-12-10), so the bar keeps its margins; the longer names end in "…" there.
        /// </summary>
        private int ItemWidth => Math.Max(Theme.S(46), Math.Min(Theme.S(92), (_room - Theme.S(12) - ShadowOffset) / Math.Max(1, _items.Count)));

        private int ShadowOffset => Theme.Shadows ? Theme.S(4) : 0;

        public int PreferredWidth => _items.Count * ItemWidth + Theme.S(12) + ShadowOffset;

        public int PreferredHeight => Theme.S(64) + ShadowOffset;

        /// <summary>The widest the bar may be.</summary>
        public void FitTo(int room)
        {
            if (room == _room) return;
            _room = room;
            Invalidate();
        }

        private Rectangle ItemRect(int i) => new Rectangle(Theme.S(6) + i * ItemWidth, Theme.S(6), ItemWidth - Theme.S(2), Height - ShadowOffset - Theme.S(12));

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Reshape();
        }

        /// <summary>The bar and its shadow only, so the page shows around the rounded corners.</summary>
        public void Reshape()
        {
            var s = ShadowOffset;
            using (var path = Theme.Round(new RectangleF(0, 0, Width - s, Height - s), Theme.BarCorner))
            {
                var region = new Region(path);
                if (s > 0)
                    using (var shadow = Theme.Round(new RectangleF(s, s, Width - s, Height - s), Theme.BarCorner))
                        region.Union(shadow);
                Region?.Dispose();
                Region = region;
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = -1;
            for (var i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(e.Location)) hover = i;
            if (hover != _hover)
            {
                _hover = hover;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (!ItemRect(i).Contains(e.Location)) continue;
                Select(_items[i].key);
                Chosen?.Invoke(_items[i].key);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            var s = ShadowOffset;
            var bar = new RectangleF(0.5f, 0.5f, Width - 1.5f - s, Height - 1.5f - s);
            if (s > 0)
                using (var shadow = Theme.Round(new RectangleF(bar.Left + s, bar.Top + s, bar.Width, bar.Height), Theme.BarCorner))
                using (var b = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
                    g.FillPath(b, shadow);
            Theme.Fill(g, bar, Theme.BarCorner, Theme.Mix(Theme.Surface, Theme.Bg, 0.3f), Theme.BorderStrong);
            for (var i = 0; i < _items.Count; i++)
            {
                var (key, glyph, label) = _items[i];
                var r = ItemRect(i);
                var on = key == Selected;
                if (on) Theme.FillAccent(g, r, Theme.TabCorner);
                else if (i == _hover) Theme.Fill(g, r, Theme.TabCorner, Theme.Surface2);
                var colour = on ? Theme.OnAccent : (i == _hover ? Theme.Text : Theme.Muted);
                TextRenderer.DrawText(g, glyph, Theme.Icon(13f), new Rectangle(r.Left, r.Top + Theme.S(8), r.Width, Theme.S(22)), colour, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, label, on ? Theme.BodySemibold(8.25f) : Theme.Body(8.25f), new Rectangle(r.Left + Theme.S(2), r.Top + Theme.S(32), r.Width - Theme.S(4), Theme.S(16)), colour,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
