using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The ghost radar (the owner, 2026-11-29: the top-down view, as a variation of the delta bar that
    /// can also be on with it): your car low in the middle going up, the reference's car where it was at
    /// this lap time, its line ahead dotted, and under it how far ahead or behind it is and the gap.
    /// </summary>
    internal static partial class BoxPainter
    {
        private static void RadarBox(Graphics g, Rectangle r, Frame f)
        {
            var design = Radar;
            var look = DeltaLook;
            var kind = design.Resolve(look.Top);
            if (design.Model == RadarModel.Map)
            {
                MinimapBox(g, r, f, design, look, kind);
                return;
            }
            var reading = GhostRadarReading.From(f.Delta, kind, design.range);
            if (!reading.HasGhost && Editing) reading = GhostRadarDemo.At(Environment.TickCount / 1000.0, kind);
            PaintRadar(g, r, design, look, reading);
        }

        /// <summary>The whole box, background included, for the Delta page's preview.</summary>
        public static void PaintRadarBox(Graphics g, Rectangle r, BoxStyle style, GhostRadarDesign design, DeltaBarDesign look, GhostRadarReading reading)
        {
            _shadow = style.TextNeedsShadow;
            BoxBackground.Paint(g, new RectangleF(r.Left, r.Top, r.Width, r.Height), style);
            PaintRadar(g, r, design, look, reading);
        }

        /// <summary>Where the radar's parts sit in its box.</summary>
        private struct RadarLayout
        {
            public float Pad, TitleSize, Numbers, CarY, Cx, PerMetre;
            public Font TitleFont;
            public RectangleF Area;
            public bool Fits;

            public static RadarLayout Of(Rectangle r, GhostRadarDesign design)
            {
                var l = new RadarLayout { Pad = Pad(r) };
                l.TitleSize = Math.Max(7.5f, Math.Min(12f, r.Height * 0.06f));
                l.TitleFont = FontOf(l.TitleSize, true);
                l.Numbers = design.showNumbers ? Math.Max(18f, r.Height * 0.14f) : 0f;
                var top = r.Top + l.Pad * 0.6f + l.TitleFont.Height * 1.4f;
                l.Area = new RectangleF(r.Left + l.Pad, top, r.Width - l.Pad * 2f, r.Bottom - l.Pad - l.Numbers - top);
                l.Fits = l.Area.Height >= 20f && l.Area.Width >= 20f;
                l.CarY = l.Area.Top + l.Area.Height * 0.66f;
                l.Cx = l.Area.Left + l.Area.Width / 2f;
                l.PerMetre = (l.CarY - l.Area.Top) / design.range;
                return l;
            }
        }

        /// <summary>What does not move on the radar: the title, the reference's name, the rings and the line over the numbers.</summary>
        private static void RadarStill(Graphics g, Rectangle r, GhostRadarDesign design, GhostRef kind, bool chosen)
        {
            var l = RadarLayout.Of(r, design);
            DrawText(g, T.Get("radar.title"), l.TitleFont, Muted, r.Left + l.Pad, r.Top + l.Pad * 0.6f);
            var small = FontOf(Math.Max(7f, l.TitleSize * 0.92f), false);
            DrawTextRight(g, T.Get(chosen ? "radar.ref.Chosen" : "radar.ref." + kind), small, Muted, r.Right - l.Pad, r.Top + l.Pad * 0.6f + (l.TitleFont.Height - small.Height) / 2f);
            if (!l.Fits) return;
            // The rings: a line every 10 m (20 m when the radar sees far), named on the right.
            if (design.showRings)
            {
                var state = g.Save();
                g.SetClip(l.Area);
                var step = design.range > 50f ? 20f : 10f;
                var ring = FontOf(Math.Max(6.5f, l.TitleSize * 0.8f), false);
                using (var pen = new Pen(Color.FromArgb(34, 255, 255, 255), 1f))
                using (var axis = new Pen(Color.FromArgb(20, 255, 255, 255), 1f))
                {
                    g.DrawLine(axis, l.Cx, l.Area.Top, l.Cx, l.Area.Bottom);
                    for (var m = -step; m <= design.range + 0.1f; m += step)
                    {
                        if (Math.Abs(m) < 0.1f) continue;
                        var y = l.CarY - m * l.PerMetre;
                        if (y < l.Area.Top + 2f || y > l.Area.Bottom - 2f) continue;
                        g.DrawLine(pen, l.Area.Left, y, l.Area.Right, y);
                        var label = (m < 0 ? "−" : "") + Math.Abs(m).ToString("0", CultureInfo.InvariantCulture) + " m";
                        DrawTextRight(g, label, ring, Color.FromArgb(120, 255, 255, 255), l.Area.Right - 1f, y - ring.Height - 1f);
                    }
                }
                g.Restore(state);
            }
            if (!design.showNumbers) return;
            var y0 = r.Bottom - l.Pad - l.Numbers;
            using (var pen = new Pen(Border, 1f)) g.DrawLine(pen, r.Left + l.Pad, y0, r.Right - l.Pad, y0);
        }

        /// <summary>The radar's drawing (over a box already painted).</summary>
        private static void PaintRadar(Graphics g, Rectangle r, GhostRadarDesign design, DeltaBarDesign look, GhostRadarReading reading)
        {
            var kind = reading.Kind;
            var chosen = reading.Chosen;
            var still = string.Join("|", design.range, design.showRings, design.showNumbers, kind, chosen, _shadow, T.Get("radar.title"));
            DrawKept(g, "radar", r, still, kg => RadarStill(kg, r, design, kind, chosen));
            var l = RadarLayout.Of(r, design);
            if (!l.Fits) return;
            var pad = l.Pad;
            var ghost = SpeedoPainter.ColourOf(design.ghostColour);
            var titleSize = l.TitleSize;
            var numbers = l.Numbers;
            var area = l.Area;
            var carY = l.CarY;
            var cx = l.Cx;
            var perMetre = l.PerMetre;

            var state = g.Save();
            g.SetClip(area);
            // The ghost's line, dotted.
            // The cars close to their size at the radar's scale (about 1.9 m by 4.5 m), never too small to see.
            var size = Math.Max(5f, Math.Min(14f, 1.9f * perMetre));
            var length = Math.Max(size * 1.9f, Math.Min(30f, 4.5f * perMetre));
            if (reading.HasGhost && design.showPath && reading.PathForward.Length >= 2)
            {
                var points = new PointF[reading.PathForward.Length];
                for (var i = 0; i < points.Length; i++)
                    points[i] = new PointF(cx + reading.PathRight[i] * perMetre, carY - reading.PathForward[i] * perMetre);
                using (var pen = new Pen(Color.FromArgb(200, ghost), Math.Max(1.5f, size * 0.28f)) { DashStyle = DashStyle.Dot, DashCap = DashCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, points);
            }

            // Your car, then the ghost over it when they meet.
            CarMarker(g, new PointF(cx, carY), size, length, 0f, Color.FromArgb(242, 244, 245), Accent, solid: true);
            if (reading.HasGhost)
            {
                var gx = cx + reading.Right * perMetre;
                var gy = carY - reading.Forward * perMetre;
                var inside = area.Contains(gx, gy) && gy > area.Top + size * 2f;
                if (inside)
                {
                    CarMarker(g, new PointF(gx, gy), size, length, reading.Turn, ghost, ghost, solid: false);
                }
                else
                {
                    // Off the radar: an arrow at the edge, pointing to where it is.
                    var ey = reading.Forward > 0 ? area.Top + size * 1.6f : area.Bottom - size * 1.6f;
                    var ex = Math.Max(area.Left + size * 2f, Math.Min(area.Right - size * 2f, gx));
                    var up = reading.Forward > 0;
                    var tip = up ? ey - size * 1.2f : ey + size * 1.2f;
                    using (var b = new SolidBrush(Color.FromArgb(220, ghost)))
                        g.FillPolygon(b, new[] { new PointF(ex, tip), new PointF(ex - size, ey), new PointF(ex + size, ey) });
                }
            }
            else
            {
                var note = FontOf(Math.Max(7.5f, titleSize), false);
                DrawCentered(g, T.Get("radar.none"), note, Muted, new RectangleF(area.Left, area.Top, area.Width, carY - area.Top - size * 2f));
            }
            g.Restore(state);

            if (!design.showNumbers) return;
            var y0 = r.Bottom - pad - numbers;
            if (!reading.HasGhost) return;
            var where = reading.Finished ? T.Get("radar.finished")
                : Math.Abs(reading.Ahead) < 1f ? T.Get("radar.level")
                : T.Format(reading.Ahead > 0 ? "radar.ahead" : "radar.behind", Math.Abs(reading.Ahead).ToString("0", CultureInfo.InvariantCulture));
            var big = Display(Math.Max(9f, numbers * 0.62f));
            DrawText(g, where, big, Text, r.Left + pad, y0 + (numbers - big.Height) / 2f + 1f);
            var gap = DeltaText.Gap(reading.Gap, look.decimals, T.Culture) + " s";
            var colour = DeltaText.IsZero(reading.Gap, look.decimals) ? SpeedoPainter.ColourOf(look.textColour)
                : reading.Gap < 0f ? SpeedoPainter.ColourOf(look.fasterColour) : SpeedoPainter.ColourOf(look.slowerColour);
            DrawTextRight(g, gap, big, colour, r.Right - pad, y0 + (numbers - big.Height) / 2f + 1f);
        }

        /// <summary>A car from above, front up, turned by <paramref name="turn"/> radians: yours solid, the ghost see-through.</summary>
        private static void CarMarker(Graphics g, PointF c, float width, float length, float turn, Color fill, Color edge, bool solid)
        {
            var state = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(turn * 180f / (float)Math.PI);
            var body = new RectangleF(-width / 2f, -length / 2f, width, length);
            if (!solid)
                using (var glow = new Pen(Color.FromArgb(70, edge), Math.Max(3f, width * 0.5f))) g.DrawRectangle(glow, body.X, body.Y, body.Width, body.Height);
            using (var b = new SolidBrush(solid ? fill : Color.FromArgb(60, fill)))
            using (var path = Rounded(body, 2f))
                g.FillPath(b, path);
            using (var pen = new Pen(edge, Math.Max(1.5f, width * 0.16f)))
            using (var path = Rounded(body, 2f))
                g.DrawPath(pen, path);
            // The front: a bar across the nose.
            using (var nose = new SolidBrush(edge)) g.FillRectangle(nose, body.Left + width * 0.2f, body.Top, width * 0.6f, length * 0.16f);
            g.Restore(state);
        }
    }
}
