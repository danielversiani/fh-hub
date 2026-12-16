using System;
using System.Collections.Generic;
using System.Drawing;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>A piece as it was drawn, in the speedometer's units (300 across): for the editor's organizing.</summary>
    internal readonly struct SpeedoPartBox
    {
        public SpeedoPartBox(SpeedoPart part, RectangleF box, RectangleF home)
        {
            Part = part;
            Box = box;
            Home = home;
        }

        public SpeedoPart Part { get; }
        /// <summary>Where it is now.</summary>
        public RectangleF Box { get; }
        /// <summary>Where the model puts it, at its own size.</summary>
        public RectangleF Home { get; }
    }

    internal static partial class SpeedoPainter
    {
        private sealed partial class Canvas
        {
            /// <summary>Each piece's box as drawn, when the editor asks for them.</summary>
            private readonly List<SpeedoPartBox>? _parts;
            // The units drawn in now against the speedometer's: theirs = _k × these + _o (the Painel draws in its own,
            // larger units).
            private float _k = 1f;
            private PointF _o;

            /// <summary>
            /// Draws a piece where the player put it (the owner's request of 2026-12-08). <paramref name="natural"/>
            /// is its box where the model puts it, in the units drawn in now. A moved piece is drawn there too, then
            /// moved and scaled the same both ways, so that box's centre lands on the place's and nothing is
            /// stretched. A hidden piece is not drawn. The box is kept for the editor once (a piece drawn in two
            /// steps, like a needle over the numbers, records only the first).
            /// </summary>
            private void Part(SpeedoPart part, RectangleF natural, Action draw, bool record = true)
            {
                if (!_d.Shows(part)) return;
                var place = _d.PlaceOf(part);
                if (record && _parts != null)
                {
                    var home = new RectangleF(natural.X * _k + _o.X, natural.Y * _k + _o.Y, natural.Width * _k, natural.Height * _k);
                    var box = home;
                    if (place != null)
                    {
                        var w = home.Width * place.size;
                        var h = home.Height * place.size;
                        box = new RectangleF(place.x - w / 2f, place.y - h / 2f, w, h);
                    }
                    _parts.Add(new SpeedoPartBox(part, box, home));
                }
                if (place == null)
                {
                    draw();
                    return;
                }
                var state = _g.Save();
                try
                {
                    // In the units drawn in now: the natural box's centre to the place's, scaled around it.
                    _g.TranslateTransform((place.x - _o.X) / _k, (place.y - _o.Y) / _k);
                    _g.ScaleTransform(place.size, place.size);
                    _g.TranslateTransform(-(natural.X + natural.Width / 2f), -(natural.Y + natural.Height / 2f));
                    draw();
                }
                finally
                {
                    _g.Restore(state);
                }
            }

            /// <summary>
            /// Values in a row (the small lines), each a piece of its own (the owner, 2026-12-08): the ones the player
            /// moved are drawn alone where they were put; the rest stay in the row, together, laid out as before.
            /// </summary>
            private void ValueRow(List<(SpeedoPart part, Extra extra)> values, Font font, RectangleF r, StringAlignment align)
            {
                var stay = new List<Extra>();
                var stayParts = new List<SpeedoPart>();
                foreach (var (part, extra) in values)
                {
                    if (_d.PlaceOf(part) == null)
                    {
                        stay.Add(extra);
                        stayParts.Add(part);
                        continue;
                    }
                    var alone = Line(new List<Extra> { extra }, _dim);
                    var f = Fitted(alone, font, r.Width);
                    var w = Width(alone, f);
                    var x = Start(r, w, align);
                    Part(part, new RectangleF(x, r.Y, w, r.Height), () => PiecesAt(alone, f, x, r));
                }
                if (stay.Count == 0) return;
                var row = Line(stay, _dim);
                var rf = Fitted(row, font, r.Width);
                var at = Start(r, Width(row, rf), align);
                var k = 0;
                for (var i = 0; i < stay.Count; i++)
                {
                    // This value's pieces in the row: its text, then the ghost's.
                    var mine = row.GetRange(k, stay[i].Ghost != null ? 2 : 1);
                    k += mine.Count;
                    var before = at;
                    var gap = mine[0].Gap * rf.Size;
                    var w = Width(mine, rf) - gap;
                    Part(stayParts[i], new RectangleF(before + gap, r.Y, w, r.Height), () => PiecesAt(mine, rf, before, r));
                    at = before + gap + w;
                }
            }

            /// <summary>The font, made smaller (to 60% at most) when the pieces do not fit the width.</summary>
            private Font Fitted(List<Piece> pieces, Font font, float width)
            {
                var total = Width(pieces, font);
                return total > width && total > 0f ? FontFor(_d.Font, font.Size * Math.Max(0.6f, width / total), _d.italic) : font;
            }

            private static float Start(RectangleF r, float width, StringAlignment align) =>
                align == StringAlignment.Near ? r.X : align == StringAlignment.Far ? r.Right - width : r.X + (r.Width - width) / 2f;

            /// <summary>The pieces one after the other from <paramref name="x"/>, each after its gap.</summary>
            private void PiecesAt(List<Piece> pieces, Font font, float x, RectangleF r)
            {
                foreach (var p in pieces)
                {
                    x += p.Gap * font.Size;
                    var w = Measure(p.Text, font);
                    Text(p.Text, font, p.Colour, new RectangleF(x, r.Y, w + 2f, r.Height), StringAlignment.Near);
                    x += w;
                }
            }

            /// <summary>The box of the TC, ABS and STAB chips as <see cref="Lights"/> lays them out in a row.</summary>
            private RectangleF ChipsSpan(RectangleF r, bool alignLeft = false, bool alignRight = false)
            {
                var n = (_d.showTc ? 1 : 0) + (_d.showAbs ? 1 : 0) + (_d.showStability ? 1 : 0);
                if (n == 0) return r;
                var row = ChipsRow(r, n, alignLeft, alignRight);
                // In Legacy's look (2026-12-15): pieces of a ring across the row.
                return _d.ringChips ? RingSpan(row) : row;
            }

            /// <summary>The row <paramref name="n"/> chips take in a place, aligned as asked.</summary>
            private static RectangleF ChipsRow(RectangleF r, int n, bool alignLeft, bool alignRight)
            {
                const float gap = 4f;
                var w = Math.Min(Math.Max(40f, r.Height * 2.6f), (r.Width - gap * (n - 1)) / n);
                var total = w * n + gap * (n - 1);
                var left = alignLeft ? r.Left : alignRight ? r.Right - total : r.Left + (r.Width - total) / 2f;
                return new RectangleF(left, r.Top, total, r.Height);
            }

            /// <summary>The speed's box: three digits wide (so it does not change as they do), centred where <see cref="Speed"/> draws them.</summary>
            private RectangleF SpeedSpan(RectangleF r, float size)
            {
                var font = FontFor(_d.Font, size * _d.speedSize, _d.italic);
                var w = Math.Min(r.Width, Measure("888", font) + 8f);
                return new RectangleF(r.X + (r.Width - w) / 2f, r.Y, w, r.Height);
            }

            /// <summary>The box around a piece of a ring, from <paramref name="start"/> through <paramref name="sweep"/> degrees.</summary>
            private static RectangleF ArcBounds(PointF c, float inner, float outer, float start, float sweep)
            {
                float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
                var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweep) / 3f));
                for (var i = 0; i <= steps; i++)
                {
                    var a = (start + sweep * i / steps) * Math.PI / 180.0;
                    foreach (var radius in new[] { inner, outer })
                    {
                        var p = Point(c, radius, a);
                        left = Math.Min(left, p.X);
                        top = Math.Min(top, p.Y);
                        right = Math.Max(right, p.X);
                        bottom = Math.Max(bottom, p.Y);
                    }
                }
                return RectangleF.FromLTRB(left, top, right, bottom);
            }

            /// <summary>Everything about the places that a kept picture depends on.</summary>
            private string PlacesKey()
            {
                if (_d.places.Count == 0) return "";
                var parts = new List<string>();
                foreach (var p in _d.places)
                    parts.Add(p.part + ":" + p.moved + ":" + p.hidden + ":" + p.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":"
                              + p.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":" + p.size.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                return string.Join(";", parts) + "@" + _d.placesAspect.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }
}
