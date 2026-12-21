using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Look;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Speedo
{
    internal static partial class SpeedoPainter
    {
        private sealed partial class Canvas
        {
            /// <summary>
            /// The wide dash in the cards' language (the owner, 2026-12-19, on the demo: "O velocímetro melhorou, mas eu
            /// prefiro o tacômetro pra cima, em baixo da shiftlight, e usando barrinhas em vez de bolinhas, mas dá pra ter
            /// as duas coisas como opção"). 300 × 175.5, the demo's 420 × 246 card: the shift lights on top, the RPM band
            /// right under them (bars; round dots with the Dots fill), the learned shift point as a notch in the accent
            /// colour, then one big row (the speed on the left, the gear in the middle, the RPM with its shift point on the
            /// right) and the assists and the clock along the bottom. The big numbers are dot-matrix digits in the Dots face
            /// and the design's font otherwise; the small texts stay in a plain face. Every piece goes through
            /// <see cref="Part"/>, so the player can organize them. Nothing is kept between pictures: a plate, the lights,
            /// one band and a few hundred discs are a few ms.
            /// </summary>
            private void DrawWide()
            {
                Plate(new RectangleF(3f, 3f, 294f, _h - 6f), circle: false);
                var small = SmallFont(11f);
                // The lights' row and the band keep their places with the lights off (the agent's choice: a piece turned
                // off never moves the others, so a placed piece stays put).
                var lights = new RectangleF(14f, 12f, 272f, 10f);
                Part(SpeedoPart.ShiftLights, lights, () => ShiftLights(lights));
                var band = new RectangleF(14f, 28f, 272f, Math.Max(6f, Math.Min(16f, _d.thickness)));
                Part(SpeedoPart.Tach, RectangleF.Inflate(band, 0f, 2f), () =>
                {
                    LineBand(band, false, _share);
                    GhostLine(band, false);
                    ShiftNotch(band);
                });
                var top = band.Bottom;
                if (_d.showPedals)
                {
                    var pedals = new RectangleF(14f, top + 3f, 272f, 7f);
                    Part(SpeedoPart.Pedals, pedals, () => Pedals(pedals, upright: false));
                    top += 10f;
                }
                // The big row: the gear in the middle, as tall as the row allows; the speed and the RPM beside it, each a
                // number over its labels, the two blocks centred on the row together and their digits on one baseline.
                var rowTop = Math.Max(52f, top + 8f);
                var rowHeight = _h - 26f - rowTop;
                var gearHeight = Math.Min(90f, rowHeight - 4f);
                var gear = new RectangleF(112f, rowTop + (rowHeight - gearHeight) / 2f, 76f, gearHeight);
                // The shift arrow sits at the gear's right (to 207): the right column starts past it (the review of 2026-12-19).
                const float rightX = 212f, rightWidth = 74f;
                Part(SpeedoPart.Gear, GearSpan(gear), () =>
                {
                    if (_d.Font == SpeedoFont.Dots) DotGear(gear);
                    else Gear(gear, ring: false);
                });
                const float block = 76f;
                var blockTop = rowTop + (rowHeight - block) / 2f;
                var speed = new RectangleF(14f, blockTop, 94f, 62f);
                Part(SpeedoPart.Speed, speed, () =>
                {
                    // The dot digits fill their box at 100%: a bigger size would run into the gear, so the slider only shrinks
                    // them here (the review of 2026-12-19); the design's fonts grow as in the other layouts.
                    BigNumber(SpeedText, "888", new RectangleF(speed.X, speed.Y, speed.Width, 44f), _text, StringAlignment.Near, _d.speedSize, 52f, shrinkOnly: true);
                    var row = new List<Piece>();
                    if (_d.showUnit) row.Add(new Piece(_u.SpeedLabel, _dim, 0f));
                    if (GhostSpeedText is string ghostSpeed) row.Add(new Piece(ghostSpeed, _ghostColour, row.Count == 0 ? 0f : 0.5f));
                    Pieces(row, small, new RectangleF(speed.X, speed.Y + 48f, speed.Width, 14f), StringAlignment.Near);
                });
                // The right column: the RPM in numbers with its unit and the learned shift point ("troca 7.900"); with "RPM
                // as a number" off, the power or the boost takes its place (as on the Digital). The small values left over
                // go under the speed's unit, on the left (the agent's choice: the right column is full).
                var g = _ghost;
                var numbers = new List<(SpeedoPart Part, string Value, string Label, Color Colour, string? Ghost, int Digits)>();
                if (_d.showRpm)
                    numbers.Add((SpeedoPart.Rpm, RpmNumber(_r.Rpm), "rpm", InRed ? Red : _text, g.HasValue ? RpmNumber(g.Value.Rpm) : null, Math.Max(4, RpmNumber(_r.MaxRpm).Length)));
                if (_d.showPower)
                    numbers.Add((SpeedoPart.Power, ((int)Math.Round(SpeedoMath.PowerIn(_r.Power, _u.Power))).ToString(CultureInfo.InvariantCulture), _u.PowerLabel, _text,
                                 g.HasValue ? GhostPower(g.Value) : null, 3));
                if (_d.showBoost) numbers.Add((SpeedoPart.Boost, BoostNumber(_r.Boost), _u.BoostLabel, _text, g.HasValue ? GhostBoost(g.Value) : null, 4));
                if (numbers.Count > 0)
                {
                    var (part, value, label, colour, ghost, digits) = numbers[0];
                    // The digits keep their size as the value changes: the cell comes from as many eights.
                    var reference = new string('8', Math.Max(digits, value.Length));
                    var shiftText = part == SpeedoPart.Rpm && _r.ShiftRpm > 0f
                        ? T.Format("speedo.wide.shift", ((int)Math.Round(_r.ShiftRpm / 10f) * 10).ToString("N0", T.Culture))
                        : null;
                    // The same box whether the shift point is known yet or not, so a moved piece never hops when the curve is
                    // learned or the car changes (the review of 2026-12-19): the line stays blank until then.
                    var right = new RectangleF(rightX, blockTop + 14f, rightWidth, 62f);
                    Part(part, right, () =>
                    {
                        BigNumber(value, reference, new RectangleF(right.X, right.Y, right.Width, 30f), colour, StringAlignment.Far, 1f, 34f);
                        Pieces(Line(new List<Extra> { new Extra(label, ghost) }, _dim), small, new RectangleF(right.X, right.Y + 34f, right.Width, 14f), StringAlignment.Far);
                        if (shiftText != null) Text(shiftText, small, _dim, new RectangleF(right.X, right.Y + 48f, right.Width, 14f), StringAlignment.Far);
                    });
                }
                if (numbers.Count > 1)
                {
                    var more = new List<(SpeedoPart part, Extra extra)>();
                    for (var i = 1; i < numbers.Count; i++) more.Add((numbers[i].Part, new Extra(numbers[i].Value + " " + numbers[i].Label, numbers[i].Ghost)));
                    ValueRow(more, small, new RectangleF(14f, blockTop + 62f, 94f, 14f), StringAlignment.Near);
                }
                // Along the bottom: the assists on the left, the clock on the right.
                var chips = new RectangleF(14f, _h - 22f, 120f, 14f);
                Part(SpeedoPart.Assists, ChipsSpan(chips, alignLeft: true), () => Lights(chips, alignLeft: true));
                if (ClockText is string clock)
                {
                    var at = new RectangleF(190f, _h - 23f, 96f, 16f);
                    Part(SpeedoPart.Clock, at, () => Text(clock, SmallFont(12f), _dim, at, StringAlignment.Far));
                }
            }

            private static string RpmNumber(float rpm) => ((int)Math.Round(rpm / 10f) * 10).ToString(CultureInfo.InvariantCulture);

            /// <summary>
            /// The wide dash's small texts: a plain face with the dot matrix (its labels read better in one than in the
            /// condensed face the Dots font falls back to), the design's own font otherwise.
            /// </summary>
            private Font SmallFont(float px) =>
                _d.Font == SpeedoFont.Dots ? FontFor(SpeedoFont.Simple, px, false) : FontFor(_d.Font, px, _d.italic);

            /// <summary>
            /// A big number of the wide dash: dot-matrix digits in the Dots face, at the cell that fits
            /// <paramref name="reference"/> in the box (so the digits keep their size as the value changes) times
            /// <paramref name="scale"/>; the design's font at <paramref name="fontPx"/> × <paramref name="scale"/> otherwise.
            /// Past the box the number spills over, as the other layouts' fonts do: the player can move the piece.
            /// </summary>
            private void BigNumber(string text, string reference, RectangleF r, Color colour, StringAlignment align, float scale, float fontPx, bool shrinkOnly = false)
            {
                if (_d.Font == SpeedoFont.Dots)
                {
                    DotText.Draw(_g, text, r, colour, align, DotText.CellFor(reference, r.Size) * (shrinkOnly ? Math.Min(1f, scale) : scale));
                    return;
                }
                Text(text, FontFor(_d.Font, fontPx * scale, _d.italic), colour, r, align);
            }

            /// <summary>
            /// The gear as one big dot-matrix figure with no box around it (the card's look); the shift arrow, the ghost's
            /// gear and the chevrons as <see cref="Gear"/> has them, in the same colours (green to shift up, blue to shift
            /// down, the red zone's while the engine is in it).
            /// </summary>
            private void DotGear(RectangleF r)
            {
                var pop = _d.gearPop ? 1f + 0.28f * Math.Max(0f, 1f - _r.SinceGearChange / 0.25f) : 1f;
                var shift = _d.showShiftArrow && SpeedoMath.ShiftUp(_r);
                var down = _d.showShiftArrow && !shift && _r.ShiftDown;
                var colour = shift ? Green : down ? Blue : InRed ? Red : _text;
                // The figure takes the box's height; with the chevrons on, the room they take above and below (as Gear()'s
                // 0.72 of the box leaves it). The size slider only shrinks it: the box is the card's row (the review of 2026-12-19).
                var room = _d.gearChevrons ? r.Height * 0.72f : r.Height;
                var cell = room / DotMatrix.Lines * Math.Min(1f, _d.gearSize) * pop;
                DotText.Draw(_g, SpeedoMath.GearText(_r.Gear), r, colour, StringAlignment.Center, cell);
                GhostGear(r, arrowRight: true);
                if (_d.gearChevrons) GearChevrons(r, ring: false, shift, down);
                if (shift || down) ShiftArrow(r, arrowRight: true, up: shift);
            }

            /// <summary>The shift arrow beside a gear drawn without its box: the triangle <see cref="Gear"/> draws, up in green or down in blue.</summary>
            private void ShiftArrow(RectangleF r, bool arrowRight, bool up)
            {
                var s = Math.Min(14f, r.Height * 0.32f);
                var x = arrowRight ? r.Right + 5f : r.Left - 5f - s;
                var y = r.Top + r.Height * 0.5f - s * 0.5f;
                using (var b = new SolidBrush(up ? Green : Blue))
                    _g.FillPolygon(b, up
                        ? new[] { new PointF(x + s / 2f, y), new PointF(x + s, y + s), new PointF(x, y + s) }
                        : new[] { new PointF(x, y), new PointF(x + s, y), new PointF(x + s / 2f, y + s) });
            }

            /// <summary>The learned shift point as a thin notch in the accent colour over the band (as the Painel marks it on its scale).</summary>
            private void ShiftNotch(RectangleF band)
            {
                if (_r.MaxRpm <= 1000f) return;
                var x = band.Left + band.Width * Math.Min(1f, SpeedoMath.ShiftTarget(_r) / _r.MaxRpm);
                using (var b = new SolidBrush(_accent)) _g.FillRectangle(b, x - 1f, band.Top - 2f, 2f, band.Height + 4f);
            }

            /// <summary>
            /// The RPM as a row of round dots in whole cells (the cards' meters; the owner, 2026-12-19: bars or dots as
            /// options), one per segment along a straight band: lit in the fill's colour up to the needle, faint in the
            /// track's past it (the red zone's, faded), with the glow the segments have.
            /// </summary>
            private void DotBand(RectangleF r, bool upright, float share)
            {
                var count = Math.Max(1, _d.segments);
                var length = upright ? r.Height : r.Width;
                var across = upright ? r.Width : r.Height;
                var step = length / count;
                var size = Math.Min(across, step * 0.8f);
                if (size < 0.5f) return;
                for (var i = 0; i < count; i++)
                {
                    var a = i / (float)count;
                    var on = a < share;
                    var colour = on ? FillAt(a) : a >= _redShare ? Alpha(_red, 0.35f) : _track;
                    if (colour.A == 0) continue;
                    var along = step * (i + 0.5f);
                    var dot = upright
                        ? new RectangleF(r.Left + (r.Width - size) / 2f, r.Bottom - along - size / 2f, size, size)
                        : new RectangleF(r.Left + along - size / 2f, r.Top + (r.Height - size) / 2f, size, size);
                    if (on && _glow > 0.01f)
                    {
                        using (var path = Circle(dot)) Glow(path, colour, 0.5f, _glow * 0.5f);
                    }
                    using (var b = new SolidBrush(colour)) _g.FillEllipse(b, dot);
                }
            }
        }
    }
}
