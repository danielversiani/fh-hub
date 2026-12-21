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
    /// The slip box as a card (2026-12-19, after the demo's second round; the owner of the first one: "não ficou muito
    /// otimizada pra melhor leitura do que está acontecendo com o carro"): the verdict in words, one plain line, the four
    /// wheels from above and each end's state. The words come from <see cref="SlipStory"/>.
    /// </summary>
    internal static partial class BoxPainter
    {
        private static Color SlipTint(SlipVerdict verdict) =>
            verdict == SlipVerdict.None ? Good : verdict == SlipVerdict.Lockup || verdict == SlipVerdict.Oversteer ? Bad : Warn;

        private static readonly SlipVerdict[] SlipSeconds = { SlipVerdict.Oversteer, SlipVerdict.Understeer, SlipVerdict.WheelSpin };

        /// <summary>
        /// What else goes on besides the verdict (the balance under a lock, the wheels that spin under a balance): the classic
        /// box names every warning, so the card does too. "" when the verdict is all.
        /// </summary>
        private static string SlipAlso(SlipState s, SlipVerdict verdict, bool whole)
        {
            var also = "";
            foreach (var second in SlipSeconds)
                if (second != verdict && SlipStory.Has(s, second)) also += whole ? T.Get("slipcard.also." + second) : " · " + T.Get("slipcard." + second).ToLower(T.Culture);
            return also;
        }

        /// <summary>The plain line under the verdict, whole first and then shorter and shorter: the first that fits is written, so none is ever cut.</summary>
        private static string[] SlipLines(SlipState s, SlipVerdict verdict, bool live, int wheels, out string title)
        {
            var whole = SlipLine(s, verdict, live, wheels, out title) + SlipAlso(s, verdict, whole: true);
            var also = SlipAlso(s, verdict, whole: false);
            var brief = SlipShortLine(s, verdict, wheels, side: true) + also;
            // The last: without the side (the chevrons and the drawing tell it) or, of a lock, only what the drawing does not tell.
            var least = also.Length > 0 && verdict == SlipVerdict.Lockup ? also.Substring(3) : SlipShortLine(s, verdict, wheels, side: false) + also;
            return new[] { whole, brief, least };
        }

        /// <summary>The first of the lines that fits, at most a little smaller.</summary>
        private static string SlipFit(Graphics g, string[] lines, float size, float room)
        {
            var font = FontOf(size, false);
            for (var i = 0; i < lines.Length - 1; i++)
                if (SuspensionLabelWidth(g, lines[i], font) <= room * 1.05f) return lines[i];
            return lines[lines.Length - 1];
        }

        /// <summary>The verdict in two or three words, and the plain line under it: which end, how many degrees, to which side.</summary>
        private static string SlipLine(SlipState s, SlipVerdict verdict, bool live, int wheels, out string title)
        {
            var key = "slipcard." + verdict;
            var many = (wheels & (wheels - 1)) != 0;
            title = T.Get(verdict == SlipVerdict.Lockup && many ? key + ".many" : key);
            if (verdict == SlipVerdict.None) return T.Get("slipcard.None.line");
            if (verdict == SlipVerdict.Lockup || verdict == SlipVerdict.WheelSpin) return T.Format(key + ".live", SlipWheels(wheels));
            var side = SlipStory.Side(s);
            var angle = Math.Abs(s.Angle);
            return T.Format(key + (live ? ".live" : ".after"), angle >= SlipStory.MinAngle ? T.Format("slipcard.degrees", DriftDegrees(angle)) : "",
                            side == 0 ? "" : T.Get(side < 0 ? "slipcard.side.-1" : "slipcard.side.1"));
        }

        /// <summary>The plain line in a few words, for the thin box: the end, the degrees and the side ("traseira 12° à direita").</summary>
        private static string SlipShortLine(SlipState s, SlipVerdict verdict, int wheels, bool side)
        {
            if (verdict == SlipVerdict.None) return T.Get("slipcard.None.short");
            if (verdict == SlipVerdict.Lockup || verdict == SlipVerdict.WheelSpin) return SlipWheels(wheels);
            var to = side ? SlipStory.Side(s) : 0;
            var angle = Math.Abs(s.Angle);
            return T.Get(verdict == SlipVerdict.Oversteer ? "slipcard.rear" : "slipcard.front").ToLower(T.Culture)
                + (verdict == SlipVerdict.Oversteer && angle >= SlipStory.MinAngle ? T.Format("slipcard.degrees", DriftDegrees(angle)) : "")
                + (to == 0 ? "" : T.Get(to < 0 ? "slipcard.at.-1" : "slipcard.at.1"));
        }

        private static string SlipWheels(int wheels)
        {
            switch (wheels)
            {
                case 1: case 2: case 4: case 8: case 3: case 12: case 15:
                    return T.Get("slipcard.wheels." + wheels.ToString(CultureInfo.InvariantCulture));
            }
            var n = 0;
            for (var i = 0; i < 4; i++) n += wheels >> i & 1;
            return T.Format("slipcard.wheels.n", n);
        }

        /// <summary>What the slide cost ("−4"), or nothing: the option, with the classic box's rule.</summary>
        private static string SlipCost(SlipState s) =>
            Options.slipCost && s.SpeedLost >= 0.5f ? "−" + SpeedOf(s.SpeedLost / 3.6f).ToString("0", CultureInfo.InvariantCulture) : "";

        /// <summary>
        /// The slip's card: the verdict big, one plain line, the four wheels from above turned by the car's angle against the
        /// arrow of the way it goes, and each end's state. Three layouts by the box's shape: a strip (the default place is
        /// thin), a middle one, and the whole.
        /// </summary>
        private static void CardSlip(Graphics g, Rectangle r, Frame f)
        {
            var live = f.SlipAlert.Any;
            var s = live ? f.SlipAlert : f.LastSlip;
            var verdict = SlipStory.Verdict(s);
            // No warning at all (the box being placed): the tyres as they are.
            if (verdict == SlipVerdict.None) s = f.Slip;
            var wheels = SlipStory.Wheels(s, f.Packet?.DrivetrainType ?? 1);
            if (verdict == SlipVerdict.None) wheels = 0;
            var lines = SlipLines(s, verdict, live, wheels, out var title);
            // Just after the slide, fainter.
            var shade = live || verdict == SlipVerdict.None ? 1f : 0.62f;
            var tint = Dimmed(SlipTint(verdict), shade);
            if (r.Height < 96 || r.Width > r.Height * 3.4f) SlipStrip(g, r, f, s, verdict, title, lines, tint, shade);
            else
            {
                // The label, the names and the unlit dots are kept between pictures; the second pass draws the rest over them.
                var whole = r.Height >= 150 && r.Width <= r.Height * (r.Height >= 205 ? 2.1f : 1.5f);
                var end = wheels == 0 ? 0 : (wheels & 3) == wheels ? 1 : (wheels & 12) == wheels ? 2 : 0;
                void Parts(Graphics on, CardPass pass)
                {
                    if (whole) SlipWhole(on, r, f, s, end, title, lines, tint, shade, pass);
                    else SlipMiddle(on, r, f, s, title, lines, tint, shade, pass);
                }
                var key = string.Concat(whole ? "whole" : "middle", end == 1 ? "|f" : end == 2 ? "|r" : "|", f.GForce?.Valid == true ? "|g" : "|", _shadow ? "|s" : "|n");
                DrawKept(g, "slip-card", r, key, kg => Parts(kg, CardPass.Still));
                Parts(g, CardPass.Live);
            }
        }

        /// <summary>The thin box: the wheels, the verdict over its line, an arrow on the side it goes to and what it cost.</summary>
        private static void SlipStrip(Graphics g, Rectangle r, Frame f, SlipState s, SlipVerdict verdict, string title, string[] lines, Color tint, float shade)
        {
            float h = r.Height;
            var pad = Math.Max(5f, Math.Min(14f, h * 0.15f));
            // A wash of the warning's colour, so the corner of the eye catches a box this small.
            using (var wash = new SolidBrush(Dimmed(tint, verdict == SlipVerdict.None ? 0.06f : 0.16f)))
            using (var shape = BoxBackground.RoundRect(RectangleF.Inflate(r, -0.5f, -0.5f), BoxStyle.CardCorner))
                g.FillPath(wash, shape);
            var radius = (h - pad * 1.2f) / 2f;
            var centre = new PointF(r.Left + pad * 0.9f + radius, r.Top + h / 2f);
            SlipCar(g, centre, radius, s, f.Packet, shade, path: false);
            var left = centre.X + radius + pad;
            var right = r.Right - pad * 1.2f;
            var cost = SlipCost(s);
            if (cost.Length > 0 && right - left > 110f) right -= SlipCostAt(g, cost, right, r.Top + h / 2f + h * 0.14f, Math.Min(h * 0.28f, 30f), shade) + pad;
            var side = SlipStory.Side(s);
            if (side != 0 && right - left > 90f)
            {
                // The side the end goes to: three chevrons, read without reading.
                var size = Math.Min(h * 0.17f, 16f);
                var width = size * 2.2f;
                SlipChevrons(g, new PointF(right - width / 2f, r.Top + h / 2f), size, side, tint);
                right -= width + pad;
            }
            var room = right - left;
            var big = SoftCap(h * 0.42f, 46f);
            if (h >= 46f)
            {
                // Its words follow the box (2026-12-21: from 10 px, no hard ceiling, SoftCap).
                var small = Math.Max(MinWords, SoftCap(h * 0.2f, 17f));
                var block = big * CardCap + small * CardCap + h * 0.14f;
                var y = r.Top + (h - block) / 2f + big * CardCap;
                CardSay(g, title, big, tint, left, y, -1, room, 0.6f, strong: true);
                CardSay(g, SlipFit(g, lines, small, room), small, Dimmed(CardText, Math.Max(0.75f, shade)), left, y + h * 0.14f + small * CardCap, -1, room, 0.8f);
            }
            else
            {
                // One row: the verdict, and what else goes on beside it.
                var baseline = r.Top + (h + big * 1.2f * CardCap) / 2f;
                var used = CardSay(g, title, big * 1.2f, tint, left, baseline, -1, room, 0.6f, strong: true) + big * 0.4f;
                var also = SlipAlso(s, verdict, whole: false);
                if (also.Length == 0) return;
                var little = Math.Max(8f, big * 0.85f);
                if (SuspensionLabelWidth(g, also.Substring(3), FontOf(little, false)) <= room - used) CardSay(g, also.Substring(3), little, CardText, left + used, baseline, -1, room - used);
            }
        }

        /// <summary>What it cost, its figures standing on <paramref name="bottom"/> and the unit ending at <paramref name="right"/>. Returns its width.</summary>
        private static float SlipCostAt(Graphics g, string cost, float right, float bottom, float cap, float shade)
        {
            var unit = Math.Max(8f, cap * 0.62f);
            var width = CardMono(g, Unit(), unit, CardMuted, right, bottom, 1, 200f) + unit * 0.4f;
            return width + Figures(g, DisplayFace, cost, cap, Dimmed(CardText, Math.Max(0.75f, shade)), right - width, bottom, right: true);
        }

        private static void SlipChevrons(Graphics g, PointF c, float size, int side, Color tint)
        {
            using (var pen = new Pen(tint, Math.Max(1.6f, size * 0.24f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                for (var i = 0; i < 3; i++)
                {
                    pen.Color = Dimmed(tint, 0.4f + 0.3f * i);
                    var x = c.X + side * (i - 1) * size * 0.7f;
                    g.DrawLines(pen, new[] { new PointF(x - side * size * 0.3f, c.Y - size), new PointF(x + side * size * 0.3f, c.Y), new PointF(x - side * size * 0.3f, c.Y + size) });
                }
        }

        /// <summary>The middle box: the label, the wheels, and beside them the verdict, its line and each end's state.</summary>
        private static void SlipMiddle(Graphics g, Rectangle r, Frame f, SlipState s, string title, string[] lines, Color tint, float shade, CardPass pass)
        {
            var pad = Pad(r);
            var still = pass == CardPass.Still;
            if (still) CardLabel(g, r);
            var cost = SlipCost(s);
            var small = CardLabelSize(r);
            if (cost.Length > 0 && !still) SlipCostAt(g, cost, r.Right - pad, CardLabelBase(r) + small * 0.15f, small * 1.35f, shade);
            var body = new RectangleF(r.Left + pad, CardLabelBase(r) + small * 0.9f, r.Width - pad * 2f, 0f);
            body.Height = r.Bottom - pad - body.Top;
            var radius = Math.Min(body.Height / 2f, body.Width * 0.18f);
            var centre = new PointF(body.Left + radius, body.Top + body.Height / 2f);
            if (still) SlipWay(g, centre, radius);
            else SlipCar(g, centre, radius, s, f.Packet, shade, path: true);
            var left = body.Left + radius * 2f + pad * 1.2f;
            var room = body.Right - left;
            var big = SoftCap(body.Height * 0.3f, 40f);
            var words = Math.Max(MinWords, SoftCap(body.Height * 0.14f, 18f));
            var y = body.Top + big * CardCap;
            if (!still) CardSay(g, title, big, tint, left, y, -1, room, 0.6f, strong: true);
            y += words * 0.65f + words * CardCap;
            if (!still) CardSay(g, SlipFit(g, lines, words, room), words, Dimmed(CardText, Math.Max(0.8f, shade)), left, y, -1, room, 0.8f);
            y += words * 0.7f;
            var rest = body.Bottom - y;
            if (rest < 24f) return;
            var gap = room * 0.08f;
            SlipEnd(g, new RectangleF(left, y, (room - gap) / 2f, rest), s, true, shade, pass);
            SlipEnd(g, new RectangleF(left + (room + gap) / 2f, y, (room - gap) / 2f, rest), s, false, shade, pass);
        }

        /// <summary>The whole card, as the demo draws it.</summary>
        private static void SlipWhole(Graphics g, Rectangle r, Frame f, SlipState s, int about, string title, string[] lines, Color tint, float shade, CardPass pass)
        {
            var pad = Pad(r);
            var k = Math.Min(r.Width / 340f, r.Height / 300f);
            var small = CardLabelSize(r);
            var top = CardLabelBase(r);
            var still = pass == CardPass.Still;
            if (still)
            {
                // The end it is about, at the label's right.
                var endWidth = about == 0 ? 0f : CardMono(g, T.Get(about == 1 ? "slipcard.front" : "slipcard.rear"), small, CardText, r.Right - pad, top, 1, r.Width * 0.4f);
                CardLabel(g, r, null, r.Right - pad - endWidth - small);
            }

            var left = r.Left + pad;
            var width = r.Width - pad * 2f;
            var big = Math.Max(17f, SoftCap(31f * k, 50f));
            var words = Math.Max(MinWords, SoftCap(13.5f * k, 22f));
            var y = top + small * 0.9f + big * CardCap;
            if (!still)
            {
                var cost = SlipCost(s);
                var taken = cost.Length > 0 ? SlipCostAt(g, cost, r.Right - pad, y, big * 0.62f, shade) + pad : 0f;
                CardSay(g, title, big, tint, left, y, -1, width - taken, 0.6f, strong: true);
            }
            y += words * (0.6f + CardCap);
            if (!still) CardSay(g, SlipFit(g, lines, words, width), words, Dimmed(CardText, Math.Max(0.85f, shade)), left, y, -1, width, 0.8f);
            y += words * 0.8f;

            // The foot: the sideways G now and over the last seconds.
            var reading = f.GForce ?? GForceReading.None;
            var foot = r.Bottom - pad;
            var footCap = SoftCap(18f * k, 30f);
            var below = foot;
            if (reading.Valid && r.Height >= 230)
            {
                SlipSideG(g, new RectangleF(left, foot - footCap, width, footCap), reading, small, pass);
                below = foot - footCap - pad * 0.7f;
                if (still)
                    using (var hair = new Pen(CardLine, 1f)) g.DrawLine(hair, left, (float)Math.Round(below) + 0.5f, left + width, (float)Math.Round(below) + 0.5f);
                below -= pad * 0.6f;
            }

            // The wheels from above, the angle and each end beside them.
            var body = new RectangleF(left, y, width, below - y);
            var radius = Math.Min(body.Height / 2f, width * 0.24f);
            var centre = new PointF(left + radius, body.Top + body.Height / 2f);
            var column = new RectangleF(centre.X + radius + pad * 1.1f, 0f, 0f, Math.Min(body.Height, 190f * k));
            column.Y = body.Top + (body.Height - column.Height) / 2f;
            column.Width = left + width - column.X;
            if (body.Height > width * 1.05f)
            {
                // A tall box: the wheels above, across the whole width, and the numbers below.
                column = new RectangleF(left, 0f, width, Math.Min(body.Height * 0.46f, 200f * k));
                column.Y = body.Bottom - column.Height;
                radius = Math.Min((column.Y - body.Top) * 0.47f, width * 0.46f);
                centre = new PointF(left + width / 2f, body.Top + (column.Y - body.Top) / 2f);
            }
            if (still) SlipWay(g, centre, radius);
            else SlipCar(g, centre, radius, s, f.Packet, shade, path: true);
            var each = column.Height * 0.27f;
            var angle = column.Height - each * 2f - column.Height * 0.08f;
            if (still) CardMono(g, T.Get("slipcard.angle"), small, CardMuted, column.X, column.Y + small * CardCap, -1, column.Width);
            var cap = Math.Min(angle - small * (CardCap + 0.6f) - column.Height * 0.04f, 46f * k);
            var text = DriftDegrees(s.Angle) + "°";
            var wide = OutlineWidth(BigFace(cap), "88°", cap, 0f, true, 1f);
            if (wide > column.Width) cap *= column.Width / wide;
            if (cap >= 6f && !still) Figures(g, BigFace(cap), text, cap, Dimmed(CardText, Math.Max(0.8f, shade)), column.X, column.Y + small * (CardCap + 0.6f) + cap);
            SlipEnd(g, new RectangleF(column.X, column.Bottom - each * 2f - column.Height * 0.03f, column.Width, each), s, true, shade, pass);
            SlipEnd(g, new RectangleF(column.X, column.Bottom - each, column.Width, each), s, false, shade, pass);
        }

        /// <summary>One end of the car: its name, what it is doing and how much slip, with the limit marked.</summary>
        private static void SlipEnd(Graphics g, RectangleF r, SlipState s, bool front, float shade, CardPass pass)
        {
            var slip = SlipStory.Axle(s, front);
            var state = SlipStory.StateOf(slip);
            var colour = Dimmed(GripColour(slip), state == GripState.Holding ? 1f : shade);
            var meter = Math.Max(3f, Math.Min(16f, Math.Min(r.Width / 11f, r.Height * 0.32f)));
            var label = Math.Max(7f, SoftCap(Math.Min(r.Height * 0.26f, r.Width * 0.085f), 12f));
            var word = Math.Max(8.5f, label * 1.35f);
            var gap = Math.Min(label * 0.75f, Math.Max(2f, r.Height - label - meter));
            var y = r.Top + (r.Height - label - gap - meter) / 2f;
            var baseline = y + word * CardCap;
            var text = T.Get("slipcard.state." + state);
            var name = T.Get(front ? "slipcard.front" : "slipcard.rear");
            // By the longest state, so the name does not change as the state does.
            if (CardMonoWidth(g, name, label) + SuspensionLabelWidth(g, T.Get("slipcard.state.Sliding"), FontOf(word, false)) + label * 0.5f > r.Width) name = T.Get(front ? "slipcard.front.short" : "slipcard.rear.short");
            if (pass == CardPass.Still) CardMono(g, name, label, CardMuted, r.Left, baseline, -1, r.Width * 0.52f);
            var named = Math.Min(CardMonoWidth(g, name, label), r.Width * 0.52f);
            if (pass != CardPass.Still) CardSay(g, text, word, colour, r.Right, baseline, 1, r.Width - named - label * 0.5f, 0.7f);
            CardMeter(g, new RectangleF(r.Left, baseline + gap, r.Width, meter), Math.Min(1f, slip / SlipStory.MeterTo), colour, SlipAnalyzer.Limit / SlipStory.MeterTo, pass: pass);
        }

        /// <summary>The sideways G: its number, and the last seconds as a line of dots (the newest at the right, brighter).</summary>
        private static void SlipSideG(Graphics g, RectangleF r, GForceReading reading, float label, CardPass pass)
        {
            var name = T.Get("slipcard.sideG");
            if (pass == CardPass.Still)
            {
                CardMono(g, name, label, CardMuted, r.Left, r.Bottom - (r.Height - label * CardCap) / 2f, -1, r.Width * 0.45f);
                return;
            }
            var x = r.Left + Math.Min(CardMonoWidth(g, name, label), r.Width * 0.45f) + label;
            x += Figures(g, DisplayFace, Math.Abs(reading.X).ToString("0.0", T.Culture), r.Height, CardText, x, r.Bottom) + label * 1.2f;
            var trail = reading.Trail;
            var step = Math.Max(4f, r.Height * 0.26f);
            var count = (int)((r.Right - x) / step);
            if (count < 4 || trail.Length < 2) return;
            var top = Math.Max(1.2f, reading.Limit);
            var dot = step * 0.46f;
            var at = trail.Length - 1;
            using (var b = new SolidBrush(CardText))
                for (var i = 0; i < count; i++)
                {
                    var age = i * GForceTracker.TrailSeconds / count;
                    while (at > 0 && trail[at].Age < age) at--;
                    if (trail[at].Age < age) break;
                    b.Color = Color.FromArgb(Math.Max(60, 235 - 175 * i / count), CardText);
                    var y = r.Bottom - dot - Math.Min(1f, Math.Abs(trail[at].X) / top) * (r.Height - dot);
                    g.FillEllipse(b, r.Right - dot - i * step, y, dot, dot);
                }
        }

        /// <summary>The way the car goes, straight up: the arrow over it and its line down the middle, in dots. It never moves.</summary>
        private static void SlipWay(Graphics g, PointF c, float radius)
        {
            if (radius < 8f) return;
            var arrow = radius * 0.15f;
            using (var way = new Pen(_shadow ? CardText : CardMuted, Math.Max(1.3f, radius * 0.032f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                var tip = c.Y - radius + way.Width;
                g.DrawLines(way, new[] { new PointF(c.X - arrow * 0.75f, tip + arrow * 0.85f), new PointF(c.X, tip), new PointF(c.X + arrow * 0.75f, tip + arrow * 0.85f) });
                g.DrawLine(way, c.X, tip, c.X, tip + arrow * 1.7f);
            }
            using (var dots = DottedPen(SlipFaint, Math.Max(1.2f, radius * 0.026f))) g.DrawLine(dots, c.X, c.Y - radius + arrow * 2.4f, c.X, c.Y + radius);
        }

        private static Color SlipFaint => _shadow ? Color.FromArgb(150, CardText) : Color.FromArgb(80, CardText);

        /// <summary>
        /// The car from above inside a circle, whatever its angle (under the arrow of <see cref="SlipWay"/> with <paramref name="path"/>): the four wheels turned
        /// by the angle (the nose marked), each filled with dots as far as it slips and framed in its state's colour; the front
        /// ones also turned with the steering. Small, the wheels are plain fills.
        /// </summary>
        private static void SlipCar(Graphics g, PointF c, float radius, SlipState s, Packet? p, float shade, bool path)
        {
            if (radius < 8f) return;
            var faint = SlipFaint;
            var body = path ? radius * 0.86f : radius * 1.02f;
            var middle = path ? c.Y + radius * 0.14f : c.Y;
            var state = g.Save();
            g.TranslateTransform(c.X, middle);
            g.RotateTransform(Math.Max(-90f, Math.Min(90f, s.Angle)));
            // The wheels' corners touch the circle.
            var halfW = body * 0.6f;
            var halfH = body * 0.78f;
            var wheelW = body * 0.36f;
            var wheelH = body * 0.6f;
            var axle = halfH - wheelH / 2f;
            var track = halfW - wheelW / 2f;
            using (var line = new Pen(faint, Math.Max(1f, radius * 0.018f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(line, -track, -axle, track, -axle);
                g.DrawLine(line, -track, axle, track, axle);
                g.DrawLine(line, 0f, -halfH, 0f, axle);
                var nose = body * 0.12f;
                line.Color = CardText;
                line.Width = Math.Max(1.2f, radius * 0.03f);
                g.DrawLines(line, new[] { new PointF(-nose, -halfH + nose), new PointF(0f, -halfH), new PointF(nose, -halfH + nose) });
            }
            var steer = p != null && p.HasCar ? p.Steer01 * 24f : 0f;
            for (var i = 0; i < 4; i++)
            {
                var slip = s.Grip[i];
                var holding = SlipStory.StateOf(slip) == GripState.Holding;
                var colour = Dimmed(GripColour(slip), holding ? 0.9f : shade);
                var turned = g.Save();
                g.TranslateTransform(i % 2 == 0 ? -track : track, i < 2 ? -axle : axle);
                if (i < 2) g.RotateTransform(steer);
                var wheel = new RectangleF(-wheelW / 2f, -wheelH / 2f, wheelW, wheelH);
                var edge = holding ? Math.Max(1f, radius * 0.016f) : Math.Max(1.3f, radius * 0.03f);
                using (var shape = Corners(wheel, wheelW * 0.3f))
                using (var fill = new SolidBrush(Color.FromArgb(_shadow ? 110 : 255, 0x12, 0x11, 0x10)))
                using (var pen = new Pen(holding ? faint : colour, edge))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(pen, shape);
                }
                var inner = RectangleF.Inflate(wheel, -wheelW * 0.14f, -wheelW * 0.14f);
                CardColumn(g, inner, 3, Math.Min(1f, slip / SlipStory.MeterTo), colour);
                g.Restore(turned);
            }
            g.Restore(state);
        }
    }
}
