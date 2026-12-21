using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// What the pieces share (2026-12-20, the mock-up's pecas.js): one family of thin bright threads, combs that light up to
    /// the value and light figures in fixed cells. What does not change from one picture to the next is kept, by everything
    /// it depends on. Used by one thread, like the models.
    /// </summary>
    internal static class PieceInk
    {
        // ---- Numbers ----

        public static double Sane(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        /// <summary>From 0 to 1, whatever comes.</summary>
        public static double Share(double v) => Kit.Clamp(Sane(v));
        public static double Hypot(double x, double y) => Math.Sqrt(x * x + y * y);

        /// <summary>0 at a, 1 at b, easing in and out between them.</summary>
        public static double Smooth(double x, double a = 0, double b = 1)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        // ---- What is kept between pictures ----

        /// <summary>What a kept thing was made for.</summary>
        public readonly struct ArtKey : IEquatable<ArtKey>
        {
            private readonly string _name;
            private readonly object? _ink;
            private readonly double _a, _b, _c, _d, _e;

            public ArtKey(string name, object? ink, double a = 0, double b = 0, double c = 0, double d = 0, double e = 0)
            {
                _name = name;
                _ink = ink;
                _a = a;
                _b = b;
                _c = c;
                _d = d;
                _e = e;
            }

            public bool Equals(ArtKey o) => ReferenceEquals(_ink, o._ink) && _a == o._a && _b == o._b && _c == o._c && _d == o._d && _e == o._e && _name == o._name;
            public override bool Equals(object? o) => o is ArtKey k && Equals(k);

            public override int GetHashCode()
            {
                var h = _name.GetHashCode() * 31 + (_ink?.GetHashCode() ?? 0);
                h = h * 31 + _a.GetHashCode();
                h = h * 31 + _b.GetHashCode();
                h = h * 31 + _c.GetHashCode();
                h = h * 31 + _d.GetHashCode();
                return h * 31 + _e.GetHashCode();
            }
        }

        /// <summary>Keeps the latest things used, up to a number; the one unused for longest goes.</summary>
        public sealed class Shelf<TKey, T> where TKey : struct, IEquatable<TKey> where T : class
        {
            private sealed class Entry
            {
                public Entry(T value, long used)
                {
                    Value = value;
                    Used = used;
                }

                public readonly T Value;
                public long Used;
            }

            private readonly Dictionary<TKey, Entry> _kept = new Dictionary<TKey, Entry>();
            private readonly int _most;
            private long _clock;

            public Shelf(int most)
            {
                _most = most;
            }

            public T? Find(TKey key)
            {
                if (!_kept.TryGetValue(key, out var e)) return null;
                e.Used = ++_clock;
                return e.Value;
            }

            public T Put(TKey key, T value)
            {
                if (_kept.Count >= _most) DropOldest();
                _kept[key] = new Entry(value, ++_clock);
                return value;
            }

            private void DropOldest()
            {
                Entry? oldest = null;
                var key = default(TKey);
                foreach (var e in _kept)
                    if (oldest == null || e.Value.Used < oldest.Used)
                    {
                        oldest = e.Value;
                        key = e.Key;
                    }
                if (oldest == null) return;
                _kept.Remove(key);
                (oldest.Value as IDisposable)?.Dispose();
            }
        }

        private static readonly Shelf<(uint, uint, uint, uint), Palette> Palettes = new Shelf<(uint, uint, uint, uint), Palette>(16);
        private static readonly Shelf<ArtKey, Layer> Plates = new Shelf<ArtKey, Layer>(64);
        /// <summary>The gradients used in every picture (the ones of a plate are drawn once and need not be kept).</summary>
        public static readonly Shelf<ArtKey, Gradient> Gradients = new Shelf<ArtKey, Gradient>(160);

        /// <summary>Transparent pixels around a plate, for what passes its edge.</summary>
        private const int Margin = 4;

        /// <summary>The still part of a piece: painted once at the screen's resolution and then only copied.</summary>
        public readonly struct Plate
        {
            private readonly Layer _layer;
            private readonly double _sx, _sy;
            private readonly bool _upright;

            public Plate(Layer layer, double sx, double sy, bool upright, bool fresh)
            {
                _layer = layer;
                _sx = sx;
                _sy = sy;
                _upright = upright;
                Fresh = fresh;
            }

            /// <summary>It was just made: paint it, on <see cref="C"/>, in the piece's own units.</summary>
            public bool Fresh { get; }
            public Ctx C => _layer.C;

            public void Show(Ctx c)
            {
                if (!_upright)
                {
                    c.DrawImage(_layer, -Margin / _sx, -Margin / _sy, _layer.Width / _sx, _layer.Height / _sy);
                    return;
                }
                var m = c.GetTransform();
                c.Save();
                c.SetTransform(1, 0, 0, 1, m.TransX - Margin, m.TransY - Margin);
                c.DrawImage(_layer, 0, 0);
                c.Restore();
            }
        }

        /// <param name="more">Anything else the picture depends on.</param>
        public static Plate Still(Ctx c, string name, Palette k, double w, double h, double more = 0)
        {
            var m = c.GetTransform();
            var upright = m.SkewX == 0 && m.SkewY == 0 && m.ScaleX > 0 && m.ScaleY > 0;
            double sx = upright ? m.ScaleX : Math.Max(.01, c.PixelsPerUnit), sy = upright ? m.ScaleY : sx;
            var key = new ArtKey(name, k, w, h, sx, sy, more);
            var layer = Plates.Find(key);
            if (layer != null) return new Plate(layer, sx, sy, upright, false);
            layer = Plates.Put(key, new Layer((int)Math.Ceiling(w * sx) + 2 * Margin, (int)Math.Ceiling(h * sy) + 2 * Margin));
            layer.C.SetTransform(sx, 0, 0, sy, Margin, Margin);
            return new Plate(layer, sx, sy, upright, true);
        }

        // ---- Colour, in OKLab: as light as the eye sees it, and no grey halfway between opposite colours ----

        private readonly struct Lch
        {
            public Lch(double l, double c, double h)
            {
                L = l;
                C = c;
                H = h;
            }

            public readonly double L, C, H;
        }

        private static double ToLinear(byte b)
        {
            var v = b / 255.0;
            return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4);
        }

        private static byte ToByte(double v)
        {
            v = Math.Max(0, v);
            return (byte)Kit.Round(255 * Kit.Clamp(v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055));
        }

        private static Lch ToLch(SKColor colour)
        {
            double r = ToLinear(colour.Red), g = ToLinear(colour.Green), b = ToLinear(colour.Blue);
            var l = Math.Pow(.4122214708 * r + .5363325363 * g + .0514459929 * b, 1 / 3.0);
            var m = Math.Pow(.2119034982 * r + .6806995451 * g + .1073969566 * b, 1 / 3.0);
            var s = Math.Pow(.0883024619 * r + .2817188376 * g + .6299787005 * b, 1 / 3.0);
            var x = 1.9779984951 * l - 2.428592205 * m + .4505937099 * s;
            var y = .0259040371 * l + .7827717662 * m - .808675766 * s;
            return new Lch(.2104542553 * l + .793617785 * m - .0040720468 * s, Hypot(x, y), Math.Atan2(y, x));
        }

        private static double Cube(double v) => v * v * v;
        private static bool OnScreen(double v) => v > -.004 && v < 1.004;

        private static SKColor FromLch(double light, double chroma, double hue)
        {
            // Less and less vivid until the screen can show it.
            for (var i = 0; ; i++, chroma *= .92)
            {
                double a = chroma * Math.Cos(hue), b = chroma * Math.Sin(hue);
                double l = Cube(light + .3963377774 * a + .2158037573 * b), m = Cube(light - .1055613458 * a - .0638541728 * b);
                var s = Cube(light - .0894841775 * a - 1.291485548 * b);
                var red = 4.0767416621 * l - 3.3077115913 * m + .2309699292 * s;
                var green = -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s;
                var blue = -.0041960863 * l - .7034186147 * m + 1.707614701 * s;
                if (i > 30 || OnScreen(red) && OnScreen(green) && OnScreen(blue)) return new SKColor(ToByte(red), ToByte(green), ToByte(blue));
            }
        }

        /// <summary>From one colour to another by the short side of the wheel; halfway between opposite ones it is lighter and paler, like light.</summary>
        public static SKColor Blend(SKColor from, SKColor to, double p)
        {
            Lch a = ToLch(from), b = ToLch(to);
            var ha = a.C < .03 ? b.H : a.H;
            var d = (b.C < .03 ? ha : b.H) - ha;
            d -= Kit.Tau * Kit.Round(d / Kit.Tau);
            var far = Smooth(Math.Abs(d) / Math.PI, .3, 1) * Math.Sin(Math.PI * p);
            return FromLch(Math.Min(1, Kit.Lerp(a.L, b.L, p) + .07 * far), Kit.Lerp(a.C, b.C, p) * (1 - .45 * far), ha + d * p);
        }

        private static readonly Dictionary<(uint, int), SKColor> LiteKept = new Dictionary<(uint, int), SKColor>();

        /// <summary>Nearer to light, from 0 to 1.</summary>
        public static SKColor Lite(SKColor colour, double k)
        {
            var key = ((uint)colour, (int)Math.Round(k * 1000));
            if (LiteKept.TryGetValue(key, out var made)) return made;
            if (LiteKept.Count > 8000) LiteKept.Clear();
            var c = ToLch(colour);
            return LiteKept[key] = FromLch(Kit.Lerp(c.L, 1, k), c.C * Math.Pow(1 - k, .8), c.H);
        }

        /// <summary>Farther from it.</summary>
        public static SKColor Deep(SKColor colour, double k)
        {
            var c = ToLch(colour);
            return FromLch(c.L * (1 - k), c.C * (1 - k * .45), c.H);
        }


        /// <summary>A player's four colours with the whole family that comes from them.</summary>
        public sealed class Palette
        {
            private readonly SKColor[] _ramp = new SKColor[1001];
            private SKColor[] _blades = new SKColor[0], _smallBlades = new SKColor[0];

            public Palette(LightInk o)
            {
                A = o.C1;
                B = o.C2;
                Hot = o.Hot;
                Ink = o.Ink;
                Top = Kit.Mix(Ink, Lite(A, .6), .28);
                Bottom = Kit.Mix(Ink, Lite(B, .5), .5);
                Label = Kit.Mix(Lite(Blend(A, B, .4), .55), Ink, .3);
                Glass = Kit.Mix(Lite(A, .3), Ink, .15);
                HotTop = Lite(Hot, .72);
                HotBottom = Lite(Hot, .5);
            }

            public SKColor A { get; }
            public SKColor B { get; }
            public SKColor Hot { get; }
            public SKColor Ink { get; }
            /// <summary>The figures' two ends.</summary>
            public SKColor Top { get; }
            public SKColor Bottom { get; }
            public SKColor Label { get; }
            /// <summary>What is there but not lit.</summary>
            public SKColor Glass { get; }
            public SKColor HotTop { get; }
            public SKColor HotBottom { get; }

            /// <summary>From the first colour to the second.</summary>
            public SKColor Ramp(double p)
            {
                var i = (int)Math.Round(Kit.Clamp(p) * 1000);
                // Made when first asked for: no colour of the ramp is transparent.
                if (_ramp[i].Alpha == 0) _ramp[i] = Blend(A, B, i / 1000.0);
                return _ramp[i];
            }

            /// <summary>The pedals' blades, four colours each: the brake's and its head's, the throttle's and its head's.</summary>
            public SKColor[] Blades(bool small)
            {
                var made = small ? _smallBlades : _blades;
                if (made.Length > 0) return made;
                var count = small ? PedalsPiece.FewBlades : PedalsPiece.Blades;
                made = new SKColor[count * 4];
                SKColor from = Deep(Hot, .25), to = Lite(Hot, .25);
                for (var i = 0; i < count; i++)
                {
                    var p = i / (count - 1.0);
                    var brake = Blend(from, to, p);
                    made[i * 4] = Lite(brake, .2);
                    made[i * 4 + 1] = Lite(brake, .8);
                    made[i * 4 + 2] = Lite(Ramp(p), .2);
                    made[i * 4 + 3] = Lite(Ramp(p), .8);
                }
                return small ? _smallBlades = made : _blades = made;
            }
        }

        public static Palette Of(LightInk o)
        {
            var key = ((uint)o.C1, (uint)o.C2, (uint)o.Hot, (uint)o.Ink);
            return Palettes.Find(key) ?? Palettes.Put(key, new Palette(o));
        }

        // ---- Text: light, in fixed cells ----

        /// <summary>A typeface's measures at size 1: a figure's cell, its height and the signs' widths.</summary>
        public sealed class Cells
        {
            private const string Signs = ",.:+−°";
            private readonly double[] _signs = new double[Signs.Length];

            public Cells(string font, int weight)
            {
                for (var ch = '0'; ch <= '9'; ch++) Figure = Math.Max(Figure, Faces.Width(font, weight, Letter(ch)));
                Figure *= .97;
                Height = Faces.Ascent(font, weight, "0");
                for (var i = 0; i < Signs.Length; i++) _signs[i] = Faces.Width(font, weight, Letter(Signs[i]));
                // Plus and minus take the same room, so the number does not move when it changes sides.
                _signs[3] = _signs[4] = Math.Max(_signs[3], _signs[4]);
            }

            public double Figure { get; }
            public double Height { get; }

            public double Of(char ch)
            {
                var i = ch >= '0' && ch <= '9' ? -1 : Signs.IndexOf(ch);
                return i < 0 ? Figure : _signs[i];
            }

            public double Of(string s)
            {
                double w = 0;
                foreach (var ch in s) w += Of(ch);
                return w;
            }
        }

        private static readonly Dictionary<(string, int), Cells> CellsKept = new Dictionary<(string, int), Cells>();
        private static readonly string?[] Letters = new string?[256];

        private static string Letter(char ch) => ch < 256 ? Letters[ch] ??= ch.ToString() : ch == '−' ? "−" : ch.ToString();
        private static string FontOf(LightInk o) => o.Font ?? "Saira";

        public static Cells CellsOf(LightInk o, int weight)
        {
            var key = (FontOf(o), weight);
            return CellsKept.TryGetValue(key, out var made) ? made : CellsKept[key] = new Cells(key.Item1, weight);
        }

        /// <summary>Writes a number with its figures centred on y, and gives the size it ended up with.</summary>
        /// <param name="fit">The widest it may be; 0 = any.</param>
        /// <param name="hang">How much of the sign (on the left) or the degree mark (on the right) hangs out without pushing the number.</param>
        public static double Number(Ctx c, string s, double x, double y, double u, LightInk o, int weight = 400, SKColor? top = null, SKColor? bottom = null,
                                    double fit = 0, double hang = .5)
        {
            var m = CellsOf(o, weight);
            var full = m.Of(s);
            if (fit > 0 && full * u > fit) u = fit / full;
            u = Kit.Round(u * 4) / 4;
            if (s.Length == 0 || !(u > 0)) return u;
            var lead = s[0] == '+' || s[0] == '−' ? m.Of('+') : 0;
            var tail = s[s.Length - 1] == '°' ? m.Of('°') : 0;
            var at = x - (full + (lead - tail) * hang) * u / 2;
            var k = Of(o);
            c.Save();
            c.Translate(0, y);
            c.Font(weight, u, FontOf(o));
            c.TextBaseline = "alphabetic";
            c.LetterSpacing = 0;
            c.TextAlign = "center";
            c.FillStyle = Upright(top ?? k.Top, bottom ?? k.Bottom, u * m.Height);
            foreach (var ch in s)
            {
                var w = m.Of(ch) * u;
                if (ch != ' ') c.FillText(Letter(ch), at + w / 2, m.Height * u / 2);
                at += w;
            }
            c.Restore();
            return u;
        }

        private static Gradient Upright(SKColor top, SKColor bottom, double high)
        {
            var key = new ArtKey("text", null, (uint)top, (uint)bottom, high);
            return Gradients.Find(key) ?? Gradients.Put(key, Gradient.Linear(0, -high / 2, 0, high / 2).Add(0, top).Add(1, bottom));
        }

        public static void Word(Ctx c, string s, double x, double y, double u, LightInk o, string align = "center")
        {
            // The small words follow the player's text size (C7); the figures keep the piece's.
            u *= o.TextScale;
            c.Save();
            c.Font(400, u, FontOf(o));
            c.TextBaseline = "alphabetic";
            c.LetterSpacing = 0;
            c.TextAlign = align;
            c.FillStyle = Kit.Rgba(Of(o).Label, .95);
            c.FillText(s, x, y + .52 * u / 2);
            c.Restore();
        }

        /// <summary>
        /// Whole numbers in as many cells as they need. To lose a cell a number has to fall 2% more, so at 99 or 100 nothing
        /// wobbles. One for each piece, by the box it is drawn in.
        /// </summary>
        public sealed class Places
        {
            private readonly Dictionary<string, int> _held = new Dictionary<string, int>(StringComparer.Ordinal);

            public string Write(double value, string key, int least = 1)
            {
                var v = (long)Math.Min(1e9, Math.Max(0, Kit.Round(Sane(value))));
                var n = 1;
                for (var rest = v; rest >= 10; rest /= 10) n++;
                n = Math.Max(least, n);
                if (_held.TryGetValue(key, out var was) && was == n + 1 && v >= Math.Pow(10, n) * .98) n++;
                _held[key] = n;
                return v.ToString(CultureInfo.InvariantCulture).PadLeft(n, ' ');
            }
        }

        // ---- The family's shapes ----

        /// <summary>A round dial open at the bottom: where it starts and ends.</summary>
        public const double DialFrom = Math.PI * .75, DialTo = Math.PI * 2.25;

        /// <summary>A colour that goes with the angle, each as a function of the way along the arc (0 to 1).</summary>
        public static Gradient Sweep(double x, double y, double a0, double a1, Func<double, SKColor> colour, Func<double, double> alpha)
        {
            var g = Gradient.Conic(a0, x, y);
            var k = (a1 - a0) / Kit.Tau;
            for (var i = 0; i <= 24; i++) g.Add(i / 24.0 * k, Kit.Rgba(colour(i / 24.0), alpha(i / 24.0)));
            if (k < .999) g.Add(k + .001, Kit.Rgba(colour(1), 0)).Add(1, Kit.Rgba(colour(0), 0));
            return g;
        }

        /// <summary>A rim lit from one side: strong at the top left (the first colour), weaker across (the second), almost nothing between.</summary>
        public static Gradient Rim(double x, double y, Palette k, double least = .1) =>
            Sweep(x, y, Math.PI * .25, Math.PI * 2.25, q => Lite(k.Ramp(Math.Abs(2 * q - 1)), .35), q =>
            {
                var v = .5 - .5 * Math.Cos(q * Kit.Tau);
                return least + (.85 - least) * Math.Pow(v, 2.4) + .45 * Math.Pow(1 - v, 5);
            });

        /// <summary>Strokes a fan of ticks, in one go.</summary>
        public static void Comb(Ctx c, double x, double y, double r0, double r1, double[] angles)
        {
            c.BeginPath();
            foreach (var a in angles)
            {
                c.MoveTo(x + Math.Cos(a) * r0, y + Math.Sin(a) * r0);
                c.LineTo(x + Math.Cos(a) * r1, y + Math.Sin(a) * r1);
            }
            c.Stroke();
        }

        public static void Ring(Ctx c, double x, double y, double r, double a0, double a1, double w, Style style)
        {
            c.BeginPath();
            c.Arc(x, y, r, a0, a1);
            c.LineWidth = w;
            c.StrokeStyle = style;
            c.Stroke();
        }

        public static void Disc(Ctx c, double x, double y, double r, Style style)
        {
            c.BeginPath();
            c.Arc(x, y, r, 0, Kit.Tau);
            c.FillStyle = style;
            c.Fill();
        }

        /// <summary>A drop of light: a bright middle and a short aura of its colour.</summary>
        public static void Bead(Ctx c, double x, double y, double r, SKColor colour, LightInk o)
        {
            var key = new ArtKey("bead", null, (uint)colour, r);
            var g = Gradients.Find(key) ??
                    Gradients.Put(key, Gradient.Radial(0, 0, 0, 0, 0, r * 2.6).Add(0, Kit.Rgba(colour, .55)).Add(.38, Kit.Rgba(colour, .34)).Add(1, Kit.Rgba(colour, 0)));
            c.Save();
            c.Translate(x, y);
            Disc(c, 0, 0, r * 2.6, g);
            Disc(c, 0, 0, r, Kit.Mix(Lite(colour, .8), o.Ink, .6));
            c.Restore();
        }

        /// <summary>A lying thread that fades at both ends; <paramref name="alpha"/> is its strength in the middle.</summary>
        public static void Thread(Ctx c, double x0, double x1, double y, double w, SKColor colour, double alpha)
        {
            SKColor full = Kit.Rgba(colour, alpha), none = Kit.Rgba(colour, 0);
            c.FillStyle = c.CreateLinearGradient(x0, 0, x1, 0).Add(0, none).Add(.22, full).Add(.78, full).Add(1, none);
            c.FillRect(x0, y - w / 2, x1 - x0, w);
        }

        /// <summary>A reading's rail: lit from its start to the value, a dim thread for the rest.</summary>
        /// <param name="red">Where the red zone starts (0 to 1), when it has one.</param>
        /// <param name="one">One colour for the whole lit part; null = the player's two.</param>
        public static void Rail(Ctx c, double x, double y, double w, double value, double u, Palette k, double? red = null, SKColor? one = null)
        {
            var high = Math.Max(1.4, u * .012);
            var end = red ?? 1;
            if (value < end)
            {
                c.FillStyle = Kit.Rgba(k.Glass, .34);
                c.FillRect(x + w * value, y - high / 2, w * (end - value), high);
            }
            if (red.HasValue && value < 1)
            {
                var from = Math.Max(red.Value, value);
                c.FillStyle = Kit.Rgba(Lite(k.Hot, .2), .85);
                c.FillRect(x + w * from, y - high / 2, w * (1 - from), high);
            }
            if (value < .002) return;
            var tip = one ?? k.Ramp(value);
            var at = x + w * value;
            c.FillStyle = c.CreateLinearGradient(x, 0, at, 0).Add(0, Kit.Rgba(one ?? k.Ramp(0), .55)).Add(.7, one ?? k.Ramp(value * .7)).Add(1, Lite(tip, .55));
            c.FillRect(x, y - high * 1.15, value * w, high * 2.3);
            c.FillStyle = Lite(tip, .82);
            c.FillRect(at - high * .7, y - high * 2.6, high * 1.4, high * 5.2);
        }

        /// <summary>A unit between two threads that fade away.</summary>
        public static void Caption(Ctx c, string s, double x, double y, double u, double w, LightInk o, Palette k)
        {
            Word(c, s, x, y, u, o);
            u *= o.TextScale;
            var near = Faces.Width(FontOf(o), 500, s) * u / 2 + u * .5;
            var far = Math.Min(w * .47, near + u * 1.7);
            if (far - near < u * .6) return;
            for (var m = -1; m <= 1; m += 2)
            {
                double a = x + m * near, b = x + m * far;
                var colour = k.Ramp(m < 0 ? 0 : 1);
                c.FillStyle = c.CreateLinearGradient(a, 0, b, 0).Add(0, Kit.Rgba(colour, .9)).Add(1, Kit.Rgba(colour, 0));
                c.FillRect(Math.Min(a, b), y - Math.Max(.6, u * .025), far - near, Math.Max(1.2, u * .05));
            }
        }

        // ---- The dial ----

        private const int Ticks = 54;
        private static readonly double[] TickAngles = MakeTicks();

        private static double[] MakeTicks()
        {
            var a = new double[Ticks];
            for (var i = 0; i < Ticks; i++) a[i] = DialFrom + (DialTo - DialFrom) * (i + .5) / Ticks;
            return a;
        }

        /// <summary>
        /// A dial of 270 degrees: a thread of light outside, a comb inside, a bright tip. Two plates, one dark and one lit; the
        /// value only cuts the lit one. Also for a model that writes the number itself (empty texts).
        /// </summary>
        public static void Gauge(Ctx c, double w, double h, LightInk o, double value, string number, string unit)
        {
            var k = Of(o);
            double u = Math.Min(w, h), r = u * .455, x = w / 2, y = h * .5 + r * .12, p = Share(value), a = DialFrom + (DialTo - DialFrom) * p;
            double r1 = r * .925, r0 = r * .8;
            var dark = Still(c, "dial off", k, w, h);
            if (dark.Fresh) DialOff(dark.C, k, x, y, r, r0, r1);
            dark.Show(c);
            if (p > .002)
            {
                c.Save();
                c.BeginPath();
                c.MoveTo(x, y);
                c.Arc(x, y, r * 1.2, DialFrom, a);
                c.ClosePath();
                c.Clip();
                var lit = Still(c, "dial on", k, w, h);
                if (lit.Fresh) DialOn(lit.C, k, w, h, x, y, r, r0, r1);
                lit.Show(c);
                c.Restore();
                // Near the tip the ticks grow and brighten.
                c.LineWidth = Math.Max(1.2, r * .022);
                var tip = k.Ramp(p);
                for (int i = (int)Math.Floor(p * Ticks - .5), n = 0; i >= 0 && n < 7; i--, n++)
                {
                    double q = TickAngles[i], e = r0 - r * .075 * (1 - n / 7.0);
                    c.StrokeStyle = Lite(tip, .72 - .06 * n);
                    c.BeginPath();
                    c.MoveTo(x + Math.Cos(q) * e, y + Math.Sin(q) * e);
                    c.LineTo(x + Math.Cos(q) * r1, y + Math.Sin(q) * r1);
                    c.Stroke();
                }
                c.BeginPath();
                c.MoveTo(x + Math.Cos(a) * r * .7, y + Math.Sin(a) * r * .7);
                c.LineTo(x + Math.Cos(a) * r * 1.035, y + Math.Sin(a) * r * 1.035);
                c.LineWidth = r * .028;
                c.StrokeStyle = Lite(tip, .85);
                c.Stroke();
            }
            if (number.Length > 0) Number(c, number, x, y - r * .03, r * .62, o, fit: r * 1.26);
            if (unit.Length > 0) Word(c, unit, x, y + r * .68, Math.Max(r * .3, u * .125), o);
        }

        private static void DialOff(Ctx g, Palette k, double x, double y, double r, double r0, double r1)
        {
            Ring(g, x, y, r, DialFrom, DialTo, Math.Max(1, r * .015), Sweep(x, y, DialFrom, DialTo, q => Lite(k.Ramp(q), .2), q => .55));
            g.StrokeStyle = Sweep(x, y, DialFrom, DialTo, q => Lite(k.Ramp(q), .2), q => .38);
            Comb(g, x, y, r0 + r * .035, r1, TickAngles);
        }

        private static void DialOn(Ctx g, Palette k, double w, double h, double x, double y, double r, double r0, double r1)
        {
            // A veil of light that runs inward and fades.
            Ring(g, x, y, r * .78, DialFrom, DialTo, r * .44, Sweep(x, y, DialFrom, DialTo, k.Ramp, q => .46));
            g.Composite = "destination-in";
            var fade = g.CreateRadialGradient(x, y, r * .56, x, y, r);
            for (var i = 0; i <= 8; i++) fade.Add(i / 8.0, Kit.Rgba(SKColors.Black, Math.Pow(i / 8.0, 2.2)));
            g.FillStyle = fade;
            g.FillRect(-w, -h, 3 * w, 3 * h);
            g.Composite = "source-over";
            g.LineWidth = Math.Max(1.2, r * .022);
            g.StrokeStyle = Sweep(x, y, DialFrom, DialTo, q => Lite(k.Ramp(q), .3), q => 1);
            Comb(g, x, y, r0, r1, TickAngles);
            Ring(g, x, y, r, DialFrom, DialTo, r * .042, Sweep(x, y, DialFrom, DialTo, k.Ramp, q => .65 + .35 * q));
            Ring(g, x, y, r, DialFrom, DialTo, r * .016, Sweep(x, y, DialFrom, DialTo, q => Lite(k.Ramp(q), .75), q => .35 + .6 * q));
        }
    }

    /// <summary>A piece of this family: it starts on a whole pixel, so its threads come out sharp.</summary>
    internal abstract class ThreadPiece : LightPiece
    {
        public sealed override void Draw(Ctx c, double w, double h, LightState t, LightInk o, string key)
        {
            if (!(w > 1) || !(h > 1)) return;
            c.Save();
            var m = c.GetTransform();
            if (m.SkewX == 0 && m.SkewY == 0) c.SetTransform(m.ScaleX, 0, 0, m.ScaleY, Kit.Round(m.TransX), Kit.Round(m.TransY));
            Paint(c, w, h, t, o, PieceInk.Of(o), key);
            c.Restore();
        }

        protected abstract void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key);
    }

    /// <summary>
    /// The track lying down, as in a car's navigator, all of glass and turning with the car. No frame and no mask: the
    /// colours themselves fade in an oval near the edges. An open track (a sprint, or the path driven) is drawn from its
    /// start to its end; with none, only the car.
    /// </summary>
    internal sealed class MiniMapPiece : ThreadPiece
    {
        /// <summary>Metres between two lines of the ground's grid, and how many each way.</summary>
        private const double GridStep = 150;
        private const int GridLines = 7;
        /// <summary>The points each side of the car where the road is drawn finely.</summary>
        private const double FineReach = 24;
        /// <summary>How the light falls from the car to the edge.</summary>
        private static readonly (double at, double alpha)[] Fade = { (0, 1), (.5, 1), (.68, .74), (.82, .36), (.93, .09), (1, 0) };

        /// <summary>A place on the ground seen by the camera: where it falls, how big things are there, metres ahead of the car.</summary>
        private struct Spot
        {
            public double X, Y, Size, Ahead;
        }

        // The view of the picture being drawn.
        private double _ox, _oy, _rx, _ry, _px, _py, _rise, _scale, _camera, _near, _meX, _meY, _fx, _fy;
        // The road's two edges, point by point, and how far along each is from the car; reused from picture to picture.
        private double[] _along = new double[512];
        private Spot[] _left = new Spot[512], _right = new Spot[512];
        private bool[] _seen = new bool[512], _kept = new bool[512];
        private int _count;
        private TrackPoint[]? _spacedOf;
        private double _spacing;
        private readonly SKPaint _gridPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke };

        public override string Id => "minimapa";
        public override string Name => Kit.Say("Minimapa", "Minimap");
        public override int Order => 20;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double u = Math.Min(w, h), s = u * .085;
            _px = w / 2;
            _py = h * .72;
            _ox = w / 2;
            _oy = h * .5;
            _rx = w * .5;
            _ry = h * .5;
            c.LineJoin = "round";
            if (t.Track.Length >= 2) Ground(c, h, u, s, t.Track, t, k, o.Ghost);
            Arrow(c, _px, _py, 0, s, k.Ink, Kit.Mix(k.Ink, PieceInk.Lite(k.A, .35), .55));
        }

        private void Ground(Ctx c, double h, double u, double s, TrackPoint[] track, LightState t, PieceInk.Palette k, SKColor ghost)
        {
            var closed = t.TrackClosed && track.Length > 2;
            int n = track.Length, steps = closed ? n : n - 1;
            double prog = PieceInk.Share(t.Prog), i = prog * steps;
            var me = At(track, closed, i);
            Heading(track, closed, i, out _fx, out _fy);
            _meX = me.X;
            _meY = me.Y;
            // Pixels per metre by the car, and how far away the camera is.
            _scale = u / 600;
            _rise = h * .8;
            _camera = _rise / (.6 * _scale);
            _near = -.42 * _camera;
            Grid(c, h, u, k);

            var half = u * .032;
            // A long track's points stand farther apart: what is counted in points shrinks, so it looks the same.
            var tight = Math.Min(1, 15 / Math.Max(1, Spacing(track, closed)));
            Strip(track, closed, i, half, tight);
            Thin(c.PixelsPerUnit);
            Ribbon(c);
            Glaze(c, "map glass", k, k.A, k.B, .2, 0);
            c.BeginPath();
            Edge(c, _left);
            Edge(c, _right);
            Glaze(c, "map edges", k, PieceInk.Lite(k.A, .25), PieceInk.Lite(k.B, .3), .66, Math.Max(1, u * .0065));
            var reach = Math.Min(64 * tight, n * .3);
            Beam(c, k, closed ? reach : Math.Min(reach, steps - i));
            // The start: a light thread across. The path driven in free roam has none.
            if (closed || t.Mode != LightMode.Free) Start(c, track, closed, u, half, k);
            if (t.Ghost != null) GhostCar(c, track, closed, i, steps, u, s, PieceInk.Sane(t.Ghost.Prog) - prog, ghost);
        }

        // ---- Along the track ----

        /// <summary>A point by its number; past the ends of an open track the road goes on straight.</summary>
        private static TrackPoint Point(TrackPoint[] track, bool closed, int i)
        {
            var n = track.Length;
            if (i >= 0 && i < n) return track[i];
            if (closed)
            {
                i %= n;
                return track[i < 0 ? i + n : i];
            }
            TrackPoint end = i < 0 ? track[0] : track[n - 1], before = i < 0 ? track[1] : track[n - 2];
            var far = i < 0 ? -i : i - n + 1;
            return new TrackPoint(end.X + (end.X - before.X) * far, end.Y + (end.Y - before.Y) * far);
        }

        /// <summary>A place between points, on a smooth curve through them.</summary>
        private static TrackPoint At(TrackPoint[] track, bool closed, double along)
        {
            var b = (int)Math.Floor(along);
            var f = along - b;
            TrackPoint a = Point(track, closed, b - 1), p = Point(track, closed, b), q = Point(track, closed, b + 1), d = Point(track, closed, b + 2);
            return new TrackPoint(Curve(a.X, p.X, q.X, d.X, f), Curve(a.Y, p.Y, q.Y, d.Y, f));
        }

        private static double Curve(double a, double p, double q, double d, double f) =>
            p + f * (q - a + f * (2 * a - 5 * p + 4 * q - d + f * (3 * (p - q) + d - a))) / 2;

        /// <summary>
        /// Which way the car goes, from a little behind it to a little ahead. At the end of an open track, where the path driven
        /// always is, only from behind: the point that comes next would otherwise make the map jump.
        /// </summary>
        private static void Heading(TrackPoint[] track, bool closed, double i, out double fx, out double fy)
        {
            double ahead = closed ? 1.8 : Math.Max(0, Math.Min(1.8, track.Length - 2 - i)), behind = .8 + .4 * (1 - ahead / 1.8);
            TrackPoint a = At(track, closed, i - behind), b = At(track, closed, i + ahead);
            double dx = b.X - a.X, dy = b.Y - a.Y, l = PieceInk.Hypot(dx, dy);
            fx = l > 1e-6 ? dx / l : 0;
            fy = l > 1e-6 ? dy / l : -1;
        }

        /// <summary>The mean distance between two points, in metres.</summary>
        private double Spacing(TrackPoint[] track, bool closed)
        {
            if (ReferenceEquals(track, _spacedOf)) return _spacing;
            double sum = 0;
            var last = closed ? track.Length : track.Length - 1;
            for (var j = 0; j < last; j++)
            {
                TrackPoint a = track[j], b = track[(j + 1) % track.Length];
                sum += PieceInk.Hypot(b.X - a.X, b.Y - a.Y);
            }
            _spacedOf = track;
            return _spacing = PieceInk.Sane(sum / last);
        }

        // ---- The view ----

        private Spot See(TrackPoint p) => See(p.X, p.Y);

        private Spot See(double x, double y)
        {
            x -= _meX;
            y -= _meY;
            var ahead = x * _fx + y * _fy;
            var size = _camera / (_camera + Math.Max(_near, ahead));
            return new Spot { X = _px + (y * _fx - x * _fy) * _scale * size, Y = _py - _rise + _rise * size, Size = size, Ahead = ahead };
        }

        /// <summary>0 in the middle of the box, 1 on the oval that touches its edges.</summary>
        private double FromMiddle(double x, double y) => PieceInk.Hypot((x - _ox) / _rx, (y - _oy) / _ry);
        private double Oval(double x, double y) => 1 - PieceInk.Smooth(FromMiddle(x, y), .55, .98);

        /// <summary>
        /// Paints the path already laid with an oval light that is born at the car in one colour, goes to another and is gone at
        /// the edges. With a line width it strokes, with 0 it fills.
        /// </summary>
        private void Glaze(Ctx c, string name, PieceInk.Palette k, SKColor from, SKColor to, double alpha, double line)
        {
            c.Save();
            c.Translate(_ox, _oy);
            c.Scale(_rx, _ry);
            var key = new PieceInk.ArtKey(name, k);
            var light = PieceInk.Gradients.Find(key);
            if (light == null)
            {
                light = PieceInk.Gradients.Put(key, Gradient.Radial(0, (_py - _oy) / _ry, 0, 0, 0, 1));
                foreach (var f in Fade) light.Add(f.at, Kit.Rgba(PieceInk.Blend(from, to, Math.Min(1, f.at * 1.25)), alpha * f.alpha));
            }
            if (line > 0)
            {
                c.LineWidth = line / Math.Sqrt(_rx * _ry);
                c.StrokeStyle = light;
                c.Stroke();
            }
            else
            {
                c.FillStyle = light;
                c.Fill();
            }
            c.Restore();
        }

        // ---- The ground's grid ----

        /// <summary>Held to the world, so it runs with the car. Short pieces of one colour each: much cheaper than a gradient per line.</summary>
        private void Grid(Ctx c, double h, double u, PieceInk.Palette k)
        {
            var colour = PieceInk.Lite(k.A, .35);
            _gridPaint.StrokeWidth = (float)Math.Max(.8, u * .004);
            double gx = Kit.Round(_meX / GridStep), gy = Kit.Round(_meY / GridStep);
            for (var j = -GridLines; j <= GridLines; j++)
            {
                GridLine(c, h, colour, (gx + j) * GridStep, (gy - GridLines) * GridStep, (gx + j) * GridStep, (gy + GridLines) * GridStep);
                GridLine(c, h, colour, (gx - GridLines) * GridStep, (gy + j) * GridStep, (gx + GridLines) * GridStep, (gy + j) * GridStep);
            }
        }

        private void GridLine(Ctx c, double h, SKColor colour, double x0, double y0, double x1, double y1)
        {
            // Cuts what is behind the camera.
            double z0 = (x0 - _meX) * _fx + (y0 - _meY) * _fy, z1 = (x1 - _meX) * _fx + (y1 - _meY) * _fy;
            if (z0 < _near && z1 < _near) return;
            if (z0 < _near)
            {
                var f = (_near - z0) / (z1 - z0);
                x0 = Kit.Lerp(x0, x1, f);
                y0 = Kit.Lerp(y0, y1, f);
            }
            else if (z1 < _near)
            {
                var f = (_near - z1) / (z0 - z1);
                x1 = Kit.Lerp(x1, x0, f);
                y1 = Kit.Lerp(y1, y0, f);
            }
            // Only the part inside the oval.
            Spot p = See(x0, y0), q = See(x1, y1);
            double ax = (p.X - _ox) / _rx, ay = (p.Y - _oy) / _ry, bx = (q.X - p.X) / _rx, by = (q.Y - p.Y) / _ry;
            double a = bx * bx + by * by, b = ax * bx + ay * by, cut = b * b - a * (ax * ax + ay * ay - .9);
            if (!(cut > 0) || !(a > 0)) return;
            double t0 = Math.Max(0, (-b - Math.Sqrt(cut)) / a), t1 = Math.Min(1, (-b + Math.Sqrt(cut)) / a);
            if (t1 <= t0) return;
            const int parts = 7;
            var from = 0;
            var alpha = GridAlpha(p, q, h, t0, t1, 0);
            for (var e = 1; e <= parts; e++)
            {
                var next = e < parts ? GridAlpha(p, q, h, t0, t1, e) : -1;
                // Pieces as strong as each other are one line.
                if (next == alpha) continue;
                if (alpha > 0)
                {
                    double start = Kit.Lerp(t0, t1, from / (double)parts), end = Kit.Lerp(t0, t1, e / (double)parts);
                    _gridPaint.Color = colour.WithAlpha((byte)alpha);
                    c.G.DrawLine((float)Kit.Lerp(p.X, q.X, start), (float)Kit.Lerp(p.Y, q.Y, start), (float)Kit.Lerp(p.X, q.X, end), (float)Kit.Lerp(p.Y, q.Y, end), _gridPaint);
                }
                from = e;
                alpha = next;
            }
        }

        /// <summary>How strong (0 to 255) a piece of a line is, by its middle: it fades toward the oval's edge and in the distance.</summary>
        private int GridAlpha(in Spot p, in Spot q, double h, double t0, double t1, int part)
        {
            double middle = Kit.Lerp(t0, t1, (part + .5) / 7), y = Kit.Lerp(p.Y, q.Y, middle);
            var alpha = .22 * Oval(Kit.Lerp(p.X, q.X, middle), y) * PieceInk.Smooth(y / h, .12, .42);
            return alpha < .012 ? 0 : (int)Math.Round(255 * alpha);
        }

        // ---- The road ----

        /// <summary>The road's two edges: points close together by the car, farther apart away from it; what falls outside the oval stays out.</summary>
        private void Strip(TrackPoint[] track, bool closed, double i, double half, double tight)
        {
            var n = track.Length;
            double from = closed ? -n / 2.0 : -i, to = closed ? n / 2.0 : n - 1 - i;
            double fine = closed ? Math.Min(FineReach, n / 2.0) : FineReach, wide = Math.Max(1.5, n / 160.0) * tight;
            _count = 0;
            var rest = -fine - from;
            if (rest > 0)
                for (int j = 0, m = (int)Math.Ceiling(rest / wide); j < m; j++) Add(track, closed, i, from + j * rest / m, half);
            else if (rest < 0) Add(track, closed, i, from, half);
            for (var d = -fine; d < fine && d < to; d += .75 * tight)
                if (d >= from) Add(track, closed, i, d, half);
            rest = to - fine;
            if (rest > 0)
                for (int j = 0, m = (int)Math.Ceiling(rest / wide); j <= m; j++) Add(track, closed, i, fine + j * rest / m, half);
            else Add(track, closed, i, to, half);
        }

        private void Add(TrackPoint[] track, bool closed, double i, double d, double half)
        {
            if (_count == _along.Length)
            {
                Array.Resize(ref _along, _count * 2);
                Array.Resize(ref _left, _count * 2);
                Array.Resize(ref _right, _count * 2);
                Array.Resize(ref _seen, _count * 2);
                Array.Resize(ref _kept, _count * 2);
            }
            var at = _count++;
            _along[at] = d;
            var p = See(At(track, closed, i + d));
            _seen[at] = p.Ahead > _near && FromMiddle(p.X, p.Y) < 1.25;
            if (!_seen[at]) return;
            Across(p, See(At(track, closed, i + d + .6)), half * Math.Pow(p.Size, .85), out var nx, out var ny);
            _left[at] = new Spot { X = p.X + nx, Y = p.Y + ny };
            _right[at] = new Spot { X = p.X - nx, Y = p.Y - ny };
        }

        /// <summary>Leaves out the points the eye would not miss: a straight road, or a far one, needs few.</summary>
        private void Thin(double pixels)
        {
            double slack = .08 / Math.Max(.01, pixels), most = 24 / Math.Max(.01, pixels);
            var last = 0;
            for (var j = 0; j < _count; j++)
            {
                _kept[j] = _seen[j];
                if (!_seen[j]) continue;
                if (j == 0 || j == _count - 1 || !_seen[j - 1] || !_seen[j + 1] || _along[j] <= 0 && _along[j + 1] > 0) last = j;
                else if (Off(_left[last], _left[j + 1], last, j, _left, slack, most) || Off(_right[last], _right[j + 1], last, j, _right, slack, most)) last = j;
                else _kept[j] = false;
            }
        }

        /// <summary>Whether any of the points left out since the last kept one would be missed if this one goes too.</summary>
        private static bool Off(in Spot a, in Spot b, int last, int j, Spot[] side, double slack, double most)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, l = PieceInk.Hypot(dx, dy);
            if (l > most) return true;
            if (l < 1e-9) return false;
            for (var e = last + 1; e <= j; e++)
                if (Math.Abs((side[e].X - a.X) * dy - (side[e].Y - a.Y) * dx) > slack * l) return true;
            return false;
        }

        /// <summary>From a place on the road: a step of this size to its side.</summary>
        private static void Across(in Spot p, in Spot next, double size, out double nx, out double ny)
        {
            double dx = next.X - p.X, dy = next.Y - p.Y, l = PieceInk.Hypot(dx, dy);
            if (l == 0) l = 1;
            nx = -dy / l * size;
            ny = dx / l * size;
        }

        /// <summary>The road's whole width, as one shape for each stretch seen.</summary>
        private void Ribbon(Ctx c)
        {
            c.BeginPath();
            for (var j = 0; j < _count; j++)
            {
                if (!_seen[j]) continue;
                var first = j;
                while (j + 1 < _count && _seen[j + 1]) j++;
                if (j == first) continue;
                c.MoveTo(_left[first].X, _left[first].Y);
                for (var e = first + 1; e <= j; e++)
                    if (_kept[e]) c.LineTo(_left[e].X, _left[e].Y);
                for (var e = j; e >= first; e--)
                    if (_kept[e]) c.LineTo(_right[e].X, _right[e].Y);
                c.ClosePath();
            }
        }

        private void Edge(Ctx c, Spot[] side)
        {
            var up = true;
            for (var j = 0; j < _count; j++)
            {
                if (!_seen[j])
                {
                    up = true;
                    continue;
                }
                if (!_kept[j]) continue;
                if (up) c.MoveTo(side[j].X, side[j].Y);
                else c.LineTo(side[j].X, side[j].Y);
                up = false;
            }
        }

        /// <summary>Ahead of the car runs a stronger light that thins out to nothing.</summary>
        private void Beam(Ctx c, PieceInk.Palette k, double reach)
        {
            if (!(reach > .05)) return;
            var middle = 0;
            while (middle < _count && _along[middle] < 0) middle++;
            int first = Math.Max(0, middle - 2), last = first;
            while (last < _count && _along[last] < reach) last++;
            c.BeginPath();
            for (var e = first; e < last; e++) BeamPoint(c, e, reach, _left, _right);
            for (var e = last - 1; e >= first; e--) BeamPoint(c, e, reach, _right, _left);
            c.ClosePath();
            Glaze(c, "map beam", k, PieceInk.Lite(k.A, .12), PieceInk.Lite(k.B, .1), .85, 0);
        }

        private void BeamPoint(Ctx c, int e, double reach, Spot[] side, Spot[] other)
        {
            if (!_kept[e]) return;
            var f = .5 - .5 * (1 - Math.Pow(Kit.Clamp(_along[e] / reach), 1.6));
            c.LineTo(Kit.Lerp(side[e].X, other[e].X, f), Kit.Lerp(side[e].Y, other[e].Y, f));
        }

        private void Start(Ctx c, TrackPoint[] track, bool closed, double u, double half, PieceInk.Palette k)
        {
            var p = See(At(track, closed, 0));
            if (!(p.Ahead > _near * .8)) return;
            Across(p, See(At(track, closed, .5)), half * 1.9 * Math.Pow(p.Size, .85), out var nx, out var ny);
            c.BeginPath();
            c.MoveTo(p.X + nx, p.Y + ny);
            c.LineTo(p.X - nx, p.Y - ny);
            c.LineWidth = Math.Max(1.2, u * .014 * p.Size);
            c.StrokeStyle = Kit.Rgba(k.Ink, .95 * Oval(p.X, p.Y));
            c.Stroke();
        }

        // ---- The cars ----

        /// <summary>The ghost is never under the player: side by side on the track, it slides to one side.</summary>
        private void GhostCar(Ctx c, TrackPoint[] track, bool closed, double i, int steps, double u, double s, double gap, SKColor ghost)
        {
            if (closed) gap -= Kit.Round(gap);
            var at = closed ? i + gap * steps : Kit.Clamp(i + gap * steps, 0, steps);
            Spot p = See(At(track, closed, at)), q = See(At(track, closed, at + .6));
            double apart = u * .155, x = p.X, y = p.Y, turn = Math.Atan2(q.X - p.X, p.Y - q.Y), far = PieceInk.Hypot(x - _px, y - _py);
            if (far < apart)
            {
                var e = PieceInk.Smooth(far / apart, .72, 1);
                x = Kit.Lerp(_px + Math.Sqrt(apart * apart - far * far), x, e);
                y = Kit.Lerp(_py - Math.Sign(gap) * far, y, e);
                turn *= e;
            }
            var edge = Math.Pow(Oval(x, y), .6);
            if (!(p.Ahead > _near * .9) || !(edge > 0)) return;
            c.GlobalAlpha = edge;
            Arrow(c, x, y, turn, s * .8, PieceInk.Lite(ghost, .5), PieceInk.Lite(ghost, .08));
            c.GlobalAlpha = 1;
        }

        /// <summary>An arrow of two faces, like folded paper. The road is cut around it, which sets it apart without a dark outline.</summary>
        private static void Arrow(Ctx c, double x, double y, double turn, double s, SKColor light, SKColor shade)
        {
            double wing = s * .72, low = s * .66, notch = s * .3;
            c.Save();
            c.Translate(x, y);
            c.Rotate(turn);
            c.BeginPath();
            c.MoveTo(0, -s);
            c.LineTo(wing, low);
            c.LineTo(0, notch);
            c.LineTo(-wing, low);
            c.ClosePath();
            c.Composite = "destination-out";
            c.LineWidth = s * .42;
            c.StrokeStyle = SKColors.Black;
            c.Stroke();
            c.Composite = "source-over";
            c.FillStyle = light;
            c.Fill();
            c.BeginPath();
            c.MoveTo(0, -s);
            c.LineTo(wing, low);
            c.LineTo(0, notch);
            c.ClosePath();
            c.FillStyle = shade;
            c.Fill();
            c.Restore();
        }
    }

    /// <summary>The gap to the ghost: the number, and a comb of twelve ticks to each side, one second at the end.</summary>
    internal sealed class DeltaPiece : ThreadPiece
    {
        private const int Ticks = 12;

        public override string Id => "delta";
        public override string Name => "Delta";
        public override int Order => 30;

        /// <remarks>
        /// Without a lap to compare (free roam, a route not driven yet) the piece stays, with "–" and its ticks unlit (the owner,
        /// 2026-12-21: never another number where the delta was chosen). The reference it is against is written under the ticks.
        /// </remarks>
        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            var has = t.Delta.HasValue && !double.IsNaN(t.Delta.Value) && !double.IsInfinity(t.Delta.Value);
            var d = has ? Kit.Clamp(t.Delta!.Value, -999, 999) : 0;
            var text = Kit.Gap(has ? d : (double?)null, o);
            var none = !has || Kit.GapIsZero(d, o);
            var colour = Kit.GapColour(d, o, k.Label);
            double u = Math.Min(w, h), size = Math.Min(h * .4, w * .3), wide = Math.Min(w * .84, h * 1.5), x = w / 2, y0 = h / 2 - u * .11, y = h / 2 + u * .22;
            if (none) PieceInk.Number(c, text, x, y0, size, o, fit: w * .88);
            else PieceInk.Number(c, text, x, y0, size, o, 400, PieceInk.Lite(colour, .78), PieceInk.Lite(colour, .5), w * .88);
            var tag = Kit.RefTag(t.DeltaRef);
            if (tag.Length > 0) PieceInk.Word(c, tag, x, y + u * .19, u * .1, o);

            // The lit ticks grow to the value.
            double step = wide / 2 / Ticks, p = Kit.Clamp(Math.Abs(d)) * Ticks, high = u * .05;
            var way = Math.Sign(d);
            c.LineWidth = Math.Max(1, u * .009);
            c.StrokeStyle = Kit.Rgba(k.Glass, .42);
            c.BeginPath();
            for (var i = -Ticks; i <= Ticks; i++)
            {
                if (i == 0 || i * way > 0 && i * way <= p + .35) continue;
                var e = i % 6 != 0 ? high * .5 : high;
                c.MoveTo(x + i * step, y - e);
                c.LineTo(x + i * step, y + e);
            }
            c.Stroke();
            if (p > .05)
            {
                var tip = x + way * p * step;
                var light = c.CreateLinearGradient(x, 0, tip, 0).Add(0, Kit.Rgba(colour, .45)).Add(.6, Kit.Rgba(PieceInk.Lite(colour, .15), .95)).Add(1, PieceInk.Lite(colour, .6));
                c.StrokeStyle = light;
                c.FillStyle = light;
                c.LineWidth = Math.Max(1.6, u * .016);
                c.BeginPath();
                for (var i = 1; i <= p + .001; i++)
                {
                    var e = high * Kit.Lerp(.6, 1.7, PieceInk.Smooth(i / p));
                    c.MoveTo(x + way * i * step, y - e);
                    c.LineTo(x + way * i * step, y + e);
                }
                c.Stroke();
                c.FillRect(Math.Min(x, tip), y - Math.Max(.8, u * .006), Math.Abs(tip - x), Math.Max(1.6, u * .012));
                c.FillStyle = PieceInk.Lite(colour, .38);
                c.FillRect(tip - u * .009, y - high * 2, u * .018, high * 4);
            }
            c.FillStyle = k.Ink;
            c.FillRect(x - u * .006, y - high * 1.5, u * .012, high * 3);
        }
    }

    /// <summary>The G-force: a beam from the middle to a drop of light. In a wide box the whole circle, with the number by its side.</summary>
    internal sealed class GForcePiece : ThreadPiece
    {
        private static readonly double[] Cross = { 0, Math.PI / 2, Math.PI, Math.PI * 1.5 };

        public override string Id => "forcag";
        public override string Name => Kit.Say("Força G", "G-force");
        public override int Order => 40;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double sideways = PieceInk.Sane(t.Gx), along = PieceInk.Sane(t.Gz), u = Math.Min(w, h);
            var wide = w > h * 1.45;
            double r = u * (wide ? .44 : .41), s = u * .225;
            var number = PieceInk.CellsOf(o, 400).Of(Kit.Portuguese ? "0,00" : "0.00") * s;
            double x = wide ? w / 2 - (u * .12 + number + s * .6) / 2 : w / 2, y = wide ? h / 2 : h / 2 - u * .05;
            // Where the circle goes depends on the number's typeface too.
            var plate = PieceInk.Still(c, "g", k, w, h, x);
            if (plate.Fresh) Dial(plate.C, k, w, h, x, y, r, wide);
            plate.Show(c);

            double gx = -sideways / 1.6, gz = along / 1.6, e = PieceInk.Hypot(gx, gz), limit = e > .9 ? .9 / e : 1;
            gx *= limit * r;
            gz *= limit * r;
            if (!wide) gz = Math.Min(gz, r * .74);
            double tipX = x + gx, tipY = y + gz, far = PieceInk.Hypot(gx, gz);
            if (far > r * .05)
            {
                double nx = -gz / far, ny = gx / far, b = r * .05;
                c.FillStyle = c.CreateLinearGradient(x, y, tipX, tipY).Add(0, Kit.Rgba(k.A, .1)).Add(.55, Kit.Rgba(k.Ramp(.6), .6)).Add(1, PieceInk.Lite(k.B, .3));
                c.BeginPath();
                c.MoveTo(x, y);
                c.LineTo(tipX + nx * b, tipY + ny * b);
                c.LineTo(tipX - nx * b, tipY - ny * b);
                c.ClosePath();
                c.Fill();
            }
            PieceInk.Bead(c, tipX, tipY, r * .085, k.B, o);
            double atX = wide ? x + r + u * .12 + number / 2 : x - s * .5 * .62, atY = wide ? y : y + r * .985;
            PieceInk.Number(c, Kit.Fixed(PieceInk.Hypot(sideways, along), 2), atX, atY, s, o); // two decimals, as the G-force box (C11)
            PieceInk.Word(c, "G", atX + number / 2 + s * .12, atY + s * .04, Math.Max(s * .72, u * .12), o, "left");
        }

        private static void Dial(Ctx g, PieceInk.Palette k, double w, double h, double x, double y, double r, bool wide)
        {
            double a0 = wide ? 0 : PieceInk.DialFrom, a1 = wide ? Kit.Tau : PieceInk.DialTo, thin = Math.Max(1, r * .015);
            PieceInk.Disc(g, x, y, r, g.CreateRadialGradient(x, y, r * .25, x, y, r).Add(0, Kit.Rgba(k.A, 0)).Add(.7, Kit.Rgba(k.A, .08)).Add(1, Kit.Rgba(k.A, .24)));
            if (!wide)
            {
                // It is gone before the number.
                g.Composite = "destination-in";
                g.FillStyle = g.CreateLinearGradient(0, y + r * .35, 0, y + r * .85).Add(0, SKColors.Black).Add(1, SKColors.Black.WithAlpha(0));
                g.FillRect(0, 0, w, h);
                g.Composite = "source-over";
            }
            PieceInk.Ring(g, x, y, r, a0, a1, thin * 1.4, wide ? PieceInk.Rim(x, y, k, .4) : PieceInk.Sweep(x, y, a0, a1, q => PieceInk.Lite(k.Ramp(q), .3), q => .85));
            g.LineWidth = thin;
            g.StrokeStyle = PieceInk.Sweep(x, y, a0, a1, q => PieceInk.Lite(k.Ramp(wide ? 1 - Math.Abs(2 * q - 1) : q), .15), q => .5);
            var marks = new double[(wide ? 72 : 54) + 1];
            for (var i = 0; i < marks.Length; i++) marks[i] = a0 + (a1 - a0) * i / (marks.Length - 1);
            PieceInk.Comb(g, x, y, r * .925, r * .965, marks);
            // One g.
            g.SetLineDash(r * .03, r * .05);
            PieceInk.Ring(g, x, y, r * .625, 0, Kit.Tau, thin, Kit.Rgba(k.Glass, .5));
            g.SetLineDash();
            g.StrokeStyle = Kit.Rgba(k.Glass, .26);
            PieceInk.Comb(g, x, y, r * .1, r * .625, Cross);
        }
    }

    /// <summary>The gear, over a thread that grows from its middle as the shift point comes.</summary>
    internal sealed class GearPiece : ThreadPiece
    {
        public override string Id => "marcha";
        public override string Name => Kit.Say("Marcha", "Gear");
        public override int Order => 50;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double u = Math.Min(h, w * 1.15), x = w / 2, y = h / 2 - u * .055;
            var now = t.ShiftNow;
            if (now) PieceInk.Number(c, t.Gear, x, y, u * .96, o, 300, PieceInk.Lite(k.Hot, .72), PieceInk.Lite(k.Hot, .34), w * .86);
            else PieceInk.Number(c, t.Gear, x, y, u * .96, o, 300, fit: w * .86);
            double line = h / 2 + u * .405, half = Math.Min(w * .4, u * .36), s = now ? 1 : PieceInk.Share(t.Shift);
            PieceInk.Thread(c, x - half, x + half, line, Math.Max(1.2, u * .008), k.Glass, .4);
            if (s > .01) PieceInk.Thread(c, x - half * s, x + half * s, line, u * (.012 + .012 * s), now ? PieceInk.Lite(k.Hot, .3) : PieceInk.Lite(k.Ramp(s), .25), 1);
        }
    }

    /// <summary>The speed, with its unit between two threads.</summary>
    internal sealed class SpeedPiece : ThreadPiece
    {
        private readonly PieceInk.Places _places = new PieceInk.Places();

        public override string Id => "velocidade";
        public override string Name => Kit.Say("Velocidade", "Speed");
        public override int Order => 51;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double u = Math.Min(h * .64, w * .48), x = w / 2, y = h / 2 - u * .2;
            var size = PieceInk.Number(c, _places.Write(Math.Min(999, PieceInk.Sane(t.Speed) * o.Unit), key), x, y, u, o, 300, fit: w * .94);
            PieceInk.Caption(c, o.UnitName, x, y + size * .35 + u * .34, Math.Max(u * .25, Math.Min(w, h) * .12), w, o, k);
        }
    }

    /// <summary>The engine's speed as a number, with a rail that shows where its red zone starts.</summary>
    internal sealed class RevsPiece : ThreadPiece
    {
        private readonly PieceInk.Places _places = new PieceInk.Places();

        public override string Id => "giro";
        public override string Name => Kit.Say("Giro em número", "Revs as a number");
        public override int Order => 52;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double rpm = PieceInk.Sane(t.Rpm), tens = Kit.Round(rpm / 10) * 10;
            double u = Math.Min(h * .46, w * (t.MaxRpm >= 10000 ? .3 : .34)), x = w / 2, y = h / 2 - u * .36, wide = Math.Min(w * .84, u * 2.6);
            var red = rpm >= t.Red;
            var text = _places.Write(tens, key, 4);
            if (tens >= 1000) text = text.Insert(text.Length - 3, Kit.Portuguese ? "." : ",");
            if (red) PieceInk.Number(c, text, x, y, u, o, 300, k.HotTop, k.HotBottom, w * .92);
            else PieceInk.Number(c, text, x, y, u, o, 300, fit: w * .92);
            PieceInk.Rail(c, x - wide / 2, y + u * .68, wide, PieceInk.Share(rpm / t.MaxRpm), Math.Min(w, h), k, PieceInk.Share(t.Red / t.MaxRpm), red ? k.Hot : (SKColor?)null);
            PieceInk.Word(c, "rpm", x, y + u * 1.1, Math.Max(u * .32, Math.Min(w, h) * .12), o);
        }
    }

    /// <summary>The turbo's pressure. With an engine that has none the dial rests and says why.</summary>
    internal sealed class BoostPiece : ThreadPiece
    {
        public override string Id => "turbo";
        public override string Name => Kit.Say("Turbo", "Boost");
        public override int Order => 53;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            if (t.BoostMax > 0)
            {
                var boost = PieceInk.Sane(t.Boost);
                PieceInk.Gauge(c, w, h, o, boost / t.BoostMax, Kit.Fixed(Math.Max(0, boost), o.BoostPlaces), o.BoostName);
                return;
            }
            PieceInk.Gauge(c, w, h, o, 0, "", "");
            double u = Math.Min(w, h), y = h * .5 + u * .03;
            PieceInk.Word(c, Kit.Say("sem", "no"), w / 2, y - u * .085, u * .15, o);
            PieceInk.Word(c, "turbo", w / 2, y + u * .085, u * .15, o);
        }
    }

    internal sealed class PowerPiece : ThreadPiece
    {
        private readonly PieceInk.Places _places = new PieceInk.Places();

        public override string Id => "potencia";
        public override string Name => Kit.Say("Potência", "Power");
        public override int Order => 54;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key) =>
            PieceInk.Gauge(c, w, h, o, t.Power / (t.PowerMax > 0 ? t.PowerMax : 1), _places.Write(t.Power, key), o.PowerName);
    }

    /// <summary>The drift angle: a thin rim lit from one side, an arc born at the top and a marker whose beam goes with the car.</summary>
    internal sealed class DriftPiece : ThreadPiece
    {
        private const double Top = -Math.PI / 2;
        private static readonly double[] Small = Angles(5, 10, 20, 25, 35, 40, 50, 55), Large = Angles(15, 30, 45, 60);

        public override string Id => "drift";
        public override string Name => Kit.Say("Ângulo de drift", "Drift angle");
        public override int Order => 55;

        /// <summary>Where an angle of the car goes on the dial: once and a half as far.</summary>
        private static double On(double degrees) => Top + degrees * 1.5 * Math.PI / 180;

        private static double[] Angles(params double[] degrees)
        {
            var a = new double[degrees.Length * 2];
            for (var i = 0; i < degrees.Length; i++)
            {
                a[i * 2] = On(degrees[i]);
                a[i * 2 + 1] = On(-degrees[i]);
            }
            return a;
        }

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double drift = PieceInk.Sane(t.Drift), u = Math.Min(w, h), r = u * .458, x = w / 2, y = h / 2, v = Kit.Clamp(drift, -60, 60), a = On(v), thin = Math.Max(1, r * .013);
            // From 33 to 41 degrees it turns to the alarm's colour, in twenty steps.
            var hard = Kit.Round(PieceInk.Smooth(Math.Abs(drift), 33, 41) * 20) / 20;
            double arc = r * .625, band = r * .066;
            var plate = PieceInk.Still(c, "drift", k, w, h);
            if (plate.Fresh) Dial(plate.C, k, x, y, r, thin, arc, band);
            plate.Show(c);

            // The beam: from the marker, wider and wider, to the rim.
            c.Save();
            c.Translate(x, y);
            c.Rotate(a - Top);
            c.FillStyle = Beam(k, hard, r);
            c.BeginPath();
            c.MoveTo(-r * .075, -r * .7);
            c.LineTo(-r * .185, -r * .985);
            c.LineTo(r * .185, -r * .985);
            c.LineTo(r * .075, -r * .7);
            c.ClosePath();
            c.Fill();
            c.FillStyle = k.Ink;
            c.BeginPath();
            c.MoveTo(0, -r * .885);
            c.LineTo(r * .075, -r * .7);
            c.LineTo(-r * .075, -r * .7);
            c.ClosePath();
            c.Fill();
            c.Restore();
            if (Math.Abs(v) > .3)
            {
                // The colours are born at zero, to either side.
                c.Save();
                c.Translate(x, y);
                if (v < 0) c.Scale(-1, 1);
                c.Rotate(Top);
                var e = Math.Abs(a - Top);
                PieceInk.Ring(c, 0, 0, arc, 0, e, band, Arc(k, hard, false));
                PieceInk.Ring(c, 0, 0, arc + band * .28, 0, e, band * .3, Arc(k, hard, true));
                c.Restore();
            }
            c.FillStyle = k.Label;
            c.FillRect(x - thin * .8, y - arc - band * .9, thin * 1.6, band * 1.8);
            var alarm = hard > .5;
            PieceInk.Number(c, Kit.Round(Math.Abs(drift)).ToString("0", CultureInfo.InvariantCulture) + "°", x, y, u * .255, o, 400,
                            alarm ? k.HotTop : k.Top, alarm ? k.HotBottom : k.Bottom, hang: .7);
        }

        private static void Dial(Ctx g, PieceInk.Palette k, double x, double y, double r, double thin, double arc, double band)
        {
            PieceInk.Disc(g, x, y, r, g.CreateRadialGradient(x, y, arc * .9, x, y, r).Add(0, Kit.Rgba(k.A, 0)).Add(.12, Kit.Rgba(k.A, .1)).Add(1, Kit.Rgba(k.A, .03)));
            PieceInk.Ring(g, x, y, r, 0, Kit.Tau, thin * 1.4, PieceInk.Rim(x, y, k));
            g.LineWidth = thin;
            g.StrokeStyle = Kit.Rgba(k.Glass, .4);
            PieceInk.Comb(g, x, y, r * .915, r * .965, Small);
            g.LineWidth = thin * 1.7;
            g.StrokeStyle = Kit.Rgba(k.Label, .9);
            PieceInk.Comb(g, x, y, r * .86, r * .965, Large);
            PieceInk.Ring(g, x, y, arc, On(-60), On(60), band, Kit.Rgba(k.Glass, .2));
        }

        private static SKColor Tone(PieceInk.Palette k, double hard, double p) => hard > 0 ? PieceInk.Blend(k.Ramp(p), k.Hot, hard) : k.Ramp(p * 1.6);

        private static Gradient Beam(PieceInk.Palette k, double hard, double r)
        {
            var key = new PieceInk.ArtKey("drift beam", k, hard, r);
            var made = PieceInk.Gradients.Find(key);
            if (made != null) return made;
            var end = Tone(k, hard, 1);
            var beam = Gradient.Radial(0, 0, r * .7, 0, 0, r).Add(0, Kit.Rgba(PieceInk.Lite(end, .25), .75)).Add(.45, Kit.Rgba(end, .3)).Add(1, Kit.Rgba(end, 0));
            return PieceInk.Gradients.Put(key, beam);
        }

        private static Gradient Arc(PieceInk.Palette k, double hard, bool thread)
        {
            var key = new PieceInk.ArtKey(thread ? "drift thread" : "drift arc", k, hard);
            return PieceInk.Gradients.Find(key) ?? PieceInk.Gradients.Put(key, MakeArc(k, hard, thread));
        }

        private static Gradient MakeArc(PieceInk.Palette k, double hard, bool thread) => thread
            ? PieceInk.Sweep(0, 0, 0, Math.PI / 2, q => PieceInk.Lite(Tone(k, hard, q), .7), q => .3 + .6 * q)
            : PieceInk.Sweep(0, 0, 0, Math.PI / 2, q => Tone(k, hard, q), q => .55 + .45 * q);
    }

    /// <summary>The road's slope: the sky goes up and down with it, and the light thread is the road, leaning to its side.</summary>
    internal sealed class SlopePiece : ThreadPiece
    {
        private static readonly double[] Cross = { 0, Math.PI / 2, Math.PI, Math.PI * 1.5 };

        public override string Id => "inclinacao";
        public override string Name => Kit.Say("Inclinação da pista", "Road slope");
        public override int Order => 56;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            double bank = PieceInk.Sane(t.Bank), pitch = PieceInk.Sane(t.Pitch), u = Math.Min(w, h), r = u * .458, x = w / 2, y = h / 2;
            double hub = r * .46, thin = Math.Max(1, r * .013);
            double tilt = Kit.Clamp(bank * 1.6, -55, 55) * Math.PI / 180, rise = Kit.Clamp(pitch / 15, -1, 1) * r * .55;
            // Sky and ground, with the middle cut out.
            c.Save();
            c.BeginPath();
            c.Arc(x, y, r * .965, 0, Kit.Tau);
            c.MoveTo(x + hub, y);
            c.Arc(x, y, hub, 0, -Kit.Tau, true);
            c.Clip();
            c.Translate(x - r, y + rise - r * 2);
            var sky = PieceInk.Still(c, "slope sky", k, r * 2, r * 4);
            if (sky.Fresh) Sky(sky.C, k, r, thin);
            sky.Show(c);
            c.Restore();
            var plate = PieceInk.Still(c, "slope", k, w, h);
            if (plate.Fresh) Dial(plate.C, k, x, y, r, hub, thin);
            plate.Show(c);

            // The road.
            c.Save();
            c.Translate(x, y);
            c.Rotate(tilt);
            for (var m = -1; m <= 1; m += 2)
            {
                c.FillStyle = Road(k, m, hub, r);
                c.BeginPath();
                c.MoveTo(m * hub * 1.06, -r * .011);
                c.LineTo(m * r * .95, -r * .024);
                c.LineTo(m * r * .95, r * .024);
                c.LineTo(m * hub * 1.06, r * .011);
                c.ClosePath();
                c.Fill();
            }
            c.Restore();
            double leans = Kit.Round(Math.Abs(bank)), climbs = Kit.Round(Math.Abs(pitch));
            PieceInk.Number(c, (leans > 0 ? bank > 0 ? "+" : "−" : "") + leans.ToString("0", CultureInfo.InvariantCulture) + "°", x, y, u * .2, o, fit: hub * 1.84);
            if (climbs > 0 && u >= 150)
            {
                // Up or down, when there is room for it.
                double low = y + r * .615, s = u * .125, e = s * .2, at = x - s * .62;
                var m = pitch > 0 ? -1 : 1;
                c.FillStyle = PieceInk.Lite(k.B, .55);
                c.BeginPath();
                c.MoveTo(at - e * 1.15, low - m * e * .8);
                c.LineTo(at + e * 1.15, low - m * e * .8);
                c.LineTo(at, low + m * e * 1.2);
                c.ClosePath();
                c.Fill();
                PieceInk.Number(c, climbs.ToString("0", CultureInfo.InvariantCulture) + "°", x + s * .3, low, s, o, 500);
            }
        }

        private static void Sky(Ctx g, PieceInk.Palette k, double r, double thin)
        {
            g.FillStyle = g.CreateLinearGradient(0, r * .5, 0, r * 2)
                .Add(0, Kit.Rgba(PieceInk.Deep(k.A, .12), .14)).Add(.6, Kit.Rgba(k.A, .34)).Add(1, Kit.Rgba(PieceInk.Lite(k.A, .12), .66));
            g.FillRect(0, 0, r * 2, r * 2);
            g.FillStyle = g.CreateLinearGradient(0, r * 2, 0, r * 2.9).Add(0, Kit.Rgba(k.A, .16)).Add(1, Kit.Rgba(k.A, .02));
            g.FillRect(0, r * 2, r * 2, r * 2);
            g.FillStyle = Kit.Rgba(PieceInk.Lite(k.A, .6), .85);
            g.FillRect(0, r * 2 - thin * .6, r * 2, thin * 1.2);
        }

        private static void Dial(Ctx g, PieceInk.Palette k, double x, double y, double r, double hub, double thin)
        {
            var still = r * .77;
            PieceInk.Ring(g, x, y, r, 0, Kit.Tau, thin * 1.4, PieceInk.Rim(x, y, k));
            PieceInk.Ring(g, x, y, still, 0, Kit.Tau, thin * 1.1, Kit.Rgba(k.Ink, .5));
            g.StrokeStyle = Kit.Rgba(k.Ink, .75);
            PieceInk.Comb(g, x, y, still, still + r * .12, Cross);
            PieceInk.Disc(g, x, y, hub, Kit.Rgba(k.A, .07));
            PieceInk.Ring(g, x, y, hub, 0, Kit.Tau, thin, PieceInk.Rim(x, y, k, .12));
        }

        private static Gradient Road(PieceInk.Palette k, int side, double hub, double r)
        {
            var key = new PieceInk.ArtKey("slope road", k, side, r);
            return PieceInk.Gradients.Find(key) ??
                   PieceInk.Gradients.Put(key, Gradient.Linear(side * hub, 0, side * r * .95, 0).Add(0, Kit.Rgba(PieceInk.Lite(k.B, .2), .5)).Add(1, PieceInk.Lite(k.B, .55)));
        }
    }

    /// <summary>The brake and the throttle: two stacks of lying blades that open a little, like a V.</summary>
    internal sealed class PedalsPiece : ThreadPiece
    {
        /// <summary>How many blades a pedal has, and how many in a small box.</summary>
        internal const int Blades = 22, FewBlades = 17;

        public override string Id => "pedais";
        public override string Name => Kit.Say("Freio e acelerador", "Brake and throttle");
        public override int Order => 57;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            var u = Math.Min(w, h);
            var n = u < 170 ? FewBlades : Blades;
            double high = u * .84, wide = Math.Min(w * .22, u * .25), gap = u * .15, bottom = h / 2 + high / 2, step = high / n, thick = Math.Max(1, step * .4);
            var colours = k.Blades(u < 170);
            for (var side = 0; side < 2; side++)
            {
                var m = side == 0 ? -1 : 1;
                var lit = PieceInk.Share(side == 0 ? t.Brk : t.Thr) * n;
                for (var i = 0; i < n; i++)
                {
                    double x = w / 2 + m * (gap / 2 + i / (n - 1.0) * u * .03) - (side == 0 ? wide : 0), y = bottom - (i + .5) * step;
                    double on = Kit.Clamp(lit - i), head = on > 0 ? PieceInk.Smooth(1 - (lit - i) / 5) : 0;
                    c.FillStyle = Kit.Rgba(colours[i * 4 + side * 2], on > 0 ? .3 + .7 * on : .24);
                    c.FillRect(x, y - thick / 2, wide, thick);
                    if (head <= 0) continue;
                    c.FillStyle = Kit.Rgba(colours[i * 4 + side * 2 + 1], head * on * .9);
                    c.FillRect(x, y - thick / 2, wide, thick);
                }
            }
        }
    }

    /// <summary>The lap's clock, over a rail that shows how much of the track is done.</summary>
    internal sealed class LapPiece : ThreadPiece
    {
        public override string Id => "volta";
        public override string Name => Kit.Say("Tempo da volta", "Lap time");
        public override int Order => 58;

        protected override void Paint(Ctx c, double w, double h, LightState t, LightInk o, PieceInk.Palette k, string key)
        {
            // Without a lap (free roam) the piece stays, with "–" (the owner, 2026-12-21).
            var has = t.LapTime.HasValue && !double.IsNaN(t.LapTime.Value);
            var tenths = has ? (long)Math.Floor(Kit.Clamp(t.LapTime!.Value, 0, 1e6) * 10 + 1e-6) : 0;
            var minutes = tenths / 600;
            var text = minutes.ToString(CultureInfo.InvariantCulture) + ":" + (tenths / 10 % 60).ToString("00", CultureInfo.InvariantCulture);
            // From ten minutes on the tenths leave, so the figures stay large.
            if (minutes < 10) text += (Kit.Portuguese ? "," : ".") + (tenths % 10).ToString(CultureInfo.InvariantCulture);
            if (!has) text = "–";
            double u = Math.Min(h * .46, w * .31), x = w / 2, y = h / 2 - u * .36, wide = Math.Min(w * .84, u * 2.6);
            PieceInk.Number(c, text, x, y, u, o, 300, fit: w * .92);
            PieceInk.Rail(c, x - wide / 2, y + u * .68, wide, has ? PieceInk.Share(t.Prog) : 0, Math.Min(w, h), k);
            PieceInk.Word(c, Kit.Say("volta", "lap"), x, y + u * 1.1, Math.Max(u * .32, Math.Min(w, h) * .12), o);
        }
    }
}
