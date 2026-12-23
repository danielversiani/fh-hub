using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Finds a setting anywhere in the window (item A6 of the UX pass, 2026-12-18): the app has nine parts, over
    /// thirty tabs and some two thousand texts, and nothing said where an option was. Ctrl+F, or the magnifier in
    /// the header, opens this box over the page; typing filters every row of every page (the rows' names and their
    /// "i" notes, the cards' titles and descriptions, the section titles of the editors) without regard to accents
    /// or case, in the app's language; Enter or a click opens the tab, scrolls to the row and lights it for two
    /// seconds. The index is read from the pages as they are each time the box opens (a few thousand controls, a
    /// moment), so rows a page made since are found and nothing goes stale when the window is built again
    /// (MainForm.RebuildUi, which makes a new box too).
    /// </summary>
    internal sealed class SettingsSearch : Surface
    {
        /// <summary>How many results the list shows at most; the hint says when there are more.</summary>
        private const int MaxShown = 40;

        /// <summary>How long the row found stays lit.</summary>
        private const double LightMs = 2000;

        private readonly Func<IEnumerable<(string section, string tabKey, string tab, Page page)>> _tabs;
        private readonly Action<string> _go;
        private readonly Field _field = new Field();
        private readonly TextBlock _hint = new TextBlock("", Theme.Body(8.25f), Theme.Muted) { SingleLine = true };
        private readonly FlatList _list = new FlatList();
        private readonly Timer _pulse = new Timer { Interval = 40 };
        private List<Entry> _index = new List<Entry>();
        private List<Entry> _shown = new List<Entry>();
        private Control? _parentHooked;
        private bool _open;
        private int _top;
        // The row lit now: what it looked like before, and when the light started.
        private Control? _lit;
        private Color _litColour;
        private bool _litHighlight;
        private DateTime _litSince;

        /// <param name="tabs">Every tab of the window: its part's name, its key and name, and its page.</param>
        /// <param name="go">Shows a tab by its key (MainForm.Go).</param>
        public SettingsSearch(Func<IEnumerable<(string section, string tabKey, string tab, Page page)>> tabs, Action<string> go)
        {
            _tabs = tabs;
            _go = go;
            Visible = false;
            BackColor = Theme.Surface;
            _field.BackColor = Theme.Surface;
            _field.Cue = T.Get("search.placeholder");
            _field.Box.AccessibleName = T.Get("search.placeholder");
            _hint.BackColor = Theme.Surface;
            _list.Detail = item => (item as Entry)?.Detail;
            _list.AccessibleName = T.Get("search.results");
            Controls.Add(_field);
            Controls.Add(_hint);
            Controls.Add(_list);
            _field.Box.TextChanged += (s, e) => Filter();
            _field.Box.KeyDown += BoxKeyDown;
            _list.KeyDown += ListKeyDown;
            _list.MouseClick += (s, e) =>
            {
                var i = _list.IndexFromPoint(e.Location);
                if (i >= 0 && i < _shown.Count) Activate(_shown[i]);
            };
            // The focus went elsewhere (a click on the page): the box goes.
            _field.Box.Leave += (s, e) => DismissIfLeft();
            _list.Leave += (s, e) => DismissIfLeft();
            _pulse.Tick += (s, e) => PulseTick();
        }

        /// <summary>Whether the box is on the page now.</summary>
        public bool IsOpen => _open;

        /// <summary>Opens the box under <paramref name="top"/> (the header's bottom) and puts the caret in it, reading the pages anew.</summary>
        public void Open(int top)
        {
            _top = top;
            _open = true;
            _index = Index();
            Filter();
            Visible = true;
            BringToFront();
            _field.Box.SelectAll();
            _field.Box.Focus();
        }

        /// <summary>Writes in the box as the player would (the previews).</summary>
        internal void Type(string text) => _field.Box.Text = text;

        /// <summary>Closes the box (Esc, a result chosen, the focus gone elsewhere). The text typed stays for the next time.</summary>
        public void Dismiss()
        {
            if (!_open) return;
            _open = false;
            // The focus goes to the window itself, not to whatever text box Windows would pick next on the page.
            var form = FindForm();
            if (form != null && ContainsFocus) form.ActiveControl = null;
            Visible = false;
        }

        private void DismissIfLeft()
        {
            if (!_open || !IsHandleCreated) return;
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && _open && !ContainsFocus) Dismiss();
            }));
        }

        // ---- The index ----

        /// <summary>One thing found on a page: a row, a card or a section title, and where it is.</summary>
        private sealed class Entry
        {
            public Entry(string label, string help, string place, string section, string tabKey, string tab, Control target, SectionHeader? header)
            {
                Label = label;
                TabKey = tabKey;
                Target = target;
                Header = header;
                var parts = new List<string> { section };
                if (tab != section) parts.Add(tab);
                if (place.Length > 0) parts.Add(place);
                Detail = string.Join(" › ", parts);
                LabelFolded = Fold(label);
                PathFolded = Fold(Detail);
                HelpFolded = Fold(help);
            }

            public string Label { get; }
            /// <summary>"Part › Tab › Card" (the tab left out when the part has one page).</summary>
            public string Detail { get; }
            public string TabKey { get; }
            public Control Target { get; }
            /// <summary>The section title the row is under, when it is in an editor's pane (opened to show the row).</summary>
            public SectionHeader? Header { get; }
            public string LabelFolded { get; }
            public string PathFolded { get; }
            public string HelpFolded { get; }

            public override string ToString() => Label;
        }

        private List<Entry> Index()
        {
            var entries = new List<Entry>();
            foreach (var (section, tabKey, tab, page) in _tabs())
            {
                if (page.IsDisposed) continue;
                // A section title's rows are its siblings in the stack, not its children: mapped first.
                var headers = new Dictionary<Control, SectionHeader>();
                foreach (var part in page.Beside.Prepend(page))
                {
                    CollectHeaders(part, headers);
                    Walk(part, "", headers, section, tabKey, tab, entries);
                }
            }
            return entries;
        }

        private static void CollectHeaders(Control c, Dictionary<Control, SectionHeader> map)
        {
            foreach (Control child in c.Controls)
            {
                if (child is SectionHeader header)
                    foreach (var row in header.Rows) map[row] = header;
                CollectHeaders(child, map);
            }
        }

        private static void Walk(Control c, string place, Dictionary<Control, SectionHeader> headers, string section, string tabKey, string tab, List<Entry> into)
        {
            foreach (Control child in c.Controls)
            {
                // The speedometer's settings that do not go with the design shown.
                if (child is CardColumns && c is Stack stack && !stack.Shown.Contains(child)) continue;
                var childPlace = place;
                headers.TryGetValue(child, out var header);
                if (header != null && header.Text.Length > 0) childPlace = Join(place, header.Text);
                switch (child)
                {
                    case FeelRow effect:
                        into.Add(new Entry(effect.FullName, effect.Head.Help, place, section, tabKey, tab, effect.Head, header));
                        childPlace = Join(place, effect.FullName);
                        break;
                    case Card card:
                        var title = card.Title.Length > 0 ? card.Title : card.Eyebrow;
                        if (title.Length > 0)
                        {
                            into.Add(new Entry(title, card.Description, place, section, tabKey, tab, card, header));
                            childPlace = Join(place, title);
                        }
                        break;
                    case SectionHeader section2:
                        if (section2.Text.Length > 0) into.Add(new Entry(section2.Text, "", place, section, tabKey, tab, section2, null));
                        break;
                    case EditorRow editor:
                        if (editor.Text.Length > 0) into.Add(new Entry(editor.Text, editor.Help, childPlace, section, tabKey, tab, editor, header));
                        break;
                    case Toggle toggle:
                        if (toggle.Text.Length > 0) into.Add(new Entry(toggle.Text, toggle.Description, childPlace, section, tabKey, tab, toggle, header));
                        break;
                    case Row row:
                        // A row made of parts with an "i" of its own (a label or a button, a choice, the "i").
                        var icon = row.Controls.OfType<HelpIcon>().FirstOrDefault();
                        if (icon != null)
                        {
                            // A label drawn in capitals keeps its own letters as its accessible name.
                            var block = row.Controls.OfType<TextBlock>().FirstOrDefault();
                            var label = (string.IsNullOrEmpty(block?.AccessibleName) ? block?.Text : block!.AccessibleName) ?? row.Controls.OfType<PillButton>().FirstOrDefault()?.Text ?? "";
                            if (label.Length > 0) into.Add(new Entry(label, icon.Help, childPlace, section, tabKey, tab, row, header));
                        }
                        break;
                    case Stack side when side.Tag is string name:
                        // The controller, on the vibration page.
                        childPlace = Join(place, name);
                        break;
                }
                Walk(child, childPlace, headers, section, tabKey, tab, into);
            }
        }

        private static string Join(string place, string more) => place.Length == 0 ? more : place + " › " + more;

        /// <summary>Lower case without accents, so "Opacidade" is found by "opac" and "Vibração" by "vibracao".</summary>
        private static string Fold(string s)
        {
            if (s.Length == 0) return s;
            var decomposed = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
            return sb.ToString();
        }

        /// <summary>
        /// How well an entry matches: every word typed must be in its name (0), else in where it is (1), else in its
        /// "i" note (2); -1 when a word is nowhere.
        /// </summary>
        private static int Rank(Entry e, string[] terms)
        {
            var rank = 0;
            foreach (var term in terms)
            {
                if (e.LabelFolded.IndexOf(term, StringComparison.Ordinal) >= 0) continue;
                if (e.PathFolded.IndexOf(term, StringComparison.Ordinal) >= 0)
                {
                    rank = Math.Max(rank, 1);
                    continue;
                }
                if (e.HelpFolded.IndexOf(term, StringComparison.Ordinal) >= 0)
                {
                    rank = Math.Max(rank, 2);
                    continue;
                }
                return -1;
            }
            return rank;
        }

        private void Filter()
        {
            var query = _field.Box.Text.Trim();
            var terms = Fold(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var ranked = new List<(Entry entry, int rank, int order)>();
            if (terms.Length > 0)
                for (var i = 0; i < _index.Count; i++)
                {
                    var rank = Rank(_index[i], terms);
                    if (rank >= 0) ranked.Add((_index[i], rank, i));
                }
            _shown = ranked.OrderBy(r => r.rank).ThenBy(r => r.order).Take(MaxShown).Select(r => r.entry).ToList();
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var entry in _shown) _list.Items.Add(entry);
            _list.EndUpdate();
            if (_shown.Count > 0) _list.SelectedIndex = 0;
            _hint.Text = terms.Length == 0 ? T.Get("search.start")
                : ranked.Count == 0 ? T.Format("search.empty", query)
                : ranked.Count > _shown.Count ? T.Format("search.more", _shown.Count, ranked.Count)
                : T.Get("search.hint");
            Place();
        }

        // ---- Keys and clicks ----

        private void BoxKeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Down: MoveSelection(1); break;
                case Keys.Up: MoveSelection(-1); break;
                case Keys.PageDown: MoveSelection(8); break;
                case Keys.PageUp: MoveSelection(-8); break;
                case Keys.Enter: ActivateSelected(); break;
                case Keys.Escape: Dismiss(); break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void ListKeyDown(object? sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Enter: ActivateSelected(); break;
                case Keys.Escape: Dismiss(); break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void MoveSelection(int by)
        {
            if (_shown.Count == 0) return;
            _list.SelectedIndex = Math.Max(0, Math.Min(_shown.Count - 1, _list.SelectedIndex + by));
        }

        private void ActivateSelected()
        {
            var i = _list.SelectedIndex;
            if (i < 0 && _shown.Count > 0) i = 0;
            if (i >= 0 && i < _shown.Count) Activate(_shown[i]);
        }

        /// <summary>Opens the entry's tab, scrolls to it and lights it.</summary>
        private void Activate(Entry entry)
        {
            if (entry.Target.IsDisposed)
            {
                // The pages were made again since the box opened: read them again and keep the box.
                _index = Index();
                Filter();
                return;
            }
            Dismiss();
            _go(entry.TabKey);
            (_tabs().FirstOrDefault(t => t.tabKey == entry.TabKey).page as IReveal)?.Reveal(entry.Target);
            if (entry.Header != null && !entry.Header.IsDisposed && !entry.Header.Open) entry.Header.SetOpen(true);
            // After the tab is shown and laid out, so the row has its place.
            var form = FindForm();
            if (form != null && form.IsHandleCreated) form.BeginInvoke(new Action(() => Reveal(entry.Target)));
            else Reveal(entry.Target);
        }

        /// <summary>Scrolls the page (and an editor's pane inside it) so the control is near the middle, then lights it.</summary>
        private void Reveal(Control target)
        {
            if (target.IsDisposed) return;
            // A row hidden now (its option does not apply to the choice made): its card, or the nearest part shown, stands for it.
            var shown = target;
            while (shown != null && !shown.Visible && !(shown is Page)) shown = shown.Parent;
            if (shown == null || shown.IsDisposed || shown is Page) return;
            Page? page = null;
            for (var c = shown.Parent; c != null; c = c.Parent)
            {
                if (c is Page p)
                {
                    page = p;
                    break;
                }
            }
            if (page != null)
            {
                // The panes inside the page first (an editor's options), then the page itself.
                for (var c = shown.Parent; c != null && c != page; c = c.Parent)
                    if (c is ScrollableControl pane && pane.AutoScroll) pane.ScrollControlIntoView(shown);
                var top = 0;
                for (Control? c = shown; c != null && c != page; c = c.Parent) top += c.Top;
                // The page's content sits at AutoScrollPosition.Y (negative when scrolled): the row's place in the content.
                var inContent = top - page.AutoScrollPosition.Y;
                // The floating tabs cover the page's bottom: the row goes to the middle of what is left.
                var room = page.ClientSize.Height - Theme.S(90);
                var want = inContent - Math.Max(0, (room - shown.Height) / 2);
                page.AutoScrollPosition = new Point(0, Math.Max(0, want));
            }
            Light(shown);
        }

        // ---- The light on the row found ----

        private void Light(Control c)
        {
            Unlight();
            _lit = c;
            _litSince = DateTime.UtcNow;
            if (c is Card card)
            {
                // A card paints its own fill: its accent bar on the left blinks instead.
                _litHighlight = card.Highlight;
                card.Highlight = true;
                card.Invalidate();
            }
            else
            {
                // The rows paint their BackColor: a wash of the accent that fades out.
                _litColour = c.BackColor;
                c.BackColor = Theme.Mix(_litColour, Theme.Accent, 0.22f);
            }
            _pulse.Start();
        }

        private void PulseTick()
        {
            var c = _lit;
            if (c == null || c.IsDisposed)
            {
                _pulse.Stop();
                _lit = null;
                return;
            }
            var t = (DateTime.UtcNow - _litSince).TotalMilliseconds / LightMs;
            if (t >= 1)
            {
                Unlight();
                return;
            }
            if (c is Card card)
            {
                var on = (int)(t * 6) % 2 == 0;
                if (card.Highlight != on)
                {
                    card.Highlight = on;
                    card.Invalidate();
                }
            }
            else c.BackColor = Theme.Mix(_litColour, Theme.Accent, 0.22f * (float)(1 - t));
        }

        private void Unlight()
        {
            _pulse.Stop();
            var c = _lit;
            _lit = null;
            if (c == null || c.IsDisposed) return;
            if (c is Card card)
            {
                card.Highlight = _litHighlight;
                card.Invalidate();
            }
            else c.BackColor = _litColour;
        }

        // ---- Place and look ----

        private int Pad => Theme.S(12);

        private int FieldHeight => _field.HeightFor(0);

        private int HintHeight => Theme.S(16);

        /// <summary>Centred under the header, as wide as the window allows up to 560 px, as tall as the results.</summary>
        private void Place()
        {
            var parent = Parent;
            if (parent == null) return;
            var w = Math.Max(Theme.S(280), Math.Min(Theme.S(560), parent.ClientSize.Width - Theme.S(48)));
            var listHeight = _shown.Count == 0 ? 0 : Math.Min(8, _shown.Count) * _list.ItemHeight + Theme.S(4);
            var h = Pad + FieldHeight + Theme.S(6) + HintHeight + (listHeight > 0 ? Theme.S(8) + listHeight : 0) + Pad + Theme.CardShadow;
            SetBounds((parent.ClientSize.Width - w) / 2, _top + Theme.S(8), w, h);
            PerformLayout();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (_parentHooked != null) _parentHooked.SizeChanged -= ParentResized;
            _parentHooked = Parent;
            if (_parentHooked != null) _parentHooked.SizeChanged += ParentResized;
        }

        private void ParentResized(object? sender, EventArgs e)
        {
            if (_open) Place();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var inner = Math.Max(0, Width - Pad * 2 - Theme.CardShadow);
            var y = Pad;
            _field.SetBounds(Pad, y, inner, FieldHeight);
            y += FieldHeight + Theme.S(6);
            _hint.SetBounds(Pad, y, inner, HintHeight);
            y += HintHeight + Theme.S(8);
            _list.Visible = _shown.Count > 0;
            _list.SetBounds(Pad, y, inner, Math.Max(0, Height - Theme.CardShadow - Pad - y));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            // A card over the page, its edge lit by the accent; flat inside, for the list and the text box on it.
            if (!Glass.Slice(g, this, ClientRectangle)) CardGround.Flat(g, ClientRectangle, Parent?.BackColor ?? Theme.Bg);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f - Theme.CardShadow, Height - 1.5f - Theme.CardShadow);
            Theme.Shadow(g, r, Theme.CardShadow, Theme.CardCorner);
            Theme.Fill(g, r, Theme.CardCorner, Theme.Surface);
            Theme.Line(g, RectangleF.Inflate(r, -0.5f, -0.5f), Theme.CardCorner, Theme.AccentLine, 1.4f);
        }

        /// <summary>Only the card: the page shows around its round corners.</summary>
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width <= 0 || Height <= 0) return;
            using (var path = Theme.Round(new RectangleF(0, 0, Width - (Theme.Shadows ? 0 : Theme.CardShadow), Height - (Theme.Shadows ? 0 : Theme.CardShadow)), Theme.CardCorner))
            {
                var old = Region;
                Region = new Region(path);
                old?.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Unlight();
                _pulse.Dispose();
                if (_parentHooked != null) _parentHooked.SizeChanged -= ParentResized;
                _parentHooked = null;
            }
            base.Dispose(disposing);
        }
    }
}
