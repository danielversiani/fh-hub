using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The suspension box (the owner, 2026-12-11), from <see cref="Frame.Suspension"/>: four bars around a
    /// car seen from above, like the tyres box, each filling with the travel used, with the bump-stop zone,
    /// the peak of the last seconds, the value and the bump-stop hits (the default), or four thin lines over
    /// the last seconds with each wheel's value in a legend.
    /// </summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// The wheels' colours in the lines (FL, FR, RL, RR): four far apart, none of them the ghost's purple,
        /// the bump stop's red or the hanging wheel's blue, so each line's dot visibly changes at an alert
        /// (FL was sky blue until 2026-12-11, next to the hanging wheel's blue: now pink).
        /// </summary>
        private static readonly Color[] SuspensionColours =
        {
            Color.FromArgb(0xF4, 0x72, 0xB6),
            Color.FromArgb(0xFA, 0xCC, 0x15),
            Color.FromArgb(0x34, 0xD3, 0x99),
            Color.FromArgb(0xF5, 0xF7, 0xFA),
        };

        /// <summary>The bump-stop zone: the top of the travel (5%) tinted red.</summary>
        private const float SuspensionBumpZone = 0.05f;

        /// <summary>The values' figures (0–999), made once, so drawing the box makes no strings.</summary>
        private static readonly string[] SuspensionFigures = new string[1000];

        /// <summary>The wheels' names' keys (DE/FL …), in <see cref="SuspensionReading.Wheels"/>' order.</summary>
        private static readonly string[] SuspensionWheelKeys = { "suspension.wheel.0", "suspension.wheel.1", "suspension.wheel.2", "suspension.wheel.3" };

        /// <summary>The ink height of Segoe UI's capitals, per em (to stand a label on a line).</summary>
        private const float SuspensionCapHeight = 0.7f;

        /// <summary>The suspension box, in the look chosen (<see cref="BoxOptions.SuspensionLook"/>), over the shared background.</summary>
        private static void Suspension(Graphics g, Rectangle r, Frame f, BoxStyle style)
        {
            var s = f.Suspension ?? SuspensionReading.None;
            if (Options.SuspensionLook == SuspensionLook.Trace) SuspensionTrace(g, r, s);
            else SuspensionBars(g, r, s);
        }

        /// <summary>The values are in mm: the option asks for it and the game's metres gave every wheel's travel.</summary>
        private static bool SuspensionInMm(SuspensionReading s) =>
            Options.SuspensionUnit == SuspensionUnit.Millimetres && s.Valid && s.HasMillimetres;

        /// <summary>A wheel's value without its unit: "63" (%) or "84" (mm); a dash with no reading.</summary>
        private static string SuspensionFigure(SuspensionReading s, int wheel, bool mm)
        {
            if (!s.Valid) return "–";
            var w = s.Wheels[wheel];
            var n = (int)Math.Round(mm ? w.Millimetres : Math.Max(0f, Math.Min(1f, w.Travel01)) * 100f);
            if (n < 0 || n >= SuspensionFigures.Length) return n.ToString(CultureInfo.InvariantCulture);
            return SuspensionFigures[n] ??= n.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A value as the box writes it: the figures in Bahnschrift with the unit smaller and muted beside
        /// them, starting at <paramref name="x"/> (<paramref name="align"/> −1), centred on it (0) or ending
        /// there (1). The figures are tabular, so a value that changes never jitters. Returns its width.
        /// </summary>
        private static float SuspensionValue(Graphics g, string figure, string unit, float cap, Color colour, float x, float bottom, int align)
        {
            var face = DisplayFace;
            var unitCap = cap * 0.58f;
            var gap = unit.Length > 1 ? cap * 0.22f : cap * 0.1f;
            var unitWidth = unit.Length > 0 && figure != "–" ? OutlineWidth(face, unit, unitCap, 0f, false, 1f) : 0f;
            var figureWidth = OutlineWidth(face, figure, cap, 0f, true, 1f);
            var width = figureWidth + (unitWidth > 0f ? gap + unitWidth : 0f);
            var left = align > 0 ? x - width : align == 0 ? x - width / 2f : x;
            Figures(g, face, figure, cap, colour, left, bottom);
            if (unitWidth > 0f) Figures(g, face, unit, unitCap, SuspensionDim, left + figureWidth + gap, bottom, tabular: false);
            return width;
        }

        /// <summary>The widest a value can be in its unit ("100%", "888 mm"), to size the type once for any value.</summary>
        private static float SuspensionValueWidth(float cap, bool mm)
        {
            var face = DisplayFace;
            var unit = mm ? "mm" : "%";
            var gap = mm ? cap * 0.22f : cap * 0.1f;
            return OutlineWidth(face, mm ? "888" : "100", cap, 0f, true, 1f) + gap + OutlineWidth(face, unit, cap * 0.58f, 0f, false, 1f);
        }

        /// <summary>
        /// A label in Segoe UI standing on <paramref name="baseline"/>, starting at <paramref name="x"/>
        /// (<paramref name="align"/> −1), centred on it (0) or ending there (1), measured to its letters (not
        /// GDI+'s padded box), so it lines up with the values; with the dark shadow when the box behind is
        /// light or missing. Only drawn in kept layers.
        /// </summary>
        private static float SuspensionLabel(Graphics g, string text, Font font, Color colour, float x, float baseline, int align)
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                var family = font.FontFamily;
                var ascent = font.Size * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
                var width = g.MeasureString(text, font, PointF.Empty, format).Width;
                var left = align > 0 ? x - width : align == 0 ? x - width / 2f : x;
                var top = baseline - ascent;
                // The player's own shadow and text colour (2026-12-15), or the app's.
                if (!OwnShadow(g, text, font, new RectangleF(left, top, 0f, 0f), format) && _shadow)
                    using (var dark = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.DrawString(text, font, dark, left + 1f, top + 1f, format);
                using (var b = new SolidBrush(InkOf(colour))) g.DrawString(text, font, b, left, top, format);
                return width;
            }
        }

        /// <summary>A label's width as <see cref="SuspensionLabel"/> draws it.</summary>
        private static float SuspensionLabelWidth(Graphics g, string text, Font font)
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
                return g.MeasureString(text, font, PointF.Empty, format).Width;
            }
        }

        // ---- Bars ----

        /// <summary>
        /// Four bars around a car seen from above (front up), like the tyres box: each fills from the bottom
        /// with the travel used (lime, amber from 90%, red at the bump stop with the alert option), over a
        /// track with the bump-stop zone red at its top and notches every 25%. A white tick with a small
        /// pointer marks the highest travel of the last 3 s. Each wheel's name, value and bump-stop hits sit
        /// on the outer side of its bar, the left ones ending at it. The alert lights a bar's outline red at
        /// the bump stop and blue with the wheel hanging. The title, the car, the tracks, the names and the
        /// hits (they change a few times a lap) are kept in a picture.
        /// </summary>
        private static void SuspensionBars(Graphics g, Rectangle r, SuspensionReading s)
        {
            var h = (float)r.Height;
            var pad = Pad(r);
            var titleSize = TitleSize(r);
            var top = r.Top + pad * 0.6f + titleSize * TextScale * 1.7f;
            var body = new RectangleF(r.Left + pad, top, r.Width - pad * 2f, r.Bottom - pad * 0.75f - top);

            // The car: slim, as tall as the body; the bars at its four corners, mostly outside it.
            var carH = body.Height;
            var carW = Math.Min(body.Width * 0.2f, carH * 0.26f);
            var car = new RectangleF(body.Left + (body.Width - carW) / 2f, body.Top, carW, carH);
            var barH = carH * 0.43f;
            var barW = Math.Max(4f, Math.Min(Math.Min(carW * 0.34f, barH * 0.2f), body.Width * 0.075f)) * (_cards ? 1.3f : 1f);
            var bars = new RectangleF[4];
            for (var i = 0; i < 4; i++)
            {
                var left = i % 2 == 0;
                var front = i < 2;
                var x = left ? car.Left - barW * 0.7f : car.Right - barW * 0.3f;
                var y = front ? car.Top + carH * 0.02f : car.Bottom - carH * 0.02f - barH;
                // Whole pixels, so the edges stay sharp.
                bars[i] = new RectangleF((float)Math.Round(x), (float)Math.Round(y), (float)Math.Round(barW), (float)Math.Round(barH));
            }

            // The type, from the room on each side and the bars' height.
            var gap = Math.Max(4f, barW * 0.5f);
            var textW = bars[0].Left - gap - body.Left;
            // Too small to draw anything but the title.
            var small = body.Width < 60f || body.Height < 36f || textW < 14f;
            var mm = SuspensionInMm(s);
            // Its words and figures follow the box (2026-12-21: no hard ceilings, SoftCap; the names and hits from 10 px).
            var valueCap = Math.Max(7f, SoftCap(barH * 0.3f, 34f));
            var widest = SuspensionValueWidth(valueCap, mm);
            if (widest > textW) valueCap = Math.Max(6f, valueCap * textW / widest);
            var labelFont = FontOf(Math.Max(MinWords, SoftCap(Math.Min(barH * 0.17f, valueCap * 0.62f), 12f)), true);
            var countPixels = SoftCap(Math.Min(barH * 0.15f, valueCap * 0.56f), 11f);
            var countFont = FontOf(Math.Max(MinWords, countPixels), false);
            var labelCap = labelFont.Size * SuspensionCapHeight;
            var countCap = countFont.Size * SuspensionCapHeight;
            var gap1 = valueCap * 0.42f;
            var gap2 = valueCap * 0.45f;
            // The hits only where they fit beside the bar and can be read (a very small box leaves them out).
            var counting = Options.suspensionCount && s.Valid && countPixels >= 7f && labelCap + gap1 + valueCap + gap2 + countCap <= barH * 1.05f;
            var stack = labelCap + gap1 + valueCap + (counting ? gap2 + countCap : 0f);

            // Where each wheel's text stands: the name's line, the value's and the hits'.
            var anchors = new float[4];
            var labelLines = new float[4];
            var valueLines = new float[4];
            for (var i = 0; i < 4; i++)
            {
                var bar = bars[i];
                anchors[i] = i % 2 == 0 ? bar.Left - gap : bar.Right + gap;
                var stackTop = bar.Top + (bar.Height - stack) / 2f;
                labelLines[i] = stackTop + labelCap;
                valueLines[i] = labelLines[i] + gap1 + valueCap;
            }

            var still = string.Concat(_shadow ? "1" : "0", counting ? "|c" : "|-", mm ? "|mm" : "|%", small ? "|s" : "|", T.Get("suspension.title"), "|",
                                      SuspensionCounts(s, counting), T.Get(SuspensionWheelKeys[0]), T.Get(SuspensionWheelKeys[1]),
                                      T.Get(SuspensionWheelKeys[2]), T.Get(SuspensionWheelKeys[3]));
            DrawKept(g, "suspension-bars", r, still, kg =>
            {
                Title(kg, r, T.Get("suspension.title"));
                if (small) return;
                if (_cards) SuspensionFrame(kg, car, bars);
                else SuspensionCar(kg, car);
                for (var i = 0; i < 4; i++)
                {
                    var bar = bars[i];
                    var right = i % 2 == 0;
                    if (_cards)
                    {
                        // The dots are drawn with the travel; here the names and the hits.
                        // The fonts' sizes already carry the box's text size (2026-12-20): taken out before they are asked again.
                        CardMono(kg, T.Get(SuspensionWheelKeys[i]), labelFont.Size / TextScale * 0.95f, CardMuted, anchors[i], labelLines[i], right ? 1 : -1, textW);
                        if (counting)
                            CardSay(kg, T.Format("suspension.hits", s.Wheels[i].BottomOuts), countFont.Size / TextScale, s.Wheels[i].BottomOuts > 0 ? Warn : CardMuted,
                                    anchors[i], valueLines[i] + gap2 + countCap, right ? 1 : -1, textW);
                        continue;
                    }
                    using (var track = new SolidBrush(_shadow ? Color.FromArgb(130, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255)))
                        kg.FillRectangle(track, bar);
                    var zone = Math.Max(2f, (float)Math.Round(bar.Height * SuspensionBumpZone));
                    using (var red = new SolidBrush(Color.FromArgb(170, Bad))) kg.FillRectangle(red, bar.Left, bar.Top, bar.Width, zone);
                    using (var edge = new Pen(Color.FromArgb(_shadow ? 110 : 70, 255, 255, 255), 1f))
                        kg.DrawRectangle(edge, bar.Left - 0.5f, bar.Top - 0.5f, bar.Width, bar.Height);
                    SuspensionLabel(kg, T.Get(SuspensionWheelKeys[i]), labelFont, SuspensionDim, anchors[i], labelLines[i], right ? 1 : -1);
                    if (counting)
                    {
                        var hits = s.Wheels[i].BottomOuts;
                        var text = T.Format("suspension.hits", hits);
                        var font = countFont;
                        var width = SuspensionLabelWidth(kg, text, font);
                        if (width > textW) font = FontOf(Math.Max(6f, font.Size / TextScale * textW / width), false);
                        SuspensionLabel(kg, text, font, hits > 0 ? Warn : SuspensionDim, anchors[i], valueLines[i] + gap2 + countCap, right ? 1 : -1);
                    }
                }
            });
            if (small) return;

            var alert = Options.suspensionAlert;
            var unit = mm ? "mm" : "%";
            var thin = Math.Max(1f, (float)Math.Round(barW * 0.1f));
            using (var notch = new Pen(Color.FromArgb(150, 14, 16, 18), 1f))
            using (var peak = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
            {
                for (var i = 0; i < 4; i++)
                {
                    var bar = bars[i];
                    var w = s.Valid ? s.Wheels[i] : default;
                    var bottomOut = s.Valid && alert && w.BottomOut;
                    var topOut = s.Valid && alert && w.TopOut && !bottomOut;
                    if (_cards)
                    {
                        var used = s.Valid ? Math.Max(0f, Math.Min(1f, w.Travel01)) : 0f;
                        CardColumn(g, RectangleF.Inflate(bar, -1f, -1f), 2, used, bottomOut ? Bad : topOut ? Cold : used >= 0.9f ? Warn : CardText, Color.FromArgb(150, Bad));
                    }
                    if (topOut && !_cards)
                        using (var tint = new SolidBrush(Color.FromArgb(70, Cold))) g.FillRectangle(tint, bar);

                    // The travel used, with a lighter edge where it ends.
                    var travel = s.Valid ? Math.Max(0f, Math.Min(1f, w.Travel01)) : 0f;
                    var filled = bar.Height * travel;
                    if (filled >= 0.5f && !_cards)
                    {
                        var colour = bottomOut ? Bad : travel >= 0.9f ? Warn : Accent;
                        using (var b = new SolidBrush(colour)) g.FillRectangle(b, bar.Left, bar.Bottom - filled, bar.Width, filled);
                        using (var lit = new SolidBrush(Blend(colour, Color.White, 0.55f)))
                            g.FillRectangle(lit, bar.Left, bar.Bottom - filled, bar.Width, Math.Min(filled, thin));
                    }
                    // Notches every 25% across the bar, over the fill.
                    for (var q = 1; q < 4 && !_cards; q++)
                    {
                        var y = (float)Math.Round(bar.Bottom - bar.Height * q / 4f) + 0.5f;
                        g.DrawLine(notch, bar.Left, y, bar.Right, y);
                    }

                    // The highest travel of the last 3 s: a tick across the bar and a pointer on the car's side.
                    if (s.Valid && w.Peak > 0.005f)
                    {
                        var py = bar.Bottom - bar.Height * Math.Min(1f, w.Peak);
                        var tick = Math.Max(1.5f, barW * 0.16f);
                        g.FillRectangle(peak, bar.Left - 1f, py - tick / 2f, bar.Width + 2f, tick);
                        var size = Math.Max(2.5f, barW * 0.32f);
                        var inner = i % 2 == 0 ? bar.Right + 1f : bar.Left - 1f;
                        var outward = i % 2 == 0 ? 1f : -1f;
                        g.FillPolygon(peak, new[]
                        {
                            new PointF(inner, py),
                            new PointF(inner + outward * size, py - size * 0.7f),
                            new PointF(inner + outward * size, py + size * 0.7f),
                        });
                    }

                    // The alert: the outline red at the bump stop, blue with the wheel hanging.
                    if ((bottomOut || topOut) && _cards)
                    {
                        using (var shape = Corners(RectangleF.Inflate(bar, barW * 0.16f, barW * 0.16f), barW * 0.35f))
                        using (var pen = new Pen(bottomOut ? Bad : Cold, Math.Max(1.5f, barW * 0.12f)))
                            g.DrawPath(pen, shape);
                    }
                    else if (bottomOut || topOut)
                    {
                        var edge = bottomOut ? Bad : Cold;
                        var width = Math.Max(1.5f, barW * 0.16f);
                        using (var glow = new Pen(Color.FromArgb(90, edge), width * 2.6f)) g.DrawRectangle(glow, bar.Left, bar.Top, bar.Width, bar.Height);
                        using (var pen = new Pen(edge, width)) g.DrawRectangle(pen, bar.Left, bar.Top, bar.Width, bar.Height);
                    }

                    var leftSide = i % 2 == 0;
                    SuspensionValue(g, SuspensionFigure(s, i, mm), unit, valueCap, s.Valid ? Text : Muted, anchors[i], valueLines[i], leftSide ? 1 : -1);
                }
            }
        }

        /// <summary>The hits, for the kept picture's key: it is drawn again when one changes.</summary>
        private static string SuspensionCounts(SuspensionReading s, bool counting)
        {
            if (!counting) return "";
            var w = s.Wheels;
            return string.Concat(SuspensionFigureOf(w[0].BottomOuts), ",", SuspensionFigureOf(w[1].BottomOuts), ",",
                                 SuspensionFigureOf(w[2].BottomOuts), ",", SuspensionFigureOf(w[3].BottomOuts), "|");
        }

        private static string SuspensionFigureOf(int n) =>
            n >= 0 && n < SuspensionFigures.Length ? SuspensionFigures[n] ??= n.ToString(CultureInfo.InvariantCulture) : n.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// The car seen from above, front up, like the tyres box's: a slim body and a windscreen. Dark when
        /// the box behind is light or missing, so it stays a shape over a bright sky.
        /// </summary>
        private static void SuspensionCar(Graphics g, RectangleF car)
        {
            using (var fill = new SolidBrush(_shadow ? Color.FromArgb(110, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)))
            using (var path = Rounded(car, 2f))
                g.FillPath(fill, path);
            using (var glass = new SolidBrush(Color.FromArgb(_shadow ? 90 : 55, 255, 255, 255)))
                g.FillPolygon(glass, new[]
                {
                    new PointF(car.Left + car.Width * 0.16f, car.Top + car.Height * 0.3f), new PointF(car.Right - car.Width * 0.16f, car.Top + car.Height * 0.3f),
                    new PointF(car.Right - car.Width * 0.26f, car.Top + car.Height * 0.37f), new PointF(car.Left + car.Width * 0.26f, car.Top + car.Height * 0.37f),
                });
        }

        /// <summary>The car in a card (2026-12-19): a hairline body with its windscreen and the two axles to the wheels.</summary>
        private static void SuspensionFrame(Graphics g, RectangleF car, RectangleF[] bars)
        {
            var body = RectangleF.Inflate(car, -car.Width * 0.24f, 0f);
            using (var pen = new Pen(Color.FromArgb(_shadow ? 150 : 80, CardText), Math.Max(1f, car.Width * 0.025f)) { LineJoin = LineJoin.Round })
            {
                for (var axle = 0; axle < 2; axle++)
                {
                    var y = (float)Math.Round(bars[axle * 2].Top + bars[axle * 2].Height / 2f) + 0.5f;
                    g.DrawLine(pen, bars[axle * 2].Right + 3f, y, body.Left, y);
                    g.DrawLine(pen, body.Right, y, bars[axle * 2 + 1].Left - 3f, y);
                }
                using (var path = Corners(body, body.Width * 0.3f)) g.DrawPath(pen, path);
                var top = car.Top + car.Height * 0.3f;
                g.DrawLines(pen, new[]
                {
                    new PointF(body.Left + body.Width * 0.14f, top + body.Width * 0.22f), new PointF(body.Left + body.Width * 0.24f, top),
                    new PointF(body.Right - body.Width * 0.24f, top), new PointF(body.Right - body.Width * 0.14f, top + body.Width * 0.22f),
                });
            }
        }

        /// <summary>The names' and hits' grey: lighter when the box behind is light or missing, to read over a bright sky.</summary>
        private static Color SuspensionDim => _shadow ? Color.FromArgb(0xC9, 0xCE, 0xD3) : Muted;

        // ---- Lines ----

        /// <summary>
        /// Four thin lines (FL, FR, RL, RR) over the last seconds (the option, written at the title's right),
        /// the travel used going up, on a darker plot with faint lines every 25% and every second (two past
        /// 6 s) and the bump-stop band red at the top. A dot marks where each line is now, red at the bump
        /// stop and blue with the wheel hanging (the alert option). When the box behind is light or missing,
        /// each line gets a dark edge, so it reads over a bright sky. Under the plot, the legend: each wheel's
        /// colour, name and value now, on one line when the box is wide enough, else the name over the value.
        /// The title, the plot and the legend's names are kept in a picture.
        /// </summary>
        private static void SuspensionTrace(Graphics g, Rectangle r, SuspensionReading s)
        {
            var h = (float)r.Height;
            var pad = Pad(r);
            var titleSize = TitleSize(r);
            var titleY = r.Top + pad * 0.6f;
            var seconds = Math.Max(BoxOptions.MinTraceSeconds, Math.Min(BoxOptions.MaxTraceSeconds, Options.suspensionTraceSeconds));
            var mm = SuspensionInMm(s);
            var unit = mm ? "mm" : "%";

            // The legend: four columns under the plot.
            var left = r.Left + pad;
            var width = r.Width - pad * 2f;
            var columnGap = Math.Max(4f, width * 0.035f);
            var column = (width - columnGap * 3f) / 4f;
            // The legend follows the box (2026-12-21: no hard ceilings, SoftCap; its names from 10 px).
            var target = Math.Max(7f, SoftCap(h * 0.066f, 18f));
            var names = new string[4];
            var letters = 0;
            for (var i = 0; i < 4; i++)
            {
                names[i] = T.Get(SuspensionWheelKeys[i]);
                letters = Math.Max(letters, names[i].Length);
            }
            // About a capital's width per letter in Segoe UI Bold (the names are two capitals): no measuring each picture.
            var oneLineSize = Math.Max(MinWords, SoftCap(target * 0.8f, 12f));
            var oneLineFont = _cards ? CardLabelFont(oneLineSize) : FontOf(oneLineSize, true);
            var oneLine = letters * oneLineFont.Size * 0.72f + target * 0.45f + SuspensionValueWidth(target, mm) <= column;
            var twoLineSize = Math.Max(MinWords, SoftCap(target * 0.68f, 11f));
            var labelFont = oneLine ? oneLineFont : _cards ? CardLabelFont(twoLineSize) : FontOf(twoLineSize, true);
            var valueCap = oneLine ? target : Math.Max(6f, Math.Min(target, target * column / SuspensionValueWidth(target, mm)));
            var labelCap = labelFont.Size * SuspensionCapHeight;
            var strip = Math.Max(2f, (float)Math.Round(target * 0.2f));
            var valueLine = r.Bottom - pad * 0.7f;
            var labelLine = oneLine ? valueLine : valueLine - valueCap - target * 0.42f;
            var stripTop = (float)Math.Round((oneLine ? valueLine - valueCap : labelLine - labelCap) - target * 0.42f - strip);

            var plotTop = titleY + titleSize * TextScale * 1.75f;
            var plot = new RectangleF(left, plotTop, width, stripTop - target * 0.65f - plotTop);
            var small = plot.Width < 30f || plot.Height < 16f;

            var still = string.Concat(_shadow ? "1" : "0", small ? "|s|" : "|", oneLine ? "1|" : "2|", mm ? "mm|" : "%|", SuspensionFigureOf(seconds), "|",
                                      T.Get("suspension.title"), "|", names[0], names[1], names[2], names[3]);
            DrawKept(g, "suspension-trace", r, still, kg =>
            {
                Title(kg, r, T.Get("suspension.title"));
                // The window, at the title's right: "5 s".
                var window = FontOf(Math.Max(7f, titleSize * 0.92f), false);
                if (_cards) CardMono(kg, SuspensionFigureOf(seconds) + " s", CardLabelSize(r), CardMuted, r.Right - pad, CardLabelBase(r), 1, plot.Width * 0.3f);
                else SuspensionLabel(kg, SuspensionFigureOf(seconds) + " s", window, SuspensionDim, r.Right - pad, titleY + titleSize * 1.05f, 1);
                if (small) return;

                // A card needs no plate but over the game, and its lines are dots (2026-12-19).
                if (!_cards || _shadow)
                    using (var plate = new SolidBrush(Color.FromArgb(_shadow ? 120 : 46, 0, 0, 0))) kg.FillRectangle(plate, plot);
                using (var faint = _cards ? DottedPen(Color.FromArgb(_shadow ? 90 : 55, 255, 255, 255), 1f) : new Pen(Color.FromArgb(_shadow ? 40 : 20, 255, 255, 255), 1f))
                {
                    for (var q = 1; q < 4; q++)
                    {
                        var y = (float)Math.Round(plot.Bottom - plot.Height * q / 4f) + 0.5f;
                        kg.DrawLine(faint, plot.Left, y, plot.Right, y);
                    }
                    var step = seconds > 6 ? 2 : 1;
                    for (var t = step; t < seconds; t += step)
                    {
                        var x = (float)Math.Round(plot.Right - plot.Width * t / seconds) + 0.5f;
                        kg.DrawLine(faint, x, plot.Top, x, plot.Bottom);
                    }
                }
                var band = Math.Max(2f, (float)Math.Round(plot.Height * SuspensionBumpZone));
                using (var red = new SolidBrush(Color.FromArgb(55, Bad))) kg.FillRectangle(red, plot.Left, plot.Top, plot.Width, band);
                using (var line = new Pen(Color.FromArgb(200, Bad), 1f)) kg.DrawLine(line, plot.Left, plot.Top + band + 0.5f, plot.Right, plot.Top + band + 0.5f);
                using (var floor = new Pen(Color.FromArgb(_shadow ? 110 : 70, 255, 255, 255), 1f))
                    kg.DrawLine(floor, plot.Left, (float)Math.Round(plot.Bottom) - 0.5f, plot.Right, (float)Math.Round(plot.Bottom) - 0.5f);

                // With no box (or a light one) behind, the legend gets the plot's dark plate too, to read over a bright sky.
                if (_shadow)
                    using (var plate = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                        kg.FillRectangle(plate, plot.Left, stripTop - target * 0.3f, plot.Width, valueLine + target * 0.35f - (stripTop - target * 0.3f));
                for (var i = 0; i < 4; i++)
                {
                    var x = left + i * (column + columnGap);
                    if (_cards)
                        using (var dots = DottedPen(SuspensionColours[i], strip)) kg.DrawLine(dots, x + strip / 2f, stripTop + strip / 2f, x + column - strip / 2f, stripTop + strip / 2f);
                    else
                        using (var b = new SolidBrush(SuspensionColours[i])) kg.FillRectangle(b, x, stripTop, column, strip);
                    if (oneLine) SuspensionLabel(kg, names[i], labelFont, SuspensionColours[i], x, labelLine, -1);
                    else SuspensionLabel(kg, names[i], labelFont, SuspensionColours[i], x + column / 2f, labelLine, 0);
                }
            });
            if (small) return;

            // Each wheel's value now: at its column's right, or under its name; red or blue with the alert.
            var alert = Options.suspensionAlert;
            for (var i = 0; i < 4; i++)
            {
                var w = s.Wheels[i];
                var colour = !s.Valid ? Muted : alert && w.BottomOut ? Bad : alert && w.TopOut ? Cold : Text;
                var x = left + i * (column + columnGap);
                SuspensionValue(g, SuspensionFigure(s, i, mm), unit, valueCap, colour, oneLine ? x + column : x + column / 2f, valueLine, oneLine ? 1 : 0);
            }
            if (!s.Valid || s.History.Length < 2) return;

            var history = s.History;
            var first = 0;
            while (first < history.Length - 1 && history[first].Age > seconds) first++;
            if (first > 0) first--;
            // At most a point every 2 px across: the lines cost by their points (GDI+ smooths each piece).
            var most = Math.Max(24, (int)(plot.Width / 2f));
            var lineWidth = Math.Max(1.3f, Math.Min(3f, h * 0.011f));
            var ends = new PointF[4];
            using (var casing = _shadow ? new Pen(Color.FromArgb(150, 0, 0, 0), lineWidth + Math.Max(1.5f, lineWidth * 0.9f)) { LineJoin = LineJoin.Round } : null)
            {
                // The rear wheels first, so the front ones run on top.
                for (var wheel = 3; wheel >= 0; wheel--)
                {
                    var points = SuspensionPoints(history, first, wheel, plot, seconds, most);
                    if (points.Length < 2) continue;
                    ends[wheel] = points[points.Length - 1];
                    if (casing != null) g.DrawLines(casing, points);
                    using (var pen = new Pen(SuspensionColours[wheel], lineWidth) { LineJoin = LineJoin.Round })
                        g.DrawLines(pen, points);
                }
            }

            // Where each line is now: a dot in its colour, red at the bump stop, blue with the wheel hanging.
            using (var ring = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                for (var wheel = 3; wheel >= 0; wheel--)
                {
                    var end = ends[wheel];
                    if (end.IsEmpty) continue;
                    var w = s.Wheels[wheel];
                    var flag = alert && (w.BottomOut || w.TopOut);
                    var colour = !flag ? SuspensionColours[wheel] : w.BottomOut ? Bad : Cold;
                    var dot = flag ? lineWidth * 2.1f : lineWidth * 1.35f;
                    if (flag)
                        using (var glow = new SolidBrush(Color.FromArgb(90, colour))) g.FillEllipse(glow, end.X - dot * 2f, end.Y - dot * 2f, dot * 4f, dot * 4f);
                    var edge = Math.Max(1f, lineWidth * 0.6f);
                    g.FillEllipse(ring, end.X - dot - edge, end.Y - dot - edge, (dot + edge) * 2f, (dot + edge) * 2f);
                    using (var b = new SolidBrush(colour)) g.FillEllipse(b, end.X - dot, end.Y - dot, dot * 2f, dot * 2f);
                }
        }

        /// <summary>
        /// A wheel's line through the plot, from the plot's left edge (between the oldest sample in the window
        /// and the one just before it, so no clipping is needed) to now, in at most <paramref name="most"/>
        /// points. Thinned by largest triangles (each piece of the line keeps the sample that bends it most),
        /// so a bump-stop spike is never lost.
        /// </summary>
        private static PointF[] SuspensionPoints(SuspensionSample[] history, int first, int wheel, RectangleF plot, float seconds, int most)
        {
            var n = history.Length - first;
            PointF Raw(int i)
            {
                var sample = history[first + i];
                var travel = Math.Max(0f, Math.Min(1f, sample.Travel[wheel]));
                return new PointF(plot.Right - sample.Age / seconds * plot.Width, plot.Bottom - travel * plot.Height);
            }
            PointF At(int i)
            {
                var p = Raw(i);
                if (i > 0 || n < 2 || p.X >= plot.Left) return p;
                var q = Raw(1);
                var t = q.X > p.X ? (plot.Left - p.X) / (q.X - p.X) : 1f;
                return new PointF(plot.Left, p.Y + (q.Y - p.Y) * Math.Min(1f, t));
            }
            if (n <= most || most < 3)
            {
                var all = new PointF[Math.Max(0, n)];
                for (var i = 0; i < n; i++) all[i] = At(i);
                return all;
            }
            var points = new PointF[most];
            points[0] = At(0);
            var every = (n - 2) / (double)(most - 2);
            var chosen = points[0];
            for (var k = 0; k < most - 2; k++)
            {
                // The next piece's mean, and the sample of this piece that makes the largest triangle with it.
                var nextFrom = (int)Math.Floor((k + 1) * every) + 1;
                var nextTo = Math.Min((int)Math.Floor((k + 2) * every) + 1, n);
                float mx = 0f, my = 0f;
                for (var j = nextFrom; j < nextTo; j++)
                {
                    var p = At(j);
                    mx += p.X;
                    my += p.Y;
                }
                if (nextTo > nextFrom)
                {
                    mx /= nextTo - nextFrom;
                    my /= nextTo - nextFrom;
                }
                else
                {
                    var p = At(n - 1);
                    mx = p.X;
                    my = p.Y;
                }
                var from = (int)Math.Floor(k * every) + 1;
                var to = Math.Min((int)Math.Floor((k + 1) * every) + 1, n - 1);
                var best = -1f;
                var pick = At(from);
                for (var j = from; j < to; j++)
                {
                    var p = At(j);
                    var area = Math.Abs((chosen.X - mx) * (p.Y - chosen.Y) - (chosen.X - p.X) * (my - chosen.Y));
                    if (area > best)
                    {
                        best = area;
                        pick = p;
                    }
                }
                points[k + 1] = pick;
                chosen = pick;
            }
            points[most - 1] = At(n - 1);
            return points;
        }
    }
}
