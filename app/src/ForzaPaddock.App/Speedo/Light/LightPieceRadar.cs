using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>Soft light shared by the brow model and the ghost radar.</summary>
    internal static class SoftLight
    {
        /// <summary>How the light of a glow falls, by the square of the distance from its middle (0 to 1), in 256ths.</summary>
        private static readonly double[] Fall = MakeFall();

        private static double[] MakeFall()
        {
            var fall = new double[1025];
            for (var i = 0; i < 1024; i++) fall[i] = 256 * Math.Pow(.5 + .5 * Math.Cos(Math.PI * Math.Sqrt((i + .5) / 1024)), 1.25);
            return fall;
        }

        public static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>0 at a, 1 at b, easing in and out between them.</summary>
        public static double Smooth(double x, double a = 0, double b = 1)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        private static int Most(SKColor c) => Math.Max(c.Red, Math.Max(c.Green, c.Blue));
        private static int Least(SKColor c) => Math.Min(c.Red, Math.Min(c.Green, c.Blue));

        /// <summary>A mix that does not go through grey: it gives back part of the vividness lost on the way.</summary>
        public static SKColor Blend(SKColor a, SKColor b, double t)
        {
            var m = Kit.Mix(a, b, t);
            double want = Kit.Lerp(Most(a) - Least(a), Most(b) - Least(b), t), have = Most(m) - Least(m);
            if (have < 12) return m;
            double mid = (Most(m) + Least(m)) / 2.0, k = 1 + (Math.Min(2.2, want / have) - 1) * .75;
            byte Push(byte v) => (byte)Kit.Round(Kit.Clamp(mid + (v - mid) * k, 0, 255));
            return new SKColor(Push(m.Red), Push(m.Green), Push(m.Blue));
        }

        /// <summary>
        /// An elliptical glow without an edge, over what is there. By hand, like the rest of the big soft light here: a gradient
        /// over so many pixels took several times longer. Only for a whole layer, upright and at full strength.
        /// </summary>
        public static unsafe void Glow(Ctx c, double x, double y, double rx, double ry, SKColor colour, double alpha)
        {
            if (!(alpha > 0) || !Finite(x) || !Finite(y) || !(rx > 0) || !(ry > 0)) return;
            var at = c.GetTransform();
            var to = c.Target;
            x = x * at.ScaleX + at.TransX;
            y = y * at.ScaleY + at.TransY;
            rx *= at.ScaleX;
            ry *= at.ScaleY;
            alpha = Math.Min(1, alpha);
            uint full = LightPixels.Of(colour);
            int top = LightPixels.First(y - ry, to.Height), bottom = LightPixels.First(y + ry, to.Height);
            fixed (double* fall = Fall)
                for (var row = top; row < bottom; row++)
                {
                    double v = (row + .5 - y) / ry, rest = 1 - v * v;
                    if (!(rest > 0)) continue;
                    var reach = rx * Math.Sqrt(rest);
                    int first = LightPixels.First(x - reach, to.Width), end = LightPixels.First(x + reach, to.Width);
                    var pixels = LightPixels.Row(to, row);
                    for (var i = first; i < end; i++)
                    {
                        var u = (i + .5 - x) / rx;
                        var share = (uint)(fall[(int)((u * u + v * v) * 1024)] * alpha + .5);
                        if (share > 0) pixels[i] = LightPixels.Over(LightPixels.Share(full, share), pixels[i]);
                    }
                }
        }
    }

    /// <summary>
    /// Whole rows of pixels by hand (premultiplied, two channels at a time), for the few places where a drawing call costs
    /// more than the picture: stretching, shading and cutting big soft areas.
    /// </summary>
    internal static unsafe class LightPixels
    {
        private const uint Pair = 0xFF00FF;

        public static uint Of(SKColor c) => 0xFF000000 | (uint)c.Red << 16 | (uint)c.Green << 8 | c.Blue;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint* Row(Layer layer, int y) => (uint*)((byte*)layer.Pixels + (long)y * layer.RowBytes);
        /// <summary>The first pixel whose middle is at or after a place, within 0 to the size.</summary>
        public static int First(double at, int size) => (int)Math.Max(0, Math.Min(size, Math.Ceiling(at - .5)));

        /// <summary>A pixel at a share of its strength, in 256ths.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Share(uint p, uint share) => ((p & Pair) * share >> 8 & Pair) | ((p >> 8 & Pair) * share & ~Pair);

        /// <summary>One pixel over another.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Over(uint p, uint under)
        {
            var keep = 256 - (p >> 24);
            return p + (((under & Pair) * keep >> 8 & Pair) | ((under >> 8 & Pair) * keep & ~Pair));
        }

        /// <summary>From a to b, in 256ths.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint Between(uint a, uint b, uint f)
        {
            var rest = 256 - f;
            return ((a & Pair) * rest + (b & Pair) * f >> 8 & Pair) | ((a >> 8 & Pair) * rest + (b >> 8 & Pair) * f & ~Pair);
        }

        public static void Wipe(Layer layer, int left, int top, int right, int bottom)
        {
            for (var y = top; y < bottom; y++)
                for (uint* p = Row(layer, y) + left, end = p + (right - left); p < end; p++) *p = 0;
        }

        /// <summary>Part of a picture over a layer, pixel on pixel: (x, y) is where the picture's own corner goes.</summary>
        public static void Stamp(Layer from, int left, int top, int right, int bottom, Layer to, int x, int y)
        {
            left = Math.Max(left, Math.Max(0, -x));
            right = Math.Min(right, Math.Min(from.Width, to.Width - x));
            bottom = Math.Min(bottom, Math.Min(from.Height, to.Height - y));
            for (var j = Math.Max(top, Math.Max(0, -y)); j < bottom; j++)
            {
                uint* source = Row(from, j), target = Row(to, j + y) + x;
                for (var i = left; i < right; i++)
                    if (source[i] != 0) target[i] = Over(source[i], target[i]);
            }
        }

        /// <summary>A small soft picture, stretched over a part of a layer.</summary>
        public static void Stretch(Layer from, Layer to, double x, double y, double wide, double high)
        {
            int top = First(y, to.Height), bottom = First(y + high, to.Height), left = First(x, to.Width), right = First(x + wide, to.Width), last = from.Width - 1;
            double stepY = from.Height / high, stepX = from.Width / wide;
            var line = stackalloc uint[from.Width + 1];
            for (var j = top; j < bottom; j++)
            {
                var v = Math.Max(0, Math.Min(from.Height - 1, (j + .5 - y) * stepY - .5));
                var above = (int)v;
                var f = (uint)((v - above) * 256);
                uint* a = Row(from, above), b = Row(from, Math.Min(from.Height - 1, above + 1));
                for (var i = 0; i <= last; i++) line[i] = Between(a[i], b[i], f);
                line[last + 1] = line[last];
                // Only from its first ink to its last.
                int ink = 0, end = last;
                while (ink <= last && line[ink] == 0) ink++;
                if (ink > last) continue;
                while (line[end] == 0) end--;
                int start = ink == 0 ? left : Math.Max(left, (int)(x + (ink - .5) / stepX) - 1), until = end == last ? right : Math.Min(right, (int)(x + (end + 1.5) / stepX) + 2);
                var target = Row(to, j);
                // In 65536ths of a pixel of the small picture.
                long u = (long)(((start + .5 - x) * stepX - .5) * 65536), step = (long)(stepX * 65536), most = (long)last << 16;
                for (var i = start; i < until; i++, u += step)
                {
                    var at = u < 0 ? 0 : u > most ? most : u;
                    uint p = line[at >> 16], q = line[(at >> 16) + 1];
                    if ((p | q) == 0) continue;
                    target[i] = Over(Between(p, q, (uint)(at >> 8) & 255), target[i]);
                }
            }
        }
    }

    /// <summary>
    /// The ghost radar (2026-12-20): the road ahead seen from over the car, with the ghost where it is on it. The road takes
    /// its bends from the track; without one it goes straight. Since 2026-12-21 the distance along the road is linear, with
    /// marks every 25 m (100 ft in miles) up to <see cref="Range"/> ahead, and a ghost farther away waits at the edge with its
    /// distance and gap written (the owner: "No meu teste o fantasma estava 1.5s na minha frente e no radar mostrava como se
    /// ele estivesse só um pouco à frente [...] Tem que ser mais preciso"). Before, a perspective squeezed 80 m into a few
    /// pixels and the ghost faded out past 46 m ahead and 10 m behind. The road's width is drawn larger than true, to place
    /// the ghost across it; its bends are true to the track.
    /// </summary>
    internal sealed class RadarPiece : LightPiece
    {
        internal enum Part { All, Road, Cars }

        /// <summary>The ghost's colour: the radar's, one setting for every box (ADR-0029, T8); the model's colours do not change it.</summary>
        private SKColor Ghost = new SKColor(0x9B, 0x6B, 0xFF);

        /// <summary>Metres: half the road, how far its light reaches to the sides, the ghost's trail.</summary>
        private const double RoadHalf = 5, WashHalf = 9.5, Trail = 18;
        /// <summary>Metres from the car to the radar's top edge: 1.5 s at 200 km/h (83 m) still fits, near the top.</summary>
        public const double Range = 100;
        private const int WashWide = 256, WashHigh = 32, PuffWide = 64;
        /// <summary>The soft light is painted at a third of the size: it has no detail to lose.</summary>
        private const double Coarse = .34;

        /// <summary>The ghost's open chevron, in shares of its size.</summary>
        private static readonly double[] Chevron = { 0, -.6, .4, .46, .2, .34, 0, -.06, -.2, .34, -.4, .46 };

        public override string Id => "radar";
        public override string Name => Kit.Say("Radar do fantasma", "Ghost radar");
        public override int Order => 10;

        public override void Draw(Ctx c, double w, double h, LightState t, LightInk o, string key) => Paint(c, w, h, t, o, Part.All);

        // ---- The picture in hand ----

        private double _w, _h, _cx, _top, _carY;
        /// <summary>Units per metre across the road at the car, along it (the same everywhere), and per pixel of a box 244 high.</summary>
        private double _metre, _long, _px;
        /// <summary>Metres from the car to the radar's foot.</summary>
        private double _back = 50;
        private readonly double[] _spineX = new double[29], _spineY = new double[29], _spineScale = new double[29];
        private readonly (double x, double y, double k)[] _run = new (double, double, double)[13];

        /// <param name="part">The brow model puts the road in its light layer and the cars in the front one.</param>
        public void Paint(Ctx c, double w, double h, LightState t, LightInk o, Part part)
        {
            var ghost = t.Ghost;
            if (ghost == null || !SoftLight.Finite(ghost.Ahead) || !(w > 0) || !(h > 0)) return;
            if (Ghost != o.Ghost)
            {
                Ghost = o.Ghost;
                _puff?.Dispose();
                _puff = null;
            }
            if (!Plain(c))
            {
                PaintAside(c, w, h, t, o, part);
                return;
            }
            var size = Math.Min(w / 1.2, h);
            _w = w;
            _h = h;
            _cx = w / 2;
            _top = h * .1;
            _carY = h * .64;
            _long = (_carY - _top) / Range;
            _back = (h * .93 - _carY) / _long;
            _metre = size * .22 / RoadHalf;
            _px = Math.Max(.8, size / 244);
            ReadRoad(t);
            // Where it really is along the road, on one linear scale; past the ends, at the edge with its numbers.
            double z = ghost.Ahead, x = SoftLight.Finite(ghost.Side) ? Kit.Clamp(ghost.Side, -4, 4) : 0, shown = Kit.Clamp(z, -_back, Range);
            var at = P(shown, x);
            // A tight bend can take the road out at the sides: the ghost stays in.
            at.x = Kit.Clamp(at.x, w * .08, w * .92);
            var pinned = z > Range || z < -_back;
            var near = SoftLight.Smooth(Math.Abs(z), 1.5, 9);
            if (part != Part.Cars) PaintRoad(c, t, o, shown, x, at.y, pinned ? 0 : near);
            // In a small box the cars grow.
            if (part != Part.Road) PaintCars(c, o, size * (size < 150 ? .15 : .115), shown, x, at, near, pinned ? Math.Sign(z) : 0, ghost);
        }

        /// <summary>Upright, at full strength and without a clip: the light can go straight to the pixels.</summary>
        private static bool Plain(Ctx c)
        {
            var m = c.GetTransform();
            if (m.SkewX != 0 || m.SkewY != 0 || !(m.ScaleX > 0) || !(m.ScaleY > 0) || c.GlobalAlpha < 1 || !c.G.IsClipRect) return false;
            var clip = c.G.DeviceClipBounds;
            return clip.Left <= 0 && clip.Top <= 0 && clip.Right >= c.Target.Width && clip.Bottom >= c.Target.Height;
        }

        private Layer? _aside;

        /// <summary>Through a picture of its own, with room around the box for the glows that pass its edges.</summary>
        private void PaintAside(Ctx c, double w, double h, LightState t, LightInk o, Part part)
        {
            var s = c.PixelsPerUnit;
            if (!(s > 0)) return;
            var room = h * .4;
            int wide = (int)Math.Min(4096, Math.Ceiling((w + 2 * room) * s)), high = (int)Math.Min(4096, Math.Ceiling((h + 2 * room) * s));
            var layer = _aside ??= new Layer(wide, high);
            if (!layer.Fit(wide, high)) layer.Wipe();
            var g = layer.C;
            g.Save();
            g.SetTransform(s, 0, 0, s, room * s, room * s);
            Paint(g, w, h, t, o, part);
            g.Restore();
            c.DrawImage(layer, -room, -room, wide / s, high / s);
        }

        /// <summary>
        /// A point z metres ahead along the road and x to the right of its line: its place in the box and the road's width
        /// there. Along the road the scale is the same everywhere (true distances); only the width narrows a little ahead.
        /// </summary>
        private (double x, double y, double k) P(double z, double x)
        {
            var k = Taper(z);
            return (_cx + Bend(z) * _long + x * _metre * k, _carY - z * _long, k);
        }

        /// <summary>The road's width z metres ahead, against the car's: a hint of depth that moves nothing.</summary>
        private double Taper(double z) => z >= 0 ? 1 - .4 * Kit.Clamp(z / Range) : 1 + .2 * Kit.Clamp(-z / Math.Max(1, _back));

        /// <summary>The road goes out just past the radar's top and foot (p: 0 top, 1 bottom).</summary>
        private static double Dim(double p) => SoftLight.Smooth(p, .02, .1) * (1 - SoftLight.Smooth(p, .9, .99));
        private double Edge(double x, double y) => Dim(y / _h) * (1 - SoftLight.Smooth(Math.Abs(x - _cx) / (_w / 2), .45, 1));

        // ---- The shape of the road ahead ----

        private const int Samples = 36;
        private readonly double[] _aheadZ = new double[Samples + 1], _aheadX = new double[Samples + 1];
        private bool _bends;
        private TrackPoint[]? _measured;
        private bool _measuredClosed;
        private double _reach = 1;

        private void ReadRoad(LightState t)
        {
            _bends = false;
            var track = t.Track;
            if (track == null || track.Length < 8 || !SoftLight.Finite(t.Prog)) return;
            bool closed = t.TrackClosed;
            if (!ReferenceEquals(_measured, track) || _measuredClosed != closed)
            {
                _measured = track;
                _measuredClosed = closed;
                _reach = Reach(track);
            }
            var from = t.Prog * (closed ? track.Length : track.Length - 1);
            var p = At(track, closed, from);
            var q = At(track, closed, from + .5 * _reach);
            var length = Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
            if (!(length > 0)) length = 1;
            double dx = (q.X - p.X) / length, dy = (q.Y - p.Y) / length;
            for (var k = 1; k <= Samples; k++)
            {
                var s = At(track, closed, from + (.03 * k + .012 * k * k) * _reach);
                double a = s.X - p.X, b = s.Y - p.Y;
                _aheadZ[k] = a * dx + b * dy;
                _aheadX[k] = b * dx - a * dy;
            }
            _bends = true;
        }

        /// <summary>The look ahead is counted in points: a track with its points closer than 8 m needs more of them to reach as far.</summary>
        private static double Reach(TrackPoint[] track)
        {
            double sum = 0;
            for (var i = 1; i < track.Length; i++)
            {
                double x = track[i].X - track[i - 1].X, y = track[i].Y - track[i - 1].Y;
                sum += Math.Sqrt(x * x + y * y);
            }
            var step = sum / (track.Length - 1);
            return step > 0 && SoftLight.Finite(step) ? Kit.Clamp(8 / step, 1, 40) : 1;
        }

        /// <summary>The track at a fraction of its points, rounded at each one.</summary>
        private static TrackPoint At(TrackPoint[] track, bool closed, double i)
        {
            var j = (int)Math.Floor(i);
            var f = i - j;
            TrackPoint a = Point(track, closed, j), b = Point(track, closed, j + 1), c = Point(track, closed, j + 2);
            double wa = .5 * (1 - f) * (1 - f), wb = .5 + f * (1 - f), wc = .5 * f * f;
            return new TrackPoint(wa * a.X + wb * b.X + wc * c.X, wa * a.Y + wb * b.Y + wc * c.Y);
        }

        /// <summary>A circuit goes round; an open track goes straight on past its ends.</summary>
        private static TrackPoint Point(TrackPoint[] track, bool closed, int i)
        {
            var n = track.Length;
            if (closed) return track[(i % n + n) % n];
            if (i >= 0 && i < n) return track[i];
            TrackPoint end = track[i < 0 ? 0 : n - 1], inner = track[i < 0 ? 1 : n - 2];
            double past = i < 0 ? -i : i - (n - 1);
            return new TrackPoint(end.X + (end.X - inner.X) * past, end.Y + (end.Y - inner.Y) * past);
        }

        /// <summary>How far to the side (m) the road is z metres ahead.</summary>
        private double Bend(double z)
        {
            if (!_bends || !(z > 0)) return 0;
            var k = 1;
            while (k < Samples && _aheadZ[k] < z) k++;
            var span = _aheadZ[k] - _aheadZ[k - 1];
            return Kit.Lerp(_aheadX[k - 1], _aheadX[k], Kit.Clamp((z - _aheadZ[k - 1]) / (span != 0 ? span : 1)));
        }

        // ---- The road ----

        private void PaintRoad(Ctx c, LightState t, LightInk o, double z, double x, double ghostY, double trail)
        {
            SKColor pale = Kit.Mix(o.C1, SKColors.White, .6), farther = Kit.Mix(SoftLight.Blend(o.C1, o.C2, .6), SKColors.White, .4);
            var flow = t.Time * t.Speed / 3.6 % 12;
            if (!SoftLight.Finite(flow)) flow = 0;
            // The middle line, from the foot of the box to its top.
            for (var n = 0; n < _spineX.Length; n++)
            {
                var p = P(Kit.Lerp(-_back * 1.1, Range * 1.06, n / (double)(_spineX.Length - 1)), 0);
                _spineX[n] = p.x;
                _spineY[n] = p.y;
                _spineScale[n] = _metre * p.k;
            }
            PaintSoft(c, o, z, x, ghostY, trail);
            Lines(c, 6.2, .025, .25, farther, o.C1, .3);
            Lines(c, 7.7, .025, .25, farther, o.C1, .16);
            Lines(c, RoadHalf, .15, .7, farther, o.C1, .4);
            Lines(c, RoadHalf, .05, .45, farther, pale, 1);
            // The middle dashes run with the speed.
            for (var d = 12 - flow; d < Range * 1.06; d += 12)
            {
                var q0 = P(d, -.085);
                var a = .8 * SoftLight.Smooth(d, 1.5, 9) * Edge(q0.x, q0.y);
                if (!(a > 0)) continue;
                (double x, double y, double k) q1 = P(d, .085), q2 = P(d + 4.5, .085), q3 = P(d + 4.5, -.085);
                var grow = .35 * _px;
                c.FillStyle = Kit.Rgba(pale, a);
                c.BeginPath();
                c.MoveTo(q0.x - grow, q0.y);
                c.LineTo(q1.x + grow, q1.y);
                c.LineTo(q2.x + grow, q2.y);
                c.LineTo(q3.x - grow, q3.y);
                c.Fill();
            }
            Scale(c, o, pale);
        }

        /// <summary>Screen pixels per unit of the drawing here.</summary>
        private static double Ppu(Ctx c)
        {
            var s = c.PixelsPerUnit;
            return s > 0 && SoftLight.Finite(s) ? s : 1;
        }

        /// <summary>Feet on the radar's marks with miles chosen for distances (Settings › Unidades).</summary>
        private static bool Feet(LightInk o) => o.Feet;

        /// <summary>
        /// The distance marks across the road, ahead and behind the car: every 25 m (100 ft with miles), the farthest ahead with
        /// its unit, so the ghost's distance reads off the radar (the owner, 2026-12-21).
        /// </summary>
        private void Scale(Ctx c, LightInk o, SKColor pale)
        {
            var feet = Feet(o);
            var step = feet ? 30.48 : 25;
            // Never under 10 px on the screen (the floor of the other boxes' small texts), before the text size.
            var size = Math.Max(10 / Ppu(c), 12 * _px) * o.TextScale;
            for (var n = -6; n <= 12; n++)
            {
                var z = n * step;
                if (n == 0 || z > Range + .01 || z < -_back - .01) continue;
                (double x, double y, double k) left = P(z, -RoadHalf - .3), right = P(z, RoadHalf + .3), label = P(z, -RoadHalf - 1.1);
                Kit.Line(c, left.x, left.y, right.x, right.y, Math.Max(1, .9 * _px), pale, .24, 0);
                var unit = n > 0 && z + step > Range + .01 ? (feet ? " ft" : " m") : "";
                var figure = (Math.Abs(n) * (feet ? 100 : 25)).ToString(CultureInfo.InvariantCulture) + unit;
                Kit.Text(c, figure, label.x, label.y, size, o.Font ?? "Saira", 600, pale, "right", glow: 1, glowColor: new SKColor(4, 6, 9), alpha: .8);
            }
        }

        /// <summary>The ghost's distance along the road, in the radar's unit.</summary>
        private static string Distance(double metres, LightInk o)
        {
            var away = Math.Min(99999, Math.Abs(metres) * (Feet(o) ? 3.28084 : 1));
            return ((int)Math.Round(away)).ToString(CultureInfo.InvariantCulture) + (Feet(o) ? " ft" : " m");
        }

        private readonly double[] _lineX = new double[29], _lineY = new double[29], _lineHalf = new double[29], _lineAlpha = new double[29];
        private readonly SKColor[] _lineColour = new SKColor[29];
        private double[] _cover = new double[0];

        /// <summary>
        /// A line on each side, x metres from the middle, going out where the box's edges are. It is a strip as wide at every
        /// height and of one colour on each row, so it goes row by row.
        /// </summary>
        private void Lines(Ctx c, double x, double halfWidth, double extra, SKColor top, SKColor foot, double alpha)
        {
            var at = c.GetTransform();
            extra *= _px;
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < _spineX.Length; i++)
                {
                    double px = _spineX[i] + side * x * _spineScale[i], py = _spineY[i];
                    _lineX[i] = px * at.ScaleX + at.TransX;
                    _lineY[i] = py * at.ScaleY + at.TransY;
                    _lineHalf[i] = (halfWidth * _spineScale[i] + extra) * at.ScaleX;
                    _lineColour[i] = Kit.Mix(top, foot, SoftLight.Smooth(py / _h, .05, .5));
                    _lineAlpha[i] = alpha * Edge(px, py);
                }
                PaintLine(c.Target);
            }
        }

        /// <summary>The place on the line at a height: between which two points (the higher one's index) and how far down between them.</summary>
        private double Find(double y, ref int upper)
        {
            while (upper > 1 && _lineY[upper - 1] < y) upper--;
            var tall = _lineY[upper - 1] - _lineY[upper];
            return tall > 0 ? Kit.Clamp((y - _lineY[upper]) / tall) : 0;
        }

        private unsafe void PaintLine(Layer to)
        {
            var last = _lineY.Length - 1;
            if (_cover.Length < to.Width) _cover = new double[to.Width];
            int from = (int)Math.Max(0, Math.Floor(_lineY[last])), until = (int)Math.Min(to.Height, Math.Ceiling(_lineY[0])), upper = last;
            var f = Find(from, ref upper);
            var before = Kit.Lerp(_lineX[upper], _lineX[upper - 1], f);
            for (var row = from; row < until; row++)
            {
                var start = upper;
                f = Find(row + .5, ref upper);
                var alpha = Kit.Lerp(_lineAlpha[upper], _lineAlpha[upper - 1], f);
                var half = Kit.Lerp(_lineHalf[upper], _lineHalf[upper - 1], f);
                var colour = LightPixels.Of(Kit.Mix(_lineColour[upper], _lineColour[upper - 1], f));
                f = Find(row + 1, ref upper);
                var after = Kit.Lerp(_lineX[upper], _lineX[upper - 1], f);
                // Where the road runs nearly level, a row holds a long piece of the line: more slices of it, so none is skipped.
                var slices = (int)Kit.Clamp(Math.Ceiling(Math.Abs(after - before) / Math.Max(.2, half)), 4, 48);
                before = after;
                if (!(alpha > .002)) continue;
                int low = int.MaxValue, high = -1;
                for (var n = 0; n < slices; n++)
                {
                    f = Find(row + (n + .5) / slices, ref start);
                    double x = Kit.Lerp(_lineX[start], _lineX[start - 1], f), x0 = Math.Max(0, x - half), x1 = Math.Min(to.Width, x + half);
                    if (!(x1 > x0)) continue;
                    int first = (int)x0, end = (int)Math.Ceiling(x1);
                    for (var i = first; i < end; i++) _cover[i] += Math.Min(x1, i + 1) - Math.Max(x0, i);
                    low = Math.Min(low, first);
                    high = Math.Max(high, end);
                }
                var pixels = LightPixels.Row(to, row);
                for (var i = low; i < high; i++)
                {
                    pixels[i] = LightPixels.Over(LightPixels.Share(colour, (uint)(256 * Math.Min(1, _cover[i] / slices * alpha) + .5)), pixels[i]);
                    _cover[i] = 0;
                }
            }
        }

        // ---- The light on the asphalt ----

        private sealed class Sheet
        {
            public Layer Soft = null!, Mask = null!, Ghost = null!;
            public int Used;
        }

        private readonly Dictionary<(int, int), Sheet> _sheets = new Dictionary<(int, int), Sheet>();
        private readonly Dictionary<(uint, uint), Layer> _washes = new Dictionary<(uint, uint), Layer>();
        private Layer? _puff;
        private int _clock;

        /// <summary>The light on the asphalt and the ghost's wide trail, row by row from kept profiles (no steps), on a small sheet with its four edges gone.</summary>
        private void PaintSoft(Ctx c, LightInk o, double z, double x, double ghostY, double trail)
        {
            var m = c.GetTransform();
            var sheet = SheetOf(m);
            int sw = sheet.Soft.Width, sh = sheet.Soft.Height;
            var soft = sheet.Soft;
            var g = soft.C;
            soft.Wipe();
            g.Save();
            g.SetTransform(sw / _w, 0, 0, sh / _h, 0, 0);
            // The brightness where the road is going.
            var goal = P(Range * .75, 0);
            SoftLight.Glow(g, goal.x, goal.y, _w * .3, _h * .24, o.C2, .2);
            g.Restore();
            Layer wash = WashOf(o), puff = _puff ??= MakePuff();
            double end = P(z - Trail, x).y, length = Math.Max(8 * _px, end - ghostY), toX = sw / _w;
            for (var j = 0; j < sh; j++)
            {
                double y = (j + .5) * _h / sh, d = (_carY - y) / _long;
                if (d > Range * 1.1) continue;
                double bend = Bend(d) * _long, wide = _metre * Taper(d);
                Row(soft, j, wash, (int)Kit.Round(31 * SoftLight.Smooth(d, 0, Range * .9)), (_cx + bend - WashHalf * wide) * toX, 2 * WashHalf * wide * toX, .42);
                var f = (y - ghostY) / length;
                if (!(f > -.2 && f < 1)) continue;
                var r = wide * Kit.Lerp(1.15, .7, Kit.Clamp(f));
                Row(soft, j, puff, 0, (_cx + bend + x * wide - r * 1.7) * toX, r * 3.4 * toX, trail * SoftLight.Smooth(f, -.2, .14) * (1 - SoftLight.Smooth(f, .05, 1)));
            }
            g.Save();
            g.SetTransform(1, 0, 0, 1, 0, 0);
            g.Composite = "destination-in";
            g.DrawImage(sheet.Mask, 0, 0);
            g.Restore();
            LightPixels.Stretch(soft, c.Target, m.TransX, m.TransY, _w * m.ScaleX, _h * m.ScaleY);
        }

        /// <summary>
        /// One row of a profile, stretched over one row of the sheet. By hand: a drawing call a row took longer than the rest of the radar.
        /// </summary>
        private static unsafe void Row(Layer to, int y, Layer profile, int line, double x0, double width, double alpha)
        {
            if (!(alpha > 0) || !(width > 0) || !SoftLight.Finite(x0) || !SoftLight.Finite(width)) return;
            int from = (int)Math.Max(0, Math.Min(to.Width, Math.Ceiling(x0 - .5))), until = (int)Math.Max(0, Math.Min(to.Width, Math.Ceiling(x0 + width - .5)));
            var source = (byte*)profile.Pixels + line * profile.RowBytes;
            var row = (byte*)to.Pixels + y * to.RowBytes;
            var last = profile.Width - 1;
            float step = (float)(profile.Width / width), k = (float)Math.Min(1, alpha);
            for (var x = from; x < until; x++)
            {
                var u = Math.Max(0f, Math.Min(last, (float)(x + .5 - x0) * step - .5f));
                var i = Math.Min(last - 1, (int)u);
                var f = u - i;
                byte* a = source + i * 4, b = a + 4, p = row + x * 4;
                var keep = 1 - (a[3] + (b[3] - a[3]) * f) * k / 255f;
                for (var n = 0; n < 4; n++) p[n] = (byte)Math.Min(255f, (a[n] + (b[n] - a[n]) * f) * k + p[n] * keep + .5f);
            }
        }

        /// <summary>The pictures to paint on for a box of this size in pixels.</summary>
        private Sheet SheetOf(in SKMatrix at)
        {
            int w = (int)Math.Max(1, Math.Ceiling(_w * at.ScaleX * Coarse)), h = (int)Math.Max(1, Math.Ceiling(_h * at.ScaleY * Coarse));
            // For the ghost, with room around the box for its glow.
            int wide = (int)Math.Ceiling((_w + 2 * GhostRoom * _h) * at.ScaleX) + 1, high = (int)Math.Ceiling((1 + 2 * GhostRoom) * _h * at.ScaleY) + 1;
            _clock++;
            if (_sheets.TryGetValue((w, h), out var kept))
            {
                kept.Used = _clock;
                kept.Ghost.Fit(wide, high);
                return kept;
            }
            if (_sheets.Count >= 8)
            {
                (int, int) oldest = default;
                var first = int.MaxValue;
                foreach (var s in _sheets)
                    if (s.Value.Used < first)
                    {
                        first = s.Value.Used;
                        oldest = s.Key;
                    }
                _sheets[oldest].Soft.Dispose();
                _sheets[oldest].Mask.Dispose();
                _sheets[oldest].Ghost.Dispose();
                _sheets.Remove(oldest);
            }
            var sheet = new Sheet { Soft = new Layer(w, h), Mask = new Layer(w, h), Ghost = new Layer(wide, high), Used = _clock };
            var c = sheet.Mask.C;
            Gradient down = c.CreateLinearGradient(0, 0, 0, h), across = c.CreateLinearGradient(0, 0, w, 0);
            for (var i = 0; i <= 24; i++)
            {
                var p = i / 24.0;
                down.Add(p, Kit.Rgba(SKColors.Black, Dim(p)));
                across.Add(p, Kit.Rgba(SKColors.Black, 1 - SoftLight.Smooth(Math.Abs(p * 2 - 1), .45, 1)));
            }
            c.Save();
            c.FillStyle = down;
            c.FillRect(0, 0, w, h);
            c.Composite = "destination-in";
            c.FillStyle = across;
            c.FillRect(0, 0, w, h);
            c.Restore();
            return _sheets[(w, h)] = sheet;
        }

        /// <summary>The light from one side of the road to the other: strong at its edge, running inward, a breath outward. From near (line 0) to far.</summary>
        private Layer WashOf(LightInk o)
        {
            var key = ((uint)o.C1, (uint)o.C2);
            if (_washes.TryGetValue(key, out var kept)) return kept;
            if (_washes.Count >= 8)
            {
                foreach (var w in _washes.Values) w.Dispose();
                _washes.Clear();
            }
            var wash = new Layer(WashWide, WashHigh);
            var c = wash.C;
            for (var j = 0; j < WashHigh; j++)
            {
                var g = c.CreateLinearGradient(0, 0, WashWide, 0);
                var colour = SoftLight.Blend(o.C1, o.C2, .55 * SoftLight.Smooth(j / 31.0, .1, 1));
                for (var i = 0; i <= 64; i++)
                {
                    double x = Math.Abs(i / 32.0 - 1) * WashHalf, inside = RoadHalf - x;
                    var a = inside >= 0 ? .07 + .93 * Math.Pow(1 - SoftLight.Smooth(inside, -.6, 4.4), 1.7) : .8 * Math.Pow(1 - SoftLight.Smooth(-inside, -.5, 2.6), 2);
                    g.Add(i / 64.0, Kit.Rgba(Kit.Mix(colour, SKColors.White, .12 * a), a));
                }
                c.FillStyle = g;
                c.FillRect(0, j, WashWide, 1);
            }
            return _washes[key] = wash;
        }

        /// <summary>The ghost's trail from side to side: one line of its colour that dies at both ends.</summary>
        private Layer MakePuff()
        {
            var puff = new Layer(PuffWide, 1);
            var c = puff.C;
            var g = c.CreateLinearGradient(0, 0, PuffWide, 0);
            for (var i = 0; i <= 24; i++)
            {
                var x = i / 12.0 - 1;
                g.Add(i / 24.0, Kit.Rgba(Ghost, Math.Exp(-(x * 2.3) * (x * 2.3)) * (1 - Math.Abs(x))));
            }
            c.FillStyle = g;
            c.FillRect(0, 0, PuffWide, 1);
            return puff;
        }

        // ---- The cars ----

        /// <summary>A dart pointing up, around (0, 0).</summary>
        private static void Dart(Ctx c, double s)
        {
            c.MoveTo(0, -.6 * s);
            c.LineTo(.4 * s, .46 * s);
            c.LineTo(0, .22 * s);
            c.LineTo(-.4 * s, .46 * s);
            c.ClosePath();
        }

        /// <param name="past">1: the ghost is past the top (ahead of the range), -1: past the foot, 0: on the radar.</param>
        private void PaintCars(Ctx c, LightInk o, double car, double z, double x, (double x, double y, double k) at, double near, int past, LightGhost ghost)
        {
            var light = Kit.Mix(Ghost, SKColors.White, .68);
            if (past == 0) PaintGhost(c, car, z, x, at, near, 1, light);
            else
            {
                // Out of range it waits at the edge as a point of light, a thread pointing on toward it, with its distance and gap.
                var tall = 30 * _px;
                SoftLight.Glow(c, at.x, at.y, 22 * _px, 14 * _px, Ghost, .95);
                double from = past > 0 ? at.y - tall : at.y - tall * .3, peak = past > 0 ? .75 : .25;
                c.FillStyle = c.CreateLinearGradient(0, from, 0, from + tall * 1.3).Add(0, Kit.Rgba(light, 0)).Add(peak, Kit.Rgba(light, .9)).Add(1, Kit.Rgba(light, 0));
                c.FillRect(at.x - .8 * _px, from, 1.6 * _px, tall * 1.3);
                SoftLight.Glow(c, at.x, at.y, 6.5 * _px, 5 * _px, SKColors.White, 1);
                var right = at.x <= _cx + _w * .2;
                // Never under 11 px on the screen: these are the numbers the owner asked for.
                var size = Math.Max(11 / Ppu(c), 15 * _px);
                var tx = at.x + (right ? 1 : -1) * Math.Max(11 * _px, size * .75);
                var align = right ? "left" : "right";
                Kit.GhostText(c, Distance(ghost.Ahead, o), tx, at.y - size * .5 * o.TextScale, size, o, align, o.Font ?? "Saira");
                Kit.GhostText(c, Kit.Gap(ghost.Gap, o) + " s", tx, at.y + size * .55 * o.TextScale, size * .85, o, align, o.Font ?? "Saira");
            }
            // The player's car: solid and light, in two facets.
            c.Save();
            c.Translate(_cx, _carY);
            SoftLight.Glow(c, 0, car * .1, car * .95, car * .8, o.C1, .3);
            for (var side = -1; side <= 1; side += 2)
            {
                var left = side < 0;
                c.FillStyle = c.CreateLinearGradient(0, -.6 * car, 0, .46 * car).Add(0, Kit.Rgba(SKColors.White, left ? .98 : .9))
                    .Add(1, Kit.Rgba(left ? SKColors.White : Kit.Mix(o.C1, SKColors.White, .62), left ? .78 : .5));
                c.BeginPath();
                c.MoveTo(0, -.6 * car);
                c.LineTo(side * .4 * car, .46 * car);
                c.LineTo(0, .22 * car);
                c.Fill();
            }
            SoftLight.Glow(c, 0, -.56 * car, car * .12, car * .2, SKColors.White, .55);
            c.Restore();
        }

        /// <summary>The room around the box on the ghost's picture, in shares of the box's height.</summary>
        private const double GhostRoom = .4;

        /// <summary>On a picture of its own, since it never goes over the player's car: there it is cut out.</summary>
        private void PaintGhost(Ctx c, double car, double z, double x, (double x, double y, double k) at, double near, double p, SKColor light)
        {
            var s = car * 1.06 * Math.Pow(Math.Max(.3, at.k), .85);
            double left = at.x - 1.3 * s, right = at.x + 1.3 * s, top = at.y - 1.05 * s, bottom = at.y + 1.05 * s;
            for (var i = 0; i < _run.Length; i++)
            {
                var q = _run[i] = P(z - Trail * i / 12, x);
                left = Math.Min(left, q.x - .1 * _metre);
                right = Math.Max(right, q.x + .1 * _metre);
                bottom = Math.Max(bottom, q.y);
            }
            var end = Math.Max(at.y + 1, _run[12].y);

            // Only the part it uses is wiped, painted and put over the rest.
            var m = c.GetTransform();
            var layer = SheetOf(m).Ghost;
            double room = GhostRoom * _h;
            int offX = (int)Math.Floor(m.TransX - room * m.ScaleX), offY = (int)Math.Floor(m.TransY - room * m.ScaleY);
            int x0 = (int)Math.Max(0, Math.Floor(left * m.ScaleX + m.TransX) - offX - 1), x1 = (int)Math.Min(layer.Width, Math.Ceiling(right * m.ScaleX + m.TransX) - offX + 1);
            int y0 = (int)Math.Max(0, Math.Floor(top * m.ScaleY + m.TransY) - offY - 1), y1 = (int)Math.Min(layer.Height, Math.Ceiling(bottom * m.ScaleY + m.TransY) - offY + 1);
            if (x1 <= x0 || y1 <= y0) return;
            LightPixels.Wipe(layer, x0, y0, x1, y1);
            var g = layer.C;
            g.Save();
            g.SetTransform(m.ScaleX, 0, 0, m.ScaleY, m.TransX - offX, m.TransY - offY);
            // The fine core of its trail.
            var core = g.CreateLinearGradient(0, at.y, 0, end);
            for (var i = 0; i <= 10; i++)
                core.Add(i / 10.0, Kit.Rgba(Kit.Mix(Ghost, light, .6), .95 * p * near * SoftLight.Smooth(i / 10.0, .08, .3) * Math.Pow(1 - i / 10.0, 1.2)));
            g.FillStyle = core;
            g.BeginPath();
            foreach (var q in _run) g.LineTo(q.x - .06 * _metre * q.k, q.y);
            for (var i = _run.Length - 1; i >= 0; i--) g.LineTo(_run[i].x + .06 * _metre * _run[i].k, _run[i].y);
            g.Fill();
            SoftLight.Glow(g, at.x, at.y, s * 1.3, s * 1.05, Ghost, Kit.Lerp(.3, .62, near) * p);
            g.Save();
            // Lying on the asphalt: its tip follows the road there.
            var to = P(z + 3, x);
            var lean = Kit.Clamp((to.x - at.x) / (at.y - to.y), -.8, .8) * .65;
            g.Transform(1, 0, -lean, 1, at.x, at.y);
            g.GlobalAlpha *= Math.Min(1, p);
            g.BeginPath();
            Dart(g, s);
            g.FillStyle = Kit.Rgba(Ghost, .5);
            g.Fill();
            g.FillStyle = g.CreateLinearGradient(0, -.6 * s, 0, .46 * s).Add(0, light).Add(1, Kit.Mix(Ghost, light, .3));
            g.BeginPath();
            for (var i = 0; i < Chevron.Length; i += 2) g.LineTo(Chevron[i] * s, Chevron[i + 1] * s);
            g.Fill();
            g.Restore();
            g.Translate(_cx, _carY);
            g.Composite = "destination-out";
            g.FillStyle = SKColors.Black;
            g.BeginPath();
            Dart(g, car * 1.17);
            g.Fill();
            g.Restore();
            LightPixels.Stamp(layer, x0, y0, x1, y1, c.Target, offX, offY);
        }
    }
}
