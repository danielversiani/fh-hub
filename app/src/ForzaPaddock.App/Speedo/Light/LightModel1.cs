using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Light speedometer 1, "Moldura de luz": a pill made of blades of light that is the rev counter itself, with the gear, the
    /// speed and two fields inside (the mock-up's s1.js, with the same numbers). What stands still is painted once into
    /// <see cref="Sprite"/>s, kept for the last few sizes, colours and engines; each picture only adds what moves.
    /// </summary>
    internal sealed class FrameModel : LightModel
    {
        // The drawing is Wide x High; the pill's outer edge (where the blades start) has its centre, half straight and radius here.
        private const double Wide = 1272, High = 492, Cx = Wide / 2, Cy = High / 2, A = 388, R = 176;
        /// <summary>Half the opening at the bottom, where the lap bar lives.</summary>
        private const double Gap = 146;
        private const double ArcLength = Math.PI * R, Foot = A - Gap, Side = Foot + ArcLength + A, Pitch = 9.7;
        // The reading line, the horizon, the bottom bar and half its width.
        private const double Axis = Cy - 6, Ground = Cy + 95, Bar = Cy + 124, Half = 104;
        private const double TagX = Cx - 266, TagW = 106, TagH = 52, Lamp = Cx + 256, Dash = 172, UnitY = Cy + 61, Slant = .2, Rad = Math.PI / 180;
        private static readonly double[] Sides = { Cx - 394, Cx + 394 };
        private static readonly string[] SideKeys = { "s1L", "s1R" };
        private static readonly int[] Ends = { -1, 1 };
        private static readonly double[] MirrorEnds = { 0, 1.5, 3, 5 };
        private static readonly SKColor Black = SKColors.Black, White = SKColors.White;
        private static readonly SKColor Alert = Kit.Hex("#ffb02e"), Night = Kit.Hex("#0a0712"), Dusk = Kit.Hex("#463b5e"), Cream = Kit.Hex("#ffeedb");
        private static readonly SKColor DarkText = Kit.Hex("#1a0c10"), LampText = Kit.Hex("#1b1206");

        public override int Id => 1;
        public override string Name => Kit.Say("Moldura de luz", "Light frame");
        public override double W => Wide;
        public override double H => High;
        public override (double x, double y, double w) Place => (.5, .635, .335);
        public override (double light, double front) Bloom => (.36, .42);
        public override string C1 => "#f05c55";
        public override string C2 => "#f5ad48";
        public override string Hot => "#ff1c2b";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("esquerda", "Lado esquerdo", "Left side", "potencia"),
            new LightChoice("direita", "Lado direito", "Right side", "delta"),
            new LightChoice("inicio", "As lâminas acendem", "The blades light up", "lados",
                            ("lados", "Dos dois lados", "From both sides"), ("esquerda", "Da esquerda para a direita", "From left to right")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca", ("pisca", "Piscando", "Flashing"), ("fixo", "Aceso, sem piscar", "Lit, no flashing")),
            new LightChoice("numeros", "Números do giro", "Rev numbers", "todos",
                            ("todos", "Todos", "All"), ("perto", "Só perto do giro", "Only near the current revs"), ("nenhum", "Nenhum", "None")),
            new LightChoice("fundo", "Fundo de dentro", "Inner background", "suave", ("suave", "Luz suave", "Soft light"), ("limpo", "Limpo", "Clean")),
        };

        private readonly Shelf<(int, int, SKMatrix, SKColor, SKColor, SKColor, SKColor, bool, double), Scene> _scenes =
            new Shelf<(int, int, SKMatrix, SKColor, SKColor, SKColor, SKColor, bool, double), Scene>();
        private readonly Shelf<(int, int, SKMatrix, SKColor, SKColor, SKColor, double, double, bool), Rim> _rims =
            new Shelf<(int, int, SKMatrix, SKColor, SKColor, SKColor, double, double, bool), Rim>();

        // ---- The picture ----

        public override void Draw(LightLayer layer, Ctx c, LightState t, LightInk o)
        {
            t = Sound(t);
            bool full = t.ShiftNow, flash = full && o["troca"] != "fixo" && Math.Floor(t.Time * 16) % 2 == 0;
            if (layer == LightLayer.Front) Front(c, t, o, full, flash);
            else
            {
                var now = Kit.Clamp(t.Rpm / t.MaxRpm);
                var m = c.GetTransform();
                int w = c.Target.Width, h = c.Target.Height;
                bool clean = o["fundo"] == "limpo", sweep = Sweeps(o);
                var sceneKey = (w, h, m, o.C1, o.C2, o.Hot, o.Ink, clean, o.Shade);
                var scene = _scenes.Find(sceneKey) ?? _scenes.Keep(sceneKey, new Scene(o, clean));
                var red = Math.Min(t.MaxRpm, Kit.Round(t.Red / 10) * 10); // a red zone still being learnt creeps, and each step of it is a new set
                var rimKey = (w, h, m, o.C1, o.C2, o.Hot, red, t.MaxRpm, sweep);
                var rim = _rims.Find(rimKey) ?? _rims.Keep(rimKey, new Rim(o, red / t.MaxRpm, sweep));
                rim.Within(scene, o.D3);
                if (layer == LightLayer.Back) rim.Ground(c, full, now, t.Shift);
                else
                {
                    rim.Lit(c, full, flash, now, t.Shift);
                    scene.Crescents(c); // on top: the warm thread stays whole and the stems cross it
                    Runs(c, t, o);
                }
            }
            Field(layer, c, o["esquerda"], 0, t, o);
            Field(layer, c, o["direita"], 1, t, o);
        }

        private static bool Good(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>Mends what the game may send: no car yet, a red zone off the scale, numbers that are none.</summary>
        private static LightState Sound(LightState t)
        {
            bool noCar = !(t.MaxRpm > 0) || !Good(t.MaxRpm), noRed = !(t.Red > 0 && t.Red <= t.MaxRpm);
            if (!noCar && !noRed && Good(t.Rpm) && Good(t.Shift) && Good(t.Speed) && Good(t.Thr) && Good(t.Brk) && Good(t.Gx) && Good(t.Gz) && Good(t.Boost) && Good(t.BoostMax) &&
                Good(t.Power) && Good(t.PowerMax) && Good(t.Drift) && Good(t.Bank) && Good(t.Pitch) && Good(t.Prog) && Good(t.Time) && Good(t.Delta ?? 0) && Good(t.LapTime ?? 0)) return t;
            double Or0(double v) => Good(v) ? v : 0;
            t = t.Clone();
            if (noCar)
            {
                t.MaxRpm = 8000;
                t.Red = 7200;
                t.Rpm = 0;
                t.ShiftNow = false;
            }
            else if (noRed) t.Red = t.MaxRpm;
            t.Rpm = Or0(t.Rpm);
            t.Shift = Or0(t.Shift);
            t.Speed = Or0(t.Speed);
            t.Thr = Or0(t.Thr);
            t.Brk = Or0(t.Brk);
            t.Gx = Or0(t.Gx);
            t.Gz = Or0(t.Gz);
            t.Boost = Or0(t.Boost);
            t.BoostMax = Or0(t.BoostMax);
            t.Power = Or0(t.Power);
            t.PowerMax = Or0(t.PowerMax);
            t.Drift = Or0(t.Drift);
            t.Bank = Or0(t.Bank);
            t.Pitch = Or0(t.Pitch);
            t.Prog = Or0(t.Prog);
            t.Time = Or0(t.Time);
            if (!Good(t.Delta ?? 0)) t.Delta = null;
            if (!Good(t.LapTime ?? 0)) t.LapTime = null;
            return t;
        }

        /// <summary>The bottom bar's moving part: the lap done; in free roam, the brake to the left and the throttle to the right.</summary>
        private static void Runs(Ctx c, LightState t, LightInk o)
        {
            SKColor white = Kit.Mix(o.Ink, o.C2, .12), floor = Kit.Mix(o.C1, White, .15);
            if (t.Mode == LightMode.Free)
            {
                Run(c, o, Cx - 3 - (Half - 3) * Kit.Clamp(t.Brk), Cx - 3, o.Hot, o.Hot);
                Run(c, o, Cx + 3, Cx + 3 + (Half - 3) * Kit.Clamp(t.Thr), white, floor);
            }
            else Run(c, o, Cx - Half, Cx - Half + 2 * Half * Kit.Clamp(t.Prog), white, floor);
        }

        private static void Run(Ctx c, LightInk o, double x0, double x1, SKColor colour, SKColor below)
        {
            var w = x1 - x0;
            if (w < 1) return;
            Mirror(c, x0, w, below, .15);
            Glow(c, x0 + w / 2, Bar, w / 2 + 16, 13, Kit.Mix(colour, o.C2, .3), .35);
            c.FillStyle = colour;
            c.FillRect(x0, Bar - 2, w, 4);
        }

        private void Front(Ctx c, LightState t, LightInk o, bool full, bool flash)
        {
            // At the shift, the frame and the gear switch between the red zone's colour and a nearly white cream.
            var face = flash ? Cream : full ? o.Hot : Pure(o.C1);
            c.FillStyle = face;
            Slab(c, TagX, Axis, TagW, TagH, .56);
            Write(c, t.Gear, TagX, Axis, 59, new Pen(Luma(face) > .56 ? DarkText : White) { Weight = 500, Skew = Slant, Max = 78 });
            Cells(c, Whole(Math.Min(999, t.Speed * o.Unit)), "000", Cx + 2, Axis, 134, 2, new Pen(o.Ink) { Thin = 1.7, Skew = Slant, Stretch = 1.1 });
            Write(c, o.UnitName.ToUpperInvariant(), Cx - 2, UnitY, 29, new Pen(Tinted(o, .97)) { Track = 2 });
            Marks(c, t, o);
            // The assists: there only while they act, each in its place.
            AssistLamp(c, "TC", o.Tc(t), -44);
            AssistLamp(c, "ABS", o.Abs(t), 0);
            AssistLamp(c, "STAB", o.Stab(t), 44);
            if (Kit.ShowsGhost(t, o)) Ghost(c, t, t.Marks!, o);
        }

        /// <summary>
        /// The ghost's marks, as on the classic speedometers (the owner, 2026-12-21): a tip just outside the frame at its revs
        /// (on both sides when the blades light from both), its gear on a tag under ours and its speed beside the unit.
        /// </summary>
        private static void Ghost(Ctx c, LightState t, LightGhostMarks g, LightInk o)
        {
            var sweep = Sweeps(o);
            var share = Kit.Clamp(g.Rpm / t.MaxRpm);
            for (var side = 0; side < (sweep ? 1 : 2); side++)
            {
                var p = EdgeOf(share, sweep, side);
                Kit.GhostTip(c, p.X + p.Nx * 3, p.Y + p.Ny * 3, -p.Nx, -p.Ny, 16, o);
            }
            Kit.GhostGear(c, g.Gear, TagX - 6, Axis + 54, 28, o);
            Kit.GhostText(c, Whole(Math.Min(999, g.Speed * o.Unit)), Cx + 52, UnitY, 30, o, "left");
        }

        private static void AssistLamp(Ctx c, string name, bool on, double y)
        {
            if (!on) return;
            var x = Lamp - y * .5;
            c.FillStyle = Alert;
            Slab(c, x, Axis + y, 84, 37);
            Write(c, name, x, Axis + y, 29, new Pen(LampText) { Weight = 600, Stretch = 1 });
        }

        /// <summary>The thousands, outside the frame: quiet, only those near the current revs light up.</summary>
        private static void Marks(Ctx c, LightState t, LightInk o)
        {
            var which = o["numeros"];
            if (which == "nenhum") return;
            var sweep = Sweeps(o);
            for (var n = 1; n * 1000 <= t.MaxRpm && n < 100; n++)
                for (var side = 0; side < (sweep ? 1 : 2); side++)
                {
                    var p = EdgeOf(n * 1000 / t.MaxRpm, sweep, side);
                    if (side > 0 && Math.Abs(p.X - Cx) < 20) continue; // at the top the two sides share one number
                    var near = Kit.Clamp(1.5 - Math.Abs(n - t.Rpm / 1000));
                    var hot = n * 1000 >= t.Red;
                    var a = which == "perto" ? Math.Max(near, hot ? .5 : 0) : Math.Max(.8 + .2 * near, hot ? .88 : 0);
                    if (a <= .02) continue;
                    Write(c, n.ToString(CultureInfo.InvariantCulture), p.X + p.Nx * 21, p.Y + p.Ny * (hot ? 26 : 20), 30,
                          new Pen(hot ? Kit.Mix(o.Hot, White, .6) : Tinted(o, .62 + .3 * near)) { Thin = .6, Alpha = a });
                }
        }

        // ---- Colour: everything comes from the player's two ----

        private static double Smooth(double x, double a = 0, double b = 1)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        private static double Luma(SKColor c) => (c.Red * .3 + c.Green * .59 + c.Blue * .11) / 255;

        private static SKColor Gray(SKColor c, double k)
        {
            var v = (byte)Kit.Round(Luma(c) * 255);
            return Kit.Mix(c, new SKColor(v, v, v), k);
        }

        /// <summary>The tag's "pure" colour: the same one, livelier and a little deeper. Grey and white stay as they are.</summary>
        private static SKColor Pure(SKColor c)
        {
            int hi = Math.Max(c.Red, Math.Max(c.Green, c.Blue)), lo = Math.Min(c.Red, Math.Min(c.Green, c.Blue));
            if (hi - lo < 24) return c;
            byte At(byte v) => (byte)Kit.Round(Kit.Lerp(v, 255 * (.12 + .88 * (v - lo) / (hi - lo)), .85));
            return new SKColor(At(c.Red), At(c.Green), At(c.Blue));
        }

        /// <summary>Secondary text: the colour of the texts, tinted by the light.</summary>
        private static SKColor Tinted(LightInk o, double k) => Kit.Mix(Kit.Mix(o.C1, o.C2, .4), o.Ink, k);

        // ---- Geometry ----

        /// <summary>A point of the frame's outer edge.</summary>
        private readonly struct Edge
        {
            public Edge(double x, double y, double nx, double ny, double f, double d, double m)
            {
                X = x;
                Y = y;
                Nx = nx;
                Ny = ny;
                F = f;
                D = d;
                M = m;
            }

            public readonly double X, Y;
            /// <summary>Which way is out.</summary>
            public readonly double Nx, Ny;
            /// <summary>0 at the pill's end, 90 on the straights.</summary>
            public readonly double F;
            /// <summary>How far along the straight, from the curve.</summary>
            public readonly double D;
            /// <summary>1 on the left half, -1 on the right one.</summary>
            public readonly double M;
        }

        /// <summary>The edge at "s" from its start (at the bottom, by the bar), up the left side to the middle of the top; the right half is its mirror.</summary>
        private static Edge EdgeAt(double s, bool right)
        {
            double x, y, nx = 0, ny = 1, f = 90, d = 0;
            if (s <= Foot)
            {
                x = -Gap - s;
                y = R;
                d = Foot - s;
            }
            else if (s <= Foot + ArcLength)
            {
                var a = Math.PI / 2 + (s - Foot) / R;
                nx = Math.Cos(a);
                ny = Math.Sin(a);
                x = -A + nx * R;
                y = ny * R;
                f = Math.Asin(Math.Min(1, Math.Abs(ny))) / Rad;
            }
            else
            {
                d = s - Foot - ArcLength;
                x = -A + d;
                y = -R;
                ny = -1;
            }
            var m = right ? -1 : 1;
            return new Edge(Cx + x * m, Cy + y, nx * m, ny, f, d, m);
        }

        private static bool Sweeps(LightInk o) => o["inicio"] == "esquerda";

        /// <summary>
        /// Where a share of the revs sits. From both sides: each has the whole scale and they close at the top (side 0 and 1).
        /// Sweeping: a single scale, from one curve to the other (side 0 only).
        /// </summary>
        private static Edge EdgeOf(double p, bool sweep, int side)
        {
            if (!sweep) return EdgeAt(p * Side, side > 0);
            var s = Foot + p * 2 * (Side - Foot);
            return s <= Side ? EdgeAt(s, false) : EdgeAt(Side * 2 - s, true);
        }

        private enum Mood { Lit, Off, Head, Red, Cream }

        /// <summary>One blade on one side: its outline and where its gradient runs.</summary>
        private sealed class Blade : IDisposable
        {
            private readonly Edge _at;
            private readonly bool _hot;
            private readonly Trace _path = new Trace();
            private readonly double _x0, _y0, _x1, _y1;
            /// <summary>Where the shoulder and the stem's end fall along the gradient, 0–1.</summary>
            private readonly double _shoulder, _stemEnd;
            private readonly double _soft, _side;
            /// <summary>The gradient of each mood, kept: the blades at the tip are painted one by one in every picture.</summary>
            private readonly Gradient?[] _inks = new Gradient?[5];

            /// <summary>A body that widens inward, a shoulder, a very fine stem and a tip that bends once more and dissolves.</summary>
            public Blade(Edge p, bool hot)
            {
                _at = p;
                _hot = hot;
                double k = Math.Cos(p.F * Rad), e = Math.Exp(-p.D / 80), far = Kit.Clamp(1 - p.D / A), turn = Math.Pow(Math.Sin(p.F * 2 * Rad), 2);
                var on = p.F < 90; // on a curve
                double body = (on ? 26 + 17 * Math.Pow(k, .9) : 21 + 5 * e) + (hot ? 11 : 0), stem = (on ? 17 + 20 * k : 13 + 4 * e) + (hot ? 5 : 0);
                double tip = (on ? Kit.Lerp(16, 24, Math.Pow(k, .6)) : 12 + 4 * e) + (hot ? 2 : 0), length = body + stem + tip;
                // Angles from the horizontal: at the edge, in the middle and at the tip. On the curves the three parts lie down in ways of their own.
                var middle = on ? p.F * .7 : 90 - (p.Ny < 0 ? 20 * e + 7 * far : 13 * e + 14 * (.25 + .75 * far));
                var outer = on ? p.F * .24 : middle - 41 * Math.Pow(far, 1.4);
                var end = on ? p.F * .14 : middle - 50 * Math.Pow(far, 5);
                // Half widths: at the edge, on the body's inner half and on the stem (on the straights it starts a little thicker).
                double wEdge = on ? 2.45 + .15 * turn : 2.7, wShoulder = on ? 2.75 + .5 * turn : 2.85, wStem = on ? .66 : 1.1, wStemEnd = on ? .38 : .36, cap = on ? 4 : 3;
                var up = p.Ny < 0 ? 1 : -1;
                var steps = new double[46];
                for (var i = 0; i < 41; i++) steps[i] = i / 40.0 * length;
                steps[41] = body - cap;
                steps[42] = body - cap * .7;
                steps[43] = body - cap * .4;
                steps[44] = body - cap * .15;
                steps[45] = body;
                Array.Sort(steps);
                _x0 = p.X + p.Nx * (hot ? 7 : 0);
                _y0 = p.Y + p.Ny * (hot ? 7 : 0);
                double bend = body + stem, x = _x0, y = _y0, was = 0, sx = 0, sy = 0, ex = 0, ey = 0;
                var back = new (double x, double y)[steps.Length];
                for (var i = 0; i < steps.Length; i++)
                {
                    var u = steps[i];
                    var g = Kit.Lerp(Kit.Lerp(outer, middle, Smooth(u, body * .25, body * .72)), end, Smooth(u, bend - 2, bend + tip * .45)) * Rad;
                    double dx = Math.Cos(g) * p.M, dy = Math.Sin(g) * up;
                    x += dx * (u - was);
                    y += dy * (u - was);
                    was = u;
                    if (u <= body)
                    {
                        sx = x;
                        sy = y;
                    }
                    if (u <= bend)
                    {
                        ex = x;
                        ey = y;
                    }
                    var room = Pitch * Math.Cos(p.F * Rad - g) * (on ? 1 - Math.Min(u, body) / R : 1); // the space between neighbours there: the dark gap never closes
                    var w = Math.Min(u < body ? room * .345 : 9,
                                     u <= body - cap ? Kit.Lerp(wEdge, wShoulder, Smooth(u, body * .08, body * .6))
                                     : u < body ? Kit.Lerp(wStem, wShoulder, 1 - Math.Pow((u - body + cap) / cap, 2.1))
                                     : u < bend ? Kit.Lerp(wStem, wStemEnd, (u - body) / stem) : Kit.Lerp(wStemEnd, 1, (u - bend) / tip));
                    _path.LineTo(x - dy * w, y + dx * w);
                    back[i] = (x + dy * w, y - dx * w);
                }
                for (var i = back.Length - 1; i >= 0; i--) _path.LineTo(back[i].x, back[i].y);
                _path.ClosePath();
                _x1 = x;
                _y1 = y;
                double runX = x - _x0, runY = y - _y0;
                double Along(double a, double b) => ((a - _x0) * runX + (b - _y0) * runY) / (runX * runX + runY * runY);
                _shoulder = Along(sx, sy);
                _stemEnd = Along(ex, ey);
                _soft = on ? Math.Pow(1 - k, 4) : 1;
                _side = on ? k : 0;
                // They fade away by the bottom bar.
                Dim = p.Ny > .99 && p.D > 0 ? Math.Pow(Kit.Clamp((Math.Abs(p.X - Cx) - Gap + 4) / 120), .8) : 1;
            }

            public double Dim { get; }
            public bool Straight => _at.F == 90;
            public SKRect Bounds => _path.Path.Bounds;

            public void Fill(Ctx c, LightInk o, double a, Mood mood)
            {
                c.GlobalAlpha = a;
                c.FillStyle = _inks[(int)mood] ??= Ink(o, mood);
                c.Fill(_path);
                c.GlobalAlpha = 1;
            }

            /// <summary>The colour changes along the frame: deeper at the ends, lively on the four curves, pale and beige at the top.</summary>
            private Gradient Ink(LightInk o, Mood mood)
            {
                SKColor edge, body, hip, stem, root;
                var warm = Kit.Mix(White, o.C2, .4);
                var off = mood == Mood.Off;
                if (mood == Mood.Cream)
                {
                    edge = o.Hot;
                    body = Kit.Mix(o.Hot, Cream, .55);
                    hip = Kit.Mix(Cream, White, .5);
                    stem = root = Cream;
                }
                else if (_hot || mood == Mood.Red)
                {
                    edge = Kit.Mix(o.Hot, Black, off ? .42 : .22);
                    body = off ? Kit.Mix(o.Hot, Black, .26) : o.Hot;
                    hip = off ? Kit.Mix(o.Hot, Black, .12) : Kit.Mix(o.Hot, warm, .42);
                    stem = Kit.Mix(o.Hot, warm, off ? .2 : .6);
                    root = off ? o.Hot : Kit.Mix(o.Hot, warm, .4);
                }
                else
                {
                    var turn = Math.Pow(Math.Sin(Kit.Clamp(_at.F / 90) * Math.PI), 1.5);
                    if (double.IsNaN(turn)) turn = 0; // the sine of a half turn comes out a hair under zero
                    var flat = _at.F < 90 ? Math.Pow(Kit.Clamp((_at.F - 55) / 35), 2) * .6 : .6 + .4 * Kit.Clamp(_at.D / 160);
                    var beige = Gray(Kit.Mix(o.C1, o.C2, off ? .16 : .36), off ? .2 : .34);
                    var main = Kit.Mix(Kit.Mix(Kit.Mix(o.C1, Black, .2 * (1 - flat)), Kit.Mix(Kit.Mix(o.C1, o.C2, .12), warm, .08), turn),
                                       _at.Ny > 0 ? Kit.Mix(beige, o.C1, .3) : beige, flat * .85);
                    edge = Kit.Mix(main, Black, .2);
                    body = Kit.Mix(main, Black, .03);
                    hip = Kit.Mix(main, warm, .1 + .24 * turn + .1 * flat + (off ? .08 : 0));
                    stem = Kit.Mix(main, warm, .36 + .3 * turn);
                    root = Kit.Mix(Kit.Mix(main, warm, .3 + .2 * turn), o.C2, .35 * _side);
                }
                if (mood == Mood.Head)
                {
                    var bright = Kit.Mix(Cream, White, .4);
                    edge = Kit.Mix(edge, bright, .2);
                    body = Kit.Mix(body, bright, .55);
                    hip = Kit.Mix(hip, bright, .9);
                    stem = Kit.Mix(stem, bright, .9);
                }
                double soft = _hot ? _soft * .45 : _soft, s = _shoulder, e = _stemEnd;
                return Gradient.Linear(_x0, _y0, _x1, _y1)
                    .Add(0, Kit.Rgba(edge, 1 - soft)).Add(s * .25, Kit.Rgba(Kit.Mix(edge, body, .5), 1 - .62 * soft)).Add(s * .5, Kit.Rgba(body, 1 - .26 * soft))
                    .Add(s * .74, Kit.Rgba(hip, 1 - .06 * soft)).Add(s * .94, hip)
                    .Add(s + .012, Kit.Rgba(stem, .82)).Add(Kit.Lerp(s, e, .6), Kit.Rgba(Kit.Mix(stem, root, .5), .52)).Add(e, Kit.Rgba(root, .26))
                    .Add(Kit.Lerp(e, 1, .35), Kit.Rgba(root, .13)).Add(Kit.Lerp(e, 1, .8), Kit.Rgba(root, 0)).Add(1, Kit.Rgba(root, 0));
            }

            /// <summary>Lets go of the gradients' native parts: they come back by themselves if used again.</summary>
            public void Rest()
            {
                foreach (var ink in _inks) ink?.Dispose();
            }

            public void Dispose()
            {
                Rest();
                _path.Path.Dispose();
            }
        }

        /// <summary>A step of the rev scale: from From to To (0–1), one blade on each side or a single one.</summary>
        private sealed class Step
        {
            public double From, To;
            public bool Hot;
            public Blade[] Blades = new Blade[0];
        }

        // ---- What is painted once ----

        /// <summary>A painted part of the picture and the pixel where it goes.</summary>
        private sealed class Sprite : IDisposable
        {
            private readonly Layer _picture;
            private readonly int _x, _y;

            /// <summary>Paints the part inside a box (in the drawing's units) for a picture like c's.</summary>
            public Sprite(Ctx c, SKRect box, Action<Ctx> draw)
            {
                var m = c.GetTransform();
                _x = Math.Max(0, (int)Math.Floor(box.Left * m.ScaleX + m.TransX) - 1);
                _y = Math.Max(0, (int)Math.Floor(box.Top * m.ScaleY + m.TransY) - 1);
                var right = Math.Min(c.Target.Width, (int)Math.Ceiling(box.Right * m.ScaleX + m.TransX) + 1);
                var bottom = Math.Min(c.Target.Height, (int)Math.Ceiling(box.Bottom * m.ScaleY + m.TransY) + 1);
                _picture = new Layer(Math.Max(1, right - _x), Math.Max(1, bottom - _y));
                var g = _picture.C;
                g.SetTransform(m.ScaleX, 0, 0, m.ScaleY, m.TransX - _x, m.TransY - _y);
                draw(g);
            }

            public void Put(Ctx c, double a = 1, string op = "source-over")
            {
                c.Save();
                c.SetTransform(1, 0, 0, 1, 0, 0);
                c.GlobalAlpha = a;
                c.Composite = op;
                c.DrawImage(_picture, _x, _y);
                c.Restore();
            }

            public void Dispose() => _picture.Dispose();
        }

        private static readonly SKRect Everything = new SKRect(0, 0, (float)Wide, (float)High);
        private static SKRect Box(double x, double y, double rx, double ry) => new SKRect((float)(x - rx), (float)(y - ry), (float)(x + rx), (float)(y + ry));

        /// <summary>The last few sets painted, since two boxes with other sizes or colours may take turns.</summary>
        private sealed class Shelf<TKey, T> where TKey : struct, IEquatable<TKey> where T : class, IDisposable
        {
            private const int Most = 6;
            private readonly List<(TKey key, T set)> _kept = new List<(TKey, T)>();

            public T? Find(TKey key)
            {
                for (var i = _kept.Count - 1; i >= 0; i--)
                    if (_kept[i].key.Equals(key))
                    {
                        var found = _kept[i];
                        if (i < _kept.Count - 1) // the one in use goes last, the oldest leaves first
                        {
                            _kept.RemoveAt(i);
                            _kept.Add(found);
                        }
                        return found.set;
                    }
                return null;
            }

            public T Keep(TKey key, T set)
            {
                if (_kept.Count >= Most)
                {
                    _kept[0].set.Dispose();
                    _kept.RemoveAt(0);
                }
                _kept.Add((key, set));
                return set;
            }
        }

        /// <summary>The blades of one engine, in one size and one set of colours.</summary>
        private sealed class Rim : IDisposable
        {
            private const int Bunch = 6;
            private readonly LightInk _o;
            private readonly bool _sweep;
            private readonly List<Step> _steps = new List<Step>();
            /// <summary>The straights at the bottom when a single scale sweeps: decoration, always unlit.</summary>
            private readonly List<Step> _idle = new List<Step>();
            private Sprite? _unlit, _unlitHot;
            /// <summary>The bunches of lit blades: what the lit layer is put together from when the revs fall.</summary>
            private readonly Sprite?[,] _bunches;

            // Whole layers, of the scene and the kind of picture noted here: both as they are at the shift, the back one with the
            // mist up to _mistTo and the light one with _litSteps steps lit.
            private Scene? _scene;
            private bool _deep;
            private Sprite? _hotGround, _red, _cream;
            private Layer? _ground, _lit;
            private double _mistTo;
            private int _litSteps;

            public Rim(LightInk o, double red, bool sweep)
            {
                _o = o.With(o.Font ?? ""); // a copy: what is painted later must have the colours of now
                _sweep = sweep;
                // The red zone has a pitch of its own, so it starts exactly at its place.
                int total = (int)Kit.Round((sweep ? 2 * (Side - Foot) : Side) / Pitch), hotOnes = Math.Max(3, (int)Kit.Round(total * (1 - red))), cold = total - hotOnes;
                for (var i = 0; i < total; i++)
                {
                    var hot = i >= cold;
                    double Start(int j) => hot ? red + (1 - red) * (j - cold) / hotOnes : red * j / cold;
                    double from = Start(i), to = Start(i + 1);
                    var blades = new Blade[sweep ? 1 : 2];
                    for (var side = 0; side < blades.Length; side++) blades[side] = new Blade(EdgeOf((from + to) / 2, sweep, side), hot);
                    _steps.Add(new Step { From = from, To = to, Hot = hot, Blades = blades });
                }
                if (sweep)
                    for (var s = Pitch / 2; s < Foot; s += Pitch)
                        _idle.Add(new Step { Blades = new[] { new Blade(EdgeAt(s, false), false), new Blade(EdgeAt(s, true), false) } });
                _bunches = new Sprite?[(total + Bunch - 1) / Bunch, 2];
            }

            private static SKRect Around(IEnumerable<Blade> blades)
            {
                var box = SKRect.Empty;
                foreach (var b in blades) box = box.IsEmpty ? b.Bounds : SKRect.Union(box, b.Bounds);
                return box;
            }

            private Sprite Paint(Ctx c, List<Blade> blades, Mood mood, Func<Blade, double> a) => new Sprite(c, Around(blades), g =>
            {
                foreach (var b in blades)
                {
                    b.Fill(g, _o, a(b), mood);
                    b.Rest();
                }
            });

            private static List<Blade> Of(IEnumerable<Step> steps) => steps.SelectMany(s => s.Blades).ToList();

            /// <summary>What stands behind the blades and whether the picture is the 3D one, where the unlit blades go with the lit ones.</summary>
            public void Within(Scene scene, bool deep)
            {
                if (_scene == scene && _deep == deep) return;
                DropLayers();
                _scene = scene;
                _deep = deep;
            }

            private void DropLayers()
            {
                foreach (var s in new[] { _hotGround, _red, _cream }) s?.Dispose();
                _ground?.Dispose();
                _lit?.Dispose();
                _hotGround = _red = _cream = null;
                _ground = _lit = null;
            }

            /// <summary>The blades off: the same drawing, like tinted glass. The red zone stands out by size and colour alone until the revs come near.</summary>
            private void Unlit(Ctx c) =>
                (_unlit ??= Paint(c, Of(_steps.Where(s => !s.Hot).Concat(_idle)), Mood.Off, b => b.Dim * (b.Straight ? .52 : .5))).Put(c);

            private void UnlitHot(Ctx c, double shift) =>
                (_unlitHot ??= Paint(c, Of(_steps.Where(s => s.Hot)), Mood.Off, b => b.Dim)).Put(c, Kit.Clamp(.46 + .34 * shift));

            private Layer LayerLike(Ctx c)
            {
                var layer = new Layer(c.Target.Width, c.Target.Height);
                layer.C.SetTransform(c.GetTransform());
                return layer;
            }

            /// <summary>Lays a whole layer down; over an empty picture, as a plain copy.</summary>
            private static void Lay(Ctx c, Layer layer, bool over = false)
            {
                c.Save();
                c.SetTransform(1, 0, 0, 1, 0, 0);
                c.Composite = over ? "source-over" : "copy";
                c.DrawImage(layer, 0, 0);
                c.Restore();
            }

            // -- The light layer --

            public void Lit(Ctx c, bool full, bool flash, double now, double shift)
            {
                if (_deep) UnlitHot(c, shift);
                if (full)
                {
                    if (flash) (_cream ??= AllLit(c, Mood.Cream)).Put(c, op: _deep ? "source-over" : "copy");
                    else (_red ??= AllLit(c, Mood.Red)).Put(c, op: _deep ? "source-over" : "copy");
                    return;
                }
                var whole = 0;
                while (whole < _steps.Count && now >= _steps[whole].To) whole++;
                if (_lit == null || whole < _litSteps)
                {
                    if (_lit == null) _lit = LayerLike(c);
                    else _lit.Wipe();
                    Under(_lit.C);
                    for (_litSteps = 0; _litSteps + Bunch <= whole; _litSteps += Bunch)
                        for (var side = 0; side < _steps[0].Blades.Length; side++) BunchOf(c, _litSteps, side).Put(_lit.C);
                }
                for (; _litSteps < whole; _litSteps++)
                    foreach (var b in _steps[_litSteps].Blades) b.Fill(_lit.C, _o, b.Dim, Mood.Lit);
                Lay(c, _lit, _deep);
                // The one being lit, and the last ones, which shine whiter.
                for (var i = Math.Min(whole, _steps.Count - 1); i >= 0; i--)
                {
                    var step = _steps[i];
                    double a = Kit.Clamp((now - step.From) / (step.To - step.From)), head = Kit.Clamp(1 - (now - step.To) / .022);
                    if (head <= 0) break;
                    if (a <= .01) continue;
                    foreach (var b in step.Blades)
                    {
                        if (i == whole) b.Fill(c, _o, a * b.Dim, Mood.Lit);
                        b.Fill(c, _o, a * head * b.Dim, Mood.Head);
                    }
                }
            }

            /// <summary>What lies under the lit blades in their layer.</summary>
            private void Under(Ctx c)
            {
                if (_deep) Unlit(c);
                _scene!.Halo(c);
            }

            private Sprite AllLit(Ctx c, Mood mood) => new Sprite(c, Everything, g =>
            {
                Under(g);
                foreach (var b in Of(_steps))
                {
                    b.Fill(g, _o, b.Dim, mood);
                    b.Rest();
                }
            });

            private Sprite BunchOf(Ctx c, int first, int side)
            {
                var kept = _bunches[first / Bunch, side];
                if (kept != null) return kept;
                var blades = new List<Blade>();
                for (var i = first; i < first + Bunch; i++) blades.Add(_steps[i].Blades[side]);
                return _bunches[first / Bunch, side] = Paint(c, blades, Mood.Lit, b => b.Dim);
            }

            // -- The back layer --

            /// <summary>
            /// The air and, over it, a wide mist of the colour along the lit part, the light of the curves and the unlit blades.
            /// The mist is the dearest thing here and only its end moves with the revs, so the picture is kept and each time only
            /// what is around that end is painted again.
            /// </summary>
            public void Ground(Ctx c, bool full, double now, double shift)
            {
                if (full)
                    (_hotGround ??= new Sprite(c, Everything, g => Compose(g, Everything, 0, 1, true, true, true))).Put(c, op: "copy");
                else
                {
                    if (_ground == null)
                    {
                        _ground = LayerLike(c);
                        Refresh(Everything, 0, now, true, true);
                    }
                    else if (Math.Abs(now - _mistTo) > .0004) Follow(now);
                    Lay(c, _ground);
                }
                if (!_deep) UnlitHot(c, shift);
            }

            private void Follow(double now)
            {
                double from = Math.Min(now, _mistTo), to = Math.Max(now, _mistTo);
                // Down there the mist's beginning moves too; and the box of a long jump takes in much of what comes before it.
                if (from < (_sweep ? .03 : .1625) || to - from > .12) from = 0;
                var left = WithCorners(Near(from, to, 0), 0, now, ref from);
                if (_sweep)
                {
                    Refresh(WithCorners(left, 1, now, ref from), from, now, true, false);
                    return;
                }
                var right = WithCorners(Near(from, to, 1), 1, now, ref from);
                if (left.IntersectsWith(right)) Refresh(SKRect.Union(left, right), from, now, true, true);
                else
                {
                    Refresh(left, from, now, true, false);
                    Refresh(right, from, now, false, true);
                }
            }

            /// <summary>The box grown to the curves of one side whose light changes too, and "from" brought back to the first of them.</summary>
            private SKRect WithCorners(SKRect box, int side, double now, ref double from)
            {
                for (var i = side; i < 4; i += 2)
                {
                    if (Scene.CornerLight(i, now, _sweep) == Scene.CornerLight(i, _mistTo, _sweep)) continue;
                    box = SKRect.Union(box, Scene.CornerBox(i));
                    from = Math.Min(from, Scene.CornerPlace(i, _sweep));
                }
                return box;
            }

            /// <summary>The box the mist reaches from one place of the scale to another, on one side.</summary>
            private SKRect Near(double from, double to, int side)
            {
                const double reach = 70; // half the widest stroke, and some
                var steps = (int)Math.Ceiling((to - from) * Side / 12) + 1;
                var box = SKRect.Empty;
                for (var i = 0; i <= steps; i++)
                {
                    var p = EdgeOf(Kit.Lerp(from, to, i / (double)steps), _sweep, side);
                    var around = Box(p.X, p.Y, reach, reach);
                    box = i == 0 ? around : SKRect.Union(box, around);
                }
                return box;
            }

            /// <summary>Paints a box of the kept back layer again, for the revs of now. "left" and "right": the sides whose mist reaches into it.</summary>
            private void Refresh(SKRect box, double from, double now, bool left, bool right)
            {
                var g = _ground!.C;
                var m = g.GetTransform();
                g.Save();
                g.SetTransform(1, 0, 0, 1, 0, 0);
                // Whole pixels, so nothing is painted by halves at the box's edge.
                g.G.ClipRect(new SKRect((float)Math.Floor(box.Left * m.ScaleX + m.TransX), (float)Math.Floor(box.Top * m.ScaleY + m.TransY),
                                        (float)Math.Ceiling(box.Right * m.ScaleX + m.TransX), (float)Math.Ceiling(box.Bottom * m.ScaleY + m.TransY)));
                g.SetTransform(m);
                // The mist must be right up to the farthest stroke that still touches the box.
                Compose(g, box, Math.Max(0, from - 300 / (_sweep ? 2 * (Side - Foot) : Side)), now, left, right, false);
                g.Restore();
                _mistTo = now;
            }

            private void Compose(Ctx g, SKRect box, double since, double now, bool left, bool right, bool full)
            {
                _scene!.Air(g).Put(g, op: "copy");
                if (now > .03) Mist(g, since, now, box, left, right, full ? _o.Hot : Kit.Mix(Pure(_o.C1), Black, .36), full ? .3 : .13);
                _scene.Corners(g, full, now, _sweep);
                if (_deep) _scene.Glass(g);
                else Unlit(g);
            }

            /// <summary>Strokes piled up, from the widest to the narrowest. Only what falls in the box has to come out right, from "since" on.</summary>
            private void Mist(Ctx c, double since, double to, SKRect box, bool left, bool right, SKColor colour, double a)
            {
                const int n = 18;
                box.Inflate(12, 12);
                Veil(c, g =>
                {
                    g.G.ClipRect(box);
                    g.LineCap = "round";
                    g.LineJoin = "miter"; // the line hardly bends from point to point: the same as round, and quicker
                    g.StrokeStyle = Kit.Rgba(colour, 1.7 / n);
                    for (var i = 1; i <= n; i++)
                    {
                        // Each stroke starts at a place of its own, so the mist dissolves by the bar.
                        var from = Math.Max(since, _sweep ? 0 : Math.Min(.01 + .12 * (i * 7 % n) / n, to * .8));
                        if (from > to) from = to;
                        // Widths along a cosine: it falls slowly, without an edge.
                        g.LineWidth = 136 * Math.Acos(Math.Sqrt((i - .5) / n)) / (Math.PI / 2);
                        g.BeginPath();
                        if (left) Along(g, 0, from, to, false);
                        if (!_sweep && right)
                        {
                            if (to <= .97 && left)
                            {
                                g.Stroke();
                                g.BeginPath();
                            }
                            Along(g, 1, from, to, to > .97); // full: a single stroke, without a seam at the top
                        }
                        g.Stroke();
                    }
                }, a, n: 2, fine: .25);
            }

            private void Along(Ctx g, int side, double from, double to, bool back)
            {
                var steps = Math.Max(2, (int)Math.Ceiling((to - from) * 48));
                for (var j = 0; j <= steps; j++)
                {
                    var p = EdgeOf(Kit.Lerp(from, to, (back ? steps - j : j) / (double)steps), _sweep, side);
                    g.LineTo(p.X - p.Nx * 4, p.Y - p.Ny * 4);
                }
            }

            public void Dispose()
            {
                foreach (var s in _steps.Concat(_idle))
                    foreach (var b in s.Blades) b.Dispose();
                foreach (var s in new[] { _unlit, _unlitHot }.Concat(_bunches.Cast<Sprite?>())) s?.Dispose();
                DropLayers();
            }
        }

        // ---- Mist and air ----

        private static readonly Layer?[] Spares = new Layer?[3];

        /// <summary>
        /// Paints on a picture of its own and lays the result down at once: with an opacity, or cutting (op). A "fine" under 1
        /// paints small and enlarges: good for what is soft anyway.
        /// </summary>
        private static void Veil(Ctx c, Action<Ctx> draw, double a = 1, string op = "source-over", int n = 0, double fine = 1)
        {
            int width = c.Target.Width, height = c.Target.Height, w = (int)Math.Ceiling(width * fine), h = (int)Math.Ceiling(height * fine);
            var m = c.GetTransform();
            double kx = w / (double)width, ky = h / (double)height;
            var spare = Spares[n] ??= new Layer(w, h);
            if (!spare.Fit(w, h)) spare.Wipe();
            var g = spare.C;
            g.Save();
            g.SetTransform(m.ScaleX * kx, 0, 0, m.ScaleY * ky, m.TransX * kx, m.TransY * ky);
            draw(g);
            g.Restore();
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.GlobalAlpha = a;
            c.Composite = op;
            c.DrawImage(spare, 0, 0, width, height);
            c.Restore();
        }

        /// <summary>A pill whose colour depends only on the distance to its middle line.</summary>
        private static void Pill(Ctx c, (double d, SKColor colour, double a)[] stops)
        {
            var far = stops[stops.Length - 1].d;
            var m = c.GetTransform();
            double Snap(double x) => (Kit.Round(x * m.ScaleX + m.TransX) - m.TransX) / m.ScaleX;
            double xl = Snap(Cx - A), xr = Snap(Cx + A);
            Gradient Filled(Gradient g)
            {
                foreach (var (d, colour, a) in stops) g.Add(d / far, Kit.Rgba(colour, a));
                return g;
            }
            c.FillStyle = Filled(c.CreateRadialGradient(xl, Cy, 0, xl, Cy, far));
            c.FillRect(xl - far, Cy - far, far, 2 * far);
            c.FillStyle = Filled(c.CreateRadialGradient(xr, Cy, 0, xr, Cy, far));
            c.FillRect(xr, Cy - far, far, 2 * far);
            var middle = c.CreateLinearGradient(0, Cy - far, 0, Cy + far);
            foreach (var (d, colour, a) in stops) middle.Add(.5 - d / far / 2, Kit.Rgba(colour, a)).Add(.5 + d / far / 2, Kit.Rgba(colour, a));
            c.FillStyle = middle;
            c.FillRect(xl, Cy - far, xr - xl, 2 * far);
        }

        private static void Glow(Ctx c, double x, double y, double rx, double ry, SKColor colour, double a)
        {
            c.Save();
            c.Translate(x, y);
            c.Scale(1, ry / rx);
            var g = c.CreateRadialGradient(0, 0, 0, 0, 0, rx);
            for (var i = 0; i <= 12; i++) g.Add(i / 12.0, Kit.Rgba(colour, a * Math.Pow(.5 + .5 * Math.Cos(Math.PI * i / 12), 1.25)));
            c.FillStyle = g;
            c.BeginPath();
            c.Arc(0, 0, rx, 0, Kit.Tau);
            c.Fill();
            c.Restore();
        }

        /// <summary>The reflection on the floor, with soft ends.</summary>
        private static void Mirror(Ctx c, double x, double w, SKColor colour, double a)
        {
            c.FillStyle = c.CreateLinearGradient(0, Bar + 5, 0, Bar + 56)
                .Add(0, Kit.Rgba(colour, a * .1)).Add(.16, Kit.Rgba(colour, a)).Add(.45, Kit.Rgba(colour, a * .42)).Add(1, Kit.Rgba(colour, 0));
            foreach (var e in MirrorEnds) c.FillRect(x - e, Bar + 5, w + 2 * e, 51);
        }

        /// <summary>What stands still around the blades, in one size and one look.</summary>
        private sealed class Scene : IDisposable
        {
            private const double CrescentR = 128, CrescentHalf = 50 * Rad;
            private readonly LightInk _o;
            private readonly bool _clean;
            private Sprite? _air, _glass, _halo, _middle;
            private readonly Sprite?[] _crescents = new Sprite?[2];
            private readonly Sprite?[,] _corners = new Sprite?[2, 4];

            public Scene(LightInk o, bool clean)
            {
                _o = o.With(o.Font ?? ""); // a copy: what is painted later must have the colours of now
                _clean = clean;
            }

            public void Dispose()
            {
                foreach (var s in new[] { _air, _glass, _halo, _middle }.Concat(_crescents).Concat(_corners.Cast<Sprite?>())) s?.Dispose();
            }

            // -- Back --

            public Sprite Air(Ctx c) => _air ??= new Sprite(c, Everything, Atmosphere);

            private void Atmosphere(Ctx c)
            {
                var o = _o;
                SKColor deep = Kit.Mix(Night, o.C1, .12), rim = Kit.Mix("#080205", Pure(o.C1), .15);
                SKColor Lighter(double v) => Kit.Mix(rim, Kit.Mix(Pure(o.C1), Black, .35), v);
                var k = Kit.Lerp(.4, _clean ? .92 : 1, Math.Min(1, o.Shade)); // no shade: nearly light alone
                // Dark glass inside, which ends at the root of the blades; from there out, only light of the colour.
                var inside = _clean ? .55 : .68;
                double Tail(int i) => .5 + .5 * Math.Cos(Math.PI * i / 8);
                var stops = new List<(double, SKColor, double)>
                {
                    (0, deep, (inside - .06) * k), (46, deep, inside * k), (96, deep, (inside + .02) * k), (134, rim, .74 * k), (160, rim, .7 * k), (172, Lighter(.06), .54 * k),
                };
                for (var i = 0; i < 9; i++) stops.Add((182 + i * 7, Lighter(.1 + .05 * i), .5 * k * Math.Pow(Tail(i), 1.1)));
                Pill(c, stops.ToArray());
                if (_clean)
                {
                    foreach (var x in Sides) Glow(c, x, Cy + 6, 170, 110, deep, .4 * k);
                    return;
                }
                Veil(c, g =>
                {
                    Glow(g, Cx, Cy - 66, 600, 124, Kit.Mix(Dusk, o.C1, .2), .34); // sky: colder above, warm by the horizon
                    Glow(g, Cx, Ground - 4, 660, 160, Kit.Mix(o.C1, o.C2, .6), .48);
                    Glow(g, Cx, Ground + 12, 440, 66, Kit.Mix(o.C2, o.C1, .25), .4);
                    Veil(g, q => // the floor starts on a soft ramp and fades to the sides
                    {
                        Glow(q, Cx, Ground + 4, 500, 96, Kit.Mix(deep, o.C1, .36), .78);
                        var ramp = q.CreateLinearGradient(0, Ground - 8, 0, Ground + 14);
                        for (var i = 0; i <= 8; i++) ramp.Add(i / 8.0, Kit.Rgba(Black, Smooth(i / 8.0)));
                        q.Composite = "destination-in";
                        q.FillStyle = ramp;
                        q.FillRect(0, 0, Wide, High);
                    }, n: 1);
                    // It ends softly, at the root of the blades.
                    var mask = new (double, SKColor, double)[10];
                    mask[0] = (0, Black, 1);
                    for (var i = 0; i < 9; i++) mask[i + 1] = (98 + i * 9, Black, Tail(i));
                    Veil(g, q => Pill(q, mask), op: "destination-in", n: 1);
                });
            }

            /// <summary>The four curves are the frame's hottest places: a light of the colour behind the lit blades.</summary>
            public void Corners(Ctx c, bool full, double now, bool sweep)
            {
                for (var i = 0; i < 4; i++)
                {
                    var lit = CornerLight(i, now, sweep);
                    if (lit > 0) Corner(c, full, i).Put(c, lit);
                }
            }

            /// <summary>The curves by number: the lower two, then the upper two; the even ones on the left.</summary>
            private static double CornerAt(int i) => Foot + ArcLength * (i < 2 ? .24 : .76);

            /// <summary>Where on the rev scale.</summary>
            public static double CornerPlace(int i, bool sweep)
            {
                double s = CornerAt(i), half = (s - Foot) / 2 / (Side - Foot);
                return sweep ? i % 2 == 1 ? 1 - half : half : s / Side;
            }

            public static double CornerLight(int i, double now, bool sweep)
            {
                var p = CornerPlace(i, sweep);
                return Smooth(now, p - .05, p + .05);
            }

            public static SKRect CornerBox(int i)
            {
                var q = EdgeAt(CornerAt(i), i % 2 == 1);
                return Box(q.X - q.Nx * 26, q.Y - q.Ny * 26, 120, 120);
            }

            private Sprite Corner(Ctx c, bool full, int i)
            {
                var kept = _corners[full ? 1 : 0, i];
                if (kept != null) return kept;
                var colour = full ? _o.Hot : Kit.Mix(Pure(_o.C1), Black, .1);
                var box = CornerBox(i);
                return _corners[full ? 1 : 0, i] = new Sprite(c, box, g => Glow(g, box.MidX, box.MidY, 120, 120, colour, .2));
            }

            /// <summary>In 3D: a thread of glass outside and a thin reflection along the top.</summary>
            public void Glass(Ctx c) => (_glass ??= new Sprite(c, Everything, g =>
            {
                void Outline(double r)
                {
                    g.BeginPath();
                    g.RoundRect(Cx - A - r, Cy - r, 2 * (A + r), 2 * r, r);
                    g.Stroke();
                }
                g.StrokeStyle = g.CreateLinearGradient(0, Cy - R, 0, Cy + R).Add(0, Kit.Rgba(White, .2)).Add(.4, Kit.Rgba(_o.C1, .12)).Add(1, Kit.Rgba(_o.C1, .04));
                g.LineWidth = 1.4;
                Outline(R + 11);
                g.LineWidth = 6;
                g.GlobalAlpha = .14;
                Outline(R + 6);
            })).Put(c);

            // -- Light --

            /// <summary>Clear air around the speed.</summary>
            public void Halo(Ctx c) => (_halo ??= new Sprite(c, Box(Cx, Axis - 6, 250, 124), g => Glow(g, Cx, Axis - 6, 250, 124, _o.Ink, .12))).Put(c);

            /// <summary>The golden crescents, and what is always in the middle: the bar's track with its reflection and the dashes by the speed.</summary>
            public void Crescents(Ctx c)
            {
                for (var i = 0; i < 2; i++) (_crescents[i] ??= CrescentOf(c, Ends[i])).Put(c);
                (_middle ??= new Sprite(c, new SKRect((float)(Cx - Dash - 13), (float)(Axis - 1), (float)(Cx + Dash + 13), (float)(Bar + 56)), g =>
                {
                    g.FillStyle = Kit.Rgba(Kit.Mix(_o.Ink, _o.C2, .12), .28);
                    g.FillRect(Cx - Half, Bar - .9, 2 * Half, 1.8);
                    Mirror(g, Cx - Half, 2 * Half, Kit.Mix(_o.C1, White, .15), .03);
                    g.FillStyle = Kit.Rgba(Kit.Mix(Kit.Mix(_o.C1, _o.C2, .55), _o.Ink, .3), .65);
                    foreach (var d in Ends) g.FillRect(Cx + d * Dash - 13, Axis - .8, 26, 1.6);
                })).Put(c);
            }

            private Sprite CrescentOf(Ctx c, int dir)
            {
                double x = Cx + dir * (A + R - 79 - CrescentR), y = CrescentR * Math.Sin(CrescentHalf), near = x + dir * 20, far = x + dir * (CrescentR + 34);
                var box = new SKRect((float)Math.Min(near, far), (float)(Cy - y), (float)Math.Max(near, far), (float)(Cy + y));
                return new Sprite(c, box, g => Crescent(g, dir, x, y));
            }

            /// <summary>A warm thread that thins at its ends, with a wide soft aura the stems pass through. y: half its height.</summary>
            private void Crescent(Ctx c, int dir, double x, double y)
            {
                var o = _o;
                const double r = CrescentR;
                var middle = dir > 0 ? 0 : Math.PI;
                Gradient Fade(Ctx q, SKColor colour, double a, params (double p, double v)[] stops)
                {
                    var l = q.CreateLinearGradient(0, Cy - y, 0, Cy + y);
                    foreach (var (p, v) in stops) l.Add(p, Kit.Rgba(colour, a * v));
                    return l;
                }
                // The aura: a ring in a gradient, faded up and down.
                Veil(c, g =>
                {
                    var ring = g.CreateRadialGradient(x, Cy, r - 38, x, Cy, r + 34);
                    for (var i = 0; i <= 16; i++)
                    {
                        var v = Math.Exp(-Math.Pow((i / 16.0 - .53) / .17, 2)) * Smooth(1 - Math.Abs(i / 8.0 - 1), 0, .3);
                        ring.Add(i / 16.0, Kit.Rgba(Kit.Mix(Kit.Mix(o.C1, o.C2, .5), o.C2, v), .62 * v));
                    }
                    g.FillStyle = ring;
                    g.FillRect(x + (dir > 0 ? 20 : -r - 34), Cy - y, r + 14, 2 * y);
                    g.Composite = "destination-in";
                    g.FillStyle = Fade(g, Black, 1, (0, 0), (.15, .16), (.32, .62), (.5, 1), (.68, .62), (.85, .16), (1, 0));
                    g.FillRect(0, 0, Wide, High);
                });
                void Lens(double w, SKColor colour, double a)
                {
                    c.FillStyle = Fade(c, colour, a, (0, 0), (.18, .4), (.5, 1), (.82, .4), (1, 0));
                    c.BeginPath();
                    for (var s = 1; s >= -1; s -= 2)
                        for (var i = 0; i <= 36; i++)
                        {
                            double u = (i / 18.0 - 1) * s, q = middle + CrescentHalf * u, e = r + s * w * (1 - u * u) / 2;
                            c.LineTo(x + Math.Cos(q) * e, Cy + Math.Sin(q) * e);
                        }
                    c.Fill();
                }
                for (var i = 0; i < 10; i++) Lens(10.5 - i, Kit.Mix(o.C2, White, .045 * i), .15);
                Lens(1.8, Kit.Mix(o.C2, White, .55), .6);
            }
        }

        // ---- Text: light, without an outline or a shadow ----

        private struct Pen
        {
            public Pen(SKColor colour)
            {
                Colour = To = colour;
                Weight = 400;
                Stretch = 1.06;
                Alpha = 1;
                Thin = Skew = Track = Max = 0;
            }

            /// <summary>From the top of the figures to their foot.</summary>
            public SKColor Colour, To;
            public int Weight;
            /// <summary>Thin takes that much off the stroke; Max is the widest it may be (0: any).</summary>
            public double Thin, Skew, Stretch, Track, Alpha, Max;
        }

        private static void Write(Ctx c, string s, double x, double y, double size, in Pen pen)
        {
            c.Save();
            c.Translate(x, y);
            c.Transform(pen.Stretch, 0, -pen.Skew, 1, 0, 0);
            c.Font(pen.Weight, size, "Saira");
            c.TextAlign = "center";
            c.LetterSpacing = pen.Track;
            var h = c.Ascent("0");
            if (pen.Max > 0)
            {
                var w = c.MeasureText(s) * pen.Stretch;
                if (w > pen.Max) c.Scale(pen.Max / w, pen.Max / w);
            }
            if (pen.Colour == pen.To) c.FillStyle = Kit.Rgba(pen.Colour, pen.Alpha);
            else c.FillStyle = c.CreateLinearGradient(0, -h / 2, 0, h / 2).Add(0, Kit.Rgba(pen.Colour, pen.Alpha)).Add(1, Kit.Rgba(pen.To, pen.Alpha));
            c.FillText(s, pen.Track / 2, h / 2);
            if (pen.Thin > 0)
            {
                c.Composite = "destination-out";
                c.LineWidth = pen.Thin;
                c.LineJoin = "round";
                c.StrokeStyle = Black;
                c.StrokeText(s, pen.Track / 2, h / 2);
            }
            c.Restore();
        }

        private static double Cell(char ch) => ch >= '0' && ch <= '9' ? .66 : ch == '+' ? .62 : .3;

        private static double CellsOf(string model)
        {
            double sum = 0;
            foreach (var ch in model) sum += Cell(ch);
            return sum;
        }

        /// <summary>How many figures each number last showed, by its spot and the picture's width (two boxes may take turns).</summary>
        private readonly Dictionary<(int spot, int width), int> _held = new Dictionary<(int, int), int>();

        /// <summary>
        /// A whole number changes place only when it gains or loses a figure; to lose one it waits to fall 2 more, so nothing
        /// shakes while it rests at 99 or 100.
        /// </summary>
        private int Figures(string s, int spot, int width)
        {
            var key = (spot, width);
            var n = s.Length;
            if (_held.TryGetValue(key, out var was) && was == n + 1 && long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= Math.Pow(10, n) - 2) n++;
            if (was == n) return n;
            if (_held.Count > 60) _held.Clear();
            _held[key] = n;
            return n;
        }

        /// <summary>
        /// A number in fixed cells: "model" is the widest text it may be, so neither the size nor the place changes with the
        /// value. The sign hangs on the left: the figures are what is centred.
        /// </summary>
        private void Cells(Ctx c, string s, string model, double x, double y, double size, int spot, in Pen pen)
        {
            var whole = model.Trim('0').Length == 0;
            var signed = model[0] == '+';
            var shown = whole ? Math.Min(model.Length, Figures(s, spot, c.Target.Width)) : signed ? model.Length : Math.Min(model.Length, s.Length);
            var m = shown == model.Length ? model : model.Substring(model.Length - shown);
            s = s.PadLeft(m.Length);
            var at = x - (CellsOf(m) + (signed ? Cell('+') : 0)) * size / 2;
            for (var i = 0; i < m.Length; i++)
            {
                var w = Cell(m[i]) * size;
                if (s[i] != ' ') Write(c, s[i].ToString(), at + w / 2, y, size, pen);
                at += w;
            }
        }

        /// <summary>A whole number, never below zero (an engine that holds the car back has a negative power).</summary>
        private static string Whole(double v) => Kit.Round(Math.Max(0, v)).ToString("0", CultureInfo.InvariantCulture);

        // ---- The fields on the sides ----

        // The two fields show what the player put in them, also without a lap (the owner, 2026-12-21: in free roam the delta
        // gave its place to the boost); a lap piece then shows its empty mark.

        private void Field(LightLayer layer, Ctx c, string id, int side, LightState t, LightInk o)
        {
            if (layer == LightLayer.Back) return;
            var x = Sides[side];
            var front = layer == LightLayer.Front;
            // Top to bottom, from the first colour to the second.
            var pen = new Pen(Kit.Mix(o.C1, o.Ink, .62)) { To = Kit.Mix(o.C2, o.Ink, .66), Thin = .8 };
            switch (id)
            {
                case "marcha":
                    if (!front) return;
                    if (t.ShiftNow) pen.Colour = pen.To = o.Hot;
                    pen.Skew = Slant;
                    pen.Max = 84;
                    Write(c, t.Gear, x, Axis, 78, pen);
                    return;
                case "potencia":
                case "velocidade":
                case "turbo":
                case "giro":
                case "delta":
                case "volta":
                    if (front) Number(c, id, side, x, t, o, pen);
                    return;
                // Pieces drawn with a value: the piece loses its text and the value comes in this model's lettering.
                case "forcag":
                    // Two decimals and "G", as the G-force box writes it (C11 of the 2026-12-21 sweep).
                    if (front) Write(c, Kit.Fixed(Math.Sqrt(t.Gx * t.Gx + t.Gz * t.Gz), 2) + " G", x, Cy + 56, 32, pen);
                    else Own(c, id, side, 118, 20, t, o.With(Wordless()));
                    return;
                case "inclinacao":
                    if (front) Write(c, (t.Bank > .5 ? "+" : t.Bank < -.5 ? "−" : "") + Whole(Math.Abs(t.Bank)) + "°", x, Cy, 32, pen);
                    else Own(c, id, side, 124, 0, t, o.With(Wordless()));
                    return;
                case "drift":
                    if (front) Write(c, Whole(Math.Abs(t.Drift)) + "°", x, Cy, 34, pen);
                    else Own(c, id, side, 120, 0, t, o.With(Wordless()));
                    return;
                default:
                    if (!front) Own(c, id, side, 124, 0, t, o);
                    return;
            }
        }

        private static void Own(Ctx c, string id, int side, double box, double up, LightState t, LightInk o) =>
            Kit.Piece(c, id, Sides[side] - box / 2, Cy - box / 2 - up, box, box, t, o, SideKeys[side]);

        /// <summary>The pieces that are only a number, in the centre's lettering, with the unit under it.</summary>
        private void Number(Ctx c, string id, int side, double x, LightState t, LightInk o, Pen pen)
        {
            string s, model, unit;
            SKColor? colour = null;
            switch (id)
            {
                case "potencia":
                    s = Whole(t.Power);
                    model = new string('0', Math.Max(s.Length, Whole(Math.Max(100, t.PowerMax)).Length));
                    unit = o.PowerName;
                    break;
                case "velocidade":
                    s = Whole(Math.Min(999, t.Speed * o.Unit));
                    model = "000";
                    unit = o.UnitName;
                    break;
                case "turbo":
                    var blown = t.BoostMax > 0;
                    s = blown ? Kit.Fixed(Math.Max(0, t.Boost), o.BoostPlaces) : " – ";
                    // psi takes two figures, kPa three and no decimals (Settings › Unidades)
                    model = !blown ? " – " : o.BoostPlaces == 0 ? Math.Max(t.Boost, t.BoostMax) >= 99.5 ? "000" : "00" : Math.Max(t.Boost, t.BoostMax) >= 9.95 ? "00,0" : "0,0";
                    unit = blown ? o.BoostName : "turbo";
                    break;
                case "giro":
                    var rpm = Kit.Round(Math.Max(0, t.Rpm) / 50) * 50;
                    s = rpm.ToString("#,0", CultureInfo.InvariantCulture);
                    if (Kit.Portuguese) s = s.Replace(',', '.');
                    model = Math.Max(rpm, t.MaxRpm) >= 10000 ? "00.000" : "0.000";
                    unit = "rpm";
                    if (t.Rpm >= t.Red) colour = o.Hot;
                    break;
                case "delta":
                    // Without a lap to compare, an empty delta in the main colour (the owner, 2026-12-21).
                    s = Kit.Gap(t.Delta, o);
                    model = t.Delta == null ? " – " : Kit.GapModel(s);
                    var tag = Kit.RefTag(t.DeltaRef);
                    unit = tag.Length > 0 ? tag : "delta";
                    if (t.Delta is double delta && !Kit.GapIsZero(delta, o)) colour = Kit.GapColour(delta, o, o.Ink);
                    break;
                default:
                    if (!(t.LapTime is double lap))
                    {
                        s = model = " – ";
                        unit = Kit.Say("volta", "lap");
                        break;
                    }
                    s = Kit.Clock(lap);
                    var tall = s.Length > 6; // no tenths from ten minutes on
                    if (tall) s = s.Substring(0, s.Length - 2);
                    model = !tall ? "0:00,0" : s.Length > 5 ? "000:00" : "00:00";
                    unit = Kit.Say("volta", "lap");
                    break;
            }
            if (colour is SKColor own)
            {
                pen.Colour = Kit.Mix(own, White, .5);
                pen.To = Kit.Mix(own, White, .2);
            }
            Cells(c, s, model, x, Axis, Kit.Clamp(Math.Floor(105 / CellsOf(model)), 29, 44), side, pen);
            Write(c, unit, x, Axis + 37, 29 * o.TextScale, new Pen(Tinted(o, .62)) { Alpha = .88, Max = 150 });
        }

        private static void Slab(Ctx c, double x, double y, double w, double h, double k = .5)
        {
            var e = h * k / 2;
            c.BeginPath();
            c.MoveTo(x - w / 2 + e, y - h / 2);
            c.LineTo(x + w / 2 + e, y - h / 2);
            c.LineTo(x + w / 2 - e, y + h / 2);
            c.LineTo(x - w / 2 - e, y + h / 2);
            c.ClosePath();
            c.Fill();
        }

        // ---- A piece without its text ----

        private const string NoLetters = "Saira without ink";
        private static bool _wordless;

        /// <summary>
        /// A typeface whose letters have the usual widths and no ink, for the pieces whose value this model writes itself: there
        /// is no way to ask a piece to leave its text out, but it does use the typeface it is told. It is Saira with the table of
        /// outlines emptied, handed over the one time <see cref="Faces"/> asks for it.
        /// </summary>
        private static string Wordless()
        {
            if (_wordless) return NoLetters;
            _wordless = true;
            var usual = Faces.Source;
            var me = Thread.CurrentThread;
            Faces.Source = name => Thread.CurrentThread == me ? Inkless(usual(name)) : usual(name);
            try
            {
                for (var weight = 300; weight <= 700; weight += 100) Faces.Width(NoLetters, weight, "0");
            }
            finally
            {
                Faces.Source = usual;
            }
            return NoLetters;
        }

        private static Stream? Inkless(Stream? font)
        {
            if (font == null) return null;
            var all = new MemoryStream();
            using (font) font.CopyTo(all);
            var b = all.ToArray();
            int Read(int at, int bytes)
            {
                var v = 0;
                for (var i = 0; i < bytes; i++) v = v << 8 | b[at + i];
                return v;
            }
            // Every entry of "loca" at the same place: every letter is empty.
            for (int i = 0, n = Read(4, 2); i < n; i++)
            {
                var entry = 12 + 16 * i;
                if (b[entry] == 'l' && b[entry + 1] == 'o' && b[entry + 2] == 'c' && b[entry + 3] == 'a') Array.Clear(b, Read(entry + 8, 4), Read(entry + 12, 4));
            }
            return new MemoryStream(b);
        }
    }
}
