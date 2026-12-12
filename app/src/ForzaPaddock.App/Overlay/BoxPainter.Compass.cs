using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The compass box (2026-12-10; it stands in for the "N" on the game's minimap and works in free roam
    /// too): a heading tape, or a ring like the edge of the game's minimap with the car's arrow in the
    /// middle. North is taken as the game's +Z, as on the app's maps; that was never checked against the
    /// game's own compass.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>The eight points' letters, from north clockwise (PT: N, NE, L, SE, S, SO, O, NO).</summary>
        private static string CompassPoint(int i) => T.Get("hud.compass." + i.ToString(CultureInfo.InvariantCulture));

        private static void Compass(Graphics g, Rectangle r, Frame f)
        {
            if (Options.Compass == CompassModel.Ring) CompassRing(g, r, f);
            else CompassTape(g, r, f);
        }

        /// <summary>
        /// A strip of the horizon centred on the heading: a tick every 15°, the points' letters every 45° (north
        /// in lime), fading at the ends; a fixed lime mark in the middle and, under it, a plate with the nearest
        /// of the eight points and the heading in degrees ("N 0°", "SO 242°"): the letters under the plate give
        /// way to it, so it carries the one the car faces.
        /// </summary>
        private static void CompassTape(Graphics g, Rectangle r, Frame f)
        {
            var hud = f.Hud;
            var h = (float)r.Height;
            var has = hud.HasHeading;
            var heading = has ? hud.Heading : 0f;
            var pad = Math.Max(4f, Math.Min(12f, h * 0.12f));
            var left = r.Left + pad;
            var right = r.Right - pad;
            var width = Math.Max(10f, right - left);
            var mid = left + width / 2f;
            // About 24° for every box height of width, so a wider box shows more of the horizon.
            var span = Math.Max(90f, Math.Min(200f, width / h * 24f));
            var perDegree = width / span;

            var line = r.Top + h * 0.2f;
            var minor = h * 0.12f;
            var major = h * 0.2f;
            var letters = r.Top + h * 0.66f;
            var cardinal = FontOf(Math.Max(7f, h * 0.3f), true);
            var between = FontOf(Math.Max(6.5f, h * 0.23f), true);
            var degrees = Options.compassDegrees;
            var face = DisplayFace;
            var degreeCap = Math.Max(6f, h * 0.27f);
            var whole = has ? (int)Math.Floor(heading + 0.5f) % 360 : 0;
            var degreeText = has ? whole.ToString(CultureInfo.InvariantCulture) + "°" : "–";
            // The plate: the widest point's letters, a space and the widest degrees, so it never changes size;
            // the letters end and the degrees start at one fixed place in it.
            var letterRoom = 0f;
            var gap = degreeCap * 0.3f;
            var degreeRoom = 0f;
            var plateHalf = 0f;
            if (degrees)
            {
                for (var i = 0; i < 8; i++) letterRoom = Math.Max(letterRoom, OutlineWidth(face, CompassPoint(i), degreeCap, 0f, false, 1f));
                degreeRoom = OutlineWidth(face, "888°", degreeCap, 0f, true, 1f);
                plateHalf = (letterRoom + gap + degreeRoom) / 2f + h * 0.12f;
            }

            var tick = Math.Max(1f, h * 0.035f);
            using (var shadowPen = new Pen(Color.FromArgb(150, 0, 0, 0), tick))
            using (var pen = new Pen(Color.White, tick))
            {
                var first = (int)Math.Floor((heading - span / 2f) / 15f) * 15;
                for (var a = first; a <= heading + span / 2f; a += 15)
                {
                    var x = mid + (a - heading) * perDegree;
                    if (x < left - 0.5f || x > right + 0.5f) continue;
                    var fade = Fade(Math.Abs(x - mid) / (width / 2f));
                    var bearing = ((a % 360) + 360) % 360;
                    var isPoint = bearing % 45 == 0;
                    var length = isPoint ? major : minor;
                    pen.Color = Color.FromArgb((int)(255 * fade * (isPoint ? 0.95f : 0.6f) * (has ? 1f : 0.5f)), 255, 255, 255);
                    if (_shadow)
                    {
                        shadowPen.Color = Color.FromArgb((int)(150 * fade), 0, 0, 0);
                        g.DrawLine(shadowPen, x + 1f, line + 1f, x + 1f, line + length + 1f);
                    }
                    g.DrawLine(pen, x, line, x, line + length);
                    if (!isPoint) continue;
                    // The letters under the heading's plate give way to it.
                    if (degrees && Math.Abs(x - mid) < plateHalf + h * 0.25f) continue;
                    var index = bearing / 45;
                    var colour = PointColour(index);
                    var alpha = (int)(255 * fade * (has ? 1f : 0.5f));
                    var font = index % 2 == 0 ? cardinal : between;
                    DrawCentered(g, CompassPoint(index), font, Color.FromArgb(alpha, colour), new RectangleF(x - h, letters - font.Height * 0.6f, h * 2f, font.Height * 1.2f));
                }
            }

            // The fixed mark: where the car faces.
            var markW = Math.Max(5f, h * 0.2f);
            using (var b = new SolidBrush(Accent))
                g.FillPolygon(b, new[] { new PointF(mid - markW / 2f, r.Top + h * 0.06f), new PointF(mid + markW / 2f, r.Top + h * 0.06f), new PointF(mid, line + major * 0.55f) });
            if (!degrees) return;
            var plate = new RectangleF(mid - plateHalf, letters - degreeCap * 0.95f, plateHalf * 2f, degreeCap * 1.9f);
            using (var b = new SolidBrush(Color.FromArgb(_shadow ? 200 : 150, 14, 16, 18)))
            using (var path = Rounded(plate, 2f))
                g.FillPath(b, path);
            var baseline = letters + degreeCap / 2f;
            var seam = mid - (letterRoom + gap + degreeRoom) / 2f + letterRoom;
            if (!has)
            {
                var dash = OutlineWidth(face, degreeText, degreeCap, 0f, true, 1f);
                Figures(g, face, degreeText, degreeCap, Muted, mid - dash / 2f, baseline);
                return;
            }
            // The nearest of the eight points, in its colour on the tape, then the degrees.
            var point = (int)Math.Floor((whole + 22.5f) / 45f) % 8;
            Figures(g, face, CompassPoint(point), degreeCap, PointColour(point), seam, baseline, right: true, tabular: false);
            Figures(g, face, degreeText, degreeCap, Text, seam + gap, baseline, tabular: true);
        }

        /// <summary>A point's colour: north in lime, the other cardinal points white, the ones between quiet.</summary>
        private static Color PointColour(int index) => index == 0 ? Accent : index % 2 == 0 ? Text : Muted;

        /// <summary>Full near the middle, fading out over the last third toward the ends.</summary>
        private static float Fade(float share) => share < 0.66f ? 1f : Math.Max(0f, 1f - (share - 0.66f) / 0.34f);

        /// <summary>
        /// The ring: turned so the way the car faces is up, ticks every 30°, the N riding on it on a dark
        /// disc, the car's arrow in the middle; the heading in degrees beside it in a wide box, else inside.
        /// </summary>
        private static void CompassRing(Graphics g, Rectangle r, Frame f)
        {
            var hud = f.Hud;
            var h = (float)r.Height;
            var w = (float)r.Width;
            var has = hud.HasHeading;
            var heading = has ? hud.Heading : 0f;
            var pad = Math.Max(3f, Math.Min(10f, Math.Min(w, h) * 0.08f));
            var degrees = Options.compassDegrees;
            var beside = degrees && w >= h * 1.8f;
            var radius = Math.Max(4f, Math.Min(h, beside ? h : w) / 2f - pad);
            var c = beside ? new PointF(r.Left + pad + radius * 1.12f, r.Top + h / 2f) : new PointF(r.Left + w / 2f, r.Top + h / 2f);
            var thick = Math.Max(1.2f, radius * 0.045f);
            var dim = has ? 1f : 0.5f;

            using (var ring = new Pen(Color.FromArgb((int)(170 * dim), 255, 255, 255), thick))
            {
                if (_shadow)
                    using (var s = new Pen(Color.FromArgb(140, 0, 0, 0), thick * 2.2f)) g.DrawEllipse(s, c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
                g.DrawEllipse(ring, c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
                // A tick every 30° of bearing, longer at east, south and west; on screen, bearing − heading from the top.
                for (var bearing = 30; bearing < 360; bearing += 30)
                {
                    var angle = (bearing - heading) * Math.PI / 180.0;
                    var sin = (float)Math.Sin(angle);
                    var cos = (float)Math.Cos(angle);
                    var inner = radius * (bearing % 90 == 0 ? 0.8f : 0.88f);
                    g.DrawLine(ring, c.X + sin * inner, c.Y - cos * inner, c.X + sin * radius, c.Y - cos * radius);
                }
            }

            // The car's arrow, pointing up (where it faces).
            var a = radius * 0.32f;
            var arrow = new[] { new PointF(c.X, c.Y - a), new PointF(c.X + a * 0.72f, c.Y + a * 0.78f), new PointF(c.X, c.Y + a * 0.4f), new PointF(c.X - a * 0.72f, c.Y + a * 0.78f) };
            if (_shadow)
                using (var s = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    g.FillPolygon(s, Array.ConvertAll(arrow, p => new PointF(p.X + 1f, p.Y + 1f)));
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * dim), 255, 255, 255))) g.FillPolygon(b, arrow);

            // The N on the ring, on a dark disc so the ring does not cross it.
            var north = (0f - heading) * Math.PI / 180.0;
            var n = new PointF(c.X + (float)Math.Sin(north) * radius, c.Y - (float)Math.Cos(north) * radius);
            var disc = Math.Max(5f, radius * 0.2f);
            using (var b = new SolidBrush(Color.FromArgb(220, 14, 16, 18))) g.FillEllipse(b, n.X - disc, n.Y - disc, disc * 2f, disc * 2f);
            DrawCentered(g, CompassPoint(0), FontOf(Math.Max(6.5f, disc * 1.15f), true), Color.FromArgb((int)(255 * dim), Accent), new RectangleF(n.X - disc * 2f, n.Y - disc * 2f, disc * 4f, disc * 4f));

            if (!degrees) return;
            var text = has ? ((int)Math.Floor(heading + 0.5f) % 360).ToString(CultureInfo.InvariantCulture) + "°" : "–";
            var face = DisplayFace;
            if (beside)
            {
                var cap = Math.Min(h * 0.36f, Math.Max(6f, (r.Right - pad - (c.X + radius * 1.12f + pad)) / 2.6f));
                Figures(g, face, text, cap, has ? Text : Muted, c.X + radius * 1.12f + pad, c.Y + cap / 2f);
            }
            else if (radius >= 26f)
            {
                var cap = radius * 0.2f;
                var width = OutlineWidth(face, text, cap, 0f, true, 1f);
                Figures(g, face, text, cap, has ? Text : Muted, c.X - width / 2f, c.Y + radius * 0.68f);
            }
        }
    }
}
