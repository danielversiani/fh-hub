using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The boxes' typeface (the owner, 2026-12-15: "Outras opções de fontes"; his answer the same day: "Lista + do Windows"):
    /// the one chosen, written in itself; a click opens <see cref="FontPicker"/>, with the app's own fonts and the PC's, each
    /// shown in itself. On a box's own page it can also follow the shared one (<see cref="Value"/> null).
    /// </summary>
    internal sealed class FontRow : EditorRow
    {
        private readonly bool _follow;
        private string? _value = "";
        private bool _hover;
        private Font? _shown;
        private string? _shownName;

        /// <param name="follow">A box's own page: the row can follow the shared typeface.</param>
        public FontRow(string label, bool follow) : base(label)
        {
            _follow = follow;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.ComboBox;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.HasPopup, () => Describe(_value));

        protected override void Press() => Open();

        public event EventHandler? ValueChanged;

        /// <summary>The family's name, "" for the app's own, null to follow the shared one (only with follow).</summary>
        public string? Value => _value;

        public void SetQuietly(string? value)
        {
            _value = value == null && !_follow ? "" : value;
            Invalidate();
        }

        public override int HeightFor(int width) => Theme.S(34);

        private Rectangle Box => new Rectangle(EditorLeft, Theme.S(3), Width - EditorLeft - 1, Height - Theme.S(6));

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

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Enabled && !MouseOnHelp) Open();
        }

        private void Open()
        {
            if (!FontPicker.Pick(FindForm(), _value, _follow, out var chosen) || chosen == _value) return;
            _value = chosen;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>What the row says for a value.</summary>
        public static string Describe(string? value)
        {
            if (value == null) return T.Get("style.follow");
            if (value.Length == 0) return T.Get("style.font.app");
            if (BoxFonts.IsDots(value)) return T.Get("style.font.dots");
            return BoxFonts.Family(value) == null ? T.Format("style.font.missing", value) : value;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var box = Box;
            PaintBox(g, box, _hover);
            var text = Describe(_value);
            // The family's name written in itself, when there is one.
            var font = _value != null && _value.Length > 0 ? ShownFont(_value) : null;
            TextRenderer.DrawText(g, text, font ?? Theme.Body(9f), new Rectangle(box.Left + Theme.S(13), box.Top, box.Width - Theme.S(42), box.Height),
                                  Enabled ? (_value == null ? Theme.Muted : Theme.Text) : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        private Font? ShownFont(string name)
        {
            if (_shownName == name) return _shown;
            _shown?.Dispose();
            _shown = null;
            _shownName = name;
            var family = BoxFonts.Family(name);
            var style = family != null ? BoxFonts.StyleOf(family, false) : null;
            if (family != null && style != null)
                try
                {
                    _shown = new Font(family, Theme.Body(9f).Size, style.Value);
                }
                catch (ArgumentException)
                {
                    _shown = null;
                }
            return _shown;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _shown?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// The typeface picker: a search line and a list, each font written in itself with a sample of what the boxes show; the
    /// app's own first (and, on a box's own page, following the shared one), then the fonts the app ships with, then the
    /// ones installed on this PC. Opened from the app's window only, never over the game.
    /// </summary>
    internal static class FontPicker
    {
        private enum Kind { Follow, App, Header, Bundled, Installed }

        /// <summary>The heading of the cards' own fonts, highlighted over the others.</summary>
        private const string CardsHeader = "cards";

        private sealed class Item
        {
            public Kind Kind;
            public string Name = "";
            public string Label = "";
            /// <summary>One of the cards' own fonts (the highlighted group).</summary>
            public bool Cards;
        }

        /// <summary>A line of the dot matrix in an area, in the middle of its height.</summary>
        private static void DrawDots(Graphics g, string text, Font font, RectangleF area)
        {
            using (var path = new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding))
            using (var brush = new SolidBrush(Theme.Text))
            {
                DotFace.AddString(path, text, font.FontFamily, font.Style, font.Size, PointF.Empty);
                var ink = path.GetBounds();
                var state = g.Save();
                g.SetClip(area, System.Drawing.Drawing2D.CombineMode.Intersect);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TranslateTransform(area.Left, area.Top + (area.Height - ink.Height) / 2f - ink.Top);
                g.FillPath(brush, path);
                g.Restore(state);
            }
        }

        /// <summary>Asks for a typeface; true with <paramref name="chosen"/> when the player picked one.</summary>
        public static bool Pick(IWin32Window? owner, string? current, bool follow, out string? chosen)
        {
            chosen = current;
            var all = new List<Item>();
            // The fonts of the cards' look first, in a highlighted group of their own, easy to find (the owner, 2026-12-19).
            all.Add(new Item { Kind = Kind.Header, Name = CardsHeader, Label = T.Get("style.font.cards") });
            foreach (var (name, _) in BoxFonts.Bundled.Take(BoxFonts.CardsCount))
                all.Add(new Item { Kind = Kind.Bundled, Name = name, Label = BoxFonts.IsDots(name) ? T.Get("style.font.dots") : name, Cards = true });
            all.Add(new Item { Kind = Kind.Header, Label = T.Get("style.font.usual") });
            if (follow) all.Add(new Item { Kind = Kind.Follow, Label = T.Get("style.follow") });
            all.Add(new Item { Kind = Kind.App, Name = "", Label = T.Get("style.font.app") });
            all.Add(new Item { Kind = Kind.Header, Label = T.Get("style.font.bundled") });
            foreach (var (name, _) in BoxFonts.Bundled.Skip(BoxFonts.CardsCount)) all.Add(new Item { Kind = Kind.Bundled, Name = name, Label = name });
            all.Add(new Item { Kind = Kind.Header, Label = T.Get("style.font.installed") });
            foreach (var name in BoxFonts.Installed()) all.Add(new Item { Kind = Kind.Installed, Name = name, Label = name });

            var fonts = new Dictionary<string, Font?>(StringComparer.OrdinalIgnoreCase);
            var families = new List<FontFamily>();
            using (var form = new Form
            {
                Text = T.Get("style.font.title"),
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                ShowInTaskbar = false,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Theme.Body(),
                AutoScaleMode = AutoScaleMode.None,
                ClientSize = new Size(Theme.S(560), Theme.S(560)),
                MinimumSize = new Size(Theme.S(420), Theme.S(360)),
                KeyPreview = true,
            })
            {
                form.HandleCreated += (s, e) => Theme.DarkTitleBar(form);
                var search = new Field("");
                var list = new ListBox
                {
                    DrawMode = DrawMode.OwnerDrawFixed,
                    BorderStyle = BorderStyle.None,
                    BackColor = Theme.Well,
                    ForeColor = Theme.Text,
                    IntegralHeight = false,
                    ItemHeight = Theme.S(40),
                    Dock = DockStyle.Fill,
                };
                Theme.DarkScroll(list);
                var words = T.Get("style.font.sample");

                Font? FontFor(Item item)
                {
                    if (item.Kind != Kind.Bundled && item.Kind != Kind.Installed) return null;
                    if (fonts.TryGetValue(item.Name, out var known)) return known;
                    Font? font = null;
                    try
                    {
                        FontFamily? family;
                        if (item.Kind == Kind.Bundled) family = BoxFonts.Family(item.Name);
                        else
                        {
                            family = new FontFamily(item.Name);
                            families.Add(family);
                        }
                        var style = family != null ? BoxFonts.StyleOf(family, false) : null;
                        if (family != null && style != null) font = new Font(family, item.Cards ? Theme.Sf(20f) : 13f, style.Value, GraphicsUnit.Pixel);
                    }
                    catch (Exception e) when (e is ArgumentException || e is System.Runtime.InteropServices.ExternalException)
                    {
                        font = null;
                    }
                    fonts[item.Name] = font;
                    return font;
                }

                list.DrawItem += (s, e) =>
                {
                    if (e.Index < 0 || e.Index >= list.Items.Count) return;
                    var item = (Item)list.Items[e.Index];
                    var g = e.Graphics;
                    var sample = words;
                    var selected = (e.State & DrawItemState.Selected) != 0 && item.Kind != Kind.Header;
                    // The highlighted group sits on a band of the accent's own tone, with a bar of the accent beside it.
                    var ground = item.Cards || item.Name == CardsHeader && item.Kind == Kind.Header ? Theme.Mix(list.BackColor, Theme.Accent, 0.10f) : list.BackColor;
                    using (var b = new SolidBrush(selected ? Theme.Raised : ground)) g.FillRectangle(b, e.Bounds);
                    var x = e.Bounds.Left + Theme.S(14);
                    if (item.Kind == Kind.Header && item.Name == CardsHeader)
                    {
                        TextRenderer.DrawText(g, Theme.Glyph.StarFilled, Theme.Icon(10f), new Rectangle(x, e.Bounds.Top, Theme.S(20), e.Bounds.Height), Theme.AccentText,
                                              TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                        TextRenderer.DrawText(g, item.Label, Theme.BodySemibold(9.5f), new Rectangle(x + Theme.S(22), e.Bounds.Top, e.Bounds.Width - x - Theme.S(22), e.Bounds.Height), Theme.Text,
                                              TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                        return;
                    }
                    if (item.Kind == Kind.Header)
                    {
                        Track.Draw(g, item.Label.ToUpper(T.Culture), Theme.Eyebrow, new Rectangle(x, e.Bounds.Top, e.Bounds.Width - x, e.Bounds.Height - Theme.S(6)), Theme.Muted, Track.Normal,
                                   TextFormatFlags.Bottom | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        return;
                    }
                    if (selected)
                        using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, e.Bounds.Left, e.Bounds.Top + Theme.S(6), Theme.S(3), e.Bounds.Height - Theme.S(12));
                    var nameWidth = (int)(e.Bounds.Width * 0.42f);
                    TextRenderer.DrawText(g, item.Label, Theme.Body(9f), new Rectangle(x, e.Bounds.Top, nameWidth - Theme.S(8), e.Bounds.Height),
                                          item.Kind == Kind.Follow ? Theme.Muted : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                    // The sample in the font itself (the app's own: in Segoe UI, as its boxes' words are).
                    // The cards' fonts are for numbers: a short sample, larger, so the dots and the condensed figures show.
                    if (item.Cards) sample = T.Get("style.font.sample.numbers");
                    var font = item.Kind == Kind.App ? Theme.Body(10f) : FontFor(item);
                    if (font == null) return;
                    if (DotFace.Is(font.FontFamily))
                    {
                        // As the boxes draw it, with its plain "." and ":" (DotFace).
                        DrawDots(g, sample, font, new RectangleF(x + nameWidth, e.Bounds.Top, e.Bounds.Width - x - nameWidth - Theme.S(8), e.Bounds.Height));
                        return;
                    }
                    TextRenderer.DrawText(g, sample, font, new Rectangle(x + nameWidth, e.Bounds.Top, e.Bounds.Width - x - nameWidth - Theme.S(8), e.Bounds.Height),
                                          Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                };

                void Fill()
                {
                    var text = search.Box.Text.Trim();
                    var shown = text.Length == 0
                        ? all
                        : all.Where(i => i.Kind == Kind.Header || i.Kind == Kind.Follow || i.Kind == Kind.App || i.Label.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
                    // A heading with nothing under it goes.
                    var items = shown.Where((i, n) => i.Kind != Kind.Header || (n + 1 < shown.Count && shown[n + 1].Kind != Kind.Header)).ToArray();
                    list.BeginUpdate();
                    list.Items.Clear();
                    list.Items.AddRange(items);
                    list.EndUpdate();
                    list.TopIndex = 0;
                    var at = Array.FindIndex(items, i => i.Kind != Kind.Header && (current == null ? i.Kind == Kind.Follow
                                                                                      : i.Kind != Kind.Follow && string.Equals(i.Name, current, StringComparison.OrdinalIgnoreCase)));
                    if (at >= 0) list.SelectedIndex = at;
                }
                search.Box.TextChanged += (s, e) => Fill();
                // Going up by the keys, a heading is passed upwards (2026-12-19: it sent the selection back down, so nothing
                // above one could be reached).
                var up = false;
                list.KeyDown += (s, e) => up = e.KeyCode == Keys.Up || e.KeyCode == Keys.PageUp;
                list.MouseDown += (s, e) => up = false;
                list.SelectedIndexChanged += (s, e) =>
                {
                    // Headings are not picked: the next line is, or the one before on the way up (the list's own is not).
                    if (!(list.SelectedItem is Item item) || item.Kind != Kind.Header) return;
                    if (up && list.SelectedIndex > 0) list.SelectedIndex--;
                    else if (list.SelectedIndex + 1 < list.Items.Count) list.SelectedIndex++;
                };
                list.DoubleClick += (s, e) =>
                {
                    if (list.SelectedItem is Item item && item.Kind != Kind.Header) form.DialogResult = DialogResult.OK;
                };
                form.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Escape) form.DialogResult = DialogResult.Cancel;
                    if (e.KeyCode == Keys.Enter && list.SelectedItem is Item item && item.Kind != Kind.Header) form.DialogResult = DialogResult.OK;
                    if (e.KeyCode == Keys.Down && search.Box.Focused && list.Items.Count > 0)
                    {
                        list.Focus();
                        e.Handled = true;
                    }
                };

                var top = new Stack { BackColor = Theme.Surface, Padding = new Padding(Theme.S(16), Theme.S(14), Theme.S(16), Theme.S(10)), Gap = Theme.S(8), Dock = DockStyle.Top };
                top.Add(new TextBlock(T.Get("style.font.search"), Theme.Body(9f), Theme.Muted));
                top.Add(search);
                var frame = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Well, Padding = new Padding(Theme.S(16), 0, Theme.S(4), 0) };
                frame.Controls.Add(list);
                var bar = new Stack { BackColor = Theme.Surface, Padding = new Padding(Theme.S(16), Theme.S(12), Theme.S(16), Theme.S(14)), Dock = DockStyle.Bottom };
                bar.Add(new TextBlock(T.Get("style.font.note"), Theme.Body(8.5f), Theme.Muted));
                var row = bar.Add(new Row());
                row.Spring();
                row.Add(new PillButton(T.Get("cancel"), PillKind.Ghost, null, (s, e) => form.DialogResult = DialogResult.Cancel));
                row.Add(new PillButton(T.Get("style.font.use"), PillKind.Primary, null, (s, e) =>
                {
                    if (list.SelectedItem is Item item && item.Kind != Kind.Header) form.DialogResult = DialogResult.OK;
                }));
                var root = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
                // The list fills what the bars leave: the fill control goes in first.
                root.Controls.Add(frame);
                root.Controls.Add(top);
                root.Controls.Add(bar);
                form.Controls.Add(root);
                form.Load += (s, e) =>
                {
                    top.Height = top.HeightFor(form.ClientSize.Width);
                    bar.Height = bar.HeightFor(form.ClientSize.Width);
                };
                form.Resize += (s, e) =>
                {
                    top.Height = top.HeightFor(form.ClientSize.Width);
                    bar.Height = bar.HeightFor(form.ClientSize.Width);
                };
                form.Shown += (s, e) => search.Box.Focus();
                Fill();
                try
                {
                    if (form.ShowDialog(owner) != DialogResult.OK || !(list.SelectedItem is Item picked) || picked.Kind == Kind.Header) return false;
                    chosen = picked.Kind == Kind.Follow ? null : picked.Name;
                    return true;
                }
                finally
                {
                    foreach (var font in fonts.Values) font?.Dispose();
                    foreach (var family in families) family.Dispose();
                }
            }
        }
    }
}
