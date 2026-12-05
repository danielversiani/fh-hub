using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Speedo
{
    /// <summary>The units the player chose.</summary>
    internal sealed class SpeedoUnits
    {
        public bool Mph;
        /// <summary>"cv", "hp" or "kw".</summary>
        public string Power = "cv";

        public string SpeedLabel => Mph ? "mph" : "km/h";

        public string PowerLabel => Power == "kw" ? "kW" : Power;
    }

    /// <summary>
    /// Draws a speedometer from its design: over the game, in the preview and in the gallery (one drawing,
    /// never two). Everything is drawn on a canvas 300 units wide and as tall as the layout asks, scaled to
    /// the space given, so a design looks the same at any size.
    /// </summary>
    internal static class SpeedoPainter
    {
        private const float W = 300f;
        private static readonly Color Green = Color.FromArgb(0x4A, 0xDE, 0x80);
        private static readonly Color Amber = Color.FromArgb(0xF5, 0x9E, 0x0B);
        private static readonly Color Yellow = Color.FromArgb(0xFA, 0xCC, 0x15);
        private static readonly Color Blue = Color.FromArgb(0x60, 0xA5, 0xFA);
        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        /// <summary>The ghost's colour: the radar's, one setting for every box (ADR-0029).</summary>
        public static Color GhostColour { get; set; } = ColourOf(ForzaPaddock.Core.Delta.GhostRadarDesign.DefaultGhost);

        /// <param name="time">Seconds, for the pulses and flashes.</param>
        public static void Paint(Graphics g, RectangleF area, SpeedoDesign d, SpeedoReading r, double time, SpeedoUnits units)
        {
            var aspect = d.Aspect;
            var width = Math.Min(area.Width, area.Height / aspect);
            if (width < 4f) return;
            var height = width * aspect;
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(area.Left + (area.Width - width) / 2f, area.Top + (area.Height - height) / 2f);
                g.ScaleTransform(width / W, width / W);
                var c = new Canvas(g, d, r, time, units, W * aspect);
                c.Draw();
            }
            finally
            {
                g.Restore(state);
            }
        }

        /// <summary>A plain dark scene behind the speedometer in the preview and the gallery (a free design has no plate).</summary>
        public static void Backdrop(Graphics g, RectangleF r)
        {
            using (var b = new LinearGradientBrush(r, Color.FromArgb(0x3A, 0x44, 0x4E), Color.FromArgb(0x1C, 0x21, 0x26), 90f))
                g.FillRectangle(b, r);
        }

        internal static Color ColourOf(string text) => Color.FromArgb(unchecked((int)SpeedoColour.Parse(text, 0xFFFFFFFF)));

        private static Color Alpha(Color c, float share) => Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * share))), c);

        private static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        internal static Font FontFor(SpeedoFont font, float px, bool italic)
        {
            string family;
            var style = FontStyle.Regular;
            switch (font)
            {
                case SpeedoFont.Wide:
                    family = "Bahnschrift SemiBold";
                    break;
                case SpeedoFont.Simple:
                    family = "Segoe UI Semibold";
                    break;
                case SpeedoFont.Mono:
                    family = "Consolas";
                    style = FontStyle.Bold;
                    break;
                default:
                    family = "Bahnschrift SemiBold Condensed";
                    break;
            }
            if (italic) style |= FontStyle.Italic;
            px = (float)Math.Round(px * 2f) / 2f;
            var key = family + "|" + px.ToString(CultureInfo.InvariantCulture) + "|" + style;
            if (!Fonts.TryGetValue(key, out var f))
            {
                f = new Font(family, Math.Max(1f, px), style, GraphicsUnit.Pixel);
                Fonts[key] = f;
            }
            return f;
        }

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            var d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d < 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>One frame of drawing: the design, the reading and the colours, ready to use.</summary>
        private sealed class Canvas
        {
            private readonly Graphics _g;
            private readonly SpeedoDesign _d;
            private readonly SpeedoReading _r;
            private readonly double _t;
            private readonly SpeedoUnits _u;
            private readonly float _h;
            private readonly Color _bg, _frame, _track, _low, _high, _red, _needle, _text, _dim, _accent;
            private readonly float _share;
            private readonly float _redShare;
            /// <summary>What the ghost did at this place of the track, when the design shows it (ADR-0029).</summary>
            private readonly GhostValues? _ghost;
            private readonly Color _ghostColour;
            private readonly float _ghostShare;
            private readonly bool _flashOn;
            private readonly float _glow;

            public Canvas(Graphics g, SpeedoDesign d, SpeedoReading r, double t, SpeedoUnits u, float height)
            {
                _g = g;
                _d = d;
                _r = r;
                _t = t;
                _u = u;
                _h = height;
                _bg = ColourOf(d.background);
                _frame = ColourOf(d.frameColour);
                _track = ColourOf(d.trackColour);
                _low = ColourOf(d.lowColour);
                _high = ColourOf(d.highColour);
                _red = ColourOf(d.redlineColour);
                _needle = ColourOf(d.needleColour);
                _text = ColourOf(d.textColour);
                _dim = ColourOf(d.dimColour);
                _accent = ColourOf(d.accentColour);
                _share = Math.Min(1.02f, r.RpmShare);
                _redShare = d.redline;
                _ghost = d.showGhost ? r.Ghost : null;
                _ghostColour = GhostColour;
                // Another car's ghost can turn past this engine's limit: it stops at the end of the scale.
                _ghostShare = _ghost.HasValue && r.MaxRpm > 0f ? Math.Max(0f, Math.Min(1.02f, _ghost.Value.Rpm / r.MaxRpm)) : 0f;
                _flashOn = d.limiterFlash && r.AtLimiter && (t * 10.0) % 1.0 < 0.5;
                _glow = d.glow * (d.glowFollowsRpm ? 0.35f + 0.65f * Math.Min(1f, _share) : 1f);
            }

            private bool InRed => _r.MaxRpm > 0f && _share >= _redShare;

            /// <summary>The red zone's colour, pulsing while the RPM is in it.</summary>
            private Color Red
            {
                get
                {
                    if (!_d.redlinePulse || !InRed) return _red;
                    var pulse = 0.55f + 0.45f * (float)(0.5 + 0.5 * Math.Sin(_t * Math.PI * 8));
                    return Lerp(Color.FromArgb(_red.A, Color.White), _red, pulse);
                }
            }

            /// <summary>The colour of the fill at a place of the scale (0–1).</summary>
            private Color FillAt(float p)
            {
                if (_flashOn) return Red;
                if (p >= _redShare) return Red;
                return _d.gradient ? Lerp(_low, _high, p / Math.Max(0.01f, _redShare)) : _low;
            }

            public void Draw()
            {
                switch (_d.Layout)
                {
                    case SpeedoLayout.Arc:
                        DrawRound(arc: true);
                        break;
                    case SpeedoLayout.Bar:
                        DrawBar();
                        break;
                    case SpeedoLayout.Column:
                        DrawColumn();
                        break;
                    case SpeedoLayout.Digital:
                        DrawDigital();
                        break;
                    case SpeedoLayout.Twin:
                        DrawTwin();
                        break;
                    case SpeedoLayout.Legacy:
                        DrawLegacy();
                        break;
                    default:
                        DrawRound(arc: false);
                        break;
                }
            }

            // ---- Plates and frames ----

            private void Plate(RectangleF r, bool circle)
            {
                var radius = circle ? r.Width / 2f : _d.cornerRadius;
                using (var path = circle ? Circle(r) : _d.Frame == SpeedoFrame.Angled ? Angled(r, 18f) : RoundRect(r, radius))
                {
                    if (_d.plate && _bg.A > 0)
                        using (var b = new SolidBrush(_bg)) _g.FillPath(b, path);
                    switch (_d.Frame)
                    {
                        case SpeedoFrame.Plate:
                        case SpeedoFrame.Angled:
                            using (var p = new Pen(_frame, 1.6f)) _g.DrawPath(p, path);
                            break;
                        case SpeedoFrame.Outline:
                            Glow(path, _frame, 1.6f, Math.Max(0.35f, _d.glow));
                            using (var p = new Pen(_frame, 1.6f)) _g.DrawPath(p, path);
                            break;
                        case SpeedoFrame.Bezel:
                            Bezel(r, circle, radius);
                            break;
                    }
                }
            }

            /// <summary>A metal ring: light on top, dark below.</summary>
            private void Bezel(RectangleF r, bool circle, float radius)
            {
                var inner = RectangleF.Inflate(r, -4f, -4f);
                using (var path = circle ? Circle(inner) : RoundRect(inner, Math.Max(0f, radius - 3f)))
                using (var b = new LinearGradientBrush(r, Lerp(_frame, Color.White, 0.45f), Lerp(_frame, Color.Black, 0.55f), 90f))
                using (var p = new Pen(b, 6f))
                    _g.DrawPath(p, path);
                using (var path = circle ? Circle(RectangleF.Inflate(r, -7.5f, -7.5f)) : RoundRect(RectangleF.Inflate(r, -7.5f, -7.5f), Math.Max(0f, radius - 6f)))
                using (var p = new Pen(Color.FromArgb(120, 0, 0, 0), 1f))
                    _g.DrawPath(p, path);
            }

            private static GraphicsPath Circle(RectangleF r)
            {
                var path = new GraphicsPath();
                path.AddEllipse(r);
                return path;
            }

            private static GraphicsPath Angled(RectangleF r, float cut)
            {
                var path = new GraphicsPath();
                path.AddPolygon(new[]
                {
                    new PointF(r.Left + cut, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom - cut),
                    new PointF(r.Right - cut, r.Bottom), new PointF(r.Left, r.Bottom), new PointF(r.Left, r.Top + cut),
                });
                return path;
            }

            private void Glow(GraphicsPath path, Color colour, float width, float strength)
            {
                if (strength <= 0.01f) return;
                foreach (var (extra, alpha) in new[] { (14f, 0.10f), (8f, 0.16f), (4f, 0.26f) })
                {
                    using (var p = new Pen(Alpha(colour, alpha * strength), width + extra * strength) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        _g.DrawPath(p, path);
                }
            }

            // ---- The RPM band ----

            /// <summary>The RPM around an arc: track, red zone, fill (four shapes), glow.</summary>
            private void ArcBand(PointF centre, float radius, float thickness, float start, float sweep, float share)
            {
                var rect = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2f, radius * 2f);
                var fill = _d.Fill;
                if (fill == SpeedoFill.Smooth)
                {
                    using (var p = new Pen(_track, thickness)) _g.DrawArc(p, rect, start, sweep);
                    // The red zone, a thin line on the outer edge.
                    var outer = new RectangleF(rect.X - thickness / 2f - 2f, rect.Y - thickness / 2f - 2f, rect.Width + thickness + 4f, rect.Height + thickness + 4f);
                    using (var p = new Pen(Alpha(_red, 0.8f), 2.5f)) _g.DrawArc(p, outer, start + sweep * _redShare, sweep * (1f - _redShare));
                    if (share <= 0.001f) return;
                    if (_glow > 0.01f)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddArc(rect, start, sweep * Math.Min(1f, share));
                            Glow(path, FillAt(share), thickness * 0.6f, _glow);
                        }
                    }
                    var pieces = Math.Max(12, (int)(sweep / 3f));
                    var lit = Math.Min(1f, share);
                    for (var i = 0; i < pieces; i++)
                    {
                        var a = i / (float)pieces;
                        if (a >= lit) break;
                        var b = Math.Min(lit, (i + 1) / (float)pieces);
                        using (var p = new Pen(FillAt(a), thickness)) _g.DrawArc(p, rect, start + sweep * a, sweep * (b - a) + 0.6f);
                    }
                    return;
                }
                var count = fill == SpeedoFill.Blocks ? Math.Max(4, _d.segments / 2) : _d.segments;
                var gap = fill == SpeedoFill.Blocks ? 3.5f : fill == SpeedoFill.Segments ? 1.4f : 0f;
                var step = sweep / count;
                if (_glow > 0.01f && share > 0.001f)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(rect, start, sweep * Math.Min(1f, share));
                        Glow(path, FillAt(share), thickness * 0.5f, _glow * 0.8f);
                    }
                }
                for (var i = 0; i < count; i++)
                {
                    var a = i / (float)count;
                    var on = a < share;
                    var colour = on ? FillAt(a) : a >= _redShare ? Alpha(_red, 0.35f) : _track;
                    if (colour.A == 0) continue;
                    if (fill == SpeedoFill.Ticks)
                    {
                        var angle = (start + step * (i + 0.5f)) * Math.PI / 180.0;
                        var inner = radius - thickness / 2f;
                        var outerR = radius + thickness / 2f;
                        using (var p = new Pen(colour, Math.Max(1.4f, 2.2f * 40f / count + 0.6f)))
                            _g.DrawLine(p, Point(centre, inner, angle), Point(centre, outerR, angle));
                    }
                    else
                    {
                        using (var p = new Pen(colour, thickness)) _g.DrawArc(p, rect, start + step * i + gap / 2f, Math.Max(0.5f, step - gap));
                    }
                }
            }

            /// <summary>The RPM along a straight band (left to right, or bottom to top).</summary>
            private void LineBand(RectangleF r, bool upright, float share)
            {
                var fill = _d.Fill;
                var length = upright ? r.Height : r.Width;
                if (fill == SpeedoFill.Smooth)
                {
                    using (var b = new SolidBrush(_track)) _g.FillRectangle(b, r);
                    var redStart = length * _redShare;
                    var red = upright ? new RectangleF(r.Right + 1.5f, r.Top, 2.5f, length - redStart) : new RectangleF(r.Left + redStart, r.Top - 4f, length - redStart, 2.5f);
                    using (var b = new SolidBrush(Alpha(_red, 0.8f))) _g.FillRectangle(b, red);
                    if (share <= 0.001f) return;
                    var lit = Math.Min(1f, share);
                    var pieces = 40;
                    for (var i = 0; i < pieces; i++)
                    {
                        var a = i / (float)pieces;
                        if (a >= lit) break;
                        var e = Math.Min(lit, (i + 1) / (float)pieces);
                        var piece = upright
                            ? new RectangleF(r.Left, r.Bottom - length * e, r.Width, length * (e - a) + 0.6f)
                            : new RectangleF(r.Left + length * a, r.Top, length * (e - a) + 0.6f, r.Height);
                        using (var b = new SolidBrush(FillAt(a))) _g.FillRectangle(b, piece);
                    }
                    if (_glow > 0.01f)
                    {
                        var litRect = upright ? new RectangleF(r.Left, r.Bottom - length * lit, r.Width, length * lit) : new RectangleF(r.Left, r.Top, length * lit, r.Height);
                        using (var path = new GraphicsPath())
                        {
                            path.AddRectangle(litRect);
                            Glow(path, FillAt(lit), 1f, _glow * 0.7f);
                        }
                    }
                    return;
                }
                var count = fill == SpeedoFill.Blocks ? Math.Max(4, _d.segments / 2) : _d.segments;
                var gap = fill == SpeedoFill.Blocks ? 3f : fill == SpeedoFill.Segments ? 1.2f : 0f;
                var step = length / count;
                for (var i = 0; i < count; i++)
                {
                    var a = i / (float)count;
                    var on = a < share;
                    var colour = on ? FillAt(a) : a >= _redShare ? Alpha(_red, 0.35f) : _track;
                    if (colour.A == 0) continue;
                    RectangleF piece;
                    if (fill == SpeedoFill.Ticks)
                    {
                        var w = Math.Max(1.2f, step * 0.35f);
                        piece = upright
                            ? new RectangleF(r.Left, r.Bottom - step * (i + 0.5f) - w / 2f, r.Width, w)
                            : new RectangleF(r.Left + step * (i + 0.5f) - w / 2f, r.Top, w, r.Height);
                    }
                    else
                    {
                        piece = upright
                            ? new RectangleF(r.Left, r.Bottom - step * (i + 1) + gap / 2f, r.Width, Math.Max(0.5f, step - gap))
                            : new RectangleF(r.Left + step * i + gap / 2f, r.Top, Math.Max(0.5f, step - gap), r.Height);
                    }
                    if (on && _glow > 0.01f)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddRectangle(piece);
                            Glow(path, colour, 0.5f, _glow * 0.5f);
                        }
                    }
                    using (var b = new SolidBrush(colour)) _g.FillRectangle(b, piece);
                }
            }

            // ---- The ghost (ADR-0029): purple, never named ----

            /// <summary>The ghost on a round scale: a purple tip on the band's outer edge, pointing in.</summary>
            private void GhostTip(PointF centre, float edge, float angleDegrees, float size)
            {
                var a = angleDegrees * Math.PI / 180.0;
                var side = a + Math.PI / 2.0;
                var tip = Point(centre, edge - size * 0.15f, a);
                var back = Point(centre, edge + size, a);
                var half = size * 0.6f;
                var shape = new[]
                {
                    tip,
                    new PointF(back.X + half * (float)Math.Cos(side), back.Y + half * (float)Math.Sin(side)),
                    new PointF(back.X - half * (float)Math.Cos(side), back.Y - half * (float)Math.Sin(side)),
                };
                using (var b = new SolidBrush(_ghostColour)) _g.FillPolygon(b, shape);
                // A dark edge, so the tip reads over a light plate or the game.
                using (var p = new Pen(Color.FromArgb(140, 0, 0, 0), 1f)) _g.DrawPolygon(p, shape);
            }

            /// <summary>The ghost on a straight band: a thin purple line across it, a little longer than the band is thick.</summary>
            private void GhostLine(RectangleF r, bool upright)
            {
                if (!_ghost.HasValue) return;
                var share = Math.Min(1f, _ghostShare);
                using (var p = new Pen(_ghostColour, 2f))
                {
                    if (upright)
                    {
                        var y = r.Bottom - r.Height * share;
                        _g.DrawLine(p, r.Left - 3f, y, r.Right + 3f, y);
                    }
                    else
                    {
                        var x = r.Left + r.Width * share;
                        _g.DrawLine(p, x, r.Top - 3f, x, r.Bottom + 3f);
                    }
                }
            }

            /// <summary>The ghost's gear, small and purple, on the gear box's top corner.</summary>
            private void GhostGear(RectangleF r, bool arrowRight)
            {
                if (!_ghost.HasValue) return;
                var text = SpeedoMath.GearText(_ghost.Value.Gear);
                var size = Math.Max(9f, Math.Min(16f, r.Height * 0.3f));
                var font = FontFor(_d.Font, size, _d.italic);
                var w = Math.Max(size * 1.3f, Measure(text, font) + 6f);
                var h = size * 1.35f;
                // On the side away from the shift arrow.
                var x = arrowRight ? r.Left - w * 0.4f : r.Right - w * 0.6f;
                var box = new RectangleF(x, r.Top - h * 0.4f, w, h);
                using (var path = RoundRect(box, Math.Min(3f, h / 3f)))
                {
                    using (var b = new SolidBrush(Color.FromArgb(230, Lerp(_bg, Color.Black, 0.45f)))) _g.FillPath(b, path);
                    using (var p = new Pen(_ghostColour, 1.2f)) _g.DrawPath(p, path);
                }
                Text(text, font, _ghostColour, box, StringAlignment.Center);
            }

            private string? GhostSpeedText => _ghost.HasValue
                ? ((int)Math.Round(SpeedoMath.SpeedIn(_ghost.Value.Speed, _u.Mph))).ToString(CultureInfo.InvariantCulture)
                : null;

            /// <summary>A piece of a line of small texts: its colour, and the space before it (in font sizes).</summary>
            private struct Piece
            {
                public string Text;
                public Color Colour;
                public float Gap;

                public Piece(string text, Color colour, float gap)
                {
                    Text = text;
                    Colour = colour;
                    Gap = gap;
                }
            }

            /// <summary>A value of the small lines, and the ghost's (purple, after it) when there is one.</summary>
            private struct Extra
            {
                public string Text;
                public string? Ghost;

                public Extra(string text, string? ghost = null)
                {
                    Text = text;
                    Ghost = ghost;
                }
            }

            /// <summary>The small values in a row, each followed by the ghost's.</summary>
            private List<Piece> Line(List<Extra> extras, Color colour)
            {
                var pieces = new List<Piece>();
                foreach (var e in extras)
                {
                    pieces.Add(new Piece(e.Text, colour, pieces.Count == 0 ? 0f : 1.1f));
                    if (e.Ghost != null) pieces.Add(new Piece(e.Ghost, _ghostColour, 0.35f));
                }
                return pieces;
            }

            /// <summary>Texts of different colours in one row, made smaller when they do not fit.</summary>
            private void Pieces(List<Piece> pieces, Font font, RectangleF r, StringAlignment align)
            {
                if (pieces.Count == 0) return;
                var total = Width(pieces, font);
                if (total > r.Width && total > 0f)
                {
                    font = FontFor(_d.Font, font.Size * Math.Max(0.6f, r.Width / total), _d.italic);
                    total = Width(pieces, font);
                }
                var x = align == StringAlignment.Near ? r.X : align == StringAlignment.Far ? r.Right - total : r.X + (r.Width - total) / 2f;
                foreach (var p in pieces)
                {
                    x += p.Gap * font.Size;
                    var w = Measure(p.Text, font);
                    Text(p.Text, font, p.Colour, new RectangleF(x, r.Y, w + 2f, r.Height), StringAlignment.Near);
                    x += w;
                }
            }

            private float Width(List<Piece> pieces, Font font)
            {
                var total = 0f;
                foreach (var p in pieces) total += p.Gap * font.Size + Measure(p.Text, font);
                return total;
            }

            private static PointF Point(PointF c, float radius, double radians) =>
                new PointF(c.X + radius * (float)Math.Cos(radians), c.Y + radius * (float)Math.Sin(radians));

            /// <summary>Major marks every 1,000 RPM (with the number), and the minor marks between.</summary>
            private void Scale(PointF centre, float radius, float start, float sweep, float max, float step, bool numbers, float numberRadius, Func<float, string> label,
                               bool redZone = true, int numberEvery = 1, float numberSize = 13f)
            {
                if (max <= 0f) return;
                var majors = (int)Math.Floor(max / step);
                for (var i = 0; i <= majors; i++)
                {
                    var p = i * step / max;
                    var angle = (start + sweep * p) * Math.PI / 180.0;
                    var red = redZone && p >= _redShare;
                    if (_d.ticks)
                    {
                        using (var pen = new Pen(red ? _red : _text, 2.2f))
                            _g.DrawLine(pen, Point(centre, radius, angle), Point(centre, radius - 10f, angle));
                        if (i < majors)
                        {
                            for (var m = 1; m <= _d.minorTicks; m++)
                            {
                                var pm = (i + m / (float)(_d.minorTicks + 1)) * step / max;
                                if (pm > 1f) break;
                                var am = (start + sweep * pm) * Math.PI / 180.0;
                                using (var pen = new Pen(Alpha(redZone && pm >= _redShare ? _red : _dim, 0.9f), 1.1f))
                                    _g.DrawLine(pen, Point(centre, radius, am), Point(centre, radius - 5f, am));
                            }
                        }
                    }
                    if (numbers && i % numberEvery == 0)
                    {
                        var at = Point(centre, numberRadius, angle);
                        var font = FontFor(_d.Font, numberSize, _d.italic);
                        Text(label(i * step), font, red ? _red : _text, new RectangleF(at.X - 20f, at.Y - 9f, 40f, 18f), StringAlignment.Center);
                    }
                }
            }

            private void Needle(PointF c, float length, float angleDegrees)
            {
                if (_d.Needle == SpeedoNeedle.None) return;
                var a = angleDegrees * Math.PI / 180.0;
                var tip = Point(c, length, a);
                var back = Point(c, -length * 0.14f, a);
                var side = a + Math.PI / 2.0;
                switch (_d.Needle)
                {
                    case SpeedoNeedle.Line:
                        using (var p = new Pen(_needle, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            _g.DrawLine(p, back, tip);
                        break;
                    case SpeedoNeedle.Glow:
                        using (var path = new GraphicsPath())
                        {
                            path.AddLine(c, tip);
                            Glow(path, _needle, 2f, Math.Max(0.5f, _d.glow));
                        }
                        using (var p = new Pen(Lerp(_needle, Color.White, 0.35f), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            _g.DrawLine(p, c, tip);
                        break;
                    case SpeedoNeedle.Wedge:
                        using (var b = new SolidBrush(_needle))
                            _g.FillPolygon(b, new[] { tip, Point(c, 6f, side), Point(c, -length * 0.1f, a), Point(c, -6f, side) });
                        break;
                    default:
                        using (var b = new SolidBrush(_needle))
                            _g.FillPolygon(b, new[] { tip, Point(back, 3.5f, side), Point(back, -3.5f, side) });
                        break;
                }
                // The cap in the middle.
                using (var b = new SolidBrush(Lerp(_frame, Color.Black, 0.3f))) _g.FillEllipse(b, c.X - 9f, c.Y - 9f, 18f, 18f);
                using (var b = new SolidBrush(_needle)) _g.FillEllipse(b, c.X - 4f, c.Y - 4f, 8f, 8f);
            }

            // ---- Texts and small parts ----

            private void Text(string s, Font font, Color colour, RectangleF r, StringAlignment align, StringAlignment line = StringAlignment.Center)
            {
                using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = align, LineAlignment = line, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
                using (var b = new SolidBrush(colour))
                    _g.DrawString(s, font, b, r, sf);
            }

            private string SpeedText => ((int)Math.Round(SpeedoMath.SpeedIn(_r.Speed, _u.Mph))).ToString(CultureInfo.InvariantCulture);

            private string RpmText => ((int)Math.Round(_r.Rpm / 10f) * 10).ToString("N0", CultureInfo.CurrentCulture) + " rpm";

            private string PowerText => ((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture) + " " + _u.PowerLabel;

            private string BoostText => _r.Boost.ToString("0.0", CultureInfo.InvariantCulture) + " psi";

            private string? ClockText
            {
                get
                {
                    switch (_d.Clock)
                    {
                        case SpeedoClock.Real: return DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture);
                        case SpeedoClock.RaceTime: return Time(_r.RaceTime);
                        case SpeedoClock.LapTime: return Time(_r.LapTime);
                        default: return null;
                    }
                }
            }

            private static string Time(float seconds)
            {
                if (seconds <= 0f || float.IsNaN(seconds)) return "0:00.0";
                var m = (int)(seconds / 60f);
                return m.ToString(CultureInfo.InvariantCulture) + ":" + (seconds - m * 60f).ToString("00.0", CultureInfo.InvariantCulture);
            }

            /// <summary>The speed in big numbers, and the unit under it (with the ghost's speed after it, in purple).</summary>
            private void Speed(RectangleF r, float size, bool unitBelow = true)
            {
                if (!_d.showSpeed) return;
                var font = FontFor(_d.Font, size * _d.speedSize, _d.italic);
                var unitFont = FontFor(_d.Font, Math.Max(9f, size * 0.24f), _d.italic);
                var ghost = GhostSpeedText;
                if ((_d.showUnit || ghost != null) && unitBelow)
                {
                    var unitHeight = unitFont.Size * 1.2f;
                    Text(SpeedText, font, _text, new RectangleF(r.X, r.Y, r.Width, r.Height - unitHeight), StringAlignment.Center);
                    var row = new List<Piece>();
                    if (_d.showUnit) row.Add(new Piece(_u.SpeedLabel, _dim, 0f));
                    if (ghost != null) row.Add(new Piece(ghost, _ghostColour, row.Count == 0 ? 0f : 0.5f));
                    Pieces(row, unitFont, new RectangleF(r.X, r.Bottom - unitHeight, r.Width, unitHeight), StringAlignment.Center);
                }
                else
                {
                    Text(SpeedText, font, _text, r, StringAlignment.Center);
                }
            }

            /// <summary>The gear: in a box or a ring, popping on a change, with the shift arrow beside it.</summary>
            private void Gear(RectangleF r, bool ring, bool arrowRight = true)
            {
                if (!_d.showGear) return;
                var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r, _redShare);
                // Down: a gear lower would pull clearly harder (from the engine's learned curve).
                var down = _d.showShiftArrow && !shift && _r.ShiftDown;
                var border = shift ? Green : down ? Blue : InRed ? Red : Alpha(_accent, 0.85f);
                using (var path = ring ? Circle(r) : RoundRect(r, Math.Min(_d.cornerRadius, r.Height / 3f)))
                {
                    using (var b = new SolidBrush(Color.FromArgb(Math.Min(200, (int)(_bg.A * 0.9f) + 40), Lerp(_bg, Color.Black, 0.3f)))) _g.FillPath(b, path);
                    using (var p = new Pen(border, 2f)) _g.DrawPath(p, path);
                }
                var font = FontFor(_d.Font, r.Height * 0.72f * _d.gearSize * pop, _d.italic);
                Text(SpeedoMath.GearText(_r.Gear), font, shift ? Green : down ? Blue : _text, r, StringAlignment.Center);
                GhostGear(r, arrowRight);
                if (!shift && !down) return;
                // The shift arrow, outside the box: up in green, down in blue.
                var s = Math.Min(14f, r.Height * 0.32f);
                var x = arrowRight ? r.Right + 5f : r.Left - 5f - s;
                var y = r.Top + r.Height * 0.5f - s * 0.5f;
                using (var b = new SolidBrush(shift ? Green : Blue))
                    _g.FillPolygon(b, shift
                        ? new[] { new PointF(x + s / 2f, y), new PointF(x + s, y + s), new PointF(x, y + s) }
                        : new[] { new PointF(x, y), new PointF(x + s, y), new PointF(x + s / 2f, y + s) });
            }

            /// <summary>TC, ABS and STAB: dim when off, lit when on.</summary>
            private void Lights(RectangleF r, bool vertical = false, bool alignLeft = false, bool alignRight = false)
            {
                var chips = new List<(string text, Color colour, bool on)>();
                if (_d.showAssists)
                {
                    chips.Add(("TC", Amber, _r.Tc));
                    chips.Add(("ABS", Amber, _r.Abs));
                }
                if (_d.showStability) chips.Add(("STAB", _r.Stab == 2 ? _red : Yellow, _r.Stab > 0));
                if (chips.Count == 0) return;
                var gap = 4f;
                var font = FontFor(SpeedoFont.Condensed, vertical ? Math.Min(12f, r.Width * 0.3f) : Math.Min(12f, r.Height * 0.7f), false);
                for (var i = 0; i < chips.Count; i++)
                {
                    RectangleF chip;
                    if (vertical)
                    {
                        var h = (r.Height - gap * (chips.Count - 1)) / chips.Count;
                        chip = new RectangleF(r.Left, r.Top + i * (h + gap), r.Width, h);
                    }
                    else
                    {
                        var w = Math.Min(Math.Max(40f, r.Height * 2.6f), (r.Width - gap * (chips.Count - 1)) / chips.Count);
                        var total = w * chips.Count + gap * (chips.Count - 1);
                        var left = alignLeft ? r.Left : alignRight ? r.Right - total : r.Left + (r.Width - total) / 2f;
                        chip = new RectangleF(left + i * (w + gap), r.Top, w, r.Height);
                    }
                    var (text, colour, on) = chips[i];
                    using (var path = RoundRect(chip, Math.Min(2f + _d.cornerRadius / 4f, chip.Height / 2f)))
                    {
                        if (on)
                        {
                            using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                        }
                        else
                        {
                            using (var p = new Pen(Alpha(_dim, 0.45f), 1f)) _g.DrawPath(p, path);
                        }
                    }
                    Text(text, font, on ? Color.FromArgb(0x10, 0x10, 0x10) : Alpha(_dim, 0.6f), chip, StringAlignment.Center);
                }
            }

            /// <summary>
        /// A row of shift lights across the gear's ideal zone (from the engine's learned curve, or the red
        /// zone until then): green, then yellow, then red; all flash past the shift point and at the limiter.
        /// </summary>
            private void ShiftLights(RectangleF r)
            {
                if (!_d.showShiftLights) return;
                var n = _d.shiftLights;
                var on = SpeedoMath.ShiftLightsOn(_r, _redShare, _d.shiftLightsFrom, n);
                var flash = (_r.AtLimiter || SpeedoMath.PastShift(_r, _redShare)) && (_t * 10.0) % 1.0 < 0.5;
                var size = Math.Min(r.Height, (r.Width - (n - 1) * 3f) / n);
                var total = size * n + (n - 1) * 3f;
                for (var i = 0; i < n; i++)
                {
                    var share = i / (float)Math.Max(1, n - 1);
                    var colour = share < 0.5f ? Lerp(Green, Yellow, share * 2f) : Lerp(Yellow, _red, (share - 0.5f) * 2f);
                    if (on == n) colour = flash ? Color.FromArgb(0x60, 0xA5, 0xFA) : _red;
                    var dot = new RectangleF(r.Left + (r.Width - total) / 2f + i * (size + 3f), r.Top + (r.Height - size) / 2f, size, size);
                    if (i < on)
                    {
                        if (_glow > 0.01f)
                        {
                            using (var path = Circle(dot)) Glow(path, colour, 0.5f, _glow * 0.6f);
                        }
                        using (var b = new SolidBrush(colour)) _g.FillEllipse(b, dot);
                    }
                    else
                    {
                        using (var b = new SolidBrush(Alpha(colour, 0.16f))) _g.FillEllipse(b, dot);
                    }
                }
            }

            /// <summary>Throttle and brake, two thin bars side by side.</summary>
            private void Pedals(RectangleF r, bool upright)
            {
                if (!_d.showPedals) return;
                var ghostThrottle = _ghost.HasValue ? _ghost.Value.Throttle : float.NaN;
                var ghostBrake = _ghost.HasValue ? _ghost.Value.Brake : float.NaN;
                if (upright)
                {
                    var w = (r.Width - 3f) / 2f;
                    Bar(new RectangleF(r.Left, r.Top, w, r.Height), _r.Throttle, Green, true, ghostThrottle);
                    Bar(new RectangleF(r.Left + w + 3f, r.Top, w, r.Height), _r.Brake, _red, true, ghostBrake);
                }
                else
                {
                    var h = (r.Height - 3f) / 2f;
                    Bar(new RectangleF(r.Left, r.Top, r.Width, h), _r.Throttle, Green, false, ghostThrottle);
                    Bar(new RectangleF(r.Left, r.Top + h + 3f, r.Width, h), _r.Brake, _red, false, ghostBrake);
                }
            }

            /// <param name="ghost">The ghost's pedal (0–1): a thin purple tick across the bar; NaN for none.</param>
            private void Bar(RectangleF r, float share, Color colour, bool upright, float ghost = float.NaN)
            {
                using (var b = new SolidBrush(_track.A > 0 ? _track : Color.FromArgb(50, 255, 255, 255))) _g.FillRectangle(b, r);
                share = Math.Max(0f, Math.Min(1f, share));
                var lit = upright ? new RectangleF(r.Left, r.Bottom - r.Height * share, r.Width, r.Height * share) : new RectangleF(r.Left, r.Top, r.Width * share, r.Height);
                using (var b = new SolidBrush(colour)) _g.FillRectangle(b, lit);
                if (float.IsNaN(ghost)) return;
                ghost = Math.Max(0f, Math.Min(1f, ghost));
                using (var p = new Pen(_ghostColour, 1.6f))
                {
                    if (upright)
                    {
                        var y = r.Bottom - r.Height * ghost;
                        _g.DrawLine(p, r.Left - 1.5f, y, r.Right + 1.5f, y);
                    }
                    else
                    {
                        var x = r.Left + r.Width * ghost;
                        _g.DrawLine(p, x, r.Top - 1.5f, x, r.Bottom + 1.5f);
                    }
                }
            }

            /// <summary>The small lines: RPM in numbers, power, boost and the clock, as asked; each with the ghost's.</summary>
            private List<Extra> Extras(bool withClock)
            {
                var lines = new List<Extra>();
                var g = _ghost;
                if (_d.showRpm) lines.Add(new Extra(RpmText, g.HasValue ? GhostRpm(g.Value) : null));
                if (_d.showPower) lines.Add(new Extra(PowerText, g.HasValue ? GhostPower(g.Value) : null));
                if (_d.showBoost) lines.Add(new Extra(BoostText, g.HasValue ? GhostBoost(g.Value) : null));
                if (withClock && ClockText is string clock) lines.Add(new Extra(clock));
                return lines;
            }

            private static string GhostRpm(GhostValues g) => ((int)Math.Round(g.Rpm / 10f) * 10).ToString("N0", CultureInfo.CurrentCulture);

            private string GhostPower(GhostValues g) => ((int)Math.Round(SpeedoMath.PowerIn(g.Power, _u.Power))).ToString(CultureInfo.InvariantCulture);

            private static string GhostBoost(GhostValues g) => g.Boost.ToString("0.0", CultureInfo.InvariantCulture);

            // ---- The layouts ----

            private float Measure(string s, Font font) => _g.MeasureString(s, font, PointF.Empty, StringFormat.GenericTypographic).Width;

            private void DrawRound(bool arc)
            {
                // Dial: a circle 300 wide. Arc: the same circle, cut at the bottom (258 tall).
                var centre = new PointF(150f, arc ? 148f : 150f);
                var outer = arc ? new RectangleF(4f, 4f, 292f, _h - 8f) : new RectangleF(4f, 4f, 292f, 292f);
                Plate(outer, circle: !arc && _d.Frame != SpeedoFrame.Angled);
                var radius = (arc ? 118f : 120f) - (_d.Frame == SpeedoFrame.Bezel ? 6f : 0f);
                var bandRadius = radius - _d.thickness / 2f;
                ArcBand(centre, bandRadius, _d.thickness, _d.startAngle, _d.sweepAngle, _share);
                if (_ghost.HasValue) GhostTip(centre, bandRadius + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * _ghostShare, 9f);
                var maxRpm = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                var scaleRadius = bandRadius - _d.thickness / 2f - 3f;
                if (_d.ticks || _d.tickNumbers)
                    Scale(centre, scaleRadius, _d.startAngle, _d.sweepAngle, maxRpm, 1000f, _d.tickNumbers, scaleRadius - (_d.ticks ? 22f : 10f),
                          v => ((int)(v / 1000f)).ToString(CultureInfo.InvariantCulture));
                var hasNeedle = _d.Needle != SpeedoNeedle.None;
                ShiftLights(new RectangleF(100f, centre.Y - 66f, 100f, 8f));

                // With a needle the speed sits below the middle (the needle's cap is in it) and the small
                // lines above it; without one, the speed is in the middle.
                var extras = Extras(withClock: false);
                if (hasNeedle)
                {
                    var small = FontFor(_d.Font, 12f, _d.italic);
                    for (var i = 0; i < Math.Min(2, extras.Count); i++)
                        Pieces(Line(extras.GetRange(i, 1), _dim), small, new RectangleF(90f, centre.Y - 50f + i * 15f, 120f, 15f), StringAlignment.Center);
                    extras.RemoveRange(0, Math.Min(2, extras.Count));
                }
                var speedSize = hasNeedle ? (arc ? 34f : 40f) : (arc ? 60f : 64f);
                var speedHeight = !_d.showSpeed ? 0f : Math.Min(110f, speedSize * _d.speedSize * 1.1f + (_d.showUnit ? speedSize * 0.3f : 0f));
                var speedTop = hasNeedle ? centre.Y + 14f : centre.Y - speedHeight * 0.62f;
                Speed(new RectangleF(50f, speedTop, 200f, speedHeight), speedSize);
                var clock = ClockText;
                if (clock != null) extras.Add(new Extra(clock));
                var line = Line(extras, _dim);
                var lineFont = FontFor(_d.Font, 11.5f, _d.italic);
                if (arc)
                {
                    // Between the arc's two ends: the small line, then the lights; the gear in a ring on the right.
                    var ring = 44f * Math.Min(1.3f, _d.gearSize);
                    Gear(new RectangleF(244f - ring, _h - 18f - ring, ring, ring), ring: true, arrowRight: false);
                    Pedals(new RectangleF(56f, _h - 60f, 14f, 40f), upright: true);
                    Lights(new RectangleF(90f, _h - 26f, 110f, 14f));
                    Pieces(line, lineFont, new RectangleF(70f, _h - 44f, 160f, 15f), StringAlignment.Center);
                }
                else
                {
                    var gearSize = hasNeedle ? 26f : 32f;
                    var gearHeight = gearSize * 1.15f;
                    var gearTop = Math.Max(speedTop + speedHeight + 4f, centre.Y + (hasNeedle ? 60f : 30f));
                    Gear(new RectangleF(150f - gearSize * 0.8f, gearTop, gearSize * 1.6f, gearHeight), ring: false);
                    Pedals(new RectangleF(150f - gearSize * 0.8f - 22f, gearTop + 2f, 12f, gearHeight - 4f), upright: true);
                    var lightsTop = gearTop + gearHeight + 6f;
                    Lights(new RectangleF(95f, lightsTop, 110f, 14f));
                    Pieces(line, lineFont, new RectangleF(90f, lightsTop + 16f, 120f, 15f), StringAlignment.Center);
                }
                if (hasNeedle) Needle(centre, scaleRadius - 4f, _d.startAngle + _d.sweepAngle * _share);
            }

            /// <summary>
            /// Legacy: the game's own speedometer, from the owner's prints of 2026-12-04 (16:9, km/h), drawn
            /// by the app with Windows' fonts. Measured on the prints, as parts of the arc's radius R: the
            /// thousands at 0.87 R, the needle from 0.58 R to the arc, LC and ABS between 0.34 and 0.53 R
            /// over the gear's ring (0.235 R), the unit under the arc's right end and the speed's three
            /// digits down to the bottom, the leading zeros dim. The dial ends at the next thousand over the
            /// max RPM, and the red zone runs from the design's share of the max to that end.
            /// </summary>
            private void DrawLegacy()
            {
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var c = new PointF(150f, 150f);
                const float R = 138f;
                var rect = new RectangleF(c.X - R, c.Y - R, R * 2f, R * 2f);
                var maxRpm = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                var thousands = Math.Max(1, (int)Math.Ceiling(maxRpm / 1000f - 0.001f));
                var dialMax = thousands * 1000f;
                var redFrom = maxRpm * _redShare;
                float Degrees(float rpm) => _d.startAngle + _d.sweepAngle * Math.Max(0f, Math.Min(1.02f, rpm / dialMax));
                var start = _d.startAngle;
                var end = _d.startAngle + _d.sweepAngle;
                var redAngle = Math.Min(end, Degrees(redFrom));

                // The arc: grey up to the red zone, bright at its start; the red zone thicker, cut at each thousand.
                using (var p = new Pen(_track, 2.8f)) _g.DrawArc(p, rect, start, Math.Max(0.1f, redAngle - start));
                var bright = Math.Min(redAngle - start, _d.sweepAngle * 0.16f);
                const int steps = 16;
                for (var i = 0; i < steps; i++)
                    using (var p = new Pen(Lerp(Alpha(_text, 0.95f), _track, i / (steps - 1f)), 3.2f))
                        _g.DrawArc(p, rect, start + bright * i / steps, bright / steps + 0.4f);
                using (var p = new Pen(Red, 3.8f))
                {
                    var from = redAngle;
                    for (var k = 1; k <= thousands; k++)
                    {
                        var at = Degrees(k * 1000f);
                        if (at <= from + 0.5f) continue;
                        var to = k == thousands ? end : at - 0.9f;
                        if (to > from) _g.DrawArc(p, rect, from, to - from);
                        from = at + 0.9f;
                    }
                }

                // The thousands: a mark outside the arc (in the red zone, a stub inward) and the number inside, in
                // the wide face like the game's (the condensed one is for the speed and the gear).
                var wide = _d.Font == SpeedoFont.Condensed ? SpeedoFont.Wide : _d.Font;
                var numberFont = FontFor(wide, 16.5f, false);
                for (var k = 0; k <= thousands; k++)
                {
                    var rpm = k * 1000f;
                    var a = Degrees(rpm) * Math.PI / 180.0;
                    var red = rpm > redFrom;
                    if (_d.ticks)
                    {
                        if (red)
                            using (var p = new Pen(Red, 3.8f)) _g.DrawLine(p, Point(c, R + 1.9f, a), Point(c, R - 8f, a));
                        else
                            using (var p = new Pen(Lerp(_track, _text, 0.15f), 2.8f)) _g.DrawLine(p, Point(c, R - 1.5f, a), Point(c, R + 6.5f, a));
                        if (k < thousands)
                            for (var m = 1; m <= _d.minorTicks; m++)
                            {
                                var am = Degrees(rpm + 1000f * m / (_d.minorTicks + 1)) * Math.PI / 180.0;
                                using (var p = new Pen(_track, 1.2f)) _g.DrawLine(p, Point(c, R - 3f, am), Point(c, R + 2f, am));
                            }
                    }
                    if (_d.tickNumbers)
                    {
                        var at = Point(c, R * 0.87f, a);
                        Text(k.ToString(CultureInfo.InvariantCulture), numberFont, red ? Red : _dim, new RectangleF(at.X - 20f, at.Y - 9f, 40f, 18f), StringAlignment.Center);
                    }
                }
                if (_ghost.HasValue) GhostTip(c, R + 3f, Degrees(_ghost.Value.Rpm), 8f);

                // LC and ABS: two pieces of a ring over the gear. ABS lights with the app's ABS light. LC always
                // stays dark: what lights it in the game is not known (the owner's choice, 2026-12-04).
                if (_d.showAssists)
                {
                    LegacyChip(c, R, "LC", -39f, -2.5f, false);
                    LegacyChip(c, R, "ABS", 2.5f, 39f, _r.Abs);
                }
                if (_d.showShiftLights) ShiftLights(new RectangleF(100f, c.Y - R * 0.72f, 100f, 8f));

                // The gear in a ring, all in the shift colour when it is time to shift up.
                var ring = R * 0.235f;
                var gearBox = new RectangleF(c.X - ring, c.Y - ring, ring * 2f, ring * 2f);
                if (_d.showGear)
                {
                    var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r, _redShare);
                    var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                    using (var p = new Pen(shift ? _accent : Alpha(_dim, 0.85f), 2f)) _g.DrawEllipse(p, gearBox);
                    var gearFont = FontFor(_d.Font, R * 0.3f * _d.gearSize * pop, _d.italic);
                    Text(SpeedoMath.GearText(_r.Gear), gearFont, shift ? _accent : _text, gearBox, StringAlignment.Center);
                    GhostGear(gearBox, arrowRight: true);
                }

                // The unit under the arc's right end (the ghost's speed before it, in purple), then the speed.
                // The game's unit is wider than its digits: the condensed face, too tight for "KM/H", gives way to the wide one.
                var unitFont = FontFor(wide, R * 0.18f, _d.italic);
                var unitRight = c.X + R * 0.97f;
                var unit = _u.SpeedLabel.ToUpperInvariant();
                if (_d.showUnit) OnBaseline(unit, unitFont, _dim, unitRight, c.Y + R * 0.27f);
                if (GhostSpeedText is string ghostSpeed)
                    OnBaseline(ghostSpeed, unitFont, _ghostColour, _d.showUnit ? unitRight - Measure(unit, unitFont) * 1.15f - unitFont.Size * 0.4f : unitRight, c.Y + R * 0.27f);
                var extras = Line(Extras(withClock: true), _dim);
                Pieces(extras, FontFor(_d.Font, 12f, _d.italic), new RectangleF(c.X - R * 0.6f, c.Y - R * 0.74f, R * 1.2f, 15f), StringAlignment.Center);
                if (_d.showSpeed)
                {
                    // Cut, not rounded, like the game; three digits always, the zeros before the number dim. The
                    // digits have the same width, so the number drawn over the three lands on its own digits.
                    var value = Math.Min(999, (int)Math.Floor(Math.Max(0f, SpeedoMath.SpeedIn(_r.Speed, _u.Mph)) + 1e-3f));
                    var speedFont = FontFor(_d.Font, R * 0.84f * _d.speedSize, _d.italic);
                    var right = c.X + R * 0.86f;
                    var baseline = c.Y + R * 0.98f;
                    OnBaseline(value.ToString("000", CultureInfo.InvariantCulture), speedFont, Alpha(_text, 0.3f), right, baseline);
                    if (value > 0) OnBaseline(value.ToString(CultureInfo.InvariantCulture), speedFont, _text, right, baseline);
                }

                // The needle near the arc, light at the edge and fading inward, with a trail where it just was.
                if (_d.Needle != SpeedoNeedle.None)
                {
                    var now = Degrees(_r.Rpm);
                    if (!float.IsNaN(_r.TrailRpm))
                    {
                        var before = Degrees(_r.TrailRpm);
                        if (Math.Abs(before - now) > 0.4f)
                            for (var i = 8; i >= 1; i--)
                            {
                                var a = (now + (before - now) * i / 8f) * Math.PI / 180.0;
                                using (var p = new Pen(Alpha(_needle, 0.3f * (1f - i / 9f)), 4.5f))
                                    _g.DrawLine(p, Point(c, R * 0.6f, a), Point(c, R * 0.97f, a));
                            }
                    }
                    var na = now * Math.PI / 180.0;
                    var inner = Point(c, R * 0.58f, na);
                    var outer = Point(c, R - 1f, na);
                    using (var b = new LinearGradientBrush(inner, outer, Alpha(_needle, 0.35f), _needle))
                    using (var p = new Pen(b, 3.6f) { EndCap = LineCap.Round })
                        _g.DrawLine(p, inner, outer);
                }
            }

            /// <summary>A text ending at <paramref name="right"/>, sitting on <paramref name="baseline"/>.</summary>
            private void OnBaseline(string s, Font font, Color colour, float right, float baseline)
            {
                var family = font.FontFamily;
                var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
                Text(s, font, colour, new RectangleF(right - 1000f, baseline - ascent, 1000f, font.Size * 1.6f), StringAlignment.Far, StringAlignment.Near);
            }

            /// <summary>One of Legacy's two lights: a piece of a ring, from and to these angles (from 12 o'clock, clockwise).</summary>
            private void LegacyChip(PointF c, float radius, string text, float from, float to, bool on)
            {
                var outer = radius * 0.53f;
                var inner = radius * 0.34f;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(c.X - outer, c.Y - outer, outer * 2f, outer * 2f, from - 90f, to - from);
                    path.AddArc(c.X - inner, c.Y - inner, inner * 2f, inner * 2f, to - 90f, from - to);
                    path.CloseFigure();
                    // Off: a light grey veil, as in the prints over the dark sky and over the road.
                    using (var b = new SolidBrush(on ? Alpha(_text, 0.9f) : Color.FromArgb(52, 230, 230, 230))) _g.FillPath(b, path);
                }
                var mid = (from + to) / 2f;
                var at = Point(c, (outer + inner) / 2f, (mid - 90f) * Math.PI / 180.0);
                var state = _g.Save();
                _g.TranslateTransform(at.X, at.Y);
                _g.RotateTransform(mid * 0.55f);
                Text(text, FontFor(SpeedoFont.Wide, radius * 0.1f, false), on ? Color.FromArgb(0x10, 0x10, 0x10) : Alpha(_dim, 0.85f),
                     new RectangleF(-30f, -10f, 60f, 20f), StringAlignment.Center);
                _g.Restore(state);
            }

            private void DrawTwin()
            {
                // Two gauges on a 300 x 180 plate: speed on the left, RPM on the right; a row under them.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var radius = 62f;
                var left = new PointF(80f, 76f);
                var right = new PointF(220f, 76f);
                var maxSpeed = _u.Mph ? (_r.Speed * 2.24f > 190f ? 250f : 200f) : (_r.Speed * 3.6f > 300f ? 400f : 320f);
                var speedShare = Math.Min(1.02f, SpeedoMath.SpeedIn(_r.Speed, _u.Mph) / maxSpeed);
                foreach (var (centre, isSpeed) in new[] { (left, true), (right, false) })
                {
                    if (_d.Frame == SpeedoFrame.Bezel)
                        Bezel(new RectangleF(centre.X - radius - 6f, centre.Y - radius - 6f, (radius + 6f) * 2f, (radius + 6f) * 2f), true, radius + 6f);
                    var band = radius - _d.thickness / 2f - 2f;
                    var scaleRadius = band - _d.thickness / 2f - 2f;
                    if (isSpeed)
                    {
                        // The speed has no red zone: a plain fill and its own scale.
                        var rect = new RectangleF(centre.X - band, centre.Y - band, band * 2f, band * 2f);
                        if (_track.A > 0) using (var p = new Pen(_track, _d.thickness)) _g.DrawArc(p, rect, _d.startAngle, _d.sweepAngle);
                        if (_d.Fill != SpeedoFill.Ticks && speedShare > 0.001f)
                            using (var p = new Pen(_low, _d.thickness)) _g.DrawArc(p, rect, _d.startAngle, _d.sweepAngle * Math.Min(1f, speedShare));
                        Scale(centre, scaleRadius, _d.startAngle, _d.sweepAngle, maxSpeed, _u.Mph ? 20f : 40f, _d.tickNumbers, scaleRadius - 13f,
                              v => ((int)v).ToString(CultureInfo.InvariantCulture), redZone: false, numberEvery: 2, numberSize: 9f);
                        if (_ghost.HasValue)
                        {
                            var ghostShare = Math.Max(0f, Math.Min(1.02f, SpeedoMath.SpeedIn(_ghost.Value.Speed, _u.Mph) / maxSpeed));
                            GhostTip(centre, band + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * ghostShare, 7f);
                        }
                        if (_d.showSpeed)
                        {
                            Text(SpeedText, FontFor(_d.Font, 18f * Math.Min(1.4f, _d.speedSize), _d.italic), _text, new RectangleF(centre.X - 30f, centre.Y + 18f, 60f, 22f), StringAlignment.Center);
                            var row = new List<Piece>();
                            if (_d.showUnit) row.Add(new Piece(_u.SpeedLabel, _dim, 0f));
                            if (GhostSpeedText is string ghost) row.Add(new Piece(ghost, _ghostColour, row.Count == 0 ? 0f : 0.5f));
                            Pieces(row, FontFor(_d.Font, 9f, _d.italic), new RectangleF(centre.X - 30f, centre.Y + 39f, 60f, 12f), StringAlignment.Center);
                        }
                        Needle(centre, scaleRadius - 6f, _d.startAngle + _d.sweepAngle * speedShare);
                    }
                    else
                    {
                        ArcBand(centre, band, _d.thickness, _d.startAngle, _d.sweepAngle, _share);
                        if (_ghost.HasValue) GhostTip(centre, band + _d.thickness / 2f + 1f, _d.startAngle + _d.sweepAngle * _ghostShare, 7f);
                        Scale(centre, scaleRadius, _d.startAngle, _d.sweepAngle, _r.MaxRpm > 0f ? _r.MaxRpm : 8000f, 1000f, _d.tickNumbers, scaleRadius - 13f,
                              v => ((int)(v / 1000f)).ToString(CultureInfo.InvariantCulture), numberSize: 9f);
                        Gear(new RectangleF(centre.X - 15f, centre.Y + 16f, 30f, 26f), ring: false);
                        Needle(centre, scaleRadius - 6f, _d.startAngle + _d.sweepAngle * _share);
                    }
                }
                ShiftLights(new RectangleF(112f, _h - 42f, 76f, 7f));
                Lights(new RectangleF(100f, _h - 28f, 100f, 14f));
                Pedals(new RectangleF(16f, _h - 27f, 60f, 12f), upright: false);
                Pieces(Line(Extras(withClock: true), _dim), FontFor(_d.Font, 11f, _d.italic), new RectangleF(196f, _h - 29f, 90f, 16f), StringAlignment.Far);
            }

            private void DrawBar()
            {
                // 300 x 108: shift lights, the RPM band (and the pedals under it), then gear, speed and lights.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var top = 10f;
                if (_d.showShiftLights)
                {
                    ShiftLights(new RectangleF(14f, top, 272f, 9f));
                    top += 14f;
                }
                var thick = Math.Max(5f, Math.Min(22f, _d.thickness * 1.1f));
                LineBand(new RectangleF(14f, top + 2f, 272f, thick), false, _share);
                GhostLine(new RectangleF(14f, top + 2f, 272f, thick), false);
                top += thick + 2f;
                if (_d.showPedals)
                {
                    Pedals(new RectangleF(14f, top + 3f, 272f, 7f), upright: false);
                    top += 10f;
                }
                var rowTop = top + 8f;
                var rowHeight = Math.Max(20f, _h - rowTop - 10f);
                var gearWidth = rowHeight * 0.9f;
                Gear(new RectangleF(14f, rowTop, gearWidth, rowHeight), ring: false);
                var x = 14f + gearWidth + (_d.showShiftArrow ? 24f : 12f);
                if (_d.showSpeed)
                {
                    var font = FontFor(_d.Font, rowHeight * 1.05f * _d.speedSize, _d.italic);
                    var width = Measure(SpeedText, font);
                    Text(SpeedText, font, _text, new RectangleF(x, rowTop - rowHeight * 0.1f, width + 4f, rowHeight * 1.2f), StringAlignment.Near);
                    if (_d.showUnit)
                        Text(_u.SpeedLabel, FontFor(_d.Font, 11f, _d.italic), _dim, new RectangleF(x + width + 4f, rowTop + rowHeight - 14f, 40f, 14f), StringAlignment.Near);
                    // The ghost's speed above the unit (in the unit's place without it).
                    if (GhostSpeedText is string ghost)
                        Text(ghost, FontFor(_d.Font, 11f, _d.italic), _ghostColour, new RectangleF(x + width + 4f, rowTop + rowHeight - (_d.showUnit ? 28f : 14f), 40f, 14f), StringAlignment.Near);
                }
                var lines = Extras(withClock: true);
                for (var i = 0; i < Math.Min(2, lines.Count); i++)
                    Pieces(Line(lines.GetRange(i, 1), _dim), FontFor(_d.Font, 11f, _d.italic), new RectangleF(186f, rowTop + i * 14f, 100f, 14f), StringAlignment.Far);
                Lights(new RectangleF(204f, rowTop + rowHeight - 14f, 84f, 14f), alignRight: true);
            }

            private void DrawColumn()
            {
                // 300 x 630: the speed on top, then the gear, the RPM column and the lights.
                Plate(new RectangleF(4f, 4f, 292f, _h - 8f), circle: false);
                Speed(new RectangleF(10f, 18f, 280f, 120f), 92f);
                Gear(new RectangleF(95f, 150f, 110f, 92f), ring: false);
                var lines = Extras(withClock: true);
                var bandTop = 262f;
                if (lines.Count > 0)
                {
                    Pieces(Line(lines, _dim), FontFor(_d.Font, 17f, _d.italic), new RectangleF(10f, 252f, 280f, 22f), StringAlignment.Center);
                    bandTop += 24f;
                }
                if (_d.showShiftLights)
                {
                    ShiftLights(new RectangleF(30f, bandTop, 240f, 14f));
                    bandTop += 22f;
                }
                var bandBottom = _h - 70f;
                var w = Math.Max(30f, Math.Min(110f, _d.thickness * 6f));
                LineBand(new RectangleF(150f - w / 2f, bandTop, w, bandBottom - bandTop), true, _share);
                GhostLine(new RectangleF(150f - w / 2f, bandTop, w, bandBottom - bandTop), true);
                Pedals(new RectangleF(150f + w / 2f + 16f, bandTop, 30f, bandBottom - bandTop), upright: true);
                Lights(new RectangleF(30f, _h - 52f, 240f, 28f));
            }

            private void DrawDigital()
            {
                // 300 x 150: shift lights, speed | gear | rpm, a thin RPM line, lights and clock. The number on
                // the right follows "RPM as a number" (the owner, 2026-12-04: it changed nothing here): off, the
                // power or boost takes its place, or the speed and gear move to the middle when there is none.
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                ShiftLights(new RectangleF(14f, 10f, 272f, 13f));
                var numbers = new List<(string Value, string Label, Color Colour, string? Ghost)>();
                var g = _ghost;
                if (_d.showRpm)
                    numbers.Add((((int)Math.Round(_r.Rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture), "rpm", InRed ? Red : _text,
                                 g.HasValue ? ((int)Math.Round(g.Value.Rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture) : null));
                if (_d.showPower)
                    numbers.Add((((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture), _u.PowerLabel, _text,
                                 g.HasValue ? GhostPower(g.Value) : null));
                if (_d.showBoost) numbers.Add((_r.Boost.ToString("0.0", CultureInfo.InvariantCulture), "psi", _text, g.HasValue ? GhostBoost(g.Value) : null));
                if (numbers.Count == 0)
                {
                    Gear(new RectangleF(175f, 30f, 76f, 78f), ring: false);
                    Speed(new RectangleF(49f, 30f, 120f, 78f), 48f);
                }
                else
                {
                    Gear(new RectangleF(112f, 30f, 76f, 78f), ring: false);
                    Speed(new RectangleF(10f, 30f, 96f, 78f), 48f);
                    var right = new RectangleF(200f, 30f, 90f, 78f);
                    var (value, label, colour, ghost) = numbers[0];
                    Text(value, FontFor(_d.Font, 30f, _d.italic), colour, new RectangleF(right.X, right.Y + 6f, right.Width, 40f), StringAlignment.Center);
                    Pieces(Line(new List<Extra> { new Extra(label, ghost) }, _dim), FontFor(_d.Font, 11f, _d.italic), new RectangleF(right.X, right.Y + 46f, right.Width, 14f), StringAlignment.Center);
                    var more = new List<Extra>();
                    for (var i = 1; i < numbers.Count; i++) more.Add(new Extra(numbers[i].Value + " " + numbers[i].Label, numbers[i].Ghost));
                    Pieces(Line(more, _dim), FontFor(_d.Font, 10.5f, _d.italic), new RectangleF(right.X - 6f, right.Y + 62f, right.Width + 12f, 14f), StringAlignment.Center);
                }
                LineBand(new RectangleF(14f, 114f, 272f, Math.Max(4f, Math.Min(10f, _d.thickness * 0.6f))), false, _share);
                GhostLine(new RectangleF(14f, 114f, 272f, Math.Max(4f, Math.Min(10f, _d.thickness * 0.6f))), false);
                Lights(new RectangleF(14f, 128f, 120f, 14f), alignLeft: true);
                Pedals(new RectangleF(144f, 129f, 40f, 12f), upright: false);
                if (ClockText is string clock)
                    Text(clock, FontFor(_d.Font, 12f, _d.italic), _dim, new RectangleF(190f, 127f, 96f, 16f), StringAlignment.Far);
            }
        }
    }

    /// <summary>
    /// The needle's easing between packets: the shown RPM and speed walk toward the last reading a bit
    /// each picture (more slowly with more smoothing), so the needle moves at the screen's rate, not the
    /// game's packet rate.
    /// </summary>
    internal sealed class SpeedoAnimator
    {
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private double _last = -1;
        private float _rpm;
        private float _speed;
        private int _car = -1;
        private bool _hadGhost;
        private float _ghostRpm;
        private float _ghostSpeed;
        private float _trail = float.NaN;

        public double Time => _clock.Elapsed.TotalSeconds;

        public SpeedoReading Step(SpeedoReading target, float smoothing)
        {
            var now = Time;
            var dt = _last < 0 ? 1.0 : Math.Min(0.5, now - _last);
            _last = now;
            if (target.CarOrdinal != _car)
            {
                _car = target.CarOrdinal;
                _rpm = target.Rpm;
                _speed = target.Speed;
                _trail = float.NaN;
            }
            var k = 1f - (float)Math.Pow(Math.Max(0.0, Math.Min(0.95, smoothing)), dt * 60.0);
            _rpm += (target.Rpm - _rpm) * k;
            _speed += (target.Speed - _speed) * Math.Min(1f, k * 1.4f);
            var shown = target.Clone();
            shown.Rpm = _rpm;
            shown.Speed = _speed;
            // Where the needle was about 0.1 s ago: the Legacy needle's trail.
            if (float.IsNaN(_trail) || dt >= 0.5) _trail = _rpm;
            _trail += (_rpm - _trail) * (1f - (float)Math.Exp(-dt / 0.09));
            shown.TrailRpm = _trail;
            // The ghost's tip eases like the needle, so the two keep their distance; it starts where it appears.
            if (target.Ghost is GhostValues ghost)
            {
                if (!_hadGhost)
                {
                    _ghostRpm = ghost.Rpm;
                    _ghostSpeed = ghost.Speed;
                }
                _ghostRpm += (ghost.Rpm - _ghostRpm) * k;
                _ghostSpeed += (ghost.Speed - _ghostSpeed) * Math.Min(1f, k * 1.4f);
                ghost.Rpm = _ghostRpm;
                ghost.Speed = _ghostSpeed;
                shown.Ghost = ghost;
            }
            _hadGhost = target.Ghost.HasValue;
            return shown;
        }
    }
}
