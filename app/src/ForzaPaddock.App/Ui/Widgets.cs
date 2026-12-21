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
                var around = new Stack<Control>();
                for (var c = parent; c != null; c = c.Parent)
                {
                    if (!(c is Page page))
                    {
                        around.Push(c);
                        continue;
                    }
                    page.PerformLayout();
                    page.Content.PerformLayout();
                    // From the page down: a row that keeps its height (a taller neighbour) is not laid out by the above,
                    // and left what grew inside it as low as before (the preset's name beside the big number, 2026-12-19).
                    foreach (var inner in around) inner.PerformLayout();
                    break;
                }
            }
            parent.PerformLayout();
        }
    }

    /// <summary>A control that keeps a colour of its own beside its text's, replaced when the player picks another (<see cref="Theme.Recolour"/>).</summary>
    internal interface IRecolour
    {
        void Recolour(Func<Color, Color> to);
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

    /// <summary>A control that can be drawn narrower than it likes to be: a row too full for the window squeezes these first.</summary>
    internal interface ISqueeze
    {
        int TightestWidth { get; }
    }

    /// <summary>The keys and the screen reader's part shared by the app's own widgets (2026-12-19).</summary>
    internal static class Keyboard
    {
        /// <summary>Space or Enter: what a click does.</summary>
        public static bool Presses(KeyEventArgs e)
        {
            if (e.Modifiers != Keys.None || (e.KeyCode != Keys.Space && e.KeyCode != Keys.Enter)) return false;
            e.Handled = true;
            e.SuppressKeyPress = true;
            return true;
        }

        /// <summary>-1 for left or up, 1 for right or down, 0 for any other key.</summary>
        public static int Arrow(KeyEventArgs e)
        {
            if (e.Modifiers != Keys.None) return 0;
            var way = e.KeyCode == Keys.Left || e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Right || e.KeyCode == Keys.Down ? 1 : 0;
            if (way == 0) return 0;
            e.Handled = true;
            e.SuppressKeyPress = true;
            return way;
        }

        public static bool IsArrow(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down;
        }
    }

    /// <summary>A widget's on or off, or its value, told to the screen reader beside its name.</summary>
    internal sealed class StateAccessible : Control.ControlAccessibleObject
    {
        private readonly Func<AccessibleStates> _state;
        private readonly Func<string?>? _value;

        public StateAccessible(Control owner, Func<AccessibleStates> state, Func<string?>? value = null) : base(owner)
        {
            _state = state;
            _value = value;
        }

        public override AccessibleStates State => base.State | _state();

        public override string? Value
        {
            get => _value?.Invoke() ?? base.Value;
            set => base.Value = value;
        }
    }

    /// <summary>Double-buffered panel painted by the app, on the colour of what is behind it.</summary>
    internal class Surface : Panel
    {
        public Surface()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        /// <summary>The card's gradient, or the flat colour of what is behind (<see cref="CardGround"/>).</summary>
        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);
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

        /// <summary>The items showing, in order (a page numbers its cards by them).</summary>
        public IEnumerable<Control> Shown => _items.Where(c => !_hidden.Contains(c));

        /// <summary>
        /// The last item sits at the bottom when the stack is taller than its items (a card beside a taller one: the demo's
        /// buttons line up at the cards' feet).
        /// </summary>
        public bool PinLast { get; set; }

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

        // Filled before it is put on a card: what is in it takes the card's ground then.
        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            foreach (var c in _items)
                if (!(c is IOwnBackground)) c.BackColor = Fill;
        }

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
            var last = PinLast ? _items.FindLast(c => !_hidden.Contains(c)) : null;
            var moved = false;
            foreach (var c in _items)
            {
                if (_hidden.Contains(c)) continue;
                var h = Sizing.HeightFor(c, inner);
                if (c == last) y = Math.Max(y, ClientSize.Height - Padding.Bottom - h);
                moved |= c.Top != y || c.Height != h || c.Width != inner;
                c.SetBounds(Padding.Left, y, inner, h);
                // In the middle of the gap between two options.
                if (h > 0 && previous is IRuled a && a.Ruled && c is IRuled b && b.Ruled) rules.Add(y - (Gap + 1) / 2);
                if (h > 0) previous = c;
                y += h + Gap;
            }
            // The cards' shadows are the stack's to draw: they go with the cards.
            if (moved && Theme.OnPage(BackColor)) Invalidate();
            if (rules.SequenceEqual(_rules)) return;
            _rules = rules;
            Invalidate();
        }

        protected void PaintRules(Graphics g)
        {
            using (var b = new SolidBrush(Theme.HairlineOn(Fill)))
                foreach (var y in _rules) g.FillRectangle(b, Padding.Left, y, ClientSize.Width - Padding.Horizontal, Math.Max(1, Theme.S(1)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CardGround.Shadows(e.Graphics, this);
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
            _ = new SlimScroll(this, Content);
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
            NumberCards();
            base.OnLayout(levent);
        }

        /// <summary>
        /// Pins a part over the page, which scrolls under it (the speedometer's stage, 2026-12-20): it sits beside the page,
        /// docked at the top, and shows and goes with it.
        /// </summary>
        /// <param name="height">How tall it is in the room the page and it share.</param>
        protected void Pin(Control head, Func<Size, int> height)
        {
            head.Dock = DockStyle.Top;
            head.BackColor = BackColor;
            head.Visible = false;
            void Fit()
            {
                if (head.IsDisposed || head.Parent == null) return;
                var h = Math.Max(1, height(head.Parent.ClientSize));
                if (head.Height != h) head.Height = h;
            }
            EventHandler fit = (s, e) => Fit();
            Control? watched = null;
            ParentChanged += (s, e) =>
            {
                if (watched != null) watched.SizeChanged -= fit;
                watched = Parent;
                if (head.IsDisposed) return;
                // After the page in the list, so it is docked before it and the page takes what is left.
                head.Parent = Parent;
                if (watched != null) watched.SizeChanged += fit;
                Fit();
            };
            VisibleChanged += (s, e) =>
            {
                if (head.IsDisposed || Disposing) return;
                Fit();
                head.Visible = Visible;
            };
            Disposed += (s, e) => head.Dispose();
        }

        /// <summary>
        /// Numbers the page's cards in the order they show ("01", "02"…, the demo's labels): those with an eyebrow whose
        /// <see cref="Card.Number"/> was left to the page. A card hidden or shown moves the numbers after it.
        /// </summary>
        public void NumberCards()
        {
            var n = 0;
            Number(Content.Shown, ref n);
        }

        private static void Number(IEnumerable<Control> items, ref int n)
        {
            foreach (var c in items)
            {
                if (c is Card card) card.Count(ref n);
                else if (c is Stack stack) Number(stack.Shown, ref n);
                else if (c is Columns columns) Number(columns.Items, ref n);
                else if (c is CardGrid grid) Number(grid.Items, ref n);
            }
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
    /// The scroll bar of a page or of an editor's pane, a thin line on what is behind it: Windows draws its own on a strip of
    /// nearly black or of white, which stands out on the sand, on the black and on the cards. It sits over Windows' one, which
    /// goes on doing the work, and answers the mouse in its place.
    /// </summary>
    internal sealed class SlimScroll : Control
    {
        private readonly ScrollableControl _page;
        /// <summary>Where in the thumb the mouse took it; -1 when it did not.</summary>
        private int _held = -1;
        private bool _hover;

        /// <param name="page">What scrolls.</param>
        /// <param name="content">What moves in it.</param>
        public SlimScroll(ScrollableControl page, Control content)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.ScrollBar;
            BackColor = page.BackColor;
            Visible = false;
            _page = page;
            page.ParentChanged += (s, e) =>
            {
                if (IsDisposed || Disposing) return;
                Parent = page.Parent;
                Follow();
            };
            page.SizeChanged += (s, e) => Follow();
            page.LocationChanged += (s, e) => Follow();
            page.VisibleChanged += (s, e) => Follow();
            page.BackColorChanged += (s, e) => BackColor = page.BackColor;
            content.LocationChanged += (s, e) => Invalidate();
            content.SizeChanged += (s, e) => Follow();
            page.Disposed += (s, e) => Dispose();
        }

        private int Room => Math.Max(1, _page.ClientSize.Height);

        private int Furthest => Math.Max(0, _page.DisplayRectangle.Height - Room);

        private void Follow()
        {
            if (IsDisposed || Disposing || Parent == null) return;
            var width = SystemInformation.VerticalScrollBarWidth;
            SetBounds(_page.Right - width, _page.Top, width, _page.Height);
            var shown = _page.Visible && Furthest > 0;
            if (shown != Visible) Visible = shown;
            if (shown && Parent.Controls.GetChildIndex(this) > Parent.Controls.GetChildIndex(_page)) BringToFront();
            Invalidate();
        }

        private Rectangle Thumb
        {
            get
            {
                var track = Height - Theme.S(8);
                var height = Math.Max(Theme.S(32), (int)((long)track * Room / Math.Max(1, Room + Furthest)));
                return new Rectangle(0, Theme.S(4) + (int)((long)(track - height) * -_page.AutoScrollPosition.Y / Math.Max(1, Furthest)), Width, height);
            }
        }

        private void GoTo(int y) => _page.AutoScrollPosition = new Point(0, Math.Max(0, Math.Min(Furthest, y)));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var thumb = Thumb;
            if (thumb.Contains(e.Location)) _held = e.Y - thumb.Top;
            else GoTo(-_page.AutoScrollPosition.Y + (e.Y < thumb.Top ? -Room : Room) * 9 / 10);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_hover)
            {
                _hover = true;
                Invalidate();
            }
            if (_held < 0) return;
            var free = Math.Max(1, Height - Theme.S(8) - Thumb.Height);
            GoTo((int)((long)(e.Y - _held - Theme.S(4)) * Furthest / free));
        }

        /// <summary>The wheel over the bar scrolls as over the page.</summary>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            GoTo(-_page.AutoScrollPosition.Y - e.Delta);
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _held = -1;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            CardGround.Paint(e.Graphics, this);
            Theme.Smooth(e.Graphics);
            var wide = _hover || _held >= 0;
            var w = Theme.Sf(wide ? 7 : 3);
            var r = Thumb;
            Theme.Fill(e.Graphics, new RectangleF((Width - w) / 2f, r.Top, w, r.Height), w / 2f, Theme.On(BackColor, wide ? Theme.Text : Theme.Muted));
        }
    }

    /// <summary>
    /// A black rounded card (the demo of 2026-12-19): a small numbered label ("02 OVERLAYS"), a title and a line of
    /// description on top, each of them optional, then its content. The number comes from the page (<see cref="Page.NumberCards"/>)
    /// unless <see cref="Number"/> gives one; <see cref="Highlight"/> lights the card's edge in the accent.
    /// </summary>
    internal sealed class Card : Stack
    {
        /// <summary>The page counts this card: its place among the cards showing.</summary>
        public const int AutoNumber = -1;

        private int _counted;
        private bool _highlight;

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

        /// <summary>The label's name, written in capitals after the number ("" = no label, and the card is not counted).</summary>
        public string Eyebrow { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";

        /// <summary>The number before the label: counted by the page (<see cref="AutoNumber"/>, the default), one of its own, or 0 for none.</summary>
        public int Number { get; set; } = AutoNumber;

        /// <summary>The accent on the card's edge and beside its label, for the card that matters most on a page.</summary>
        public bool Highlight
        {
            get => _highlight;
            set
            {
                if (_highlight == value) return;
                _highlight = value;
                Invalidate();
            }
        }

        /// <summary>The room between the label, title and description and what is under them.</summary>
        public int HeadGap { get; set; } = Theme.S(14);

        private Action<string>? _labelWriter;

        /// <summary>
        /// A card of one line (the Home's car, 2026-12-19): the card is counted as the others, and writes its label ("04 CARRO
        /// RECONHECIDO") where <paramref name="write"/> puts it, among what is in the line.
        /// </summary>
        public void WriteLabel(Action<string> write)
        {
            _labelWriter = write;
            write(Label);
            PerformLayout();
        }

        private bool LabelShown => Eyebrow.Length > 0 && _labelWriter == null;

        private Control? _corner;

        /// <summary>Puts a small part at the label's right, in the card's corner (a state pill, a small button): it takes no line of its own.</summary>
        public T AddCorner<T>(T control) where T : Control, IMeasureWidth
        {
            _corner = control;
            control.BackColor = Fill;
            Controls.Add(control);
            PerformLayout();
            return control;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_corner == null || ClientSize.Width <= 0) return;
            var room = ClientSize.Width - Padding.Horizontal - Track.WidthOf(Label, Theme.Eyebrow, Track.Normal) - Theme.S(8);
            var w = Math.Max(0, Math.Min(Sizing.WidthOf(_corner), room));
            var h = Sizing.HeightFor(_corner, w);
            // A button keeps free room at its right and bottom: its edge lines up with the pills' all the same.
            var free = _corner is PillButton ? Theme.ButtonShadow : 0;
            _corner.SetBounds(ClientSize.Width - Padding.Right - w + free, Padding.Top + Theme.S(7) - (h - free) / 2, w, h);
        }

        /// <summary>The page counts its cards (<see cref="Page.NumberCards"/>).</summary>
        public void Count(ref int n)
        {
            if (Number != AutoNumber || Eyebrow.Length == 0) return;
            if (_counted == ++n) return;
            _counted = n;
            _labelWriter?.Invoke(Label);
            Invalidate(new Rectangle(0, 0, Width, Padding.Top + LabelHeight));
        }

        /// <summary>The label as written: "02 OVERLAYS".</summary>
        public string Label
        {
            get
            {
                var n = Number == AutoNumber ? _counted : Number;
                var name = Eyebrow.ToUpper(T.Culture);
                return n > 0 ? n.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + " " + name : name;
            }
        }

        protected override Color Fill => Theme.Surface;

        private static int LabelHeight => Theme.S(18);

        private int TitleHeight(int width) => Title.Length == 0 ? 0 : TextRenderer.MeasureText(Title, Theme.Display(15f), new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;

        private int DescriptionHeight(int width) => Description.Length == 0 ? 0 : TextRenderer.MeasureText(Description, Theme.Body(9f), new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;

        protected override int HeaderHeight(int width)
        {
            var h = 0;
            if (LabelShown) h += LabelHeight;
            h += TitleHeight(width);
            if (Description.Length > 0) h += Theme.S(2) + DescriptionHeight(width);
            return h == 0 ? 0 : h + HeadGap;
        }

        public void Refresh(string? title = null, string? description = null)
        {
            if (title != null) Title = title;
            if (description != null) Description = description;
            Sizing.Relayout(this);
            PerformLayout();
            Invalidate();
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            CardGround.Watch(e.Control);
        }

        private int _groundHeight;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            // Another height is another gradient: what is inside draws its slice again.
            if (Height == _groundHeight) return;
            _groundHeight = Height;
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // OnPaint draws all of it.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Card(g, new Rectangle(0, 0, Width - Theme.CardShadow, Height - Theme.CardShadow), Parent?.BackColor ?? Theme.Bg, Highlight);
            var x = Padding.Left;
            var y = Padding.Top;
            var width = Width - Padding.Horizontal;
            if (LabelShown)
            {
                var label = Label;
                var room = width - (Highlight ? Theme.S(22) : 0);
                Track.Draw(g, label, Theme.Eyebrow, new Rectangle(x, y, room, LabelHeight), Theme.Muted, Track.Normal, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (Highlight)
                {
                    var d = Theme.Sf(7);
                    var at = new RectangleF(x + Math.Min(room, Track.WidthOf(label, Theme.Eyebrow, Track.Normal)) + Theme.Sf(11), y + Track.Measure(label, Theme.Eyebrow, Track.Normal).Height / 2f - d / 2f, d, d);
                    Theme.GlowDot(g, new PointF(at.Left + d / 2f, at.Top + d / 2f), d / 2f, Theme.Accent);
                    Theme.FillAccent(g, at, d / 2f);
                }
                y += LabelHeight;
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

        /// <summary>Its items at the top of their line and not centred (a number beside a text of two lines).</summary>
        public bool FromTop { get; set; }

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

        /// <summary>As wide as what is in it, on one line.</summary>
        public int NaturalWidth => _items.Sum(i => Sizing.WidthOf(i.control)) + Gap * Math.Max(0, _items.Count - 1);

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
            var widths = _items.Select(i => i.fill ? (fills == 0 ? 0 : rest / fills) : Sizing.WidthOf(i.control)).ToArray();
            if (fixedWidth <= width || (Wrap && fills == 0)) return widths;
            // Too full: what can be narrower gives in, each by its share, so the last button stays in the card.
            var give = new int[widths.Length];
            for (var i = 0; i < widths.Length; i++)
                if (!_items[i].fill && (_items[i].control.Visible || !IsHandleCreated) && _items[i].control is ISqueeze s) give[i] = Math.Max(0, widths[i] - s.TightestWidth);
            var room = give.Sum();
            if (room == 0) return widths;
            var share = Math.Min(1f, (fixedWidth - width) / (float)room);
            for (var i = 0; i < widths.Length; i++) widths[i] -= (int)Math.Ceiling(give[i] * share);
            return widths;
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
                    c.SetBounds(x, top + (FromTop ? 0 : (lineHeight - h) / 2), widths[i], h);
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

        /// <summary>The columns, left to right.</summary>
        public IReadOnlyList<Control> Items => _items;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CardGround.Shadows(e.Graphics, this);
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
            // Only to read: Tab does not stop here (it did, with nothing to show for it, until 2026-12-19).
            SetStyle(ControlStyles.Selectable, false);
            Text = text;
            Font = font ?? Theme.Body();
            ForeColor = color ?? Theme.Text;
        }

        /// <summary>One line, cut with "…" (for lists).</summary>
        public bool SingleLine { get; set; }

        /// <summary>The mouse on a line cut with "…" shows the whole of it in a note.</summary>
        public bool TipWhenCut { get; set; }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (TipWhenCut && SingleLine && PreferredWidth > Width + 1) HelpTip.Show(this, ClientRectangle, Text);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (TipWhenCut) HelpTip.Hide(this);
        }

        private TextFormatFlags Flags => SingleLine
            ? TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding
            : TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;

        /// <summary>The labels' font is written with air between the letters (<see cref="Track"/>); the rest as Windows spaces it.</summary>
        private bool Label => ReferenceEquals(Font, Theme.Eyebrow);

        public int PreferredWidth => Label
            ? Track.WidthOf(Text.Length == 0 ? " " : Text, Font, Track.Normal) + 1
            : TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 1;

        public int HeightFor(int width) => Text.Length == 0 ? 0
            : Label ? Track.Measure(Text, Font, Track.Normal, SingleLine ? 0 : Math.Max(1, width)).Height
            : TextRenderer.MeasureText(Text, Font, new Size(Math.Max(1, width), int.MaxValue), Flags).Height;

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Sizing.Relayout(this);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            // On the page (a light one too) a card's colours become the page's, and no text goes under 4.5:1.
            var colour = Theme.On(BackColor, ForeColor);
            if (Label) Track.Draw(e.Graphics, Text, Font, ClientRectangle, colour, Track.Normal, Flags);
            else TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, colour, Flags);
        }
    }

    internal enum PillKind
    {
        Primary,
        Secondary,
        Ghost,
        Danger,
    }

    /// <summary>
    /// A button as a pill (the demo of 2026-12-19): solid and light when it is the main action, with its icon on a disc of the
    /// player's accent; outlined otherwise. The text is written in small capitals, spaced, and keeps its own case for the
    /// screen reader. In a row too full for the window it gets narrower before anything is cut (<see cref="ISqueeze"/>).
    /// </summary>
    internal sealed class PillButton : Control, IMeasure, IMeasureWidth, ISqueeze
    {
        private bool _hover;
        private bool _down;

        public PillButton(string text, PillKind kind = PillKind.Secondary, string? glyph = null, EventHandler? click = null)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.PushButton;
            Text = text;
            Kind = kind;
            Glyph = glyph;
            Cursor = Cursors.Hand;
            if (click != null) Click += click;
        }

        public PillKind Kind { get; set; }

        public string? Glyph { get; set; }

        private string Shown => Text.ToUpper(T.Culture);

        /// <summary>What is not the text: the ends of the pill, the icon and the shadow's room.</summary>
        private int Around => (Glyph != null ? Theme.S(52) : Theme.S(30)) + Theme.ButtonShadow;

        // An icon with no text (the header's "Back the project" in a narrow window): a round button.
        public int PreferredWidth => Text.Length == 0 && Glyph != null ? Theme.S(40) + Theme.ButtonShadow
            : Track.WidthOf(Shown, Theme.Mono(), Track.Normal) + Around;

        public int TightestWidth => Text.Length == 0 ? PreferredWidth : Track.Tightest(Shown) + Around - Theme.S(8);

        /// <summary>As low as a state pill, for a card's corner (<see cref="Card.AddCorner"/>).</summary>
        public bool Small { get; set; }

        // Every button keeps the room the shadow had, so rows keep their heights.
        public int HeightFor(int width) => Theme.S(Small ? 30 : 36) + Theme.ButtonShadow;

        public void Set(string text, PillKind? kind = null, string? glyph = null)
        {
            // Pages say this at every tick: nothing new, nothing drawn.
            if (Text == text && (kind ?? Kind) == Kind && (glyph ?? Glyph) == Glyph) return;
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

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && Enabled && Keyboard.Presses(e)) OnClick(EventArgs.Empty);
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var line = Theme.LineOn(BackColor);
            var soft = Theme.SoftOn(BackColor);
            Color? fill = _hover || _down ? soft : (Color?)null;
            var border = _hover ? Theme.On(BackColor, Theme.Muted) : line;
            var text = Theme.On(BackColor, Theme.Text);
            switch (Kind)
            {
                case PillKind.Primary:
                    fill = _down ? Theme.Mix(Theme.Light, Color.Black, 0.18f) : _hover ? Color.White : Theme.Light;
                    border = fill.Value;
                    text = Theme.OnLight;
                    break;
                case PillKind.Danger:
                    fill = _hover ? Color.FromArgb(0x3a, 0x1d, 0x1d) : (Color?)null;
                    text = _hover ? Theme.Bad : Theme.On(BackColor, Theme.Bad);
                    border = _hover ? Theme.Bad : Theme.Mix(BackColor, text, 0.45f);
                    break;
                case PillKind.Ghost:
                    border = _hover ? border : Theme.OnPage(BackColor) ? line : Theme.Border;
                    break;
            }
            if (!Enabled)
            {
                fill = null;
                text = Theme.Mix(BackColor, Theme.On(BackColor, Theme.Faint), 0.75f);
                border = Theme.HairlineOn(BackColor);
            }
            var s = Theme.ButtonShadow;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f - s, Height - 1f - s);
            if (fill.HasValue) Theme.Fill(g, r, Theme.PillCorner, fill.Value, border);
            else Theme.Line(g, r, Theme.PillCorner, border);
            var box = Rectangle.Round(r);
            if (Focused && ShowFocusCues)
                Theme.Line(g, RectangleF.Inflate(r, -Theme.Sf(3), -Theme.Sf(3)), Theme.PillCorner, Kind == PillKind.Primary && Enabled ? Theme.OnLight : Theme.On(BackColor, Theme.Accent), 2f);
            if (Text.Length == 0)
            {
                if (Glyph != null)
                    TextRenderer.DrawText(g, Glyph, Theme.Icon(10.5f), box, text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                return;
            }
            var shown = Shown;
            var icon = Glyph != null ? Theme.S(24) : 0;
            var most = box.Width - icon - Theme.S(Width < PreferredWidth ? 16 : 22);
            var wide = Math.Min(most, Track.WidthOf(shown, Theme.Mono(), Track.Normal));
            var x = box.Left + (box.Width - wide - icon) / 2;
            if (Glyph != null)
            {
                var at = new Rectangle(x - Theme.S(3), box.Top, Theme.S(20), box.Height);
                if (Kind == PillKind.Primary && Enabled)
                {
                    // The player's accent on the light pill: the icon's disc.
                    var d = Theme.Sf(22);
                    var disc = new RectangleF(at.Left + (at.Width - d) / 2f - Theme.Sf(2), box.Top + (box.Height - d) / 2f, d, d);
                    Theme.FillAccent(g, disc, d / 2f);
                    TextRenderer.DrawText(g, Glyph, Theme.Icon(8f), Rectangle.Round(disc), Theme.OnAccent, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                }
                else TextRenderer.DrawText(g, Glyph, Theme.Icon(10f), at, text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                x += icon;
            }
            Track.Fit(g, shown, new Rectangle(x, box.Top, Math.Max(wide, most) + 2, box.Height), text, TextFormatFlags.Left);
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
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.CheckButton;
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
                AccessibleDescription = _help.Text;
                Invalidate();
            }
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => _checked ? AccessibleStates.Checked : AccessibleStates.None);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && Enabled && Keyboard.Presses(e)) Checked = !Checked;
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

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

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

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
            var tw = TextWidth(Width);
            var titleHeight = TextRenderer.MeasureText(Text, Theme.BodySemibold(), new Size(tw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            var y = (Height - titleHeight) / 2;
            TextRenderer.DrawText(g, Text, Theme.BodySemibold(), new Rectangle(0, y, tw, titleHeight), Theme.On(BackColor, Theme.Text), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            // The "i" after the last line of the name.
            var lastLine = titleHeight > TextRenderer.MeasureText("Ag", Theme.BodySemibold(), Size.Empty, TextFormatFlags.NoPadding).Height * 1.5 ? tw : Math.Min(tw, TextRenderer.MeasureText(g, Text, Theme.BodySemibold(), Size.Empty, TextFormatFlags.NoPadding).Width);
            _help.Paint(g, lastLine + Theme.S(8), y, titleHeight);
            Switch(g, new RectangleF(Width - SwitchWidth, (Height - Theme.S(22)) / 2f, SwitchWidth, Theme.S(22)), _checked, _hover, BackColor);
            if (Focused && ShowFocusCues)
                Theme.FocusRing(g, new RectangleF(Width - SwitchWidth + 1f, (Height - Theme.S(22)) / 2f + 1f, SwitchWidth - 2f, Theme.S(22) - 2f), Theme.PillCorner, BackColor);
        }

        /// <summary>The demo's switch: a thin outline with a dot in it, at the left and grey when off, at the right and in the accent when on.</summary>
        public static void Switch(Graphics g, RectangleF track, bool on, bool hover, Color back)
        {
            var r = new RectangleF(track.Left + 0.5f, track.Top + 0.5f, track.Width - 1f, track.Height - 1f);
            if (hover) Theme.Fill(g, r, Theme.PillCorner, Theme.SoftOn(back));
            Theme.Line(g, r, Theme.PillCorner, on ? Theme.On(back, Theme.Faint) : Theme.LineOn(back));
            var knob = Theme.Sf(14);
            var inset = (track.Height - knob) / 2f;
            var dot = new RectangleF(on ? track.Right - knob - inset : track.Left + inset, track.Top + inset, knob, knob);
            if (on && Theme.OnPage(back) && Theme.LightGround) Theme.Fill(g, dot, knob / 2f, Theme.Ink);
            else if (on) Theme.FillAccent(g, dot, knob / 2f);
            else Theme.Fill(g, dot, knob / 2f, Theme.Mix(back, Theme.On(back, Theme.Faint), 0.8f));
        }
    }

    /// <summary>
    /// An outlined pill with a dot and a few words in capitals: what the app is receiving, on top of the window, and any
    /// state in a card ("Recebendo", "Em uso"). The dot is grey while nothing happens; the words always say it too.
    /// </summary>
    internal sealed class StatusPill : Control, IMeasure, IMeasureWidth, ISqueeze, IRecolour
    {
        private Color _dot = Theme.Faint;

        public void Recolour(Func<Color, Color> to) => _dot = to(_dot);

        public StatusPill(string text = "", Color? dot = null)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.StaticText;
            Text = text;
            if (dot.HasValue) _dot = dot.Value;
            Height = Theme.S(30);
        }

        /// <summary>Wider than it needs (in a stack): the pill sits in the middle, or at the left.</summary>
        public bool AlignLeft { get; set; }

        private string Shown => Text.ToUpper(T.Culture);

        public int PreferredWidth => Track.WidthOf(Shown, Theme.Mono(), Track.Normal) + Theme.S(45);

        public int TightestWidth => Track.Tightest(Shown) + Theme.S(43);

        public int HeightFor(int width) => Theme.S(30);

        public void Set(string text, Color dot)
        {
            if (Text == text && _dot == dot) return;
            Text = text;
            _dot = dot;
            Parent?.PerformLayout();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var w = Math.Min(Width, PreferredWidth);
            var r = new RectangleF((AlignLeft ? 0 : (Width - w) / 2) + 0.5f, 0.5f, w - 1f, Height - 1f);
            Theme.Line(g, r, Theme.PillCorner, Theme.LineOn(BackColor));
            var d = Theme.Sf(8);
            var centre = new PointF(r.Left + Theme.S(13) + d / 2f, Height / 2f);
            // On the sand the live dot is the ink's, as in the demo: no bright colour shows there.
            var dot = Theme.OnPage(BackColor) && Theme.LightGround ? Theme.On(BackColor, _dot) : _dot;
            // Live (receiving, or the demo): the dot glows, if the player keeps the glow on.
            if (_dot == Theme.Ok || _dot == Theme.Accent) Theme.GlowDot(g, centre, d / 2f, dot);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, centre.X - d / 2f, centre.Y - d / 2f, d, d);
            Track.Fit(g, Shown, new Rectangle((int)r.Left + Theme.S(32), 0, (int)r.Width - Theme.S(41), Height), Theme.On(BackColor, Theme.Text), TextFormatFlags.Left);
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
                BackColor = Theme.Well,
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
            Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.FieldCorner, Theme.Well, Box.Focused ? Theme.AccentText : Theme.BorderStrong);
        }
    }

    /// <summary>A thin line between parts of a card.</summary>
    internal sealed class Divider : Control, IMeasure
    {
        public Divider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        public int HeightFor(int width) => Theme.S(9);

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var p = new Pen(Theme.HairlineOn(BackColor))) e.Graphics.DrawLine(p, 0, Height / 2, Width, Height / 2);
        }
    }

    /// <summary>A small label and a big value (like a dashboard reading).</summary>
    internal sealed class Stat : Control, IMeasure, IRecolour
    {
        private string _value = "—";

        public void Recolour(Func<Color, Color> to) => ValueColor = to(ValueColor);

        public Stat(string label)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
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

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Track.Fit(g, Text.ToUpper(T.Culture), new Rectangle(0, 0, Width, Theme.S(18)), Theme.On(BackColor, Theme.Muted), TextFormatFlags.Left);
            TextRenderer.DrawText(g, _value, Theme.Display(18f), new Rectangle(0, Theme.S(18), Width, Height - Theme.S(18)), Theme.On(BackColor, ValueColor), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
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
            BackColor = Theme.Well;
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
            CardGround.Flat(g, e.Bounds, BackColor);
            if (selected)
            {
                Theme.Smooth(g);
                Theme.Fill(g, new RectangleF(e.Bounds.Left + 1f, e.Bounds.Top + 1f, e.Bounds.Width - 2f, e.Bounds.Height - 2f), Theme.Corner + Theme.Sf(2), Theme.Raised);
                Theme.FillAccent(g, new RectangleF(e.Bounds.Left + Theme.S(4), e.Bounds.Top + e.Bounds.Height / 2f - Theme.Sf(8), Theme.Sf(3), Theme.Sf(16)), Theme.Sf(1.5f), vertical: true);
            }
            var x = e.Bounds.Left + Theme.S(14);
            var detail = Detail?.Invoke(item);
            var mark = Marked?.Invoke(item) == true;
            var textRect = new Rectangle(x, e.Bounds.Top, e.Bounds.Width - x - Theme.S(28), detail == null ? e.Bounds.Height : e.Bounds.Height / 2 + Theme.S(4));
            TextRenderer.DrawText(g, GetItemText(item), Font, textRect, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | (detail == null ? 0 : TextFormatFlags.Bottom));
            if (detail != null)
                TextRenderer.DrawText(g, detail, Theme.Body(8.25f), new Rectangle(x, e.Bounds.Top + e.Bounds.Height / 2 + Theme.S(2), textRect.Width, e.Bounds.Height / 2), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (mark)
                TextRenderer.DrawText(g, Theme.Glyph.Note, Theme.Icon(9f), new Rectangle(e.Bounds.Right - Theme.S(26), e.Bounds.Top, Theme.S(20), e.Bounds.Height), Theme.AccentText, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }
    }
}
