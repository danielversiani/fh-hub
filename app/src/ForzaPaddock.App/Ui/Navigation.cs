using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The main menu on the left (the owner, 2026-12-03): the site's logo, then one icon per part of the
    /// app, with Settings at the bottom. The name shows on hover; when the player asks for the names (Settings ›
    /// Appearance) the menu becomes the demo's numbered list ("02 OVERLAYS", 2026-12-19). Since 2026-12-22 it is a rail of
    /// glass (<see cref="Glass"/>): the chosen part sits on a dark block lit from below, where the neck to the page opens, and
    /// both slide to the next one (MainForm.Glass.cs moves them). Tab reaches it, the arrows move along it and Enter opens.
    /// </summary>
    internal sealed class SideNav : Control
    {
        private readonly List<(string key, string glyph, string label, bool bottom)> _items = new List<(string, string, string, bool)>();
        private int _hover = -1;
        /// <summary>The item the keyboard is on.</summary>
        private int _focus = -1;

        public SideNav()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.PageTabList;
            BackColor = Theme.Bg;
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
                Parent?.PerformLayout();
                Invalidate();
            }
        }

        private bool _names;

        /// <summary>The rail of glass; the control also has the window's margin at its left and the gap the neck crosses.</summary>
        public int RailWidth => Theme.S(_names ? 176 : 64);

        /// <summary>The middle of the lit block, which slides from part to part.</summary>
        public float KeyMiddle { get; set; }

        /// <summary>Where a part's button is, in the window.</summary>
        public Rectangle KeyOf(string key)
        {
            var i = _items.FindIndex(item => item.key == key);
            if (i < 0) return Rectangle.Empty;
            var r = ItemRect(i);
            r.Offset(Left, Top);
            return r;
        }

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
            var pad = Theme.S(8);
            var w = RailWidth - pad * 2;
            var x = Glass.Margin + pad;
            var step = ItemSize + Theme.S(6);
            if (_items[i].bottom)
            {
                var fromEnd = 0;
                for (var j = _items.Count - 1; j > i; j--) if (_items[j].bottom) fromEnd++;
                return new Rectangle(x, Height - Glass.Margin - Theme.S(9) - fromEnd * step - ItemSize, w, ItemSize);
            }
            var n = 0;
            for (var j = 0; j < i; j++) if (!_items[j].bottom) n++;
            return new Rectangle(x, Theme.S(62) + n * step, w, ItemSize);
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

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_items.Count == 0) return;
            var way = Keyboard.Arrow(e);
            if (way != 0) FocusOn(Math.Max(0, Math.Min(_items.Count - 1, _focus + way)));
            else if (_focus >= 0 && _focus < _items.Count && Keyboard.Presses(e))
            {
                var key = _items[_focus].key;
                Select(key);
                Chosen?.Invoke(key);
            }
        }

        /// <summary>The keyboard goes to an item, which the screen reader names.</summary>
        private void FocusOn(int i)
        {
            _focus = i;
            if (i >= 0 && i < _items.Count) AccessibleName = _items[i].label;
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            FocusOn(Math.Max(0, _items.FindIndex(i => i.key == Selected)));
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);

            // The site's logo, with the name when the menu is wide.
            var logo = new RectangleF(Glass.Margin + Theme.S(14), Theme.S(14), Theme.S(36), Theme.S(36));
            Theme.Logo(g, logo);
            if (_names)
                Track.Fit(g, "PADDOCK", new Rectangle((int)logo.Right + Theme.S(12), (int)logo.Top, Glass.Margin + RailWidth - (int)logo.Right - Theme.S(20), (int)logo.Height), Theme.Ink, TextFormatFlags.Left, 9f);

            var chosen = _items.FindIndex(item => item.key == Selected);
            if (chosen >= 0)
            {
                var at = ItemRect(chosen);
                var middle = KeyMiddle > 0 ? KeyMiddle - Top : at.Top + at.Height / 2f;
                Glass.Lit(g, new RectangleF(at.Left, middle - at.Height / 2f, at.Width, at.Height), Theme.TabCorner);
            }
            for (var i = 0; i < _items.Count; i++)
            {
                var (_, glyph, label, _) = _items[i];
                var r = ItemRect(i);
                var on = i == chosen;
                if (!on && i == _hover) Theme.Fill(g, r, Theme.TabCorner, Color.FromArgb(Theme.LightGround ? 26 : 20, Theme.LightGround ? Color.Black : Color.White));
                if (Focused && ShowFocusCues && i == _focus) Theme.FocusRing(g, RectangleF.Inflate(r, -1.5f, -1.5f), Theme.TabCorner - 1f, on ? Theme.KeyTop : Theme.Bg);
                // The chosen one lies on the dark block, whatever the ground.
                var ink = on ? Theme.KeyText : i == _hover ? Theme.Ink : Theme.InkMuted;
                var lit = on ? Theme.KeyAccent : ink;
                if (!_names)
                {
                    TextRenderer.DrawText(g, glyph, Theme.Icon(15f), r, lit, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    continue;
                }
                TextRenderer.DrawText(g, glyph, Theme.Icon(15f), new Rectangle(r.Left + Theme.S(4), r.Top, Theme.S(40), r.Height), lit, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                var x = r.Left + Theme.S(48);
                Track.Name(g, label, new Rectangle(x, r.Top, r.Right - Theme.S(6) - x, r.Height), ink, TextFormatFlags.Left);
            }
        }
    }

    /// <summary>
    /// The tabs of a part of the app, floating at the bottom (the owner, 2026-12-03: "mantendo a cara de
    /// menu de app de celular, com bordas um pouco arredondadas, mas não muito"; round as the cards since
    /// 2026-12-19). The chosen tab sits on a dark block lit from below, as in the menu (2026-12-22). Tab reaches the bar, the arrows change tabs.
    /// </summary>
    internal sealed class TabBar : Control
    {
        private readonly List<(string key, string glyph, string label)> _items = new List<(string, string, string)>();
        private int _hover = -1;
        private int _room = int.MaxValue;

        public TabBar()
        {
            AccessibleRole = AccessibleRole.PageTabList;
            SetStyle(ControlStyles.Selectable, true);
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
            _hover = -1;
            Select(selected);
        }

        public void Select(string key)
        {
            Selected = key;
            AccessibleName = _items.Find(i => i.key == key).label ?? "";
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var way = _items.Count == 0 ? 0 : Keyboard.Arrow(e);
            if (way == 0) return;
            var at = _items.FindIndex(i => i.key == Selected);
            var to = Math.Max(0, Math.Min(_items.Count - 1, at + way));
            if (to == at) return;
            Select(_items[to].key);
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            Chosen?.Invoke(_items[to].key);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        /// <summary>
        /// Each tab: 92 px, narrower when the window cannot hold them all. The overlays have thirteen since the
        /// Dynamics tab (2026-12-11): at the narrowest window each gets about 48 px (41 with the menu's names on) (54 px with the twelve of
        /// 2026-12-10), so the bar keeps its margins; the longer names end in "…" there.
        /// </summary>
        private int ItemWidth => Math.Max(Theme.S(40), Math.Min(Theme.S(92), (_room - Theme.S(12) - ShadowOffset) / Math.Max(1, _items.Count)));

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
                if (s > 0 && !Theme.LightGround)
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
            // The region cuts the corners to the pixel; what is left of their edge goes between the page and the black cards.
            if (!Glass.Slice(g, this, ClientRectangle)) CardGround.Flat(g, ClientRectangle, Theme.LightGround ? Theme.Mix(Theme.Bg, Color.Black, 0.45f) : Theme.Bg);
            var s = ShadowOffset;
            var bar = new RectangleF(0.5f, 0.5f, Width - 1f - s, Height - 1f - s);
            // On the sand the bar is the dark thing already; a shadow would be a light rim over the cards.
            if (s > 0 && !Theme.LightGround) Theme.Fill(g, new RectangleF(bar.Left + s, bar.Top + s, bar.Width, bar.Height), Theme.BarCorner, Theme.Mix(Theme.Bg, Color.Black, 0.45f));
            using (var path = Theme.Round(bar, Theme.BarCorner))
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0, -1, Width, Height + 2), Theme.Surface2, Theme.BarFoot, 90f))
                g.FillPath(b, path);
            Theme.Line(g, bar, Theme.BarCorner, Theme.BorderStrong);
            for (var i = 0; i < _items.Count; i++)
            {
                var (key, glyph, label) = _items[i];
                var r = ItemRect(i);
                var on = key == Selected;
                if (on)
                {
                    // The light stays inside the bar.
                    var clip = g.Clip;
                    using (var inside = Theme.Round(RectangleF.Inflate(bar, -0.5f, -0.5f), Theme.BarCorner)) g.SetClip(inside, System.Drawing.Drawing2D.CombineMode.Intersect);
                    Glass.Lit(g, new RectangleF(r.Left, r.Top - Theme.S(1), r.Width, r.Height - Theme.S(4)), Theme.TabCorner);
                    g.Clip = clip;
                }
                else if (i == _hover) Theme.Fill(g, r, Theme.TabCorner, Theme.Raised);
                if (on && Focused && ShowFocusCues) Theme.Line(g, RectangleF.Inflate(r, -Theme.Sf(3), -Theme.Sf(3)), Theme.TabCorner - Theme.Sf(3), Theme.KeyAccent, 2f);
                var colour = on ? Theme.KeyText : i == _hover ? Theme.Text : Theme.Muted;
                TextRenderer.DrawText(g, glyph, Theme.Icon(13f), new Rectangle(r.Left, r.Top + Theme.S(6), r.Width, Theme.S(22)), on ? Theme.KeyAccent : colour, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                var line = new Rectangle(r.Left, r.Top + Theme.S(29), r.Width, r.Height - Theme.S(32));
                TextRenderer.DrawText(g, label, on ? Theme.BodySemibold(8.25f) : Theme.Body(8.25f), line, colour,
                                           TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
