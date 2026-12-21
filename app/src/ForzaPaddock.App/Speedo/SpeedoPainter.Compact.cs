using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    internal static partial class SpeedoPainter
    {
        private sealed partial class Canvas
        {
            // The compact card's drawing, in its units (300 across, SpeedoDesign.CompactHeight down).
            private const float CompactMiddle = 150f;
            /// <summary>The top of the ring of marks, which stays when a full turn shrinks (<see cref="CompactDial"/>).</summary>
            private const float CompactTop = 36f;
            /// <summary>The line the two numbers stand on.</summary>
            private const float CompactBaseline = 278f;

            /// <summary>
            /// The compact card (the owner, 2026-12-19: everything in the demo goes into the app; "Velocímetro compacto",
            /// 260 × 300). The shift lights on top, the RPM as small bars around a big gear (round dots with the Dots fill, as
            /// on the wide dash: "dá pra ter as duas coisas como opção"), the red zone and the learned shift point on them,
            /// the speed at the bottom left and the RPM in numbers, quiet, at the bottom right; the pedals, the assists and
            /// the clock under them. Every piece goes through <see cref="Part"/>, and one turned off never moves the others.
            /// Nothing is kept between pictures: 0.6 ms at the demo's size, 1.4 ms at twice it, half of that the plate's fill,
            /// which cost the same from a kept picture (measured 2026-12-19, --preview-speedo ... cards).
            /// </summary>
            private void DrawCompact()
            {
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                // The dot digits have a fixed box; three figures are as wide as any speed gets in the others.
                var speedTall = 45.5f * Math.Min(SpeedoDesign.CompactSpeedSizeTo, _d.speedSize);
                var speedWide = _d.Font == SpeedoFont.Dots ? 110.5f * speedTall / 45.5f : Measure("888", FontFor(_d.Font, speedTall / FigureShare, _d.italic));
                var radius = CompactDial.RadiusOver(_d.startAngle, _d.sweepAngle, CompactMiddle, CompactTop, 16f + speedWide, CompactBaseline - speedTall);
                var scale = radius / CompactDial.Radius;
                var c = new PointF(CompactMiddle, CompactTop + radius);
                if (_d.LightShape == SpeedoLightShape.Crown)
                {
                    // Legacy's crown hugging the marks, clear of the ghost's tip, as on the round dials.
                    var inner = radius + 12f;
                    Part(SpeedoPart.ShiftLights, ArcBounds(c, inner, inner + 7f, 218f, 104f), () => CrownAround(c, inner, inner + 7f));
                }
                else
                {
                    var lights = new RectangleF(52f, 14f, 196f, 11f);
                    Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                }

                var dial = new RectangleF(c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
                Part(SpeedoPart.Tach, dial, () => CompactTach(c, radius, scale));

                // The gear in the middle of it. A bigger one grows with its box, while it stays clear of the marks.
                var gearHeight = 84f * scale * Math.Max(1f, Math.Min(SpeedoDesign.CompactGearSizeTo, _d.gearSize));
                var gear = new RectangleF(c.X - gearHeight * 5f / 14f, c.Y - gearHeight / 2f, gearHeight * 5f / 7f, gearHeight);
                Part(SpeedoPart.Gear, GearSpan(gear), () =>
                {
                    if (_d.Font == SpeedoFont.Dots) DotGear(gear);
                    else BareGear(gear);
                });

                var label = CompactLabelFont();
                // The speed stands on its line and grows up and to the right, until it would reach the RPM.
                var speed = new RectangleF(16f, CompactBaseline - 45.5f, 110.5f, 45.5f + 19f);
                Part(SpeedoPart.Speed, speed, () =>
                {
                    Standing(SpeedText, _text, speed.X, speedTall, StringAlignment.Near);
                    var row = new List<Piece>();
                    if (_d.showUnit) row.Add(new Piece(CompactLabel(_u.SpeedLabel), _dim, 0f));
                    if (GhostSpeedText is string ghost) row.Add(new Piece(ghost, _ghostColour, row.Count == 0 ? 0f : 0.8f));
                    Spaced(row, label, new RectangleF(speed.X, CompactBaseline + 5f, 130f, 14f), StringAlignment.Near);
                });

                // The right number: the RPM, or the power or the boost with "RPM as a number" off, as on the wide dash. The
                // others sit in a small row in the opening of the arc, under the gear (the agent's choice).
                var values = Values(withClock: false);
                if (values.Count > 0)
                {
                    var (value, name, colour, ghostValue) = CompactNumber(values[0].part);
                    var right = new RectangleF(194f, CompactBaseline - 45.5f, 90f, 45.5f + 19f);
                    Part(values[0].part, right, () =>
                    {
                        Quiet(value, colour, right.Right, 27f);
                        var row = new List<Piece>();
                        if (ghostValue != null) row.Add(new Piece(ghostValue, _ghostColour, 0f));
                        row.Add(new Piece(CompactLabel(name), _dim, row.Count == 0 ? 0f : 0.8f));
                        Spaced(row, label, new RectangleF(right.X, CompactBaseline + 5f, right.Width, 14f), StringAlignment.Far);
                    });
                    values.RemoveAt(0);
                    ValueRow(values, SmallFont(11.5f), new RectangleF(92f, c.Y + 52f * scale, 116f, 15f), StringAlignment.Center);
                }

                var pedals = new RectangleF(16f, 303f, 268f, 7f);
                Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: false));
                var chips = new RectangleF(16f, _h - 31f, 128f, 15f);
                Part(SpeedoPart.Assists, ChipsSpan(chips, alignLeft: true), () => Lights(chips, alignLeft: true));
                if (ClockText is string clock)
                {
                    var at = new RectangleF(188f, _h - 32f, 96f, 17f);
                    Part(SpeedoPart.Clock, at, () => Text(clock, SmallFont(13f), _dim, at, StringAlignment.Far));
                }
            }

            // ---- The RPM around the gear ----

            private void CompactTach(PointF c, float radius, float scale)
            {
                var start = _d.startAngle;
                var sweep = _d.sweepAngle;
                // Thick marks stop short of the gear.
                var thick = Math.Min(28f, _d.thickness) * scale;
                var mid = radius - thick / 2f;
                var fill = _d.Fill;
                if (fill == SpeedoFill.Segments || fill == SpeedoFill.Dots) CompactMarks(c, mid, thick, start, sweep, fill == SpeedoFill.Dots);
                else ArcBand(c, mid, thick, start, sweep, _share);
                // The learned shift point, a notch across the marks in the accent colour, as on the wide dash.
                if (_r.MaxRpm > 1000f)
                {
                    var a = (start + sweep * Math.Min(1f, SpeedoMath.ShiftTarget(_r) / _r.MaxRpm)) * Math.PI / 180.0;
                    using (var p = new Pen(_accent, 2.4f)) _g.DrawLine(p, Point(c, mid - thick / 2f - 4f, a), Point(c, mid + thick / 2f + 4f, a));
                }
                if (_ghost.HasValue) GhostTip(c, radius + 2f, start + sweep * _ghostShare, 9f);
                if (!_d.tickNumbers) return;
                // The thousands inside the marks, small and quiet; the red zone's in its colour.
                var max = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                var font = FontFor(_d.Font == SpeedoFont.Dots ? SpeedoFont.Simple : _d.Font, 11f, _d.Font != SpeedoFont.Dots && _d.italic);
                for (var i = 0; i * 1000f <= max; i++)
                {
                    var p = i * 1000f / max;
                    var at = Point(c, mid - thick / 2f - 11f, (start + sweep * p) * Math.PI / 180.0);
                    Text(i.ToString(CultureInfo.InvariantCulture), font, p >= _redShare ? _red : _dim, new RectangleF(at.X - 12f, at.Y - 8f, 24f, 16f), StringAlignment.Center);
                }
            }

            /// <summary>
            /// The marks, one per segment: thin bars pointing at the centre, or round dots. Lit in the fill's colour up to the
            /// needle, faint past it, the red zone's in its own colour all along (the demo shows it before the needle is there).
            /// </summary>
            private void CompactMarks(PointF c, float radius, float thick, float start, float sweep, bool dots)
            {
                var count = Math.Max(1, _d.segments);
                var step = sweep / count;
                var between = radius * step * (float)Math.PI / 180f;
                // Bars a little over half of their step, so they read as separate marks; dots with air around them.
                var size = dots ? Math.Min(thick, between * 0.76f) : Math.Max(1.2f, between * 0.56f);
                if (_glow > 0.01f && _share > 0.001f)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(c.X - radius, c.Y - radius, radius * 2f, radius * 2f, start, sweep * Math.Min(1f, _share));
                        Glow(path, FillAt(_share), (dots ? size : thick) * 0.5f, _glow * 0.8f);
                    }
                }
                var unlitRed = Alpha(_red, 0.42f);
                var bar = new PointF[4];
                using (var brush = new SolidBrush(_track))
                {
                    for (var i = 0; i < count; i++)
                    {
                        var share = i / (float)count;
                        var colour = share < _share ? FillAt(share) : share >= _redShare ? unlitRed : _track;
                        if (colour.A == 0) continue;
                        if (brush.Color != colour) brush.Color = colour;
                        var a = (start + step * (i + 0.5f)) * Math.PI / 180.0;
                        var x = (float)Math.Cos(a);
                        var y = (float)Math.Sin(a);
                        if (dots)
                        {
                            _g.FillEllipse(brush, c.X + radius * x - size / 2f, c.Y + radius * y - size / 2f, size, size);
                            continue;
                        }
                        var inner = radius - thick / 2f;
                        var outer = radius + thick / 2f;
                        var hx = -y * size / 2f;
                        var hy = x * size / 2f;
                        bar[0] = new PointF(c.X + inner * x + hx, c.Y + inner * y + hy);
                        bar[1] = new PointF(c.X + outer * x + hx, c.Y + outer * y + hy);
                        bar[2] = new PointF(c.X + outer * x - hx, c.Y + outer * y - hy);
                        bar[3] = new PointF(c.X + inner * x - hx, c.Y + inner * y - hy);
                        _g.FillPolygon(brush, bar);
                    }
                }
            }

            /// <summary>The gear in the design's font with no box around it, in the middle of the marks; its cues as <see cref="DotGear"/> has them.</summary>
            private void BareGear(RectangleF r)
            {
                var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r);
                var down = _d.showShiftArrow && !shift && _r.ShiftDown;
                var tall = (_d.gearChevrons ? r.Height * 0.72f : r.Height) * Math.Min(1f, _d.gearSize) * pop;
                var font = FontFor(_d.Font, tall / FigureShare, _d.italic);
                // A slanted figure leans right of its place: back by half of its lean, so it stays in the middle.
                var lean = _d.italic ? tall * 0.1f : 0f;
                Figure(SpeedoMath.GearText(_r.Gear), font, shift ? Green : down ? Blue : InRed ? Red : _text, r.X + r.Width / 2f - lean, r.Y + r.Height / 2f + tall / 2f, StringAlignment.Center);
                GhostGear(r, arrowRight: true);
                if (_d.gearChevrons) GearChevrons(r, ring: false, shift, down);
                if (shift || down) ShiftArrow(r, arrowRight: true, up: shift);
            }

            // ---- Its texts ----

            /// <summary>How tall a figure is in its font's size, near enough for all of the design's faces.</summary>
            private const float FigureShare = 0.71f;

            /// <summary>The speed standing on the card's line, this tall: dot digits in the Dots face, the design's font otherwise.</summary>
            private void Standing(string text, Color colour, float x, float tall, StringAlignment align)
            {
                if (_d.Font == SpeedoFont.Dots)
                {
                    var cell = tall / Core.Look.DotMatrix.Lines;
                    DotText.DrawAt(_g, text, new PointF(align == StringAlignment.Near ? x : x - DotText.Measure(text, cell).Width, CompactBaseline - tall), cell, colour);
                    return;
                }
                Figure(text, FontFor(_d.Font, tall / FigureShare, _d.italic), colour, x, CompactBaseline, align);
            }

            /// <summary>
            /// The number on the right, quiet: the demo's condensed figures (Barlow Condensed) beside the dot digits, so the
            /// two never compete; the design's own font otherwise.
            /// </summary>
            private void Quiet(string text, Color colour, float right, float tall)
            {
                var font = _d.Font == SpeedoFont.Dots && BoxFonts.Family("Barlow Condensed SemiBold") is FontFamily numbers
                    ? CompactFont(numbers, tall / FigureShare, bold: false)
                    : FontFor(_d.Font, tall / FigureShare, _d.italic);
                Figure(text, font, colour, right, CompactBaseline, StringAlignment.Far);
            }

            /// <summary>Figures with their feet on a line: <paramref name="x"/> is their left, middle or right, as aligned.</summary>
            private void Figure(string text, Font font, Color colour, float x, float baseline, StringAlignment align)
            {
                var family = font.FontFamily;
                var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
                var left = align == StringAlignment.Near ? x : align == StringAlignment.Far ? x - 400f : x - 200f;
                Text(text, font, colour, new RectangleF(left, baseline - ascent, 400f, font.Size * 1.6f), align, StringAlignment.Near);
            }

            /// <summary>The right number's text, its label, its colour and the ghost's (the RPM is red in the red zone, quiet before it).</summary>
            private (string value, string label, Color colour, string? ghost) CompactNumber(SpeedoPart part)
            {
                switch (part)
                {
                    case SpeedoPart.Rpm:
                        return (RpmNumber(_r.Rpm), "rpm", InRed ? Red : _dim, _ghost.HasValue ? RpmNumber(_ghost.Value.Rpm) : null);
                    case SpeedoPart.Power:
                        return (((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture), _u.PowerLabel, _dim,
                                _ghost.HasValue ? GhostPower(_ghost.Value) : null);
                    default:
                        return (BoostNumber(_r.Boost), _u.BoostLabel, _dim, _ghost.HasValue ? GhostBoost(_ghost.Value) : null);
                }
            }

            /// <summary>The demo's small labels (Space Mono, in capitals, spaced) go with the dot digits; another font keeps its own.</summary>
            private bool DottedLabels => _d.Font == SpeedoFont.Dots && BoxFonts.Family("Space Mono") != null;

            private string CompactLabel(string text) => DottedLabels ? text.ToUpperInvariant() : text;

            private Font CompactLabelFont() =>
                DottedLabels && BoxFonts.Family("Space Mono") is FontFamily mono ? CompactFont(mono, 11f, bold: true) : SmallFont(12f);

            private static Font CompactFont(FontFamily family, float px, bool bold)
            {
                px = (float)Math.Round(px * 2f) / 2f;
                var key = "compact|" + family.Name + "|" + px.ToString(CultureInfo.InvariantCulture) + "|" + bold;
                if (!Fonts.TryGetValue(key, out var f))
                {
                    f = new Font(family, px, bold && family.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                    Fonts[key] = f;
                }
                return f;
            }

            /// <summary>A row of small texts; the demo's labels have air between their letters.</summary>
            private void Spaced(List<Piece> pieces, Font font, RectangleF r, StringAlignment align)
            {
                if (!DottedLabels)
                {
                    Pieces(pieces, font, r, align);
                    return;
                }
                // Every letter of Space Mono is as wide as the next.
                var letter = Measure("0", font);
                var air = font.Size * 0.1f;
                var total = 0f;
                foreach (var p in pieces) total += p.Gap * font.Size + p.Text.Length * (letter + air);
                var x = Start(r, total - air, align);
                using (var format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
                using (var brush = new SolidBrush(_dim))
                {
                    foreach (var p in pieces)
                    {
                        x += p.Gap * font.Size;
                        brush.Color = p.Colour;
                        foreach (var ch in p.Text)
                        {
                            _g.DrawString(ch.ToString(), font, brush, new RectangleF(x, r.Y, letter + 2f, r.Height), format);
                            x += letter + air;
                        }
                    }
                }
            }
        }
    }
}
