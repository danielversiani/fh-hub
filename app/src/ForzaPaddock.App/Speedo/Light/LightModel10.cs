using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.Craft;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Light speedometer 10, "Hexágono aberto" (the owner's round 4, 2026-12-21): four bars of light folded round three
    /// fields. On top the shift light, coming from both ends to the middle, with the rev counter running inside it from left to
    /// right; below, the power (or brake and throttle, or boost) filling from the ends to the middle, with its scale inside.
    /// </summary>
    internal sealed class OpenHexagonModel : LightModel
    {
        private const double Wd = 1200, Ht = 470, Cx = Wd / 2, Cy = 236, Skew = .2;
        /// <summary>Half the width, half the sides' opening, where the line folds, half the height, the fold's radius.</summary>
        private const double Hx = 530, G = 31, Tx = 372, Ty = 168, Rc = 84;
        /// <summary>The bars' width, their thin start, from the bar to the scale, from the scale to the numbers, the half gaps.</summary>
        private const double Bw = 10, Taper = 60, In = 27, Num = 35, GapT = 112, GapB = 116;
        private const double Axis = Cy - 5, UnitY = Cy + 70, GapY = Cy + Ty - 6;
        private const string Face = "Orbitron";
        /// <summary>41°: the panel's angle; the bars' ends, the brackets and the tags use the same.</summary>
        private static readonly double Diag = Math.Atan2(Ty - G, Hx - Tx), Lean = Bw / Math.Tan(Diag);
        private static readonly double[] Sides = { Cx - 312, Cx + 312 };
        private static readonly SKColor Night = Kit.Hex("#090b14"), Alert = Kit.Hex("#ffb02e");

        public override int Id => 10;
        public override string Name => Kit.Say("Hexágono aberto", "Open hexagon");
        public override double W => Wd;
        public override double H => Ht;
        public override (double x, double y, double w) Place => (.5, .64, .32);
        public override double Yaw => 0;
        public override (double light, double front) Bloom => (.46, .3);
        public override string C1 => "#ff7426";
        public override string C2 => "#2ba9ff";
        public override string Hot => "#ff2438";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("esquerda", "Lado esquerdo", "Left side", "marcha"),
            new LightChoice("centro", "Centro", "Middle", "velocidade"),
            new LightChoice("direita", "Lado direito", "Right side", "delta"),
            new LightChoice("baixo", "Barras de baixo", "Lower bars", "potencia",
                ("potencia", "Potência", "Power"), ("pedais", "Freio e acelerador", "Brake and throttle"),
                ("turbo", "Turbo (sem turbo: potência)", "Boost (no turbo: power)"), ("nada", "Nada", "Nothing")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Blinking"), ("fixo", "Aceso, sem piscar", "Lit, no blinking")),
            new LightChoice("raios", "Raios de luz", "Light rays", "nada",
                ("nada", "Nada", "None"), ("parados", "Parados", "Still"), ("correm", "Correm com a velocidade", "Running with the speed")),
            new LightChoice("numeros", "Números", "Numbers", "todos",
                ("todos", "Todos", "All"), ("perto", "Só perto do giro", "Only near the revs"), ("nenhum", "Nenhum", "None")),
        };

        private readonly Kept _kept = new Kept(24);

        // ---- Colour: each of the player's colours becomes a family; deep by the ends, lively in the body, pale at the hot point ----

        private sealed class Fam
        {
            public SKColor Main, Deep, Pale, Rim, Glass;
        }

        private readonly Dictionary<(uint, uint), Fam> _fams = new Dictionary<(uint, uint), Fam>();

        private Fam FamOf(SKColor col, SKColor other)
        {
            if (_fams.TryGetValue(((uint)col, (uint)other), out var f)) return f;
            var light = Lum(col) > .72;
            f = new Fam
            {
                Main = light ? Kit.Mix(col, Kit.Hex("#8d98ad"), .3) : col, Deep = Kit.Mix(col, Night, light ? .6 : .44),
                Pale = Kit.Mix(Kit.Mix(col, other, .1), White, light ? .25 : .6), Rim = Kit.Mix(col, White, .35), Glass = Kit.Mix(col, Night, light ? .68 : .5),
            };
            if (_fams.Count > 16) _fams.Clear();
            _fams[((uint)col, (uint)other)] = f;
            return f;
        }

        private static SKColor Pale(LightInk o, double k = .6) => Kit.Mix(o.C1, o.Ink, k);
        private static SKColor Cool(LightInk o, double k = .66) => Kit.Mix(o.C2, o.Ink, k);

        // ---- Paths: the top (up 1) or bottom (up -1) half hexagon, from the left end to the right one, "inset" inwards ----

        private struct Pt
        {
            public double X, Y, Nx, Ny, Tx, Ty;
        }

        private sealed class Lane
        {
            private readonly double[] _x, _y, _nx, _ny, _s;
            public readonly double L, Up;
            public readonly Func<double, Pt>[] Sides;

            public Lane(double up, double inset)
            {
                Up = up;
                double a = Diag, l = Math.Sqrt((Hx - Tx) * (Hx - Tx) + (Ty - G) * (Ty - G)), tan = Rc * Math.Tan(a / 2), px = -Tx + tan;
                var half = new List<double[]>();
                void Add(double x, double y, double nx, double ny) => half.Add(new[] { x - nx * inset, y - ny * inset, nx, ny });
                for (var i = 0; i <= 20; i++)
                {
                    var u = (l - tan) * i / 20;
                    Add(-Hx + Math.Cos(a) * u, -G - Math.Sin(a) * u, -Math.Sin(a), -Math.Cos(a));
                }
                for (var i = 1; i <= 24; i++)
                {
                    var q = a * (1 - i / 24.0);
                    Add(px - Math.Sin(q) * Rc, Rc - Ty - Math.Cos(q) * Rc, -Math.Sin(q), -Math.Cos(q));
                }
                for (var i = 1; i <= 20; i++) Add(px * (1 - i / 20.0), -Ty, 0, -1);
                var all = new List<double[]>(half);
                for (var i = half.Count - 2; i >= 0; i--) all.Add(new[] { -half[i][0], half[i][1], -half[i][2], half[i][3] });
                var n = all.Count;
                _x = new double[n];
                _y = new double[n];
                _nx = new double[n];
                _ny = new double[n];
                _s = new double[n];
                for (var i = 0; i < n; i++)
                {
                    _x[i] = all[i][0];
                    _y[i] = all[i][1];
                    _nx[i] = all[i][2];
                    _ny[i] = all[i][3];
                    if (i > 0) _s[i] = _s[i - 1] + Math.Sqrt(Math.Pow(_x[i] - _x[i - 1], 2) + Math.Pow(_y[i] - _y[i - 1], 2));
                }
                L = _s[n - 1];
                Sides = new Func<double, Pt>[] { At, Flip };
            }

            public Pt At(double s)
            {
                s = Kit.Clamp(s, 0, L);
                int lo = 1, hi = _s.Length - 1;
                while (lo < hi)
                {
                    var mid = (lo + hi) / 2;
                    if (_s[mid] < s) lo = mid + 1;
                    else hi = mid;
                }
                var i = lo;
                var f = (s - _s[i - 1]) / Math.Max(1e-9, _s[i] - _s[i - 1]);
                double V(double[] arr) => Kit.Lerp(arr[i - 1], arr[i], f);
                return new Pt { X = Cx + V(_x), Y = Cy + Up * V(_y), Nx = V(_nx), Ny = Up * V(_ny) };
            }

            private Pt Flip(double s)
            {
                var p = At(s);
                p.X = Wd - p.X;
                p.Nx = -p.Nx;
                return p;
            }
        }

        private static readonly Lane Top = new Lane(1, 0), Low = new Lane(-1, 0), Rev = new Lane(1, In);
        private static readonly double Half = Top.L / 2, EndT = Half - GapT, EndB = Half - GapB;

        private static Pt Frame(Func<double, Pt> at, double s)
        {
            Pt p = at(s), a = at(s - 1), b = at(s + 1);
            var l = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            if (!(l > 0)) l = 1;
            p.Tx = (b.X - a.X) / l;
            p.Ty = (b.Y - a.Y) / l;
            return p;
        }

        /// <summary>The bar's width: born thin at the outer end and even to its end.</summary>
        private static double WBar(double s) => .8 + (Bw - .8) * Smooth(s, 0, Taper);

        /// <summary>A ribbon w(s) wide along the path, moved "off" outwards; its end cut at the panel's angle.</summary>
        private static Trace Band(Func<double, Pt> at, double s0, double s1, Func<double, double> w, double lean = 0, double off = 0, int n = 48)
        {
            var a = new List<(double, double)>(n + 1);
            var b = new List<(double, double)>(n + 1);
            for (var i = 0; i <= n; i++)
            {
                double f = i / (double)n, sa = s0 + (s1 + lean / 2 - s0) * f, sb = s0 + (s1 - lean / 2 - s0) * f;
                Pt p = at(sa), q = at(sb);
                double ha = w(sa) / 2, hb = w(sb) / 2;
                a.Add((p.X + p.Nx * (ha + off), p.Y + p.Ny * (ha + off)));
                b.Add((q.X - q.Nx * (hb - off), q.Y - q.Ny * (hb - off)));
            }
            var path = new Trace();
            var first = true;
            foreach (var (x, y) in a.Concat(Enumerable.Reverse(b)))
            {
                if (first) path.MoveTo(x, y);
                else path.LineTo(x, y);
                first = false;
            }
            path.ClosePath();
            return path;
        }

        private static void FillBand(Ctx c, Trace t)
        {
            c.Fill(t);
            t.Path.Dispose();
        }

        private static Gradient Across(Ctx c, double x0, double x1, params (double p, SKColor colour, double a)[] stops)
        {
            if (Math.Abs(x1 - x0) < .5) x1 = x0 + .5;
            return Linear(c, x0, 0, x1, 0, stops);
        }

        /// <summary>Clips to what comes before s on the path: a half plane whose edge leans like the bars' ends.</summary>
        private static void UpTo(Ctx c, Func<double, Pt> at, double s, double lean)
        {
            var p = Frame(at, s);
            double k = lean / Bw, dx = p.Nx + p.Tx * k, dy = p.Ny + p.Ty * k;
            const double F = 4000;
            c.BeginPath();
            c.MoveTo(p.X + dx * F, p.Y + dy * F);
            c.LineTo(p.X - dx * F, p.Y - dy * F);
            c.LineTo(p.X - dx * F - p.Tx * F, p.Y - dy * F - p.Ty * F);
            c.LineTo(p.X + dx * F - p.Tx * F, p.Y + dy * F - p.Ty * F);
            c.ClosePath();
            c.Clip();
        }

        /// <summary>What is soft: drawn blurred, once, into a kept picture.</summary>
        private static void Soft(Ctx c, double blur, Action<Ctx> draw)
        {
            c.Save();
            c.FilterBlur = blur * c.PixelsPerUnit;
            draw(c);
            c.Restore();
        }

        private static void GlowAt(Ctx c, double x, double y, double rx, double ry, SKColor col, double a) => Glow(c, x, y, rx, ry, col, a, 1.4, 10);

        // ---- The bars of light ----

        /// <summary>Thin slanted scratches that give the texture of engraved glass.</summary>
        private static void Ribs(Ctx g, Func<double, Pt> at, double end, double a)
        {
            g.Save();
            g.Composite = "destination-out";
            g.StrokeStyle = Kit.Rgba(Black, a);
            g.LineWidth = 1.3;
            g.BeginPath();
            for (double s = 10; s < end - 4; s += 6.5)
            {
                var p = Frame(at, s);
                double k = Lean / Bw, dx = p.Nx + p.Tx * k, dy = p.Ny + p.Ty * k, h = Bw * .62;
                g.MoveTo(p.X - dx * h, p.Y - dy * h);
                g.LineTo(p.X + dx * h, p.Y + dy * h);
            }
            g.Stroke();
            g.Restore();
        }

        /// <summary>Off: a channel of tinted glass, its outer thread catching a little light.</summary>
        private static void OffBar(Ctx g, Lane lane, int side, double end, Fam f)
        {
            var at = lane.Sides[side];
            double x0 = at(0).X, x1 = at(end).X;
            double Edge(double s) => Smooth(s, Taper * .3, Taper);
            g.FillStyle = Across(g, x0, x1, (0, f.Glass, 0), (.08, f.Glass, .4), (1, f.Glass, .52));
            FillBand(g, Band(at, 0, end, WBar, Lean));
            g.FillStyle = Across(g, x0, x1, (0, f.Rim, 0), (.1, f.Rim, .34), (1, f.Rim, .42));
            FillBand(g, Band(at, 0, end, s => 1.1 * Edge(s), Lean, Bw / 2 - .55));
            g.FillStyle = Across(g, x0, x1, (0, f.Rim, 0), (.1, f.Rim, .14), (1, f.Rim, .2));
            FillBand(g, Band(at, 0, end, s => .9 * Edge(s), Lean, .45 - Bw / 2));
            Ribs(g, at, end, .14);
        }

        /// <summary>Lit: a full body from the deep tone at the end to the lively light one at the middle, a pale core and a short mist.</summary>
        private static void LitBar(Ctx g, Lane lane, int side, double end, Fam f)
        {
            var at = lane.Sides[side];
            double x0 = at(0).X, x1 = at(end).X;
            g.FillStyle = Across(g, x0, x1, (0, f.Deep, 0), (.05, f.Deep, .9), (.35, f.Main, 1), (.8, Kit.Mix(f.Main, f.Pale, .22), 1), (1, Kit.Mix(f.Main, f.Pale, .36), 1));
            FillBand(g, Band(at, 0, end, WBar, Lean));
            g.FillStyle = Across(g, x0, x1, (0, f.Pale, 0), (.15, f.Pale, .5), (1, f.Pale, .95));
            FillBand(g, Band(at, 0, end, s => WBar(s) * .3, Lean * .3, -Bw * .14));
            g.FillStyle = Across(g, x0, x1, (0, f.Rim, 0), (.2, f.Rim, .55), (1, Kit.Mix(f.Rim, White, .4), .8));
            FillBand(g, Band(at, 0, end, s => 1.1 * Smooth(s, Taper * .3, Taper), Lean, Bw / 2 - .55));
            g.Save();
            g.Composite = "destination-over";
            Soft(g, 16, q =>
            {
                q.FillStyle = Across(q, x0, x1, (0, f.Main, 0), (.3, f.Main, .28), (1, f.Main, .42));
                FillBand(q, Band(at, 0, end, s => WBar(s) * 3.4, Lean));
            });
            g.Restore();
        }

        /// <summary>The lit end: it lightens to nearly white and ends in a sharp cut, with a small glow round it.</summary>
        private static void Head(Ctx c, Lane lane, int side, double s, Fam f, double a = 1)
        {
            if (s < 3) return;
            var at = lane.Sides[side];
            var b = Math.Max(0, s - 64);
            Pt p = at(s), q = at(b);
            var g = c.CreateLinearGradient(q.X, q.Y, p.X, p.Y);
            g.Add(0, Kit.Rgba(f.Pale, 0));
            g.Add(.7, Kit.Rgba(f.Pale, .45 * a));
            g.Add(.93, Kit.Rgba(Kit.Mix(f.Pale, White, .55), .95 * a));
            g.Add(1, Kit.Rgba(White, a));
            GlowAt(c, p.X, p.Y, 36, 36, f.Main, .5 * a);
            c.FillStyle = g;
            FillBand(c, Band(at, b, s, u => WBar(u) * .9, Lean, 0, 12));
            c.Save();
            c.GlobalAlpha = Kit.Clamp(a);
            c.FillStyle = Kit.Mix(f.Pale, White, .75);
            FillBand(c, Band(at, Math.Max(0, s - 6), s, u => WBar(u) + .6, Lean, 0, 2));
            c.Restore();
        }

        /// <summary>The shift light joined: one bar from end to end, with a wide mist.</summary>
        private static void JoinBar(Ctx g, SKColor main, SKColor pale)
        {
            double W2(double s) => .8 + (Bw + 1) * Smooth(Math.Min(s, 2 * Half - s), 0, Taper);
            double x0 = Top.At(0).X, x1 = Top.At(2 * Half).X;
            Gradient Ends(SKColor col, double a) => Across(g, x0, x1, (0, col, 0), (.06, col, a), (.94, col, a), (1, col, 0));
            Soft(g, 22, q =>
            {
                q.FillStyle = Across(q, x0, x1, (0, main, 0), (.12, main, .5), (.88, main, .5), (1, main, 0));
                FillBand(q, Band(Top.At, 0, 2 * Half, s => W2(s) * 4.4));
            });
            g.FillStyle = Ends(main, 1);
            FillBand(g, Band(Top.At, 0, 2 * Half, W2));
            g.FillStyle = Ends(pale, .95);
            FillBand(g, Band(Top.At, 0, 2 * Half, s => W2(s) * .34, 0, -Bw * .12));
            Ribs(g, Top.At, 2 * Half, .18);
        }

        // ---- Glass: dark and soft, in the hexagon's shape, not past the ends; warm on top, cool below ----

        private static void Hexa(Ctx c, double d)
        {
            c.BeginPath();
            foreach (var (x, y) in new[] { (-Hx + 26 - d * .1, 0.0), (-Tx - d * .5, -Ty - d * .8), (Tx + d * .5, -Ty - d * .8), (Hx - 26 + d * .1, 0.0), (Tx + d * .5, Ty + d * .8), (-Tx - d * .5, Ty + d * .8) })
                c.LineTo(Cx + x, Cy + y);
            c.ClosePath();
        }

        private static void GlassOf(Ctx c, LightInk o, bool low)
        {
            var k = Kit.Lerp(.24, 1, Kit.Clamp(o.Shade));
            const int n = 22;
            // The shape's softness is built in alpha only and coloured once: 22 thin coloured coats would band.
            using (var s = new Layer(c.Target.Width, c.Target.Height))
            {
                var g = s.C;
                g.SetTransform(c.GetTransform());
                g.FillStyle = Black;
                g.GlobalAlpha = 1 - Math.Pow(1 - .76 * k, 1.0 / n);
                for (var i = 0; i < n; i++)
                {
                    Hexa(g, Kit.Lerp(-70, 30, Math.Acos(1 - 2 * (i + .5) / n) / Math.PI));
                    g.Fill();
                }
                g.GlobalAlpha = 1;
                g.Composite = "source-in";
                var v = g.CreateLinearGradient(0, Cy - Ty, 0, Cy + Ty);
                v.Add(0, Kit.Mix(Night, o.C1, .18));
                v.Add(.45, Kit.Mix(Night, Kit.Mix(o.C1, o.C2, .6), .03));
                v.Add(1, Kit.Mix(Night, o.C2, .2));
                g.FillStyle = v;
                g.FillRect(0, 0, Wd, Ht);
                g.Composite = "source-over";
                // The speed in the lower gap: the glass comes down a little for the unit.
                if (low) GlowAt(g, Cx, Ht - 40, 190, 52, Kit.Mix(Night, o.C2, .2), .82 * k);
                c.Save();
                c.FilterBlur = 18 * c.PixelsPerUnit;
                Put(c, s);
                c.Restore();
            }
        }

        /// <summary>3D only: a thread of glass outside the top and bottom bars, light up on the left; it goes before the ends.</summary>
        private static void PaneOf(Ctx c, LightInk o)
        {
            foreach (var lane in new[] { Top, Low })
                for (var side = 0; side < 2; side++)
                {
                    var at = lane.Sides[side];
                    double x0 = at(0).X, x1 = at(Half - 20).X, a = (lane.Up > 0 ? .5 : .26) * (side == 1 ? .7 : 1);
                    var tint = Kit.Mix(White, lane.Up > 0 ? o.C1 : o.C2, .3);
                    c.FillStyle = Across(c, x0, x1, (0, tint, 0), (.2, tint, a * .5), (.5, tint, a), (1, tint, a * .2));
                    FillBand(c, Band(at, Taper * .8, Half - 20, _ => 1.3, 0, Bw / 2 + 8));
                }
        }

        // ---- Rays (an option): they leave the middle like speed ----

        private struct Ray
        {
            public double A, R0, R1, W, K;
        }

        private static double Rnd(int i, int k)
        {
            var x = Math.Sin(i * 91.7 + k * 37.3) * 4375.5;
            return x - Math.Floor(x);
        }

        private static readonly Ray[] Rays = MakeRays();

        private static Ray[] MakeRays()
        {
            var table = new[] { (4.2, 400.0, 596.0, 2.4, .85), (9.5, 396, 570, 5, .45), (19, 215, 470, 3, .75), (24, 260, 520, 11, .34), (33, 185, 400, 2.2, .9), (41, 170, 350, 8, .36), (52, 165, 290, 2, .6) };
            var list = new List<Ray>();
            for (var i = 0; i < table.Length; i++)
            {
                var (a, r0, r1, w, k) = table[i];
                for (var q = 0; q < 4; q++)
                {
                    bool up = q < 2;
                    double j = 1 + .1 * (Rnd(i, q) - .5), b = a * (1 + .22 * (Rnd(i, q + 7) - .5)) * Rad;
                    list.Add(new Ray
                    {
                        A = q % 2 == 1 ? Math.PI + (up ? b : -b) : up ? -b : b, R0 = r0 * j, R1 = Math.Min(570, r1 * (2 - j)), W = w,
                        K = k * (up ? .7 : 1) * (.7 + .6 * Rnd(i, q + 3)),
                    });
                }
            }
            return list.ToArray();
        }

        private static void RayAt(Ctx c, double a, double r0, double r1, double w, Gradient style, double alpha)
        {
            double cs = Math.Cos(a), sn = Math.Sin(a), l = r1 - r0;
            if (!(l > 0) || alpha <= .004) return;
            c.Save();
            c.Transform(cs * l, sn * l, -sn, cs, Cx + cs * r0, Axis + sn * r0);
            c.GlobalAlpha = Kit.Clamp(alpha);
            c.FillStyle = style;
            c.BeginPath();
            c.MoveTo(0, 0);
            c.LineTo(1, -w);
            c.LineTo(1, w);
            c.ClosePath();
            c.Fill();
            c.Restore();
        }

        private static Gradient Trail(Ctx c, SKColor col, double peak) =>
            Across(c, 0, 1, (0, Kit.Mix(col, White, .8), 0), (peak * .4, Kit.Mix(col, White, .65), .45), (peak, Kit.Mix(col, White, .5), 1), (Kit.Lerp(peak, 1, .6), col, .3), (1, col, 0));

        private double _road, _roadAt;

        private void Rush(Ctx c, LightState t, LightInk o)
        {
            var force = Smooth(t.Speed, 15, 170);
            if (force <= 0) return;
            var ink = new[] { Trail(c, o.C1, .8), Trail(c, o.C2, .8) };
            for (var i = 0; i < Rays.Length; i++)
            {
                var q = Rays[i];
                if (q.W > 3) continue;
                double p = (_road / 60 + i * .381) % 1, l = Kit.Lerp(.12, .5, p), r = Kit.Lerp(0, 1 - l, Math.Pow(p, 1.4));
                double At(double u) => Kit.Lerp(q.R0, q.R1, u);
                RayAt(c, q.A, At(r), At(r + l), q.W * .6, ink[Math.Sin(q.A) < 0 ? 0 : 1], .6 * q.K * force * Math.Sin(Math.PI * p));
            }
        }

        // ---- The rev counter: slanted chips inside the top bar. The red band has its own step and starts right at the red line ----

        private struct Cell
        {
            public double A, B, W;
            public bool Hot;
            public Pt P;
        }

        private (double max, double red, Cell[] list) _cells = (0, 0, new Cell[0]);

        private Cell[] Cells(LightState t)
        {
            if (_cells.max == t.MaxRpm && _cells.red == t.Red) return _cells.list;
            double m = t.MaxRpm, step = m / 64;
            int nc = Math.Max(1, (int)Kit.Round(t.Red / step)), nh = t.Red < m ? Math.Max(3, (int)Kit.Round((m - t.Red) / step)) : 0;
            var list = new Cell[nc + nh];
            for (var i = 0; i < list.Length; i++)
            {
                var hot = i >= nc;
                double Q(int j) => hot ? t.Red + (m - t.Red) * (j - nc) / nh : t.Red * j / nc;
                double a = Q(i) / m, b = Q(i + 1) / m;
                list[i] = new Cell { A = a, B = b, Hot = hot, W = (b - a) * Rev.L, P = Rev.At((a + b) / 2 * Rev.L) };
            }
            _cells = (m, t.Red, list);
            return list;
        }

        /// <summary>A small slab on the path (w along, h across), slanted like the figures.</summary>
        private static void Chip(Ctx c, Pt q, double w, double h, SKColor style, double lean = .36)
        {
            double tx = -q.Ny, ty = q.Nx, x = q.X, y = q.Y;
            (double, double) P(double u, double v) => (x + tx * (u + v * lean) + q.Nx * v, y + ty * (u + v * lean) + q.Ny * v);
            c.FillStyle = style;
            c.BeginPath();
            var (ax, ay) = P(-w / 2, -h / 2);
            var (bx, by) = P(w / 2, -h / 2);
            var (cx, cy) = P(w / 2, h / 2);
            var (dx, dy) = P(-w / 2, h / 2);
            c.MoveTo(ax, ay);
            c.LineTo(bx, by);
            c.LineTo(cx, cy);
            c.LineTo(dx, dy);
            c.ClosePath();
            c.Fill();
        }

        /// <summary>Off: short glass strokes; the red band a little bigger and brighter, so where it starts always shows.</summary>
        private void RevOff(Ctx g, LightState t, LightInk o)
        {
            var f = FamOf(o.C1, o.C2);
            foreach (var q in Cells(t))
                if (q.Hot) Chip(g, q.P, q.W * .4, 7, Kit.Rgba(Kit.Mix(o.Hot, White, .08), .55));
                else Chip(g, q.P, q.W * .34, 3.6, Kit.Rgba(f.Rim, .3));
        }

        /// <summary>Lit: from c1's deep tone at the start to the pale one by the red band, with a soft light behind.</summary>
        private void RevOn(Ctx g, LightState t, LightInk o)
        {
            var f = FamOf(o.C1, o.C2);
            var red = t.Red / t.MaxRpm;
            double x0 = Rev.At(0).X, x1 = Rev.At(Rev.L).X, xr = (Rev.At(red * Rev.L).X - x0) / (x1 - x0);
            Soft(g, 12, q =>
            {
                q.FillStyle = Across(q, x0, x1, (0, f.Main, 0), (.08, f.Main, .22), (xr - .002, f.Main, .32), (xr, o.Hot, .36), (1, o.Hot, .4));
                FillBand(q, Band(Rev.At, 0, Rev.L, _ => 15));
            });
            foreach (var q in Cells(t))
            {
                var k = Smooth(q.B / red);
                Chip(g, q.P, q.W * .4, 10, q.Hot ? Kit.Mix(o.Hot, White, .14)
                    : Kit.Rgba(Kit.Mix(Kit.Mix(f.Deep, f.Main, Smooth(k * 2.2)), f.Pale, Smooth(k, .45, 1) * .75), Kit.Lerp(.8, 1, k)));
            }
        }

        /// <summary>The shift: the whole rev counter nearly white.</summary>
        private void RevCue(Ctx g, LightState t, LightInk o)
        {
            foreach (var q in Cells(t)) Chip(g, q.P, q.W * .46, 11, Kit.Mix(q.Hot ? o.Hot : o.C1, White, .84));
        }

        private void Tacho(Ctx c, LightState t, LightInk o, Layer on)
        {
            var list = Cells(t);
            var p = t.Rpm / t.MaxRpm;
            var n = 0;
            while (n < list.Length && (list[n].A + list[n].B) / 2 <= p) n++;
            if (n == 0) return;
            var s = list[n - 1].B * Rev.L;
            var f = FamOf(o.C1, o.C2);
            c.Save();
            UpTo(c, Rev.At, s, 0);
            PutPart(c, on, 0, 0, Math.Min(Wd, Rev.At(s).X + 40), Cy + 6);
            c.Restore();
            // The tip grows and lightens.
            for (int i = n - 1, j = 0; i >= 0 && j < 5; i--, j++)
            {
                var q = list[i];
                var k = Math.Pow(Ease(j / 5.0), 1.3);
                Chip(c, q.P, q.W * Kit.Lerp(.4, .5, k), 10 + 5 * k, Kit.Mix(q.Hot ? Kit.Mix(o.Hot, White, .2) : f.Pale, White, .65 * k));
            }
            var e = Rev.At(s);
            GlowAt(c, e.X, e.Y, 30, 30, t.Rpm >= t.Red ? o.Hot : f.Main, .5);
        }

        // ---- The lower scale: strokes inside the bars and a few calm numbers on the straight part ----

        private sealed class Scale
        {
            public readonly List<(double f, bool major)> Ticks = new List<(double, bool)>();
            public readonly List<(double f, string s, int only)> Labels = new List<(double, string, int)>();
        }

        private static Scale? ScaleOf(LightState t, LightInk o)
        {
            var what = o["baixo"];
            if (what == "nada") return null;
            var sc = new Scale();
            if (what == "pedais")
            {
                sc.Ticks.AddRange(new[] { (.25, false), (.5, true), (.75, false) });
                sc.Labels.Add((.6, Kit.Say("freio", "brake"), 0));
                sc.Labels.Add((.6, Kit.Say("acel.", "throttle"), 1));
                return sc;
            }
            var turbo = what == "turbo" && t.BoostMax > 0;
            var max = turbo ? t.BoostMax : t.PowerMax;
            if (!(max > 0)) return sc;
            // Bar, psi and kPa, horsepower and kilowatts: a step that gives a calm scale in each.
            double step;
            if (turbo) step = new[] { .25, .5, 1, 2.5, 5, 10, 25, 50, 100 }.First(x => max / x <= 14 || x == 100);
            else step = max > 500 ? 100 : 50;
            double big = turbo ? step * 2 : 100 * (max > 500 ? 2 : 1);
            for (var v = step; v < max * .995; v += step)
            {
                var f = v / max;
                var major = Math.Abs(v / big - Math.Round(v / big)) < 1e-6;
                sc.Ticks.Add((f, major));
                if (major && f * EndB >= 250) sc.Labels.Add((f, turbo ? Kit.Fixed(v, step < 1 ? 1 : 0) : Int(v), -1));
            }
            return sc;
        }

        private static void Ticks(Ctx c, int side, Scale sc, double level, SKColor style, bool lit)
        {
            foreach (var (f, major) in sc.Ticks)
            {
                if (lit && f > level) break;
                var p = Low.Sides[side](EndB * f);
                p.X -= p.Nx * In;
                p.Y -= p.Ny * In;
                Chip(c, p, major ? 3.8 : 2.8, major ? 13 : 7.5, style);
            }
        }

        // ---- Text: one family, italic; the zero is the letter O, without the cut ----

        private sealed class Metrics
        {
            public double D, One, H;
        }

        private readonly Dictionary<int, Metrics> _metrics = new Dictionary<int, Metrics>();

        private Metrics Size(Ctx c, int weight)
        {
            if (_metrics.TryGetValue(weight, out var m)) return m;
            c.Save();
            c.Font(weight, 100, Face);
            double Wid(string ch) => c.MeasureText(ch) / 100;
            m = new Metrics { D = "O23456789".Max(ch => Wid(ch.ToString())) * .97, One = Wid("1"), H = c.Ascent("O") / 100 };
            c.Restore();
            _metrics[weight] = m;
            return m;
        }

        private static Gradient Tone(Ctx c, double u, double h, SKColor a, SKColor b, double al)
        {
            var g = c.CreateLinearGradient(0, -h * u / 2, 0, h * u / 2);
            g.Add(0, Kit.Rgba(a, al));
            g.Add(1, Kit.Rgba(b, al));
            return g;
        }

        private void Write(Ctx c, string s, double x, double y, double u, SKColor colour, SKColor? to = null, int weight = 500, double skew = Skew,
            double alpha = 1, double max = 0, double track = 0, string align = "center")
        {
            s = s.Replace('0', 'O');
            var m = Size(c, weight);
            c.Save();
            c.Translate(x, y);
            c.Transform(1, 0, -skew, 1, 0, 0);
            c.Font(weight, u, Face);
            c.TextAlign = align;
            c.LetterSpacing = track;
            var w = c.MeasureText(s);
            if (max > 0 && w > max) c.Scale(max / w, max / w);
            c.FillStyle = Tone(c, u, m.H, colour, to ?? colour, alpha);
            c.FillText(s, align == "center" ? track / 2 : 0, m.H * u / 2);
            c.Restore();
        }

        private readonly Dictionary<string, int> _held = new Dictionary<string, int>();

        /// <summary>The places a number keeps: one is let go only 2 units later, so 99/100 never sways.</summary>
        private int Count(int v, string key)
        {
            var n = v.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
            if (_held.TryGetValue(key, out var was) && was == n + 1 && v >= Math.Pow(10, n) - 2) n++;
            _held[key] = n;
            return n;
        }

        /// <summary>
        /// Tabular figures: each in a cell of the same width, so nothing moves when the value changes. Orbitron's 1 (one stroke)
        /// leans on its neighbour inside its own cell. places: cells kept; model: the widest text expected; align right: ends at x.
        /// </summary>
        private void Digits(Ctx c, string s, double x, double y, double u, SKColor colour, SKColor? to = null, double fit = 0, int places = 0, string model = "", string align = "center")
        {
            var m = Size(c, 500);
            double Wc(char ch) => char.IsDigit(ch) || ch == ' ' ? m.D : ch == '+' || ch == '−' ? .62 * m.D : .34 * m.D;
            var chars = s.PadLeft(places, ' ').ToCharArray();
            double tot = chars.Sum(Wc), room = Math.Max(tot, model.Sum(Wc));
            if (fit > 0 && room * u > fit) u = fit / room;
            var px = align == "right" ? -tot * u : model.Length > 0 ? room * u / 2 - tot * u : -tot * u / 2;
            c.Save();
            c.Translate(x, y);
            c.Transform(1, 0, -Skew, 1, 0, 0);
            c.Font(500, u, Face);
            c.TextAlign = "center";
            c.FillStyle = Tone(c, u, m.H, colour, to ?? colour, 1);
            for (var i = 0; i < chars.Length; i++)
            {
                var k = chars[i];
                double cw = Wc(k) * u, gap = (m.D - m.One) * u / 2 * .8;
                char before = i > 0 ? chars[i - 1] : ' ', after = i < chars.Length - 1 ? chars[i + 1] : ' ';
                var lead = before == ' ' || before == '+' || before == '−';
                var dx = k != '1' ? 0 : lead && char.IsDigit(after) ? gap : !lead && !char.IsDigit(after) ? -gap : 0;
                if (k != ' ') c.FillText(k == '0' ? "O" : k.ToString(), px + cw / 2 + dx, m.H * u / 2);
                px += cw;
            }
            c.Restore();
        }

        // ---- Fields ----

        private sealed class Shown
        {
            public string S = "", U = "";
            public double Size;
            public SKColor? Hot;
        }

        private static Shown? Number(string id, LightState t, LightInk o)
        {
            switch (id)
            {
                case "velocidade":
                    return new Shown { S = Int(Math.Min(999, t.Speed * o.Unit)), U = o.UnitName, Size = 3 };
                case "potencia":
                    return new Shown { S = Int(t.Power), U = o.PowerName, Size = 3 };
                case "turbo":
                    return t.BoostMax > 0 ? new Shown { S = Kit.Fixed(t.Boost, o.BoostPlaces), U = o.BoostName, Size = 2.2 } : new Shown { S = "–", U = "turbo", Size = 2 };
                case "giro":
                    return new Shown { S = Grouped(Math.Round(t.Rpm / 50) * 50), U = "rpm", Size = 4.2, Hot = t.Rpm >= t.Red ? o.Hot : (SKColor?)null };
                case "volta":
                    // The owner's rule (2026-12-21): the field shows what was chosen; without a lap, a dash.
                    if (!(t.LapTime is double lap)) return new Shown { S = "–", U = Kit.Say("volta", "lap"), Size = 2 };
                    var clock = Kit.Clock(lap);
                    if (lap >= 600) clock = clock.Substring(0, clock.LastIndexOfAny(new[] { ',', '.' }));
                    return new Shown { S = clock, U = Kit.Say("volta", "lap"), Size = 4 };
                default:
                    return null;
            }
        }

        /// <summary>A bracket: a small copy of the panel itself; the top half tinted like the top bar, the bottom like the bottom one.</summary>
        private static void Bracket(Ctx c, double x, int dir, LightInk o)
        {
            const double ry = 76, g = 14;
            double sx = x + dir * 74, qx = sx - dir * (ry - g) / Math.Tan(Diag), ix = x - dir * 46;
            foreach (var (up, col) in new[] { (-1, o.C1), (1, o.C2) })
            {
                var tint = Kit.Mix(col, White, .45);
                var pts = new[] { (ix, Axis + up * ry), (qx, Axis + up * ry), (sx, Axis + up * g), (sx, Axis) };
                Gradient Fade(double a, double k = 1) => Across(c, sx, ix, (0, tint, a), (.42, tint, a * .62 * k), (.75, tint, a * .2 * k), (1, tint, 0));
                c.LineJoin = "round";
                c.BeginPath();
                foreach (var (px, py) in pts) c.LineTo(px, py);
                c.StrokeStyle = Fade(.62);
                c.LineWidth = 1.9;
                c.Stroke();
                c.BeginPath();
                c.LineTo(qx - dir * 5, Axis + up * (ry - 6));
                c.LineTo(sx - dir * 6, Axis + up * (g + 1));
                c.StrokeStyle = Fade(.2, .5);
                c.LineWidth = 1;
                c.Stroke();
                c.BeginPath();
                foreach (var (px, py) in pts) c.LineTo(px, py);
                c.LineTo(ix, Axis);
                c.ClosePath();
                c.FillStyle = Fade(.07);
                c.Fill();
            }
        }

        /// <summary>A piece of the collection, in our typeface; its second colour stays in c1's family.</summary>
        private static void PieceAt(Ctx c, string id, double x, double y, double w, double h, LightState t, LightInk o)
        {
            var ink = o.With(Face);
            ink.C2 = Kit.Mix(o.C1, o.Ink, .45);
            Kit.Piece(c, id, x - w / 2, y - h / 2, w, h, t, ink, "s10" + (int)x);
        }

        /// <summary>A parallelogram with its ends slanted like the letters.</summary>
        private static void Slab(Ctx c, double x0, double x1, double y, double h)
        {
            var e = h / 2 * Skew;
            c.BeginPath();
            c.MoveTo(x0 + e, y - h / 2);
            c.LineTo(x1 + e, y - h / 2);
            c.LineTo(x1 - e, y + h / 2);
            c.LineTo(x0 - e, y + h / 2);
            c.ClosePath();
            c.Fill();
        }

        private void Side(Ctx c, string id, double x, LightState t, LightInk o, SKColor? face, double gearMax)
        {
            if (id == "vazio" || id.Length == 0) return;
            if (id == "marcha")
            {
                Write(c, t.Gear, x - 2, Axis, gearMax, face ?? o.Ink, face ?? Pale(o, .72), max: 108);
                return;
            }
            if (id == "delta")
            {
                // Fixed cells, laid out for the widest; "–" without a delta. The bar is full at ±0.5 s.
                var gap = Kit.Gap(t.Delta, o);
                var col = Kit.GapColour(t.Delta, o, o.Ink);
                const double half = 50;
                var y = Axis + 37;
                Digits(c, gap, x, Axis - 9, 38, Kit.Mix(col, White, .72), Kit.Mix(col, White, .4), 112, model: Kit.GapModel(gap.Length > 1 ? gap : "0,00"));
                c.FillStyle = Across(c, x - half, x + half, (0, o.Ink, 0), (.25, o.Ink, .3), (.75, o.Ink, .3), (1, o.Ink, 0));
                Slab(c, x - half, x + half, y, 2);
                if (t.Delta is double d && !Kit.GapIsZero(d, o))
                {
                    var e = x + Kit.Clamp(d / .5, -1, 1) * half;
                    if (Math.Abs(e - x) > 1)
                    {
                        c.FillStyle = Across(c, x, e, (0, col, .5), (1, Kit.Mix(col, White, .3), 1));
                        Slab(c, Math.Min(x, e), Math.Max(x, e), y, 6.5);
                    }
                }
                c.FillStyle = Kit.Rgba(o.Ink, .9);
                Slab(c, x - 1.2, x + 1.2, y, 16);
                return;
            }
            var v = Number(id, t, o);
            if (v != null)
            {
                var u = v.Size < 4 ? 46 : 31;
                Digits(c, v.S, x, Axis - 12, u, v.Hot is SKColor h1 ? Kit.Mix(h1, White, .6) : o.Ink, v.Hot is SKColor h2 ? Kit.Mix(h2, White, .3) : Pale(o, .72), 124, v.Size == 3 ? 3 : 0);
                Write(c, v.U, x, Axis + 32, 29 * o.TextScale, Cool(o), weight: 500, max: 112);
                return;
            }
            if (id == "forcag")
            {
                PieceAt(c, id, x, Axis - 14, 116, 116, t, o);
                Write(c, Kit.Fixed(Math.Sqrt(t.Gx * t.Gx + t.Gz * t.Gz), 1) + " g", x, Axis + 50, 29 * o.TextScale, o.Ink, Pale(o, .72));
                return;
            }
            PieceAt(c, id, x, Axis, 140, 140, t, o);
        }

        /// <summary>The two lower bars: how much and which colour, on each side.</summary>
        private static (double v, SKColor col)[] Levels(LightState t, LightInk o)
        {
            var pw = t.PowerMax > 0 ? Kit.Clamp(t.Power / t.PowerMax) : 0;
            var what = o["baixo"];
            if (what == "pedais") return new[] { (Kit.Clamp(t.Brk), o.Hot), (Kit.Clamp(t.Thr), o.C2) };
            if (what == "nada") return new[] { (0.0, o.C2), (0.0, o.C2) };
            var v = what == "turbo" && t.BoostMax > 0 ? Kit.Clamp(t.Boost / t.BoostMax) : pw;
            return new[] { (v, o.C2), (v, o.C2) };
        }

        private void Tag(Ctx c, string s, double x, double y)
        {
            const double w = 112, h = 36;
            var e = h / 2 / Math.Tan(Diag);
            c.FillStyle = Alert;
            c.BeginPath();
            foreach (var (a, b) in new[] { (-w / 2 + e, -h / 2), (w / 2 - e, -h / 2), (w / 2, 0.0), (w / 2 - e, h / 2), (-w / 2 + e, h / 2), (-w / 2, 0.0) }) c.LineTo(x + a, y + b);
            c.ClosePath();
            c.Fill();
            Write(c, s, x, y, 29, Kit.Hex("#1b1206"), weight: 700, skew: .14, max: 90);
        }

        // ---- The picture ----

        public override void Draw(LightLayer layer, Ctx c, LightState state, LightInk o)
        {
            var t = Sound(state);
            var max = t.MaxRpm;
            var full = t.ShiftNow;
            var flash = full && o["troca"] != "fixo" && Math.Floor(t.Time * 8) % 2 == 0;
            var key = string.Join("/", (uint)o.C1, (uint)o.C2, (uint)o.Hot);
            var motor = key + "/" + max + "/" + t.Red;
            var low = o["baixo"] != "nada";
            Fam f1 = FamOf(o.C1, o.C2), f2 = FamOf(o.C2, o.C1);
            var lv = Levels(t, o);
            var ids = new[] { o["esquerda"], o["centro"], o["direita"] };
            var mid = ids[1];
            var num = Number(mid, t, o);
            var open = num != null || mid == "vazio";
            var sc = ScaleOf(t, o);
            var speedLow = !ids.Contains("velocidade");
            // The shift cue: the band's red and nearly white, in turns; with c1 close to the red, nearly white and deep red.
            var like = Math.Sqrt(Math.Pow(o.C1.Red - o.Hot.Red, 2) + Math.Pow(o.C1.Green - o.Hot.Green, 2) + Math.Pow(o.C1.Blue - o.Hot.Blue, 2)) < 80;
            SKColor cueA = like ? Kit.Mix(o.Hot, White, .72) : o.Hot, cueB = like ? Kit.Mix(o.Hot, Black, .3) : Kit.Mix(White, o.Hot, .1);
            SKColor? cue = full ? flash ? cueB : cueA : (SKColor?)null;
            var offKey = motor + "/" + o["baixo"] + "/" + t.PowerMax + "/" + t.BoostMax;
            void Offs(Ctx g)
            {
                for (var side = 0; side < 2; side++)
                {
                    OffBar(g, Top, side, EndT, f1);
                    OffBar(g, Low, side, EndB, f2);
                    if (sc != null) Ticks(g, side, sc, 1, Kit.Rgba(f2.Rim, .38), false);
                }
                RevOff(g, t, o);
            }
            void Frames(Ctx g)
            {
                if (ids[0] != "vazio") Bracket(g, Sides[0], -1, o);
                if (ids[2] != "vazio") Bracket(g, Sides[1], 1, o);
            }
            var fieldKey = string.Join(",", ids);

            if (layer == LightLayer.Back)
            {
                var dt = t.Time - _roadAt;
                _roadAt = t.Time;
                if (dt > 0 && dt < .2) _road += t.Speed / 3.6 * dt;
                // Glass, brackets and all that is off: one layer.
                Put(c, _kept.Get(c, g =>
                {
                    GlassOf(g, o, speedLow);
                    if (!o.D3)
                    {
                        Frames(g);
                        Offs(g);
                    }
                }, "back", offKey, o.Shade, o.D3, fieldKey));
                if (o["raios"] != "nada")
                    Put(c, _kept.Get(c, g =>
                    {
                        var ink = new[] { Trail(g, o.C1, .5), Trail(g, o.C2, .5) };
                        foreach (var q in Rays) RayAt(g, q.A, q.R0, q.R1, q.W, ink[Math.Sin(q.A) < 0 ? 0 : 1], .4 * q.K);
                    }, "rays", key), .3 + .5 * Smooth(t.Speed, 0, 150));
                // In 3D the glass thread outside stays behind, away from the lights.
                if (o.D3) Put(c, _kept.Get(c, g => PaneOf(g, o), "pane", key));
                return;
            }

            if (layer == LightLayer.Light)
            {
                // In 3D what is off moves with what is lit.
                if (o.D3) Put(c, _kept.Get(c, Offs, "off", offKey));
                if (o["raios"] == "correm") Rush(c, t, o);
                var lit = _kept.Get(c, g =>
                {
                    for (var side = 0; side < 2; side++)
                    {
                        LitBar(g, Top, side, EndT, f1);
                        LitBar(g, Low, side, EndB, FamOf(lv[side].col, o.C1));
                    }
                }, "lit", key, lv[0].col, lv[1].col);
                // On top: from the ends to the middle, together; at the shift, one bar from end to end.
                if (full)
                    Put(c, flash
                        ? _kept.Get(c, g => JoinBar(g, cueB, White), "cueB", key, o["troca"])
                        : _kept.Get(c, g => JoinBar(g, cueA, Kit.Mix(cueA, White, .7)), "cueA", key, o["troca"]));
                else if (t.Shift > .004)
                    for (var side = 0; side < 2; side++)
                    {
                        var s = EndT * t.Shift;
                        c.Save();
                        UpTo(c, Top.Sides[side], s, Lean);
                        PutPart(c, lit, side == 1 ? Cx : 0, 0, side == 1 ? Wd : Cx, Cy);
                        c.Restore();
                        Head(c, Top, side, s, f1, Smooth(t.Shift, 0, .08));
                    }
                // Below: the power (or each side's pedal), also from the ends to the middle, with the scale lighting up.
                if (low)
                    for (var side = 0; side < 2; side++)
                    {
                        var (v, col) = lv[side];
                        var f = FamOf(col, o.C1);
                        if (v < .004) continue;
                        var s = EndB * v;
                        c.Save();
                        UpTo(c, Low.Sides[side], s, Lean);
                        PutPart(c, lit, side == 1 ? Cx : 0, Cy, side == 1 ? Wd : Cx, Ht);
                        c.Restore();
                        Head(c, Low, side, s, f, Smooth(v, 0, .05));
                        if (sc != null) Ticks(c, side, sc, v, Kit.Rgba(Kit.Mix(f.Pale, White, .3), .95), true);
                    }
                Tacho(c, t, o, _kept.Get(c, g => RevOn(g, t, o), "revon", motor));
                if (full) Put(c, _kept.Get(c, g => RevCue(g, t, o), "revcue", motor));
                return;
            }

            // In 3D the bracket moves with what is inside it.
            if (o.D3) Put(c, _kept.Get(c, Frames, "frames", key, fieldKey));
            // Still numbers in a kept layer; only those near the revs of now light up over them.
            var numbers = o["numeros"];
            var showLabels = numbers == "todos" && sc != null && open;
            if (numbers == "todos")
                Put(c, _kept.Get(c, g =>
                {
                    for (var n = 1; n < Kit.Thousands(t); n++)
                    {
                        var r = n * 1000.0;
                        if (r > max) continue;
                        var p = Rev.At(r / max * Rev.L);
                        var hot = r >= t.Red;
                        Write(g, n.ToString(System.Globalization.CultureInfo.InvariantCulture), p.X - p.Nx * Num, p.Y - p.Ny * Num, 31,
                            hot ? Kit.Mix(o.Hot, White, .45) : Pale(o, .66), hot ? Kit.Mix(o.Hot, White, .3) : Pale(o, .5), 500, .14, hot ? .95 : .78);
                    }
                    if (showLabels)
                        foreach (var (fr, s, only) in sc!.Labels)
                            for (var side = 0; side < 2; side++)
                            {
                                if (only >= 0 && only != side) continue;
                                var p = Low.Sides[side](EndB * fr);
                                const double k = In + 31;
                                Write(g, s, p.X - p.Nx * k, p.Y - p.Ny * k, 29 * o.TextScale, Cool(o, .5), Cool(o, .3), 500, .14, .6);
                            }
                }, "nums", offKey, o.Ink, showLabels, o.TextScale));
            if (numbers != "nenhum")
                for (var n = 1; n < Kit.Thousands(t); n++)
                {
                    var r = n * 1000.0;
                    if (r > max) continue;
                    var near = Kit.Clamp(1.3 - Math.Abs(r - t.Rpm) / 1000);
                    var hot = r >= t.Red;
                    var a = numbers == "perto" ? Math.Max(near, hot ? .6 : 0) : near;
                    if (a < .03) continue;
                    var p = Rev.At(r / max * Rev.L);
                    Write(c, n.ToString(System.Globalization.CultureInfo.InvariantCulture), p.X - p.Nx * Num, p.Y - p.Ny * Num, 31,
                        hot ? Kit.Mix(o.Hot, White, .5) : o.Ink, hot ? Kit.Mix(o.Hot, White, .3) : Pale(o, .85), 500, .14, a);
                }
            // The middle: numbers in the house's big letters (speed, revs, lap...); the other pieces in the middle box.
            if (num != null)
            {
                var speed = mid == "velocidade";
                var places = speed ? Count(int.Parse(num.S, System.Globalization.CultureInfo.InvariantCulture), "v") : 0;
                Digits(c, num.S, Cx, Axis, speed ? 138 : 100, num.Hot is SKColor h1 ? Kit.Mix(h1, White, .55) : o.Ink,
                    num.Hot is SKColor h2 ? Kit.Mix(h2, White, .3) : speed ? o.Ink : Pale(o, .85), 350, places);
                Write(c, num.U, Cx, UnitY, 30 * o.TextScale, Cool(o), track: 1.5);
            }
            else if (mid != "vazio") PieceAt(c, mid, Cx, Cy + 8, 330, 200, t, o);
            // In the lower gap: with no speed in any field, the speed goes there, big; otherwise the bars' value (if not in a field).
            var what = o["baixo"];
            var lowId = what == "potencia" || (what == "turbo" && !(t.BoostMax > 0)) ? "potencia" : what == "turbo" ? "turbo" : "";
            if (speedLow)
            {
                var v = (int)Kit.Round(Math.Min(999, t.Speed * o.Unit));
                Digits(c, v.ToString(System.Globalization.CultureInfo.InvariantCulture), Cx, GapY - 8, 80, o.Ink, Pale(o, .8), places: Count(v, "g"));
                Write(c, o.UnitName, Cx, Ht - 30, 29 * o.TextScale, Cool(o, .74));
            }
            else if (lowId == "potencia" && !ids.Contains("potencia") && t.Power >= 1)
            {
                Digits(c, Int(t.Power), Cx + 16, GapY, 40, o.Ink, Cool(o, .7), align: "right");
                Write(c, o.PowerName, Cx + 26, GapY, 29 * o.TextScale, Cool(o), align: "left");
            }
            else if (lowId == "turbo" && !ids.Contains("turbo") && t.Boost >= .05)
            {
                Digits(c, Kit.Fixed(t.Boost, o.BoostPlaces), Cx + 16, GapY, 40, o.Ink, Cool(o, .7), align: "right");
                Write(c, o.BoostName, Cx + 26, GapY, 29 * o.TextScale, Cool(o), align: "left");
            }
            // The gear is never dark red.
            var faceCol = like && flash ? Kit.Mix(o.Hot, White, .3) : cue;
            Side(c, ids[0], Sides[0], t, o, faceCol, speedLow ? 80 : 92);
            Side(c, ids[2], Sides[1], t, o, faceCol, speedLow ? 80 : 92);
            // Assists, only while they act: round the unit; with a piece in the middle, in a row just above the lower gap.
            var row = GapY - 58;
            if (o.Tc(t)) Tag(c, "TC", Cx - (open ? 150 : 128), open ? UnitY : row);
            if (o.Abs(t)) Tag(c, "ABS", Cx + (open ? 150 : 128), open ? UnitY : row);
            if (o.Stab(t)) Tag(c, "STAB", Cx, open ? UnitY + 46 : row);
            if (Kit.ShowsGhost(t, o)) Ghost(c, t, t.Marks!, o, ids);
        }

        /// <summary>The ghost's marks, as on the other speedometers: a tip by the rev counter at its revs, its gear by ours and its speed by the unit.</summary>
        private static void Ghost(Ctx c, LightState t, LightGhostMarks g, LightInk o, string[] ids)
        {
            var p = Rev.At(Kit.Clamp(g.Rpm / t.MaxRpm) * Rev.L);
            Kit.GhostTip(c, p.X + p.Nx * 12, p.Y + p.Ny * 12, -p.Nx, -p.Ny, 14, o);
            var gearAt = Array.IndexOf(ids, "marcha");
            if (gearAt == 0 || gearAt == 2) Kit.GhostGear(c, g.Gear, Sides[gearAt / 2] + 58, Axis - 52, 26, o);
            else Kit.GhostGear(c, g.Gear, Cx - 190, Axis - 40, 26, o);
            if (ids[1] == "velocidade") Kit.GhostText(c, Int(Kit.Clamp(g.Speed * o.Unit, 0, 999)), Cx + 92, UnitY, 26, o, "left", Face);
        }
    }
}
