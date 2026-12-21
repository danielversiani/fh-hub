using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The models of the inputs and tyres boxes and the slip box (the owner's list of 2026-11-28: box
    /// models, and the tyres and slip boxes "work but are ugly").
    /// </summary>
    internal static partial class BoxPainter
    {
        private static readonly Color HandBrake = Color.FromArgb(0xff, 0x9f, 0x1a);

        /// <summary>
        /// The first inputs box, kept as a model: the last seconds of throttle, brake and steering, with
        /// two bars for throttle and brake, and the gear and speed in the corner.
        /// </summary>
        private static void InputsClassic(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("inputs.title"));
            var p = f.Packet;
            if (p != null && p.HasCar)
            {
                var info = Packet.GearName(p.Gear) + "  ·  " + Speed(p) + " " + Unit();
                DrawTextRight(g, info, FontOf(Math.Max(8f, r.Height * 0.12f), true), Text, r.Right - pad, r.Top + pad * 0.6f);
            }

            var top = BelowTitle(r, r.Top + pad + r.Height * 0.16f);
            var barWidth = Math.Max(6f, r.Height * 0.09f);
            var bars = barWidth * 2f + pad * 1.4f;
            var graph = new RectangleF(r.Left + pad, top, r.Width - 2 * pad - bars, r.Bottom - pad - top);
            using (var grid = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
            {
                g.DrawLine(grid, graph.Left, graph.Top, graph.Right, graph.Top);
                g.DrawLine(grid, graph.Left, graph.Top + graph.Height / 2, graph.Right, graph.Top + graph.Height / 2);
                g.DrawLine(grid, graph.Left, graph.Bottom, graph.Right, graph.Bottom);
            }

            var trace = f.Trace;
            if (trace.Length >= 2)
            {
                var end = trace[trace.Length - 1].T;
                var window = (float)TelemetrySession.TraceWindowMs;
                var throttle = new PointF[trace.Length];
                var brake = new PointF[trace.Length];
                var steer = new PointF[trace.Length];
                for (var i = 0; i < trace.Length; i++)
                {
                    var s = trace[i];
                    var x = graph.Right - (end - s.T) / window * graph.Width;
                    throttle[i] = new PointF(x, graph.Bottom - s.Throttle * graph.Height);
                    brake[i] = new PointF(x, graph.Bottom - s.Brake * graph.Height);
                    steer[i] = new PointF(x, graph.Top + graph.Height / 2 - s.Steer * graph.Height / 2);
                }
                var width = Math.Max(1.6f, r.Height * 0.02f);
                using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), width * 0.7f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, steer);
                using (var pen = new Pen(Good, width) { LineJoin = LineJoin.Round }) g.DrawLines(pen, throttle);
                using (var pen = new Pen(Bad, width) { LineJoin = LineJoin.Round }) g.DrawLines(pen, brake);
                GhostTraces(g, trace, (s, v) => new PointF(graph.Right - (end - s.T) / window * graph.Width, graph.Bottom - v * graph.Height), Math.Max(1.3f, width * 0.75f));
            }

            var last = trace.Length > 0 ? trace[trace.Length - 1] : new InputSample();
            var throttleBar = new RectangleF(graph.Right + pad * 0.7f, graph.Top, barWidth, graph.Height);
            var brakeBar = new RectangleF(graph.Right + pad * 0.7f + barWidth + pad * 0.5f, graph.Top, barWidth, graph.Height);
            Bar(g, throttleBar, last.Throttle, Good);
            Bar(g, brakeBar, last.Brake, Bad);
            if (!Options.ghostBrakeOnly) GhostTick(g, throttleBar, last.GhostThrottle, upright: true);
            GhostTick(g, brakeBar, last.GhostBrake, upright: true);
        }

        /// <summary>
        /// A third model, mine: a steering wheel that turns with the steering (its lime mark at the top is
        /// straight ahead), the gear and speed beside it, and the pedals as three bars across.
        /// </summary>
        private static void InputsWheel(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            var h = (float)r.Height;
            var trace = f.Trace;
            var last = trace.Length > 0 ? trace[trace.Length - 1] : new InputSample();
            var p = f.Packet;
            var driving = p != null && p.HasCar;

            // The wheel, as big as the box is tall.
            var diameter = Math.Min(h - pad * 2f, r.Width * 0.3f);
            var centre = new PointF(r.Left + pad + diameter / 2f, r.Top + h / 2f);
            Wheel(g, centre, diameter / 2f, last.Steer);

            // The gear and the speed.
            var column = new RectangleF(centre.X + diameter / 2f + pad, r.Top + pad, Math.Max(h * 0.75f, r.Width * 0.14f), h - pad * 2f);
            var gear = driving ? Packet.GearName(p!.Gear) : "–";
            DrawCentered(g, gear, Display(column.Height * 0.52f), Color.White, new RectangleF(column.X, column.Y, column.Width, column.Height * 0.6f));
            DrawCentered(g, (driving ? Speed(p!) : "–") + " " + Unit(), FontOf(Math.Max(7f, column.Height * 0.17f), true), Color.FromArgb(220, 255, 255, 255),
                         new RectangleF(column.X, column.Y + column.Height * 0.6f, column.Width, column.Height * 0.25f));
            if (last.HandBrake > 0.1f)
                DrawCentered(g, T.Get("inputs.handbrake"), FontOf(Math.Max(6.5f, column.Height * 0.12f), true), HandBrake,
                             new RectangleF(column.X - pad, column.Y + column.Height * 0.84f, column.Width + pad * 2f, column.Height * 0.16f));

            // The pedals: clutch, brake and throttle, each a bar with its letter and its percent.
            var left = column.Right + pad;
            var area = new RectangleF(left, r.Top + pad, Math.Max(20f, r.Right - pad - left), h - pad * 2f);
            var rows = new[] { (T.Get("inputs.clutch"), last.Clutch, Clutch), (T.Get("inputs.brake"), last.Brake, Bad), (T.Get("inputs.throttle"), last.Throttle, Good) };
            var rowHeight = area.Height / rows.Length;
            var letter = FontOf(Math.Max(7f, rowHeight * 0.42f), true);
            var percent = FontOf(Math.Max(7f, rowHeight * 0.38f), false);
            var letterWidth = rowHeight * 0.75f;
            var percentWidth = g.MeasureString("100%", percent).Width;
            for (var i = 0; i < rows.Length; i++)
            {
                var (name, value, colour) = rows[i];
                var y = area.Top + i * rowHeight;
                DrawCentered(g, name, letter, Color.FromArgb(210, 255, 255, 255), new RectangleF(area.Left, y, letterWidth, rowHeight));
                var bar = new RectangleF(area.Left + letterWidth, y + rowHeight * 0.28f, Math.Max(4f, area.Width - letterWidth - percentWidth - 4f), rowHeight * 0.44f);
                using (var bg = new SolidBrush(Color.FromArgb(50, 255, 255, 255))) g.FillRectangle(bg, bar);
                using (var fill = new SolidBrush(colour)) g.FillRectangle(fill, bar.Left, bar.Top, bar.Width * Math.Max(0f, Math.Min(1f, value)), bar.Height);
                if (i == 1) GhostTick(g, bar, last.GhostBrake, upright: false);
                if (i == 2 && !Options.ghostBrakeOnly) GhostTick(g, bar, last.GhostThrottle, upright: false);
                DrawTextRight(g, ((int)Math.Round(value * 100f)).ToString(CultureInfo.InvariantCulture) + "%", percent, Muted, area.Right, y + (rowHeight - percent.Height) / 2f);
            }
        }

        /// <summary>A steering wheel turned by <paramref name="steer"/> (-1 to 1 is 150° either way).</summary>
        private static void Wheel(Graphics g, PointF c, float radius, float steer)
        {
            var state = g.Save();
            g.TranslateTransform(c.X, c.Y);
            g.RotateTransform(Math.Max(-1f, Math.Min(1f, steer)) * 150f);
            var rim = radius * 0.86f;
            var thick = Math.Max(3f, radius * 0.16f);
            using (var face = new SolidBrush(Color.FromArgb(_shadow ? 130 : 70, 0, 0, 0))) g.FillEllipse(face, -radius, -radius, radius * 2f, radius * 2f);
            using (var pen = new Pen(Color.FromArgb(235, 236, 240, 244), thick)) g.DrawEllipse(pen, -rim, -rim, rim * 2f, rim * 2f);
            using (var spoke = new Pen(Color.FromArgb(200, 236, 240, 244), thick * 0.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(spoke, -rim, radius * 0.08f, -radius * 0.24f, radius * 0.04f);
                g.DrawLine(spoke, rim, radius * 0.08f, radius * 0.24f, radius * 0.04f);
                g.DrawLine(spoke, 0f, rim, 0f, radius * 0.26f);
            }
            using (var hub = new SolidBrush(Color.FromArgb(220, 30, 34, 38))) g.FillEllipse(hub, -radius * 0.28f, -radius * 0.28f, radius * 0.56f, radius * 0.56f);
            // Straight ahead: the lime mark at the top of the rim.
            using (var mark = new Pen(Accent, thick * 1.05f)) g.DrawArc(mark, -rim, -rim, rim * 2f, rim * 2f, -98f, 16f);
            g.Restore(state);
        }

        /// <summary>
        /// The tyres around a car seen from above (front up): each tyre in its temperature's colour with the
        /// degrees beside it, and an outline that turns orange near the limit of grip and red past it.
        /// </summary>
        private static void TyresCar(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("tyres.title"));
            var p = f.Packet;
            var driving = p != null && p.HasCar;
            var temps = p?.TireTempC ?? new WheelSet();
            var grip = f.Slip.Grip;
            var top = BelowTitle(r, r.Top + pad + Math.Max(7.5f, Math.Min(12f, r.Height * 0.12f)) * 1.5f);
            var body = new RectangleF(r.Left + pad, top, r.Width - pad * 2f, r.Bottom - pad - top);

            // The car: a slim body with a windscreen, as tall as the box allows.
            var carHeight = body.Height * 0.94f;
            var carWidth = Math.Min(body.Width * 0.3f, carHeight * 0.46f);
            var car = new RectangleF(body.Left + (body.Width - carWidth) / 2f, body.Top + (body.Height - carHeight) / 2f, carWidth, carHeight);
            using (var fill = new SolidBrush(Color.FromArgb(_shadow ? 120 : 34, 255, 255, 255)))
            using (var path = Rounded(car, 2f))
                g.FillPath(fill, path);
            using (var glass = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
            {
                var screen = new[]
                {
                    new PointF(car.Left + car.Width * 0.14f, car.Top + car.Height * 0.3f), new PointF(car.Right - car.Width * 0.14f, car.Top + car.Height * 0.3f),
                    new PointF(car.Right - car.Width * 0.24f, car.Top + car.Height * 0.4f), new PointF(car.Left + car.Width * 0.24f, car.Top + car.Height * 0.4f),
                };
                g.FillPolygon(glass, screen);
            }

            var tyreWidth = Math.Max(6f, carWidth * 0.36f);
            var tyreHeight = carHeight * 0.27f;
            var fontSize = Math.Max(8f, Math.Min(body.Height * 0.15f, (body.Width - carWidth) / 2f * 0.36f));
            var font = Display(fontSize);
            // The dot matrix's figures are wide: smaller, so they never cross the box's edge (2026-12-19). The other fonts fit as they are.
            if (_ink?.Dots == true)
            {
                var widest = 0f;
                for (var i = 0; i < 4; i++) widest = Math.Max(widest, g.MeasureString(driving ? TyreDegrees(temps[i]) : "—", font).Width);
                var room = car.Left - tyreWidth * 0.62f - pad * 0.5f - r.Left - 2f;
                if (widest > room) font = Display((float)Math.Floor(Math.Max(6f, fontSize * room / widest)));
            }
            for (var i = 0; i < 4; i++)
            {
                var leftSide = i % 2 == 0;
                var front = i < 2;
                var x = leftSide ? car.Left - tyreWidth * 0.62f : car.Right - tyreWidth * 0.38f;
                var y = front ? car.Top + carHeight * 0.08f : car.Bottom - carHeight * 0.08f - tyreHeight;
                var tyre = new RectangleF(x, y, tyreWidth, tyreHeight);
                var colour = driving ? TempColor(temps[i]) : Color.FromArgb(90, 90, 90);
                using (var fill = new SolidBrush(Color.FromArgb(230, colour)))
                using (var path = Rounded(tyre, 2f))
                    g.FillPath(fill, path);
                // The outline: the grip in use. Quiet with grip to spare, orange near the limit, red past it.
                var slip = grip[i];
                if (driving && slip > 0.8f)
                {
                    var hot = slip > 1f;
                    var edge = hot ? Bad : Warn;
                    var width = hot ? Math.Max(2f, tyreWidth * 0.2f) : Math.Max(1.5f, tyreWidth * 0.12f);
                    if (hot)
                        using (var glow = new Pen(Color.FromArgb(80, edge), width * 2.4f)) g.DrawRectangle(glow, tyre.X, tyre.Y, tyre.Width, tyre.Height);
                    using (var pen = new Pen(edge, width)) g.DrawRectangle(pen, tyre.X, tyre.Y, tyre.Width, tyre.Height);
                }
                var label = driving ? TyreDegrees(temps[i]) : "—";
                var size = g.MeasureString(label, font);
                var ty = tyre.Top + (tyre.Height - size.Height) / 2f;
                if (leftSide) DrawText(g, label, font, Text, tyre.Left - pad * 0.5f - size.Width, ty);
                else DrawText(g, label, font, Text, tyre.Right + pad * 0.5f, ty);
            }
        }

        /// <summary>
        /// The slip warning: a small car with the wheels that slide lit, what happens, and what it cost in
        /// speed. It only comes up for slides worth it (<see cref="SlipJudge"/>), and stays a moment after.
        /// </summary>
        private static void Slip(Graphics g, Rectangle r, Frame f)
        {
            var live = f.SlipAlert.Any;
            var s = live ? f.SlipAlert : f.LastSlip;
            var parts = new List<string>();
            if (s.WheelSpin) parts.Add(T.Get("slip.spin"));
            if (s.Lockup) parts.Add(T.Get("slip.lock"));
            if (s.Balance == Balance.Understeer) parts.Add(T.Get("slip.under"));
            if (s.Balance == Balance.Oversteer) parts.Add(T.Get("slip.over"));
            var text = parts.Count > 0 ? string.Join("  ·  ", parts) : T.Get("slip.ok");
            var severe = s.Lockup || s.Balance == Balance.Oversteer;
            var tint = parts.Count == 0 ? Good : severe ? Bad : Warn;
            var h = (float)r.Height;
            var pad = Math.Max(4f, h * 0.14f);

            // A wash of the warning's colour, strong while it happens, faint just after.
            using (var wash = new SolidBrush(Color.FromArgb(live ? 70 : 30, tint)))
            using (var bar = new SolidBrush(Color.FromArgb(live ? 255 : 140, tint)))
            {
                var barWidth = Math.Max(3f, h * 0.07f);
                if (_cards)
                {
                    // Both in the card's own rounded shape (2026-12-19: square, they showed past its corners). The shape is
                    // filled under a straight clip, so its corners stay smooth.
                    using (var shape = BoxBackground.RoundRect(RectangleF.Inflate(r, -0.5f, -0.5f), BoxStyle.CardCorner))
                    {
                        g.FillPath(wash, shape);
                        var state = g.Save();
                        g.SetClip(new RectangleF(r.Left, r.Top, barWidth, r.Height), CombineMode.Intersect);
                        g.FillPath(bar, shape);
                        g.Restore(state);
                    }
                }
                else
                {
                    g.FillRectangle(wash, r.Left + 3, r.Top + 1, r.Width - 4, r.Height - 2);
                    g.FillRectangle(bar, r.Left, r.Top, barWidth, r.Height);
                }
            }

            // The little car, front up: which wheels slide.
            var carHeight = h - pad * 2f;
            var carWidth = carHeight * 0.5f;
            var car = new RectangleF(r.Left + pad * 1.6f, r.Top + pad, carWidth, carHeight);
            var lit = WheelsOf(s, f.Packet);
            using (var body = new SolidBrush(Color.FromArgb(_shadow ? 140 : 60, 255, 255, 255))) g.FillRectangle(body, car.Left + carWidth * 0.18f, car.Top, carWidth * 0.64f, carHeight);
            for (var i = 0; i < 4; i++)
            {
                var w = new RectangleF(i % 2 == 0 ? car.Left : car.Right - carWidth * 0.26f, i < 2 ? car.Top + carHeight * 0.06f : car.Bottom - carHeight * 0.34f, carWidth * 0.26f, carHeight * 0.28f);
                using (var b = new SolidBrush(lit[i] ? Color.FromArgb(live ? 255 : 170, tint) : Color.FromArgb(150, 200, 205, 210))) g.FillRectangle(b, w);
            }

            // What it cost, on the right, when the slide lost speed off the brakes.
            var costText = Options.slipCost && s.SpeedLost >= 0.5f
                ? "−" + SpeedOf(s.SpeedLost / 3.6f).ToString("0", CultureInfo.InvariantCulture) + " " + Unit()
                : "";
            var left = car.Right + pad * 1.2f;
            var right = r.Right - pad;
            var costFont = Display(Math.Max(8f, h * 0.36f));
            var costWidth = costText.Length > 0 ? g.MeasureString(costText, costFont).Width : 0f;
            if (costText.Length > 0) DrawText(g, costText, costFont, live ? Text : Color.FromArgb(180, Text), right - costWidth, r.Top + (h - costFont.Height) / 2f);
            var room = Math.Max(10f, right - costWidth - (costWidth > 0 ? pad : 0f) - left);
            var font = Fit(g, text, Math.Max(8f, h * 0.36f), true, room, 0.6f);
            OneLine(g, text, font, live ? Text : Color.FromArgb(190, Text), left, r.Top + (h - font.Height * 1.1f) / 2f, room);
        }

        /// <summary>Which wheels to light: the ones spinning or locking now, or the axle that slides.</summary>
        private static bool[] WheelsOf(SlipState s, Packet? p)
        {
            var lit = new bool[4];
            if (s.Balance == Balance.Understeer) lit[0] = lit[1] = true;
            if (s.Balance == Balance.Oversteer) lit[2] = lit[3] = true;
            if ((s.WheelSpin || s.Lockup) && p != null && p.HasCar)
            {
                for (var i = 0; i < 4; i++)
                {
                    var ratio = p.TireSlipRatio[i];
                    if ((s.WheelSpin && ratio > 1f) || (s.Lockup && ratio < -1f)) lit[i] = true;
                }
            }
            // Just after (the wheels are fine now): the axle the warning was about.
            if (s.WheelSpin && !lit[0] && !lit[1] && !lit[2] && !lit[3])
            {
                var drivetrain = p?.DrivetrainType ?? 1;
                lit[2] = lit[3] = drivetrain != 0;
                lit[0] = lit[1] = drivetrain != 1;
            }
            if (s.Lockup && !lit[0] && !lit[1] && !lit[2] && !lit[3]) lit[0] = lit[1] = true;
            return lit;
        }

        private static string Speed(Packet p) => ((int)Math.Round(SpeedOf(p.Speed))).ToString(CultureInfo.InvariantCulture);

        /// <summary>A speed in m/s in the unit chosen.</summary>
        private static float SpeedOf(float metresPerSecond) => metresPerSecond * (Mph ? 2.2369363f : 3.6f);

        private static string Unit() => Mph ? "mph" : "km/h";
    }
}
