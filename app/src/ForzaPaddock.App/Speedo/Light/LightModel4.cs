using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// "Anel de fios": a ring of very fine wires that lights up in a wave at the revs of now. The revs run clockwise, a
    /// capsule (boost, power or pedals) takes one lower side and the gears stand at the foot of the ring.
    /// </summary>
    internal sealed class WireRingModel : LightModel
    {
        private const double Size = 580, Mid = Size / 2, Rad = Math.PI / 180;
        /// <summary>The ring at rest (outside, inside), how far the wave opens outwards and inwards, and how far the needle passes the edge.</summary>
        private const double Outer = 246, Inner = 206, Up = 5, Down = 11, NeedleOut = 8;
        /// <summary>The radius of the thousands, the rim of the glass, and the gap from the ring to the red zone's line.</summary>
        private const double NumberRadius = 175, Rim = 277, Edge = 5;
        /// <summary>In degrees: the gap between the parts, the capsule's opening, the wave's length behind and ahead.</summary>
        private const double Gap = 4.5, Side = 41, Behind = 36, Ahead = 20;
        /// <summary>How far the ring's slices reach past its ends, so the first and last wires come whole (radians).</summary>
        private const double Margin = .03;
        private const double CapsuleWidth = 22;
        private const double DigitStep = 77, DigitSize = 164;
        /// <summary>The mist is soft, so it is painted at a quarter of the size and enlarged.</summary>
        private const int MistSize = 145;
        private const double MistScale = MistSize / Size;
        /// <summary>The radii where the mist starts, is strongest and ends.</summary>
        private const double MistInner = 150, MistPeak = 228, MistOuter = 284;
        private const string Face = "Rajdhani";

        private static readonly SKColor Black = SKColors.Black, White = SKColors.White;
        private static readonly SKColor Night = Kit.Hex("#06070d"), Cream = Kit.Hex("#fff1dc"), Alert = Kit.Hex("#ffb02e");

        /// <summary>How a glow fades from its centre to its edge, at 13 even steps.</summary>
        private static readonly double[] GlowFall = Enumerable.Range(0, 13).Select(i => Math.Pow(.5 + .5 * Math.Cos(Math.PI * i / 12), 1.25)).ToArray();
        private static readonly string[] Thousand = Enumerable.Range(0, 32).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();

        public override int Id => 4;
        public override string Name => Kit.Say("Anel de fios", "Wire ring");
        public override double W => Size;
        public override double H => Size;
        public override (double x, double y, double w) Place => (.9, .78, .17);
        public override double Yaw => 1;
        public override (double light, double front) Bloom => (.6, .28);
        public override string C1 => "#625fff";
        public override string C2 => "#ff7cc8";
        public override string Hot => "#ff2f3a";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("capsula", "Cápsula", "Capsule", "turbo",
                ("turbo", "Turbo (sem turbo: potência)", "Boost (no turbo: power)"), ("potencia", "Potência", "Power"),
                ("pedais", "Freio e acelerador", "Brake and throttle"), ("nada", "Nada, o anel cresce", "Nothing, the ring grows")),
            new LightChoice("linha", "Linha de cima", "Top line", "volta",
                ("volta", "Tempo da volta", "Lap time"), ("delta", "Delta", "Delta"), ("nada", "Nada", "Nothing")),
            new LightChoice("numeros", "Números do giro", "Rev numbers", "todos",
                ("todos", "Todos", "All"), ("perto", "Só perto do giro", "Only near the revs"), ("nenhum", "Nenhum", "None")),
            new LightChoice("troca", "Aviso de troca", "Shift cue", "pisca",
                ("pisca", "Piscando", "Blinking"), ("fixo", "Aceso, sem piscar", "Lit, no blinking")),
        };

        // ---- Geometry ----

        private static double X(double r, double a) => Mid + Math.Cos(a) * r;
        private static double Y(double r, double a) => Mid + Math.Sin(a) * r;

        private static double Smooth(double x, double a = 0, double b = 1)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        /// <summary>The angles of the rev ring (A0 to A1) and of the capsule (B0 to B1).</summary>
        private readonly struct Plan
        {
            public readonly double A0, A1, B0, B1;
            public readonly bool Capsule;

            public Plan(LightInk o)
            {
                // Without a capsule the ring grows down to the foot. Mirrored, the capsule goes to the left and the revs still run clockwise.
                const double low = 90 + 45 - Gap / 2 + Gap;
                Capsule = o["capsula"] != "nada";
                var left = o.Mirror && Capsule;
                A0 = (left ? 180 + Gap : low + Gap / 2) * Rad;
                A1 = (!Capsule || left ? 360 + Side : 360 - Gap) * Rad;
                B0 = (left ? 180 - Side : Side) * Rad;
                B1 = (left ? 180 : 0) * Rad;
            }

            public double At(double p) => Kit.Lerp(A0, A1, p);
        }

        private struct Wire
        {
            public double Rpm;
            /// <summary>Its place along the ring, 0 to 1.</summary>
            public double P;
            /// <summary>How much it stands out: 1 at each thousand, .4 at each half.</summary>
            public double Weight;
            public bool Hot;
        }

        private readonly List<(double max, double red, Wire[] list)> _wires = new List<(double, double, Wire[])>();

        /// <summary>A wire each 100 rpm (50 for a very slow engine), and one exactly where the red zone starts.</summary>
        private Wire[] Wires(double max, double red)
        {
            foreach (var kept in _wires)
                if (kept.max == max && kept.red == red) return kept.list;
            var step = max < 5000 ? 50 : 100;
            var at = new List<double> { red };
            for (var r = 0; r <= max + 1; r += step)
                if (Math.Abs(r - red) > step * .6) at.Add(r);
            at.Sort();
            var list = at.Select(r => new Wire { Rpm = r, P = Math.Min(1, r / max), Weight = r % 1000 == 0 ? 1 : r % 500 == 0 ? .4 : 0, Hot = r >= red }).ToArray();
            if (_wires.Count >= 8) _wires.RemoveAt(0);
            _wires.Add((max, red, list));
            return list;
        }

        // ---- Colour: one family out of the player's two, with deep and bright places around the ring ----

        private static double Range(double r, double g, double b) => Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));

        /// <summary>A mix that does not go through grey: halfway is as vivid as both ends.</summary>
        private static SKColor Blend(SKColor a, SKColor b, double k)
        {
            double red = Kit.Lerp(a.Red, b.Red, k), green = Kit.Lerp(a.Green, b.Green, k), blue = Kit.Lerp(a.Blue, b.Blue, k);
            var have = Range(red, green, blue);
            if (have < 8) return Kit.Mix(a, b, k);
            var more = Math.Min(1.6, Kit.Lerp(Range(a.Red, a.Green, a.Blue), Range(b.Red, b.Green, b.Blue), k) / have);
            var middle = (Math.Max(red, Math.Max(green, blue)) + Math.Min(red, Math.Min(green, blue))) / 2;
            byte Out(double x) => (byte)Kit.Round(Kit.Clamp(middle + (x - middle) * more, 0, 255));
            return new SKColor(Out(red), Out(green), Out(blue));
        }

        private static SKColor Tone(double p, bool hot, LightInk o)
        {
            if (hot) return o.Hot;
            var s = .5 + .5 * Math.Cos((p - .34) * 11);
            var m = Blend(o.C1, o.C2, Smooth(p, .04, .92));
            return Kit.Mix(Kit.Mix(m, Black, .36 * (1 - s)), White, .2 * s);
        }

        private static SKColor Tint(LightInk o, double k, double w) => Kit.Mix(Kit.Mix(o.C1, o.C2, k), o.Ink, w);

        // ---- Still pictures: painted once and kept; they change only with the colours, the engine or the size ----

        private enum Picture { Glass, Off, On, Red, Cream }

        /// <summary>Everything a kept picture depends on; what one does not use stays at zero.</summary>
        private struct Key : IEquatable<Key>
        {
            public Picture Picture;
            public int Width, Height;
            public SKColor C1, C2, Hot;
            /// <summary>The ring: its engine (limit, red zone) and its two ends. The glass: the shade and the 3D's turn (NaN when flat).</summary>
            public double A, B, C, D;

            public bool Equals(Key k) => Picture == k.Picture && Width == k.Width && Height == k.Height && C1 == k.C1 && C2 == k.C2 && Hot == k.Hot &&
                                         A.Equals(k.A) && B.Equals(k.B) && C.Equals(k.C) && D.Equals(k.D);
            public override bool Equals(object? other) => other is Key k && Equals(k);
            public override int GetHashCode() => ((int)Picture * 397 ^ Width) * 397 ^ C1.GetHashCode() ^ A.GetHashCode();
        }

        /// <summary>Three pictures a look, two more while its shift cue shows: room for about six looks.</summary>
        private const int KeptLimit = 26;
        /// <summary>The last used at the end.</summary>
        private readonly List<(Key key, Layer layer)> _kept = new List<(Key, Layer)>();

        private Layer? Find(in Key key)
        {
            for (var i = _kept.Count - 1; i >= 0; i--)
            {
                if (!_kept[i].key.Equals(key)) continue;
                var found = _kept[i];
                if (i < _kept.Count - 1)
                {
                    _kept.RemoveAt(i);
                    _kept.Add(found);
                }
                return found.layer;
            }
            return null;
        }

        /// <summary>A new kept picture, of the size and in the units of the layer being drawn.</summary>
        private Layer Keep(in Key key, Ctx c)
        {
            while (_kept.Count >= KeptLimit)
            {
                _kept[0].layer.Dispose();
                _kept.RemoveAt(0);
            }
            var layer = new Layer(key.Width, key.Height);
            layer.C.SetTransform(c.GetTransform());
            _kept.Add((key, layer));
            return layer;
        }

        /// <summary>The first thing on a clean layer: copied, not blended.</summary>
        private static void Put(Ctx c, Layer picture)
        {
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.Composite = "copy";
            c.DrawImage(picture, 0, 0);
            c.Restore();
        }

        private readonly SKPaint _slicePaint = new SKPaint();
        private readonly SKPath _slice = new SKPath();

        /// <summary>
        /// The slice of a whole-face picture between two radii and two angles. Only that slice is painted, with no clip: most of
        /// the square is empty, and going over all of it was most of this model's time.
        /// </summary>
        private void PutSlice(Ctx c, Layer picture, double r0, double r1, double a, double b, double alpha)
        {
            var units = c.GetTransform();
            _slice.Rewind();
            Ctx.AddArc(_slice, Mid, Mid, r1, r1, a, b, false);
            Ctx.AddArc(_slice, Mid, Mid, r0, r0, b, a, true);
            _slice.Close();
            _slice.Transform(units);
            // A picture of the layer's own size goes pixel on pixel; the small mist is enlarged.
            var whole = picture.Width == c.Target.Width && picture.Height == c.Target.Height;
            var place = whole ? SKMatrix.Identity : SKMatrix.Concat(units, SKMatrix.CreateScale((float)(Size / picture.Width), (float)(Size / picture.Height)));
            using (var look = picture.Look())
            using (var shader = look.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(whole ? SKFilterMode.Nearest : SKFilterMode.Linear), place))
            {
                _slicePaint.Shader = shader;
                _slicePaint.Color = Kit.Rgba(Black, alpha);
                c.Save();
                c.SetTransform(1, 0, 0, 1, 0, 0);
                c.G.DrawPath(_slice, _slicePaint);
                c.Restore();
                _slicePaint.Shader = null;
            }
        }

        private Layer Ring(Picture mood, Ctx c, LightInk o, Wire[] wires, double max, double red, in Plan plan)
        {
            var key = new Key { Picture = mood, Width = c.Target.Width, Height = c.Target.Height, C1 = o.C1, C2 = o.C2, Hot = o.Hot, A = max, B = red, C = plan.A0, D = plan.A1 };
            var ring = Find(key);
            if (ring != null) return ring;
            ring = Keep(key, c);
            foreach (var wire in wires) DrawWire(ring.C, wire, plan, o, mood, mood == Picture.Red || mood == Picture.Cream ? .6 : 0);
            return ring;
        }

        private Layer Glass(Ctx c, LightInk o)
        {
            var key = new Key { Picture = Picture.Glass, Width = c.Target.Width, Height = c.Target.Height, C1 = o.C1, A = o.Shade, B = o.D3 ? o.Yaw : double.NaN };
            var glass = Find(key);
            if (glass != null) return glass;
            glass = Keep(key, c);
            DrawGlass(glass.C, o);
            return glass;
        }

        // ---- The wire: it narrows inwards and fades; its outer tip is the brightest ----

        /// <summary>The light along a wire, from its outer tip (0) to the inner one (1).</summary>
        private static Gradient Along(Ctx c, double a, double r1, double r0) => c.CreateLinearGradient(X(r1, a), Y(r1, a), X(r0, a), Y(r0, a));

        /// <param name="w1">Half its width at the outer tip, and <paramref name="w0"/> at the inner one.</param>
        private static void FillWire(Ctx c, double a, double r1, double r0, double w1, double w0, Gradient light)
        {
            double x1 = X(r1, a), y1 = Y(r1, a), x0 = X(r0, a), y0 = Y(r0, a), nx = -Math.Sin(a), ny = Math.Cos(a);
            c.FillStyle = light;
            c.BeginPath();
            c.MoveTo(x1 + nx * w1, y1 + ny * w1);
            c.LineTo(x0 + nx * w0, y0 + ny * w0);
            c.LineTo(x0 - nx * w0, y0 - ny * w0);
            c.LineTo(x1 - nx * w1, y1 - ny * w1);
            c.Fill();
        }

        /// <param name="mood">Off, On, or one of the two phases of the shift cue (Red and Cream).</param>
        /// <param name="up">0 at rest, 1 at the top of the wave.</param>
        /// <param name="hit">0 its own colour, 1 nearly white.</param>
        private static void DrawWire(Ctx c, in Wire wire, in Plan plan, LightInk o, Picture mood, double up = 0, double hit = 0)
        {
            var cue = mood == Picture.Red || mood == Picture.Cream;
            var m = cue ? o.Hot : Tone(wire.P, wire.Hot, o);
            double k = wire.Weight, heavy = 1 + .3 * k + .25 * up, r1 = Outer + Up * up, r0 = Inner - 7 * k * (1 - up) - Down * up, at = plan.At(wire.P);
            var light = Along(c, at, r1, r0);
            if (mood == Picture.Off)
            {
                var body = wire.Hot ? Kit.Mix(m, Black, .22) : Kit.Mix(m, White, .12);
                var a = wire.Hot ? .52 : .5;
                light.Add(0, Kit.Rgba(Kit.Mix(body, White, .22), a + .2 * k + .3 * up)).Add(.5, Kit.Rgba(body, a * .72 + .15 * k)).Add(1, Kit.Rgba(body, .04));
                FillWire(c, at, r1, r0, .8 * heavy, .5 * heavy, light);
            }
            else if (cue)
            {
                var body = mood == Picture.Cream ? Kit.Mix(m, Cream, .75) : m;
                light.Add(0, Cream).Add(.16, Kit.Mix(body, Cream, .5)).Add(.45, body).Add(1, Kit.Rgba(body, .25));
                FillWire(c, at, r1, r0, 1.35 * heavy, .8 * heavy, light);
            }
            else
            {
                light.Add(0, Kit.Mix(m, White, Kit.Lerp(.44, .95, hit))).Add(.3, Kit.Mix(m, White, Kit.Lerp(.16, .9, hit)))
                     .Add(.62, Kit.Rgba(Kit.Mix(m, White, .6 * hit), .85)).Add(1, Kit.Rgba(Blend(m, o.C2, .55), .2 + .2 * hit));
                FillWire(c, at, r1, r0, 1.22 * heavy, .55 * heavy, light);
            }
        }

        /// <summary>The wave's height at so many degrees from the revs of now (negative: already passed).</summary>
        private static double Wave(double d) =>
            d <= 0 ? d < -Behind ? 0 : Math.Pow(.5 + .5 * Math.Cos(Math.PI * d / Behind), 1.3) : d > Ahead ? 0 : Math.Pow(.5 + .5 * Math.Cos(Math.PI * d / Ahead), 1.6);

        // ---- The glass: dark and soft, it follows the ring and ends without an edge ----

        private static void DrawGlass(Ctx c, LightInk o)
        {
            SKColor deep = Kit.Mix(Night, o.C1, .1), rim = Kit.Mix(Night, o.C1, .16);
            var k = Kit.Lerp(.3, 1, Kit.Clamp(o.Shade));
            var g = c.CreateRadialGradient(Mid, Mid, 0, Mid, Mid, Mid);
            foreach (var (r, colour, a) in new[]
                     { (0, deep, .6), (130, deep, .6), (196, deep, .62), (Outer - 8, rim, .6), (Outer + 6, rim, .4), (Outer + 18, rim, .17), (Outer + 30, rim, .04), (Mid, rim, 0) })
                g.Add(r / Mid, Kit.Rgba(colour, a * k));
            c.FillStyle = g;
            c.FillRect(0, 0, Size, Size);
            if (!o.D3) return;

            // In 3D, a thread of glass on the rim: it takes light at the top left and, weaker, on the far side. The back layer
            // moves sideways in 3D: half of that is taken back here, so the rim stays even around the ring.
            c.Save();
            c.Translate(-5 * o.Yaw, -3);
            var e = c.CreateLinearGradient(X(Rim, -2.25), Y(Rim, -2.25), X(Rim, .9), Y(Rim, .9));
            var shine = Kit.Mix(White, o.C1, .25);
            foreach (var (p, a) in new[] { (0, .34), (.22, .12), (.45, 0), (.7, 0), (.88, .07), (1, .18) }) e.Add(p, Kit.Rgba(shine, a * 1.7));
            c.StrokeStyle = e;
            c.LineWidth = 1.2;
            c.BeginPath();
            c.Arc(Mid, Mid, Rim, 0, 7);
            c.Stroke();
            // How thick the glass is.
            c.LineWidth = 9;
            c.GlobalAlpha = .22;
            c.BeginPath();
            c.Arc(Mid, Mid, Rim - 6, 0, 7);
            c.Stroke();
            c.Restore();

            // The ring's shadow on the glass.
            const double x = Mid + 4, y = Mid + 8;
            var q = c.CreateRadialGradient(x, y, Inner - 22, x, y, Outer + 12);
            foreach (var (p, a) in new[] { (0, 0), (.35, .16), (.65, .16), (1, 0) }) q.Add(p, Kit.Rgba(Black, a * k));
            c.FillStyle = q;
            c.BeginPath();
            c.Arc(x, y, Outer + 12, 0, 7);
            c.Arc(x, y, Inner - 22, 7, 0, true);
            c.Fill();
        }

        // ---- The mist of colour behind the lit wires: strongest right behind the revs, gone ahead of them ----

        private Layer? _mist, _mistShape;

        /// <summary>The ring of mist without its colour: the same for every look and size.</summary>
        private Layer MistShape()
        {
            if (_mistShape != null) return _mistShape;
            var shape = new Layer(MistSize, MistSize);
            const double middle = Mid * MistScale;
            var g = shape.C.CreateRadialGradient(middle, middle, 0, middle, middle, middle);
            for (var i = 0; i <= 14; i++)
            {
                double x = i / 14.0 * Mid, d = (x - MistPeak) / (x < MistPeak ? MistPeak - MistInner : MistOuter - MistPeak);
                g.Add(i / 14.0, Kit.Rgba(Black, Math.Abs(d) > 1 ? 0 : Math.Pow(.5 + .5 * Math.Cos(Math.PI * d), 1.4)));
            }
            shape.C.FillStyle = g;
            shape.C.FillRect(0, 0, MistSize, MistSize);
            return _mistShape = shape;
        }

        /// <param name="whole">One colour around the whole ring (the shift cue); null: the player's, up to the revs of now.</param>
        private void Mist(Ctx c, LightInk o, in Plan plan, double now, double alpha, SKColor? whole = null)
        {
            var mist = _mist ??= new Layer(MistSize, MistSize);
            var g = mist.C;
            const double middle = Mid * MistScale;
            double end = plan.A1 - plan.A0, lit = now * end;
            double At(double x) => Kit.Clamp((x + .25) / Kit.Tau);
            var s = g.CreateConicGradient(plan.A0 - .25, middle, middle).Add(0, Kit.Rgba(whole ?? o.C1, 0));
            if (whole is SKColor one) s.Add(At(.1), one).Add(At(end - .1), one).Add(At(end + .2), Kit.Rgba(one, 0));
            else
            {
                for (var i = 1; i <= 8; i++) s.Add(At(lit * i / 8), Kit.Rgba(Tone(now * i / 8, false, o), Kit.Lerp(.42, 1, Math.Pow(i / 8.0, 3))));
                s.Add(At(lit + .2), Kit.Rgba(o.C2, 0));
            }
            s.Add(1, Kit.Rgba(o.C1, 0));
            g.Composite = "copy";
            g.FillStyle = s;
            g.FillRect(0, 0, MistSize, MistSize);
            g.Composite = "destination-in";
            g.DrawImage(MistShape(), 0, 0);
            // Past these radii and angles the mist is clear (a little more is taken, for what the enlarging softens).
            const double soft = .04;
            PutSlice(c, mist, MistInner - 5, MistOuter + 5, plan.A0 - .25 - soft, plan.A0 + (whole != null ? end : lit) + .2 + soft, alpha);
        }

        private static void Glow(Ctx c, double x, double y, double r, SKColor colour, double a)
        {
            var g = c.CreateRadialGradient(x, y, 0, x, y, r);
            for (var i = 0; i < GlowFall.Length; i++) g.Add(i / 12.0, Kit.Rgba(colour, a * GlowFall[i]));
            c.FillStyle = g;
            c.FillRect(x - r, y - r, 2 * r, 2 * r);
        }

        // ---- Text: two weights only, in fixed places ----

        /// <summary>Centred on (x, y) by the height of its figures; from one colour at the top to <paramref name="to"/> at the foot.</summary>
        /// <param name="max">The widest it may be; wider, it shrinks. 0 = any width.</param>
        private static void Write(Ctx c, string s, double x, double y, double size, SKColor colour, SKColor? to = null, int weight = 400, double alpha = 1, double max = 0)
        {
            c.Save();
            c.Translate(x, y);
            c.Font(weight, size, Face);
            c.TextAlign = "center";
            double h = c.Ascent("0"), w = max > 0 ? c.MeasureText(s) : 0;
            if (max > 0 && w > max) c.Scale(max / w, max / w);
            if (to is SKColor foot && foot != colour) c.FillStyle = c.CreateLinearGradient(0, -h / 2, 0, h / 2).Add(0, Kit.Rgba(colour, alpha)).Add(1, Kit.Rgba(foot, alpha));
            else c.FillStyle = Kit.Rgba(colour, alpha);
            c.FillText(s, 0, h / 2);
            c.Restore();
        }

        /// <summary>The width of a character's place, in shares of the size, so the figures never move as they change.</summary>
        private static double Cell(char ch) => ch >= '0' && ch <= '9' ? .53 : ch == '+' || ch == '−' ? .5 : .26;

        private static void Cells(Ctx c, string s, double x, double y, double size, SKColor colour)
        {
            foreach (var ch in s) x -= Cell(ch) * size / 2;
            foreach (var ch in s)
            {
                var w = Cell(ch) * size;
                Write(c, ch.ToString(), x + w / 2, y, size, colour);
                x += w;
            }
        }

        /// <summary>Just before it gains a figure (99 to 100) the number slides to its new place: it never jumps, nor rests off centre.</summary>
        private static void Speed(Ctx c, double v, LightInk o)
        {
            v = Kit.Clamp(v, 0, 999);
            var s = ((int)Kit.Round(v)).ToString(CultureInfo.InvariantCulture);
            var n = s.Length;
            var ten = Math.Pow(10, n);
            var slide = n < 3 ? Smooth(v, ten - 1.1, ten - .5) / 2 : 0;
            for (var i = 0; i < n; i++) Write(c, s[i].ToString(), Mid + (i - (n - 1) / 2.0 + slide) * DigitStep, Mid - 21, DigitSize, o.Ink, weight: 500);
        }

        // ---- The capsule: boost, power or both pedals ----

        private static void Band(Ctx c, double r0, double r1, double a, double b)
        {
            c.BeginPath();
            c.Arc(Mid, Mid, r1, a, b, a > b);
            c.Arc(Mid, Mid, r0, b, a, a < b);
            c.ClosePath();
        }

        private static void Capsule(Ctx c, LightState t, LightInk o, in Plan plan)
        {
            double b0 = plan.B0, b1 = plan.B1;
            Gradient Across(SKColor from, double a, SKColor to, double b) =>
                c.CreateLinearGradient(X(Outer, b0), Y(Outer, b0), X(Outer, b1), Y(Outer, b1)).Add(0, Kit.Rgba(from, a)).Add(1, Kit.Rgba(to, b));
            Band(c, Outer - CapsuleWidth, Outer, b0, b1);
            c.FillStyle = Across(o.C1, .05, o.C2, .08);
            c.Fill();
            var line = Kit.Mix(o.Ink, Blend(o.C1, o.C2, .5), .45);
            Band(c, Outer - CapsuleWidth + .6, Outer - .6, b0, b1);
            c.LineWidth = 1.2;
            c.StrokeStyle = Across(line, .38, line, .62);
            c.Stroke();
            if (o["capsula"] == "pedais")
            {
                Level(c, o, b0, b1, 0, 2, t.Thr, null);
                Level(c, o, b0, b1, 1, 2, t.Brk, o.Hot);
            }
            else if (o["capsula"] == "potencia" || !(t.BoostMax > 0)) Level(c, o, b0, b1, 0, 1, t.PowerMax > 0 ? t.Power / t.PowerMax : 0, null);
            else Level(c, o, b0, b1, 0, 1, t.Boost / t.BoostMax, null);
        }

        /// <summary>A bar of the capsule, the first by its outer edge: it grows to its level, which is its brightest point.</summary>
        private static void Level(Ctx c, LightInk o, double b0, double b1, int index, int count, double v, SKColor? colour)
        {
            v = Kit.Clamp(v);
            if (!(v >= .01)) return;
            const double gap = 3;
            double dir = Math.Sign(b1 - b0), from = b0 + dir * 1.35 * Rad, to = b1 - dir * 1.35 * Rad, pad = count > 1 ? 4.5 : 6;
            double high = (CapsuleWidth - 2 * pad - (count - 1) * gap) / count, inner = Outer - pad - high * (index + 1) - gap * index, end = Kit.Lerp(from, to, v);
            var g = c.CreateLinearGradient(X(Outer, from), Y(Outer, from), X(Outer, end), Y(Outer, end));
            void Stop(double p, double white, double a) => g.Add(p, Kit.Rgba(Kit.Mix(colour ?? Blend(o.C1, o.C2, p * v), White, white), a));
            Stop(0, 0, .35);
            Stop(.5, 0, .55);
            Stop(.85, .1, .85);
            Stop(1, .85, 1);
            Band(c, inner, inner + high, from, end);
            c.FillStyle = g;
            c.Fill();
        }

        /// <summary>The gears at the foot of the ring.</summary>
        private static void Gears(Ctx c, LightState t, LightInk o, SKColor? cue)
        {
            var n = Math.Max(1, Math.Min(10, Math.Max(t.Gears > 0 ? t.Gears : 6, t.GearNumber)));
            double gap = 2.4 * Rad, first = (90 + 45 - Gap / 2) * Rad, step = (2 * (45 - Gap / 2) * Rad + gap) / n;
            for (var i = 0; i < n; i++)
            {
                var x = first - i * step;
                bool on = i + 1 == t.GearNumber, past = i + 1 < t.GearNumber;
                c.BeginPath();
                c.Arc(Mid, Mid, Outer - (on ? 3.5 : 1.75), x, x - step + gap, true);
                c.LineWidth = on ? 7 : 3.5;
                c.StrokeStyle = on ? cue ?? o.Ink : Kit.Rgba(Tint(o, n > 1 ? i / (n - 1.0) : 0, .45), past ? .7 : .34);
                c.Stroke();
            }
        }

        // ---- The picture ----

        private static double Finite(double v, double other = 0) => double.IsNaN(v) || double.IsInfinity(v) ? other : v;

        /// <summary>The moment with odd telemetry put right, so it never breaks the drawing.</summary>
        private static LightState Sound(LightState from)
        {
            var t = from.Clone();
            t.MaxRpm = Math.Min(30000, Finite(t.MaxRpm, 8000));
            if (!(t.MaxRpm > 0)) t.MaxRpm = 8000;
            if (!(t.Red > 0 && t.Red <= t.MaxRpm)) t.Red = t.MaxRpm;
            t.Rpm = Kit.Clamp(Finite(t.Rpm), 0, t.MaxRpm);
            t.Shift = Kit.Clamp(Finite(t.Shift));
            t.Speed = Finite(t.Speed);
            t.Time = Finite(t.Time);
            t.Thr = Finite(t.Thr);
            t.Brk = Finite(t.Brk);
            t.Boost = Finite(t.Boost);
            t.Power = Finite(t.Power);
            if (t.Delta is double delta && double.IsNaN(delta)) t.Delta = null;
            if (t.LapTime is double lap && (double.IsNaN(lap) || double.IsInfinity(lap))) t.LapTime = null;
            return t;
        }

        public override void Draw(LightLayer layer, Ctx c, LightState state, LightInk o)
        {
            var t = Sound(state);
            var flash = t.ShiftNow && o["troca"] != "fixo" && Math.Floor(t.Time * 8) % 2 == 0;
            // The colour of the shift cue, null outside it.
            var cue = t.ShiftNow ? flash ? Cream : o.Hot : (SKColor?)null;
            if (layer == LightLayer.Front) DrawFront(c, t, o, cue);
            else DrawRing(layer, c, t, o, flash, cue);
        }

        private void DrawRing(LightLayer layer, Ctx c, LightState t, LightInk o, bool flash, SKColor? cue)
        {
            double max = t.MaxRpm, now = t.Rpm / max;
            var plan = new Plan(o);
            var angle = plan.At(now);
            var wires = Wires(max, t.Red);
            var n = wires.Length;
            double Degrees(int i) => (plan.At(wires[i].P) - angle) / Rad;

            // The wires of the wave (first to last) are drawn one by one; before and after it go the kept rings, cut halfway between two wires.
            int first = 0, last = n - 1;
            while (first < n && !(Degrees(first) > -Behind)) first++;
            while (last >= 0 && !(Degrees(last) < Ahead)) last--;
            double Between(int i) => i <= 0 ? plan.A0 - Margin : i >= n ? plan.A1 + Margin : (plan.At(wires[i - 1].P) + plan.At(wires[i].P)) / 2;
            void Part(Picture mood, double a, double b, double alpha = 1)
            {
                if (b <= a) return;
                PutSlice(c, Ring(mood, c, o, wires, max, t.Red, plan), Inner - 20, Outer + 10, a, b, alpha);
            }
            void Unlit()
            {
                if (!t.ShiftNow) Part(Picture.Off, Between(last + 1), plan.A1 + Margin);
            }

            if (layer == LightLayer.Back)
            {
                Put(c, Glass(c, o));
                if (t.ShiftNow) Mist(c, o, plan, 1, .6, o.Hot);
                else if (now > .02) Mist(c, o, plan, now, .38);
                if (!o.D3) Unlit();
                return;
            }

            // In 3D the unlit wires move together with the lit ones, on their layer.
            if (o.D3) Unlit();
            // A very thin line outside: it marks the red zone and, at the shift, closes the whole ring.
            c.LineWidth = t.ShiftNow ? 2.2 : 1.3;
            c.StrokeStyle = cue ?? Kit.Rgba(o.Hot, Kit.Lerp(.6, 1, t.Shift));
            c.BeginPath();
            c.Arc(Mid, Mid, Outer + Edge, t.ShiftNow ? plan.A0 : plan.At(t.Red / max), plan.A1);
            c.Stroke();
            if (t.ShiftNow)
            {
                var next = 0;
                while (next < n && !(wires[next].Rpm > t.Rpm)) next++;
                var cut = Between(next);
                var mood = flash ? Picture.Cream : Picture.Red;
                Part(mood, plan.A0 - Margin, cut);
                Part(mood, cut, plan.A1 + Margin, .5);
            }
            else
            {
                Part(Picture.On, plan.A0 - Margin, Between(first));
                var pitch = (plan.A1 - plan.A0) / (n - 1) / Rad;
                for (var i = first; i <= last; i++)
                {
                    // The wire right under the needle goes out: one light only, without a double tip.
                    double d = Degrees(i), up = Wave(d), alpha = Smooth(Math.Abs(d) / pitch, .25, .6);
                    if (!(alpha > 0)) continue;
                    c.GlobalAlpha = alpha;
                    if (d <= 0) DrawWire(c, wires[i], plan, o, Picture.On, up, up * up * up);
                    else DrawWire(c, wires[i], plan, o, Picture.Off, up);
                }
                c.GlobalAlpha = 1;
            }

            // The ember: living colour around, white only in the middle; and the needle.
            var here = t.ShiftNow ? Cream : Tone(now, t.Rpm >= t.Red, o);
            double x = X(Outer - 6, angle), y = Y(Outer - 6, angle);
            Glow(c, x, y, 40, Kit.Mix(here, White, .12), .5);
            Glow(c, x, y, 15, White, .4);
            const double tip = Outer + NeedleOut, root = Inner - Down - 4;
            FillWire(c, angle, tip, root, 1.7, 1.1, Along(c, angle, tip, root).Add(0, White).Add(.7, White).Add(1, Kit.Rgba(Kit.Mix(here, White, .6), 0)));
            if (plan.Capsule) Capsule(c, t, o, plan);
            Gears(c, t, o, cue);
        }

        /// <summary>
        /// The ghost's marks, as on the classic speedometers (the owner, 2026-12-21): a tip just outside the ring at its revs, its
        /// gear on a tag by ours and its speed beside the unit.
        /// </summary>
        private static void Ghost(Ctx c, LightState t, LightGhostMarks g, LightInk o)
        {
            var a = new Plan(o).At(Kit.Clamp(g.Rpm / t.MaxRpm));
            Kit.GhostTip(c, X(Outer + 10, a), Y(Outer + 10, a), -Math.Cos(a), -Math.Sin(a), 15, o);
            Kit.GhostGear(c, g.Gear, Mid + 68, Mid + 100, 26, o);
            Kit.GhostText(c, ((int)Kit.Round(Kit.Clamp(g.Speed * o.Unit, 0, 999))).ToString(CultureInfo.InvariantCulture), Mid + 44, Mid + 62, 28, o, "left", Face);
        }

        private static void DrawFront(Ctx c, LightState t, LightInk o, SKColor? cue)
        {
            var max = t.MaxRpm;
            if (o["numeros"] != "nenhum")
            {
                var plan = new Plan(o);
                var count = Math.Min(Thousand.Length, Kit.Thousands(t));
                for (var n = 0; n < count; n++)
                {
                    var r = n * 1000.0;
                    if (r > max) continue;
                    var near = Kit.Clamp(1.4 - Math.Abs(r - t.Rpm) / 1000);
                    var alpha = o["numeros"] == "perto" ? near : .85 + .15 * near;
                    if (alpha < .02) continue;
                    var at = plan.At(r / max);
                    var colour = r >= t.Red ? Kit.Mix(o.Hot, White, .4) : Kit.Mix(Tint(o, r / max, .55), o.Ink, near);
                    Write(c, Thousand[n], X(NumberRadius, at), Y(NumberRadius, at), 32, colour, alpha: alpha);
                }
            }
            var soft = Tint(o, .5, .58);
            // The top line shows what the player put there, with its empty mark without a lap (the owner, 2026-12-21).
            if (o["linha"] == "volta") Cells(c, t.LapTime is double lap ? Kit.Clock(lap) : "–", Mid, Mid - 103, 30, soft);
            if (o["linha"] == "delta")
            {
                var zero = t.Delta == null || Kit.GapIsZero(t.Delta.Value, o);
                Cells(c, Kit.Gap(t.Delta, o), Mid, Mid - 103, 30, zero ? soft : Kit.Mix(Kit.GapColour(t.Delta, o, soft), White, .4));
                var tag = Kit.RefTag(t.DeltaRef);
                if (tag.Length > 0) Write(c, tag, Mid, Mid - 131, 20 * o.TextScale, soft, max: 150);
            }
            Speed(c, t.Speed * o.Unit, o);
            Write(c, o.UnitName, Mid, Mid + 62, 30 * o.TextScale, soft);
            if (Kit.ShowsGhost(t, o)) Ghost(c, t, t.Marks!, o);
            Write(c, t.Gear, Mid, Mid + 136, 138, cue ?? o.Ink, cue ?? Tint(o, 1, .25), t.ShiftNow ? 500 : 300, max: 124);
            // Each assist has a place of its own around the gear and shows only while it acts.
            if (o.Tc(t)) Write(c, "TC", Mid - 89, Mid + 149, 30, Alert, weight: 600);
            if (o.Abs(t)) Write(c, "ABS", Mid + 89, Mid + 149, 30, Alert, weight: 600);
            if (o.Stab(t)) Write(c, "STAB", Mid, Mid + 210, 30, Alert, weight: 600);
        }
    }
}
