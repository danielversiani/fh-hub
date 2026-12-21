using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The G-force radar (the owner, 2026-12-11: "eu gosto bastante da estética que o forza companion usa"),
    /// from <see cref="Frame.GForce"/>. The Classic look is FH Companion's "Classic circle" drawn by our own
    /// code (MIT, credited in THIRD_PARTY_NOTICES; its look, colours and numbers, no code): a dark round
    /// plate in a metal bezel, dotted rings with a solid outer one and the axes, the scale, the direction
    /// names, the car's records as an amber area with ticks and numbers, the trail of the last seconds, the
    /// dot coloured by the G (amber, then red, near the car's limit, when the bezel lights up too) and the
    /// combined G under the centre. The Minimal look keeps only a faint plate, the rings and the dot. The
    /// plate takes the colour and opacity of the box's own background; there is no box behind it.
    /// </summary>
    internal static partial class BoxPainter
    {
        // FH Companion's "Classic circle" plate colours (its GMeterDesign defaults).
        private static readonly Color GBezel = Color.FromArgb(0x50, 0x5A, 0x66);
        private static readonly Color GGrid = Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF);
        private static readonly Color GText = Color.FromArgb(0xF5, 0xF7, 0xFA);
        private static readonly Color GDim = Color.FromArgb(0x8B, 0x95, 0xA3);
        // The meanings take the player's colours (2026-12-21; they were FH Companion's fixed blue, amber and green-to-red,
        // which the colour-blind palette did not reach): the trail the "cold" colour, the records' area and the near-limit
        // the warning, the ramp good-warning-bad (the warning halfway, so a green-red mix never goes muddy brown).
        private static Color GTrail => Cold;
        private static Color GEnvelope => Warn;
        private static Color GLow => Good;
        private static Color GMid => Warn;
        private static Color GHigh => Bad;
        private static Color GNear => Warn;
        private static Color GLimit => Bad;
        // The records' numbers: the records' area colour, a touch lighter to read on the dark plate.
        private static Color GRecord => Blend(Warn, Color.White, 0.15f);

        /// <summary>The radar: the kept still layer, then what moves (limit glow, trail, dot, combined G).</summary>
        private static void GForce(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            if (_cards && Options.GForceLook != GForceLook.Minimal)
            {
                CardGForce(g, r, f, style);
                return;
            }
            var reading = f.GForce ?? GForceReading.None;
            var minimal = Options.GForceLook == GForceLook.Minimal;
            var felt = Options.gforceFelt;
            var scale = Math.Max(0.25f, reading.ScaleFor(Options.GForceScale));
            // A circle as big as the box's short side, centred on a whole pixel so the axes stay sharp.
            var size = Math.Max(16f, Math.Min(r.Width, r.Height) - 1f);
            var c = new PointF(r.Left + (float)Math.Floor(r.Width / 2f), r.Top + (float)Math.Floor(r.Height / 2f));
            var outer = size / 2f;
            // FH Companion keeps 7% of the width between the grid and the plate's edge, for the bezel.
            var radius = outer * (minimal ? 0.9f : 0.86f);
            var envelope = !minimal && Options.gforceEnvelope && reading.Limit > 0f && reading.Envelope.Length == GForceTracker.Sectors;
            var peaks = !minimal && Options.gforcePeaks;

            // Everything that changes only with the scale, the look or a new record is kept as one picture.
            var key = string.Concat(new[]
            {
                minimal ? "m" : "c", felt ? "|f|" : "|a|", scale.ToString("R", CultureInfo.InvariantCulture), "|", T.Get("gforce.accel"),
                "|", style.fill, "|", style.colour, "|", style.opacity.ToString("R", CultureInfo.InvariantCulture), "|", style.border ? style.borderColour : "-",
                // The gradient (2026-12-15) on the plate.
                "|", style.gradient, "|", style.Gradient == BoxGradient.Solid ? "" : style.colour2,
                "|", style.borderWidth.ToString("R", CultureInfo.InvariantCulture), _shadow ? "|s" : "|n",
                envelope ? "|e" + GForceEnvelopeHash(reading.Envelope).ToString(CultureInfo.InvariantCulture) : "|-",
                peaks ? "|p" + GForceHundredths(reading.Right) + "," + GForceHundredths(reading.Left) + "," + GForceHundredths(reading.Accel) + "," + GForceHundredths(reading.Brake) : "|-",
                style.Picture != null ? "|pic" : "|-",
                // The records' colour is the player's warning colour (2026-12-21).
                "|", Options.warnColour ?? "",
            });
            // With a background picture (2026-12-14) the plate is drawn here, with the picture's frame of the moment, and the
            // kept layer goes over it without one: the layer stays kept while an animation moves.
            if (style.Picture != null) GForcePlate(g, c, size, minimal, style);
            DrawKept(g, "gforce", r, key, kg => GForceStill(kg, c, size, radius, scale, felt, minimal, style, reading, envelope, peaks));

            PointF At(float x, float z) => GForceAt(c, radius, scale, felt, x, z);

            // Near the car's limit the bezel lights up and the plate takes a tint (FH Companion's rule).
            var nearness = reading.Valid && reading.LimitKnown ? reading.Nearness : 0f;
            if (nearness >= 0.85f)
            {
                var strength = Math.Min(1f, (nearness - 0.85f) / 0.15f);
                var limit = GForceLimitColour(nearness);
                var bezel = GForceBezelWidth(outer);
                var ring = minimal ? radius : GForceBezelMiddle(outer);
                if (!minimal)
                    using (var tint = new SolidBrush(Color.FromArgb((int)(55 * strength), limit)))
                        g.FillEllipse(tint, GForceCircle(c, ring - bezel / 2f));
                using (var pen = new Pen(Color.FromArgb((int)(235 * strength), limit), minimal ? Math.Max(2f, size * 0.014f) : bezel))
                    g.DrawEllipse(pen, GForceCircle(c, ring));
            }

            if (!reading.Valid)
            {
                if (!minimal) GForceCombined(g, c, size, radius, "–", PointF.Empty, 0f);
                return;
            }

            // The trail: up to 12 pieces, each as see-through as its oldest point is old.
            if (!minimal && Options.gforceTrail && reading.Trail.Length > 1)
            {
                var seconds = (float)Math.Max(BoxOptions.MinTrailSeconds, Math.Min(BoxOptions.MaxTrailSeconds, Options.gforceTrailSeconds));
                var trail = reading.Trail;
                var start = 0;
                while (start < trail.Length && trail[start].Age > seconds) start++;
                var count = trail.Length - start;
                if (count > 1)
                {
                    var pieces = Math.Min(12, count - 1);
                    using (var pen = new Pen(GTrail, Math.Max(1.2f, size * 0.009f)) { LineJoin = LineJoin.Round })
                        for (var s = 0; s < pieces; s++)
                        {
                            var from = start + s * (count - 1) / pieces;
                            var to = start + (s + 1) * (count - 1) / pieces;
                            if (to <= from) continue;
                            var points = new PointF[to - from + 1];
                            for (var i = from; i <= to; i++) points[i - from] = At(trail[i].X, trail[i].Z);
                            pen.Color = Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * (1f - trail[from].Age / seconds)))), GTrail);
                            g.DrawLines(pen, points);
                        }
                }
            }

            var dot = At(reading.X, reading.Z);
            var dotRadius = Math.Max(3f, size * (minimal ? 0.045f : 0.035f));

            // The combined G under the centre, under the dot (it fades while the dot sits on it).
            if (!minimal) GForceCombined(g, c, size, radius, reading.Combined.ToString("0.00", T.Culture), dot, dotRadius);

            // The dot, with FH Companion's soft glow in the Classic look and a dark rim to read over anything.
            var colour = GForceDotColour(reading, scale, nearness);
            using (var b = new SolidBrush(colour))
            {
                if (!minimal)
                    for (var i = 3; i >= 1; i--)
                    {
                        // Its glow of 0.3: three rings, fainter outwards.
                        b.Color = Color.FromArgb((int)(255 * 0.042f * (4 - i)), colour);
                        var rr = dotRadius * (1f + i * 0.55f);
                        g.FillEllipse(b, dot.X - rr, dot.Y - rr, rr * 2f, rr * 2f);
                    }
                b.Color = colour;
                g.FillEllipse(b, dot.X - dotRadius, dot.Y - dotRadius, dotRadius * 2f, dotRadius * 2f);
            }
            using (var pen = new Pen(Color.FromArgb(128, 0, 0, 0), Math.Max(1f, dotRadius * 0.18f)))
                g.DrawEllipse(pen, dot.X - dotRadius, dot.Y - dotRadius, dotRadius * 2f, dotRadius * 2f);
        }

        /// <summary>
        /// The dot's colour: green, yellow halfway, red at the end of the scale with the option on (white
        /// off); from 85% of the car's record in that direction it turns to the limit colour, fully at 95%.
        /// </summary>
        private static Color GForceDotColour(GForceReading reading, float scale, float nearness)
        {
            Color colour;
            if (Options.gforceColourByG)
            {
                var t = Math.Max(0f, Math.Min(1f, reading.Combined / scale));
                // In a card, the player's own colours (2026-12-19).
                if (_cards) colour = t < 0.5f ? Blend(Good, Warn, t * 2f) : Blend(Warn, Bad, (t - 0.5f) * 2f);
                else colour = t < 0.5f ? Blend(GLow, GMid, t * 2f) : Blend(GMid, GHigh, (t - 0.5f) * 2f);
            }
            else colour = Color.White;
            return nearness < 0.85f ? colour : Blend(colour, GForceLimitColour(nearness), Math.Min(1f, (nearness - 0.85f) / 0.1f));
        }

        /// <summary>The limit colour: amber up to 95% of the record, red at 100% or more, mixed between.</summary>
        private static Color GForceLimitColour(float nearness) => Blend(_cards ? Warn : GNear, _cards ? Bad : GLimit, Math.Max(0f, Math.Min(1f, (nearness - 0.95f) / 0.05f)));

        /// <summary>Where the combined G's value ends and its unit's top sit, measured once for a size (the font metrics cost).</summary>
        private sealed class GForceNumber
        {
            public float Size;
            public string Separator = "";
            /// <summary>The typeface it was measured in: the player's, the cards' or the app's own.</summary>
            public string Font = "";
            public float Width, UnitWidth, Ascent, UnitAscent;
        }

        private static GForceNumber? _gforceNumber;

        /// <summary>
        /// The combined G under the centre, where FH Companion writes it: the value in Bahnschrift, the unit
        /// small and dim on its baseline. It ends at a fixed place (as wide as "0.00"), so it does not move as
        /// it changes; while the dot sits on it, it fades, so the dot stays easy to see.
        /// </summary>
        private static void GForceCombined(Graphics g, PointF c, float size, float radius, string value, PointF dot, float dotRadius)
        {
            var font = Display(Math.Max(9f, size * 0.088f));
            var unit = SpeedoPainter.FontFor(SpeedoFont.Condensed, Math.Max(7f, size * 0.05f * TextScale), false);
            var separator = T.Culture.NumberFormat.NumberDecimalSeparator;
            var m = _gforceNumber;
            // The font really drawn: the app's own is another one in a card (2026-12-19).
            var family = font.Name + "|" + font.Size.ToString("R", CultureInfo.InvariantCulture);
            if (m == null || m.Size != size || m.Separator != separator || m.Font != family)
            {
                m = new GForceNumber
                {
                    Size = size,
                    Separator = separator,
                    Font = family,
                    Width = g.MeasureString("0" + separator + "00", font, PointF.Empty, StringFormat.GenericTypographic).Width,
                    UnitWidth = g.MeasureString("G", unit, PointF.Empty, StringFormat.GenericTypographic).Width,
                    Ascent = font.FontFamily.GetCellAscent(font.Style) * font.Size / font.FontFamily.GetEmHeight(font.Style),
                    UnitAscent = unit.FontFamily.GetCellAscent(unit.Style) * unit.Size / unit.FontFamily.GetEmHeight(unit.Style),
                };
                _gforceNumber = m;
            }
            var gap = size * 0.012f;
            var left = c.X - (m.Width + gap + m.UnitWidth) / 2f;
            var top = c.Y + radius * 0.4f;
            var baseline = top + m.Ascent;
            // The digits' ink, roughly: from the cap height down to the baseline.
            var ink = new RectangleF(left, baseline - m.Ascent * 0.72f, m.Width + gap + m.UnitWidth, m.Ascent * 0.72f);
            var alpha = 1f;
            if (dotRadius > 0f)
            {
                // From 30% with the dot on the digits to whole two dots away: smooth, so a dot shaking at the edge never flickers it.
                var dx = Math.Max(ink.Left - dot.X, Math.Max(0f, dot.X - ink.Right));
                var dy = Math.Max(ink.Top - dot.Y, Math.Max(0f, dot.Y - ink.Bottom));
                var away = (float)Math.Sqrt(dx * dx + dy * dy);
                alpha = 0.3f + 0.7f * Math.Max(0f, Math.Min(1f, (away - dotRadius * 0.5f) / (dotRadius * 1.5f)));
            }
            GForceWrite(g, value, font, Color.FromArgb((int)(255 * alpha), GText), new RectangleF(left - m.Width, top, m.Width * 2f, font.Height), StringAlignment.Far, top: true);
            GForceWrite(g, "G", unit, Color.FromArgb((int)(255 * alpha), GDim), new RectangleF(left + m.Width + gap, baseline - m.UnitAscent, m.UnitWidth * 3f, unit.Height),
                        StringAlignment.Near, top: true);
        }

        /// <summary>
        /// The plate: the box's background as a disc, a soft shadow, or nothing; and the box's background picture inside
        /// the disc (2026-12-14), under the shadow.
        /// </summary>
        private static void GForcePlate(Graphics g, PointF c, float size, bool minimal, BoxStyle style)
        {
            var outer = size / 2f;
            var disc = GForceCircle(c, outer);
            if (style.Fill == BoxFill.Box && style.IsCards)
                using (var round = new GraphicsPath())
                {
                    // The card's face (2026-12-19) as a disc, at the box's opacity: the card's own colours, never the player's.
                    round.AddEllipse(disc);
                    BoxBackground.FillCard(g, round, disc, style.opacity * (minimal ? 0.62f : 1f), 1f);
                }
            else if (style.Fill == BoxFill.Box && style.Gradient != BoxGradient.Solid)
                using (var round = new GraphicsPath())
                {
                    // The gradient (2026-12-15), as the other boxes' background.
                    round.AddEllipse(disc);
                    BoxBackground.FillColour(g, round, disc, style, minimal ? 0.62f : 1f);
                }
            else if (style.Fill == BoxFill.Box)
            {
                var colour = SpeedoPainter.ColourOf(style.colour);
                var alpha = (int)(colour.A * style.opacity * (minimal ? 0.62f : 1f));
                using (var b = new SolidBrush(Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), colour.R, colour.G, colour.B)))
                    g.FillEllipse(b, disc);
            }
            if (style.Picture != null)
                using (var round = new GraphicsPath())
                {
                    round.AddEllipse(disc);
                    ImageArt.PaintBackground(g, round, style.Picture);
                }
            if (style.Fill == BoxFill.Shadow) BoxBackground.Paint(g, RectangleF.Inflate(disc, outer * 0.1f, outer * 0.1f), style, picture: false);
        }

        /// <summary>
        /// The still layer: the plate (the box's background as a disc, a soft shadow, or nothing), the rings and
        /// axes, and in the Classic look the bezel, the records' area, the records' ticks on the axes, the scale
        /// and the direction names with their records. The Minimal look's plate is fainter, and its outer ring
        /// takes the box's border colour and width.
        /// </summary>
        private static void GForceStill(Graphics g, PointF c, float size, float radius, float scale, bool felt, bool minimal, BoxStyle style,
                                        GForceReading reading, bool envelope, bool peaks)
        {
            var outer = size / 2f;
            if (style.Picture == null) GForcePlate(g, c, size, minimal, style);
            if (!minimal) GForceBezel(g, c, outer);

            // The rings: dotted every step, the outer one solid at the scale, and the axes. In the Minimal look
            // the outer ring is the plate's only edge: it takes the box's border colour and width when it has one.
            var step = GForceStep(scale);
            var line = Math.Max(1f, size * 0.004f);
            var grid = minimal ? Color.FromArgb(0x3A, 255, 255, 255) : GGrid;
            // A card (2026-12-19) has no border: its ring keeps the grid's colour.
            var border = minimal && style.Fill == BoxFill.Box && !style.IsCards && style.border && style.borderWidth > 0f;
            if (_shadow)
                // Over the game with a faint plate or none: a soft dark line under the solid ones, to read over a bright sky.
                using (var under = new Pen(Color.FromArgb(45, 0, 0, 0), line + 2f))
                    GForceGrid(g, c, radius, scale, step, under, null, under);
            using (var solid = new Pen(grid, line))
            using (var dotted = _cards ? DottedPen(Color.FromArgb(90, CardText), Math.Max(1.2f, size * 0.009f)) : new Pen(Color.FromArgb(grid.A * 6 / 10, grid), line) { DashStyle = DashStyle.Dot })
            using (var edge = border ? new Pen(SpeedoPainter.ColourOf(style.borderColour), Math.Max(line, style.borderWidth)) : null)
                GForceGrid(g, c, radius, scale, step, solid, dotted, edge ?? solid);
            if (minimal) return;

            PointF At(float x, float z) => GForceAt(c, radius, scale, felt, x, z);

            // The records' area: the most the car held in each direction (FH Companion skips the empty sectors).
            if (envelope)
            {
                var points = new PointF[GForceTracker.Sectors];
                var n = 0;
                for (var i = 0; i < GForceTracker.Sectors; i++)
                {
                    // In hundredths, as the kept layer's key has it: the picture never lags what it would draw.
                    var v = GForceHundredths(reading.Envelope[i]) / 100f;
                    if (v <= 0.02f) continue;
                    var a = GForceTracker.SectorAngle(i);
                    points[n++] = At((float)(v * Math.Cos(a)), (float)(v * Math.Sin(a)));
                }
                if (n >= 3)
                {
                    if (n < points.Length) Array.Resize(ref points, n);
                    using (var b = new SolidBrush(Color.FromArgb(0x24, GEnvelope))) g.FillPolygon(b, points);
                    using (var pen = new Pen(Color.FromArgb(0x70, GEnvelope), Math.Max(1f, size * 0.006f)) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, points);
                }
            }

            // The records on the axes: a short amber tick across the axis where each one reaches.
            var tick = radius * 0.05f;
            if (peaks)
                using (var pen = new Pen(Color.FromArgb(0xC0, GEnvelope), Math.Max(1.5f, size * 0.008f)))
                {
                    void Tick(float record, float x, float z)
                    {
                        var value = GForceHundredths(record) / 100f;
                        if (value < 0.05f) return;
                        var p = At(x * value, z * value);
                        if (x != 0f) g.DrawLine(pen, p.X, p.Y - tick, p.X, p.Y + tick);
                        else g.DrawLine(pen, p.X - tick, p.Y, p.X + tick, p.Y);
                    }
                    Tick(reading.Right, 1f, 0f);
                    Tick(reading.Left, -1f, 0f);
                    Tick(reading.Accel, 0f, 1f);
                    Tick(reading.Brake, 0f, -1f);
                }

            // Too small to read anything more: the plate, the rings, the records and the dot say enough.
            if (size < 120f) return;

            // The scale, inside each ring along the upper right diagonal, from the outer ring inwards while they fit.
            var scaleFont = SpeedoPainter.FontFor(SpeedoFont.Condensed, Math.Max(6.5f, size * 0.04f * TextScale), false);
            var last = RectangleF.Empty;
            var lastRing = float.MaxValue;
            var rings = GForceRings(scale, step);
            for (var i = rings - 1; i >= 0; i--)
            {
                var value = i == rings - 1 ? scale : step * (i + 1);
                var rr = value / scale * radius;
                var text = value.ToString("0.##", T.Culture);
                var w = g.MeasureString(text, scaleFont, PointF.Empty, StringFormat.GenericTypographic).Width;
                var corner = new PointF(c.X + rr * 0.7071f - radius * 0.02f, c.Y - rr * 0.7071f + radius * 0.02f);
                var area = new RectangleF(corner.X - w, corner.Y, w, scaleFont.Height * 0.85f);
                if (lastRing - rr < radius * 0.18f || area.Left < c.X + radius * 0.03f || area.IntersectsWith(last)) continue;
                GForceWrite(g, text, scaleFont, GDim, area, StringAlignment.Far, top: true, halo: true);
                last = area;
                lastRing = rr;
            }

            // The direction names at the rim, each with this car's record beside it, on either side of its axis:
            // what the car does when the dot goes there, and the most it held doing it.
            var labelFont = SpeedoPainter.FontFor(SpeedoFont.Condensed, Math.Max(6.5f, size * 0.05f * TextScale), false);
            var lh = labelFont.Height;
            var gap = Math.Max(2f, radius * 0.06f);
            var inset = radius * 0.07f;
            string Name(string key) => T.Get("gforce." + key);
            string Record(float value) => peaks && GForceHundredths(value) >= 5 ? (GForceHundredths(value) / 100f).ToString("0.00", T.Culture) : "";
            // Top and bottom: the name left of the axis, the record right of it.
            var topY = c.Y - radius + inset;
            var bottomY = c.Y + radius - inset - lh;
            var half = radius * 0.6f;
            GForceWrite(g, Name(felt ? "brake" : "accel"), labelFont, GDim, new RectangleF(c.X - gap - half, topY, half, lh), StringAlignment.Far, top: true, halo: true);
            GForceWrite(g, Record(felt ? reading.Brake : reading.Accel), labelFont, GRecord, new RectangleF(c.X + gap, topY, half, lh), StringAlignment.Near, top: true, halo: true);
            GForceWrite(g, Name(felt ? "accel" : "brake"), labelFont, GDim, new RectangleF(c.X - gap - half, bottomY, half, lh), StringAlignment.Far, top: true, halo: true);
            GForceWrite(g, Record(felt ? reading.Accel : reading.Brake), labelFont, GRecord, new RectangleF(c.X + gap, bottomY, half, lh), StringAlignment.Near, top: true, halo: true);
            // The sides: the name above the axis, the record under it, against the rim.
            var sideW = radius * 0.5f;
            var aboveY = c.Y - gap - lh * 0.85f;
            var belowY = c.Y + gap - lh * 0.22f;
            GForceWrite(g, Name(felt ? "right" : "left"), labelFont, GDim, new RectangleF(c.X - radius + inset, aboveY, sideW, lh), StringAlignment.Near, top: true, halo: true);
            GForceWrite(g, Record(felt ? reading.Right : reading.Left), labelFont, GRecord, new RectangleF(c.X - radius + inset, belowY, sideW, lh), StringAlignment.Near, top: true, halo: true);
            GForceWrite(g, Name(felt ? "left" : "right"), labelFont, GDim, new RectangleF(c.X + radius - inset - sideW, aboveY, sideW, lh), StringAlignment.Far, top: true, halo: true);
            GForceWrite(g, Record(felt ? reading.Left : reading.Right), labelFont, GRecord, new RectangleF(c.X + radius - inset - sideW, belowY, sideW, lh), StringAlignment.Far, top: true, halo: true);
        }

        /// <summary>
        /// Where a G (the car's acceleration, X right and Z forwards) sits on the radar: both signs flipped for
        /// the force felt (outwards in a corner, forwards under braking), held inside the outer ring.
        /// </summary>
        private static PointF GForceAt(PointF c, float radius, float scale, bool felt, float x, float z)
        {
            var px = (felt ? -x : x) / scale * radius;
            var py = (felt ? z : -z) / scale * radius;
            var len = (float)Math.Sqrt(px * px + py * py);
            if (len > radius)
            {
                px *= radius / len;
                py *= radius / len;
            }
            return new PointF(c.X + px, c.Y + py);
        }

        /// <summary>The rings every <paramref name="step"/> G (dotted, when given) and at the scale, and the two axes.</summary>
        private static void GForceGrid(Graphics g, PointF c, float radius, float scale, float step, Pen axes, Pen? dotted, Pen outer)
        {
            var rings = GForceRings(scale, step);
            if (dotted != null)
                for (var i = 0; i < rings - 1; i++)
                    g.DrawEllipse(dotted, GForceCircle(c, step * (i + 1) / scale * radius));
            g.DrawEllipse(outer, GForceCircle(c, radius));
            g.DrawLine(axes, c.X - radius, c.Y, c.X + radius, c.Y);
            g.DrawLine(axes, c.X, c.Y - radius, c.X, c.Y + radius);
        }

        /// <summary>
        /// FH Companion's metal bezel: a ring lit from above (the frame colour towards white on top, towards
        /// black below) with a thin dark line inside it, a sliver of the plate left outside it.
        /// </summary>
        private static void GForceBezel(Graphics g, PointF c, float outer)
        {
            var width = GForceBezelWidth(outer);
            var middle = GForceBezelMiddle(outer);
            var light = Blend(GBezel, Color.White, 0.45f);
            var dark = Blend(GBezel, Color.Black, 0.55f);
            using (var brush = new LinearGradientBrush(RectangleF.Inflate(GForceCircle(c, outer), 1f, 1f), light, dark, 90f))
            using (var pen = new Pen(brush, width))
                g.DrawEllipse(pen, GForceCircle(c, middle));
            using (var pen = new Pen(Color.FromArgb(120, 0, 0, 0), 1f))
                g.DrawEllipse(pen, GForceCircle(c, middle - width / 2f - 0.5f));
        }

        private static float GForceBezelWidth(float outer) => Math.Max(2f, outer * 0.05f);

        private static float GForceBezelMiddle(float outer) => outer - Math.Max(1f, outer * 0.02f) - GForceBezelWidth(outer) / 2f;

        /// <summary>
        /// The G between two rings: a round step (0.1, 0.2, 0.25, 0.5, 1 or 2 G) giving 4 rings, else 3 or 5;
        /// when none fits, the round step nearest to 4 rings, with the outer ring at the scale.
        /// </summary>
        private static float GForceStep(float scale)
        {
            float[] round = { 0.1f, 0.2f, 0.25f, 0.5f, 1f, 2f };
            foreach (var rings in new[] { 4, 3, 5 })
                foreach (var step in round)
                    if (Math.Abs(scale / rings - step) < 0.001f)
                        return step;
            var best = round[0];
            foreach (var step in round)
                if (Math.Abs(scale / step - 4f) < Math.Abs(scale / best - 4f))
                    best = step;
            return best;
        }

        /// <summary>How many rings the scale has with this step, the outer one included.</summary>
        private static int GForceRings(float scale, float step) => Math.Max(1, (int)Math.Ceiling(scale / step - 0.001f));

        private static RectangleF GForceCircle(PointF c, float radius) => new RectangleF(c.X - radius, c.Y - radius, radius * 2f, radius * 2f);

        /// <summary>A G in hundredths, for the kept layer's key.</summary>
        private static int GForceHundredths(float value) => (int)Math.Round(value * 100f);

        /// <summary>The records' area in hundredths of a G, as one number for the kept layer's key.</summary>
        private static long GForceEnvelopeHash(float[] envelope)
        {
            unchecked
            {
                var hash = (long)1469598103934665603;
                foreach (var v in envelope) hash = (hash ^ GForceHundredths(v)) * 1099511628211;
                return hash;
            }
        }

        /// <summary>
        /// One line of text without GDI+'s side padding, aligned in its area, with the boxes' shadow when the
        /// plate is faint. With <paramref name="halo"/> (the still layer's names and numbers), a dark pixel all
        /// round instead, so the rings and the records' area never run through the letters.
        /// </summary>
        private static void GForceWrite(Graphics g, string text, Font font, Color colour, RectangleF area, StringAlignment along, bool top = false, bool halo = false)
        {
            if (text.Length == 0) return;
            // The player's text colour (2026-12-15) on the plain text.
            colour = InkOf(colour);
            using (var b = new SolidBrush(colour))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = along, LineAlignment = top ? StringAlignment.Near : StringAlignment.Center })
            {
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                // The player's own shadow (2026-12-15), the halo kept under it (it keeps the rings off the letters).
                if (halo && _ink?.OwnShadow == true)
                {
                    using (var shade = new SolidBrush(Color.FromArgb(_shadow ? 190 : 150, 0, 0, 0)))
                        for (var i = 0; i < 4; i++)
                            g.DrawString(text, font, shade, new RectangleF(area.X + (i == 0 ? 1f : i == 1 ? -1f : 0f), area.Y + (i == 2 ? 1f : i == 3 ? -1f : 0f), area.Width, area.Height), format);
                    OwnShadow(g, text, font, area, format, colour.A);
                }
                else if (OwnShadow(g, text, font, area, format, colour.A)) { }
                else if (halo)
                    using (var shade = new SolidBrush(Color.FromArgb(_shadow ? 190 : 150, 0, 0, 0)))
                        for (var i = 0; i < 4; i++)
                            g.DrawString(text, font, shade, new RectangleF(area.X + (i == 0 ? 1f : i == 1 ? -1f : 0f), area.Y + (i == 2 ? 1f : i == 3 ? -1f : 0f), area.Width, area.Height), format);
                else if (_shadow)
                    // The boxes' text shadow (a dark copy a pixel down and right), as faint as the text.
                    using (var shade = new SolidBrush(Color.FromArgb(190 * colour.A / 255, 0, 0, 0)))
                        g.DrawString(text, font, shade, new RectangleF(area.X + 1f, area.Y + 1f, area.Width, area.Height), format);
                g.DrawString(text, font, b, area, format);
            }
        }
    }
}
