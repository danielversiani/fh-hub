using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Catalog;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The home page's updates of the reference lists, as a plain list (owner, 2026-11-28: like the
    /// site's home page but without photos or animation, a list in fh6meta's manner). One section per
    /// list, newest first: the day, what happened, the car, its class and surface, the change in the
    /// list's own words (before → after), and the tuners. A row opens the car on the site.
    /// </summary>
    internal sealed class NewsList : Control, IMeasure
    {
        /// <summary>Rows shown per list until "show more".</summary>
        private const int Cap = 12;

        private static CultureInfo Culture => T.Culture;

        /// <summary>Noa Miyako's tier colours, as on the site (src/lib/ui.ts).</summary>
        private static readonly Dictionary<string, Color> Tiers = new Dictionary<string, Color>
        {
            ["meta-plus"] = ColorTranslator.FromHtml("#d6336c"),
            ["meta"] = ColorTranslator.FromHtml("#e8742a"),
            ["t0.5"] = ColorTranslator.FromHtml("#2ea043"),
            ["t1"] = ColorTranslator.FromHtml("#1f6fd6"),
            ["t1.5"] = ColorTranslator.FromHtml("#0f9aa8"),
            ["t2"] = ColorTranslator.FromHtml("#6e7781"),
            ["t3"] = ColorTranslator.FromHtml("#9aa1a9"),
        };

        private readonly HashSet<string> _open = new HashSet<string>();
        private readonly List<Hit> _hits = new List<Hit>();
        private NewsFeed? _feed;
        private Hit? _hover;

        public NewsList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>What a click does.</summary>
        private sealed class Hit
        {
            public Rectangle Bounds;
            public string? Url;
            public string? Toggle;
            public bool Row;
        }

        private static int Header => Theme.S(46);
        /// <summary>The first list's header, right under the card's: without the air that parts one list from the next.</summary>
        private static int FirstHeader => Theme.S(34);
        private static int RowHeight => Theme.S(32);
        private static int Gap => Theme.S(18);

        public void Show(NewsFeed? feed)
        {
            _feed = feed;
            _hover = null;
            Sizing.Relayout(this);
            Invalidate();
        }

        private IEnumerable<NewsSource> Sources => _feed?.sources.Where(s => s.items.Count > 0) ?? Enumerable.Empty<NewsSource>();

        private int Shown(NewsSource s) => _open.Contains(s.id) ? s.items.Count : Math.Min(Cap, s.items.Count);

        public int HeightFor(int width)
        {
            var h = 0;
            foreach (var s in Sources)
            {
                h += h > 0 ? Gap + Header : FirstHeader;
                h += Shown(s) * RowHeight;
                if (s.items.Count > Cap) h += RowHeight;
            }
            return h;
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this, e.ClipRectangle);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hit = _hits.FirstOrDefault(x => x.Bounds.Contains(e.Location));
            if (hit != _hover)
            {
                _hover = hit;
                Cursor = hit != null ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = null;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            var hit = _hits.FirstOrDefault(x => x.Bounds.Contains(e.Location));
            if (hit == null) return;
            if (hit.Toggle != null) Toggle(hit.Toggle);
            else if (hit.Url != null)
            {
                try { Process.Start(hit.Url); }
                catch (System.ComponentModel.Win32Exception) { /* No browser: nothing to do. */ }
            }
        }

        /// <summary>"Show all" or "show less" on a list, as a click does.</summary>
        public void Toggle(string id)
        {
            if (!_open.Remove(id)) _open.Add(id);
            _hover = null;
            Sizing.Relayout(this);
            Invalidate();
        }

        /// <summary>The lists longer than <see cref="Cap"/>, which have "show all" (used by --preview).</summary>
        public IEnumerable<string> LongLists => Sources.Where(s => s.items.Count > Cap).Select(s => s.id).ToList();

        /// <summary>The car's page on the site, in the app's language.</summary>
        public static string CarUrl(string carId) =>
            "https://forzapaddock.racing" + (T.Portuguese ? "" : "/en") + "/cars/" + Uri.EscapeDataString(carId) + "/";

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            _hits.Clear();
            var y = 0;
            foreach (var s in Sources)
            {
                var first = y == 0;
                if (!first) y += Gap;
                y = DrawSource(g, s, y, first ? FirstHeader : Header);
            }
            // The hover lost its object when the hits were rebuilt: find it again by place.
            if (_hover != null) _hover = _hits.FirstOrDefault(x => x.Bounds == _hover.Bounds);
        }

        private int DrawSource(Graphics g, NewsSource s, int y, int header)
        {
            var w = Width;
            // Header: the list's author, when it last changed, and a link to the original.
            TextRenderer.DrawText(g, s.name, Theme.DisplayWindows(16f), new Rectangle(0, y, w / 2, header - Theme.S(10)), Theme.Text,
                                  TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            var link = T.Get("news.openList") + " ↗";
            var linkFont = Theme.BodySemibold(8.75f);
            var linkSize = TextRenderer.MeasureText(link, linkFont, Size.Empty, TextFormatFlags.NoPadding);
            var linkRect = new Rectangle(w - linkSize.Width, y + header - Theme.S(10) - linkSize.Height, linkSize.Width, linkSize.Height);
            var linkHit = new Hit { Bounds = Rectangle.Inflate(linkRect, Theme.S(4), Theme.S(4)), Url = s.url };
            _hits.Add(linkHit);
            TextRenderer.DrawText(g, link, linkFont, linkRect, Same(linkHit) ? Theme.Text : Theme.AccentText, TextFormatFlags.NoPadding);
            var changed = s.CheckedAt;
            if (changed.HasValue)
            {
                var text = T.Format("news.checked", changed.Value.ToLocalTime().ToString("d MMM", Culture)) + "  ·";
                var font = Theme.Body(8.5f);
                var size = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, text, font, new Point(linkRect.Left - Theme.S(8) - size.Width, linkRect.Top + (linkRect.Height - size.Height) / 2), Theme.Muted, TextFormatFlags.NoPadding);
            }
            y += header;
            using (var line = new Pen(Theme.BorderStrong, Math.Max(1f, Theme.K))) g.DrawLine(line, 0, y - 1, w, y - 1);

            var shown = Shown(s);
            for (var i = 0; i < shown; i++)
            {
                DrawRow(g, s.items[i], new Rectangle(0, y, w, RowHeight));
                y += RowHeight;
            }
            if (s.items.Count > Cap)
            {
                var open = _open.Contains(s.id);
                var more = open ? T.Get("news.less") : T.Format("news.more", s.items.Count - Cap);
                var rect = new Rectangle(0, y, w, RowHeight);
                var hit = new Hit { Bounds = rect, Toggle = s.id };
                _hits.Add(hit);
                TextRenderer.DrawText(g, more + (open ? "  ▴" : "  ▾"), Theme.BodySemibold(8.75f), new Rectangle(Theme.S(8), y, w, RowHeight),
                                      Same(hit) ? Theme.Text : Theme.AccentText, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                y += RowHeight;
            }
            return y;
        }

        private void DrawRow(Graphics g, NewsEntry n, Rectangle r)
        {
            var hit = new Hit { Bounds = r, Url = CarUrl(n.car), Row = true };
            _hits.Add(hit);
            if (Same(hit)) Theme.Fill(g, new RectangleF(r.Left, r.Top + 1f, r.Width, r.Height - 3f), Theme.Corner + Theme.Sf(3), Theme.Surface2);
            using (var line = new Pen(Theme.Border, Math.Max(1f, Theme.K))) g.DrawLine(line, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);

            // Columns, left to right; the tuners only when there is room, the car takes the rest.
            var pad = Theme.S(8);
            int date = Theme.S(56), kind = Theme.S(118), cls = Theme.S(128), change = Theme.S(190), tuners = r.Width >= Theme.S(900) ? Theme.S(210) : 0;
            var car = r.Width - pad * 2 - date - kind - cls - change - tuners;
            if (car < Theme.S(150))
            {
                // A narrow window: the names of the tune and of the car give in together, so both end in "…" inside the card.
                var both = Math.Max(Theme.S(80), car + change);
                car = Math.Max(Theme.S(40), both * 45 / 100);
                change = both - car;
            }
            var x = r.Left + pad;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

            var day = n.Day;
            TextRenderer.DrawText(g, day.HasValue ? day.Value.ToString("d MMM", Culture) : n.date, Theme.Body(8.5f), new Rectangle(x, r.Top, date, r.Height), Theme.Muted, flags);
            x += date;

            var colour = DirectionColour(n.Direction);
            var label = T.Get("news.kind." + n.kind);
            if (label == "news.kind." + n.kind) label = n.kind;
            Chip(g, label, new Point(x, r.Top + r.Height / 2), Theme.Mix(Theme.Surface, colour, 0.16f), colour, kind - pad);
            x += kind;

            TextRenderer.DrawText(g, n.carName.Length > 0 ? n.carName : n.car, Theme.BodySemibold(9.25f), new Rectangle(x, r.Top, car - pad, r.Height), Theme.Text, flags);
            x += car;

            var cx = x;
            if (!string.IsNullOrEmpty(n.cls))
            {
                var chip = Chip(g, n.cls!, new Point(cx, r.Top + r.Height / 2), Theme.ClassColor(n.cls!), Color.White, cls);
                cx = chip.Right + Theme.S(8);
            }
            if (!string.IsNullOrEmpty(n.surface))
            {
                var surface = T.Get("surface." + n.surface);
                if (surface == "surface." + n.surface) surface = n.surface!;
                TextRenderer.DrawText(g, surface, Theme.Body(8.5f), new Rectangle(cx, r.Top, x + cls - cx - pad, r.Height), Theme.Muted, flags);
            }
            x += cls;

            Change(g, n, new Rectangle(x, r.Top, change - pad, r.Height));
            x += change;

            if (tuners > 0)
            {
                var who = n.tuners ?? "";
                if (!string.IsNullOrEmpty(n.code)) who = (who.Length > 0 ? who + "  ·  " : "") + n.code;
                TextRenderer.DrawText(g, who, Theme.Body(8.5f), new Rectangle(x, r.Top, r.Right - x - pad, r.Height), Theme.Muted, flags);
            }
        }

        /// <summary>Before → after, in the list's own words: tiers as coloured chips, other labels as text.</summary>
        private static void Change(Graphics g, NewsEntry n, Rectangle r)
        {
            var mid = new Point(r.Left, r.Top + r.Height / 2);
            var x = r.Left;
            var removed = n.Direction == NewsDirection.Down && n.after == null;
            if (n.before != null && (n.after != null || removed))
            {
                x = Label(g, n.before, new Point(x, mid.Y), r.Right - x, removed ? Theme.Faint : Theme.Muted).Right + Theme.S(6);
                if (n.after == null) return;
                var arrow = "→";
                var font = Theme.Body(9f);
                var size = TextRenderer.MeasureText(arrow, font, Size.Empty, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, arrow, font, new Point(x, mid.Y - size.Height / 2), Theme.Muted, TextFormatFlags.NoPadding);
                x += size.Width + Theme.S(6);
            }
            // A tune taken out of the list is still named, greyed out.
            if (n.after != null && x < r.Right) Label(g, n.after, new Point(x, mid.Y), r.Right - x, n.kind == "tune-removed" ? Theme.Faint : Theme.Text);
        }

        private static Rectangle Label(Graphics g, NewsChip c, Point left, int room, Color text)
        {
            if (c.tier != null && Tiers.TryGetValue(c.tier, out var tier)) return Chip(g, c.label, left, tier, Color.White, room);
            var font = Theme.BodySemibold(8.75f);
            var size = TextRenderer.MeasureText(c.label, font, Size.Empty, TextFormatFlags.NoPadding);
            var rect = new Rectangle(left.X, left.Y - size.Height / 2, Math.Min(size.Width, room), size.Height);
            TextRenderer.DrawText(g, c.label, font, rect, text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return rect;
        }

        /// <summary>A small rounded label, centred on <paramref name="left"/>'s line; returns where it went.</summary>
        private static Rectangle Chip(Graphics g, string text, Point left, Color fill, Color ink, int room)
        {
            var font = Theme.BodySemibold(8f);
            var size = TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding);
            var w = Math.Min(room, size.Width + Theme.S(14));
            var h = Theme.S(20);
            var rect = new Rectangle(left.X, left.Y - h / 2, w, h);
            // Round as the demo's chips, at the size they had.
            Theme.Fill(g, new RectangleF(rect.Left, rect.Top, rect.Width, rect.Height), Theme.Corner + Theme.Sf(1), fill);
            TextRenderer.DrawText(g, text, font, rect, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return rect;
        }

        private static Color DirectionColour(NewsDirection d)
        {
            switch (d)
            {
                case NewsDirection.Up: return Theme.Ok;
                case NewsDirection.Down: return Theme.Bad;
                case NewsDirection.Changed: return Theme.Warn;
                default: return Theme.AccentText;
            }
        }

        private bool Same(Hit hit) => _hover != null && _hover.Bounds == hit.Bounds;
    }
}
