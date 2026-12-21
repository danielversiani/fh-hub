using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;
using static ForzaPaddock.App.Speedo.Light.HologramInk;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>The holographic panel's strokes, dots and shades, for its dials and its map.</summary>
    internal static class HologramInk
    {
        public const double Wide = 1500, High = 470, Cx = Wide / 2, Cy = 233, Rad = Math.PI / 180, Tau = Kit.Tau;
        // The dial's radii, from the outside in: the front glass, the thread that tells the value, the ring's two edges, the
        // numbers and the middle disc. The ring's heat runs down to RWarm.
        public const double RGlass = 209, RThread = 192, ROut = 185, RIn = 144, RWarm = RIn - 22, RNumbers = 122, RDisc = 98, Ball = 5.5;
        /// <summary>Where the scale starts and how far it goes; the ends of the short arc below.</summary>
        public const double Start = 145 * Rad, Sweep = 250 * Rad, LowFrom = 123 * Rad, LowTo = 57 * Rad;
        /// <summary>Half the panel's height, and the radius with which the thread leaves the dials.</summary>
        public const double Lift = 132, RBend = 72;
        /// <summary>How far back from the value the ring is hot, in radians.</summary>
        public const double Ray = 1.12;

        public static double Angle(double p) => Start + Sweep * Kit.Clamp(p);
        public static double LowAngle(double p) => Kit.Lerp(LowFrom, LowTo, Kit.Clamp(p));
        public static SKColor Black(double alpha) => Kit.Rgba(SKColors.Black, alpha);

        public static double Smooth(double x, double a, double b)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        public static SKColor Lite(SKColor c, double k) => Kit.Mix(c, SKColors.White, k);
        /// <summary>The dark of the glass: nearly black, with a breath of the player's colour.</summary>
        public static SKColor Smoke(LightInk o) => Kit.Mix("#070a12", o.C1, .1);

        public static bool Near(SKColor a, SKColor b)
        {
            double x = a.Red - b.Red, y = a.Green - b.Green, z = a.Blue - b.Blue;
            return x * x + y * y + z * z < 100 * 100;
        }

        /// <summary>The colour after crossing more glass: it loses the bright, keeps the hue (amber turns deep orange, never brown); white and grey only darken.</summary>
        public static SKColor Deep(SKColor c, double n)
        {
            double top = Math.Max(1, (int)Math.Max(c.Red, Math.Max(c.Green, c.Blue))), low = Math.Min(c.Red, Math.Min(c.Green, c.Blue));
            var k = top * (1 - .24 * (n - 1) * low / top);
            byte One(byte v) => (byte)Kit.Round(k * Math.Pow(v / top, n));
            return new SKColor(One(c.Red), One(c.Green), One(c.Blue));
        }

        /// <summary>A line from the middle out, at an angle (path only).</summary>
        public static void Radial(Ctx c, double angle, double from, double to)
        {
            double x = Math.Cos(angle), y = Math.Sin(angle);
            c.MoveTo(x * from, y * from);
            c.LineTo(x * to, y * to);
        }

        /// <summary>A stretch of a ring (path only).</summary>
        public static void Ring(Ctx c, double outer, double inner, double a, double b)
        {
            c.BeginPath();
            c.Arc(0, 0, outer, a, b);
            c.Arc(0, 0, inner, b, a, true);
            c.ClosePath();
        }

        public static void Dot(Ctx c, double x, double y, double r)
        {
            c.BeginPath();
            c.Arc(x, y, r, 0, Kit.Tau);
            c.Fill();
        }

        public static void Curve(Ctx c, double r, double a, double b, double width, Style style)
        {
            c.LineWidth = width;
            c.StrokeStyle = style;
            c.BeginPath();
            c.Arc(0, 0, r, Math.Min(a, b), Math.Max(a, b));
            c.Stroke();
        }

        /// <summary>A gradient that runs with the angle from a (0) to b (1), whichever is greater.</summary>
        public static Gradient Along(Ctx c, double a, double b, params (double p, SKColor colour)[] stops)
        {
            var length = Math.Max(1e-4, Math.Abs(b - a));
            var g = c.CreateConicGradient(Math.Min(a, b), 0, 0);
            if (b >= a)
                foreach (var (p, colour) in stops) g.Add(p * length / Kit.Tau, colour);
            else
                for (var i = stops.Length - 1; i >= 0; i--) g.Add((1 - stops[i].p) * length / Kit.Tau, stops[i].colour);
            return g;
        }

        /// <summary>The little ball at the tip of a thread, with a short halo.</summary>
        public static void Spark(Ctx c, double x, double y, SKColor colour, double r)
        {
            c.FillStyle = c.CreateRadialGradient(x, y, 0, x, y, r * 4.6).Add(0, Kit.Rgba(colour, .75)).Add(.35, Kit.Rgba(colour, .28)).Add(1, Kit.Rgba(colour, 0));
            c.FillRect(x - r * 5, y - r * 5, r * 10, r * 10);
            c.FillStyle = Lite(colour, .8);
            Dot(c, x, y, r);
        }
    }

    /// <summary>
    /// The holographic panel's map: the road in perspective, always pointing where the car goes, over a made-up grid of
    /// streets. Distances along the track are in "steps" of about 12 metres, the mock-up's, whatever the outline's spacing.
    /// </summary>
    internal sealed class HologramMap
    {
        /// <summary>The map's box and camera, in the model's units.</summary>
        internal struct View
        {
            public double X, Y, W, H;
            /// <summary>Where the car stands.</summary>
            public double CarX, CarY;
            public double Depth, Rise, Zoom;
            /// <summary>Fainter streets, for the lighter panel.</summary>
            public bool Calm;
        }

        private const double StepLength = 12.185, StreetSpacing = 92, RoadHalf = 19;
        private const int StepsAhead = 62, StepsBehind = 13, Blocks = 7;
        private static readonly SKColor White = SKColors.White;

        /// <summary>The two edges of a stretch of road, on the picture.</summary>
        private sealed class Ribbon
        {
            public readonly double[] Lx = new double[StepsAhead + 4], Ly = new double[StepsAhead + 4], Rx = new double[StepsAhead + 4], Ry = new double[StepsAhead + 4];
            public int Count;
            /// <summary>The perspective at the first point.</summary>
            public double Scale;
        }

        private readonly HologramKept<(int, int), Layer> _sheets = new HologramKept<(int, int), Layer>(6);
        private readonly Ribbon _past = new Ribbon(), _road = new Ribbon(), _narrow = new Ribbon();
        private readonly Trace _path = new Trace();

        // The picture being drawn.
        private TrackPoint[] _track = new TrackPoint[0];
        private bool _closed;
        /// <summary>The car's place on the outline, in points, and the points in a step.</summary>
        private double _at, _step;
        private double _mx, _my, _fx, _fy, _near;
        private View _v;

        /// <param name="mask">Fades the map's edges: the picture that stays where it is opaque, in the pixels of the box
        /// <see cref="Box"/> gives for <paramref name="home"/>, the layer's transform without depth.</param>
        public void Draw(Ctx c, LightState t, LightInk o, in View v, Layer mask, SKMatrix home)
        {
            _v = v;
            _near = -v.Depth * .5;
            _free = t.Mode == LightMode.Free;
            var m = c.GetTransform();
            var box = Box(m, v);
            if (_sheets.Find((box.Width, box.Height), out var sheet)) sheet.Wipe();
            else sheet = _sheets.Add((box.Width, box.Height), new Layer(box.Width, box.Height));
            var g = sheet.C;
            g.Save();
            // The same pixels as the picture under it, so the finished map is only copied.
            g.SetTransform(m.ScaleX, 0, 0, m.ScaleY, m.TransX - box.Left, m.TransY - box.Top);
            g.LineJoin = "round";
            var found = Place(t);
            if (found)
            {
                _sheet = sheet;
                if (_whites.Find((box.Width, box.Height), out _white!)) _white.Wipe();
                else _white = _whites.Add((box.Width, box.Height), new Layer(box.Width, box.Height));
                if (_rows.Length < box.Height) _rows = new uint[box.Height];
                _white.C.Save();
                _white.C.SetTransform(g.GetTransform());
                _white.C.LineCap = "round";
                _white.C.LineJoin = "round";
                _inked = SKRectI.Empty;
                Ground(g, o);
                _white.C.Restore();
            }
            g.Restore();
            Lay(c.Target, sheet, box, m, mask, Box(home, v), home);
            c.Save();
            c.LineJoin = "round";
            Halo(c, v.CarX, v.CarY + 2, 40, Lite(o.C2, .3), .3);
            if (found && t.Ghost != null) Other(c, t, o);
            Dart(c, o, v.CarX, v.CarY, 0, 24, White, Kit.Mix(o.Ink, o.C1, .25));
            c.Restore();
        }

        private int[] _across = new int[0];

        // What is drawn in white before it gets its colours.
        private readonly HologramKept<(int, int), Layer> _whites = new HologramKept<(int, int), Layer>(6);
        private Layer _sheet = null!, _white = null!;
        private uint[] _rows = new uint[0];

        /// <summary>The part of it drawn on since the last colours, in pixels.</summary>
        private SKRectI _inked;

        /// <summary>Draws a path in white, filled or (with a width) as a line; <see cref="Colour"/> comes after.</summary>
        private void Ink(Trace path, double width, double alpha)
        {
            if (path.Path.IsEmpty) return;
            var c = _white.C;
            if (width > 0)
            {
                c.LineWidth = width;
                c.StrokeStyle = Kit.Rgba(White, alpha);
                c.Stroke(path);
            }
            else
            {
                c.FillStyle = Kit.Rgba(White, alpha);
                c.Fill(path);
            }
            var m = c.GetTransform();
            var r = path.Path.Bounds;
            r.Inflate((float)width, (float)width);
            var area = new SKRectI((int)Math.Max(0, r.Left * m.ScaleX + m.TransX - 1), (int)Math.Max(0, r.Top * m.ScaleY + m.TransY - 1),
                                   (int)Math.Min(_white.Width, r.Right * m.ScaleX + m.TransX + 2), (int)Math.Min(_white.Height, r.Bottom * m.ScaleY + m.TransY + 2));
            if (area.Right <= area.Left || area.Bottom <= area.Top) return;
            _inked = _inked.IsEmpty ? area : SKRectI.Union(_inked, area);
        }

        /// <summary>Gives what is in white its colours, which run from the car up to the far end of the map, or down to its bottom.</summary>
        private void Colour(bool up, params (double p, SKColor colour)[] stops)
        {
            if (_inked.IsEmpty) return;
            var m = _white.C.GetTransform();
            var length = up ? -_v.Rise * .86 : _v.Y + _v.H - _v.CarY;
            double Place(int row) => ((row + .5 - m.TransY) / m.ScaleY - _v.CarY) / length;
            HologramPixels.Table(_rows, _inked.Top, _inked.Height, Place(_inked.Top), Place(_inked.Bottom - 1), stops);
            HologramPixels.Glaze(_sheet, _white, _inked, _rows);
            _inked = SKRectI.Empty;
        }

        private void Shade(Trace path, bool up, double width, params (double p, SKColor colour)[] stops)
        {
            Ink(path, width, 1);
            Colour(up, stops);
        }

        /// <summary>
        /// Lays the map on the layer, faded by the mask. By hand, because most of the map is empty and the drawing library
        /// would go over each of its pixels twice.
        /// </summary>
        private unsafe void Lay(Layer to, Layer sheet, SKRectI box, SKMatrix m, Layer mask, SKRectI cut, SKMatrix home)
        {
            // With depth the map slides over its mask, which stays as it was painted: each pixel finds its place in it.
            int Find(int at, float scale, float shift, float homeScale, float homeShift, int from, int size) =>
                (int)Math.Max(0, Math.Min(size - 1, Math.Floor((at + .5 - shift) / scale * homeScale + homeShift) - from));
            if (_across.Length < box.Width) _across = new int[box.Width];
            for (var x = 0; x < box.Width; x++) _across[x] = Find(box.Left + x, m.ScaleX, m.TransX, home.ScaleX, home.TransX, cut.Left, mask.Width);
            int x0 = Math.Max(0, -box.Left), x1 = Math.Min(box.Width, to.Width - box.Left), y0 = Math.Max(0, -box.Top), y1 = Math.Min(box.Height, to.Height - box.Top);
            fixed (int* across = _across)
                for (var y = y0; y < y1; y++)
                {
                    var row = (uint*)((byte*)to.Pixels + (long)(box.Top + y) * to.RowBytes) + box.Left;
                    var drawn = (uint*)((byte*)sheet.Pixels + (long)y * sheet.RowBytes);
                    var fade = (uint*)((byte*)mask.Pixels + (long)Find(box.Top + y, m.ScaleY, m.TransY, home.ScaleY, home.TransY, cut.Top, mask.Height) * mask.RowBytes);
                    for (var x = x0; x < x1; x++)
                    {
                        while (x + 8 < x1 && HologramPixels.Empty(drawn + x)) x += 8;
                        var colour = drawn[x];
                        if (colour == 0) continue;
                        colour = HologramPixels.Share(colour, (fade[across[x]] >> 24) + 1);
                        row[x] = colour + HologramPixels.Share(row[x], 256 - (colour >> 24));
                    }
                }
        }

        /// <summary>The whole pixels the map takes.</summary>
        public static SKRectI Box(SKMatrix m, in View v)
        {
            int left = (int)Math.Floor(v.X * m.ScaleX + m.TransX), top = (int)Math.Floor(v.Y * m.ScaleY + m.TransY);
            return new SKRectI(left, top, left + (int)Math.Ceiling(v.W * m.ScaleX) + 1, top + (int)Math.Ceiling(v.H * m.ScaleY) + 1);
        }

        // ---- The track ----

        /// <summary>Finds the car and where it points. False without a track to show.</summary>
        private bool Place(LightState t)
        {
            _track = t.Track;
            var n = _track.Length;
            if (n < 2) return false;
            _closed = t.TrackClosed && n > 2;
            double length = 0;
            for (var i = 1; i < n; i++) length += Length(_track[i].X - _track[i - 1].X, _track[i].Y - _track[i - 1].Y);
            var spacing = length / (n - 1);
            if (!(spacing > .01) || double.IsInfinity(spacing)) return false;
            // A spacing near the mock-up's is taken as it is: the points themselves make the road, without resampling.
            // A long one gets longer steps, so it never takes more than some thousands.
            _step = spacing > 8 && spacing < 18 ? 1 : Math.Max(StepLength / spacing, n / 4000.0);
            _at = t.Prog * (_closed ? n : n - 1);
            At(_at, out _mx, out _my);
            At(_at - .8 * _step, out var ax, out var ay);
            At(_at + 1.6 * _step, out var bx, out var by);
            var far = Length(bx - ax, by - ay);
            if (far > 1e-6)
            {
                _fx = (bx - ax) / far;
                _fy = (by - ay) / far;
            }
            else
            {
                _fx = 0;
                _fy = -1;
            }
            return true;
        }

        private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

        /// <summary>A place on the outline, between its points; a circuit goes round, a sprint stops at its ends.</summary>
        private void At(double j, out double x, out double y)
        {
            var n = _track.Length;
            if (!_closed) j = Kit.Clamp(j, 0, n - 1);
            var whole = Math.Floor(j);
            var f = j - whole;
            var b = (int)(whole % n);
            if (b < 0) b += n;
            var p = _track[b];
            var q = _track[b + 1 < n ? b + 1 : _closed ? 0 : b];
            x = p.X + (q.X - p.X) * f;
            y = p.Y + (q.Y - p.Y) * f;
        }

        /// <summary>From metres to the picture; <paramref name="k"/> is the perspective, <paramref name="z"/> the metres ahead.</summary>
        private void See(double wx, double wy, out double x, out double y, out double k, out double z)
        {
            wx -= _mx;
            wy -= _my;
            z = wx * _fx + wy * _fy;
            k = _v.Depth / (_v.Depth + Math.Max(_near, z));
            x = _v.CarX + (wy * _fx - wx * _fy) * k * _v.Zoom;
            y = _v.CarY - _v.Rise + _v.Rise * k;
        }

        /// <summary>The road's edges from a place, a step at a time; it narrows to nothing at the end of what is shown.</summary>
        private void Edges(Ribbon to, double from, int steps, double half)
        {
            to.Count = 0;
            var last = _track.Length - 1;
            for (var i = 0; i <= steps; i++)
            {
                var j = from + i * _step;
                if (!_closed)
                {
                    // The ends of a sprint: the last bit is shorter than a step.
                    if (j < 0)
                    {
                        if (j + _step <= 0) continue;
                        j = 0;
                    }
                    else if (j > last)
                    {
                        if (j - _step >= last) break;
                        j = last;
                    }
                }
                At(j - .4 * _step, out var ax, out var ay);
                At(j + .4 * _step, out var bx, out var by);
                At(j, out var mx, out var my);
                var d = Length(bx - ax, by - ay);
                if (d == 0) d = 1;
                var wide = half * Kit.Clamp(.12 + ((_at - j) / _step + StepsAhead) / 26);
                double nx = -(by - ay) / d * wide, ny = (bx - ax) / d * wide;
                See(mx + nx, my + ny, out var lx, out var ly, out var k, out var z);
                if (!(z > _near * .95)) continue;
                See(mx - nx, my - ny, out var rx, out var ry, out _, out _);
                if (to.Count == 0) to.Scale = k;
                to.Lx[to.Count] = lx;
                to.Ly[to.Count] = ly;
                to.Rx[to.Count] = rx;
                to.Ry[to.Count++] = ry;
            }
        }

        private Trace Surface(Ribbon r)
        {
            _path.Path.Rewind();
            for (var i = 0; i < r.Count; i++) _path.LineTo(r.Lx[i], r.Ly[i]);
            for (var i = r.Count - 1; i >= 0; i--) _path.LineTo(r.Rx[i], r.Ry[i]);
            if (r.Count > 0) _path.ClosePath();
            return _path;
        }

        private Trace Sides(Ribbon r)
        {
            _path.Path.Rewind();
            for (var i = 0; i < r.Count; i++)
                if (i == 0) _path.MoveTo(r.Lx[i], r.Ly[i]);
                else _path.LineTo(r.Lx[i], r.Ly[i]);
            for (var i = 0; i < r.Count; i++)
                if (i == 0) _path.MoveTo(r.Rx[i], r.Ry[i]);
                else _path.LineTo(r.Rx[i], r.Ry[i]);
            return _path;
        }

        // ---- The ground ----

        private void Ground(Ctx g, LightInk o)
        {
            Streets(o);
            // A loop too short for all that shows up the road would be drawn over itself.
            var loop = _closed ? _track.Length / _step : double.MaxValue;
            var behind = (int)Math.Min(StepsBehind, loop / 3);
            var ahead = (int)Math.Min(StepsAhead, loop - behind);
            g.LineCap = "round";
            Rest(g, o, behind, ahead);

            Edges(_past, _at - behind * _step, behind, RoadHalf);
            Edges(_road, _at, ahead, RoadHalf);
            SKColor edge = Kit.Rgba(Lite(o.C1, .45), .95), ground = Kit.Rgba(o.C1, .3);
            Shade(Surface(_past), false, 0, (0, ground), (1, Kit.Rgba(o.C1, .04)));
            Shade(Surface(_road), true, 0, (0, ground), (1, Kit.Rgba(o.C1, .08)));
            Shade(Sides(_past), false, 1.4, (0, edge), (1, Kit.Rgba(o.C1, .15)));
            Shade(Sides(_road), true, 1.4, (0, edge), (1, Kit.Rgba(o.C1, .35)));
            // The way: warm by the car, cold far away.
            Edges(_narrow, _at, ahead, 8.4);
            Shade(Surface(_narrow), true, 0, (0, o.C2), (.36, Kit.Mix(o.C2, Lite(o.C1, .5), .45)), (.7, Lite(o.C1, .3)), (1, Kit.Rgba(o.C1, .5)));
            Edges(_narrow, _at, ahead, 2.1);
            Shade(Surface(_narrow), true, 0, (0, Kit.Rgba(White, .95)), (1, Kit.Rgba(White, .35)));

            if (_closed)
            {
                StartLine(g, _at > _track.Length / 2.0 ? _track.Length : 0);
                return;
            }
            if (_free) return;
            StartLine(g, 0);
            StartLine(g, _track.Length - 1);
        }

        /// <summary>A path driven in free roam has no start or finish.</summary>
        private bool _free;

        private void StartLine(Ctx g, double j)
        {
            Edges(_narrow, j, 0, 21);
            if (_narrow.Count == 0) return;
            g.LineWidth = Math.Max(1.5, 4 * _narrow.Scale);
            g.StrokeStyle = White;
            g.BeginPath();
            g.MoveTo(_narrow.Lx[0], _narrow.Ly[0]);
            g.LineTo(_narrow.Rx[0], _narrow.Ry[0]);
            g.Stroke();
        }

        /// <summary>The rest of the track, as a single faint line.</summary>
        private void Rest(Ctx g, LightInk o, int behind, int ahead)
        {
            _path.Path.Rewind();
            if (_closed) Line(_at + ahead * _step, _at + _track.Length - behind * _step);
            else
            {
                Line(Math.Max(0, _at - behind * _step) % _step, _at - behind * _step + 1e-6);
                Line(_at + ahead * _step, _track.Length - 1 + 1e-6);
            }
            g.LineWidth = 2;
            g.StrokeStyle = Kit.Rgba(Lite(o.C1, .15), _v.Calm ? .3 : .42);
            g.Stroke(_path);
        }

        private void Line(double from, double to)
        {
            var on = false;
            for (var j = from; j < to; j += _step)
            {
                At(j, out var wx, out var wy);
                See(wx, wy, out var x, out var y, out _, out var z);
                if (!(z >= _near * .95))
                {
                    on = false;
                    continue;
                }
                if (on) _path.LineTo(x, y);
                else _path.MoveTo(x, y);
                on = true;
            }
        }

        // ---- The streets: few, uneven and fixed to the world. Each stretch is drawn by lot from its own place, so nothing flickers. ----

        private static double Dice(double a, double b)
        {
            var v = Math.Sin(a * 127.1 + b * 311.7) * 43758.5453;
            return v - Math.Floor(v);
        }

        /// <summary>Where a street runs: the spaces between them differ.</summary>
        private static double Lane(double i, double salt) => (i + (Dice(i, salt) - .5) * .55) * StreetSpacing;

        private void Street(double x0, double y0, double x1, double y1)
        {
            var limit = _near * .96;
            double z0 = (x0 - _mx) * _fx + (y0 - _my) * _fy, z1 = (x1 - _mx) * _fx + (y1 - _my) * _fy;
            if (z0 < limit && z1 < limit) return;
            if (z0 < limit || z1 < limit)
            {
                var f = (limit - z0) / (z1 - z0);
                double x = Kit.Lerp(x0, x1, f), y = Kit.Lerp(y0, y1, f);
                if (z0 < limit)
                {
                    x0 = x;
                    y0 = y;
                }
                else
                {
                    x1 = x;
                    y1 = y;
                }
            }
            See(x0, y0, out var ax, out var ay, out _, out _);
            See(x1, y1, out var bx, out var by, out _, out _);
            // What falls outside the box costs time and shows nothing.
            if (Math.Max(ax, bx) < _v.X || Math.Min(ax, bx) > _v.X + _v.W || Math.Min(ay, by) > _v.Y + _v.H) return;
            _path.MoveTo(ax, ay);
            _path.LineTo(bx, by);
        }

        private void Streets(LightInk o)
        {
            var cx = Kit.Round((_mx + _fx * 270) / StreetSpacing);
            var cy = Kit.Round((_my + _fy * 270) / StreetSpacing);
            for (var pass = 0; pass < 2; pass++)
            {
                var main = pass == 1;
                _path.Path.Rewind();
                for (var way = 0; way < 2; way++)
                {
                    double salt = way == 0 ? 3 : 8, across = way == 0 ? cx : cy, along = way == 0 ? cy : cx;
                    for (var a = -Blocks; a <= Blocks; a++)
                    {
                        var i = across + a;
                        var kind = Dice(i, salt + 1);
                        if (kind < .42 || kind > .8 != main) continue;
                        var p = Lane(i, salt);
                        // Blocks in a row are one straight line, in perspective too: fewer pieces, the same picture.
                        for (var b = -Blocks; b < Blocks; b++)
                        {
                            var first = b;
                            while (b < Blocks && (main || Dice(i + salt, along + b) >= .38)) b++;
                            if (b == first) continue;
                            double q0 = Lane(along + first, 11 - salt), q1 = Lane(along + b, 11 - salt);
                            if (way == 0) Street(p, q0, p, q1);
                            else Street(q0, p, q1, p);
                        }
                    }
                }
                // A diagonal here and there.
                if (!main)
                    for (var a = -Blocks; a < Blocks; a++)
                        for (var b = -Blocks; b < Blocks; b++)
                            if (Dice(cx + a, (cy + b) * 1.7) > .93) Street(Lane(cx + a, 3), Lane(cy + b, 8), Lane(cx + a + 1, 3), Lane(cy + b + 1, 8));
                var v = (main ? .5 : .28) * (_v.Calm ? .7 : 1);
                Ink(_path, main ? 1.6 : 1.1, v);
            }
            Colour(true, (0, Lite(o.C1, .25)), (.55, Kit.Rgba(o.C1, .6)), (1, Kit.Rgba(o.C1, 0)));
        }

        // ---- The cars ----

        /// <summary>The ghost never goes under the player's arrow: next to the car, it slips to the side.</summary>
        private void Other(Ctx g, LightState t, LightInk o)
        {
            var d = t.Ghost!.Prog - t.Prog;
            if (_closed) d -= Kit.Round(d);
            var j = _at + d * (_closed ? _track.Length : _track.Length - 1);
            At(j, out var wx, out var wy);
            See(wx, wy, out var x, out var y, out _, out var z);
            At(j + .6 * _step, out wx, out wy);
            See(wx, wy, out var qx, out var qy, out _, out _);
            const double closest = 38;
            var far = Length(x - _v.CarX, y - _v.CarY);
            var turn = Math.Atan2(qx - x, y - qy);
            if (far < closest)
            {
                x = _v.CarX + Math.Sqrt(closest * closest - far * far);
                y = _v.CarY - Math.Sign(d) * far;
                turn = 0;
            }
            if (!(z > _near * .7 && x > _v.X + 20 && x < _v.X + _v.W - 20 && y > _v.Y + 16)) return;
            // The radar's colour for the ghost (T8), the one setting for every box.
            Halo(g, x, y, 40, o.Ghost, .6);
            Dart(g, o, x, y, turn, 18, Lite(o.Ghost, .35), o.Ghost);
        }

        private static void Dart(Ctx g, LightInk o, double x, double y, double turn, double size, SKColor top, SKColor bottom)
        {
            g.Save();
            g.Translate(x, y);
            g.Rotate(turn);
            g.BeginPath();
            g.MoveTo(0, -size);
            g.LineTo(size * .7, size * .66);
            g.LineTo(0, size * .3);
            g.LineTo(-size * .7, size * .66);
            g.ClosePath();
            g.LineWidth = 5;
            g.StrokeStyle = Kit.Rgba(Smoke(o), .75);
            g.Stroke();
            g.FillStyle = g.CreateLinearGradient(0, -size, 0, size * .7).Add(0, top).Add(1, bottom);
            g.Fill();
            g.Restore();
        }

        private static void Halo(Ctx g, double x, double y, double r, SKColor colour, double alpha)
        {
            g.FillStyle = g.CreateRadialGradient(x, y, 0, x, y, r).Add(0, Kit.Rgba(colour, alpha)).Add(1, Kit.Rgba(colour, 0));
            g.FillRect(x - r, y - r, r * 2, r * 2);
        }
    }
}
