using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The learned engine curve: power (lime) and torque (white) against rpm, the shift point of each
    /// known gear, the red zone (from just past the power peak) and the cut, and, while driving, the ideal zone of
    /// the gear in use and the rpm now.
    /// </summary>
    internal sealed class EngineChart : Control, IMeasure
    {
        public EngineChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public EngineCurve? Curve { get; set; }
        /// <summary>The gear in use (0 when not driving).</summary>
        public int Gear { get; set; }
        public float Rpm { get; set; }
        public string PowerUnit { get; set; } = "cv";
        /// <summary>"nm", "lbft" or "kgfm" (Settings › Unidades): the torque's label and peak; the line's shape does not change.</summary>
        public string TorqueUnit { get; set; } = "nm";

        public int HeightFor(int width) => Theme.S(240);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            CardGround.Paint(g, this);
            Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.FieldCorner, Theme.Well, Theme.Border);
            var plot = new RectangleF(Theme.Sf(52), Theme.Sf(30), Width - Theme.Sf(104), Height - Theme.Sf(60));
            var curve = Curve;
            var small = Theme.Body(8f);
            if (curve == null || curve.MaxRpm <= 1000f || curve.PeakPower <= 0f)
            {
                TextRenderer.DrawText(g, T.Get("speedo.engine.empty"), Theme.Body(9.5f), ClientRectangle, Theme.Muted,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            var max = curve.MaxRpm;
            var powerTop = SpeedoMath.PowerIn(curve.PeakPower, PowerUnit) * 1.15f;
            var torqueTop = curve.PeakTorque * 1.25f;
            float X(float rpm) => plot.Left + plot.Width * Math.Max(0f, Math.Min(1f, rpm / max));
            float Yp(float watts) => plot.Bottom - plot.Height * Math.Min(1f, SpeedoMath.PowerIn(watts, PowerUnit) / powerTop);
            float Yt(float nm) => plot.Bottom - plot.Height * Math.Min(1f, nm / torqueTop);

            // The gear in use: its ideal zone, shaded.
            if (curve.Ready && Gear >= 1 && Gear <= EngineCurve.MaxGears)
            {
                var from = X(curve.ZoneStart(Gear));
                var to = X(curve.ShiftPoint(Gear));
                using (var zone = new SolidBrush(Color.FromArgb(40, Theme.Accent))) g.FillRectangle(zone, from, plot.Top, to - from, plot.Height);
                TextRenderer.DrawText(g, T.Format("speedo.engine.zone", Gear), small, new Point((int)from + Theme.S(4), (int)plot.Bottom - Theme.S(18)), Theme.Accent, TextFormatFlags.NoPadding);
            }

            // The red zone, as on the speedometers: from just past the power peak to the end of the scale, and the
            // cut itself as a line.
            var cut = curve.Limiter;
            if (cut > 0f && cut <= max && curve.RedLine > 0f)
            {
                var from = X(curve.RedLine);
                var pink = Color.FromArgb(255, 248, 113, 113);
                using (var red = new SolidBrush(Color.FromArgb(46, 239, 68, 68))) g.FillRectangle(red, from, plot.Top, plot.Right - from, plot.Height);
                using (var line = new Pen(Color.FromArgb(200, pink), 1.5f)) g.DrawLine(line, X(cut), plot.Top, X(cut), plot.Bottom);
                TextRenderer.DrawText(g, T.Get("speedo.engine.redZone"), small, new Point((int)X(cut) + Theme.S(3), (int)plot.Bottom - Theme.S(18)), pink, TextFormatFlags.NoPadding);
            }

            // Grid: every 1,000 rpm.
            using (var grid = new Pen(Color.FromArgb(40, 255, 255, 255)))
            {
                for (var rpm = 1000f; rpm <= max; rpm += 1000f)
                {
                    var x = X(rpm);
                    g.DrawLine(grid, x, plot.Top, x, plot.Bottom);
                    TextRenderer.DrawText(g, (rpm / 1000f).ToString("0", T.Culture), small, new Rectangle((int)x - 20, (int)plot.Bottom + Theme.S(4), 40, Theme.S(14)), Theme.Faint,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                }
                g.DrawLine(grid, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            }
            TextRenderer.DrawText(g, T.Get("speedo.engine.axis"), small, new Rectangle((int)plot.Right - Theme.S(160), (int)plot.Bottom + Theme.S(16), Theme.S(160), Theme.S(14)), Theme.Faint,
                                  TextFormatFlags.Right | TextFormatFlags.NoPadding);

            // The curves, where they were learned.
            Line(g, curve, rpm => curve.TorqueAt(rpm), Yt, X, Color.FromArgb(200, 255, 255, 255), 1.5f);
            Line(g, curve, rpm => curve.PowerAt(rpm), Yp, X, Theme.Accent, 2.2f);
            TextRenderer.DrawText(g, T.Get("speedo.engine.power") + " (" + PowerLabel() + ")", small, new Point((int)plot.Left - Theme.S(44), Theme.S(10)), Theme.Accent, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, T.Get("speedo.engine.torque") + " (" + ForzaPaddock.Core.Measure.UnitText.TorqueLabel(TorqueUnit) + ")", small, new Rectangle((int)plot.Right - Theme.S(100), Theme.S(10), Theme.S(150), Theme.S(14)), Color.FromArgb(220, 255, 255, 255),
                                  TextFormatFlags.Right | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, SpeedoMath.PowerIn(curve.PeakPower, PowerUnit).ToString("0", T.Culture), small, new Point((int)plot.Left - Theme.S(40), (int)Yp(curve.PeakPower) - Theme.S(7)), Theme.Accent, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, ForzaPaddock.Core.Measure.UnitText.Torque(curve.PeakTorque, TorqueUnit).ToString(TorqueUnit == ForzaPaddock.Core.Measure.UnitChoice.KgfM ? "0.0" : "0", T.Culture), small, new Point((int)plot.Right + Theme.S(6), (int)Yt(curve.PeakTorque) - Theme.S(7)), Color.FromArgb(220, 255, 255, 255), TextFormatFlags.NoPadding);
            using (var dot = new SolidBrush(Theme.Accent)) g.FillEllipse(dot, X(curve.PeakPowerRpm) - 3f, Yp(curve.PeakPower) - 3f, 6f, 6f);
            using (var dot = new SolidBrush(Color.White)) g.FillEllipse(dot, X(curve.PeakTorqueRpm) - 3f, Yt(curve.PeakTorque) - 3f, 6f, 6f);

            // Each known gear's shift point: a tick at the top, labelled 1›2, 2›3…
            if (curve.Ready)
            {
                using (var tick = new Pen(Color.FromArgb(160, 255, 255, 255), 1f) { DashStyle = DashStyle.Dot })
                {
                    var row = 0;
                    for (var gear = 1; gear < EngineCurve.MaxGears; gear++)
                    {
                        if (!curve.KnowsGear(gear)) continue;
                        var x = X(curve.ShiftPoint(gear));
                        g.DrawLine(tick, x, plot.Top, x, plot.Bottom);
                        var label = gear.ToString(CultureInfo.InvariantCulture) + "›" + (gear + 1).ToString(CultureInfo.InvariantCulture);
                        TextRenderer.DrawText(g, label, small, new Point((int)x + Theme.S(3), (int)plot.Top + Theme.S(2) + row * Theme.S(13)), Color.FromArgb(220, 255, 255, 255), TextFormatFlags.NoPadding);
                        row = (row + 1) % 3;
                    }
                }
            }

            // The rpm now.
            if (Rpm > 0f && Gear >= 1)
                using (var now = new Pen(Color.White, 1.5f)) g.DrawLine(now, X(Rpm), plot.Top, X(Rpm), plot.Bottom);
        }

        private string PowerLabel() => Speedo.SpeedoUnits.LabelOf(PowerUnit);

        private static void Line(Graphics g, EngineCurve curve, Func<float, float> value, Func<float, float> y, Func<float, float> x, Color colour, float width)
        {
            using (var pen = new Pen(colour, width) { LineJoin = LineJoin.Round })
            {
                PointF? last = null;
                for (var rpm = curve.LowRpm; rpm <= curve.TopRpm; rpm += 50f)
                {
                    var v = value(rpm);
                    if (float.IsNaN(v))
                    {
                        last = null;
                        continue;
                    }
                    var p = new PointF(x(rpm), y(v));
                    if (last.HasValue) g.DrawLine(pen, last.Value, p);
                    last = p;
                }
            }
        }
    }
}
