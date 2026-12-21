using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>The G-force box's Classic look as a card (2026-12-19): the same radar, with a card behind instead of the metal plate.</summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// The label, the combined G at the right, and the radar in dots: the rings, the records' area, this car's record at
        /// the end of each axis, the last seconds' trail and the dot. Near the car's limit the outer ring lights up.
        /// </summary>
        private static void CardGForce(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            BoxBackground.Paint(g, r, style);
            var reading = f.GForce ?? GForceReading.None;
            var felt = Options.gforceFelt;
            var scale = Math.Max(0.25f, reading.ScaleFor(Options.GForceScale));
            var pad = Pad(r);
            var small = CardLabelSize(r);
            // The radar under the label; in a wide card, at the right of the label and the number.
            var wide = r.Width > r.Height * 1.35f;
            var top = wide ? r.Top + pad * 0.7f : CardLabelBase(r) + small * 0.5f;
            var size = Math.Min(r.Width - pad * 1.4f, r.Bottom - pad * 0.7f - top);
            if (size < 20f) return;
            var radius = size / 2f - 1f;
            var c = new PointF((float)Math.Floor(wide ? r.Right - pad - size / 2f : r.Left + r.Width / 2f), (float)Math.Floor((top + r.Bottom - pad * 0.7f) / 2f));
            var envelope = Options.gforceEnvelope && reading.Limit > 0f && reading.Envelope.Length == GForceTracker.Sectors;
            var peaks = Options.gforcePeaks;
            var key = string.Concat(new[]
            {
                felt ? "f|" : "a|", scale.ToString("R", CultureInfo.InvariantCulture), "|", T.Get("gforce.accel"), _shadow ? "|s" : "|n",
                envelope ? "|e" + GForceEnvelopeHash(reading.Envelope).ToString(CultureInfo.InvariantCulture) : "|-",
                peaks ? "|p" + GForceHundredths(reading.Right) + "," + GForceHundredths(reading.Left) + "," + GForceHundredths(reading.Accel) + "," + GForceHundredths(reading.Brake) : "|-",
            });
            DrawKept(g, "gforce-card", r, key, kg =>
            {
                CardLabel(kg, r);
                CardGStill(kg, c, size, radius, scale, felt, reading, envelope, peaks);
            });

            // The combined G: in the corner the circle leaves free.
            var value = reading.Valid ? reading.Combined.ToString("0.00", T.Culture) : "–";
            if (wide)
            {
                var room = c.X - radius - r.Left - pad * 2f;
                var cap = Math.Min(r.Height * 0.3f, 60f);
                var widest = OutlineWidth(BigFace(cap), "8" + T.Culture.NumberFormat.NumberDecimalSeparator + "88", cap, 0f, true, 1f);
                if (widest > room) cap *= room / widest;
                if (cap >= 7f)
                {
                    Figures(g, BigFace(cap), value, cap, CardText, r.Left + pad, r.Bottom - pad - small * 1.6f);
                    CardMono(g, "G", small, CardMuted, r.Left + pad, r.Bottom - pad, -1, room);
                }
            }
            else
            {
                // What the label leaves of its row.
                var label = TrackedWidth(g, CardLabelText(null), CardLabelFont(small), small * TextScale * CardTracking) + pad;
                var per = (OutlineWidth(DisplayFace, "8" + T.Culture.NumberFormat.NumberDecimalSeparator + "88", 100f, 0f, true, 1f) + 75f) / 100f;
                var cap = Math.Max(6f, Math.Min(Math.Min(30f, size * 0.085f), (r.Width - pad * 2f - label) / per));
                var unit = CardMono(g, "G", Math.Max(7f, cap * 0.6f), CardMuted, r.Right - pad, r.Top + pad * 0.7f + cap, 1, 40f);
                Figures(g, DisplayFace, value, cap, CardText, r.Right - pad - unit - cap * 0.22f, r.Top + pad * 0.7f + cap, right: true);
            }

            // Near the car's limit the ring lights up.
            var nearness = reading.Valid && reading.LimitKnown ? reading.Nearness : 0f;
            if (nearness >= 0.85f)
            {
                var strength = Math.Min(1f, (nearness - 0.85f) / 0.15f);
                var limit = GForceLimitColour(nearness);
                using (var tint = new SolidBrush(Color.FromArgb((int)(40 * strength), limit))) g.FillEllipse(tint, GForceCircle(c, radius));
                using (var pen = new Pen(Color.FromArgb((int)(240 * strength), limit), Math.Max(2f, size * 0.016f))) g.DrawEllipse(pen, GForceCircle(c, radius));
            }
            if (!reading.Valid) return;

            // The trail in dots, fading with their age.
            if (Options.gforceTrail && reading.Trail.Length > 1)
            {
                var seconds = (float)Math.Max(BoxOptions.MinTrailSeconds, Math.Min(BoxOptions.MaxTrailSeconds, Options.gforceTrailSeconds));
                var trail = reading.Trail;
                var dot = Math.Max(1.6f, size * 0.014f);
                var before = new PointF(-9999f, 0f);
                using (var b = new SolidBrush(CardText))
                    for (var i = trail.Length - 1; i >= 0 && trail[i].Age <= seconds; i--)
                    {
                        var at = GForceAt(c, radius, scale, felt, trail[i].X, trail[i].Z);
                        // Dots a dot apart, however slowly it moved.
                        var dx = at.X - before.X;
                        var dy = at.Y - before.Y;
                        if (dx * dx + dy * dy < dot * dot * 4f) continue;
                        before = at;
                        b.Color = Color.FromArgb((int)(210 * (1f - trail[i].Age / seconds)) + 20, CardText);
                        g.FillEllipse(b, at.X - dot / 2f, at.Y - dot / 2f, dot, dot);
                    }
            }

            var dotRadius = Math.Max(3f, size * 0.036f);
            var place = GForceAt(c, radius, scale, felt, reading.X, reading.Z);
            using (var b = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
            {
                var edge = dotRadius + Math.Max(1.5f, dotRadius * 0.35f);
                g.FillEllipse(b, place.X - edge, place.Y - edge, edge * 2f, edge * 2f);
                b.Color = GForceDotColour(reading, scale, nearness);
                g.FillEllipse(b, place.X - dotRadius, place.Y - dotRadius, dotRadius * 2f, dotRadius * 2f);
            }
        }

        /// <summary>The radar's still part: the rings in dots, the axes in hairlines, the records, the scale and the directions' names.</summary>
        private static void CardGStill(Graphics g, PointF c, float size, float radius, float scale, bool felt, GForceReading reading, bool envelope, bool peaks)
        {
            var step = GForceStep(scale);
            var rings = GForceRings(scale, step);
            var light = _shadow ? 2f : 1f;
            if (_shadow)
                using (var plate = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(plate, GForceCircle(c, radius));
            if (envelope)
            {
                // The most the car held in each direction: a faint area with a thin edge.
                var points = new PointF[GForceTracker.Sectors];
                var n = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    var v = GForceHundredths(reading.Envelope[i]) / 100f;
                    if (v <= 0.02f) continue;
                    var a = GForceTracker.SectorAngle(i);
                    points[n++] = GForceAt(c, radius, scale, felt, (float)(v * Math.Cos(a)), (float)(v * Math.Sin(a)));
                }
                if (n >= 3)
                {
                    if (n < points.Length) Array.Resize(ref points, n);
                    using (var b = new SolidBrush(Color.FromArgb(20, CardText))) g.FillPolygon(b, points);
                    using (var pen = new Pen(Color.FromArgb(120, CardText), Math.Max(1f, size * 0.005f)) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, points);
                }
            }
            using (var dots = DottedPen(Color.FromArgb((int)(70 * light), CardText), Math.Max(1.2f, size * 0.0075f)))
                for (var i = 0; i < rings - 1; i++) g.DrawEllipse(dots, GForceCircle(c, step * (i + 1) / scale * radius));
            using (var hair = new Pen(Color.FromArgb((int)(45 * light), CardText), 1f))
            {
                g.DrawLine(hair, c.X + 0.5f, c.Y - radius, c.X + 0.5f, c.Y + radius);
                g.DrawLine(hair, c.X - radius, c.Y + 0.5f, c.X + radius, c.Y + 0.5f);
                hair.Color = Color.FromArgb((int)(90 * light), CardText);
                hair.Width = Math.Max(1f, size * 0.005f);
                g.DrawEllipse(hair, GForceCircle(c, radius));
            }
            if (size < 110f) return;

            // The scale on the upper right diagonal, inside each ring, while it fits.
            var scaleSize = Math.Max(6.5f, size * 0.034f);
            var lastRing = float.MaxValue;
            for (var i = rings - 1; i >= 0; i--)
            {
                var value = i == rings - 1 ? scale : step * (i + 1);
                var rr = value / scale * radius;
                if (lastRing - rr < radius * 0.24f || rr < radius * 0.3f) continue;
                lastRing = rr;
                CardMono(g, value.ToString("0.##", T.Culture), scaleSize, Color.FromArgb(_shadow ? 255 : 150, CardMuted),
                         c.X + rr * 0.7071f - scaleSize * 0.5f, c.Y - rr * 0.7071f + scaleSize * 1.5f, 1, radius * 0.4f);
            }

            // The directions at the axes' ends, each with this car's record beside it (top and bottom) or under its name (the sides).
            var name = Math.Max(6.5f, size * 0.038f);
            var cap = name * 1.05f;
            var near = Math.Max(3f, radius * 0.05f);
            var inset = radius * 0.09f;
            void End(string direction, float record, int x, int y)
            {
                var label = T.Get("gforce." + direction);
                var text = peaks && GForceHundredths(record) >= 5 ? (GForceHundredths(record) / 100f).ToString("0.00", T.Culture) : "";
                if (y != 0)
                {
                    var baseline = y < 0 ? c.Y - radius + inset + cap : c.Y + radius - inset;
                    CardMono(g, label, name, CardMuted, c.X - near, baseline, 1, radius * 0.55f);
                    if (text.Length > 0) Figures(g, DisplayFace, text, cap, CardText, c.X + near, baseline);
                    return;
                }
                var edge = c.X + x * (radius - inset);
                CardMono(g, label, name, CardMuted, edge, c.Y - near, x, radius * 0.6f);
                if (text.Length > 0) Figures(g, DisplayFace, text, cap, CardText, edge, c.Y + near + cap, right: x > 0);
            }
            End(felt ? "brake" : "accel", felt ? reading.Brake : reading.Accel, 0, -1);
            End(felt ? "accel" : "brake", felt ? reading.Accel : reading.Brake, 0, 1);
            End(felt ? "right" : "left", felt ? reading.Right : reading.Left, -1, 0);
            End(felt ? "left" : "right", felt ? reading.Left : reading.Right, 1, 0);
        }
    }
}
