using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The dark bar at the window's top right, loose on the ground (2026-12-22, from the concept the owner approved: "tá tudo muito
    /// mais clean e eu achei excelente assim"): the edit mode, the overlay presets, one click to switch, the settings search and
    /// the overlays' switch, in one piece. It took the place of the header's buttons and of the row of chips under them.
    /// The owner's asks it keeps: the presets always at the top (2026-12-19: "trazer pra cima os presets de overlay pra
    /// facilitar a troca quando for fazer pelo app e não pelos atalhos") and the edit button always first on the left
    /// (2026-12-21: "quem sabe sendo o primeiro botão da esquerda sempre"). The preset in use is the block lit from below; a
    /// dot marks one with changes not written into it. A click goes the same way as "Usar" in Overlays › Layout and as a
    /// preset's key: <see cref="MainForm.UsePreset"/>. The control reads the window's presets live and only draws them; the
    /// window tells it when they change (PresetsChanged).
    /// </summary>
    internal sealed class PresetChips : Surface
    {
        private enum Kind { Edit, Preset, Search, Power }

        private sealed class Item
        {
            public Kind Kind;
            public Preset? Preset;
            public string Text = "";
            public string Glyph = "";
            public Rectangle Box;
        }

        private readonly MainForm _app;
        private readonly Action _search, _power;
        private readonly List<Item> _items = new List<Item>();
        private int _hover = -1;
        /// <summary>The item the keyboard is on; drawn only while the bar has the focus.</summary>
        private int _focus = -1;
        private bool _powerShown = true;

        public PresetChips(MainForm app, Action search, Action power)
        {
            _app = app;
            _search = search;
            _power = power;
            // Selectable, so Tab reaches the bar and the arrows move along it.
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Height = Tall;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ToolBar;
            AccessibleName = T.Get("presets.bar.title");
            AccessibleDescription = T.Get("presets.bar.help");
        }

        /// <summary>The overlays' switch is in the bar (the Home has a large one of its own).</summary>
        public bool PowerShown
        {
            get => _powerShown;
            set
            {
                if (_powerShown == value) return;
                _powerShown = value;
                Refresh();
            }
        }

        /// <summary>The presets, or what is on, changed: the bar is measured, placed and drawn again.</summary>
        public override void Refresh()
        {
            if (IsDisposed) return;
            Parent?.PerformLayout();
            PerformLayout();
            Invalidate();
        }

        // ---- Sizes ----

        public static int Tall => Theme.S(42);

        private static int Pad => Theme.S(12);

        private static int Edge => Theme.S(5);

        private static int Icon => Theme.S(34);

        private static int MinName => Theme.S(56);

        private static Font NameFont => Theme.BodySemibold(9.25f);

        private static int WidthOf(string text) => TextRenderer.MeasureText(text, NameFont, Size.Empty, TextFormatFlags.NoPadding).Width;

        private bool Editing => _app.Overlay.Editing;

        private bool On => _app.Overlay.Loaded;

        /// <summary>
        /// The bar's items for this much room, from the widest way that fits: every name whole; the switch's words gone; the
        /// edit button's too; then the preset names cut to one width.
        /// </summary>
        private int Plan(int room)
        {
            _items.Clear();
            var edit = new Item { Kind = Kind.Edit, Glyph = Theme.Glyph.Edit, Text = T.Get(Editing ? "presets.bar.editing" : "presets.bar.edit") };
            var power = new Item { Kind = Kind.Power, Glyph = On ? Theme.Glyph.Stop : Theme.Glyph.Play, Text = T.Get(On ? "button.overlaysOff" : "button.overlaysOn") };
            _items.Add(edit);
            foreach (var p in _app.Presets ?? new List<Preset>()) _items.Add(new Item { Kind = Kind.Preset, Preset = p, Text = p.Name });
            _items.Add(new Item { Kind = Kind.Search, Glyph = Theme.Glyph.Search });
            if (_powerShown) _items.Add(power);

            int Natural(Item i) => i.Kind == Kind.Preset ? WidthOf(i.Text) + Pad * 2 + (_app.IsModified(i.Preset!) ? Theme.S(12) : 0)
                : i.Text.Length == 0 ? Icon : Icon + WidthOf(i.Text) + Theme.S(12);
            int Total() => Edge * 2 + _items.Sum(Natural);
            if (Total() > room) power.Text = "";
            if (Total() > room && !Editing) edit.Text = "";
            var names = _items.Where(i => i.Kind == Kind.Preset).ToList();
            var cap = names.Count == 0 ? int.MaxValue : Cap(names.Select(Natural).ToArray(), room - Total() + names.Sum(Natural), MinName);
            var x = Edge;
            foreach (var i in _items)
            {
                var w = i.Kind == Kind.Preset ? Math.Min(cap, Natural(i)) : Natural(i);
                i.Box = new Rectangle(x, Edge, w, Tall - Edge * 2);
                x += w;
            }
            return x + Edge;
        }

        /// <summary>How wide the bar is with this much room.</summary>
        public int WidthFor(int room) => Math.Min(room, Plan(room));

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            Plan(Width);
            if (_hover >= _items.Count) _hover = -1;
            if (_focus >= _items.Count) _focus = -1;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Invalidate();
        }

        /// <summary>
        /// The widest a name may be so that all of them fit <paramref name="room"/>: int.MaxValue when they fit as they
        /// are; else the cap that leaves the narrower ones whole and shares the rest equally among the wider ones
        /// (never under <paramref name="min"/>).
        /// </summary>
        private static int Cap(int[] natural, int room, int min)
        {
            if (natural.Sum() <= room) return int.MaxValue;
            var remaining = room;
            var count = natural.Length;
            foreach (var w in natural.OrderBy(v => v))
            {
                if ((long)w * count <= remaining)
                {
                    remaining -= w;
                    count--;
                    continue;
                }
                return Math.Max(min, remaining / Math.Max(1, count));
            }
            return int.MaxValue;
        }

        // ---- Mouse ----

        private int At(Point p) => _items.FindIndex(i => i.Box.Contains(p));

        /// <summary>What an item does, for the note on hover and the screen reader.</summary>
        private string TipFor(Item i)
        {
            switch (i.Kind)
            {
                case Kind.Edit: return T.Get("presets.bar.edit.help");
                case Kind.Search: return T.Get("search.button");
                case Kind.Power: return T.Get(On ? "button.overlaysOff" : "button.overlaysOn");
            }
            var tip = T.Format(i.Preset == _app.Current ? "presets.bar.inUse" : "presets.bar.use", i.Preset!.Name);
            return _app.IsModified(i.Preset) ? tip + " · " + T.Get("presets.modified") : tip;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hover = At(e.Location);
            if (hover != _hover)
            {
                _hover = hover;
                if (hover >= 0) HelpTip.Show(this, _items[hover].Box, TipFor(_items[hover]));
                else HelpTip.Hide(this);
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hover != -1)
            {
                _hover = -1;
                Invalidate();
            }
            HelpTip.Hide(this);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            HelpTip.Hide(this);
            base.OnMouseDown(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var i = At(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0)
            {
                _focus = i;
                Press(_items[i]);
            }
            base.OnMouseClick(e);
        }

        private void Press(Item i)
        {
            switch (i.Kind)
            {
                case Kind.Edit:
                    _app.ToggleEditing();
                    Refresh();
                    break;
                case Kind.Search:
                    _search();
                    break;
                case Kind.Power:
                    _power();
                    Refresh();
                    break;
                default:
                    // UsePreset writes files: not for the one already there.
                    if (i.Preset != _app.Current) _app.UsePreset(i.Preset!);
                    break;
            }
        }

        // ---- Keyboard ----

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Enter || key == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var at = _focus < 0 ? CurrentIndex() : _focus;
            switch (e.KeyCode)
            {
                case Keys.Left: FocusOn(Math.Max(0, at - 1)); break;
                case Keys.Right: FocusOn(Math.Min(_items.Count - 1, at + 1)); break;
                case Keys.Enter:
                case Keys.Space:
                    if (at >= 0 && at < _items.Count) Press(_items[at]);
                    break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void FocusOn(int i)
        {
            _focus = i;
            if (i >= 0 && i < _items.Count) AccessibleName = TipFor(_items[i]);
            AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
            Invalidate();
        }

        private int CurrentIndex() => Math.Max(0, _items.FindIndex(i => i.Preset != null && i.Preset == _app.Current));

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            // Tab lands on the preset in use; the arrows go from there.
            FocusOn(_focus < 0 ? CurrentIndex() : _focus);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        // ---- Paint ----

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var bar = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            var round = Height / 2f - 1f;
            using (var path = Theme.Round(bar, round))
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new RectangleF(0, -1, Width, Height + 2), Theme.KeyTop, Theme.KeyFoot, 90f))
            {
                g.FillPath(b, path);
                using (var rim = new Pen(Color.FromArgb(34, 255, 255, 255), Math.Max(1f, Theme.K))) g.DrawPath(rim, path);
            }
            var clip = g.Clip;
            for (var n = 0; n < _items.Count; n++)
            {
                var i = _items[n];
                RectangleF box = i.Box;
                var lit = i.Kind == Kind.Preset ? i.Preset == _app.Current : i.Kind == Kind.Edit && Editing;
                if (lit)
                {
                    // The light stays inside the bar.
                    using (var inside = Theme.Round(RectangleF.Inflate(bar, -1f, -1f), round - 1f)) g.SetClip(inside, System.Drawing.Drawing2D.CombineMode.Intersect);
                    Theme.Fill(g, box, box.Height / 2f, Color.FromArgb(26, 255, 255, 255));
                    Glass.Lit(g, new RectangleF(box.Left, box.Top - Theme.S(1), box.Width, box.Height - Theme.S(1)), box.Height / 2f - 1f);
                    g.Clip = clip;
                }
                else if (n == _hover) Theme.Fill(g, box, box.Height / 2f, Color.FromArgb(24, 255, 255, 255));
                var ink = lit || n == _hover ? Theme.KeyText : Theme.KeyMuted;
                var text = i.Box;
                if (i.Glyph.Length > 0)
                {
                    var icon = new Rectangle(i.Box.Left, i.Box.Top, Icon, i.Box.Height);
                    if (i.Kind == Kind.Power && !On)
                    {
                        // What there is to do, in the accent.
                        var d = Theme.Sf(22);
                        var disc = new RectangleF(icon.Left + (icon.Width - d) / 2f, icon.Top + (icon.Height - d) / 2f, d, d);
                        Theme.FillAccent(g, disc, d / 2f);
                        TextRenderer.DrawText(g, i.Glyph, Theme.Icon(8f), Rectangle.Round(disc), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                        ink = Theme.KeyText;
                    }
                    else TextRenderer.DrawText(g, i.Glyph, Theme.Icon(11f), icon, lit ? Theme.KeyAccent : ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    text = Rectangle.FromLTRB(icon.Right, i.Box.Top, i.Box.Right, i.Box.Bottom);
                }
                else text.Inflate(-Pad, 0);
                if (i.Preset != null && _app.IsModified(i.Preset))
                {
                    // Changes not written into the preset.
                    var d = Theme.S(6);
                    text.Width -= Theme.S(12);
                    using (var b = new SolidBrush(Theme.Warn)) g.FillEllipse(b, text.Right + Theme.S(6), i.Box.Top + (i.Box.Height - d) / 2f, d, d);
                }
                if (i.Text.Length > 0)
                    TextRenderer.DrawText(g, i.Text, NameFont, text, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                // The ring follows Windows' focus cues: after the keyboard brought the focus here, not after a click.
                if (Focused && ShowFocusCues && n == _focus) Theme.Line(g, RectangleF.Inflate(box, -2f, -2f), box.Height / 2f - 2f, Theme.KeyAccent, 2f);
            }
        }
    }
}
