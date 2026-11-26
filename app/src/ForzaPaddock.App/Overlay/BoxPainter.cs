using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>Draws each kind of box, in the site's look (graphite, lime accent, thin borders).</summary>
    internal static class BoxPainter
    {
        private static readonly Color Background = Color.FromArgb(225, 14, 16, 18);
        private static readonly Color Border = Color.FromArgb(60, 255, 255, 255);
        public static readonly Color Accent = Color.FromArgb(0xca, 0xff, 0x02);
        private static readonly Color Text = Color.FromArgb(0xf2, 0xf4, 0xf5);
        private static readonly Color Muted = Color.FromArgb(0x9a, 0xa1, 0xa9);
        private static readonly Color Good = Color.FromArgb(0x3d, 0xdc, 0x84);
        private static readonly Color Bad = Color.FromArgb(0xff, 0x5a, 0x5a);
        private static readonly Color Warn = Color.FromArgb(0xff, 0xb0, 0x20);
        private static readonly Color Cold = Color.FromArgb(0x4a, 0xa3, 0xff);

        /// <summary>The site's class colours (src/lib/ui.ts).</summary>
        private static readonly Dictionary<string, Color> ClassColors = new Dictionary<string, Color>
        {
            ["D"] = ColorTranslator.FromHtml("#3d9be0"),
            ["C"] = ColorTranslator.FromHtml("#d9a400"),
            ["B"] = ColorTranslator.FromHtml("#e8742a"),
            ["A"] = ColorTranslator.FromHtml("#e23b3b"),
            ["S1"] = ColorTranslator.FromHtml("#8f4fd6"),
            ["S2"] = ColorTranslator.FromHtml("#1f6fd6"),
            ["R"] = ColorTranslator.FromHtml("#d6339b"),
            ["X"] = ColorTranslator.FromHtml("#2ea043"),
        };

        private static readonly Dictionary<long, Font> Fonts = new Dictionary<long, Font>();

        public static void Paint(BoxKind kind, Graphics g, Rectangle r, Frame f)
        {
            Panel(g, r);
            switch (kind)
            {
                case BoxKind.Delta:
                    Delta(g, r, f);
                    break;
                case BoxKind.Inputs:
                    Inputs(g, r, f);
                    break;
                case BoxKind.Tyres:
                    Tyres(g, r, f);
                    break;
                case BoxKind.Slip:
                    Slip(g, r, f);
                    break;
                case BoxKind.Car:
                    Car(g, r, f);
                    break;
            }
        }

        /// <summary>The editing frame: a dashed lime outline, the box name and the resize grip.</summary>
        public static void PaintEditing(BoxKind kind, Graphics g, Rectangle r)
        {
            using (var pen = new Pen(Accent, 2f) { DashStyle = DashStyle.Dash })
                g.DrawRectangle(pen, 1, 1, r.Width - 3, r.Height - 3);
            var name = T.Get("box." + kind);
            var font = FontOf(Math.Max(8f, Math.Min(11f, r.Height * 0.14f)), true);
            var size = g.MeasureString(name, font);
            using (var bg = new SolidBrush(Accent))
                g.FillRectangle(bg, r.Right - size.Width - 8, 2, size.Width + 6, size.Height);
            using (var b = new SolidBrush(Color.Black))
                g.DrawString(name, font, b, r.Right - size.Width - 5, 2);
            using (var grip = new SolidBrush(Accent))
                g.FillPolygon(grip, new[] { new Point(r.Right - 2, r.Bottom - 16), new Point(r.Right - 2, r.Bottom - 2), new Point(r.Right - 16, r.Bottom - 2) });
        }

        private static void Delta(Graphics g, Rectangle r, Frame f)
        {
            var d = f.Delta;
            var pad = Pad(r);
            Title(g, r, T.Get("delta.title"));

            var big = FontOf(r.Height * 0.40f, true);
            string text;
            Color color;
            if (d.Delta.HasValue)
            {
                var v = d.Delta.Value;
                text = (v >= 0 ? "+" : "−") + Math.Abs(v).ToString("0.00", CultureInfo.InvariantCulture);
                color = Math.Abs(v) < 0.005f ? Text : v > 0 ? Bad : Good;
            }
            else
            {
                text = "—";
                color = Muted;
            }
            DrawText(g, text, big, color, r.Left + pad, r.Top + r.Height * 0.26f);

            var small = FontOf(r.Height * 0.15f, false);
            var right = r.Right - pad;
            var lapLabel = d.ReferenceIsLap || d.LapNumber > 0 ? T.Format("delta.lap", d.LapNumber + 1) : T.Get("delta.run");
            DrawTextRight(g, lapLabel + "  " + LapTime(d.LapTime), small, Text, right, r.Top + r.Height * 0.30f);
            string refText;
            var refColor = Muted;
            if (d.LastWasBest && d.LapTime < 6f)
            {
                refText = T.Get("delta.best");
                refColor = Accent;
            }
            else
            {
                refText = d.ReferenceTime.HasValue ? T.Format("delta.ref", LapTime(d.ReferenceTime.Value)) : T.Get("delta.noRef");
            }
            DrawTextRight(g, refText, small, refColor, right, r.Top + r.Height * 0.52f);

            // A bar from the centre: right and red when slower, left and green when faster (±2 s).
            var barY = r.Bottom - pad * 0.8f - 4;
            var barW = r.Width - 2 * pad;
            using (var track = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                g.FillRectangle(track, r.Left + pad, barY, barW, 4);
            if (d.Delta.HasValue)
            {
                var share = Math.Max(-1f, Math.Min(1f, d.Delta.Value / 2f));
                var mid = r.Left + pad + barW / 2f;
                var len = Math.Abs(share) * barW / 2f;
                using (var fill = new SolidBrush(share > 0 ? Bad : Good))
                    g.FillRectangle(fill, share > 0 ? mid : mid - len, barY, len, 4);
            }
        }

        private static void Inputs(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("inputs.title"));
            var p = f.Packet;
            if (p != null && p.HasCar)
            {
                var info = Packet.GearName(p.Gear) + "  ·  " + p.SpeedKmh.ToString("0", CultureInfo.InvariantCulture) + " km/h";
                DrawTextRight(g, info, FontOf(Math.Max(8f, r.Height * 0.12f), true), Text, r.Right - pad, r.Top + pad * 0.6f);
            }

            var top = r.Top + pad + r.Height * 0.16f;
            var bars = 2 * 10 + 12;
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
                using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), 1.3f)) g.DrawLines(pen, steer);
                using (var pen = new Pen(Good, 2f)) g.DrawLines(pen, throttle);
                using (var pen = new Pen(Bad, 2f)) g.DrawLines(pen, brake);
            }

            var last = trace.Length > 0 ? trace[trace.Length - 1] : new InputSample();
            Bar(g, new RectangleF(graph.Right + 10, graph.Top, 10, graph.Height), last.Throttle, Good);
            Bar(g, new RectangleF(graph.Right + 22, graph.Top, 10, graph.Height), last.Brake, Bad);
        }

        private static void Tyres(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("tyres.title"));
            var p = f.Packet;
            var temps = p?.TireTempC ?? new WheelSet();
            var grip = f.Slip.Grip;
            var top = r.Top + pad + r.Height * 0.12f;
            var gap = pad * 0.6f;
            var w = (r.Width - 2 * pad - gap) / 2f;
            var h = (r.Bottom - pad - top - gap) / 2f;
            var font = FontOf(h * 0.32f, true);
            for (var i = 0; i < 4; i++)
            {
                var x = r.Left + pad + (i % 2) * (w + gap);
                var y = top + (i / 2) * (h + gap);
                var cell = new RectangleF(x, y, w, h);
                using (var fill = new SolidBrush(Color.FromArgb(170, TempColor(temps[i]))))
                using (var path = Rounded(cell, Math.Min(6f, h / 4)))
                    g.FillPath(fill, path);
                var label = p != null && p.HasCar ? temps[i].ToString("0", CultureInfo.InvariantCulture) + "°" : "—";
                DrawCentered(g, label, font, Text, new RectangleF(x, y, w, h * 0.75f));
                // Grip bar: green with grip to spare, orange near the limit, red past it.
                var slip = grip[i];
                var barW = (w - 8) * Math.Min(1f, slip / 1.5f);
                var color = slip > 1f ? Bad : slip > 0.8f ? Warn : Good;
                using (var bg = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillRectangle(bg, x + 4, y + h - 8, w - 8, 4);
                using (var bar = new SolidBrush(color)) g.FillRectangle(bar, x + 4, y + h - 8, barW, 4);
            }
        }

        private static void Slip(Graphics g, Rectangle r, Frame f)
        {
            var live = f.Slip.Any;
            var s = live ? f.Slip : f.LastSlip;
            var parts = new List<string>();
            if (s.WheelSpin) parts.Add(T.Get("slip.spin"));
            if (s.Lockup) parts.Add(T.Get("slip.lock"));
            if (s.Balance == Balance.Understeer) parts.Add(T.Get("slip.under"));
            if (s.Balance == Balance.Oversteer) parts.Add(T.Get("slip.over"));
            var text = parts.Count > 0 ? string.Join("  ·  ", parts) : T.Get("slip.ok");
            var severe = s.Lockup || s.Balance == Balance.Oversteer;
            var tint = parts.Count == 0 ? Good : severe ? Bad : Warn;
            var alpha = live ? 120 : 60;
            using (var fill = new SolidBrush(Color.FromArgb(alpha, tint)))
            using (var path = Rounded(new RectangleF(r.Left + 3, r.Top + 1, r.Width - 4, r.Height - 2), 7))
                g.FillPath(fill, path);
            var font = FontOf(Math.Min(r.Height * 0.42f, r.Width / Math.Max(8f, text.Length) * 1.5f), true);
            DrawCentered(g, text, font, live ? Text : Color.FromArgb(180, Text), r);
        }

        private static void Car(Graphics g, Rectangle r, Frame f)
        {
            var pad = Pad(r);
            Title(g, r, T.Get("car.title"));
            var p = f.Packet;
            if (p == null || !p.HasCar)
            {
                DrawText(g, "—", FontOf(r.Height * 0.3f, true), Muted, r.Left + pad, r.Top + r.Height * 0.3f);
                return;
            }
            var big = FontOf(r.Height * 0.28f, true);
            DrawText(g, T.Format("car.number", p.CarOrdinal), big, Text, r.Left + pad, r.Top + r.Height * 0.28f);

            var cls = Packet.ClassName(p.CarClass);
            var badgeText = cls + " " + p.CarPerformanceIndex.ToString(CultureInfo.InvariantCulture);
            var badgeFont = FontOf(r.Height * 0.17f, true);
            var size = g.MeasureString(badgeText, badgeFont);
            var badge = new RectangleF(r.Left + pad, r.Bottom - pad - size.Height - 2, size.Width + 8, size.Height + 2);
            Color color;
            if (!ClassColors.TryGetValue(cls, out color)) color = Muted;
            using (var fill = new SolidBrush(color))
            using (var path = Rounded(badge, 4))
                g.FillPath(fill, path);
            DrawCentered(g, badgeText, badgeFont, Color.White, badge);
            var detail = Packet.DrivetrainName(p.DrivetrainType) + "  ·  " + T.Format("car.cylinders", p.NumCylinders);
            DrawText(g, detail, FontOf(r.Height * 0.15f, false), Muted, badge.Right + pad * 0.8f, badge.Top + 1);
        }

        private static Color TempColor(float c)
        {
            if (c <= 0f) return Color.FromArgb(90, 90, 90);
            if (c < 60f) return Cold;
            if (c < 85f) return Blend(Cold, Good, (c - 60f) / 25f);
            if (c < 105f) return Good;
            if (c < 120f) return Blend(Good, Warn, (c - 105f) / 15f);
            return Bad;
        }

        private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        private static void Bar(Graphics g, RectangleF r, float value, Color color)
        {
            using (var bg = new SolidBrush(Color.FromArgb(50, 255, 255, 255))) g.FillRectangle(bg, r);
            var h = r.Height * Math.Max(0f, Math.Min(1f, value));
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, r.Left, r.Bottom - h, r.Width, h);
        }

        private static void Panel(Graphics g, Rectangle r)
        {
            var rect = new RectangleF(0.5f, 0.5f, r.Width - 1.5f, r.Height - 1.5f);
            using (var path = Rounded(rect, 8))
            {
                using (var fill = new SolidBrush(Background)) g.FillPath(fill, path);
                using (var pen = new Pen(Border, 1f)) g.DrawPath(pen, path);
            }
            using (var stripe = new SolidBrush(Accent)) g.FillRectangle(stripe, 0, 8, 3, r.Height - 16);
        }

        private static void Title(Graphics g, Rectangle r, string text)
        {
            var pad = Pad(r);
            DrawText(g, text, FontOf(Math.Max(7.5f, Math.Min(12f, r.Height * 0.12f)), true), Muted, r.Left + pad, r.Top + pad * 0.6f);
        }

        private static float Pad(Rectangle r) => Math.Max(6f, Math.Min(14f, r.Height * 0.1f));

        private static string LapTime(float seconds)
        {
            if (seconds < 0) seconds = 0;
            var m = (int)(seconds / 60);
            var s = seconds - m * 60;
            return m.ToString(CultureInfo.InvariantCulture) + ":" + s.ToString("00.0", CultureInfo.InvariantCulture);
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var d = Math.Max(1f, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Font FontOf(float pixels, bool bold)
        {
            var size = Math.Max(6f, pixels);
            var key = (long)(size * 4) * 2 + (bold ? 1 : 0);
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                font = new Font("Segoe UI", (float)Math.Round(size * 4) / 4f, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                Fonts[key] = font;
            }
            return font;
        }

        private static void DrawText(Graphics g, string text, Font font, Color color, float x, float y)
        {
            using (var b = new SolidBrush(color)) g.DrawString(text, font, b, x, y);
        }

        private static void DrawTextRight(Graphics g, string text, Font font, Color color, float right, float y)
        {
            var size = g.MeasureString(text, font);
            DrawText(g, text, font, color, right - size.Width, y);
        }

        private static void DrawCentered(Graphics g, string text, Font font, Color color, RectangleF area)
        {
            using (var b = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(text, font, b, area, format);
        }
    }
}
