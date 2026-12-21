using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>The pedals box as a card (2026-12-19), in its three models: the same parts and values, with the cards' labels, dots and numbers.</summary>
    internal static partial class BoxPainter
    {
        /// <summary>
        /// The pedals' card. Telemetry: the last seconds' graph, the three pedals as columns of dots and the round dial with
        /// the steering on its ring. Classic: the graph with the steering too, two columns, the gear and speed beside the
        /// label. Wheel: the steering wheel, the gear and speed, and the pedals across with their percents. It is drawn at every
        /// picture, so all that does not move (labels, letters, unlit dots, the graph's lines) is kept between them.
        /// </summary>
        private static void CardInputs(Graphics g, Rectangle r, Frame f, InputsModel model)
        {
            var key = string.Concat(((int)model).ToString(CultureInfo.InvariantCulture), Mph ? "|mph" : "|kmh", _shadow ? "|s" : "|n");
            DrawKept(g, "inputs-card", r, key, kg => CardInputsParts(kg, r, f, model, CardPass.Still));
            CardInputsParts(g, r, f, model, CardPass.Live);
        }

        private static void CardInputsParts(Graphics g, Rectangle r, Frame f, InputsModel model, CardPass pass)
        {
            var still = pass == CardPass.Still;
            float h = r.Height;
            var pad = Pad(r);
            var trace = f.Trace;
            var last = trace.Length > 0 ? trace[trace.Length - 1] : new InputSample();
            var p = f.Packet;
            var driving = p != null && p.HasCar;
            var small = CardLabelSize(r);
            // A box too thin for a title row gives it all to the pedals.
            var titled = h >= 64f;
            var body = new RectangleF(r.Left + pad, titled ? CardLabelBase(r) + small * 0.75f : r.Top + pad * 0.7f, r.Width - pad * 2f, 0f);
            body.Height = r.Bottom - pad * (titled ? 0.9f : 0.7f) - body.Top;
            if (body.Height < 8f || body.Width < 40f) return;

            if (model == InputsModel.Wheel)
            {
                if (titled && still) CardLabel(g, r);
                CardInputsWheel(g, r, body, last, p, driving, pass);
                return;
            }

            var classic = model == InputsModel.Classic;
            var right = body.Right;
            var labelEnd = right;
            if (!classic)
            {
                // The dial takes the card's whole height, at its right.
                var radius = Math.Min(h / 2f - pad * 0.65f, r.Width * 0.17f);
                CardDial(g, new PointF(r.Right - pad * 0.8f - radius, r.Top + h / 2f), radius, last.Steer, p, driving, pass);
                right = r.Right - pad * 0.8f - radius * 2f - pad * 1.1f;
                labelEnd = right;
            }
            else if (titled)
            {
                // The label ends before the longest of them, so it never moves as the speed changes.
                labelEnd = right - Math.Min(CardMonoWidth(g, "8  888 " + Unit(), small), body.Width * 0.5f) - small;
                if (!still) CardMono(g, driving ? Packet.GearName(p!.Gear) + "  " + Speed(p) + " " + Unit() : "–", small, CardText, right, CardLabelBase(r), 1, body.Width * 0.5f);
            }
            if (titled && still) CardLabel(g, r, null, labelEnd);

            // The pedals: columns of dots, their letter under each.
            // The letters and the unit follow the box (2026-12-21: no 12 px ceiling, SoftCap).
            var letter = Math.Max(7f, SoftCap(body.Height * 0.13f, 12f));
            var lettered = body.Height >= 34f;
            var across = body.Height >= 48f && r.Width >= 220 ? 2 : 1;
            var cell = Math.Max(4f, Math.Min(13f, body.Height * 0.1f));
            var wide = cell * across;
            var gap = Math.Max(4f, cell * 0.8f);
            var count = classic ? 2 : 3;
            var from = right - wide * count - gap * (count - 1);
            var columnHeight = body.Height - (lettered ? letter * 1.35f : 0f);
            for (var i = 0; i < count; i++)
            {
                // Clutch, brake, throttle; the classic model has the throttle first.
                var kind = classic ? i == 0 ? 2 : 1 : i;
                var column = new RectangleF(from + i * (wide + gap), body.Top, wide, columnHeight);
                CardColumn(g, column, across, kind == 0 ? last.Clutch : kind == 1 ? last.Brake : last.Throttle, kind == 0 ? Clutch : kind == 1 ? Bad : Good, pass: pass);
                if (!still && kind == 1) GhostTick(g, column, last.GhostBrake, upright: true);
                if (!still && kind == 2 && !Options.ghostBrakeOnly) GhostTick(g, column, last.GhostThrottle, upright: true);
                if (lettered && still)
                    CardMono(g, T.Get(kind == 0 ? "inputs.clutch" : kind == 1 ? "inputs.brake" : "inputs.throttle"), letter, CardMuted, column.Left + wide / 2f, body.Bottom, 0, wide + gap);
            }

            CardPedalGraph(g, new RectangleF(body.Left, body.Top, from - pad - body.Left, body.Height), trace, classic, pass);
        }

        /// <summary>The last seconds of throttle and brake (and the steering) over dotted lines at none, half and full, the ghost's in purple.</summary>
        private static void CardPedalGraph(Graphics g, RectangleF r, InputSample[] trace, bool steering, CardPass pass)
        {
            if (r.Width < 16f || r.Height < 10f) return;
            var line = Math.Max(1.5f, Math.Min(3.5f, r.Height * 0.024f));
            var graph = RectangleF.Inflate(r, 0f, -line / 2f);
            if (pass == CardPass.Still)
            {
                using (var grid = DottedPen(_shadow ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(60, 255, 255, 255), Math.Max(1f, line * 0.6f)))
                    for (var i = 0; i < 3; i++) g.DrawLine(grid, graph.Left, graph.Top + graph.Height * i / 2f, graph.Right, graph.Top + graph.Height * i / 2f);
                return;
            }
            if (trace.Length < 2) return;
            var end = trace[trace.Length - 1].T;
            var window = (float)TelemetrySession.TraceWindowMs;
            // Only the samples a graph this big can show: a line with a point for every one of them is slow to draw.
            trace = TraceThinning.Thin(trace, window / graph.Width * 1.5f, 0.35f / graph.Height, steering);
            var throttle = new PointF[trace.Length];
            var brake = new PointF[trace.Length];
            var steer = steering ? new PointF[trace.Length] : null;
            for (var i = 0; i < trace.Length; i++)
            {
                var s = trace[i];
                var x = graph.Right - (end - s.T) / window * graph.Width;
                throttle[i] = new PointF(x, graph.Bottom - s.Throttle * graph.Height);
                brake[i] = new PointF(x, graph.Bottom - s.Brake * graph.Height);
                if (steer != null) steer[i] = new PointF(x, graph.Top + graph.Height / 2f - s.Steer * graph.Height / 2f);
            }
            using (var pen = new Pen(CardText, line) { LineJoin = LineJoin.Round })
            {
                void Run(PointF[] points, Color colour, float width)
                {
                    if (_shadow)
                    {
                        pen.Color = Color.FromArgb(110, 0, 0, 0);
                        pen.Width = width + 2f;
                        g.DrawLines(pen, points);
                    }
                    pen.Color = colour;
                    pen.Width = width;
                    g.DrawLines(pen, points);
                }
                if (steer != null) Run(steer, Color.FromArgb(150, CardText), line * 0.7f);
                Run(brake, Bad, line);
                Run(throttle, Good, line);
            }
            GhostTraces(g, trace, (s, v) => new PointF(graph.Right - (end - s.T) / window * graph.Width, graph.Bottom - v * graph.Height), Math.Max(1.3f, line * 0.7f));
        }

        /// <summary>A ring of round dots; those within <paramref name="reach"/> degrees of <paramref name="at"/> (0 = the top, clockwise) are lit: the rest in the still pass, the lit ones over them.</summary>
        private static void CardRing(Graphics g, PointF c, float radius, float dot, float at, float reach, Color rest, Color lit, CardPass pass)
        {
            var count = Math.Max(16, (int)(2f * Math.PI * radius / (dot * 1.75f)) / 4 * 4);
            var still = pass == CardPass.Still;
            using (var b = new SolidBrush(still ? rest : lit))
                for (var i = 0; i < count; i++)
                {
                    var degrees = i * 360f / count;
                    var away = Math.Abs((degrees - at) % 360f);
                    if (away > 180f) away = 360f - away;
                    if (!still && away > reach) continue;
                    var a = (degrees - 90f) * Math.PI / 180.0;
                    g.FillEllipse(b, c.X + radius * (float)Math.Cos(a) - dot / 2f, c.Y + radius * (float)Math.Sin(a) - dot / 2f, dot, dot);
                }
        }

        /// <summary>The dial: the steering lit on a ring of dots (the top is straight ahead), the gear in the middle, the speed under it.</summary>
        private static void CardDial(Graphics g, PointF c, float radius, float steer, Packet? p, bool driving, CardPass pass)
        {
            if (radius < 12f) return;
            var dot = Math.Max(2f, radius * 0.085f);
            // Full lock is 130° either side of the top, as on the classic dial.
            CardRing(g, c, radius - dot / 2f, dot, Math.Max(-1f, Math.Min(1f, steer)) * 130f, 13f, CardUnlit, CardText, pass);
            if (pass == CardPass.Still)
            {
                if (radius >= 34f) CardMono(g, Unit(), Math.Max(7f, radius * 0.155f), CardMuted, c.X, c.Y + radius * 0.68f, 0, radius);
                return;
            }
            CardNumber(g, driving ? Packet.GearName(p!.Gear) : "–", radius * 0.66f, CardText, c.X, c.Y + radius * 0.08f, radius * 1.2f);
            CardNumber(g, driving ? Speed(p!) : "–", radius * 0.25f, CardText, c.X, c.Y + radius * 0.45f, radius * 1.2f, big: false);
        }

        /// <summary>A number centred on <paramref name="x"/>, standing on <paramref name="bottom"/>, smaller to fit <paramref name="room"/>; in the dots' face when it is a big one.</summary>
        private static void CardNumber(Graphics g, string text, float cap, Color colour, float x, float bottom, float room, bool big = true)
        {
            var face = big ? BigFace(cap) : DisplayFace;
            var width = OutlineWidth(face, text, cap, 0f, true, 1f);
            if (width > room)
            {
                var less = cap * room / width;
                bottom -= (cap - less) / 2f;
                cap = less;
                face = big ? BigFace(cap) : DisplayFace;
                width = OutlineWidth(face, text, cap, 0f, true, 1f);
            }
            Figures(g, face, text, cap, colour, x - width / 2f, bottom);
        }

        private static void CardInputsWheel(Graphics g, Rectangle r, RectangleF body, InputSample last, Packet? p, bool driving, CardPass pass)
        {
            var still = pass == CardPass.Still;
            var pad = Pad(r);
            // A tall narrow box gives less to the wheel and the gear, so the pedals keep their dots.
            var narrow = body.Height > r.Width * 0.4f;
            var radius = Math.Min(body.Height / 2f, r.Width * (narrow ? 0.115f : 0.15f));
            var c = new PointF(body.Left + radius, body.Top + body.Height / 2f);
            if (radius >= 12f)
            {
                // The wheel turned by the steering (150° at full lock): its rim in dots, the top marked in the cards' accent.
                var dot = Math.Max(2.5f, radius * 0.13f);
                var turn = Math.Max(-1f, Math.Min(1f, last.Steer)) * 150f;
                var rim = radius - dot / 2f;
                CardRing(g, c, rim, dot, turn, 11f, _shadow ? CardText : Color.FromArgb(190, CardText), CardAccent, pass);
                if (!still)
                {
                    var state = g.Save();
                    g.TranslateTransform(c.X, c.Y);
                    g.RotateTransform(turn);
                    using (var spoke = new Pen(_shadow ? CardText : CardMuted, Math.Max(1.5f, radius * 0.07f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        var hub = radius * 0.2f;
                        g.DrawLine(spoke, -rim + dot, 0f, -hub * 1.5f, 0f);
                        g.DrawLine(spoke, rim - dot, 0f, hub * 1.5f, 0f);
                        g.DrawLine(spoke, 0f, rim - dot, 0f, hub * 1.5f);
                        g.DrawEllipse(spoke, -hub, -hub, hub * 2f, hub * 2f);
                    }
                    g.Restore(state);
                }
            }

            // The gear and the speed (the handbrake's word in the unit's place while it is pulled).
            var column = new RectangleF(c.X + radius + pad, body.Top, Math.Min(Math.Max(body.Height * 0.7f, r.Width * 0.14f), r.Width * (narrow ? 0.18f : 0.22f)), body.Height);
            var x = column.Left + column.Width / 2f;
            if (!still)
            {
                var gearCap = column.Height * 0.46f;
                CardNumber(g, driving ? Packet.GearName(p!.Gear) : "–", gearCap, CardText, x, column.Top + gearCap, column.Width);
                var speedCap = column.Height * 0.2f;
                CardNumber(g, driving ? Speed(p!) : "–", speedCap, CardText, x, column.Top + gearCap + speedCap + column.Height * 0.11f, column.Width, big: false);
                var unit = Math.Max(7f, SoftCap(column.Height * 0.12f, 12f));
                var pulled = last.HandBrake > 0.1f;
                CardMono(g, pulled ? T.Get("inputs.handbrake") : Unit(), unit, pulled ? HandBrake : CardMuted, x, column.Bottom, 0, column.Width + pad * 1.5f);
            }

            // The pedals across: the letter, the dots and the percent.
            var left = column.Right + pad * 1.2f;
            var width = body.Right - left;
            if (width < 30f) return;
            var row = body.Height / 3f;
            var letter = Math.Max(7f, SoftCap(row * 0.36f, 12f));
            var cap = Math.Max(6f, Math.Min(Math.Min(20f, row * 0.38f), width * 0.13f));
            var letters = CardMonoWidth(g, "W", letter) + pad * 0.6f;
            var percent = OutlineWidth(DisplayFace, "100", cap, 0f, true, 1f) + pad * 0.7f;
            for (var i = 0; i < 3; i++)
            {
                var value = i == 0 ? last.Clutch : i == 1 ? last.Brake : last.Throttle;
                var middle = body.Top + (i + 0.5f) * row;
                if (still) CardMono(g, T.Get(i == 0 ? "inputs.clutch" : i == 1 ? "inputs.brake" : "inputs.throttle"), letter, CardMuted, left, middle + letter * CardCap / 2f, -1, letters);
                var dots = Math.Max(4f, Math.Min(Math.Min(row * 0.48f, 16f), (width - letters - percent) / 6f));
                var bar = new RectangleF(left + letters, middle - dots / 2f, width - letters - percent, dots);
                CardMeter(g, bar, value, i == 0 ? Clutch : i == 1 ? Bad : Good, pass: pass);
                if (still) continue;
                if (bar.Width >= dots && i == 1) GhostTick(g, bar, last.GhostBrake, upright: false);
                if (bar.Width >= dots && i == 2 && !Options.ghostBrakeOnly) GhostTick(g, bar, last.GhostThrottle, upright: false);
                Figures(g, DisplayFace, ((int)Math.Round(value * 100f)).ToString(CultureInfo.InvariantCulture), cap, value > 0.005f ? CardText : CardMuted, body.Right, middle + cap / 2f, right: true);
            }
        }
    }
}
