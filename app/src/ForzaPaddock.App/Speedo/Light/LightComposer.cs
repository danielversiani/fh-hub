using System;
using System.Threading.Tasks;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// Puts a model's three layers together (the mock-up's compose): spreads the light of the two bright ones and, in 3D,
    /// gives each its depth, a curve and a turn toward the middle of the screen. Its pictures are kept between frames: one
    /// composer for each box on the screen, one for OBS, one for the settings page.
    /// </summary>
    internal sealed class LightComposer : IDisposable
    {
        private readonly Layer[] _layers = new Layer[3];
        /// <summary>The spread light, at a quarter and a sixteenth of the size.</summary>
        private Layer? _half, _halfFront, _near, _far, _nearFront, _farFront;
        private Layer? _out;

        /// <summary>The finished picture, exactly the size asked, premultiplied.</summary>
        public Layer Paint(LightModel model, LightState t, LightInk o, int width, int height)
        {
            width = Math.Max(8, width);
            height = Math.Max(8, height);
            for (var i = 0; i < 3; i++)
            {
                var layer = _layers[i] ??= new Layer(width, height);
                if (!layer.Fit(width, height)) layer.Wipe();
                var c = layer.C;
                c.Save();
                c.SetTransform(width / model.W, 0, 0, height / model.H, 0, 0);
                model.Draw((LightLayer)i, c, t, o);
                c.Restore();
            }
            var (light, front) = model.Bloom;
            _out ??= new Layer(width, height);
            if (!_out.Fit(width, height)) _out.Wipe();
            if (o.D3)
            {
                // In 3D each bright layer's glow goes with its own layer, which moves apart from the other (as in the
                // mock-up); shared, the numbers' glow showed beside them.
                var under = Spread(light * o.Glow, 0, width, height, true, ref _near, ref _far);
                var over = Spread(0, front * o.Glow, width, height, light * o.Glow <= 0, ref _nearFront, ref _farFront);
                Deep(t, o, under, over);
            }
            else Flat(o, Spread(light * o.Glow, front * o.Glow, width, height, true, ref _near, ref _far));
            Ctx.EndPicture();
            return _out;
        }

        // ---- The spread light ----

        private static readonly SKSamplingOptions Smooth = new SKSamplingOptions(SKFilterMode.Linear);

        private static Layer Sized(ref Layer? layer, int w, int h)
        {
            if (layer == null) return layer = new Layer(w, h);
            layer.Fit(w, h);
            return layer;
        }

        /// <summary>
        /// Each bright layer, made small and softened twice (a tight glow and a wide one) and put together in one small picture,
        /// so only one has to be brought back to full size, whatever the model draws.
        /// </summary>
        private Layer? Spread(double light, double front, int width, int height, bool halve, ref Layer? nearSlot, ref Layer? farSlot)
        {
            if (light <= 0 && front <= 0) return null;
            int w2 = (width + 1) / 2, h2 = (height + 1) / 2, w4 = (w2 + 1) / 2, h4 = (h2 + 1) / 2, w16 = Math.Max(2, w4 / 4), h16 = Math.Max(2, h4 / 4);
            var half = Sized(ref _half, w2, h2);
            var halfFront = Sized(ref _halfFront, w2, h2);
            var near = Sized(ref nearSlot, w4, h4);
            var far = Sized(ref farSlot, w16, h16);
            // By halves, so a thin line never falls between two samples.
            if (halve) Parallel.For(0, 4, i => Halve(i < 2 ? _layers[1] : _layers[2], i < 2 ? half : halfFront, i % 2));
            var tight = (float)Math.Max(1, height / 90.0) / 4;
            var wide = (float)Math.Max(2, height / 28.0) / 16;
            near.Wipe();
            far.Wipe();
            using (var a = half.Look())
            using (var b = halfFront.Look())
            {
                var small = new SKRect(0, 0, w4, h4);
                using (var soft = SKImageFilter.CreateBlur(tight, tight))
                using (var all = new SKPaint { ImageFilter = soft })
                using (var one = new SKPaint { BlendMode = SKBlendMode.SrcOver })
                {
                    near.Canvas.SaveLayer(all);
                    one.Color = Share(light);
                    near.Canvas.DrawImage(a, small, Smooth, one);
                    one.Color = Share(front);
                    one.BlendMode = SKBlendMode.Plus;
                    near.Canvas.DrawImage(b, small, Smooth, one);
                    near.Canvas.Restore();
                }
            }
            using (var n = near.Look())
            using (var soft = SKImageFilter.CreateBlur(wide, wide))
            using (var p = new SKPaint { ImageFilter = soft })
                far.Canvas.DrawImage(n, new SKRect(0, 0, w16, h16), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Nearest), p);
            // The tight glow over the wide one, at the mock-up's strengths (.55 and .8).
            using (var f = far.Look())
            using (var p = new SKPaint { BlendMode = SKBlendMode.DstOver, Color = SKColors.Black.WithAlpha(204) })
            {
                using (var dim = new SKPaint { BlendMode = SKBlendMode.DstIn, Color = SKColors.Black.WithAlpha(140) }) near.Canvas.DrawRect(0, 0, w4, h4, dim);
                near.Canvas.DrawImage(f, new SKRect(0, 0, w4, h4), Smooth, p);
            }
            Soften(near);
            return near;
        }

        /// <summary>The glow dies out before the edge of the box: cut there, it showed a straight line over the game.</summary>
        private static void Soften(Layer glow)
        {
            float w = glow.Width, h = glow.Height, depth = Math.Max(2, Math.Min(w, h) * .075f);
            void Side(SKRect area, SKPoint edge, SKPoint inside)
            {
                using (var fade = SKShader.CreateLinearGradient(edge, inside, new[] { SKColors.Transparent, SKColors.Black.WithAlpha(110), SKColors.Black }, new[] { 0f, .5f, 1f }, SKShaderTileMode.Clamp))
                using (var p = new SKPaint { Shader = fade, BlendMode = SKBlendMode.DstIn }) glow.Canvas.DrawRect(area, p);
            }
            Side(new SKRect(0, 0, w, depth), new SKPoint(0, 0), new SKPoint(0, depth));
            Side(new SKRect(0, h - depth, w, h), new SKPoint(0, h), new SKPoint(0, h - depth));
            Side(new SKRect(0, 0, depth, h), new SKPoint(0, 0), new SKPoint(depth, 0));
            Side(new SKRect(w - depth, 0, w, h), new SKPoint(w, 0), new SKPoint(w - depth, 0));
        }

        private static SKColor Share(double k) => SKColors.Black.WithAlpha((byte)Math.Round(255 * Math.Max(0, Math.Min(1, k))));

        private static void Halve(Layer from, Layer to, int part)
        {
            int y0 = part == 0 ? 0 : to.Height / 2, y1 = part == 0 ? to.Height / 2 : to.Height;
            using (var look = from.Look())
            using (var band = new Layer(to.Pixels + y0 * to.RowBytes, to.Width, y1 - y0, to.RowBytes))
            using (var p = new SKPaint { BlendMode = SKBlendMode.Src })
            {
                band.Canvas.Translate(0, -y0);
                band.Canvas.DrawImage(look, new SKRect(0, 0, from.Width / 2f, from.Height / 2f), Smooth, p);
            }
        }

        // ---- Flat ----

        /// <summary>Back, glow, light and front, one over the other: in bands, each on a thread of its own.</summary>
        private void Flat(LightInk o, Layer? glow)
        {
            var to = _out!;
            Bands(to.Height, (y0, y1) =>
            {
                using (var band = new Layer(to.Pixels + y0 * to.RowBytes, to.Width, y1 - y0, to.RowBytes))
                using (var paint = new SKPaint())
                {
                    var g = band.Canvas;
                    g.Translate(0, -y0);
                    Put(g, _layers[0], paint);
                    if (glow != null)
                        using (var look = glow.Look()) g.DrawImage(look, new SKRect(0, 0, glow.Width * 4f, glow.Height * 4f), Smooth, paint);
                    Put(g, _layers[1], paint);
                    Put(g, _layers[2], paint);
                    Fade(g, to, o);
                }
            });
        }

        private static void Put(SKCanvas g, Layer layer, SKPaint paint)
        {
            using (var look = layer.Look()) g.DrawImage(look, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), paint);
        }

        private static void Fade(SKCanvas g, Layer to, LightInk o)
        {
            if (o.Opacity >= 1) return;
            using (var p = new SKPaint { BlendMode = SKBlendMode.DstIn, Color = Share(o.Opacity) }) g.DrawRect(0, 0, to.Width, to.Height, p);
        }

        private static void Bands(int size, Action<int, int> draw)
        {
            var n = Math.Max(1, Math.Min(4, Math.Min(Environment.ProcessorCount / 2, size / 60)));
            if (n == 1) draw(0, size);
            else Parallel.For(0, n, i => draw(size * i / n, size * (i + 1) / n));
        }

        // ---- 3D ----

        /// <summary>
        /// Each layer bent like a curved glass turned toward the middle: every column of the picture has a height and a place
        /// of its own. Done by hand, row by row, because Skia takes a call per strip and each cost as much as a small picture.
        /// </summary>
        private void Deep(LightState t, LightInk o, Layer? under, Layer? over)
        {
            var to = _out!;
            int w = to.Width, h = to.Height;
            // Each spread light goes under its own layer first, so it bends and moves with it.
            foreach (var (glow, layer) in new[] { (under, _layers[1]), (over, _layers[2]) })
                if (glow != null)
                    Bands(h, (y0, y1) =>
                    {
                        using (var band = new Layer(layer.Pixels + y0 * layer.RowBytes, w, y1 - y0, layer.RowBytes))
                        using (var paint = new SKPaint { BlendMode = SKBlendMode.DstOver })
                        using (var look = glow.Look())
                        {
                            band.Canvas.Translate(0, -y0);
                            band.Canvas.DrawImage(look, new SKRect(0, 0, glow.Width * 4f, glow.Height * 4f), Smooth, paint);
                        }
                    });
            double total = 0;
            const int steps = 256;
            for (var k = 0; k < steps; k++) total += Size(o.Yaw, (k + .5) / steps * 2 - 1);
            var even = steps / total;
            var bends = new Bend[3];
            for (var i = 0; i < 3; i++)
            {
                var z = i - 1;
                double zoom = 1 + z * .022, sway = o.Sway ? 1 : 0;
                double gx = Finite(t.Gx), gz = Finite(t.Gz);
                bends[i] = new Bend(_layers[i], w, h, o.Yaw, zoom, even, z * w * (-.010 * o.Yaw - sway * gx * .006), z * h * (-.012 + sway * gz * .010));
            }
            Bands(h, (y0, y1) =>
            {
                foreach (var bend in bends) bend.Draw(to, y0, y1);
                if (o.Opacity < 1)
                    using (var band = new Layer(to.Pixels + y0 * to.RowBytes, w, y1 - y0, to.RowBytes)) Fade(band.Canvas, to, o);
            });
        }

        private static double Finite(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : Kit.Clamp(v, -3, 3);

        /// <summary>How big the glass is at a place across it (-1 to 1): nearer on the side away from the middle, and at both ends.</summary>
        private static double Size(double yaw, double u) => 1 + .11 * yaw * u + .07 * u * u - .035;

        /// <summary>Where each column of the finished picture comes from in one layer (16 bits of fraction).</summary>
        private sealed unsafe class Bend
        {
            private readonly Layer _from;
            private readonly int _w, _h;
            private readonly int[] _x;
            private readonly long[] _y, _step;

            public Bend(Layer from, int w, int h, double yaw, double zoom, double even, double dx, double dy)
            {
                _from = from;
                _w = w;
                _h = h;
                _x = new int[w];
                _y = new long[w];
                _step = new long[w];
                // Walks the glass from its left edge, a quarter of a column at a time, and notes what falls on each column.
                var at = w / 2.0 - w * zoom / 2 + dx;
                var source = 0.0;
                for (var x = 0; x < w; x++) _x[x] = -1;
                var next = (int)Math.Ceiling(at - .5);
                while (source < w && next < w)
                {
                    var u = (source + .125) / w * 2 - 1;
                    var wide = .25 * Size(yaw, u) * even * zoom;
                    while (next < w && next + .5 <= at + wide)
                    {
                        if (next >= 0 && next + .5 >= at)
                        {
                            var sx = source + .25 * (next + .5 - at) / wide;
                            var v = sx / w * 2 - 1;
                            var high = h * Size(yaw, v) * zoom * .97;
                            var top = (h - high) / 2 + dy + h * .035 * v * v;
                            var step = h / high;
                            _x[next] = (int)Math.Max(0, Math.Min((w - 1) * 65536.0 - 1, (sx - .5) * 65536));
                            _step[next] = (long)(step * 65536);
                            _y[next] = (long)(((.5 - top) * step - .5) * 65536);
                        }
                        next++;
                    }
                    at += wide;
                    source += .25;
                }
            }

            public void Draw(Layer to, int y0, int y1)
            {
                var stride = _from.RowBytes / 4;
                var source = (uint*)_from.Pixels;
                var last = (long)(_h - 1) << 16;
                fixed (int* xs = _x)
                fixed (long* ys = _y, steps = _step)
                    for (var y = y0; y < y1; y++)
                    {
                        var row = (uint*)((byte*)to.Pixels + (long)y * to.RowBytes);
                        for (var x = 0; x < _w; x++)
                        {
                            var sx = xs[x];
                            if (sx < 0) continue;
                            var sy = ys[x] + steps[x] * y;
                            if (sy < 0 || sy >= last) continue;
                            var p = source + (sy >> 16) * stride + (sx >> 16);
                            uint a = p[0], b = p[1], c = p[stride], d = p[stride + 1];
                            if ((a | b | c | d) == 0) continue;
                            uint fx = (uint)(sx >> 8) & 255, fy = (uint)(sy >> 8) & 255;
                            uint v;
                            if (a == b && a == c && a == d) v = a;
                            else
                            {
                                // Two channels at a time.
                                uint ix = 256 - fx, iy = 256 - fy;
                                var even = ((((a & 0xFF00FF) * ix + (b & 0xFF00FF) * fx) >> 8) & 0xFF00FF) * iy + ((((c & 0xFF00FF) * ix + (d & 0xFF00FF) * fx) >> 8) & 0xFF00FF) * fy;
                                var odd = ((((a >> 8) & 0xFF00FF) * ix + ((b >> 8) & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * iy +
                                          ((((c >> 8) & 0xFF00FF) * ix + ((d >> 8) & 0xFF00FF) * fx) >> 8 & 0xFF00FF) * fy;
                                v = (even >> 8 & 0xFF00FF) | (odd & 0xFF00FF00);
                            }
                            var under = row[x];
                            if (under == 0)
                            {
                                row[x] = v;
                                continue;
                            }
                            var keep = 256 - (v >> 24);
                            row[x] = v + (((under & 0xFF00FF) * keep >> 8 & 0xFF00FF) | ((under >> 8 & 0xFF00FF) * keep & 0xFF00FF00));
                        }
                    }
            }
        }

        public void Dispose()
        {
            foreach (var l in _layers) l?.Dispose();
            Array.Clear(_layers, 0, 3);
            _half?.Dispose();
            _halfFront?.Dispose();
            _near?.Dispose();
            _far?.Dispose();
            _nearFront?.Dispose();
            _farFront?.Dispose();
            _out?.Dispose();
            _half = _halfFront = _near = _far = _nearFront = _farFront = _out = null;
        }
    }
}
