using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.Craft;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Light speedometer 9, "Turbina" (the owner's round 4, 2026-12-21): dark cells in a fan that light up with the revs, the
    /// speed big in the middle in figures of its own (straight strokes with one corner cut), the gear in the gap at the foot,
    /// and a curved tab hugging the dial on the side toward the middle of the screen: boost or pedals, and the TC, ABS, STAB
    /// and handbrake lights.
    /// </summary>
    internal sealed class TurbineModel : LightModel
    {
        private const double Wd = 720, Ht = 620, Cx0 = 412, Cy = 310, R = 252;
        /// <summary>The revs' zero and limit, and how far the fan goes past each end.</summary>
        private static readonly double A0 = 128 * Rad, A1 = 412 * Rad, End = 7 * Rad;
        /// <summary>The rim, the twin inside it, the cells' edge, the free middle and the thousands' radius.</summary>
        private const double RingW = 9, Twin = 20, Ri = R - RingW, Rt = Ri - Twin, Rg = Rt - 2, Core = 112, NumR = 184;
        private const string Face = "Orbitron";
        private static readonly SKColor Night = Kit.Hex("#0a0608"), Cream = Kit.Hex("#fff0dc"), Alert = Kit.Hex("#ffb02e"), Go = Kit.Hex("#63dd3c");

        public override int Id => 9;
        public override string Name => Kit.Say("Turbina", "Turbine");
        public override double W => Wd;
        public override double H => Ht;
        public override (double x, double y, double w) Place => (.874, .775, .21);
        public override double Yaw => 1;
        public override (double light, double front) Bloom => (.55, .26);
        public override string C1 => "#ff7a1c";
        public override string C2 => "#ff2a1a";
        public override string Hot => "#ff1736";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("canto", "Acima da aba", "Above the tab", "vazio"),
            new LightChoice("aba", "Aba", "Tab", "turbo",
                ("turbo", "Turbo (sem turbo: potência)", "Boost (no turbo: power)"), ("potencia", "Potência", "Power"),
                ("pedais", "Freio e acelerador", "Brake and throttle"), ("nada", "Só as luzes", "Lights only")),
            new LightChoice("barra", "Cor da barra da aba", "Tab bar colour", "verde", ("verde", "Verde", "Green"), ("cor", "Cor do mostrador", "The dial's colour")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Blinking"), ("fixo", "Aceso, sem piscar", "Lit, no blinking")),
            new LightChoice("turbina", "Fundo turbina", "Turbine background", "suave",
                ("suave", "Suave", "Soft"), ("forte", "Forte", "Strong"), ("desligado", "Desligado", "Off")),
        };

        private readonly Kept _kept = new Kept(32);

        // ---- Colour ----

        /// <summary>The revs' colour, 0 to 1: deep at the start, lighter high on the left, full at the end.</summary>
        private static SKColor Tone(double p, LightInk o)
        {
            var s = .5 + .5 * Math.Cos((p - .36) * 8.5);
            var m = Blend(o.C1, o.C2, Smooth(p, .08, .86));
            return Kit.Mix(Kit.Mix(m, Black, .2 * (1 - s)), White, .1 * s);
        }

        private static SKColor Tint(LightInk o, double k, double w) => Kit.Mix(Blend(o.C1, o.C2, k), o.Ink, w);

        // ---- Shapes ----

        /// <summary>A piece of fan with a gap of even width on both sides.</summary>
        private static void Sector(Ctx c, double x, double y, double r0, double r1, double a, double b, double gap)
        {
            double F(double r) => Math.Asin(gap / 2 / r);
            c.BeginPath();
            c.Arc(x, y, r1, a + F(r1), b - F(r1));
            c.Arc(x, y, r0, b - F(r0), a + F(r0), true);
            c.ClosePath();
        }

        /// <summary>A colour that goes with the angle, from a0 to a1.</summary>
        private static Gradient Around(Ctx c, double x, double y, double a0, double a1, Func<double, SKColor> f, int n = 24)
        {
            var g = c.CreateConicGradient(a0, x, y);
            var k = (a1 - a0) / Kit.Tau;
            for (var i = 0; i <= n; i++) g.Add(i / (double)n * k, f(i / (double)n));
            if (k < .99)
            {
                g.Add(k + .002, SKColors.Transparent);
                g.Add(1, SKColors.Transparent);
            }
            return g;
        }

        private static void Slice(Ctx c, double x, double y, double a, double b, Action draw)
        {
            if (b <= a) return;
            c.Save();
            c.BeginPath();
            c.MoveTo(x, y);
            c.Arc(x, y, 380, a, b);
            c.ClosePath();
            c.Clip();
            draw();
            c.Restore();
        }

        private static void RoundGlow(Ctx c, double x, double y, double r, SKColor colour, double a)
        {
            var g = c.CreateRadialGradient(x, y, 0, x, y, r);
            for (var i = 0; i <= 8; i++) g.Add(i / 8.0, Kit.Rgba(colour, a * Math.Pow(Ease(i / 8.0), 1.25)));
            c.FillStyle = g;
            c.FillRect(x - r, y - r, 2 * r, 2 * r);
        }

        /// <summary>The box around a piece of ring, in the drawing's units.</summary>
        private static (double, double, double, double) SectorBox(double x, double r0, double r1, double a, double b)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            void Add(double r, double q)
            {
                double px = x + Math.Cos(q) * r, py = Cy + Math.Sin(q) * r;
                x0 = Math.Min(x0, px);
                y0 = Math.Min(y0, py);
                x1 = Math.Max(x1, px);
                y1 = Math.Max(y1, py);
            }
            foreach (var q in new[] { a, b })
            {
                Add(r0, q);
                Add(r1, q);
            }
            for (var k = Math.Ceiling(a / (Math.PI / 2)); k * Math.PI / 2 < b; k++) Add(r1, k * Math.PI / 2);
            return (x0 - 3, y0 - 3, x1 + 3, y1 + 3);
        }

        /// <summary>The piece of ring [r0, r1] by [a, b] of a kept picture, cut out now.</summary>
        private static void Band(Ctx c, double x, double r0, double r1, double a, double b, Layer s)
        {
            if (b <= a) return;
            c.Save();
            c.BeginPath();
            c.Arc(x, Cy, r1, a, b);
            c.Arc(x, Cy, r0, b, a, true);
            c.ClosePath();
            c.Clip();
            var (x0, y0, x1, y1) = SectorBox(x, r0, r1, a, b);
            PutPart(c, s, x0, y0, x1, y1);
            c.Restore();
        }

        // ---- The figures of its own: straight strokes, one sharp corner and one cut. Each point: x, y, cuts in x, in y, waist in x ----

        private static readonly double[] Z = { double.NaN };
        private static readonly Dictionary<char, double[][][]> Glyphs = new Dictionary<char, double[][][]>
        {
            ['0'] = new[] { new[] { P(0, 0, 1, 0), P(1, 0), P(1, 1, 0, -1), P(1, 1, -1, 0), P(0, 1), P(0, 0, 0, 1), Z } },
            // The stem near the middle of the place: "241" never reads "24 1".
            ['1'] = new[] { new[] { P(.2, 0, 0, 1), P(.2, 0, 1.1, 0), P(.6, 0), P(.6, 1) } },
            ['2'] = new[] { new[] { P(0, 0), P(1, 0), P(1, .5, 0, -.8), P(1, .5, -.8, 0), P(0, .5, .8, 0), P(0, .5, 0, .8), P(0, 1), P(1, 1) } },
            ['3'] = new[] { new[] { P(0, 0), P(1, 0), P(1, 1, 0, -1), P(1, 1, -1, 0), P(0, 1) }, new[] { P(.2, .49), P(1, .49) } },
            ['4'] = new[] { new[] { P(.5, 0), P(0, .62), P(0, .72), P(1, .72) }, new[] { P(.76, .36), P(.76, 1) } },
            ['5'] = new[] { new[] { P(1, 0), P(0, 0), P(0, .45), P(1, .45, -.8, 0), P(1, .45, 0, .8), P(1, 1, 0, -1), P(1, 1, -1, 0), P(0, 1) } },
            ['6'] = new[] { new[] { P(1, 0), P(0, 0, 1, 0), P(0, 0, 0, 1), P(0, 1), P(1, 1, -1, 0), P(1, 1, 0, -1), P(1, .45), P(0, .45) } },
            ['7'] = new[] { new[] { P(0, 0), P(1, 0), P(1, .2), P(.36, 1) } },
            // The top loop narrower and the waist cut on both sides: never a B nor a padlock.
            ['8'] = new[]
            {
                new[] { P(0, 0, 0, 0, 1), P(1, 0, 0, 0, -1), P(1, .45, 0, 0, -1), P(0, .45, 0, 0, 1), Z },
                new[] { P(0, .45, 0, 0, 1), P(1, .45, 0, 0, -1), P(1, .45, 0, .7), P(1, 1, 0, -1), P(1, 1, -1, 0), P(0, 1), P(0, .45, 0, .7), Z },
            },
            ['9'] = new[] { new[] { P(0, 1), P(1, 1, -1, 0), P(1, 1, 0, -1), P(1, 0), P(0, 0, 1, 0), P(0, 0, 0, 1), P(0, .55), P(1, .55) } },
            ['R'] = new[] { new[] { P(0, 1), P(0, 0), P(1, 0, -1, 0), P(1, 0, 0, 1), P(1, .5), P(0, .5) }, new[] { P(.5, .5), P(1, 1) } },
            ['N'] = new[] { new[] { P(0, 1), P(0, 0), P(1, 1), P(1, 0) } },
        };

        private static double[] P(double x, double y, double cx = 0, double cy = 0, double waist = 0) => new[] { x, y, cx, cy, waist };

        private const double Wide = .8, Track = .19, Comma = .16;

        private static bool Mark(char ch) => ch == ',' || ch == '.';

        private static double Span(string s, double h)
        {
            double sum = 0;
            foreach (var ch in s) sum += (Mark(ch) ? Comma : Wide) + Track;
            return h * (sum - Track);
        }

        /// <summary>A number in the figures of its own, h tall, centred on x; fixed places.</summary>
        private static void Digits(Ctx c, string s, double x, double y, double h, SKColor colour, double weight = .125, double shift = 0)
        {
            double lw = h * weight, ww = h * Wide - lw, hh = h - lw, cut = h * .17, pinch = Math.Max(ww * .12, lw * .8);
            double px = x - Span(s, h) / 2 + lw / 2 + shift, top = y - hh / 2;
            c.Save();
            c.StrokeStyle = colour;
            c.LineWidth = lw;
            c.LineJoin = "miter";
            // Sharp joins (N, 4, 7) come out cut, without a spike.
            c.MiterLimit = 2;
            c.LineCap = "butt";
            foreach (var ch in s)
            {
                if (Mark(ch))
                {
                    c.BeginPath();
                    if (ch == ',')
                    {
                        c.MoveTo(px + lw * .1, y + h / 2 - lw);
                        c.LineTo(px - lw * .45, y + h / 2 + lw * .7);
                    }
                    else
                    {
                        c.MoveTo(px - lw * .15, y + h / 2 - lw * 1.05);
                        c.LineTo(px - lw * .15, y + h / 2 - lw * .05);
                    }
                    c.LineWidth = lw * 1.1;
                    c.Stroke();
                    c.LineWidth = lw;
                    px += h * (Comma + Track);
                    continue;
                }
                if (Glyphs.TryGetValue(ch, out var strokes))
                    foreach (var stroke in strokes)
                    {
                        c.BeginPath();
                        var first = true;
                        foreach (var q in stroke)
                        {
                            if (double.IsNaN(q[0]))
                            {
                                c.ClosePath();
                                continue;
                            }
                            double qx = px + q[0] * ww + q[2] * cut + q[4] * pinch, qy = top + q[1] * hh + q[3] * cut;
                            if (first) c.MoveTo(qx, qy);
                            else c.LineTo(qx, qy);
                            first = false;
                        }
                        c.Stroke();
                    }
                px += h * (Wide + Track);
            }
            c.Restore();
        }

        private static void Write(Ctx c, string s, double x, double y, double size, SKColor colour, int weight = 500, double alpha = 1, double max = 0, string font = Face)
        {
            c.Save();
            c.Translate(x, y);
            c.Font(weight, size, font);
            c.TextAlign = "center";
            c.LetterSpacing = 0;
            double h = c.Ascent("0"), w = c.MeasureText(s);
            if (max > 0 && w > max) c.Scale(max / w, 1);
            c.FillStyle = Kit.Rgba(colour, alpha);
            c.FillText(s, 0, h / 2);
            c.Restore();
        }

        /// <summary>The gear as the figures can write it: R, N or a number.</summary>
        private static string GearText(string g)
        {
            g = (g ?? "").Trim();
            if (g.Length > 0 && char.IsDigit(g[0]) && int.TryParse(g, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) return n <= 0 ? "R" : Math.Min(99, n).ToString(CultureInfo.InvariantCulture);
            return g.StartsWith("R", StringComparison.OrdinalIgnoreCase) ? "R" : "N";
        }

        // ---- The cells: one each 500 rpm (Strong) or 1000 (Soft and Off), centred on the revs it stands for ----

        private struct CellAt
        {
            public double Rpm, A, B;
        }

        private readonly List<(double max, double step, CellAt[] list)> _cells = new List<(double, double, CellAt[])>();

        private CellAt[] Cells(double max, double step)
        {
            foreach (var kept in _cells)
                if (kept.max == max && kept.step == step) return kept.list;
            double half = step / 2, a = A0 - End;
            double At(double p) => Kit.Lerp(A0, A1, p);
            var list = new List<CellAt>();
            var n = (int)Math.Floor(max / step + 1e-6);
            for (var i = 0; i <= n; i++)
            {
                var r = i * step;
                var edge = i == n ? A1 + End : At((r + half) / max);
                if (i == n && max - r > half)
                {
                    var m = At((r + half) / max);
                    list.Add(new CellAt { Rpm = r, A = a, B = m });
                    list.Add(new CellAt { Rpm = r + step, A = m, B = edge });
                }
                else list.Add(new CellAt { Rpm = r, A = a, B = edge });
                a = edge;
            }
            if (_cells.Count >= 8) _cells.RemoveAt(0);
            var made = list.ToArray();
            _cells.Add((max, step, made));
            return made;
        }

        /// <summary>The turbine's strength: Strong is round 3's drawing; Soft has half the blades, thinner and dimmer; Off paints none.</summary>
        private sealed class Turbine
        {
            public double Step, Lit, Dim, Blade, Edge, Mist;
        }

        private static readonly Turbine Strong = new Turbine { Step = 500, Lit = 1, Dim = 1, Blade = 1, Edge = 1.3, Mist = .5 };
        private static readonly Turbine Soft = new Turbine { Step = 1000, Lit = .55, Dim = .5, Blade = .35, Edge = .8, Mist = .28 };
        private static readonly Turbine Off = new Turbine { Step = 1000, Lit = 0, Dim = 0, Blade = 0, Edge = 0, Mist = .22 };

        private static Turbine TurbineOf(LightInk o) => o["turbina"] == "forte" ? Strong : o["turbina"] == "desligado" ? Off : Soft;

        private static void Fan(Ctx g, double x, LightState t, LightInk o, CellAt[] list, bool on)
        {
            var tb = TurbineOf(o);
            var f = on ? tb.Lit : tb.Dim;
            if (!(f > 0)) return;
            foreach (var q in list)
            {
                var hot = q.Rpm >= t.Red;
                var m = hot ? o.Hot : Tone(q.Rpm / t.MaxRpm, o);
                var l = g.CreateRadialGradient(x, Cy, Core, x, Cy, Rg);
                var fill = on ? m : Kit.Mix(White, m, hot ? .85 : .3);
                foreach (var (p, a) in on ? new[] { (0, 0), (.3, .04), (.6, .14), (.84, .32), (1, .56) } : new[] { (0, 0), (.4, .045), (1, hot ? .24 : .12) })
                    l.Add(p, Kit.Rgba(fill, a * f));
                Sector(g, x, Cy, Core, Rg, q.A, q.B, 3.5);
                g.FillStyle = l;
                g.Fill();
                // The blade: born in its neighbour's shade, lighter to the front edge.
                double mid = (q.A + q.B) / 2, w = Math.Tan((q.B - q.A) / 2) * 190, mx = x + Math.Cos(mid) * 180, my = Cy + Math.Sin(mid) * 180;
                var s = g.CreateLinearGradient(mx + Math.Sin(mid) * w, my - Math.Cos(mid) * w, mx - Math.Sin(mid) * w, my + Math.Cos(mid) * w);
                foreach (var (p, a) in new[] { (0, .46), (.35, .26), (.8, 0) }) s.Add(p, Kit.Rgba(Night, (on ? a * .7 : a) * tb.Blade * Kit.Lerp(.2, 1, Kit.Clamp(o.Shade))));
                g.FillStyle = s;
                g.Fill();
                var e = g.CreateRadialGradient(x, Cy, Core + 20, x, Cy, Rg);
                e.Add(0, Kit.Rgba(m, 0));
                e.Add(1, Kit.Rgba(Kit.Mix(m, White, on ? .45 : .5), (on ? .55 : .16) * f));
                var k = q.B - Math.Asin(2.4 / Rg);
                g.StrokeStyle = e;
                g.LineWidth = tb.Edge;
                g.BeginPath();
                g.MoveTo(x + Math.Cos(k) * Core, Cy + Math.Sin(k) * Core);
                g.LineTo(x + Math.Cos(k) * (Rg - 1), Cy + Math.Sin(k) * (Rg - 1));
                g.Stroke();
            }
        }

        private enum Mood { Off, On, Red, Cream }

        /// <summary>The rim and its twin. Off, on, and the two phases of the shift cue (only the thin threads change).</summary>
        private static void Hoop(Ctx g, double x, LightState t, LightInk o, CellAt[] list, double red, Mood mood)
        {
            bool off = mood == Mood.Off, cue = mood == Mood.Red || mood == Mood.Cream;
            double a0 = A0 - End, a1 = A1 + End;
            // The reflection leans to the first colour: on a red end it turns orange, not pink.
            var warm = Kit.Mix(o.C1, White, .62);
            void Side(double a, double b, bool hot) => Slice(g, x, Cy, a, b, () =>
            {
                Style Sweep(double w, double al) => hot
                    ? (Style)Kit.Rgba(off ? Kit.Mix(o.Hot, Black, .12) : Kit.Mix(o.Hot, mood == Mood.Cream ? Cream : White, w), al)
                    : Around(g, x, Cy, a0, a1, q => Kit.Rgba(off ? Kit.Mix(Kit.Mix(Tone(q, o), Kit.Hex("#9aa0ad"), .4), Black, .3) : Kit.Mix(Tone(q, o), warm, w), al));
                void RingAt(double r, double w, Style s)
                {
                    g.BeginPath();
                    g.Arc(x, Cy, r, a0, a1);
                    g.LineWidth = w;
                    g.StrokeStyle = s;
                    g.Stroke();
                }
                RingAt(R - RingW / 2, RingW, Sweep(mood == Mood.Cream ? .9 : 0, off ? hot ? .8 : .5 : 1));
                if (!off)
                {
                    RingAt(R - RingW * .42, RingW * .5, Sweep(mood == Mood.Cream ? 1 : .22, .9));
                    RingAt(R - RingW * .36, RingW * .2, Sweep(mood == Mood.Cream ? 1 : .62, .85));
                }
                // The twin: stronger by the rim, nearly glass at its inner edge.
                using (var s = new Layer(g.Target.Width, g.Target.Height))
                {
                    var q = s.C;
                    q.SetTransform(g.GetTransform());
                    var f = q.CreateRadialGradient(x, Cy, Rt, x, Cy, Ri);
                    foreach (var (p, al) in off ? new[] { (0.0, .42), (1.0, .8) } : new[] { (0.0, .5), (.5, .62), (1.0, 1.0) }) f.Add(p, Kit.Rgba(Black, al));
                    foreach (var k in list)
                    {
                        Sector(q, x, Cy, Rt, Ri + .5, k.A, k.B, 4.5);
                        q.FillStyle = f;
                        q.Fill();
                    }
                    q.Composite = "source-in";
                    if (hot) q.FillStyle = Kit.Rgba(o.Hot, off ? .42 : .5);
                    else q.FillStyle = Around(q, x, Cy, a0, a1, v => Kit.Rgba(off ? Kit.Mix(Tone(v, o), Kit.Hex("#a0a6b4"), .35) : Tone(v, o), off ? .24 : .46));
                    q.FillRect(0, 0, Wd, Ht);
                    Put(g, s);
                }
                // Teeth: they tie the rim to the twin at each border.
                g.BeginPath();
                for (var i = 1; i < list.Length; i++)
                {
                    var k = list[i].A;
                    g.MoveTo(x + Math.Cos(k) * (Ri + 1), Cy + Math.Sin(k) * (Ri + 1));
                    g.LineTo(x + Math.Cos(k) * Rt, Cy + Math.Sin(k) * Rt);
                }
                g.LineWidth = 2.6;
                g.StrokeStyle = Sweep(cue ? .5 : .25, off ? .55 : 1);
                g.Stroke();
            });
            if (cue) Side(a0, a1, true);
            else
            {
                Side(a0, red, false);
                Side(red, a1, true);
            }
        }

        // ---- Glass and mist ----

        private static void Glass(Ctx g, double x, LightInk o)
        {
            const double far = 306;
            var k = Kit.Lerp(.1, 1, Kit.Clamp(o.Shade));
            var deep = Kit.Mix(Night, o.C2, .05);
            var l = g.CreateRadialGradient(x, Cy, 0, x, Cy, far);
            foreach (var (r, a) in new[] { (0, .64), (Core, .62), (190, .56), (R - 8, .5), (R + 6, .34), (R + 20, .15), (R + 36, .04), (far, 0) }) l.Add(r / far, Kit.Rgba(deep, a * k));
            g.FillStyle = l;
            g.FillRect(x - far, 0, 2 * far, Ht);
            RoundGlow(g, x, Cy - 20, 130, Kit.Mix(o.C1, o.Ink, .5), .07);
        }

        /// <summary>The colour's deep mist outside the lit rim: born and dying soft. Painted once for the whole scale; each picture shows the lit part.</summary>
        private const double Far = 310, Cap = .34, FogR0 = R - 44, FogR1 = R + 58;
        private const int Bits = 8;
        private static readonly double Fog0 = A0 - End - .05, Fog1 = A1 + End + .22;

        private static void FogBody(Ctx g, double x, LightInk o, SKColor? col)
        {
            var r = g.CreateRadialGradient(x, Cy, 0, x, Cy, Far);
            for (var i = 0; i <= 24; i++)
            {
                var d = i / 24.0 * Far - R + 4;
                r.Add(i / 24.0, Kit.Rgba(Black, Math.Pow(Ease(Math.Abs(d) / (d < 0 ? 40 : 54)), 1.35)));
            }
            g.FillStyle = r;
            g.FillRect(x - Far, Cy - Far, 2 * Far, 2 * Far);
            g.Composite = "source-in";
            var e = Fog1 - Fog0;
            SKColor Q(double v) => Kit.Mix(col ?? Tone(Kit.Clamp((Fog0 + v * e - A0) / (A1 - A0)), o), col ?? o.C2, .5);
            g.FillStyle = Around(g, x, Cy, Fog0, Fog0 + e, v => Kit.Rgba(Kit.Mix(Q(v), Black, .12), Smooth(v * e, 0, .5) * Kit.Lerp(.55, 1, v)), 32);
            g.FillRect(x - Far, Cy - Far, 2 * Far, 2 * Far);
            g.Composite = "source-over";
        }

        private void Mist(Ctx c, double x, LightInk o, double an, double a, SKColor? col, string key)
        {
            var s = _kept.Get(c, g => FogBody(g, x, o, col), "mist", col?.ToString() ?? "", key);
            var e = an + .22 - Cap;
            c.GlobalAlpha = a;
            Band(c, x, FogR0, FogR1, Fog0, Math.Min(e, Fog1), s);
            var p0 = Fog0;
            for (var i = 0; i < Bits; i++)
            {
                double p = Math.Max(p0, e + Cap * i / Bits), q = Math.Min(Fog1, e + Cap * (i + 1) / Bits);
                if (!(q > p)) continue;
                c.GlobalAlpha = a * (1 - Smooth((i + .5) / Bits));
                Band(c, x, FogR0, FogR1, p, q, s);
            }
            c.GlobalAlpha = 1;
        }

        /// <summary>3D only: the rim's shadow on the cells, the glass's thickness and its reflection on the edge.</summary>
        private static void Relief(Ctx g, double x, LightInk o)
        {
            double sx = x + 5 * o.Yaw, sy = Cy + 7;
            var q = g.CreateRadialGradient(sx, sy, Rt - 26, sx, sy, R);
            foreach (var (p, a) in new[] { (0, 0), (.45, .3), (1, .34) }) q.Add(p, Kit.Rgba(Black, a * Kit.Lerp(.3, 1, Kit.Clamp(o.Shade))));
            g.Save();
            g.BeginPath();
            g.Arc(x, Cy, Rt + 4, 0, Kit.Tau);
            g.Clip();
            g.FillStyle = q;
            g.BeginPath();
            g.Arc(sx, sy, R, A0 - End, A1 + End);
            g.Arc(sx, sy, Rt - 26, A1 + End, A0 - End, true);
            g.Fill();
            g.Restore();
            double Ax(double a) => x + Math.Cos(a) * (R + 9);
            double Ay(double a) => Cy + Math.Sin(a) * (R + 9);
            var e = g.CreateLinearGradient(Ax(-2.3), Ay(-2.3), Ax(.85), Ay(.85));
            var w = Kit.Mix(White, o.C1, .2);
            foreach (var (p, a) in new[] { (0, .5), (.22, .2), (.45, .02), (.75, .02), (1, .3) }) e.Add(p, Kit.Rgba(w, a));
            g.StrokeStyle = e;
            g.LineWidth = 1.3;
            g.BeginPath();
            g.Arc(x, Cy, R + 10, 0, Kit.Tau);
            g.Stroke();
            g.GlobalAlpha = .18;
            g.LineWidth = 7;
            g.BeginPath();
            g.Arc(x, Cy, R + 5, 0, Kit.Tau);
            g.Stroke();
            g.GlobalAlpha = 1;
        }

        // ---- The gear's place: the gap at the foot, between the fan's ends ----

        private const double Top = Cy + 92, Foot = 232;
        private static readonly double Lean = 24.5 * Rad;

        private static void Nest(Ctx c, double x)
        {
            double u = (Top - Cy) * Math.Tan(Lean), fx = Math.Sin(Lean) * Foot, fy = Cy + Math.Cos(Lean) * Foot;
            c.BeginPath();
            c.MoveTo(x - fx, fy);
            c.LineTo(x - u - 4, Top + 10);
            c.LineTo(x - u + 6, Top);
            c.LineTo(x + u - 6, Top);
            c.LineTo(x + u + 4, Top + 10);
            c.LineTo(x + fx, fy);
        }

        private static void NestFill(Ctx c, double x, SKColor col, double a)
        {
            var g = c.CreateLinearGradient(0, Top, 0, Cy + Foot - 4);
            foreach (var (p, v) in new[] { (0, .9), (.35, .5), (.7, .16), (1, 0) }) g.Add(p, Kit.Rgba(col, a * v));
            Nest(c, x);
            c.Arc(x, Cy, Foot, Math.PI / 2 - Lean, Math.PI / 2 + Lean);
            c.ClosePath();
            c.FillStyle = g;
            c.Fill();
        }

        // ---- The tab: it hugs any round dial from outside (made for 4, 6 and 7 too; on 9 only for now) ----

        /// <summary>The lights' step and the ends' slant, in degrees; the step of the lights' part.</summary>
        private const double LampStep = 8, Slant = 4, Step = 5;

        private sealed class Tab
        {
            public double X, Y, Side, R0, R1, Rm, Cut, High, Low, B0, B1, BarW, Gap;
            public bool Only, Pedals, Green;
            public string Shows = "", Value = "", Unit = "";
            public SKColor? Mood;
            public (double v, SKColor? colour)[] Bars = new (double, SKColor?)[0];
            /// <summary>TC, ABS, STAB and the handbrake ("P"): name, lit, drawn at all.</summary>
            public (string name, bool on, bool shown)[] Lights = new (string, bool, bool)[0];
            public string On = "";

            private double M(double a) => Side > 0 ? a * Rad : Math.PI - a * Rad;
            public (double x, double y) At(double d, double a) => (X + Math.Cos(M(a)) * d, Y + Math.Sin(M(a)) * d);
            public void Arc(Ctx c, double d, double a, double b) => c.Arc(X, Y, d, M(a), M(b), (b > a) == (Side < 0));
            public void Arc(Trace c, double d, double a, double b) => c.Arc(X, Y, d, M(a), M(b), (b > a) == (Side < 0));
            public double BarR(int i) => Bars.Length > 1 ? Rm + (i > 0 ? -8 : 8) : Rm;

            public (double x, double y) Spot(int i) =>
                Only ? At(Rm + Step / 2, High + Gap * (i + .5)) : At(Rm + new[] { 0.0, 0, 1, 2 }[i], Cut + 1 + LampStep * (i + .5));
        }

        private static Tab Plan(LightState t, LightInk o, double x, double y, double r, double side, string shows, bool green, double gap, double high, SKColor? mood)
        {
            const double wide = 62, low = 44;
            bool only = shows == "nada", pedals = shows == "pedais";
            double r0 = r + gap, r1 = r0 + wide;
            double power = t.PowerMax > 0 ? Kit.Clamp(t.Power / t.PowerMax) : 0;
            var air = shows == "turbo" && t.BoostMax > 0;
            var p = new Tab
            {
                X = x, Y = y, Side = side, Shows = shows, Green = green, Mood = mood, Only = only, Pedals = pedals, R0 = r0, R1 = r1, Rm = r0 + wide * .53,
                High = high, Low = low, Cut = only ? high : low - 4 * LampStep - 1.4, Gap = only ? (low - high) / 4 : LampStep,
                Value = air ? Kit.Fixed(t.Boost, o.BoostPlaces) : Int(Math.Max(0, t.Power)), Unit = air ? o.BoostName : o.PowerName,
            };
            p.Bars = only ? new (double, SKColor?)[0]
                : pedals ? new (double, SKColor?)[] { (Kit.Clamp(t.Thr), green ? Go : (SKColor?)null), (Kit.Clamp(t.Brk), o.Hot) }
                : new (double, SKColor?)[] { (air ? Kit.Clamp(t.Boost / t.BoostMax) : power, green ? Go : (SKColor?)null) };
            p.Lights = new[] { ("TC", o.Tc(t), o.ShowTc), ("ABS", o.Abs(t), o.ShowAbs), ("STAB", o.Stab(t), o.ShowStab), ("P", t.Handbrake, true) };
            foreach (var l in p.Lights) p.On += l.on ? "1" : l.shown ? "0" : "-";
            p.B0 = p.Cut - (pedals ? 2.2 : 12.5);
            p.B1 = high + 5;
            p.BarW = pedals ? 8 : 10;
            return p;
        }

        /// <summary>The tab's shapes: the bar's part, the lights' part (with its step), the outer outline and the inner edge.</summary>
        private static (Trace top, Trace foot, Trace rim, Trace inner) Shapes(Tab p)
        {
            Trace top = new Trace(), foot = new Trace(), rim = new Trace(), inner = new Trace();
            var o1 = p.Only ? p.High - Slant : p.Cut + 1.3;
            void Move(Trace q, (double x, double y) at) => q.MoveTo(at.x, at.y);
            void Line(Trace q, (double x, double y) at) => q.LineTo(at.x, at.y);
            if (!p.Only)
            {
                Move(top, p.At(p.R0, p.High));
                Line(top, p.At(p.R1, p.High - Slant));
                p.Arc(top, p.R1, p.High - Slant, p.Cut);
                Line(top, p.At(p.R0, p.Cut));
                p.Arc(top, p.R0, p.Cut, p.High);
                top.ClosePath();
                Move(foot, p.At(p.R0, p.Cut));
                Line(foot, p.At(p.R1, p.Cut));
                Line(foot, p.At(p.R1 + Step, o1));
            }
            else
            {
                Move(foot, p.At(p.R0, p.High));
                Line(foot, p.At(p.R1 + Step, o1));
            }
            p.Arc(foot, p.R1 + Step, o1, p.Low + Slant);
            Line(foot, p.At(p.R0, p.Low));
            p.Arc(foot, p.R0, p.Low, p.Cut);
            foot.ClosePath();
            Move(rim, p.At(p.R0, p.High));
            if (!p.Only)
            {
                Line(rim, p.At(p.R1, p.High - Slant));
                p.Arc(rim, p.R1, p.High - Slant, p.Cut);
            }
            Line(rim, p.At(p.R1 + Step, o1));
            p.Arc(rim, p.R1 + Step, o1, p.Low + Slant);
            Line(rim, p.At(p.R0, p.Low));
            p.Arc(inner, p.R0, p.High + .4, p.Low - .4);
            return (top, foot, rim, inner);
        }

        private static void Free((Trace a, Trace b, Trace c, Trace d) s)
        {
            s.a.Path.Dispose();
            s.b.Path.Dispose();
            s.c.Path.Dispose();
            s.d.Path.Dispose();
        }

        /// <summary>The box that holds the tab, with room around.</summary>
        private static (double, double, double, double) TabBox(Tab p, double pad)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            for (var i = 0; i <= 16; i++)
            {
                var a = Kit.Lerp(p.High - Slant - 2, p.Low + Slant + 2, i / 16.0);
                foreach (var d in new[] { p.R0, p.R1 + Step })
                {
                    var (x, y) = p.At(d, a);
                    x0 = Math.Min(x0, x);
                    y0 = Math.Min(y0, y);
                    x1 = Math.Max(x1, x);
                    y1 = Math.Max(y1, y);
                }
            }
            return (x0 - pad, y0 - pad, x1 + pad, y1 + pad);
        }

        /// <summary>The tab's still part (kept; it changes only when a light comes on or goes off): soft veil, lightly tinted glass, the off lights engraved, the bars' rails.</summary>
        private static void TabStill(Ctx g, LightInk o, Tab p)
        {
            var k = Kit.Lerp(.08, 1, Kit.Clamp(o.Shade));
            var s = Shapes(p);
            SKColor lower = Kit.Mix(Night, o.C2, .08), upper = Kit.Mix(Night, o.C1, .12), edge = Kit.Mix(Kit.Mix(o.C1, o.C2, .3), White, .45);
            // The veil: the tab's own shape, blurred; it ends soft all round, without a corner.
            g.Save();
            g.FilterBlur = 8 * g.PixelsPerUnit;
            g.FillStyle = Kit.Rgba(Night, .1 * k);
            if (!p.Only) g.Fill(s.top);
            g.Fill(s.foot);
            g.Restore();
            // The glass: deeper by the dial, lighter outwards (the outline of light closes the edge).
            void Body(Trace path, SKColor col, double outR, (double d, double a)[] stops)
            {
                var l = g.CreateRadialGradient(p.X, p.Y, p.R0, p.X, p.Y, outR);
                foreach (var (d, a) in stops) l.Add(Kit.Clamp((d - p.R0) / (outR - p.R0)), Kit.Rgba(col, a * k));
                g.FillStyle = l;
                g.Fill(path);
            }
            if (!p.Only) Body(s.top, upper, p.R1, new[] { (p.R0, .3), (p.R0 + 24, .24), (p.R1 - 8, .17), (p.R1, .12) });
            Body(s.foot, lower, p.R1 + Step, new[] { (p.R0, .26), (p.R1 - 6, .17), (p.R1 + Step, .11) });
            for (var i = 0; i < p.Lights.Length; i++)
            {
                var (name, on, shown) = p.Lights[i];
                if (!shown) continue;
                var (x, y) = p.Spot(i);
                if (on)
                {
                    // A lit light: the glass goes deeper behind it, to read over snow and bright day.
                    var l = g.CreateRadialGradient(x, y, 0, x, y, 38);
                    l.Add(0, Kit.Rgba(Night, .36 * k));
                    l.Add(.6, Kit.Rgba(Night, .14 * k));
                    l.Add(1, Kit.Rgba(Night, 0));
                    g.Save();
                    g.Clip(s.foot);
                    g.FillStyle = l;
                    g.FillRect(x - 38, y - 38, 76, 76);
                    g.Restore();
                }
                // An off light: only its name engraved in the glass, nearly gone (tinted: near-white would turn to dark letters on snow).
                else Sign(g, name, x, y, Tint(o, .5, .85), .02);
            }
            // The lights' border: one thread.
            if (!p.Only)
            {
                var (ax, ay) = p.At(p.R0 + 5, p.Cut);
                var (bx, by) = p.At(p.R1 - 1, p.Cut);
                g.BeginPath();
                g.MoveTo(ax, ay);
                g.LineTo(bx, by);
                g.LineWidth = .8;
                g.StrokeStyle = Kit.Rgba(edge, .2);
                g.Stroke();
            }
            // The bars' rail: a deep slot with a light thread on each side.
            for (var i = 0; i < p.Bars.Length; i++)
            {
                var r = p.BarR(i);
                var hue = p.Bars[i].colour ?? Blend(o.C1, o.C2, .4);
                g.BeginPath();
                p.Arc(g, r, p.B0, p.B1);
                g.LineWidth = p.BarW;
                g.StrokeStyle = Kit.Rgba(Kit.Mix(Night, hue, .12), .32 * k + .1);
                g.Stroke();
                foreach (var side in new[] { -1, 1 })
                {
                    g.BeginPath();
                    p.Arc(g, r + side * (p.BarW / 2 + .6), p.B0, p.B1);
                    g.LineWidth = .7;
                    g.StrokeStyle = Kit.Rgba(Kit.Mix(hue, White, .4), .1);
                    g.Stroke();
                }
            }
            Free(s);
        }

        /// <summary>The outline of light (kept; it changes colour at the shift cue only): a firm light thread outside and at the ends, a deep fine one inside.</summary>
        private static void TabWire(Ctx g, LightInk o, Tab p)
        {
            var s = Shapes(p);
            SKColor hue = p.Mood ?? Kit.Mix(o.C1, o.C2, .25), deep = p.Mood ?? Blend(o.C1, o.C2, .6);
            var (ax, ay) = p.At(p.R1, p.High);
            var (bx, by) = p.At(p.R1, p.Low);
            var l = Linear(g, ax, ay, bx, by, (0, hue, 1), (.5, deep, .78), (1, hue, .92));
            g.LineJoin = "miter";
            g.MiterLimit = 4;
            g.GlobalAlpha = p.Mood != null ? 1 : .8;
            g.LineWidth = 1.5;
            g.StrokeStyle = l;
            g.Stroke(s.rim);
            g.LineWidth = .7;
            g.StrokeStyle = Kit.Rgba(Kit.Mix(hue, White, .65), .6);
            g.Stroke(s.rim);
            g.LineWidth = 1;
            g.StrokeStyle = Kit.Rgba(deep, .3);
            g.Stroke(s.inner);
            g.GlobalAlpha = 1;
            Free(s);
        }

        private string TabKey(Tab p, LightInk o) =>
            string.Join("/", p.X, p.Y, p.R0, p.R1, p.Side, p.Shows, p.High, p.Low, p.Green, (uint)o.C1, (uint)o.C2, (uint)o.Hot, (uint)o.Ink, o.Shade.ToString(CultureInfo.InvariantCulture));

        private void TabBack(Ctx c, LightState t, LightInk o, Tab p)
        {
            c.Save();
            Settle(c, o, -1, 1);
            var (dx, dy) = Drift(c, o, -1, 1, t);
            var still = _kept.Get(c, g => TabStill(g, o, p), "tab", TabKey(p, o), p.On);
            var (x0, y0, x1, y1) = TabBox(p, 40);
            PutPart(c, still, x0, y0, x1, y1, dx, dy);
            c.Restore();
        }

        private void TabLight(Ctx c, LightInk o, Tab p)
        {
            var wire = _kept.Get(c, g => TabWire(g, o, p), "tabWire", TabKey(p, o), p.Mood is SKColor m ? (uint)m : 0u);
            var (x0, y0, x1, y1) = TabBox(p, 8);
            PutPart(c, wire, x0, y0, x1, y1);
            for (var i = 0; i < p.Bars.Length; i++)
            {
                var (v, col) = p.Bars[i];
                if (!(v >= .012)) continue;
                double r = p.BarR(i), w = p.BarW, e = Kit.Lerp(p.B0, p.B1, v);
                SKColor M(double k) => col is SKColor one ? Kit.Mix(one, Black, .3 * (1 - k)) : Kit.Mix(Blend(o.C1, o.C2, 1 - k), Black, .25 * (1 - k));
                var (ax, ay) = p.At(r, p.B0);
                var (bx, by) = p.At(r, e);
                var l = c.CreateLinearGradient(ax, ay, bx, by);
                foreach (var (q, k, a) in new[] { (0.0, 0.0, .75), (.55, 0.0, .95), (.9, .22, 1.0), (1.0, .5, 1.0) }) l.Add(q, Kit.Rgba(Kit.Mix(M(q * v), White, k), a));
                c.BeginPath();
                p.Arc(c, r, p.B0, e);
                c.LineWidth = w - 2;
                c.StrokeStyle = l;
                c.Stroke();
                c.BeginPath();
                p.Arc(c, r - w * .22, p.B0, e);
                c.LineWidth = w * .14;
                c.StrokeStyle = Kit.Rgba(Kit.Mix(M(v), White, .6), .5);
                c.Stroke();
                // The bright tip.
                c.BeginPath();
                p.Arc(c, r, e + .9 * Math.Min(1, v * 20), e);
                c.LineWidth = w - 2;
                c.StrokeStyle = Kit.Mix(M(v), White, .85);
                c.Stroke();
            }
        }

        private static void TabFront(Ctx c, LightInk o, Tab p)
        {
            if (!p.Only && !p.Pedals)
            {
                var h = Math.Min(22, 50 / Span(p.Value, 1));
                var (vx, vy) = p.At(p.Rm - 2, p.Cut - 8);
                Digits(c, p.Value, vx, vy, h, Tint(o, .2, .85), .11);
                var (ux, uy) = p.At(p.Rm - 2, p.Cut - 3.2);
                Write(c, p.Unit, ux, uy, 21 * o.TextScale, Tint(o, .3, .5), alpha: .7, max: 54);
            }
            for (var i = 0; i < p.Lights.Length; i++)
            {
                var (name, on, shown) = p.Lights[i];
                if (!on || !shown) continue;
                var (x, y) = p.Spot(i);
                var col = name == "P" ? o.Hot : Alert;
                RoundGlow(c, x, y, 30, col, .22);
                Sign(c, name, x, y, Kit.Mix(col, White, .22), 1);
            }
        }

        /// <summary>An assist's name, or the handbrake's sign.</summary>
        private static void Sign(Ctx c, string n, double x, double y, SKColor col, double a)
        {
            if (n != "P")
            {
                Write(c, n, x, y, 22, col, 600, a, 54);
                return;
            }
            c.Save();
            c.Translate(x, y);
            c.Scale(.8, .8);
            c.StrokeStyle = Kit.Rgba(col, a);
            c.LineWidth = 2.4;
            c.BeginPath();
            c.Arc(0, 0, 11.5, 0, Kit.Tau);
            foreach (var s in new[] { 0, Math.PI })
            {
                c.MoveTo(Math.Cos(s - .85) * 18, Math.Sin(s - .85) * 18);
                c.Arc(0, 0, 18, s - .85, s + .85);
            }
            c.Stroke();
            c.LineJoin = "miter";
            c.BeginPath();
            c.MoveTo(-3, 7);
            c.LineTo(-3, -5.5);
            c.LineTo(4, -5.5);
            c.LineTo(4, 1.5);
            c.LineTo(-3, 1.5);
            c.Stroke();
            c.Restore();
        }

        /// <summary>The piece of the player's choice in the top corner, above the tab; with one, the tab starts a little lower for it to grow.</summary>
        private const double NookW = 240, NookH = 128, NookY = 2, NookSide = 8, NookHigh = -24;

        // ---- The picture ----

        public override void Draw(LightLayer layer, Ctx c, LightState state, LightInk o)
        {
            var t = Sound(state);
            var max = t.MaxRpm;
            var x = o.Mirror ? Wd - Cx0 : Cx0;
            double At(double share) => Kit.Lerp(A0, A1, share);
            double now = t.Rpm / max, an = At(now), red = At(t.Red / max);
            var tb = TurbineOf(o);
            var list = Cells(max, tb.Step);
            var key = string.Join("/", x, o.Yaw, (uint)o.C1, (uint)o.C2, (uint)o.Hot, (uint)o.Ink, max, t.Red, o.Shade, o.D3, o["turbina"]);
            var full = t.ShiftNow;
            var flash = full && o["troca"] != "fixo" && Math.Floor(t.Time * 8) % 2 == 0;
            var cue = flash ? Cream : o.Hot;
            var here = full || t.Rpm >= t.Red ? o.Hot : Tone(now, o);
            Layer Ring(Mood mood) => _kept.Get(c, g => Hoop(g, x, t, o, list, red, mood), "ring", mood, key);
            var nook = o["canto"];
            var hasNook = nook != "vazio" && LightPiece.Of(nook) != null;
            var p = Plan(t, o, x, Cy, R, o.Mirror ? 1 : -1, o["aba"], o["barra"] == "verde", o.Mirror ? 20 : 12, hasNook ? NookHigh : -28, full ? cue : (SKColor?)null);

            if (layer == LightLayer.Back)
            {
                c.Save();
                Settle(c, o, -1, .75);
                if (full) Mist(c, x, o, A1 + End, .85, o.Hot, key);
                else if (now > .01) Mist(c, x, o, an, tb.Mist, null, key);
                // All that does not change in one layer: glass, fan and rim unlit (the tab has its own, held in the light's plane).
                Put(c, _kept.Get(c, g =>
                {
                    Glass(g, x, o);
                    Fan(g, x, t, o, list, false);
                    NestFill(g, x, Blend(o.C1, o.C2, .3), .2);
                    if (o.D3) Relief(g, x, o);
                    else Hoop(g, x, t, o, list, red, Mood.Off);
                }, "back", key));
                // The cells the revs have passed, at once; the one of now lightens bit by bit.
                if (tb.Lit > 0)
                {
                    var lit = _kept.Get(c, g => Fan(g, x, t, o, list, true), "cells", key);
                    var n = full ? list.Length : Array.FindIndex(list, q => q.B > an);
                    if (n < 0) n = list.Length;
                    if (n > 0) Band(c, x, Core - 2, Rg + 2, list[0].A - .01, list[n - 1].B, lit);
                    if (n < list.Length && an > list[n].A)
                    {
                        c.GlobalAlpha = Kit.Clamp((an - list[n].A) / (list[n].B - list[n].A) * Smooth(t.Rpm, 0, 100));
                        Band(c, x, Core - 2, Rg + 2, list[n].A, list[n].B, lit);
                        c.GlobalAlpha = 1;
                    }
                }
                if (full) NestFill(c, x, o.Hot, .85);
                c.Restore();
                TabBack(c, t, o, p);
                return;
            }

            if (layer == LightLayer.Light)
            {
                // In 3D the unlit rim moves with the lit one.
                if (o.D3) Put(c, Ring(Mood.Off));
                if (full) Put(c, Ring(flash ? Mood.Cream : Mood.Red));
                else if (now > .002)
                {
                    Band(c, x, Rt - 2, R + 2, A0 - End - .01, an, Ring(Mood.On));
                    // The rim warms as it reaches the needle.
                    var tail = Math.Min(.6, an - A0 + End);
                    var warmTo = Kit.Mix(here, Kit.Mix(o.C1, White, .8), .8);
                    c.BeginPath();
                    c.Arc(x, Cy, R - RingW / 2, an - tail, an);
                    c.LineWidth = RingW;
                    c.StrokeStyle = Around(c, x, Cy, an - tail, an, v => Kit.Rgba(warmTo, .85 * v * v), 8);
                    c.Stroke();
                }
                // A thread of light marks the red zone outside: it thickens and lights as the shift comes.
                var near = full ? 1 : Smooth(t.Shift);
                c.BeginPath();
                c.Arc(x, Cy, R + 6, full ? A0 - End : red, A1 + End);
                c.LineWidth = full ? 2.6 : Kit.Lerp(1.6, 3, near);
                c.StrokeStyle = full ? cue : Kit.Rgba(Kit.Mix(o.Hot, White, .25 * near), Kit.Lerp(.55, 1, near));
                c.Stroke();
                // The needle: a short sharp blade, from outside the rim to before the numbers.
                double cs = Math.Cos(an), sn = Math.Sin(an);
                (double, double) Q(double r, double w) => (x + cs * r - sn * w, Cy + sn * r + cs * w);
                const double tip = NumR + 25;
                var (lx0, ly0) = Q(R + 9, 0);
                var (lx1, ly1) = Q(tip, 0);
                var l = Linear(c, lx0, ly0, lx1, ly1, (0, White, 1), (.4, Kit.Mix(here, White, .7), 1), (1, Kit.Mix(here, White, .3), .8));
                var (gx, gy) = Q(R - 12, 0);
                RoundGlow(c, gx, gy, 52, Kit.Mix(here, White, .15), .5);
                c.FillStyle = l;
                c.BeginPath();
                var first = true;
                foreach (var (qx, qy) in new[] { Q(R + 10, 6), Q(tip, 1.6), Q(tip, -1.6), Q(R + 10, -6) })
                {
                    if (first) c.MoveTo(qx, qy);
                    else c.LineTo(qx, qy);
                    first = false;
                }
                c.Fill();
                var m = full ? cue : Kit.Mix(Kit.Mix(o.C1, o.C2, .12), o.Hot, near);
                var e = c.CreateLinearGradient(0, Top, 0, Cy + Math.Cos(Lean) * Foot);
                foreach (var (q, a) in new[] { (0, 1), (.25, .8), (1, 0) }) e.Add(q, Kit.Rgba(m, a));
                Nest(c, x);
                c.LineWidth = 2.4 + near;
                c.LineJoin = "miter";
                c.StrokeStyle = e;
                c.Stroke();
                TabLight(c, o, p);
                return;
            }

            c.Save();
            Settle(c, o, 1, .5, t);
            var count = Kit.Thousands(t);
            for (var n = 0; n < count; n++)
            {
                var r = n * 1000.0;
                if (r > max) continue;
                var near = Kit.Clamp(1.4 - Math.Abs(r - t.Rpm) / 1000);
                var a = At(r / max);
                Digits(c, n.ToString(CultureInfo.InvariantCulture), x + Math.Cos(a) * NumR, Cy + Math.Sin(a) * NumR, 27,
                    r >= t.Red ? Kit.Mix(o.Hot, White, .12) : Kit.Mix(Tint(o, r / max, .76), o.Ink, near), .125);
            }
            // Just before it gains a figure the number slides to its new place: it never jumps.
            var kmh = Kit.Clamp(t.Speed * o.Unit, 0, 999);
            var figures = Int(kmh);
            const double tall = 92;
            var ten = Math.Pow(10, figures.Length);
            var push = figures.Length < 3 ? Smooth(kmh, ten - 1.1, ten - .5) / 2 * tall * (Wide + Track) : 0;
            Digits(c, figures, x, Cy - 28, tall, o.Ink, .105, push);
            Write(c, o.UnitName, x, Cy + 53, 30 * o.TextScale, Tint(o, .3, .5), max: 140);
            var gear = GearText(t.Gear);
            Digits(c, gear, x, Cy + 166, gear.Length > 1 ? 70 : 100, full ? Cream : o.Ink, .12);
            if (Kit.ShowsGhost(t, o)) Ghost(c, t, t.Marks!, o, x);
            c.Restore();
            c.Save();
            Settle(c, o, 1, 1, t);
            TabFront(c, o, p);
            if (hasNook) Kit.Piece(c, nook, o.Mirror ? Wd - NookSide - NookW : NookSide, NookY, NookW, NookH, t, o.With(Face), "s9");
            c.Restore();
        }

        /// <summary>The ghost's marks, as on the other speedometers: a tip outside the rim at its revs, its gear on a tag by ours and its speed by the unit.</summary>
        private static void Ghost(Ctx c, LightState t, LightGhostMarks g, LightInk o, double x)
        {
            var a = Kit.Lerp(A0, A1, Kit.Clamp(g.Rpm / t.MaxRpm));
            Kit.GhostTip(c, x + Math.Cos(a) * (R + 12), Cy + Math.Sin(a) * (R + 12), -Math.Cos(a), -Math.Sin(a), 15, o);
            Kit.GhostGear(c, g.Gear, x + 82, Cy + 150, 26, o);
            Kit.GhostText(c, Int(Kit.Clamp(g.Speed * o.Unit, 0, 999)), x + 70, Cy + 53, 26, o, "left", Face);
        }
    }
}
