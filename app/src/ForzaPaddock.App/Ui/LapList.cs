using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Every recorded lap, by track as in the 3D analysis: a star, the time, the car, when, and what can
    /// be done with it. It scrolls by itself and draws only the rows in view: a control per button, as
    /// the list had while it showed 15 laps, would not cope with hundreds (owner, 2026-11-30). The same
    /// list shows the laps of other players (2026-12-04), with their driver's name and without the star,
    /// "send" or "export": those are for the player's own laps. Any lap can be a ghost of its track (a
    /// circle, purple with its number when chosen; ADR-0029, stage 3).
    /// </summary>
    internal sealed class LapList : Panel, IMeasure
    {
        private enum Cell
        {
            None,
            Star,
            Open,
            Ghost,
            Send,
            Export,
            Delete,
        }

        /// <summary>A track's heading or one of its laps.</summary>
        private sealed class Line
        {
            public int Top;
            public int Height;
            public LapTrack? Track;
            public LapInfo? Lap;
            public int Count;
            public bool Best;
        }

        /// <summary>Where each part of a lap's row goes.</summary>
        private struct Places
        {
            public bool Compact;
            public Rectangle Star, Time, Car, Best, Date, Ghost, Open, Send, Export, Delete;
        }

        private readonly MainForm _app;
        /// <summary>Other players' laps (<see cref="ImportedLaps"/>).</summary>
        private readonly bool _imported;
        private readonly List<Line> _lines = new List<Line>();
        private readonly ToolTip _tip = new ToolTip();
        private int _total;
        private int _hoverLine = -1;
        private Cell _hoverCell = Cell.None;

        public LapList(MainForm app, bool imported = false)
        {
            _app = app;
            _imported = imported;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AutoScroll = true;
            Theme.DarkScroll(this);
            _app.GhostsChanged += Invalidate;
        }

        private static int RowHeight => Theme.S(44);
        private static int HeadingHeight => Theme.S(46);
        private static int Icon => Theme.S(36);

        /// <summary>Shows these laps of each track (the filters' result); the scroll stays where it was.</summary>
        public void Show(IEnumerable<(LapTrack track, List<LapInfo> laps)> tracks, ICollection<string> best)
        {
            _lines.Clear();
            var y = 0;
            foreach (var (track, laps) in tracks)
            {
                _lines.Add(new Line { Top = y, Height = HeadingHeight, Track = track, Count = laps.Count });
                y += HeadingHeight;
                foreach (var lap in laps)
                {
                    _lines.Add(new Line { Top = y, Height = RowHeight, Lap = lap, Best = best.Contains(lap.file) });
                    y += RowHeight;
                }
            }
            _total = y;
            AutoScrollMinSize = new Size(0, _total);
            Hover(-1, Cell.None);
            Sizing.Relayout(this);
            Invalidate();
        }

        /// <summary>Its laps' height, up to what fits in the page with the filters above and the dock below.</summary>
        public int HeightFor(int width)
        {
            Control? c = Parent;
            while (c != null && !(c is Page)) c = c.Parent;
            var room = c == null ? Theme.S(600) : c.ClientSize.Height - Theme.S(300);
            return Math.Min(_total, Math.Max(Theme.S(320), room));
        }

        private int LineAt(int y)
        {
            int lo = 0, hi = _lines.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var line = _lines[mid];
                if (y < line.Top) hi = mid - 1;
                else if (y >= line.Top + line.Height) lo = mid + 1;
                else return mid;
            }
            return -1;
        }

        private Rectangle RowAt(int line) => new Rectangle(0, _lines[line].Top + AutoScrollPosition.Y, ClientSize.Width, _lines[line].Height);

        private static Font ButtonFont => Theme.BodySemibold(9f);

        private static int TextWidth(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width;

        private static int ButtonWidth(string text) => TextWidth(text, ButtonFont) + Theme.S(22) + Theme.S(20);

        private static string SentText(string sent) =>
            T.Get(sent == "sending" ? "collab.sending" : sent == "benchmark" ? "collab.sent.benchmark" : "collab.sent");

        private Places Place(Rectangle row)
        {
            var p = new Places { Compact = row.Width < Theme.S(860) };
            var gap = Theme.S(6);
            var height = Theme.S(30);
            var top = row.Top + (row.Height - height) / 2;
            var right = row.Right - Theme.S(6);
            Rectangle Take(int width)
            {
                right -= width;
                var r = new Rectangle(right, top, width, height);
                right -= gap;
                return r;
            }
            p.Delete = Take(Icon);
            if (!_imported) p.Export = Take(Icon);
            if (_app.CanSend && !_imported)
            {
                var wide = Math.Max(ButtonWidth(T.Get("collab.send")), new[] { "sending", "benchmark", "lap" }.Max(s => TextWidth(SentText(s), ButtonFont)));
                p.Send = Take(p.Compact ? Icon : wide);
            }
            p.Open = Take(p.Compact ? Icon : ButtonWidth(T.Get("laps.open")));
            p.Ghost = Take(Icon);
            p.Date = Take(Theme.S(92));
            p.Best = Take(TextWidth(T.Get("laps.best"), Theme.BodySemibold(8f)) + Theme.S(16));
            p.Star = _imported ? new Rectangle(row.Left, top, Theme.S(6), height) : new Rectangle(row.Left + Theme.S(2), top, Icon, height);
            p.Time = new Rectangle(p.Star.Right + Theme.S(4), row.Top, Theme.S(92), row.Height);
            p.Car = new Rectangle(p.Time.Right + gap, row.Top, Math.Max(0, right - p.Time.Right - gap), row.Height);
            return p;
        }

        // ---- The mouse ----

        private void Hover(int line, Cell cell)
        {
            if (line == _hoverLine && cell == _hoverCell) return;
            var before = _hoverLine;
            _hoverLine = line;
            _hoverCell = cell;
            Cursor = cell == Cell.None ? Cursors.Default : Cursors.Hand;
            _tip.SetToolTip(this, TipOf(line, cell));
            if (before >= 0 && before < _lines.Count) Invalidate(RowAt(before));
            if (line >= 0) Invalidate(RowAt(line));
        }

        /// <summary>What a button without a name does.</summary>
        private string TipOf(int line, Cell cell)
        {
            if (line < 0 || cell == Cell.None) return "";
            var lap = _lines[line].Lap!;
            var compact = Place(RowAt(line)).Compact;
            switch (cell)
            {
                case Cell.Star: return T.Get(lap.favorite ? "laps.favorite.remove" : "laps.favorite.add");
                case Cell.Delete: return T.Get("button.delete");
                case Cell.Export: return T.Get("laps.export.tip");
                case Cell.Open: return compact ? T.Get("laps.open") : "";
                case Cell.Ghost:
                    var n = _app.GhostNumber(lap);
                    return n > 0 ? T.Format("laps.ghost.remove", n) : T.Get("laps.ghost.add");
                case Cell.Send: return compact ? T.Get("collab.send") : "";
                default: return "";
            }
        }

        private (int line, Cell cell) At(Point at)
        {
            var i = LineAt(at.Y - AutoScrollPosition.Y);
            if (i < 0 || _lines[i].Lap == null) return (-1, Cell.None);
            var p = Place(RowAt(i));
            var cell = p.Star.Contains(at) && !_imported ? Cell.Star
                : p.Open.Contains(at) ? Cell.Open
                : p.Ghost.Contains(at) ? Cell.Ghost
                : p.Send.Contains(at) && _app.SentAs(_lines[i].Lap!.file).Length == 0 ? Cell.Send
                : p.Export.Contains(at) ? Cell.Export
                : p.Delete.Contains(at) ? Cell.Delete : Cell.None;
            return (i, cell);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var (line, cell) = At(e.Location);
            Hover(line, cell);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            Hover(-1, Cell.None);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            var (line, cell) = At(e.Location);
            if (line < 0) return;
            var lap = _lines[line].Lap!;
            var owner = (IWin32Window?)FindForm() ?? this;
            switch (cell)
            {
                case Cell.Star: _app.ToggleFavorite(owner, lap); break;
                case Cell.Open: _app.OpenAnalysis(lap.file); break;
                case Cell.Ghost:
                    _app.ToggleGhost(owner, lap);
                    _tip.SetToolTip(this, TipOf(line, cell));
                    break;
                case Cell.Send: _app.SendLap(owner, lap); break;
                case Cell.Export: _app.ExportLap(owner, lap); break;
                case Cell.Delete:
                    if (_imported) _app.DeleteImported(owner, lap);
                    else _app.DeleteLap(owner, lap);
                    break;
            }
        }

        /// <summary>The card's gradient stays where it is while the laps move over it: all of the list is drawn again.</summary>
        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // OnPaint draws all of it.
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // At its top or bottom, the wheel moves the page.
            var at = -AutoScrollPosition.Y;
            var end = Math.Max(0, _total - ClientSize.Height);
            if ((e.Delta > 0 && at <= 0) || (e.Delta < 0 && at >= end)) return;
            base.OnMouseWheel(e);
            Invalidate();
            var (line, cell) = At(e.Location);
            Hover(line, cell);
        }

        // ---- Drawing ----

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this, e.ClipRectangle);
            var first = LineAt(Math.Max(0, e.ClipRectangle.Top - AutoScrollPosition.Y));
            if (first < 0) return;
            for (var i = first; i < _lines.Count; i++)
            {
                var bounds = RowAt(i);
                if (bounds.Top >= e.ClipRectangle.Bottom) break;
                if (_lines[i].Track != null) DrawHeading(g, _lines[i], bounds);
                else DrawLap(g, _lines[i], bounds, i);
            }
        }

        private const TextFormatFlags OneLine = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;

        private static void Rule(Graphics g, Rectangle r, Color colour)
        {
            var thick = Math.Max(1, Theme.S(1));
            using (var b = new SolidBrush(colour)) g.FillRectangle(b, r.Left, r.Bottom - thick, r.Width, thick);
        }

        private static void DrawHeading(Graphics g, Line line, Rectangle r)
        {
            Rule(g, r, Theme.BorderStrong);
            var text = new Rectangle(r.Left + Theme.S(8), r.Top + Theme.S(12), r.Width - Theme.S(16), r.Height - Theme.S(12));
            var count = line.Count == 1 ? T.Get("laps.one") : T.Format("laps.many", line.Count);
            var width = TextWidth(count, Theme.Body(9f));
            TextRenderer.DrawText(g, count, Theme.Body(9f), text, Theme.Muted, OneLine | TextFormatFlags.Right);
            text.Width -= width + Theme.S(12);
            TextRenderer.DrawText(g, LapsPage.TrackName(line.Track!), Theme.Display(13f), text, Theme.AccentText, OneLine);
        }

        private void DrawLap(Graphics g, Line line, Rectangle r, int index)
        {
            var lap = line.Lap!;
            var hover = index == _hoverLine;
            var back = hover ? Theme.Surface2 : BackColor;
            if (hover) Theme.Fill(g, new RectangleF(r.Left, r.Top + 1f, r.Width, r.Height - 3f), Theme.Corner + Theme.Sf(3), back);
            Rule(g, r, Theme.Border);

            var p = Place(r);
            var over = hover ? _hoverCell : Cell.None;
            if (!_imported)
                TextRenderer.DrawText(g, lap.favorite ? Theme.Glyph.StarFilled : Theme.Glyph.Star, Theme.Icon(11f), p.Star,
                                      lap.favorite ? Theme.AccentText : over == Cell.Star ? Theme.Text : Theme.Faint,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, HomePage.LapTime((float)lap.time), Theme.Display(14f), p.Time, Theme.Text, OneLine);
            var car = LapsPage.CarOf(_app, lap);
            if (_imported) car = (lap.by.Length > 0 ? lap.by : T.Get("laps.imported.noName")) + "  ·  " + car;
            // The track's condition and the tune, when the lap has them (ADR-0042).
            var condition = TrackText.Of(lap.Track);
            if (condition.Length > 0) car += "  ·  " + condition;
            if (lap.tune.Length > 0) car += "  ·  " + lap.tune + (lap.tuneGuess ? "?" : "");
            TextRenderer.DrawText(g, car, Theme.Body(9.25f), p.Car, Theme.Text, OneLine);
            if (line.Best)
            {
                var chip = new Rectangle(p.Best.Left, r.Top + (r.Height - Theme.S(20)) / 2, p.Best.Width, Theme.S(20));
                Theme.Fill(g, chip, Theme.PillCorner, Theme.AccentSoft, Theme.AccentLine);
                TextRenderer.DrawText(g, T.Get("laps.best"), Theme.BodySemibold(8f), chip, Theme.AccentText,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, LapsPage.When(lap), Theme.Body(9f), p.Date, Theme.Muted, OneLine | TextFormatFlags.Right);

            GhostMark(g, p.Ghost, _app.GhostNumber(lap), over == Cell.Ghost, back);
            Button(g, p.Open, p.Compact ? "" : T.Get("laps.open"), Theme.Glyph.Open, over == Cell.Open, back, Theme.Text, framed: false);
            if (_app.CanSend && !_imported)
            {
                var sent = _app.SentAs(lap.file);
                if (sent.Length == 0)
                    Button(g, p.Send, p.Compact ? "" : T.Get("collab.send"), Theme.Glyph.Send, over == Cell.Send, back, Theme.Text, framed: true);
                else if (p.Compact)
                    TextRenderer.DrawText(g, Theme.Glyph.Check, Theme.Icon(10f), p.Send, sent == "sending" ? Theme.Muted : Theme.AccentText,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                else
                    TextRenderer.DrawText(g, SentText(sent), ButtonFont, p.Send, sent == "sending" ? Theme.Muted : Theme.AccentText,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            if (!_imported) Button(g, p.Export, "", Theme.Glyph.Export, over == Cell.Export, back, over == Cell.Export ? Theme.Text : Theme.Muted, framed: false);
            Button(g, p.Delete, "", Theme.Glyph.Delete, over == Cell.Delete, back, over == Cell.Delete ? Theme.Bad : Theme.Muted, framed: false);
        }

        /// <summary>
        /// The ghost's mark: an empty circle, or one filled with the ghost's colour (lighter for the 2nd and
        /// 3rd, as on the minimap) and its number on the track.
        /// </summary>
        private void GhostMark(Graphics g, Rectangle r, int number, bool hover, Color back)
        {
            if (hover)
            {
                var box = new RectangleF(r.Left + 0.5f, r.Top + 0.5f, r.Width - 1f, r.Height - 1f);
                Theme.Fill(g, box, Theme.PillCorner, Theme.Raised, Theme.Muted);
            }
            var radius = Theme.S(8);
            var circle = new RectangleF(r.Left + r.Width / 2f - radius, r.Top + r.Height / 2f - radius, radius * 2f, radius * 2f);
            var colour = Speedo.SpeedoPainter.ColourOf(Core.Delta.Ghosts.Shade(_app.Settings.Radar?.ghostColour ?? Core.Delta.GhostRadarDesign.DefaultGhost, number - 1));
            if (number == 0)
            {
                using (var pen = new Pen(hover ? colour : Theme.Faint, Math.Max(1.5f, Theme.S(2) * 0.8f))) g.DrawEllipse(pen, circle);
                return;
            }
            using (var fill = new SolidBrush(colour)) g.FillEllipse(fill, circle);
            TextRenderer.DrawText(g, number.ToString(CultureInfo.InvariantCulture), Theme.BodySemibold(8.5f), Rectangle.Round(circle), Color.FromArgb(0x0f, 0x12, 0x15),
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private static void Button(Graphics g, Rectangle r, string text, string glyph, bool hover, Color back, Color ink, bool framed)
        {
            var box = new RectangleF(r.Left + 0.5f, r.Top + 0.5f, r.Width - 1f, r.Height - 1f);
            if (hover) Theme.Fill(g, box, Theme.PillCorner, Theme.Raised, Theme.Muted);
            else if (framed) Theme.Line(g, box, Theme.PillCorner, Theme.BorderStrong);
            if (text.Length == 0)
            {
                TextRenderer.DrawText(g, glyph, Theme.Icon(10f), r, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                return;
            }
            var width = TextWidth(text, ButtonFont);
            var x = r.Left + (r.Width - width - Theme.S(22)) / 2;
            TextRenderer.DrawText(g, glyph, Theme.Icon(9.5f), new Rectangle(x, r.Top, Theme.S(18), r.Height), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, text, ButtonFont, new Rectangle(x + Theme.S(22), r.Top, width + 2, r.Height), ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tip.Dispose();
                _app.GhostsChanged -= Invalidate;
            }
            base.Dispose(disposing);
        }
    }
}
