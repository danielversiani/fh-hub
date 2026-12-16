using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    internal static partial class SpeedoPainter
    {
        private sealed partial class Canvas
        {
            /// <summary>One plate around the model and its small dials is drawn already: the model's own straight plate is not.</summary>
            private bool _outerPlate;

            /// <summary>
            /// Legacy's extras in every model (the owner, 2026-12-15: "Deixar o \"legacy extras\" disponível pra qualquer
            /// velocimetro"). With small dials beside it, the model is drawn smaller in its part of the box and the dials
            /// in the room they make (SpeedoDesign.Satellites, ModelFrame), as Legacy makes room for its own; once the
            /// player has placed a piece, the box keeps its size and both fit in it, centred (SetDial moves the placed
            /// pieces with the model). Without small dials nothing of this runs, so every model looks as it did.
            /// </summary>
            private void DrawWithDials()
            {
                var room = _d.Satellites;
                var modelHeight = W * _d.ModelAspect;
                var (s, ox, oy) = _d.ModelFrame(_h);
                var width = W + room.Left;
                var height = modelHeight + room.Top + room.Bottom;
                var x = ox - room.Left * s;
                var y = oy - room.Top * s;
                // One plate around both for the models with a straight plate; the round dial and the Painel keep their own.
                var round = _d.Layout == SpeedoLayout.Dial && _d.Frame != SpeedoFrame.Angled;
                if (!round && _d.Layout != SpeedoLayout.Panel)
                {
                    Plate(new RectangleF(x + 3f, y + 3f, width * s - 6f, height * s - 6f), circle: false);
                    _outerPlate = true;
                }
                var state = _g.Save();
                var k = _k;
                var o = _o;
                var h = _h;
                try
                {
                    _g.TranslateTransform(ox, oy);
                    _g.ScaleTransform(s, s);
                    _k = s;
                    _o = new PointF(ox, oy);
                    _h = modelHeight;
                    DrawModel();
                    // The Painel leaves its own units behind.
                    _k = s;
                    _o = new PointF(ox, oy);
                    DrawDials(room);
                }
                finally
                {
                    _g.Restore(state);
                    _k = k;
                    _o = o;
                    _h = h;
                    _outerPlate = false;
                }
            }

            /// <summary>The small dials beside a model other than Legacy, in Legacy's language, in the model's units.</summary>
            private void DrawDials(SatelliteRoom room)
            {
                // Legacy's lines are drawn for a dial of 0.4 R, R = 138 (u = 1); these keep the same proportions.
                var u = room.Radius / (SpeedoDesign.SatelliteRadius * 138f);
                // A design whose track is clear (the classic dials) would leave the small dials' scale invisible.
                var track = _track.A >= 40 ? _track : Alpha(_text, 0.3f);
                var r = room.Radius;
                foreach (var (part, kind, x, y) in new[] { (SpeedoPart.DialTop, _d.DialTop, room.TopX, room.TopY), (SpeedoPart.DialBottom, _d.DialBottom, room.BottomX, room.BottomY) })
                {
                    if (kind == SpeedoSatellite.None) continue;
                    var at = new PointF(x, y);
                    Part(part, new RectangleF(at.X - r * 1.06f, at.Y - r * 1.06f, r * 2.12f, r * 2.12f), () => LegacySatellite(at, r, u, kind, track));
                }
            }

            // ---- The shift lights in Legacy's shapes ----

            /// <summary>Legacy's crown around a round gauge: ring pieces from 10 to 2 o'clock, between two radii.</summary>
            private void CrownAround(PointF c, float inner, float outer)
            {
                if (_d.showShiftLights) CrownLights(c, inner, outer, 1f, 218f, 322f, _d.shiftLights > 12 ? 1.7f : 2.4f);
            }

            /// <summary>The shift lights as pieces of a ring, from <paramref name="from"/> to <paramref name="to"/> degrees (Legacy's crown and every model's).</summary>
            private void CrownLights(PointF c, float inner, float outer, float u, float from, float to, float gap)
            {
                var n = _d.shiftLights;
                var on = SpeedoMath.ShiftLightsOn(_r, _d.shiftLightsFrom, n);
                var flash = (_r.AtLimiter || SpeedoMath.PastShift(_r)) && (_t * 10.0) % 1.0 < 0.5;
                var seg = (to - from - gap * (n - 1)) / n;
                for (var i = 0; i < n; i++)
                {
                    var a0 = from + i * (seg + gap);
                    var (lit, colour) = LightAt(i, n, on, flash);
                    using (var piece = RingPiece(c, inner, outer, a0, seg)) Led(piece, colour, lit, u);
                }
            }

            /// <summary>A crown in the place of a model's row of lights: a gentle arc of ring pieces across the box.</summary>
            private void CrownIn(RectangleF r, float line)
            {
                var t = line > 0f ? line : Math.Max(2f, r.Height * 0.6f);
                var (c, mid, half) = ArcFit(r, t, 0f);
                // About the row's own gaps between the lights.
                var gap = Math.Max(1.5f, t * 0.35f) / mid * 180f / (float)Math.PI;
                CrownLights(c, mid - t / 2f, mid + t / 2f, 1f, 270f - half, 270f + half, gap);
            }

            /// <summary>Legacy's straight bar of slanted lights in the place of a model's row of lights.</summary>
            private void StraightIn(RectangleF r, float line)
            {
                var h = line > 0f ? Math.Min(line, r.Height) : r.Height;
                var slant = h * (float)Math.Tan(12.0 * Math.PI / 180.0);
                StraightLights(r.X, r.Y, r.Width - slant, h, Math.Max(1f, h * 0.29f), 1f);
            }

            /// <summary>A straight bar of lights slanted like italic figures, from (<paramref name="left"/>, <paramref name="top"/>).</summary>
            private void StraightLights(float left, float top, float width, float h, float gap, float u)
            {
                var n = _d.shiftLights;
                var on = SpeedoMath.ShiftLightsOn(_r, _d.shiftLightsFrom, n);
                var flash = (_r.AtLimiter || SpeedoMath.PastShift(_r)) && (_t * 10.0) % 1.0 < 0.5;
                var w = (width - gap * (n - 1)) / n;
                var slant = h * (float)Math.Tan(12.0 * Math.PI / 180.0);
                for (var i = 0; i < n; i++)
                {
                    var x = left + i * (w + gap);
                    var (lit, colour) = LightAt(i, n, on, flash);
                    using (var light = new GraphicsPath())
                    {
                        light.AddPolygon(new[] { new PointF(x + slant, top), new PointF(x + w + slant, top), new PointF(x + w, top + h), new PointF(x, top + h) });
                        Led(light, colour, lit, u);
                    }
                }
            }

            /// <summary>
            /// An arc across a box: the centre and radius of its middle line and its half sweep (degrees), for a band
            /// <paramref name="t"/> thick whose top touches the box's top and whose ends reach its bottom corners; bent
            /// at least <paramref name="minBend"/> of the width (then it reaches a little below the box).
            /// </summary>
            private static (PointF centre, float radius, float half) ArcFit(RectangleF r, float t, float minBend)
            {
                var chord = Math.Max(1f, r.Width - t);
                var sag = Math.Max(Math.Max(0.5f, r.Height - t), chord * minBend);
                var radius = (chord * chord / 4f + sag * sag) / (2f * sag);
                var half = (float)(Math.Asin(Math.Min(1.0, chord / 2.0 / radius)) * 180.0 / Math.PI);
                return (new PointF(r.X + r.Width / 2f, r.Y + t / 2f + radius), radius, half);
            }

            // ---- TC, ABS and STAB as pieces of a ring ----

            private float RingThickness(RectangleF r) => Math.Max(4f, r.Height * 0.8f);

            /// <summary>The ring pieces' box, for the editor (RingLights draws in it).</summary>
            private RectangleF RingSpan(RectangleF r)
            {
                var t = RingThickness(r);
                var (c, mid, half) = ArcFit(r, t, 0.06f);
                return ArcBounds(c, mid - t / 2f, mid + t / 2f, 270f - half, 2f * half);
            }

            /// <summary>
            /// The assist lights in Legacy's look (2026-12-15): pieces of a ring with their names along it, in the place of
            /// the model's chips; lit solid, dark with a faint edge.
            /// </summary>
            private void RingLights(RectangleF r, List<(string text, Color colour, bool on)> chips)
            {
                var t = RingThickness(r);
                var (c, mid, half) = ArcFit(r, t, 0.06f);
                var n = chips.Count;
                var gap = 2.5f / mid * 180f / (float)Math.PI;
                var seg = (2f * half - gap * (n - 1)) / n;
                var font = FontFor(_d.Font == SpeedoFont.Condensed ? SpeedoFont.Wide : _d.Font, 14f, false);
                var k = InkScale(font, "LC", t * 0.42f, out _);
                for (var i = 0; i < n; i++)
                {
                    var (text, colour, on) = chips[i];
                    var a0 = 270f - half + i * (seg + gap);
                    using (var piece = RingPiece(c, mid - t / 2f, mid + t / 2f, a0, seg))
                    {
                        if (on)
                        {
                            using (var b = new SolidBrush(colour)) _g.FillPath(b, piece);
                        }
                        else
                        {
                            using (var b = new SolidBrush(Alpha(_dim, 0.1f))) _g.FillPath(b, piece);
                            using (var p = new Pen(Alpha(_dim, 0.45f), 1f)) _g.DrawPath(p, piece);
                        }
                    }
                    // Along the ring: degrees from 12 o'clock, clockwise.
                    ArcText(c, mid, a0 + seg / 2f + 90f, text, font, k, on ? Color.FromArgb(0x10, 0x10, 0x10) : Alpha(_dim, 0.85f), bold: t * 0.025f);
                }
            }

            // ---- The gear's chevrons ----

            /// <summary>
            /// Legacy's chevrons by any gear (2026-12-15): inside a gear box, at its top and its bottom (so they never cover
            /// the model's other pieces); above and below a ring, as on Legacy. Up in green when it is time to shift up,
            /// down in blue to shift down (the model's arrows' colours); faint while they say nothing.
            /// </summary>
            private void GearChevrons(RectangleF r, bool ring, bool shift, bool down)
            {
                var (up, low, w) = ChevronPlaces(r, ring);
                Chevron(up, w, up: true, shift ? Green : Alpha(_text, 0.12f));
                Chevron(low, w, up: false, down ? Blue : Alpha(_text, 0.12f));
            }

            private static (PointF up, PointF down, float width) ChevronPlaces(RectangleF r, bool ring)
            {
                var cx = r.X + r.Width / 2f;
                if (ring)
                {
                    // As on Legacy: 0.575 of the ring's radius wide, a third of the radius out from the ring.
                    var radius = r.Width / 2f;
                    var cy = r.Y + r.Height / 2f;
                    var off = radius * 1.33f;
                    return (new PointF(cx, cy - off), new PointF(cx, cy + off), radius * 0.575f);
                }
                // Small, at the box's edges, clear of the figure (which grows for a moment on a change).
                var w = Math.Min(r.Width * 0.3f, r.Height * 0.08f / 0.42f);
                var half = w * 0.42f / 2f;
                var edge = r.Height * 0.035f + w * 0.08f;
                return (new PointF(cx, r.Y + edge + half), new PointF(cx, r.Bottom - edge - half), w);
            }

            /// <summary>The box of the chevrons by a ring, for the gear's piece.</summary>
            private static RectangleF ChevronSpan(RectangleF r)
            {
                var (up, down, w) = ChevronPlaces(r, ring: true);
                var h = w * 0.42f / 2f + w * 0.1f;
                return RectangleF.FromLTRB(up.X - w / 2f - 1f, up.Y - h - 1f, down.X + w / 2f + 1f, down.Y + h + 1f);
            }
        }
    }
}
