using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>A control that knows its height for a given width (wrapping text, stacks).</summary>
    internal interface IMeasure
    {
        int HeightFor(int width);
    }

    internal static class Sizing
    {
        public static int HeightFor(Control c, int width) =>
            c is IMeasure m ? m.HeightFor(width) : c.Height;

        public static int WidthOf(Control c) =>
            c is IMeasureWidth m ? m.PreferredWidth : c.Width;

        /// <summary>
        /// After <paramref name="control"/> changed what it needs (a list opened, a text got another line):
        /// placed again in its parent and, when its height changed, the whole page laid out again, so the
        /// cards below move and the scroll bar knows the new height. A parent's layout only places its
        /// children; it never grows itself (the owner, 2026-12-04: a list of 120 updates opened past its
        /// card, and the scroll bar stopped where the closed list ended).
        /// </summary>
        public static void Relayout(Control control)
        {
            var parent = control.Parent;
            if (parent == null) return;
            if (HeightFor(control, control.Width) != control.Height)
            {
                for (var c = parent; c != null; c = c.Parent)
                {
                    if (!(c is Page page)) continue;
                    page.PerformLayout();
                    page.Content.PerformLayout();
                    break;
                }
            }
            parent.PerformLayout();
        }
    }

    /// <summary>A control with a natural width (pills, labels on one line).</summary>
    internal interface IMeasureWidth
    {
        int PreferredWidth { get; }
    }

    /// <summary>A control with its own fill, which containers leave alone (lists).</summary>
    internal interface IOwnBackground
    {
    }

    /// <summary>
    /// An option, or a row of a list: a thin line sets it apart from the next one, to follow it from
    /// its name on the left to its value on the right in a wide window (owner, 2026-11-30).
    /// </summary>
    internal interface IRuled
    {
        bool Ruled { get; }
    }

    /// <summary>Double-buffered panel painted by the app, on the colour of what is behind it.</summary>
    internal class Surface : Panel
    {
        public Surface()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }
    }

    /// <summary>Children one under another, full width, in the order added. Its height follows them.</summary>
    internal class Stack : Surface, IMeasure, IRuled
    {
        private readonly List<Control> _items = new List<Control>();
        private readonly HashSet<Control> _hidden = new HashSet<Control>();
        /// <summary>Where the lines between options go.</summary>
        private List<int> _rules = new List<int>();

        /// <summary>The stack itself is one of its parent's rows (a list among options).</summary>
        public bool Ruled { get; set; }

        public int Gap { get; set; } = Theme.S(12);

        public T Add<T>(T control) where T : Control
        {
            _items.Add(control);
            if (!(control is IOwnBackground)) control.BackColor = Fill;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        public void Clear()
        {
            foreach (var c in _items) c.Dispose();
            _items.Clear();
            _hidden.Clear();
            Controls.Clear();
            PerformLayout();
        }

        /// <summary>Shows or hides an item (layout skips hidden items).</summary>
        public void Show(Control control, bool shown)
        {
            if (shown) _hidden.Remove(control);
            else _hidden.Add(control);
            control.Visible = shown;
            PerformLayout();
        }

        /// <summary>The colour children sit on.</summary>
        protected virtual Color Fill => BackColor;

        protected virtual int HeaderHeight(int width) => 0;

        public int HeightFor(int width)
        {
            var inner = width - Padding.Horizontal;
            var y = Padding.Top + HeaderHeight(inner);
            var any = false;
            foreach (var c in _items)
            {
                if (_hidden.Contains(c)) continue;
                y += Sizing.HeightFor(c, inner) + Gap;
                any = true;
            }
            return (any ? y - Gap : y) + Padding.Bottom;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            var inner = ClientSize.Width - Padding.Horizontal;
            if (inner <= 0) return;
            var y = Padding.Top + HeaderHeight(inner);
            var rules = new List<int>();
            Control? previous = null;
            foreach (var c in _items)
            {
                if (_hidden.Contains(c)) continue;
                var h = Sizing.HeightFor(c, inner);
                c.SetBounds(Padding.Left, y, inner, h);
                // In the middle of the gap between two options.
                if (h > 0 && previous is IRuled a && a.Ruled && c is IRuled b && b.Ruled) rules.Add(y - (Gap + 1) / 2);
                if (h > 0) previous = c;
                y += h + Gap;
            }
            if (rules.SequenceEqual(_rules)) return;
            _rules = rules;
            Invalidate();
        }

        protected void PaintRules(Graphics g)
        {
            using (var b = new SolidBrush(Theme.Border))
                foreach (var y in _rules) g.FillRectangle(b, Padding.Left, y, ClientSize.Width - Padding.Horizontal, Math.Max(1, Theme.S(1)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintRules(e.Graphics);
        }
    }

    /// <summary>A page of the app: cards one under another, scrolling when taller than the window.</summary>
    internal class Page : Panel
    {
        public Page(string title)
        {
            Title = title;
            BackColor = Theme.Bg;
            Controls.Add(Content);
            AutoScroll = true;
            Theme.DarkScroll(this);
        }

        public string Title { get; }

        // Made before the constructor runs: turning AutoScroll on lays the page out.
        public Stack Content { get; } = new Stack { Padding = new Padding(Theme.S(24), Theme.S(4), Theme.S(24), Theme.S(110)), Gap = Theme.S(16) };

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var width = ClientSize.Width;
            var height = Content.HeightFor(width);
            Content.SetBounds(0, AutoScrollPosition.Y, width, height);
            AutoScrollMinSize = new Size(0, height);
            base.OnLayout(levent);
        }

        /// <summary>Called a few times a second while the page is showing.</summary>
        public virtual void Tick()
        {
        }

        /// <summary>Called when the page comes to the front.</summary>
        public virtual void Entered()
        {
        }
    }

    /// <summary>
    /// A rounded card: a small lime label, a title and a line of description on top, then its
    /// content (Wisp's pattern, in the site's colours).
    /// </summary>
    internal sealed class Card : Stack
    {
        public Card(string eyebrow = "", string title = "", string description = "")
        {
            Eyebrow = eyebrow;
            Title = title;
            Description = description;
            BackColor = Theme.Bg;
            // The right and bottom padding also hold the card's shadow.
            Padding = new Padding(Theme.S(20), Theme.S(18), Theme.S(20) + Theme.CardShadow, Theme.S(18) + Theme.CardShadow);
            Gap = Theme.S(10);
        }

        public string Eyebrow { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>A lime edge on the left, for the card that matters most on a page.</summary>
        public bool Highlight { get; set; }

        protected override Color Fill => Theme.Surface;

        private int TitleHeight(int width) => Title.Length == 0 ? 0 : TextRenderer.MeasureText(Title, Theme.Display(15f), new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height;

        private int DescriptionHeight(int width) => Description.Length == 0 ? 0 : TextRenderer.MeasureText(Description, Theme.Body(9f), new Size(width, int.MaxValue), TextFormatFlags.WordBreak).Height;

        protected override int HeaderHeight(int width)
        {
            var h = 0;
            if (Eyebrow.Length > 0) h += Theme.S(18);
            h += TitleHeight(width);
            if (Description.Length > 0) h += Theme.S(2) + DescriptionHeight(width);
            return h == 0 ? 0 : h + Theme.S(14);
        }

        public void Refresh(string? title = null, string? description = null)
        {
            if (title != null) Title = title;
            if (description != null) Description = description;
            Sizing.Relayout(this);
            PerformLayout();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f - Theme.CardShadow, Height - 1.5f - Theme.CardShadow);
            Theme.Shadow(g, r, Theme.CardShadow);
            Theme.Fill(g, r, Theme.Corner, Theme.Surface, Theme.Border);
            // The lime bar on the left, like the site's list rows.
            if (Highlight) Theme.FillAccent(g, new RectangleF(0, 0, Theme.S(3), r.Bottom + 0.5f), 0f, vertical: true);
            var x = Padding.Left;
            var y = Padding.Top;
            var width = Width - Padding.Horizontal;
            if (Eyebrow.Length > 0)
            {
                TextRenderer.DrawText(g, Eyebrow.ToUpperInvariant(), Theme.Eyebrow, new Point(x, y), Theme.Accent, TextFormatFlags.NoPadding);
                y += Theme.S(18);
            }
            if (Title.Length > 0)
            {
                var h = TitleHeight(width);
                TextRenderer.DrawText(g, Title, Theme.Display(15f), new Rectangle(x, y, width, h), Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                y += h;
            }
            if (Description.Length > 0)
            {
                y += Theme.S(2);
                TextRenderer.DrawText(g, Description, Theme.Body(9f), new Rectangle(x, y, width, DescriptionHeight(width)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
            PaintRules(g);
        }
    }

    /// <summary>Children side by side; a child marked to fill takes the room left. Centred vertically.</summary>
    internal sealed class Row : Surface, IMeasure, IRuled
    {
        private readonly List<(Control control, bool fill)> _items = new List<(Control, bool)>();

        /// <summary>A row of a list, set apart from the next by a thin line.</summary>
        public bool Ruled { get; set; }

        public int Gap { get; set; } = Theme.S(8);

        /// <summary>
        /// Lets a row of groups (see <see cref="Group"/>) break into lines when the window is too narrow
        /// for all of them, a group never split. Off, the row stays on one line, as before.
        /// </summary>
        public bool Wrap { get; set; }

        /// <summary>The extra space before each group but the first on its line.</summary>
        public int GroupGap { get; set; }

        private readonly HashSet<int> _groupStarts = new HashSet<int> { 0 };

        /// <summary>The next item starts a group: a label and its control, kept together when the row wraps.</summary>
        public void Group() => _groupStarts.Add(_items.Count);

        public T Add<T>(T control, bool fill = false) where T : Control
        {
            _items.Add((control, fill));
            control.BackColor = BackColor;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        /// <summary>Pushes the next items to the right.</summary>
        public void Spring() => Add(new Spacer(), fill: true);

        /// <summary>The first item of each line, when the row wraps; a single line otherwise.</summary>
        private List<int> LineStarts(int width)
        {
            var starts = new List<int> { 0 };
            if (!Wrap || _items.Any(i => i.fill)) return starts;
            var x = 0;
            for (var i = 0; i < _items.Count; i++)
            {
                var w = Sizing.WidthOf(_items[i].control);
                var lineStart = starts[starts.Count - 1] == i;
                if (_groupStarts.Contains(i) && !lineStart)
                {
                    var end = i;
                    var groupWidth = 0;
                    while (end < _items.Count && (end == i || !_groupStarts.Contains(end)))
                    {
                        groupWidth += Sizing.WidthOf(_items[end].control) + (end == i ? 0 : Gap);
                        end++;
                    }
                    if (x + Gap + GroupGap + groupWidth > width)
                    {
                        starts.Add(i);
                        x = w;
                        continue;
                    }
                    x += Gap + GroupGap + w;
                }
                else x += (lineStart ? 0 : Gap) + w;
            }
            return starts;
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            foreach (var (c, _) in _items) c.BackColor = BackColor;
        }

        private int[] Widths(int width)
        {
            var visible = _items.Where(i => i.control.Visible || !IsHandleCreated).ToList();
            var fixedWidth = visible.Where(i => !i.fill).Sum(i => Sizing.WidthOf(i.control)) + Gap * Math.Max(0, visible.Count - 1);
            var fills = visible.Count(i => i.fill);
            var rest = Math.Max(0, width - fixedWidth);
            return _items.Select(i => i.fill ? (fills == 0 ? 0 : rest / fills) : Sizing.WidthOf(i.control)).ToArray();
        }

        public int HeightFor(int width)
        {
            var widths = Widths(width);
            var starts = LineStarts(width);
            var total = 0;
            for (var line = 0; line < starts.Count; line++)
                total += LineHeight(starts, line, widths) + (line > 0 ? Gap : 0);
            return total;
        }

        private int LineHeight(List<int> starts, int line, int[] widths)
        {
            var end = line + 1 < starts.Count ? starts[line + 1] : _items.Count;
            var h = 0;
            for (var i = starts[line]; i < end; i++) h = Math.Max(h, Sizing.HeightFor(_items[i].control, widths[i]));
            return h;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            var widths = Widths(ClientSize.Width);
            var starts = LineStarts(ClientSize.Width);
            // One line: centred in the row's height, as it always was.
            var top = 0;
            for (var line = 0; line < starts.Count; line++)
            {
                var end = line + 1 < starts.Count ? starts[line + 1] : _items.Count;
                var lineHeight = starts.Count == 1 ? ClientSize.Height : LineHeight(starts, line, widths);
                var x = 0;
                for (var i = starts[line]; i < end; i++)
                {
                    var c = _items[i].control;
                    var h = Sizing.HeightFor(c, widths[i]);
                    if (i > starts[line] && _groupStarts.Contains(i)) x += GroupGap;
                    c.SetBounds(x, top + (lineHeight - h) / 2, widths[i], h);
                    x += widths[i] + Gap;
                }
                top += lineHeight + Gap;
            }
        }

        private sealed class Spacer : Control, IMeasure, IMeasureWidth
        {
            public int PreferredWidth => 0;
            public int HeightFor(int width) => 0;
        }
    }

    /// <summary>Equal columns, all as tall as the tallest.</summary>
    internal sealed class Columns : Surface, IMeasure
    {
        private readonly List<Control> _items = new List<Control>();

        public int Gap { get; set; } = Theme.S(16);

        /// <summary>Under this width the columns stack one under another.</summary>
        public int StackBelow { get; set; } = Theme.S(720);

        public T Add<T>(T control) where T : Control
        {
            _items.Add(control);
            control.BackColor = BackColor;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            foreach (var c in _items) c.BackColor = BackColor;
        }

        private bool Stacked(int width) => width < StackBelow;

        private int ColumnWidth(int width) => Stacked(width) ? width : (width - Gap * (_items.Count - 1)) / Math.Max(1, _items.Count);

        public int HeightFor(int width)
        {
            var w = ColumnWidth(width);
            if (Stacked(width)) return _items.Sum(c => Sizing.HeightFor(c, w)) + Gap * Math.Max(0, _items.Count - 1);
            return _items.Count == 0 ? 0 : _items.Max(c => Sizing.HeightFor(c, w));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            var width = ClientSize.Width;
            var w = ColumnWidth(width);
            if (Stacked(width))
            {
                var y = 0;
                foreach (var c in _items)
                {
                    var h = Sizing.HeightFor(c, w);
                    c.SetBounds(0, y, w, h);
                    y += h + Gap;
                }
                return;
            }
            var height = HeightFor(width);
            for (var i = 0; i < _items.Count; i++) _items[i].SetBounds(i * (w + Gap), 0, w, height);
        }
    }

    /// <summary>Text that wraps to its width.</summary>
    internal sealed class TextBlock : Control, IMeasure, IMeasureWidth
    {
        public TextBlock(string text = "", Font? font = null, Color? color = null)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = text;
            Font = font ?? Theme.Body();
            ForeColor = color ?? Theme.Text;
        }

        /// <summary>One line, cut with "…" (for lists).</summary>
        public bool SingleLine { get; set; }

        private TextFormatFlags Flags => SingleLine
            ? TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
            : TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;

        public int PreferredWidth => TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 1;

        public int HeightFor(int width) => Text.Length == 0 ? 0 :
            TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, width), int.MaxValue), Flags).Height;

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Sizing.Relayout(this);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, BackColor, Flags);
        }
    }

    internal enum PillKind
    {
        Primary,
        Secondary,
        Ghost,
        Danger,
    }

    /// <summary>A rounded button: lime when it is the main action, dark otherwise.</summary>
    internal sealed class PillButton : Control, IMeasure, IMeasureWidth
    {
        private bool _hover;
        private bool _down;

        public PillButton(string text, PillKind kind = PillKind.Secondary, string? glyph = null, EventHandler? click = null)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Text = text;
            Kind = kind;
            Glyph = glyph;
            Cursor = Cursors.Hand;
            Font = Theme.BodySemibold(9.25f);
            if (click != null) Click += click;
        }

        public PillKind Kind { get; set; }

        public string? Glyph { get; set; }

        public int PreferredWidth
        {
            get
            {
                // An icon with no text (the header's "Back the project" in a narrow window): a square button.
                if (Text.Length == 0 && Glyph != null) return Theme.S(40) + Theme.ButtonShadow;
                var w = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(32) + Theme.ButtonShadow;
                if (Glyph != null) w += Theme.S(22);
                return w;
            }
        }

        // Every button keeps room for the shadow, so lime and dark buttons line up.
        public int HeightFor(int width) => Theme.S(36) + Theme.ButtonShadow;

        public void Set(string text, PillKind? kind = null, string? glyph = null)
        {
            Text = text;
            if (kind.HasValue) Kind = kind.Value;
            if (glyph != null) Glyph = glyph;
            Parent?.PerformLayout();
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _down = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            Color fill, text, border;
            switch (Kind)
            {
                case PillKind.Primary:
                    fill = _hover && !_down ? Theme.Mix(Theme.Accent, Color.White, 0.25f) : Theme.Accent;
                    text = Theme.OnAccent;
                    border = fill;
                    break;
                case PillKind.Danger:
                    fill = _hover ? Color.FromArgb(0x3a, 0x1d, 0x1d) : Theme.Surface2;
                    text = Theme.Bad;
                    border = _hover ? Theme.Bad : Theme.BorderStrong;
                    break;
                case PillKind.Ghost:
                    fill = _hover ? Theme.Surface2 : BackColor;
                    text = Theme.Text;
                    border = _hover ? Theme.BorderStrong : BackColor;
                    break;
                default:
                    fill = _down ? Theme.Surface2 : _hover ? Theme.Raised : Theme.Surface2;
                    text = Theme.Text;
                    border = _hover ? Theme.Muted : Theme.BorderStrong;
                    break;
            }
            if (!Enabled)
            {
                fill = Theme.Surface2;
                text = Theme.Faint;
                border = Theme.Border;
            }
            var s = Theme.ButtonShadow;
            var lit = Kind == PillKind.Primary && Enabled;
            var pressed = lit && _down;
            var r = new RectangleF(0.5f + (pressed ? s : 0), 0.5f + (pressed ? s : 0), Width - 1.5f - s, Height - 1.5f - s);
            if (lit && !pressed) Theme.Shadow(g, r, s);
            // The main button takes the two tones of a two-tone theme.
            if (lit && !_hover) Theme.FillAccent(g, r, Theme.Corner);
            else Theme.Fill(g, r, Theme.Corner, fill, border);
            var box = Rectangle.Round(r);
            var textSize = Text.Length == 0 ? Size.Empty : TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
            // The icon alone is centred on its own; with a text, the two together.
            var total = Text.Length == 0 ? Theme.S(18) : textSize.Width + (Glyph != null ? Theme.S(22) : 0);
            var x = box.Left + (box.Width - total) / 2;
            if (Glyph != null)
            {
                TextRenderer.DrawText(g, Glyph, Theme.Icon(10f), new Rectangle(x, box.Top, Theme.S(18), box.Height), text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                x += Theme.S(22);
            }
            if (Text.Length > 0)
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x, box.Top, textSize.Width + 2, box.Height), text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>
    /// A setting that is on or off: its name, an "i" with what it does (on hover, since 2026-12-03; it
    /// was a line under the name), and a switch on the right.
    /// </summary>
    internal sealed class Toggle : Control, IMeasure, IRuled
    {
        private readonly HelpSpot _help;
        private bool _checked;
        private bool _hover;

        public bool Ruled => true;

        public Toggle(string text, string description = "", bool value = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _help = new HelpSpot(this);
            Text = text;
            Description = description;
            _checked = value;
            Cursor = Cursors.Hand;
        }

        /// <summary>What the setting does: the note of the "i".</summary>
        public string Description
        {
            get => _help.Text;
            set
            {
                _help.Text = value ?? "";
                Invalidate();
            }
        }

        public event EventHandler? CheckedChanged;

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Sets the switch without raising the event (when the app changes it itself).</summary>
        public void SetQuietly(bool value)
        {
            _checked = value;
            Invalidate();
        }

        private int SwitchWidth => Theme.S(42);

        private int TextWidth(int width) => Math.Max(1, width - SwitchWidth - Theme.S(16) - (Description.Length > 0 ? HelpTip.Size + Theme.S(8) : 0));

        public int HeightFor(int width)
        {
            var h = TextRenderer.MeasureText(Text, Theme.BodySemibold(), new Size(TextWidth(width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            return Math.Max(Theme.S(28), h) + Theme.S(8);
        }

        protected override void OnClick(EventArgs e)
        {
            if (!_help.Over(PointToClient(MousePosition))) Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var tw = TextWidth(Width);
            var titleHeight = TextRenderer.MeasureText(Text, Theme.BodySemibold(), new Size(tw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            var y = (Height - titleHeight) / 2;
            TextRenderer.DrawText(g, Text, Theme.BodySemibold(), new Rectangle(0, y, tw, titleHeight), Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            // The "i" after the last line of the name.
            var lastLine = titleHeight > TextRenderer.MeasureText("Ag", Theme.BodySemibold(), Size.Empty, TextFormatFlags.NoPadding).Height * 1.5 ? tw : Math.Min(tw, TextRenderer.MeasureText(g, Text, Theme.BodySemibold(), Size.Empty, TextFormatFlags.NoPadding).Width);
            _help.Paint(g, lastLine + Theme.S(8), y, titleHeight);
            var track = new RectangleF(Width - SwitchWidth, (Height - Theme.S(22)) / 2f, SwitchWidth, Theme.S(22));
            if (_checked) Theme.FillAccent(g, track, Theme.Corner);
            else Theme.Fill(g, track, Theme.Corner, _hover ? Theme.Raised : Theme.Surface2, Theme.BorderStrong);
            var knob = Theme.S(16);
            var kx = _checked ? track.Right - knob - Theme.S(3) : track.Left + Theme.S(3);
            Theme.Fill(g, new RectangleF(kx, track.Top + (track.Height - knob) / 2f, knob, knob), Theme.Sf(1), _checked ? Theme.OnAccent : Theme.Muted);
        }
    }

    /// <summary>The pill on top that says what the app is receiving.</summary>
    internal sealed class StatusPill : Control, IMeasureWidth
    {
        private Color _dot = Theme.Faint;

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = Theme.BodySemibold(9f);
            Height = Theme.S(30);
        }

        public int PreferredWidth => TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(40);

        public void Set(string text, Color dot)
        {
            if (Text == text && _dot == dot) return;
            Text = text;
            _dot = dot;
            Parent?.PerformLayout();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var w = Math.Min(Width, PreferredWidth);
            var r = new RectangleF((Width - w) / 2f + 0.5f, 0.5f, w - 1f, Height - 1f);
            Theme.Fill(g, r, Theme.Corner, Theme.Surface, Theme.Border);
            var d = Theme.S(8);
            // Live (receiving, or the demo): the dot glows, if the player keeps the glow on.
            if (_dot == Theme.Ok || _dot == Theme.Accent) Theme.GlowDot(g, new PointF(r.Left + Theme.S(14) + d / 2f, Height / 2f), d / 2f, _dot);
            using (var b = new SolidBrush(_dot)) g.FillEllipse(b, r.Left + Theme.S(14), (Height - d) / 2f, d, d);
            TextRenderer.DrawText(g, Text, Font, new Rectangle((int)r.Left + Theme.S(28), 0, (int)r.Width - Theme.S(30), Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A rounded text box (a plain box inside, without its border).</summary>
    internal sealed class Field : Surface, IMeasure, IMeasureWidth
    {
        public Field(string text = "", bool numeric = false, int lines = 1, int width = 0)
        {
            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Surface2,
                ForeColor = Theme.Text,
                Font = Theme.Body(10f),
                Text = text,
                Multiline = lines > 1,
                WordWrap = true,
                AcceptsReturn = lines > 1,
                ScrollBars = lines > 1 ? ScrollBars.Vertical : ScrollBars.None,
            };
            Lines = lines;
            FixedWidth = width;
            if (numeric) Box.KeyPress += (s, e) => e.Handled = !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar);
            Controls.Add(Box);
            if (lines > 1) Theme.DarkScroll(Box);
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Click += (s, e) => Box.Focus();
        }

        public TextBox Box { get; }

        public int Lines { get; }

        /// <summary>Width in a row, at 100% (0 = fill).</summary>
        public int FixedWidth { get; }

        public int PreferredWidth => Theme.S(FixedWidth > 0 ? FixedWidth : 200);

        public int HeightFor(int width) => Lines > 1 ? Theme.S(22) * Lines + Theme.S(16) : Theme.S(38);

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        /// <summary>Grey hint text while empty.</summary>
        public string Cue
        {
            set
            {
                if (Box.IsHandleCreated) SendMessage(Box.Handle, EM_SETCUEBANNER, (IntPtr)1, value);
                else Box.HandleCreated += (s, e) => SendMessage(Box.Handle, EM_SETCUEBANNER, (IntPtr)1, value);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            var padX = Theme.S(12);
            if (Lines > 1) Box.SetBounds(padX, Theme.S(8), Width - padX * 2 + Theme.S(6), Height - Theme.S(16));
            else Box.SetBounds(padX, (Height - Box.PreferredHeight) / 2, Width - padX * 2, Box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Corner, Theme.Surface2, Box.Focused ? Theme.Accent : Theme.BorderStrong);
        }
    }

    /// <summary>A thin line between parts of a card.</summary>
    internal sealed class Divider : Control, IMeasure
    {
        public Divider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        public int HeightFor(int width) => Theme.S(9);

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, 0, Height / 2, Width, Height / 2);
        }
    }

    /// <summary>A small label and a big value (like a dashboard reading).</summary>
    internal sealed class Stat : Control, IMeasure
    {
        private string _value = "—";

        public Stat(string label)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = label;
        }

        public Color ValueColor { get; set; } = Theme.Text;

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
            }
        }

        public int HeightFor(int width) => Theme.S(58);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            TextRenderer.DrawText(g, Text, Theme.Body(8.5f), new Point(0, 0), Theme.Muted, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, _value, Theme.Display(18f), new Rectangle(0, Theme.S(18), Width, Height - Theme.S(18)), ValueColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A list drawn in the app's look (one line and a smaller second line per item).</summary>
    internal sealed class FlatList : ListBox, IOwnBackground
    {
        public FlatList()
        {
            // Without it the Format event is not used and items show their type's name.
            FormattingEnabled = true;
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Surface2;
            ForeColor = Theme.Text;
            IntegralHeight = false;
            ItemHeight = Theme.S(34);
            Font = Theme.Body(9.75f);
            Theme.DarkScroll(this);
        }

        /// <summary>The second, smaller line of an item (optional).</summary>
        public Func<object, string?>? Detail { get; set; }

        /// <summary>Items drawn with a lime mark (for example cars with notes).</summary>
        public Func<object, bool>? Marked { get; set; }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var item = Items[e.Index];
            var selected = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            using (var b = new SolidBrush(selected ? Theme.Raised : BackColor)) g.FillRectangle(b, e.Bounds);
            if (selected)
                using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, e.Bounds.Left, e.Bounds.Top + Theme.S(6), Theme.S(3), e.Bounds.Height - Theme.S(12));
            var x = e.Bounds.Left + Theme.S(14);
            var detail = Detail?.Invoke(item);
            var mark = Marked?.Invoke(item) == true;
            var textRect = new Rectangle(x, e.Bounds.Top, e.Bounds.Width - x - Theme.S(28), detail == null ? e.Bounds.Height : e.Bounds.Height / 2 + Theme.S(4));
            TextRenderer.DrawText(g, GetItemText(item), Font, textRect, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | (detail == null ? 0 : TextFormatFlags.Bottom));
            if (detail != null)
                TextRenderer.DrawText(g, detail, Theme.Body(8.25f), new Rectangle(x, e.Bounds.Top + e.Bounds.Height / 2 + Theme.S(2), textRect.Width, e.Bounds.Height / 2), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (mark)
                TextRenderer.DrawText(g, Theme.Glyph.Note, Theme.Icon(9f), new Rectangle(e.Bounds.Right - Theme.S(26), e.Bounds.Top, Theme.S(20), e.Bounds.Height), Theme.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }
    }
}
