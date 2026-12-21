using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// "Barra dobrada": the revs are a bar of light that climbs at a slant, folds and runs straight. The fold is always where
    /// to get ready to shift (78% of the shift point), whatever the engine. Nothing in the bar but its tip moves, so the whole
    /// bar is painted once, dark and lit, and each picture only cuts the lit one at the revs of now.
    /// </summary>
    internal sealed class FoldedBarModel : LightModel
    {
        private const double Wide = 880, High = 540;
        private const string Face = "Orbitron";
        /// <summary>The bar's middle line: its foot, its corner (rounded by Round) and its end.</summary>
        private const double FootX = 108, FootY = 474, CornerX = 292, CornerY = 130, EndX = 796, Round = 40;
        /// <summary>How far the cuts lean on the straight part, and the figures.</summary>
        private const double Slant = .42, Lean = .07;
        /// <summary>The slope of the climb, for what runs along it.</summary>
        private const double Rake = (CornerX - FootX) / (FootY - CornerY);
        /// <summary>Where the bar's faint echo falls from it.</summary>
        private const double EchoX = 24, EchoY = 27;
        /// <summary>The share of the shift point where the bar folds.</summary>
        private const double Fold = .78;
        private const double SpeedY = 246, SpeedSize = 145, SpeedStep = 119, GearY = 420, GearSize = 196;
        /// <summary>The field beside the gear.</summary>
        private const double BoxX = 455, BoxY = 332, BoxW = 212, BoxH = 180;

        private static readonly SKColor White = SKColors.White, Dark = Kit.Hex("#05080c"), Rim = Kit.Rgba(new SKColor(5, 9, 14), .5);

        public override int Id => 2;
        public override string Name => Kit.Say("Barra dobrada", "Folded bar");
        public override double W => Wide;
        public override double H => High;
        public override (double x, double y, double w) Place => (.86, .79, .255);
        public override double Yaw => 1;
        public override string C1 => "#27e0d0";
        public override string C2 => "#8ff5ff";

        public override LightChoice[] Choices { get; } =
        {
            new LightChoice("extra", "Campo ao lado da marcha", "Field beside the gear", "delta"),
            new LightChoice("bar", "Barra", "Bar", "grossa", ("grossa", "Grossa", "Thick"), ("fina", "Fina", "Thin")),
            new LightChoice("fill", "Preenchimento", "Fill", "continua", ("continua", "Contínuo", "Solid"), ("blocos", "Em blocos", "Blocks")),
        };

        // ---- The bar's line ----

        /// <summary>A place on the bar's middle line and the way its cut points (outwards).</summary>
        private readonly struct Spot
        {
            public readonly double X, Y, CutX, CutY, OutX, OutY;

            public Spot(double x, double y, double alongX, double alongY, double lean)
            {
                X = x;
                Y = y;
                OutX = alongY;
                OutY = -alongX;
                CutX = OutX + alongX * lean;
                CutY = OutY + alongY * lean;
            }
        }

        private static readonly double Climb = Math.Sqrt((CornerX - FootX) * (CornerX - FootX) + (CornerY - FootY) * (CornerY - FootY));
        private static readonly double UpX = (CornerX - FootX) / Climb, UpY = (CornerY - FootY) / Climb, Turn = Math.Atan2(-UpY, UpX), CutOff = Round * Math.Tan(Turn / 2);
        /// <summary>Along the line: where the arc starts and ends, its middle (the fold) and the end of the bar.</summary>
        private static readonly double ArcFrom = Climb - CutOff, ArcLong = Round * Turn, ArcTo = ArcFrom + ArcLong, Middle = ArcFrom + ArcLong / 2;
        private static readonly double Length = ArcTo + (EndX - CornerX - CutOff);

        /// <summary>On the climb the cut is square to the bar; on the straight it leans, little by little.</summary>
        private static Spot At(double s)
        {
            double x, y, alongX, alongY;
            if (s <= ArcFrom)
            {
                x = FootX + UpX * s;
                y = FootY + UpY * s;
                alongX = UpX;
                alongY = UpY;
            }
            else if (s < ArcTo)
            {
                var a = Turn * (1 - (s - ArcFrom) / ArcLong);
                alongX = Math.Cos(a);
                alongY = -Math.Sin(a);
                x = CornerX + CutOff + alongY * Round;
                y = CornerY + Round - alongX * Round;
            }
            else
            {
                x = CornerX + CutOff + s - ArcTo;
                y = CornerY;
                alongX = 1;
                alongY = 0;
            }
            var k = Kit.Clamp((s - ArcTo) / 80);
            return new Spot(x, y, alongX, alongY, Slant * k * k * (3 - 2 * k));
        }

        /// <summary>Only the curve, and the stretch where the cut starts to lean, need many points.</summary>
        private static readonly double[] CurveAt = MakeCurve();
        private static readonly Spot[] Curve = Array.ConvertAll(CurveAt, At);

        private static double[] MakeCurve()
        {
            var at = new double[25];
            for (var i = 0; i < at.Length; i++) at[i] = i < 17 ? ArcFrom + ArcLong * i / 16 : ArcTo + (i - 16) * 10;
            return at;
        }

        /// <summary>Adds the stretch from s0 to s1 of the bar, between two distances from its middle (positive = the outer side).</summary>
        private static void Band(SKPath path, bool mirror, double s0, double s1, double d0, double d1)
        {
            if (s1 - s0 < .2) return;
            void Go(in Spot q, double d, bool first = false)
            {
                var x = (float)(mirror ? Wide - (q.X + q.CutX * d) : q.X + q.CutX * d);
                var y = (float)(q.Y + q.CutY * d);
                if (first) path.MoveTo(x, y);
                else path.LineTo(x, y);
            }
            Spot from = At(s0), to = At(s1);
            Go(from, d1, true);
            for (var i = 0; i < Curve.Length; i++)
                if (CurveAt[i] > s0 && CurveAt[i] < s1) Go(Curve[i], d1);
            Go(to, d1);
            Go(to, d0);
            for (var i = Curve.Length - 1; i >= 0; i--)
                if (CurveAt[i] > s0 && CurveAt[i] < s1) Go(Curve[i], d0);
            Go(from, d0);
            path.Close();
        }

        // ---- The scale ----

        private readonly struct Part
        {
            public readonly double From, To;

            public Part(double from, double to)
            {
                From = from;
                To = to;
            }
        }

        /// <summary>The engine's scale: from 0 to the fold on the climb, from the fold to the limit on the rest.</summary>
        private readonly struct Scale
        {
            public readonly double Max, Red, Bend;

            public Scale(double max, double red, double bend)
            {
                Max = max;
                Red = red;
                Bend = bend;
            }

            public double Place(double rpm)
            {
                rpm = Math.Max(0, Math.Min(Max, rpm));
                return rpm <= Bend ? rpm / Bend * Middle : Middle + (rpm - Bend) / (Max - Bend) * (Length - Middle);
            }
        }

        private static double Sane(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;

        private readonly Shelf<(double, double), double[]> _folds = new Shelf<(double, double), double[]>(8);

        private Scale ScaleOf(LightState t)
        {
            var max = Sane(t.MaxRpm) >= 500 ? Math.Min(30000, t.MaxRpm) : 8000;
            var red = Sane(t.Red) > 0 ? t.Red : max;
            var shift = Sane(t.ShiftRpm) > 0 ? Math.Min(max, t.ShiftRpm) : red;
            // In the game each gear has a shift point of its own, a little apart: the fold stays put for those, or every
            // number on the bar would jump at each shift.
            var held = _folds.Of((max, red)) ?? _folds.Keep((max, red), new[] { shift });
            if (Math.Abs(shift - held[0]) > .06 * max) held[0] = shift;
            return new Scale(max, red, Math.Min(held[0], max) * Fold);
        }

        /// <summary>
        /// The bar's parts: one piece, or blocks that follow the revs (each 250 on the climb, each 125 on the straight), with a
        /// wider gap at the thousands and cuts at the fold and at the red. Two cuts too near become one.
        /// </summary>
        private static void Parts(Scale e, bool blocks, List<Part> cool, List<Part> hot)
        {
            var red = e.Place(e.Red);
            if (!blocks)
            {
                cool.Add(new Part(0, red));
                hot.Add(new Part(red, Length));
                return;
            }
            var marks = new List<(double at, double gap)> { (0, 0), (Length, 0), (red, e.Red % 1000 != 0 ? 2 : 4) };
            void Add(double rpm, double gap)
            {
                var s = e.Place(rpm);
                foreach (var q in marks)
                    if (Math.Abs(q.at - s) < 9) return;
                marks.Add((s, gap));
            }
            for (var r = 1000; r < e.Max; r += 1000) Add(r, 4);
            Add(e.Bend, 2);
            for (var r = 125; r < e.Max; r += 125)
                if (r > e.Bend || r % 250 == 0) Add(r, 1.8);
            marks.Sort((p, q) => p.at.CompareTo(q.at));
            for (var i = 1; i < marks.Count; i++)
            {
                var part = new Part(marks[i - 1].at + marks[i - 1].gap, marks[i].at - marks[i].gap);
                if (part.To <= red) cool.Add(part);
                if (part.From >= red) hot.Add(part);
            }
        }

        // ---- What is kept between pictures ----

        /// <summary>The last few things made, the one unused for longest going first.</summary>
        private sealed class Shelf<TKey, T> where TKey : struct, IEquatable<TKey> where T : class
        {
            private readonly List<KeyValuePair<TKey, T>> _kept = new List<KeyValuePair<TKey, T>>();
            private readonly int _most;

            public Shelf(int most)
            {
                _most = most;
            }

            public T? Of(TKey key)
            {
                for (var i = _kept.Count - 1; i >= 0; i--)
                {
                    var it = _kept[i];
                    if (!it.Key.Equals(key)) continue;
                    if (i < _kept.Count - 1)
                    {
                        _kept.RemoveAt(i);
                        _kept.Add(it);
                    }
                    return it.Value;
                }
                return null;
            }

            public T Keep(TKey key, T made)
            {
                if (_kept.Count >= _most)
                {
                    (_kept[0].Value as IDisposable)?.Dispose();
                    _kept.RemoveAt(0);
                }
                _kept.Add(new KeyValuePair<TKey, T>(key, made));
                return made;
            }
        }

        /// <summary>The size on the screen and the player's choices, as far as the drawing changes with them.</summary>
        private readonly struct LookKey : IEquatable<LookKey>
        {
            public readonly float ScaleX, ScaleY;
            private readonly uint _c1, _c2, _hot, _ink;
            private readonly double _shade, _glow;
            private readonly int _flags;

            public LookKey(SKMatrix m, LightInk o, bool glow)
            {
                ScaleX = m.ScaleX;
                ScaleY = m.ScaleY;
                _c1 = (uint)o.C1;
                _c2 = (uint)o.C2;
                _hot = (uint)o.Hot;
                _ink = (uint)o.Ink;
                _shade = o.Shade;
                _glow = glow ? o.Glow : 0;
                _flags = (o.D3 ? 1 : 0) | (o.Mirror ? 2 : 0) | (o["bar"] == "fina" ? 4 : 0) | (o["fill"] == "blocos" ? 8 : 0);
            }

            public bool Equals(LookKey k) => ScaleX == k.ScaleX && ScaleY == k.ScaleY && _c1 == k._c1 && _c2 == k._c2 && _hot == k._hot && _ink == k._ink &&
                                             _shade == k._shade && _glow == k._glow && _flags == k._flags;
        }

        private readonly struct BarKey : IEquatable<BarKey>
        {
            private readonly LookKey _look;
            private readonly Scale _scale;

            public BarKey(LookKey look, Scale scale)
            {
                _look = look;
                _scale = scale;
            }

            public bool Equals(BarKey k) => _look.Equals(k._look) && _scale.Max == k._scale.Max && _scale.Red == k._scale.Red && _scale.Bend == k._scale.Bend;
        }

        /// <summary>A part of the picture already painted, pixel on pixel.</summary>
        private sealed class Sprite : IDisposable
        {
            private static readonly SKSamplingOptions Plain = new SKSamplingOptions(SKFilterMode.Nearest);
            private readonly Layer _layer;
            private readonly SKImage _image;
            private readonly int _x, _y;
            private SKShader? _shader;
            private SKImage? _alpha;

            /// <summary>Paints the box from (x0, y0) to (x1, y1), in the model's units.</summary>
            public Sprite(LookKey look, double x0, double y0, double x1, double y1, Action<Ctx> draw)
            {
                int Pixel(double v, float scale, double most) => (int)Math.Round(Math.Max(0, Math.Min(most, v)) * scale);
                _x = Pixel(x0, look.ScaleX, Wide);
                _y = Pixel(y0, look.ScaleY, High);
                _layer = new Layer(Pixel(x1, look.ScaleX, Wide) - _x, Pixel(y1, look.ScaleY, High) - _y);
                var g = _layer.C;
                g.SetTransform(look.ScaleX, 0, 0, look.ScaleY, -_x, -_y);
                g.Save();
                draw(g);
                g.Restore();
                _image = _layer.Look();
            }

            private SKRect Box => new SKRect(_x, _y, _x + _layer.Width, _y + _layer.Height);

            public void Draw(Ctx c, SKPaint? paint = null)
            {
                var g = c.G;
                g.Save();
                g.ResetMatrix();
                g.DrawImage(_image, _x, _y, Plain, paint);
                g.Restore();
            }

            /// <summary>Paints a shape (in pixels) with this picture.</summary>
            public void Fill(SKCanvas g, SKPath shape, SKPaint paint)
            {
                _shader ??= _image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, Plain, SKMatrix.CreateTranslation(_x, _y));
                g.Save();
                g.ClipRect(Box);
                paint.Shader = _shader;
                g.DrawPath(shape, paint);
                paint.Shader = null;
                g.Restore();
            }

            /// <summary>Paints this picture's alpha alone with a shader (in pixels).</summary>
            public void Through(SKCanvas g, SKShader colour, SKPaint paint)
            {
                if (_alpha == null)
                    using (var mask = new SKBitmap(new SKImageInfo(_layer.Width, _layer.Height, SKColorType.Alpha8, SKAlphaType.Premul)))
                    {
                        _image.ReadPixels(mask.Info, mask.GetPixels(), mask.RowBytes, 0, 0);
                        _alpha = SKImage.FromBitmap(mask);
                    }
                // Skia reads the shader from the picture's corner.
                using (var moved = colour.WithLocalMatrix(SKMatrix.CreateTranslation(-_x, -_y)))
                {
                    paint.Shader = moved;
                    g.DrawImage(_alpha, _x, _y, paint);
                    paint.Shader = null;
                }
            }

            public void Dispose()
            {
                _alpha?.Dispose();
                _shader?.Dispose();
                _image.Dispose();
                _layer.Dispose();
            }
        }

        /// <summary>A painting of the whole bar, in two boxes (the climb and the straight): most of the picture has none of it.</summary>
        private sealed class BarPicture : IDisposable
        {
            private const double Split = 340;
            public readonly Sprite Up, Along;

            public BarPicture(LookKey look, bool mirror, Action<Ctx> draw)
            {
                Sprite Box(double x0, double y0, double x1, double y1) => mirror ? new Sprite(look, Wide - x1, y0, Wide - x0, y1, draw) : new Sprite(look, x0, y0, x1, y1, draw);
                Up = Box(48, 80, Split, High);
                Along = Box(Split, 80, 856, 200);
            }

            public void Draw(Ctx c, SKPaint? paint = null)
            {
                Up.Draw(c, paint);
                Along.Draw(c, paint);
            }

            /// <summary>Only inside a shape, in pixels: quicker than a clip, which would paint a mask as big as the bar first.</summary>
            public void Fill(Ctx c, SKPath shape, SKPaint paint)
            {
                var g = c.G;
                g.Save();
                g.ResetMatrix();
                Up.Fill(g, shape, paint);
                Along.Fill(g, shape, paint);
                g.Restore();
            }

            public void Dispose()
            {
                Up.Dispose();
                Along.Dispose();
            }
        }

        /// <summary>The bar for one engine, size and look.</summary>
        private sealed class Bar : IDisposable
        {
            private readonly LookKey _look;
            private readonly LightInk _o;
            private readonly bool _mirror;
            private readonly double _half;
            private readonly Trace _shape = new Trace();
            private readonly List<Part> _cool = new List<Part>(), _hot = new List<Part>();
            private BarPicture? _lit, _cue, _alarm, _echo;

            public readonly Scale Scale;
            public readonly double Red;
            public readonly bool Blocks;
            /// <summary>Each part, from the foot up.</summary>
            public readonly Part[] All;
            public readonly BarPicture Unlit, Glass, Marks;
            /// <summary>The ticks of a bar in one piece: dark over the light, light over the glass.</summary>
            public readonly BarPicture? TicksOn, TicksOff;
            public readonly Sprite[] Numbers;

            public Bar(LookKey look, LightInk o, Scale scale)
            {
                _look = look;
                _o = o.With(Face);
                _mirror = o.Mirror;
                _half = HalfOf(o);
                Scale = scale;
                Red = scale.Place(scale.Red);
                Blocks = o["fill"] == "blocos";
                Parts(scale, Blocks, _cool, _hot);
                All = new Part[_cool.Count + _hot.Count];
                _cool.CopyTo(All);
                _hot.CopyTo(All, _cool.Count);

                Unlit = Soft(PaintPale);
                Glass = new BarPicture(look, _mirror, PaintGlass);
                Marks = new BarPicture(look, _mirror, PaintMarks);
                if (!Blocks)
                {
                    TicksOn = new BarPicture(look, _mirror, c => PaintTicks(c, true));
                    TicksOff = new BarPicture(look, _mirror, c => PaintTicks(c, false));
                }
                Numbers = MakeNumbers();
            }

            // Made when first needed: the lit bar, what makes it whiter near the shift, and the whole bar in the red's colour.
            public BarPicture Lit => _lit ??= new BarPicture(_look, _mirror, PaintLit);
            public BarPicture Cue => _cue ??= new BarPicture(_look, _mirror, PaintCue);
            public BarPicture Alarm => _alarm ??= new BarPicture(_look, _mirror, c => PaintHot(c, All));
            /// <summary>The shape of the bar's echo, soft: its colour goes with the revs.</summary>
            public BarPicture Echo => _echo ??= Soft(c => FillBand(c, 0, Length, -_half, _half, White));

            private double X(double x) => _mirror ? Wide - x : x;
            public static SKColor Pale(SKColor k) => Kit.Mix(k, White, .35);

            private Gradient Ramp(Ctx c, Func<SKColor, double, SKColor> colour)
            {
                var g = c.CreateLinearGradient(X(FootX), 0, X(At(Red).X), 0);
                for (var i = 0; i <= 4; i++) g.Add(i / 4.0, colour(Kit.Tone(_o, i / 4.0), i / 4.0));
                return g;
            }

            private void FillBand(Ctx c, double s0, double s1, double d0, double d1, Style style)
            {
                _shape.Path.Rewind();
                Band(_shape.Path, _mirror, s0, s1, d0, d1);
                c.FillStyle = style;
                c.Fill(_shape);
            }

            private void FillParts(Ctx c, IReadOnlyList<Part> parts, double d0, double d1, Style style)
            {
                _shape.Path.Rewind();
                foreach (var p in parts) Band(_shape.Path, _mirror, p.From, p.To, d0, d1);
                c.FillStyle = style;
                c.Fill(_shape);
            }

            /// <summary>One soft dark patch that goes with the bar, then the bar's echo unlit.</summary>
            /// <summary>The bar's echo, unlit.</summary>
            private void PaintPale(Ctx c)
            {
                FillBand(c, 0, Red, -_half, _half, Ramp(c, (k, p) => Kit.Rgba(Pale(k), .13)));
                FillBand(c, Red, Length, -_half, _half, Kit.Rgba(_o.Hot, .16));
            }

            public static void Enlarge(Ctx c, Layer small)
            {
                using (var look = small.Look())
                    c.G.DrawImage(look, new SKRect(0, 0, look.Width, look.Height), new SKRect(0, 0, (float)Wide, (float)High), new SKSamplingOptions(SKCubicResampler.Mitchell));
            }

            /// <summary>The echo: painted small and enlarged, which softens it without the cost of a blur, then combed by the lines.</summary>
            private BarPicture Soft(Action<Ctx> draw)
            {
                using (var small = new Layer((int)Wide / 4, (int)High / 4))
                {
                    small.C.SetTransform(.25, 0, 0, .25, (_mirror ? -1 : 1) * EchoX / 4, EchoY / 4);
                    draw(small.C);
                    return new BarPicture(_look, _mirror, c =>
                    {
                        Enlarge(c, small);
                        Scan(c, 80, 450, .34);
                    });
                }
            }

            /// <summary>The bar unlit: dark tinted glass, lighter toward the top, with a thread of light on both edges.</summary>
            private void PaintGlass(Ctx c)
            {
                FillBand(c, 0, Length, -_half, _half, Kit.Rgba(new SKColor(6, 10, 15), .3 + .2 * _o.Shade));
                FillParts(c, _cool, -_half, _half, Ramp(c, (k, p) => Kit.Rgba(k, .24)));
                FillParts(c, _hot, -_half, _half, Kit.Rgba(_o.Hot, .36));
                foreach (var d in new[] { 0, .25, .5, .7 }) FillBand(c, 0, Length, _half * d, _half, Kit.Rgba(White, .035));
                foreach (var (d, a) in new[] { (_half - 1, .85), (1 - _half, .45) })
                {
                    FillBand(c, 0, Red, d - 1, d + 1, Ramp(c, (k, p) => Kit.Rgba(k, a)));
                    FillBand(c, Red, Length, d - 1, d + 1, Kit.Rgba(_o.Hot, a));
                }
                // In 3D, the glass' own reflection.
                if (_o.D3) FillBand(c, 0, Length, _half * .3, _half * .78, Kit.Rgba(_o.Ink, .1));
            }

            /// <summary>The light is made of thin bands one over the other, whiter near the outer edge.</summary>
            private void PaintBands(Ctx c, IReadOnlyList<Part> parts, Style veil)
            {
                for (var i = 0; i < Veils; i++) FillParts(c, parts, _half * (-.92 + i * .1), _half * (.98 - i * .033), veil);
            }

            private void PaintHot(Ctx c, IReadOnlyList<Part> parts)
            {
                if (parts.Count == 0) return;
                FillParts(c, parts, -_half, _half, _o.Hot);
                PaintBands(c, parts, Kit.Rgba(Kit.Mix(_o.Hot, White, .7), .102));
            }

            private static double VeilAt(double p) => .05 + .039 * p;

            private void PaintLit(Ctx c)
            {
                FillParts(c, _cool, -_half, _half, Ramp(c, (k, p) => Kit.Rgba(k, .74 + .26 * p)));
                PaintBands(c, _cool, Ramp(c, (k, p) => Kit.Rgba(Kit.Mix(k, White, .85), VeilAt(p))));
                PaintHot(c, _hot);
            }

            /// <summary>What the shift cue adds to the lit bar when full: the same bands, over the ones already there.</summary>
            private void PaintCue(Ctx c) => PaintBands(c, _cool, Ramp(c, (k, p) => Kit.Rgba(Kit.Mix(k, White, .85), Boost / (1 - VeilAt(p)))));

            private void PaintTicks(Ctx c, bool on)
            {
                for (var r = 250; r < Scale.Max; r += 250)
                {
                    var thousand = r % 1000 == 0;
                    if (!thousand && r < Scale.Bend && r % 500 != 0) continue;
                    var q = At(Scale.Place(r));
                    var from = thousand ? -_half : _half * .45;
                    Kit.Line(c, X(q.X + q.CutX * from), q.Y + q.CutY * from, X(q.X + q.CutX * _half), q.Y + q.CutY * _half, thousand ? 3.5 : 2,
                             on ? Dark : r >= Scale.Red ? _o.Hot : _o.Ink, on ? .62 : thousand ? .8 : .45, 0);
                }
            }

            /// <summary>Outside the bar: a mark for each thousand, and the rail that tells where the red starts whatever the colours.</summary>
            private void PaintMarks(Ctx c)
            {
                for (var r = 0; r <= Scale.Max; r += 1000)
                {
                    var q = At(Scale.Place(r));
                    double a = _half + 6, b = _half + 15;
                    Kit.Line(c, X(q.X + q.CutX * a), q.Y + q.CutY * a, X(q.X + q.CutX * b), q.Y + q.CutY * b, 3.5, r >= Scale.Red ? _o.Hot : _o.Ink, 1, 0);
                }
                FillBand(c, Red, Length, -_half - 7, -_half - 3, _o.Hot);
            }

            private Sprite[] MakeNumbers()
            {
                var made = new List<Sprite>();
                for (var i = 0; i * 1000 <= Scale.Max; i++)
                {
                    var q = At(Scale.Place(i * 1000));
                    var d = _half + 39;
                    made.Add(Written(_look, i.ToString(CultureInfo.InvariantCulture), X(q.X + q.CutX * d), q.Y + q.CutY * d, 38, 700,
                                     new Coat { Rim = Rim, Fill = i * 1000 >= Scale.Red ? _o.Hot : _o.Ink }));
                }
                return made.ToArray();
            }

            public void Dispose()
            {
                foreach (var p in new[] { Unlit, Glass, Marks, TicksOn, TicksOff, _lit, _cue, _alarm, _echo }) p?.Dispose();
                foreach (var n in Numbers) n.Dispose();
                _shape.Path.Dispose();
            }
        }

        /// <summary>How many bands the light is made of, and how much stronger each gets at the shift point.</summary>
        private const int Veils = 14;
        private const double Boost = .056;

        private static double HalfOf(LightInk o) => o["bar"] == "fina" ? 13 : 24;

        /// <summary>Thin lines across, taken out of what is already painted.</summary>
        private static void Scan(Ctx c, double y, double h, double a)
        {
            c.Save();
            c.Composite = "destination-out";
            c.FillStyle = Kit.Rgba(SKColors.Black, a);
            c.BeginPath();
            for (var i = y; i < y + h; i += 6) c.Rect(0, i, Wide, 1.5);
            c.Fill();
            c.Restore();
        }

        // ---- The figures ----

        /// <summary>How a text is painted.</summary>
        private struct Coat
        {
            public SKColor? Fill, Stroke, Rim, Halo;
            public double Glow;
            /// <summary>The widest it may be (it narrows); 0 = as it comes.</summary>
            public double Max;
            /// <summary>Combed by the thin lines of the front figures.</summary>
            public bool Combed;
        }

        /// <summary>
        /// A text leaning like the bar's end, centred on (x, y) by the height of its capitals. The letter O stands for the
        /// zero: without the cut through it, it reads quicker.
        /// </summary>
        private static void Write(Ctx c, string text, double x, double y, double size, int weight, in Coat coat)
        {
            if (text.IndexOf('0') >= 0) text = text.Replace('0', 'O');
            c.Save();
            c.Translate(x, y);
            c.Transform(1, 0, -Lean, 1, 0, 0);
            c.Font(weight, size, Face);
            c.TextAlign = "center";
            c.LineJoin = "round";
            var drawn = weight == 600 ? HalfBold.Of(text, size) : null;
            var wide = drawn?.Wide ?? c.MeasureText(text);
            // The mock-up's browser measures letters by whole units, up.
            var down = Math.Ceiling((drawn?.Capital ?? c.Ascent("H")) - .01) / 2;
            if (coat.Max > 0 && wide > coat.Max) c.Scale(coat.Max / wide, 1);
            if (drawn != null)
            {
                // The baseline on a whole pixel, as pictures are: the figures' tops and feet come out sharp.
                var m = c.GetTransform();
                var foot = m.ScaleY * down + m.TransY;
                c.Translate(-wide / 2, down + (Math.Round(foot) - foot) / m.ScaleY);
            }
            void Line(double width, SKColor colour)
            {
                c.LineWidth = width;
                c.StrokeStyle = colour;
                if (drawn != null) c.Stroke(drawn.Shape);
                else c.StrokeText(text, 0, down);
            }
            if (coat.Rim != null) Line(3.5 + size * .016, coat.Rim.Value);
            if (coat.Stroke != null) Line(2, coat.Stroke.Value);
            if (coat.Fill != null)
            {
                if (coat.Halo != null && coat.Glow > 0)
                {
                    c.ShadowColor = coat.Halo.Value;
                    c.ShadowBlur = size * .12 * coat.Glow * c.PixelsPerUnit;
                }
                c.FillStyle = coat.Fill.Value;
                if (drawn != null) c.Fill(drawn.Shape);
                else c.FillText(text, 0, down);
            }
            c.Restore();
        }

        /// <summary>
        /// The typeface at weight 600, which the app does not carry: each outline between its 500 and its 700, which is how
        /// the typeface makes its own weights (the same points, moved in a straight line).
        /// </summary>
        private sealed class HalfBold
        {
            /// <summary>How far from the 500 to the 700 it is (compared with the browser's own 600).</summary>
            private const float Way = .55f;
            private const float Em = 1000;
            private static readonly Dictionary<(string, double), HalfBold> Kept = new Dictionary<(string, double), HalfBold>();
            private static SKFont? _light, _bold;

            public readonly Trace Shape = new Trace();
            public double Wide, Capital;

            public static HalfBold Of(string text, double size)
            {
                if (Kept.TryGetValue((text, size), out var made)) return made;
                // Only single figures and the names of units come here.
                if (Kept.Count > 60) Kept.Clear();
                return Kept[(text, size)] = new HalfBold(text, size);
            }

            private HalfBold(string text, double size)
            {
                _light ??= Open("Orbitron-500");
                _bold ??= Open("Orbitron-700");
                var k = size / Em;
                foreach (var ch in text)
                {
                    ushort a = _light.GetGlyph(ch), b = _bold.GetGlyph(ch);
                    using (var part = Between(_light.GetGlyphPath(a), _bold.GetGlyphPath(b)))
                    {
                        part.Transform(SKMatrix.CreateScaleTranslation((float)k, (float)k, (float)Wide, 0));
                        Shape.Path.AddPath(part);
                    }
                    Wide += Kit.Lerp(_light.MeasureText(new[] { a }), _bold.MeasureText(new[] { b }), Way) * k;
                }
                Capital = Kit.Lerp(Faces.Ascent(Face, 500, "H"), Faces.Ascent(Face, 700, "H"), Way) * size;
            }

            private static SKFont Open(string name)
            {
                using (var s = Faces.Source(name))
                using (var data = s == null ? null : SKData.Create(s))
                {
                    var face = data == null ? SKTypeface.Default : SKTypeface.FromData(data) ?? SKTypeface.Default;
                    return new SKFont(face, Em) { Hinting = SKFontHinting.None, Subpixel = true, LinearMetrics = true };
                }
            }

            private static SKPath Between(SKPath? a, SKPath? b)
            {
                var made = new SKPath();
                if (a == null || b == null) return made;
                using (a)
                using (b)
                {
                    SKPoint[] pa = new SKPoint[4], pb = new SKPoint[4];
                    SKPoint Mid(int i) => new SKPoint(pa[i].X + (pb[i].X - pa[i].X) * Way, pa[i].Y + (pb[i].Y - pa[i].Y) * Way);
                    using (var one = a.CreateRawIterator())
                    using (var two = b.CreateRawIterator())
                        while (true)
                        {
                            var verb = one.Next(pa);
                            if (verb != two.Next(pb))
                            {
                                // Not the same drawing in both: the lighter one as it is.
                                made.Rewind();
                                made.AddPath(a);
                                return made;
                            }
                            switch (verb)
                            {
                                case SKPathVerb.Move: made.MoveTo(Mid(0)); break;
                                case SKPathVerb.Line: made.LineTo(Mid(1)); break;
                                case SKPathVerb.Quad: made.QuadTo(Mid(1), Mid(2)); break;
                                case SKPathVerb.Cubic: made.CubicTo(Mid(1), Mid(2), Mid(3)); break;
                                case SKPathVerb.Close: made.Close(); break;
                                case SKPathVerb.Done: return made;
                            }
                        }
                }
            }
        }

        /// <summary>The same text, painted once and kept.</summary>
        private static Sprite Written(LookKey look, string text, double x, double y, double size, int weight, Coat coat)
        {
            // Wide enough for any figure or unit, with its outline and what its halo reaches.
            double room = size * .03 + 5 + (coat.Halo != null ? size * .2 * coat.Glow : 0), half = size * .46 * text.Length, high = size * .62 + room;
            half = (coat.Max > 0 ? Math.Min(half, coat.Max / 2) : half) + size * .06 + room;
            return new Sprite(look, x - half, y - high, x + half, y + high, c =>
            {
                Write(c, text, x, y, size, weight, coat);
                if (coat.Combed) Scan(c, 180, 330, .26);
            });
        }

        /// <summary>The pictures painted for one size and look.</summary>
        private sealed class Pictures : IDisposable
        {
            private const int Most = 400;
            /// <summary>By text, place, size, fill, outline and whether it glows (or, for a lamp, is lit).</summary>
            private readonly Dictionary<(string, double, double, double, uint, uint, bool), Sprite> _kept =
                new Dictionary<(string, double, double, double, uint, uint, bool), Sprite>();
            private readonly LookKey _look;
            private Sprite? _shade;

            public Pictures(LookKey look)
            {
                _look = look;
            }

            /// <summary>One soft dark patch that goes with the bar, under everything; none at a shade of 0.</summary>
            public Sprite? Shade(LightInk o) => o.Shade > 0 ? _shade ??= new Sprite(_look, 0, 0, Wide, High, c => PaintShade(c, o)) : null;

            private static void PaintShade(Ctx c, LightInk o)
            {
                using (var veil = new Layer((int)Wide / 2, (int)High / 2))
                {
                    var g = veil.C;
                    g.Scale(.5, .5);
                    Kit.Shade(g, X(o, 530), 300, 350, 226, .58, o);
                    Kit.Shade(g, X(o, 335), 300, 220, 226, .26, o);
                    for (var i = 0; i <= 40; i++)
                    {
                        var q = At(Length * i / 40);
                        double x = q.X + q.OutX * 13, y = q.Y + q.OutY * 13, r = Math.Min(88, Math.Min(High - y, Wide - x));
                        Kit.Shade(g, X(o, x), y, r, r, .085, o);
                    }
                    Bar.Enlarge(c, veil);
                }
            }

            public void Draw(Ctx c, string text, double x, double y, double size, int weight, in Coat coat)
            {
                var key = (text, x, y, size, (uint)(coat.Fill ?? SKColors.Empty), (uint)(coat.Stroke ?? SKColors.Empty), coat.Halo != null);
                if (!_kept.TryGetValue(key, out var made))
                {
                    if (_kept.Count >= Most) Forget();
                    _kept[key] = made = Written(_look, text, x, y, size, weight, coat);
                }
                made.Draw(c);
            }

            /// <summary>An assist's plate, lit or not.</summary>
            public void Lamp(Ctx c, string name, bool on, double x, double y, double lean, LightInk o)
            {
                var key = (name, x, y, 0.0, 0u, 0u, on);
                if (!_kept.TryGetValue(key, out var made))
                    _kept[key] = made = new Sprite(_look, x - 80, y - 27, x + 80, y + 27, g =>
                    {
                        const double w = 128 / 2.0, h = 46 / 2.0;
                        var d = h * lean;
                        g.BeginPath();
                        g.MoveTo(x - w + d, y - h);
                        g.LineTo(x + w + d, y - h);
                        g.LineTo(x + w - d, y + h);
                        g.LineTo(x - w - d, y + h);
                        g.ClosePath();
                        if (on)
                        {
                            g.FillStyle = o.C2;
                            g.Fill();
                        }
                        else
                        {
                            g.LineWidth = 1.5;
                            g.StrokeStyle = Kit.Rgba(o.Ink, .1);
                            g.Stroke();
                        }
                        Kit.Text(g, name, x, y, 36, Face, 700, on ? Dark : o.Ink, alpha: on ? 1 : .18, stretch: .86);
                    });
                made.Draw(c);
            }

            private void Forget()
            {
                foreach (var s in _kept.Values) s.Dispose();
                _kept.Clear();
            }

            public void Dispose()
            {
                Forget();
                _shade?.Dispose();
                _shade = null;
            }
        }

        private static readonly string[] Single = Array.ConvertAll("0123456789+−,.:- ".ToCharArray(), ch => ch.ToString());

        private static string Letter(char ch)
        {
            foreach (var s in Single)
                if (s[0] == ch) return s;
            return ch.ToString();
        }

        // ---- The picture ----

        // Two boxes of different sizes or colours may be drawn in turn, each with its engine.
        private readonly Shelf<BarKey, Bar> _bars = new Shelf<BarKey, Bar>(6);
        private readonly Shelf<LookKey, Pictures> _pictures = new Shelf<LookKey, Pictures>(8);
        private readonly SKPath _cut = new SKPath();
        private readonly SKPaint _paint = new SKPaint { IsAntialias = true }, _copy = new SKPaint { BlendMode = SKBlendMode.Src };
        private LightInk? _askedFor, _faced;

        private static string SpeedText(LightState t, LightInk o) => Kit.Round(Sane(t.Speed) * o.Unit).ToString(CultureInfo.InvariantCulture).PadLeft(3);

        public override void Draw(LightLayer layer, Ctx c, LightState t, LightInk o)
        {
            var m = c.GetTransform();
            var barKey = new BarKey(new LookKey(m, o, false), ScaleOf(t));
            var bar = _bars.Of(barKey) ?? _bars.Keep(barKey, new Bar(new LookKey(m, o, false), o, ScaleOf(t)));
            var lookKey = new LookKey(m, o, true);
            var pictures = _pictures.Of(lookKey) ?? _pictures.Keep(lookKey, new Pictures(lookKey));
            var rpm = Sane(t.Rpm);
            var tip = bar.Scale.Place(rpm);
            switch (layer)
            {
                case LightLayer.Back:
                    // The first thing in a clear layer: copied as it is.
                    pictures.Shade(o)?.Draw(c, _copy);
                    bar.Unlit.Draw(c);
                    Echo(c, bar, t, o, tip);
                    // In 3D the glass goes with the light that runs in it, and the outlines stay at the height of their figures.
                    if (!o.D3)
                    {
                        bar.Glass.Draw(c);
                        Outlines(c, pictures, t, o, false);
                    }
                    break;
                case LightLayer.Light:
                    if (o.D3) bar.Glass.Draw(c);
                    Light(c, bar, t, o, rpm, tip);
                    if (t.ShiftNow) Alarm(c, o);
                    Thread(c, o);
                    Field(c, pictures, t, o);
                    break;
                default:
                    if (o.D3) Outlines(c, pictures, t, o, true);
                    Front(c, bar, pictures, t, o);
                    break;
            }
        }

        private static double X(LightInk o, double x) => o.Mirror ? Wide - x : x;
        private static double SpeedX(LightInk o) => o.Mirror ? 254 : 526;
        private static double GearX(LightInk o) => X(o, o.Mirror ? 350 : 341);

        /// <summary>The echo of the lit part, which fades out near the tip.</summary>
        private void Echo(Ctx c, Bar bar, LightState t, LightInk o, double tip)
        {
            double to = At(tip).X + 12, from = FootX - 30, near = Math.Max(0, 1 - 90 / (to - from)), red = At(bar.Red).X;
            var m = c.GetTransform();
            double side = o.Mirror ? -1 : 1, half = HalfOf(o);
            _cut.Rewind();
            Band(_cut, o.Mirror, -12, tip + 24 >= Length ? Length + 12 : tip + 24, -half - 3, half + 3);
            _cut.Transform(new SKMatrix(m.ScaleX, 0, (float)(side * EchoX * m.ScaleX + m.TransX), 0, m.ScaleY, (float)(EchoY * m.ScaleY + m.TransY), 0, 0, 1));
            SKPoint P(double x) => new SKPoint((float)((X(o, x) + side * EchoX) * m.ScaleX + m.TransX), 0);
            SKColor Lit(double p, double a) => Kit.Rgba(t.ShiftNow ? o.Hot : Bar.Pale(Kit.Tone(o, (from + (to - from) * p - FootX) / (red - FootX))), a);
            _fade[0] = Lit(0, .3);
            _fade[1] = Lit(near, .42);
            _fade[2] = Lit(1, 0);
            _fadeAt[1] = (float)near;
            var g = c.G;
            g.Save();
            g.ResetMatrix();
            // The cut needs no smooth edge: the echo is soft and nearly gone there.
            g.ClipPath(_cut, SKClipOperation.Intersect, false);
            using (var fade = SKShader.CreateLinearGradient(P(from), P(to), _fade, _fadeAt, SKShaderTileMode.Clamp))
            {
                bar.Echo.Up.Through(g, fade, _paint);
                bar.Echo.Along.Through(g, fade, _paint);
            }
            g.Restore();
        }

        private readonly SKColor[] _fade = new SKColor[3];
        private readonly float[] _fadeAt = { 0, 0, 1 };

        /// <summary>The second outline of the big figures.</summary>
        private static void Outlines(Ctx c, Pictures pictures, LightState t, LightInk o, bool combed)
        {
            var side = o.Mirror ? -1 : 1;
            var coat = new Coat { Stroke = Kit.Rgba(o.C1, .55), Combed = combed };
            Speed(c, pictures, t, o, 7 * side, coat);
            coat.Max = 160;
            if (!t.ShiftNow) pictures.Draw(c, t.Gear ?? "", GearX(o) + 8 * side, GearY + 8, GearSize, 700, coat);
        }

        private static void Speed(Ctx c, Pictures pictures, LightState t, LightInk o, double off, in Coat coat)
        {
            var text = SpeedText(t, o);
            for (var i = 0; i < text.Length; i++)
                if (text[i] != ' ') pictures.Draw(c, Letter(text[i]), SpeedX(o) + (i - 1) * SpeedStep + off, SpeedY + Math.Abs(off), SpeedSize, 600, coat);
        }

        private void Light(Ctx c, Bar bar, LightState t, LightInk o, double rpm, double tip)
        {
            var half = HalfOf(o);
            var now = t.ShiftNow;
            var end = At(tip);
            // Only the tip cuts the lit bar: on its other sides the cut passes outside it.
            var lit = Cut(c, o, -5, tip >= Length ? Length + 5 : tip, half + 3);
            if (now) bar.Alarm.Fill(c, lit, _paint);
            else
            {
                bar.Lit.Fill(c, lit, _paint);
                var shift = Kit.Clamp(Sane(t.Shift));
                if (shift > 0)
                {
                    // As strong as each of the bands getting whiter by that much.
                    var k = (1 - Math.Pow(1 - Boost * shift, Veils)) / (1 - Math.Pow(1 - Boost, Veils));
                    _paint.Color = SKColors.Black.WithAlpha((byte)Kit.Round(255 * k));
                    bar.Cue.Fill(c, lit, _paint);
                    _paint.Color = SKColors.Black;
                }
            }
            // The light gathers just before the tip.
            c.FillStyle = c.CreateLinearGradient(X(o, end.X - 75), 0, X(o, end.X), 0).Add(0, Kit.Rgba(White, 0)).Add(1, Kit.Rgba(White, .4));
            _tail.Path.Rewind();
            foreach (var p in bar.All)
                if (p.From < tip && Math.Min(p.To, tip) > tip - 170) Band(_tail.Path, o.Mirror, p.From, Math.Min(p.To, tip), -half, half);
            c.Fill(_tail);
            bar.TicksOn?.Fill(c, lit, _paint);
            if (bar.TicksOff != null && tip < Length) bar.TicksOff.Fill(c, Cut(c, o, tip, Length + 5, half + 3), _paint);
            bar.Marks.Draw(c);
            var e = half + 5;
            var colour = Kit.Mix(now || rpm >= bar.Scale.Red ? o.Hot : Kit.Tone(o, rpm / bar.Scale.Red), White, .55);
            Kit.Line(c, X(o, end.X - end.CutX * e), end.Y - end.CutY * e, X(o, end.X + end.CutX * e), end.Y + end.CutY * e, 5, colour, 1, 1);
        }

        private readonly Trace _tail = new Trace();

        /// <summary>A stretch of the bar a little wider than it, in pixels.</summary>
        private SKPath Cut(Ctx c, LightInk o, double s0, double s1, double d)
        {
            _cut.Rewind();
            Band(_cut, o.Mirror, s0, s1, -d, d);
            var m = c.GetTransform();
            _cut.Transform(m);
            return _cut;
        }

        /// <summary>The shift cue: a plate behind the gear whose outer side runs along the bar.</summary>
        private static void Alarm(Ctx c, LightInk o)
        {
            const double y0 = 339, y1 = 501;
            double Out(double y) => X(o, 226 + (GearY - y) * Rake);
            double In(double y) => X(o, 436) + (GearY - y) * Lean;
            c.BeginPath();
            c.MoveTo(Out(y0), y0);
            c.LineTo(In(y0), y0);
            c.LineTo(In(y1), y1);
            c.LineTo(Out(y1), y1);
            c.ClosePath();
            c.FillStyle = c.CreateLinearGradient(0, y0, 0, y1).Add(0, Kit.Mix(o.Hot, White, .16)).Add(.4, o.Hot).Add(1, Kit.Mix(o.Hot, SKColors.Black, .22));
            c.Fill();
        }

        /// <summary>The thread between the speed and the gear, gone at both ends.</summary>
        private static void Thread(Ctx c, LightInk o)
        {
            SKColor full = Kit.Rgba(o.C2, .75), none = Kit.Rgba(o.C2, 0);
            c.FillStyle = c.CreateLinearGradient(X(o, 300), 0, X(o, 846), 0).Add(0, none).Add(.25, full).Add(.75, full).Add(1, none);
            c.FillRect(o.Mirror ? Wide - 846 : 300, 322 - 1.25, 546, 2.5);
        }

        private static void Front(Ctx c, Bar bar, Pictures pictures, LightState t, LightInk o)
        {
            Speed(c, pictures, t, o, 0, new Coat { Rim = Rim, Fill = o.Ink, Halo = Kit.Rgba(o.C1, .85), Glow = o.Glow, Combed = true });
            var gear = new Coat { Fill = o.Ink, Max = 160, Combed = true };
            if (!t.ShiftNow)
            {
                gear.Rim = Rim;
                gear.Halo = Kit.Rgba(o.C1, .9);
                gear.Glow = o.Glow;
            }
            pictures.Draw(c, t.Gear ?? "", GearX(o), GearY, GearSize, 700, gear);
            foreach (var n in bar.Numbers) n.Draw(c);
            pictures.Draw(c, o.UnitName, o.Mirror ? 500 : 772, SpeedY + 39, 36 * o.TextScale, 600, new Coat { Rim = Rim, Fill = Unit(o) });
            if (Kit.ShowsGhost(t, o)) Ghost(c, bar, t.Marks!, o);
            // The assists in a column, leaning like the rest.
            var lean = o.Mirror ? -Slant : Slant;
            Lamp(0, "TC", t.Tc);
            Lamp(1, "ABS", t.Abs);
            Lamp(2, "STAB", t.Stab);
            void Lamp(int i, string name, bool on)
            {
                // A light the player turned off is not drawn, lit or not (the owner, 2026-12-21).
                if (!o.ShowsLamp(i)) return;
                double y = 365 + i * 55, x = X(o, 793 + (365 - y) * Slant);
                pictures.Lamp(c, name, on, x, y, lean, o);
            }
        }

        private static SKColor Unit(LightInk o) => Kit.Mix(o.Ink, o.C2, .4);

        /// <summary>
        /// The ghost's marks, as on the classic speedometers (the owner, 2026-12-21): a tip on the bar's outer edge at its revs,
        /// between the bar and the numbers; its gear on a tag beside ours, on the side away from the bar's foot; its speed over
        /// the unit.
        /// </summary>
        private static void Ghost(Ctx c, Bar bar, LightGhostMarks g, LightInk o)
        {
            var q = At(bar.Scale.Place(Math.Min(bar.Scale.Max, Sane(g.Rpm))));
            var d = HalfOf(o) + 2;
            Kit.GhostTip(c, X(o, q.X + q.OutX * d), q.Y + q.OutY * d, o.Mirror ? q.OutX : -q.OutX, -q.OutY, 15, o);
            var side = o.Mirror ? -1 : 1;
            Kit.GhostGear(c, g.Gear, GearX(o) - 92 * side, GearY + 40, 32, o);
            Kit.GhostText(c, Kit.Round(g.Speed * o.Unit).ToString(CultureInfo.InvariantCulture), o.Mirror ? 500 : 772, SpeedY - 30, 38, o, font: Face);
        }

        // ---- The field beside the gear ----

        /// <summary>
        /// The pieces that are numbers are drawn here, in fixed cells and with this model's figures; the others come as they are.
        /// What the player put here stays here (the owner, 2026-12-21: with the delta chosen, it showed the boost outside a
        /// race): without a value, its empty mark.
        /// </summary>
        private void Field(Ctx c, Pictures pictures, LightState t, LightInk o)
        {
            var id = o["extra"];
            double? delta = Finite(t.Delta), lap = Finite(t.LapTime);
            double x0 = o.Mirror ? Wide - BoxX - BoxW : BoxX, x = x0 + BoxW / 2;
            switch (id)
            {
                case "delta":
                {
                    var colour = Kit.GapColour(delta, o, o.Ink);
                    Cells(c, pictures, Kit.Gap(delta, o), x, 403, 60, colour);
                    Track(c, o, x0, .5, .5 + Kit.Clamp(delta ?? 0, -1, 1) / 2, colour, true);
                    var tag = Kit.RefTag(t.DeltaRef);
                    if (tag.Length > 0) pictures.Draw(c, tag, x, BoxY + 18, 25 * o.TextScale, 600, new Coat { Rim = Rim, Fill = Unit(o), Max = BoxW });
                    break;
                }
                case "volta":
                    Cells(c, pictures, lap is double l ? Kit.Clock(l) : "–", x, 403, 60, o.Ink);
                    Track(c, o, x0, 0, lap == null ? 0 : Kit.Clamp(Sane(t.Prog)), o.C2, false);
                    break;
                case "giro":
                    Cells(c, pictures, RevText(t), x, 400, 60, Sane(t.Rpm) >= t.Red ? o.Hot : o.Ink);
                    pictures.Draw(c, "rpm", x, 463, 35 * o.TextScale, 600, new Coat { Rim = Rim, Fill = Unit(o) });
                    break;
                case "velocidade":
                    Cells(c, pictures, SpeedText(t, o), x, 400, 76, o.Ink);
                    pictures.Draw(c, o.UnitName, x, 467, 35, 600, new Coat { Rim = Rim, Fill = Unit(o) });
                    break;
                case "turbo":
                case "potencia":
                    Dial(c, pictures, t, o, id == "turbo", x0);
                    break;
                default:
                    Kit.Piece(c, id, x0, BoxY, BoxW, BoxH, t, Faced(o), "s2");
                    break;
            }
        }

        private static double? Finite(double? v) => v == null || double.IsNaN(v.Value) || double.IsInfinity(v.Value) ? null : v;

        private LightInk Faced(LightInk o)
        {
            if (_faced != null && ReferenceEquals(_askedFor, o)) return _faced;
            _askedFor = o;
            return _faced = o.With(Face);
        }

        /// <summary>The boost or the power on a small dial. An engine without a turbo shows an empty boost, never the power in its place.</summary>
        private void Dial(Ctx c, Pictures pictures, LightState t, LightInk o, bool boost, double x0)
        {
            double r = Math.Min(BoxW, BoxH) * .41, x = x0 + BoxW / 2, y = BoxY + BoxH * .53, power = Sane(t.Power);
            var blown = Sane(t.BoostMax) > 0;
            c.Save();
            c.Translate(x0, BoxY);
            PieceInk.Gauge(c, BoxW, BoxH, o, boost ? blown ? Sane(t.Boost) / t.BoostMax : 0 : t.PowerMax > 0 ? power / t.PowerMax : 0, "", "");
            c.Restore();
            var coat = new Coat { Rim = Rim, Fill = o.Ink, Max = r * 1.55 };
            // The power goes through too many numbers to keep a painting of each.
            if (boost) pictures.Draw(c, blown ? Kit.Fixed(Sane(t.Boost), o.BoostPlaces) : "–", x, y - 5, 46, 700, coat);
            else Write(c, Kit.Round(power).ToString(CultureInfo.InvariantCulture), x, y - 5, 46, 700, coat);
            pictures.Draw(c, boost ? blown ? o.BoostName : Kit.Say("sem turbo", "no turbo") : o.PowerName, x, y + r * .68, 35 * o.TextScale, 600,
                          new Coat { Rim = Rim, Fill = Unit(o), Max = BoxW - 16 });
        }

        /// <summary>The revs by tens, with the thousands apart: "6.060", " 900" in the same cells.</summary>
        private static string RevText(LightState t)
        {
            var v = (Kit.Round(Sane(t.Rpm) / 10) * 10).ToString(CultureInfo.InvariantCulture).PadLeft(t.MaxRpm >= 10000 ? 5 : 4);
            var cut = v.Length - 3;
            return v.Substring(0, cut) + (v[cut - 1] == ' ' ? "" : Kit.Portuguese ? "." : ",") + v.Substring(cut);
        }

        /// <summary>The share of the size each figure takes: nothing moves when one changes.</summary>
        private static double Cell(char ch) => ch >= '0' && ch <= '9' || ch == ' ' ? .81 : ch == '+' || ch == '−' ? .74 : .36;

        private static void Cells(Ctx c, Pictures pictures, string s, double x, double y, double size, SKColor colour)
        {
            double total = 0;
            foreach (var ch in s) total += Cell(ch);
            var u = Math.Min(size, BoxW / total);
            var at = x - total * u / 2;
            var coat = new Coat { Rim = Rim, Fill = colour };
            foreach (var ch in s)
            {
                var w = Cell(ch) * u;
                if (ch != ' ') pictures.Draw(c, Letter(ch), at + w / 2, y, u, 700, coat);
                at += w;
            }
        }

        /// <summary>A small rail with its lit stretch and, if asked, the mark of the zero.</summary>
        private static void Track(Ctx c, LightInk o, double x0, double from, double to, SKColor colour, bool mark)
        {
            const double y = 464, w = BoxW - 12;
            var a = x0 + 6;
            Kit.Line(c, a, y, a + w, y, 5, o.Ink, .24, 0);
            Kit.Line(c, a + w * from, y, a + w * to, y, 9, colour, 1, .5);
            if (mark) Kit.Line(c, x0 + BoxW / 2, y - 12, x0 + BoxW / 2, y + 12, 4, o.Ink, 1, 0);
        }
    }
}
