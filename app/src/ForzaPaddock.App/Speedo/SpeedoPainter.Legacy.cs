using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    internal static partial class SpeedoPainter
    {
        private sealed partial class Canvas
        {
            private const float Rad = (float)(Math.PI / 180.0);

            /// <summary>
            /// Legacy: the game's own speedometer, from the owner's prints of 2026-12-04 (16:9, km/h), drawn
            /// by the app in Barlow, a free font that ships inside it (nothing of the game's), as outlines placed
            /// by their ink. Measured on the prints, as parts of the arc's radius R: the arc in a piece per
            /// thousand, each ending in a hook inward; the thousands' numbers at 0.89 R; the needle from 0.58 R
            /// to the arc; LC and ABS between 0.38 and 0.583 R over the gear's ring (0.226 R); the unit under
            /// the arc's right end and the speed's three digits down to 0.989 R, the leading zeros dim. The
            /// dial ends at the next thousand over the max RPM, and the red zone runs from just past the engine's
            /// power peak (learned; 83% of the max until then) to that end.
            /// <para>
            /// The extras (the owner's request of 2026-12-07, from mockups A and B, each piece an option): the
            /// shift lights as a crown over the dial or a straight bar, small dials on the left (boost, power,
            /// g-force), TC and STAB in the ring, the pedals as two thin arcs inside, chevrons by the gear. Since
            /// 2026-12-15 the other models have them too (SpeedoPainter.Extras.cs), drawn by the same code.
            /// </para>
            /// </summary>
            private void DrawLegacy()
            {
                Plate(new RectangleF(3f, 3f, W - 6f, _h - 6f), circle: false);
                // The dial's centre and radius. Alone, it fills the box as it always did (R = 138 of 300); lights
                // over it and small dials beside it make room for themselves (SpeedoDesign.LegacyFrame), and
                // every line keeps its share of R (u = 1 at R = 138). Once the player places a piece, the box keeps
                // its size and the dial with its extras fits in it, centred.
                var frame = _d.LegacyFrame;
                var R = W / frame.Width;
                if (frame.Height * R > _h * 1.0001f) R = _h / frame.Height;
                var spareX = W - frame.Width * R;
                var spareY = _h - frame.Height * R;
                var c = new PointF(frame.Left * R + (spareX > 0.01f ? spareX / 2f : 0f), frame.Top * R + (spareY > 0.01f ? spareY / 2f : 0f));
                var u = R / 138f;
                var maxRpm = _r.MaxRpm > 0f ? _r.MaxRpm : 8000f;
                var thousands = Math.Max(1, (int)Math.Ceiling(maxRpm / 1000f - 0.001f));
                var dialMax = thousands * 1000f;
                var redFrom = maxRpm * _redShare;
                SpeedoLightShape? lights = _d.showShiftLights ? _d.LightShape : (SpeedoLightShape?)null;
                // An RPM's angle on the arc (LegacyArc's own, from 0 to the dial's end).
                float Degrees(float v) => _d.startAngle + _d.sweepAngle * Math.Max(0f, Math.Min(1.02f, (v - 0f) / Math.Max(1e-3f, dialMax - 0f)));

                if (lights == SpeedoLightShape.Crown)
                    Part(SpeedoPart.ShiftLights, ArcBounds(c, R * 1.075f, R * 1.14f, 218f, 104f), () => LegacyCrown(c, R, u));
                if (lights == SpeedoLightShape.Straight)
                    Part(SpeedoPart.ShiftLights, new RectangleF(c.X - R * 0.81f, c.Y - R * 1.24f, R * 1.636f, R * 0.075f), () => LegacyStraight(c, R, u));

                // The arc as the game draws it (the owner's prints 85 to 87), its numbers and the ghost's tip; the
                // needle is drawn last.
                var dial = new RectangleF(c.X - R, c.Y - R, R * 2f, R * 2f);
                var wide = _d.Font == SpeedoFont.Condensed ? SpeedoFont.Wide : _d.Font;
                Part(SpeedoPart.Tach, dial, () =>
                {
                    LegacyArc(c, R, u, 0f, dialMax, 1000f, redFrom, _d.startAngle, _d.sweepAngle, _d.minorTicks, float.NegativeInfinity, 0.955f);
                    // The thousands' numbers, upright and small: their ink 0.074 R tall, its middle at 0.89 R, a little
                    // fainter than the unit.
                    if (_d.tickNumbers)
                    {
                        var numberFont = FontFor(wide, 14f, false);
                        var nk = InkScale(numberFont, "0", R * 0.074f, out _);
                        for (var k = 0; k <= thousands; k++)
                            Label(k.ToString(CultureInfo.InvariantCulture), numberFont, nk, Point(c, R * 0.89f, Degrees(k * 1000f) * Rad),
                                  k * 1000f > redFrom ? Red : Alpha(_dim, 0.8f));
                    }
                    if (_ghost.HasValue) GhostTip(c, R + 3f * u, Degrees(_ghost.Value.Rpm), 8f * u);
                });

                // LC and ABS: two pieces of a ring over the gear. ABS lights with the app's ABS light. LC always
                // stays dark: what lights it in the game is not known (the owner's choice, 2026-12-04). TC and
                // STAB, when asked for, are two more pieces on either side. The pieces keep their places: with
                // the ABS or the TC light off (2026-12-12), or the STAB light (2026-12-13, the owner: "Desligar o
                // STAB light não removeu o item do velocímetro legacy"), its place stays empty.
                var chipFont = FontFor(wide, 14f, false);
                var chipReach = (_d.ringChips ? 76.5f : 38.5f) * Rad;
                var chips = new RectangleF(c.X - R * 0.583f * (float)Math.Sin(chipReach), c.Y - R * 0.583f, R * 1.166f * (float)Math.Sin(chipReach),
                                           R * (0.583f - 0.38f * (float)Math.Cos(chipReach)));
                Part(SpeedoPart.Assists, chips, () =>
                {
                    if (_d.showAbs)
                    {
                        LegacyChip(c, R, "LC", -38.5f, -1.4f, false, chipFont);
                        LegacyChip(c, R, "ABS", 1.4f, 38.5f, _r.Abs, chipFont);
                    }
                    if (_d.ringChips)
                    {
                        if (_d.showTc) LegacyChip(c, R, "TC", -76.5f, -39.4f, _r.Tc, chipFont, Amber);
                        if (_d.showStability) LegacyChip(c, R, "STAB", 39.4f, 76.5f, _r.Stab > 0, chipFont, _r.Stab == 2 ? _red : Amber);
                    }
                });
                if (lights == SpeedoLightShape.Row)
                {
                    var row = new RectangleF(c.X - R * 0.362f, c.Y - R * 0.72f, R * 0.725f, 8f * u);
                    Part(SpeedoPart.ShiftLights, row, () => ShiftLights(row));
                }
                Part(SpeedoPart.Pedals, ArcBounds(c, R * 0.70f - 5f * u, R * 0.75f + 5f * u, _d.startAngle + 8f, 78f), () => LegacyPedals(c, R, u));

                // The gear in a ring, all in the shift colour when it is time to shift up.
                var ring = R * 0.226f;
                var gearBox = new RectangleF(c.X - ring, c.Y - ring, ring * 2f, ring * 2f);
                var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r);
                var down = _d.showShiftArrow && !shift && _r.ShiftDown;
                var gearReach = _d.gearChevrons ? ring + R * 0.115f : ring;
                Part(SpeedoPart.Gear, new RectangleF(c.X - ring, c.Y - gearReach, ring * 2f, gearReach * 2f), () =>
                {
                    var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                    // Time to shift: the ring heavier, with a faint glow (the owner's print 87).
                    if (shift)
                        using (var glow = new Pen(Alpha(_accent, 0.22f), 6f * u)) _g.DrawEllipse(glow, gearBox);
                    using (var p = new Pen(shift ? _accent : Alpha(_dim, 0.85f), (shift ? 3f : 2f) * u)) _g.DrawEllipse(p, gearBox);
                    // As an outline, its ink centred in the ring (a drawn string brings the font's spacing around
                    // it): an "8" is 0.245 R tall, in the speed's narrow, heavy face.
                    var gearFont = FontFor(_d.Font, R * 0.3f, _d.italic);
                    var gearHeight = R * 0.245f * _d.gearSize * pop;
                    var gearWeight = gearHeight * LegacyGearWeight;
                    var gk = LegacyInk(gearFont, "8", gearHeight, gearWeight, out _);
                    using (var gear = Shape(SpeedoMath.GearText(_r.Gear), gearFont))
                    {
                        Scale(gear, gk.Width, gk.Height);
                        var ink = gear.GetBounds();
                        Fill(gear, shift ? _accent : _text, c.X - (ink.X + ink.Width / 2f), c.Y - (ink.Y + ink.Height / 2f), gearWeight);
                    }
                    // The ghost's gear on the ring's top corner, or its lower one when TC sits there in the ring.
                    GhostGear(_d.ringChips ? new RectangleF(gearBox.X, gearBox.Y + gearBox.Height * 0.9f, gearBox.Width, gearBox.Height) : gearBox, arrowRight: true);
                    if (_d.gearChevrons)
                    {
                        // Up above the ring in the shift colour, down below it in blue; faint while they say nothing.
                        Chevron(new PointF(c.X, c.Y - ring - R * 0.075f), R * 0.13f, up: true, shift ? _accent : Alpha(_text, 0.12f));
                        Chevron(new PointF(c.X, c.Y + ring + R * 0.075f), R * 0.13f, up: false, down ? Blue : Alpha(_text, 0.12f));
                    }
                });

                // The speed: its unit under the arc's right end (the ghost's speed before it, in purple), then the
                // digits.
                var pitch = R * 0.399f * _d.speedSize;
                var speed = RectangleF.FromLTRB(c.X + R * 0.718f - 2f * pitch - R * 0.2f * _d.speedSize, Math.Min(c.Y + R * 0.128f, c.Y + R * (0.989f - 0.617f * _d.speedSize)),
                                                c.X + R * 0.989f, c.Y + R * 0.989f);
                Part(SpeedoPart.Speed, speed, () =>
                {
                    // The game's "KM/H": ink from 0.128 R to 0.261 R below the centre, ending at 0.989 R to its right,
                    // a little narrower than the font. MPH takes the same letters' size.
                    var unitFont = FontFor(wide, R * 0.18f, _d.italic);
                    var uk = InkScale(unitFont, "KM/H", R * 0.133f, out var unitBelow);
                    var unitRight = c.X + R * 0.989f;
                    var unitBase = c.Y + R * 0.261f - unitBelow;
                    var unitLeft = unitRight;
                    if (_d.showUnit)
                        using (var unit = Shape(_u.SpeedLabel.ToUpperInvariant(), unitFont))
                        {
                            Scale(unit, uk * LegacyUnitSqueeze, uk);
                            var ink = unit.GetBounds();
                            unitLeft = unitRight - ink.Width;
                            Fill(unit, _dim, unitRight - ink.Right, unitBase);
                        }
                    if (GhostSpeedText is string ghostSpeed)
                        using (var gs = Shape(ghostSpeed, unitFont))
                        {
                            Scale(gs, uk * LegacyUnitSqueeze, uk);
                            var right = _d.showUnit ? unitLeft - R * 0.06f : unitRight;
                            Fill(gs, _ghostColour, right - gs.GetBounds().Right, unitBase);
                        }
                    // Cut, not rounded, like the game; three digits always, the zeros before the number faint (white
                    // at 19%, as measured on the prints). As in the game: each digit's ink 0.617 R tall, standing on
                    // 0.989 R below the centre, the inks' middles 0.399 R apart and the last at 0.718 R to the
                    // right, whatever the digit's own width.
                    var value = Math.Min(999, (int)Math.Floor(Math.Max(0f, SpeedoMath.SpeedIn(_r.Speed, _u.Mph)) + 1e-3f));
                    var digits = value.ToString("000", CultureInfo.InvariantCulture);
                    var lead = value == 0 ? 3 : digits.Length - value.ToString(CultureInfo.InvariantCulture).Length;
                    var speedFont = FontFor(_d.Font, R * 0.8f, _d.italic);
                    var speedHeight = R * 0.617f * _d.speedSize;
                    var speedWeight = speedHeight * LegacyWeight;
                    var k = LegacyInk(speedFont, "0", speedHeight, speedWeight, out var below);
                    var baseline = c.Y + R * 0.989f - below;
                    for (var i = 0; i < 3; i++)
                        using (var digit = Shape(digits.Substring(i, 1), speedFont))
                        {
                            Scale(digit, k.Width, k.Height);
                            var ink = digit.GetBounds();
                            var mid = c.X + R * 0.718f - (2 - i) * pitch;
                            Fill(digit, i < lead ? Alpha(_text, 0.19f) : _text, mid - (ink.X + ink.Width / 2f), baseline, speedWeight);
                        }
                });
                ValueRow(Values(withClock: true), FontFor(_d.Font, 12f * u, _d.italic), new RectangleF(c.X - R * 0.6f, c.Y - R * 0.74f, R * 1.2f, 15f * u), StringAlignment.Center);

                // The small dials, hugging the arc on the left: one above 9 o'clock, one below.
                foreach (var (part, kind, angle) in new[] { (SpeedoPart.DialTop, _d.DialTop, SpeedoDesign.SatelliteTopAngle), (SpeedoPart.DialBottom, _d.DialBottom, SpeedoDesign.SatelliteBottomAngle) })
                {
                    if (kind == SpeedoSatellite.None) continue;
                    var at = Point(c, R * SpeedoDesign.SatelliteDistance, angle * Rad);
                    var r = R * SpeedoDesign.SatelliteRadius;
                    Part(part, new RectangleF(at.X - r * 1.06f, at.Y - r * 1.06f, r * 2.12f, r * 2.12f), () => LegacySatellite(at, r, u, kind));
                }

                // The needle near the arc, light at the edge and fading inward, with a trail where it just was.
                if (_d.Needle != SpeedoNeedle.None)
                    Part(SpeedoPart.Tach, dial, () => LegacyNeedle(c, R, u, Degrees(_r.Rpm), float.IsNaN(_r.TrailRpm) ? float.NaN : Degrees(_r.TrailRpm), 0.58f, 3.6f), record: false);
            }

            /// <summary>
            /// A scale in Legacy's language: a piece per step, from just after its mark to the next one, where
            /// it turns inward in a short hook (to <paramref name="hookEnd"/> R); grey, bright over its first
            /// sixth, the red zone's colour from <paramref name="redFrom"/>, and thinner where it ends at or
            /// below <paramref name="thinBelow"/> (a boost dial's vacuum). Returns the angle of a value.
            /// </summary>
            /// <param name="track">The grey of the scale (the design's track colour when null).</param>
            private Func<float, float> LegacyArc(PointF c, float R, float u, float min, float max, float step, float redFrom, float start, float sweep,
                                                 int minorTicks, float thinBelow, float hookEnd, Color? track = null)
            {
                var grey = track ?? _track;
                float Degrees(float v) => start + sweep * Math.Max(0f, Math.Min(1.02f, (v - min) / Math.Max(1e-3f, max - min)));
                var rect = new RectangleF(c.X - R, c.Y - R, R * 2f, R * 2f);
                var redAngle = Math.Min(start + sweep, Degrees(redFrom));
                var bright = sweep * 0.16f;
                Color ArcColour(float angle) =>
                    angle >= redAngle ? Red : angle - start < bright ? Lerp(Alpha(_text, 0.95f), grey, (angle - start) / bright) : grey;
                const float gap = 2.5f;
                var pieces = Math.Max(1, (int)Math.Round((max - min) / step));
                for (var k = 0; k < pieces; k++)
                {
                    var v = min + k * step;
                    var thin = v + step <= thinBelow + 1e-3f;
                    float ArcWidth(float angle) => (thin ? 2f : angle >= redAngle ? 3.6f : 3.2f) * u;
                    var from = Degrees(v) + gap;
                    var to = Degrees(v + step);
                    // In steps where the colour changes (the bright start, the red zone's edge), whole otherwise.
                    var a0 = from;
                    while (a0 < to - 0.01f)
                    {
                        var a1 = to;
                        if (a0 - start < bright) a1 = Math.Min(a1, a0 + 2f);
                        if (a0 < redAngle && redAngle < a1) a1 = redAngle;
                        using (var p = new Pen(ArcColour(a0), ArcWidth(a0)))
                            _g.DrawArc(p, rect, a0, a1 - a0 + (a1 < to ? 0.3f : 0f));
                        a0 = a1;
                    }
                    if (_d.ticks)
                    {
                        // The hook: from the arc's outer edge straight in, like the end of the piece bent (its
                        // far side flush with the piece's end).
                        var w = ArcWidth(to - 0.01f);
                        var at = (to - w / 2f / R * 180f / (float)Math.PI) * Math.PI / 180.0;
                        using (var p = new Pen(ArcColour(to - 0.01f), w))
                            _g.DrawLine(p, Point(c, R + w / 2f, at), Point(c, R * hookEnd, at));
                        for (var m = 1; m <= minorTicks; m++)
                        {
                            var am = Degrees(v + step * m / (minorTicks + 1)) * Math.PI / 180.0;
                            using (var p = new Pen(grey, 1.2f * u)) _g.DrawLine(p, Point(c, R, am), Point(c, R - 5f * u, am));
                        }
                    }
                }
                if (_d.ticks)
                {
                    var zero = start * Math.PI / 180.0;
                    using (var p = new Pen(grey, 1.4f * u)) _g.DrawLine(p, Point(c, R * 0.96f, zero), Point(c, R * 1.01f, zero));
                }
                return Degrees;
            }

            /// <summary>A small upright label, its ink centred on a point.</summary>
            private void Label(string text, Font font, float scale, PointF at, Color colour)
            {
                using (var label = Shape(text, font))
                {
                    Scale(label, scale, scale);
                    var ink = label.GetBounds();
                    Fill(label, colour, at.X - (ink.X + ink.Width / 2f), at.Y - (ink.Y + ink.Height / 2f));
                }
            }

            /// <summary>
            /// Legacy's needle: from <paramref name="from"/> R to the arc, light at the edge and fading inward,
            /// with a soft trail from where it was a moment ago (the owner's print 87: one wedge, strongest by
            /// the needle at the arc and fading back and inward; lines would show as stripes).
            /// </summary>
            private void LegacyNeedle(PointF c, float R, float u, float now, float before, float from, float width)
            {
                if (!float.IsNaN(before) && Math.Abs(before - now) > 0.4f)
                {
                    var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(before - now) / 2f));
                    var points = new PointF[(steps + 1) * 2];
                    var colours = new Color[points.Length];
                    for (var i = 0; i <= steps; i++)
                    {
                        var t = (float)i / steps;
                        var a = (now + (before - now) * t) * Math.PI / 180.0;
                        points[i] = Point(c, R * 0.97f, a);
                        colours[i] = Alpha(_needle, 0.45f * (1f - t));
                        points[points.Length - 1 - i] = Point(c, R * (from + 0.02f), a);
                        colours[points.Length - 1 - i] = Alpha(_needle, 0.08f * (1f - t));
                    }
                    using (var wedge = new GraphicsPath())
                    {
                        wedge.AddPolygon(points);
                        using (var b = new PathGradientBrush(wedge) { SurroundColors = colours, CenterColor = Alpha(_needle, 0.12f) })
                            _g.FillPath(b, wedge);
                    }
                }
                var na = now * Math.PI / 180.0;
                var inner = Point(c, R * from, na);
                var outer = Point(c, R - u, na);
                using (var b = new LinearGradientBrush(inner, outer, Alpha(_needle, 0.35f), _needle))
                using (var p = new Pen(b, width * u) { EndCap = LineCap.Round })
                    _g.DrawLine(p, inner, outer);
            }

            /// <summary>
            /// One of Legacy's lights: a piece of a ring from 0.38 R to 0.583 R, from and to these angles (from
            /// 12 o'clock, clockwise). Off, a light veil, clear at the outer edge and fading smoothly to nothing
            /// inward, as in the prints; on, solid (white, or <paramref name="onColour"/>). The word along the
            /// ring in bold capitals 0.06 R tall, their middle at 0.485 R.
            /// </summary>
            private void LegacyChip(PointF c, float radius, string text, float from, float to, bool on, Font font, Color? onColour = null)
            {
                var outer = radius * 0.583f;
                var inner = radius * 0.38f;
                using (var chip = new GraphicsPath())
                {
                    chip.AddArc(c.X - outer, c.Y - outer, outer * 2f, outer * 2f, from - 90f, to - from);
                    chip.AddArc(c.X - inner, c.Y - inner, inner * 2f, inner * 2f, to - 90f, from - to);
                    chip.CloseFigure();
                    if (on)
                        using (var b = new SolidBrush(onColour ?? Alpha(_text, 0.9f))) _g.FillPath(b, chip);
                    else
                        // One radial gradient, centred on the dial (bands of solid colour would show as stripes):
                        // full at the outer edge, none at the inner one. A little wider than the chip, so its
                        // smoothed edge is inside the gradient too.
                        using (var circle = new GraphicsPath())
                        {
                            var reach = outer + 2f;
                            circle.AddEllipse(c.X - reach, c.Y - reach, reach * 2f, reach * 2f);
                            using (var b = new PathGradientBrush(circle) { CenterPoint = c })
                            {
                                var veil = Color.FromArgb(40, 235, 235, 235);
                                var clear = Color.FromArgb(0, 235, 235, 235);
                                // From the boundary (0) to the centre (1).
                                b.InterpolationColors = new ColorBlend
                                {
                                    Colors = new[] { veil, veil, clear, clear },
                                    Positions = new[] { 0f, 1f - radius * 0.57f / reach, 1f - inner / reach, 1f },
                                };
                                _g.FillPath(b, chip);
                            }
                        }
                }
                var k = InkScale(font, "LC", radius * 0.06f, out _);
                ArcText(c, radius * 0.485f, (from + to) / 2f, text, font, k, on ? Color.FromArgb(0x10, 0x10, 0x10) : Alpha(_dim, 0.85f), bold: radius * 0.0035f);
            }

            // ---- Legacy's extras ----

            /// <summary>Whether shift light <paramref name="i"/> of <paramref name="n"/> is on, and its colour (every layout's lights).</summary>
            private (bool lit, Color colour) LightAt(int i, int n, int on, bool flash)
            {
                int order;
                float share;
                if (_d.lightsFromEnds)
                {
                    // From both ends toward the middle: the two outer lights first, the middle one last.
                    var rank = Math.Min(i, n - 1 - i);
                    order = 2 * rank + (i > n - 1 - i ? 1 : 0);
                    var half = (n - 1) / 2;
                    share = half > 0 ? Math.Min(1f, rank / (float)half) : 1f;
                }
                else
                {
                    order = i;
                    share = i / (float)Math.Max(1, n - 1);
                }
                Color colour;
                if (_d.LightColours == SpeedoLightColours.Design) colour = share < 0.67f ? _text : _red;
                else colour = share < 0.5f ? Lerp(Green, Yellow, share * 2f) : Lerp(Yellow, _red, (share - 0.5f) * 2f);
                if (on == n) colour = flash ? Blue : _red;
                return (order < on, colour);
            }

            /// <summary>A lit light: a soft halo, then the light.</summary>
            private void Led(GraphicsPath path, Color colour, bool lit, float u)
            {
                if (lit)
                {
                    Glow(path, colour, 0.5f, _glow * 0.6f);
                    using (var b = new SolidBrush(colour)) _g.FillPath(b, path);
                }
                else
                {
                    using (var b = new SolidBrush(Alpha(colour, 0.13f))) _g.FillPath(b, path);
                    using (var p = new Pen(Alpha(_text, 0.1f), 0.8f * u)) _g.DrawPath(p, path);
                }
            }

            /// <summary>The shift lights as a crown: an arc of lights over the dial, from 10 to 2 o'clock.</summary>
            private void LegacyCrown(PointF c, float R, float u) =>
                CrownLights(c, R * 1.075f, R * 1.14f, u, 218f, 322f, _d.shiftLights > 12 ? 1.7f : 2.4f);

            /// <summary>The shift lights as a straight bar of slanted lights over the dial.</summary>
            private void LegacyStraight(PointF c, float R, float u)
            {
                var width = R * 1.62f;
                StraightLights(c.X - width / 2f, c.Y - R * 1.24f, width, R * 0.075f, R * 0.022f, u);
            }

            /// <summary>A piece of a ring, from <paramref name="start"/> through <paramref name="sweep"/> degrees.</summary>
            private static GraphicsPath RingPiece(PointF c, float inner, float outer, float start, float sweep)
            {
                var path = new GraphicsPath();
                path.AddArc(c.X - outer, c.Y - outer, outer * 2f, outer * 2f, start, sweep);
                path.AddArc(c.X - inner, c.Y - inner, inner * 2f, inner * 2f, start + sweep, -sweep);
                path.CloseFigure();
                return path;
            }

            /// <summary>Throttle and brake as two thin arcs inside the dial's lower left, rising from the 0; the ghost's as a purple tick.</summary>
            private void LegacyPedals(PointF c, float R, float u)
            {
                var start = _d.startAngle + 8f;
                const float sweep = 78f;
                void Pedal(float radius, float value, Color colour, float ghost)
                {
                    var rect = new RectangleF(c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
                    using (var p = new Pen(Alpha(_text, 0.12f), 3f * u)) _g.DrawArc(p, rect, start, sweep);
                    value = Math.Max(0f, Math.Min(1f, value));
                    if (value > 0.005f)
                        using (var p = new Pen(colour, 3f * u)) _g.DrawArc(p, rect, start, sweep * value);
                    if (float.IsNaN(ghost)) return;
                    var a = (start + sweep * Math.Max(0f, Math.Min(1f, ghost))) * Math.PI / 180.0;
                    using (var p = new Pen(_ghostColour, 1.6f * u)) _g.DrawLine(p, Point(c, radius - 3.5f * u, a), Point(c, radius + 3.5f * u, a));
                }
                Pedal(R * 0.75f, _r.Throttle, Alpha(_text, 0.8f), _ghost.HasValue ? _ghost.Value.Throttle : float.NaN);
                Pedal(R * 0.70f, _r.Brake, _red, _ghost.HasValue ? _ghost.Value.Brake : float.NaN);
            }

            /// <summary>A small chevron, pointing up or down.</summary>
            private void Chevron(PointF at, float w, bool up, Color colour)
            {
                var h = w * 0.42f;
                var points = up
                    ? new[] { new PointF(at.X - w / 2f, at.Y + h / 2f), new PointF(at.X, at.Y - h / 2f), new PointF(at.X + w / 2f, at.Y + h / 2f) }
                    : new[] { new PointF(at.X - w / 2f, at.Y - h / 2f), new PointF(at.X, at.Y + h / 2f), new PointF(at.X + w / 2f, at.Y - h / 2f) };
                using (var p = new Pen(colour, w * 0.16f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    _g.DrawLines(p, points);
            }

            /// <summary>
            /// A small dial in Legacy's language (the owner's request of 2026-12-07): the same arc in pieces,
            /// numbers and needle, opening at the lower left, where its value sits, away from the big dial.
            /// </summary>
            /// <param name="track">The scale's grey (the design's track colour when null).</param>
            private void LegacySatellite(PointF c, float r, float u, SpeedoSatellite kind, Color? track = null)
            {
                if (kind == SpeedoSatellite.GForce)
                {
                    LegacyG(c, r, u, track);
                    return;
                }
                const float start = 180f;
                const float sweep = 240f;
                var labels = new List<(float value, string text)>();
                float min, max, step, value, before, mark, thinBelow;
                string title, unit, text;
                if (kind == SpeedoSatellite.Boost && _u.Choice.boost == ForzaPaddock.Core.Measure.UnitChoice.Kpa)
                {
                    // In kPa (Settings › Unidades, 2026-12-21, sugestão do agente): from 100 kPa of vacuum to the next 50 over the
                    // most boost seen, in whole numbers; the vacuum thinner.
                    var kpa = _u.BoostIn(1f);
                    min = -100f;
                    step = 50f;
                    max = Math.Max(100f, (float)Math.Ceiling((Math.Max(_r.MaxBoost, _r.Boost) * kpa + 5f) / 50f) * 50f);
                    var every = max > 200f ? 100f : 50f;
                    labels.Add((-100f, "-100"));
                    for (var v = 0f; v <= max + 0.01f; v += every) labels.Add((v, v.ToString("0", CultureInfo.InvariantCulture)));
                    value = _r.Boost * kpa;
                    before = _r.TrailBoost * kpa;
                    mark = _r.MaxBoost > 0.5f ? _r.MaxBoost * kpa : float.NaN;
                    thinBelow = 0f;
                    title = T.Get("speedo.dial.title.Boost");
                    unit = "KPA";
                    text = value.ToString("0", T.Culture);
                }
                else if (kind == SpeedoSatellite.Boost && _u.Choice.boost == ForzaPaddock.Core.Measure.UnitChoice.Bar)
                {
                    // In bar with km/h, as every other speedometer (C3 of the 2026-12-21 sweep, sugestão do agente): from a whole
                    // bar of vacuum to the next half bar over the most boost seen; the vacuum thinner.
                    var bar = _u.BoostIn(1f);
                    min = -1f;
                    step = 0.5f;
                    max = Math.Max(1f, (float)Math.Ceiling((Math.Max(_r.MaxBoost, _r.Boost) * bar + 0.05f) / 0.5f) * 0.5f);
                    var every = max > 2f ? 1f : 0.5f;
                    labels.Add((-1f, "-1"));
                    for (var v = 0f; v <= max + 0.01f; v += every) labels.Add((v, v.ToString("0.#", T.Culture)));
                    value = _r.Boost * bar;
                    before = _r.TrailBoost * bar;
                    mark = _r.MaxBoost > 0.5f ? _r.MaxBoost * bar : float.NaN;
                    thinBelow = 0f;
                    title = T.Get("speedo.dial.title.Boost");
                    unit = "BAR";
                    text = value.ToString("0.0", T.Culture);
                }
                else if (kind == SpeedoSatellite.Boost)
                {
                    // From 10 psi of vacuum to the next 5 over the most boost seen; the vacuum thinner.
                    min = -10f;
                    step = 5f;
                    max = Math.Max(10f, (float)Math.Ceiling((Math.Max(_r.MaxBoost, _r.Boost) + 0.5f) / 5f) * 5f);
                    var every = max > 20f ? 10f : 5f;
                    labels.Add((-10f, "-10"));
                    for (var v = 0f; v <= max + 0.01f; v += every) labels.Add((v, v.ToString("0", CultureInfo.InvariantCulture)));
                    value = _r.Boost;
                    before = _r.TrailBoost;
                    mark = _r.MaxBoost > 0.5f ? _r.MaxBoost : float.NaN;
                    thinBelow = 0f;
                    title = T.Get("speedo.dial.title.Boost");
                    unit = "PSI";
                    text = value.ToString("0.0", T.Culture);
                }
                else
                {
                    // The power in the player's unit, the scale in hundreds (as the big dial's is in thousands),
                    // up to just over the engine's peak.
                    var now = SpeedoMath.PowerIn(_r.Power, _u.Power);
                    var peak = SpeedoMath.PowerIn(_r.PeakPower, _u.Power);
                    var top = Math.Max(peak * 1.04f, now);
                    min = 0f;
                    step = top > 1000f ? 200f : 100f;
                    max = Math.Max(step, (float)Math.Ceiling(top / step) * step);
                    for (var v = 0f; v <= max + 0.01f; v += step) labels.Add((v, (v / 100f).ToString("0", CultureInfo.InvariantCulture)));
                    value = now;
                    before = float.IsNaN(_r.TrailPower) ? float.NaN : SpeedoMath.PowerIn(_r.TrailPower, _u.Power);
                    mark = peak > 1f ? peak : float.NaN;
                    thinBelow = float.NegativeInfinity;
                    title = T.Get("speedo.dial.title.Power");
                    unit = _u.PowerLabel.ToUpperInvariant();
                    text = ((int)Math.Round(now)).ToString(CultureInfo.InvariantCulture);
                }
                var degrees = LegacyArc(c, r, u, min, max, step, float.PositiveInfinity, start, sweep, 0, thinBelow, 0.93f, track);
                var wide = _d.Font == SpeedoFont.Condensed ? SpeedoFont.Wide : _d.Font;
                if (_d.tickNumbers)
                {
                    var font = FontFor(wide, 14f, false);
                    var k = InkScale(font, "0", r * 0.12f, out _);
                    foreach (var (v, s) in labels) Label(s, font, k, Point(c, r * 0.79f, degrees(v) * Rad), Alpha(_dim, 0.8f));
                }
                // The pink mark: the most boost seen, or the engine's peak power.
                if (!float.IsNaN(mark))
                {
                    var a = degrees(mark) * Rad;
                    using (var p = new Pen(_accent, 2.4f * u)) _g.DrawLine(p, Point(c, r * 0.9f, a), Point(c, r * 1.1f, a));
                }
                SatelliteTexts(c, r, title, unit, text);
                LegacyNeedle(c, r, u, degrees(value), float.IsNaN(before) ? float.NaN : degrees(before), 0.52f, 3f);
            }

            /// <summary>A small dial's name in the middle, and its unit over its value at the lower left.</summary>
            private void SatelliteTexts(PointF c, float r, string title, string unit, string text)
            {
                var wide = _d.Font == SpeedoFont.Condensed ? SpeedoFont.Wide : _d.Font;
                if (title.Length > 0)
                {
                    var font = FontFor(wide, 14f, false);
                    Label(title, font, InkScale(font, "T", r * 0.1f, out _), new PointF(c.X + r * 0.02f, c.Y - r * 0.08f), Alpha(_dim, 0.85f));
                }
                var unitFont = FontFor(wide, r * 0.2f, _d.italic);
                var uk = InkScale(unitFont, "PSI", r * 0.12f, out var unitBelow);
                using (var path = Shape(unit, unitFont))
                {
                    Scale(path, uk * LegacyUnitSqueeze, uk);
                    var ink = path.GetBounds();
                    Fill(path, _dim, c.X - r * 0.97f - ink.Left, c.Y + r * 0.36f - unitBelow);
                }
                var valueFont = FontFor(_d.Font, r * 0.5f, _d.italic);
                var height = r * 0.4f;
                var weight = height * LegacyWeight * 1.2f;
                var vk = LegacyInk(valueFont, "0", height, weight, out var below);
                using (var path = Shape(text, valueFont))
                {
                    Scale(path, vk.Width, vk.Height);
                    var ink = path.GetBounds();
                    Fill(path, _text, c.X - r * 0.97f - ink.Left, c.Y + r * 0.96f - below, weight);
                }
            }

            /// <summary>
            /// The g-force in Legacy's language: the same broken ring, faint circles at 1 and 2 g, and a dot where
            /// the car's weight is being thrown (out of the corner, forward under braking, back when speeding
            /// up), with a short trail; its size in g at the lower left.
            /// </summary>
            private void LegacyG(PointF c, float r, float u, Color? track = null)
            {
                LegacyArc(c, r, u, 0f, 4f, 1f, float.PositiveInfinity, 180f, 240f, 0, float.NegativeInfinity, 0.93f, track);
                var field = r * 0.78f;
                const float edge = 2.5f;
                var k = field / edge;
                using (var p = new Pen(Alpha(_text, 0.16f), 1.2f * u) { DashPattern = new[] { 3f, 4f } })
                {
                    _g.DrawEllipse(p, c.X - k, c.Y - k, k * 2f, k * 2f);
                    _g.DrawEllipse(p, c.X - k * 2f, c.Y - k * 2f, k * 4f, k * 4f);
                }
                using (var p = new Pen(Alpha(_text, 0.1f), u))
                {
                    _g.DrawLine(p, c.X - field, c.Y, c.X + field, c.Y);
                    _g.DrawLine(p, c.X, c.Y - field, c.X, c.Y + field);
                }
                PointF Dot(float lat, float lng)
                {
                    // The opposite of the acceleration: steering right throws the car's weight left; braking, forward (up).
                    var x = -lat;
                    var y = lng;
                    var size = (float)Math.Sqrt(x * x + y * y);
                    if (size > edge)
                    {
                        x *= edge / size;
                        y *= edge / size;
                    }
                    return new PointF(c.X + x * k, c.Y + y * k);
                }
                var trail = _r.GTrail;
                if (trail != null)
                    for (var i = trail.Length / 2 - 1; i >= 0; i--)
                    {
                        var at = Dot(trail[i * 2], trail[i * 2 + 1]);
                        var s = r * 0.05f;
                        using (var b = new SolidBrush(Alpha(_text, 0.08f + 0.06f * (trail.Length / 2 - 1 - i)))) _g.FillEllipse(b, at.X - s, at.Y - s, s * 2f, s * 2f);
                    }
                var dot = Dot(_r.LatG, _r.LongG);
                var d = r * 0.075f;
                using (var b = new SolidBrush(_accent)) _g.FillEllipse(b, dot.X - d, dot.Y - d, d * 2f, d * 2f);
                var size = (float)Math.Sqrt(_r.LatG * _r.LatG + _r.LongG * _r.LongG);
                SatelliteTexts(c, r, "", "G", size.ToString("0.00", T.Culture)); // two decimals, as the G-force box (C11)
            }

            /// <summary>How much narrower Legacy's speed and gear are drawn than Barlow Medium Italic (the game's face is narrower).</summary>
            private const float LegacySqueeze = 0.82f;

            /// <summary>
            /// How much heavier Legacy's speed and gear are drawn than Barlow Medium: a line around each figure,
            /// this share of its height wide. The game's strokes are 0.085 R thick on a 0.617 R figure, Barlow
            /// Medium's 0.067 R once narrowed (the owner's print 86).
            /// </summary>
            private const float LegacyWeight = 0.029f;

            /// <summary>The same for the gear, heavier for its size: its strokes are 0.037 R on a 0.245 R figure (print 85).</summary>
            private const float LegacyGearWeight = 0.06f;

            /// <summary>
            /// The scales (sideways, up and down) that make <paramref name="sample"/>, with a line
            /// <paramref name="weight"/> wide around it, <paramref name="inkHeight"/> tall and as wide as
            /// <see cref="LegacySqueeze"/> makes it without the line (the widths measured on the prints); and
            /// how far below the baseline its ink then ends.
            /// </summary>
            private static SizeF LegacyInk(Font font, string sample, float inkHeight, float weight, out float below)
            {
                using (var path = Shape(sample, font))
                {
                    var ink = path.GetBounds();
                    if (ink.Height <= 0f || ink.Width <= 0f)
                    {
                        below = 0f;
                        return new SizeF(1f, 1f);
                    }
                    var plain = inkHeight / ink.Height;
                    var ky = Math.Max(0.01f, (inkHeight - weight) / ink.Height);
                    var kx = Math.Max(0.01f, (ink.Width * plain * LegacySqueeze - weight) / ink.Width);
                    below = ink.Bottom * ky + weight / 2f;
                    return new SizeF(kx, ky);
                }
            }

            /// <summary>How much narrower Legacy's unit is drawn than Barlow Medium Italic.</summary>
            private const float LegacyUnitSqueeze = 0.86f;
        }
    }
}
