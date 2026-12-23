using System;
using System.Collections.Generic;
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
    /// As a card (the owner, 2026-12-19: "O radar pode manter o design base, mas usar a funcionalidade do que é o
    /// radar 'próximo' hoje. Naquela visão que meio que simula um 3d.") the same radar is drawn in the cards'
    /// language: dots for the cars, dotted lines, the numbered label and the gap in dot-matrix digits. The reading,
    /// the range, the rotation and the layout are the same; the classic look draws exactly as before.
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
            // The preview's card is labelled "09 RADAR" like the overlay's, whose Paint sets the kind (2026-12-19).
            _kind = BoxKind.Radar;
            Begin(style);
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
                l.TitleSize = Math.Max(MinWords, SoftCap(r.Height * 0.06f, 12f)) * TitleScale;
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

        /// <summary>
        /// The reference's name at the right of the title (the minimap's and the close radar's, both looks; the sweep of
        /// 2026-12-20 found four ways of drawing it): in the ghost's colour, since it says whose ghost the purple car is; a card's
        /// in tracked capitals like its label. In the room the title or the label leaves (<paramref name="left"/>, its right
        /// edge): a card's loses its air first; then the "vs. " goes; then the name is left out, never cut or shrunk under the readable size (2026-12-21: a cut "VS. SESS" read as broken).
        /// </summary>
        /// <param name="titleSize">The classic title's size; 0 in a card (its label's).</param>
        private static void GhostRefLabel(Graphics g, Rectangle r, float pad, float left, string text, Color colour, float titleSize)
        {
            var row = _cards ? CardLabelSize(r) : titleSize;
            var font = FontOf(Math.Max(MapMinText, row * 0.92f), false);
            var rowHeight = FontOf(row, !_cards).Height;
            left += pad * 0.5f;
            var room = r.Right - pad - left;
            if (room <= font.Height || text.Length == 0) return;
            var top = r.Top + pad * 0.6f + (rowHeight - font.Height) / 2f;
            if (!_cards)
            {
                foreach (var name in RefNames(text))
                {
                    var w = g.MeasureString(name, font).Width;
                    if (w > room) continue;
                    DrawText(g, name, font, colour, r.Right - pad - w, top);
                    return;
                }
                return;
            }
            foreach (var name in RefNames(text))
            {
                var label = name.ToUpper(T.Culture);
                foreach (var tracking in new[] { font.Size * CardTracking, 0f })
                {
                    var width = TrackedWidth(g, label, font, tracking);
                    if (width > room) continue;
                    TrackedText(g, label, font, colour, r.Right - pad - width, top, tracking);
                    return;
                }
            }
        }

        /// <summary>The reference's name, then the same without its "vs. " (a tag such as "vs. sessão"), longest first.</summary>
        private static IEnumerable<string> RefNames(string text)
        {
            yield return text;
            var space = text.IndexOf(' ');
            if (space > 0 && space < text.Length - 1 && text.Substring(0, space).TrimEnd('.').Equals("vs", StringComparison.OrdinalIgnoreCase))
                yield return text.Substring(space + 1);
        }

        /// <summary>A foot in metres: the radar's distances in feet with miles (Settings › Unidades; with mph from the sweep of 2026-12-20).</summary>
        private const float MetresPerFoot = Core.Measure.UnitText.MetresPerFoot;

        /// <summary>A distance on the radar: "12 m", or "39 ft" with miles (as the Laps box and the HUD strip turn theirs).</summary>
        private static string RadarDistance(float metres) => Core.Measure.UnitText.Near(metres, ShownUnits.distance, T.Culture);

        /// <summary>
        /// A distance setting of the radar or the minimap, for its option: "50 m", or about the same in feet with miles, to the
        /// nearest 10 ft (the setting itself stays in metres).
        /// </summary>
        internal static string RadarSetting(float metres, string distanceUnit) => Core.Measure.UnitText.Setting(metres, distanceUnit, T.Culture);

        /// <summary>The rings' step in metres: 10 m (20 m when the radar sees far), or 25 ft (50 ft) with miles.</summary>
        private static float RingStep(float range) => ShownUnits.InMiles ? (range > 50f ? 50f : 25f) * MetresPerFoot : range > 50f ? 20f : 10f;

        /// <summary>What does not move on the radar: the title, the reference's name, the rings and the line over the numbers.</summary>
        private static void RadarStill(Graphics g, Rectangle r, GhostRadarDesign design, GhostRef kind, bool chosen, bool unsure)
        {
            var l = RadarLayout.Of(r, design);
            if (_cards)
            {
                RadarCardStill(g, r, l, design, kind, chosen, unsure);
                return;
            }
            DrawText(g, T.Get("radar.title"), l.TitleFont, Muted, r.Left + l.Pad, r.Top + l.Pad * 0.6f);
            GhostRefLabel(g, r, l.Pad, r.Left + l.Pad + g.MeasureString(T.Get("radar.title"), l.TitleFont).Width, T.Get(chosen ? "radar.ref.Chosen" : "radar.ref." + kind) + (unsure ? " !" : ""),
                          SpeedoPainter.ColourOf(design.ghostColour), l.TitleSize);
            if (!l.Fits) return;
            // The rings: a line every 10 m (20 m when the radar sees far), named on the right; feet with mph.
            if (design.showRings)
            {
                var state = g.Save();
                g.SetClip(l.Area);
                var step = RingStep(design.range);
                var ring = FontOf(Math.Max(6.5f, l.TitleSize / TitleScale * 0.8f), false);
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
                        var label = (m < 0 ? "−" : "") + RadarDistance(Math.Abs(m));
                        DrawTextRight(g, label, ring, Color.FromArgb(120, 255, 255, 255), l.Area.Right - 1f, y - ring.Height - 1f);
                    }
                }
                g.Restore(state);
            }
            if (!design.showNumbers) return;
            var y0 = r.Bottom - l.Pad - l.Numbers;
            using (var pen = new Pen(Border, 1f)) g.DrawLine(pen, r.Left + l.Pad, y0, r.Right - l.Pad, y0);
        }

        /// <summary>
        /// The still part as a card (2026-12-19): the numbered label, the reference's name in tracked small capitals at
        /// the right, the distance lines and the axis as faint dots, and no line over the numbers. The places come from
        /// the same <see cref="RadarLayout"/>, so the radar reads exactly as the classic one.
        /// </summary>
        private static void RadarCardStill(Graphics g, Rectangle r, RadarLayout l, GhostRadarDesign design, GhostRef kind, bool chosen, bool unsure)
        {
            // The reference, tracked and in capitals like the label (the agent's suggestion), in the room the label leaves
            // (the review of 2026-12-19: "ref: qualquer carro da classe" ran into the label at the default size); drawn as the
            // minimap draws it, in the ghost's colour (GhostRefLabel, the sweep of 2026-12-20).
            GhostRefLabel(g, r, l.Pad, CardLabel(g, r), T.Get(chosen ? "radar.ref.Chosen" : "radar.ref." + kind) + (unsure ? " !" : ""), SpeedoPainter.ColourOf(design.ghostColour), 0f);
            if (!l.Fits || !design.showRings) return;
            // The axis through the car (both ways: the classic skips the 0 m line) and a dotted line every 10 m (20 m when
            // the radar sees far; 25 or 50 ft with mph), named on the right, at the same places as the classic rings.
            var state = g.Save();
            g.SetClip(l.Area);
            var step = RingStep(design.range);
            var ring = FontOf(Math.Max(6.5f, l.TitleSize / TitleScale * 0.8f), false);
            var dot = Math.Max(1.4f, l.Area.Height * 0.012f);
            using (var pen = DottedPen(Color.FromArgb(70, 255, 255, 255), dot))
            using (var axis = DottedPen(Color.FromArgb(40, 255, 255, 255), dot))
            {
                g.DrawLine(axis, l.Cx, l.Area.Top, l.Cx, l.Area.Bottom);
                g.DrawLine(axis, l.Area.Left, l.CarY, l.Area.Right, l.CarY);
                for (var m = -step; m <= design.range + 0.1f; m += step)
                {
                    if (Math.Abs(m) < 0.1f) continue;
                    var y = l.CarY - m * l.PerMetre;
                    if (y < l.Area.Top + 2f || y > l.Area.Bottom - 2f) continue;
                    g.DrawLine(pen, l.Area.Left, y, l.Area.Right, y);
                    var label = (m < 0 ? "−" : "") + RadarDistance(Math.Abs(m));
                    DrawTextRight(g, label, ring, Color.FromArgb(150, CardMuted), l.Area.Right - 1f, y - ring.Height - 1f);
                }
            }
            g.Restore(state);
        }

        /// <summary>The radar's drawing (over a box already painted).</summary>
        private static void PaintRadar(Graphics g, Rectangle r, GhostRadarDesign design, DeltaBarDesign look, GhostRadarReading reading)
        {
            var kind = reading.Kind;
            var chosen = reading.Chosen;
            var still = string.Join("|", design.range, design.showRings, design.showNumbers, kind, chosen, reading.Unsure, _shadow, T.Get("radar.title"), design.ghostColour, ShownUnits.distance);
            DrawKept(g, "radar", r, still, kg => RadarStill(kg, r, design, kind, chosen, reading.Unsure));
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
                // A card's trail is round dots in the ghost's colour (2026-12-19); the classic one is the dotted pen of before.
                if (_cards)
                    using (var pen = DottedPen(Color.FromArgb(150, ghost), Math.Max(1.5f, size * 0.3f))) g.DrawLines(pen, points);
                else
                    using (var pen = new Pen(Color.FromArgb(200, ghost), Math.Max(1.5f, size * 0.28f)) { DashStyle = DashStyle.Dot, DashCap = DashCap.Round, LineJoin = LineJoin.Round })
                        g.DrawLines(pen, points);
            }

            // Your car, then the ghost over it when they meet. On a card both are dots with a heading tick; the ghost keeps
            // its purple (ADR-0029: purple is the ghost on every overlay), never the card's accent.
            if (_cards) CardCar(g, new PointF(cx, carY), size, 0f, CardText);
            else CarMarker(g, new PointF(cx, carY), size, length, 0f, Color.FromArgb(242, 244, 245), Accent, solid: true);
            if (reading.HasGhost)
            {
                var gx = cx + reading.Right * perMetre;
                var gy = carY - reading.Forward * perMetre;
                var inside = area.Contains(gx, gy) && gy > area.Top + size * 2f;
                if (inside)
                {
                    if (_cards) CardCar(g, new PointF(gx, gy), size, reading.Turn, ghost);
                    else CarMarker(g, new PointF(gx, gy), size, length, reading.Turn, ghost, ghost, solid: false);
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
            if (_cards)
            {
                RadarCardCaption(g, r, l, look, reading);
                return;
            }
            var where = reading.Finished ? T.Get("radar.finished")
                : Math.Abs(reading.Ahead) < 1f ? T.Get("radar.level")
                : T.Format(reading.Ahead > 0 ? "radar.ahead" : "radar.behind", RadarDistance(Math.Abs(reading.Ahead)));
            var big = Display(Math.Max(9f, numbers * 0.62f));
            DrawText(g, where, big, Text, r.Left + pad, y0 + (numbers - big.Height) / 2f + 1f);
            var gap = DeltaText.Gap(reading.Gap, look.decimals, T.Culture) + " s";
            var colour = DeltaText.IsZero(reading.Gap, look.decimals) ? SpeedoPainter.ColourOf(look.textColour)
                : reading.Gap < 0f ? SpeedoPainter.ColourOf(look.fasterColour) : SpeedoPainter.ColourOf(look.slowerColour);
            DrawTextRight(g, gap, big, colour, r.Right - pad, y0 + (numbers - big.Height) / 2f + 1f);
        }

        /// <summary>
        /// The card's band under the radar (2026-12-19): at the left the word (ghost ahead or behind, side by side, crossed
        /// the line) in tracked small capitals and the metres as a small token, beside it or under it when the band is tall
        /// enough; at the right the gap in dot-matrix digits with a small "s" after them. The digits keep the bar's colours
        /// (faster, slower, the text colour at zero): the meaning stays the player's, only the shapes are the card's.
        /// </summary>
        private static void RadarCardCaption(Graphics g, Rectangle r, RadarLayout l, DeltaBarDesign look, GhostRadarReading reading)
        {
            var pad = l.Pad;
            var band = new RectangleF(r.Left + pad, r.Bottom - pad - l.Numbers, r.Width - pad * 2f, l.Numbers);
            var small = FontOf(Math.Max(7f, Math.Min(11f, l.Numbers * 0.38f)), false);
            var tracking = small.Size * CardTracking;

            // The gap: the unit's room first, so the digits end before it; the digits as tall as the classic big font and
            // never over six tenths of the band, so a narrow box still shows the word.
            const string unit = " s";
            var unitWidth = g.MeasureString(unit, small).Width;
            var gap = DeltaText.Gap(reading.Gap, look.decimals, T.Culture);
            var colour = DeltaText.IsZero(reading.Gap, look.decimals) ? SpeedoPainter.ColourOf(look.textColour)
                : reading.Gap < 0f ? SpeedoPainter.ColourOf(look.fasterColour) : SpeedoPainter.ColourOf(look.slowerColour);
            var cell = DotText.CellFor(gap, new SizeF(Math.Max(1f, band.Width * 0.6f - unitWidth), Math.Max(9f, l.Numbers * 0.62f)));
            var digits = DotText.Measure(gap, cell);
            var digitsLeft = band.Right - unitWidth - digits.Width;
            var digitsBottom = band.Top + (band.Height + digits.Height) / 2f;
            DotText.DrawAt(g, gap, new PointF(digitsLeft, digitsBottom - digits.Height), cell, colour);
            // The unit on the digits' base line (the font's ascent, in pixels, from its family's metrics).
            var ascent = small.Size * small.FontFamily.GetCellAscent(small.Style) / small.FontFamily.GetEmHeight(small.Style);
            DrawText(g, unit, small, CardMuted, band.Right - unitWidth, digitsBottom - ascent);

            // The word and the metres, clipped to what is left of the band at the left.
            var word = T.Get(reading.Finished ? "radar.finished" : Math.Abs(reading.Ahead) < 1f ? "radar.level"
                : reading.Ahead > 0 ? "radar.card.ahead" : "radar.card.behind").ToUpper(T.Culture);
            var metres = reading.Finished || Math.Abs(reading.Ahead) < 1f ? null : RadarDistance(Math.Abs(reading.Ahead));
            var left = new RectangleF(band.Left, band.Top, Math.Max(0f, digitsLeft - band.Left - pad * 0.5f), band.Height);
            if (left.Width < 4f) return;
            var state = g.Save();
            g.SetClip(left);
            if (metres != null && band.Height >= small.Height * 2.1f)
            {
                var y = band.Top + (band.Height - small.Height * 2f) / 2f;
                TrackedText(g, word, small, CardMuted, left.Left, y, tracking);
                DrawText(g, metres, small, CardMuted, left.Left, y + small.Height);
            }
            else
            {
                var y = band.Top + (band.Height - small.Height) / 2f;
                TrackedText(g, word, small, CardMuted, left.Left, y, tracking);
                if (metres != null) DrawText(g, metres, small, CardMuted, left.Left + TrackedWidth(g, word, small, tracking) + small.Size * 0.6f, y);
            }
            g.Restore(state);
        }

        /// <summary>
        /// A car on the card's radar (2026-12-19): a dot with a dark rim and a short tick out of it for the heading, turned
        /// by <paramref name="turn"/> radians, so it still reads as "a car pointing there". The tick reaches past the rim
        /// even on the smallest dot (the agent's suggestion: a floor over the demo's share of the car's size).
        /// </summary>
        private static void CardCar(Graphics g, PointF c, float size, float turn, Color colour)
        {
            var radius = Math.Max(3f, size * 0.55f);
            var tick = Math.Max(size * 0.9f, radius + 3f);
            var state = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(turn * 180f / (float)Math.PI);
            Dot(g, PointF.Empty, radius, colour, 1.2f);
            using (var pen = new Pen(colour, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, 0f, 0f, 0f, -tick);
            g.Restore(state);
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
