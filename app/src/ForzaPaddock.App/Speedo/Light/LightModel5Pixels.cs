using System;
using System.Collections.Generic;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Things made once and reused while their key stays the same. Holds a few sets, because the same model may be on the
    /// screen, in OBS and in the settings with different sizes and colours; the least used one gives its place.
    /// </summary>
    internal sealed class HologramKept<TKey, T> where TKey : struct, IEquatable<TKey> where T : class
    {
        private sealed class Entry
        {
            public TKey Key;
            public T What = null!;
            public long Used;
        }

        private readonly List<Entry> _all = new List<Entry>();
        private readonly int _most;
        private long _uses;

        public HologramKept(int most)
        {
            _most = most;
        }

        public bool Find(in TKey key, out T what)
        {
            foreach (var e in _all)
                if (e.Key.Equals(key))
                {
                    e.Used = ++_uses;
                    what = e.What;
                    return true;
                }
            what = null!;
            return false;
        }

        public T Add(in TKey key, T what)
        {
            if (_all.Count >= _most)
            {
                var oldest = 0;
                for (var i = 1; i < _all.Count; i++)
                    if (_all[i].Used < _all[oldest].Used) oldest = i;
                (_all[oldest].What as IDisposable)?.Dispose();
                _all.RemoveAt(oldest);
            }
            _all.Add(new Entry { Key = key, What = what, Used = ++_uses });
            return what;
        }
    }

    /// <summary>
    /// The pixels a thin shape touches, taken once from a picture of it. A thread of light touches one pixel in a hundred of
    /// this wide model, and a gradient that turns with the angle is the slowest thing the drawing library does: laying only
    /// these pixels, with colours from a table, is some ten times quicker and looks the same.
    /// </summary>
    internal sealed unsafe class HologramPixels
    {
        private const double Tau = Kit.Tau;
        private readonly int _width, _height;
        private readonly int[] _place;
        private readonly uint[] _colour;
        /// <summary>For a round shape: each pixel's angle around its middle, 0 to a whole turn, in order.</summary>
        private readonly float[]? _angle;

        /// <param name="centre">For a round shape, its middle in pixels: the pixels are put in the order of their angles.</param>
        public HologramPixels(Layer painted, SKPoint? centre = null)
        {
            var source = (uint*)painted.Pixels;
            _width = painted.Width;
            _height = painted.Height;
            int w = _width, n = w * _height, count = 0;
            for (var i = 0; i < n; i++)
                if (source[i] != 0) count++;
            _place = new int[count];
            _colour = new uint[count];
            count = 0;
            for (var i = 0; i < n; i++)
                if (source[i] != 0) _place[count++] = i;
            if (centre is SKPoint at)
            {
                _angle = new float[count];
                for (var i = 0; i < count; i++)
                {
                    var angle = Math.Atan2(_place[i] / w + .5 - at.Y, _place[i] % w + .5 - at.X);
                    _angle[i] = (float)(angle < 0 ? angle + Tau : angle);
                }
                Array.Sort(_angle, _place);
            }
            for (var i = 0; i < count; i++) _colour[i] = source[_place[i]];
        }

        /// <summary>A premultiplied colour, weaker: share from 0 to 256.</summary>
        public static uint Share(uint colour, uint share) => (((colour & 0xFF00FF) * share >> 8) & 0xFF00FF) | ((colour >> 8 & 0xFF00FF) * share & 0xFF00FF00);

        /// <summary>The layer's pixels; a layer of another size would be written outside of it.</summary>
        private uint* Onto(Layer layer) => layer.Width == _width && layer.Height == _height ? (uint*)layer.Pixels : throw new ArgumentException("A layer of another size.");

        private static void Over(uint* to, uint colour)
        {
            var under = *to;
            *to = under == 0 ? colour : colour + Share(under, 256 - (colour >> 24));
        }

        /// <summary>Lays the shape with its own colours. The layer is one of the size it was painted in, as below.</summary>
        public void Put(Layer layer)
        {
            var to = Onto(layer);
            fixed (int* place = _place)
            fixed (uint* colour = _colour)
                for (var i = 0; i < _place.Length; i++) Over(to + place[i], colour[i]);
        }

        /// <summary>Lays the shape with a colour for each column of the layer; its own opacity says how much of it.</summary>
        public void PutAcross(Layer layer, uint[] columns)
        {
            var to = Onto(layer);
            var w = layer.Width;
            fixed (int* place = _place)
            fixed (uint* shape = _colour, column = columns)
                for (var i = 0; i < _place.Length; i++)
                {
                    var colour = column[place[i] % w];
                    if (colour != 0) Over(to + place[i], Share(colour, (shape[i] >> 24) + 1));
                }
        }

        /// <summary>Lays the stretch of a round shape between two angles, with colours that run from a (the first) to b (the last).</summary>
        /// <param name="radius">In pixels, to soften the two ends.</param>
        public void PutAlong(Layer layer, double a, double b, double radius, uint[] colours)
        {
            var to = Onto(layer);
            double from = Math.Min(a, b), until = Math.Max(a, b), last = colours.Length - 1;
            for (var part = 0; part < 2; part++)
            {
                if (!Stretch(from, until, radius, part, out var first, out var end, out var turn)) continue;
                var perAngle = last / (b - a);
                fixed (int* place = _place)
                fixed (uint* shape = _colour, colour = colours)
                fixed (float* angle = _angle)
                    for (var i = first; i < end; i++)
                    {
                        var at = angle[i] + turn;
                        var k = (at - a) * perAngle;
                        Over(to + place[i], Share(colour[(int)(k < 0 ? 0 : k > last ? last : k)], Cover(shape[i], at, from, until, radius)));
                    }
            }
        }

        /// <summary>Eight pixels in a row with nothing in them: most of a picture of lines, quickly passed over.</summary>
        public static bool Empty(uint* p) => (((ulong*)p)[0] | ((ulong*)p)[1] | ((ulong*)p)[2] | ((ulong*)p)[3]) == 0;

        /// <summary>
        /// Lays what is drawn in white on one layer over another of the same size, with a colour for each row, and leaves the
        /// first one empty again. For gradients that only run down the picture: white is drawn several times quicker.
        /// </summary>
        public static void Glaze(Layer onto, Layer white, SKRectI area, uint[] rows)
        {
            for (var y = Math.Max(0, area.Top); y < Math.Min(white.Height, area.Bottom); y++)
            {
                var from = (uint*)((byte*)white.Pixels + (long)y * white.RowBytes);
                var to = (uint*)((byte*)onto.Pixels + (long)y * onto.RowBytes);
                var colour = rows[y];
                var end = Math.Min(white.Width, area.Right);
                for (var x = Math.Max(0, area.Left); x < end; x++)
                {
                    while (x + 8 < end && Empty(from + x)) x += 8;
                    if (from[x] == 0) continue;
                    Over(to + x, Share(colour, (from[x] >> 24) + 1));
                    from[x] = 0;
                }
            }
        }

        /// <summary>Lays the stretch of a round shape between two angles with its own colours; share, 0 to 1, weakens it.</summary>
        public void PutStretch(Layer layer, double from, double until, double radius, double share)
        {
            var to = Onto(layer);
            var all = (uint)(256 * share);
            for (var part = 0; part < 2; part++)
            {
                if (!Stretch(from, until, radius, part, out var first, out var end, out var turn)) continue;
                fixed (int* place = _place)
                fixed (uint* colour = _colour)
                fixed (float* angle = _angle)
                    for (var i = first; i < end; i++)
                    {
                        var cover = Cover(0xFF000000, angle[i] + turn, from, until, radius) * all >> 8;
                        Over(to + place[i], cover == 256 ? colour[i] : Share(colour[i], cover));
                    }
            }
        }

        private const int Back = 512, Deep = 128;
        private byte[]? _depth;

        /// <summary>Gets a ring ready for <see cref="PutTurned"/>: how deep each pixel is between its two edges.</summary>
        public HologramPixels Measure(SKPoint centre, double inner, double outer)
        {
            _depth = new byte[_place.Length];
            for (var i = 0; i < _place.Length; i++)
            {
                double x = _place[i] % _width + .5 - centre.X, y = _place[i] / _width + .5 - centre.Y;
                _depth[i] = (byte)Kit.Clamp((Math.Sqrt(x * x + y * y) - inner) / (outer - inner) * Deep, 0, Deep - 1);
            }
            return this;
        }

        /// <summary>A round picture unrolled: its colours by the angle back from 0, as far as ray, and by the depth of the ring.</summary>
        public static uint[] Unroll(Layer picture, SKPoint centre, double inner, double outer, double ray)
        {
            var table = new uint[Back * Deep];
            var source = (uint*)picture.Pixels;
            var stride = picture.Width;
            for (var b = 0; b < Back; b++)
                for (var d = 0; d < Deep; d++)
                {
                    double angle = -(b + .5) / Back * ray, r = inner + (d + .5) / Deep * (outer - inner);
                    int px = (int)((centre.X + Math.Cos(angle) * r - .5) * 256), py = (int)((centre.Y + Math.Sin(angle) * r - .5) * 256), x = px >> 8, y = py >> 8;
                    if (x < 0 || y < 0 || x >= stride - 1 || y >= picture.Height - 1) continue;
                    var p = source + y * stride + x;
                    uint fx = (uint)px & 255, fy = (uint)py & 255;
                    table[b * Deep + d] = Share(Share(p[0], 256 - fx) + Share(p[1], fx), 256 - fy) + Share(Share(p[stride], 256 - fx) + Share(p[stride + 1], fx), fy);
                }
            return table;
        }

        /// <summary>Lays an unrolled picture on the stretch of a ring that ends at an angle, whichever side it comes from.</summary>
        public void PutTurned(Layer layer, double from, double until, double radius, uint[] unrolled, double tip, double ray, double share)
        {
            var to = Onto(layer);
            var all = (uint)(256 * share);
            for (var part = 0; part < 2; part++)
            {
                if (!Stretch(from, until, radius, part, out var first, out var end, out var turn)) continue;
                var perAngle = (float)((tip > from ? Back : -Back) / ray);
                var start = (float)(tip - turn);
                fixed (int* place = _place)
                fixed (uint* shape = _colour, colour = unrolled)
                fixed (float* angle = _angle)
                fixed (byte* depth = _depth)
                    for (var i = first; i < end; i++)
                    {
                        var back = (int)((start - angle[i]) * perAngle);
                        var light = colour[(back < 0 ? 0 : back >= Back ? Back - 1 : back) * Deep + depth[i]];
                        if (light != 0) Over(to + place[i], Share(light, Cover(shape[i], angle[i] + turn, from, until, radius) * all >> 8));
                    }
            }
        }

        /// <summary>How much of a pixel the stretch takes, 0 to 256: the shape's own, less where one of the ends cuts it.</summary>
        private static uint Cover(uint shape, double at, double from, double until, double radius)
        {
            var edge = Math.Min(at - from, until - at) * radius + .5;
            return edge >= 1 ? (shape >> 24) + 1 : edge <= 0 ? 0 : (uint)(((shape >> 24) + 1) * edge);
        }

        /// <summary>The pixels between two angles (less than a turn apart): in two parts, as they may pass the angle 0.</summary>
        private bool Stretch(double from, double until, double radius, int part, out int first, out int end, out double turn)
        {
            var soft = .5 / radius;
            turn = (Math.Floor((from - soft) / Tau) + part) * Tau;
            first = Find(from - soft - turn);
            end = Find(until + soft - turn);
            return end > first;
        }

        private int Find(double angle)
        {
            int low = 0, high = _angle!.Length;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (_angle[middle] < angle) low = middle + 1;
                else high = middle;
            }
            return low;
        }

        /// <summary>Fills a stretch of a table with the colours a gradient has between two places, premultiplied; the stops are in order.</summary>
        public static uint[] Table(uint[] table, int first, int count, double from, double to, (double p, SKColor colour)[] stops)
        {
            var next = 0;
            for (var i = first; i < first + count; i++)
            {
                var p = from + (to - from) * (i - first) / Math.Max(1, count - 1);
                // Either way: a mirrored stretch goes down the stops.
                while (next < stops.Length && stops[next].p <= p) next++;
                while (next > 0 && stops[next - 1].p > p) next--;
                if (next == 0 || next == stops.Length)
                {
                    table[i] = Ready(stops[next == 0 ? 0 : next - 1].colour);
                    continue;
                }
                var (p0, a) = stops[next - 1];
                var (p1, b) = stops[next];
                var k = (p - p0) / (p1 - p0);
                table[i] = Ready(a.Red + (b.Red - a.Red) * k, a.Green + (b.Green - a.Green) * k, a.Blue + (b.Blue - a.Blue) * k, a.Alpha + (b.Alpha - a.Alpha) * k);
            }
            return table;
        }

        private static uint Ready(SKColor c) => Ready(c.Red, c.Green, c.Blue, c.Alpha);

        private static uint Ready(double r, double g, double b, double alpha)
        {
            var k = alpha / 255;
            return (uint)(alpha + .5) << 24 | (uint)(r * k + .5) << 16 | (uint)(g * k + .5) << 8 | (uint)(b * k + .5);
        }
    }
}
