using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ForzaPaddock.Core.Speedo.Light;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// What models 7, 9 and 10 share (2026-12-21, from the round-4 mock-ups): the moment put right, colour mixes that keep
    /// their life, gradients written as lists, soft glows, kept pictures and the 3D's "settle" (a layer held in another
    /// layer's plane). The older models keep their own copies of some of these.
    /// </summary>
    internal static class Craft
    {
        public const double Rad = Math.PI / 180;
        public static readonly SKColor White = SKColors.White, Black = SKColors.Black;

        // ---- Numbers ----

        public static double Fin(double v, double other = 0) => double.IsNaN(v) || double.IsInfinity(v) ? other : v;

        public static double Smooth(double x, double a = 0, double b = 1)
        {
            x = Kit.Clamp((x - a) / (b - a));
            return x * x * (3 - 2 * x);
        }

        /// <summary>1 in the middle, 0 at the edge, without a corner.</summary>
        public static double Ease(double x) => .5 + .5 * Math.Cos(Math.PI * Kit.Clamp(x));

        public static string Int(double v) => ((long)Kit.Round(v)).ToString(CultureInfo.InvariantCulture);

        /// <summary>A whole number with the thousands marked as the player's language does ("7.250", "7,250").</summary>
        public static string Grouped(double v) =>
            ((long)Kit.Round(v)).ToString("#,0", Kit.Portuguese ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture);

        /// <summary>The moment with odd telemetry put right, so it never breaks the drawing.</summary>
        public static LightState Sound(LightState from)
        {
            var t = from.Clone();
            t.MaxRpm = Math.Min(30000, Fin(t.MaxRpm, 8000));
            if (!(t.MaxRpm > 0)) t.MaxRpm = 8000;
            if (!(t.Red > 0 && t.Red <= t.MaxRpm)) t.Red = t.MaxRpm;
            t.Rpm = Kit.Clamp(Fin(t.Rpm), 0, t.MaxRpm);
            t.Shift = Kit.Clamp(Fin(t.Shift));
            t.Speed = Math.Max(0, Fin(t.Speed));
            t.Time = Fin(t.Time);
            t.Thr = Kit.Clamp(Fin(t.Thr));
            t.Brk = Kit.Clamp(Fin(t.Brk));
            t.Boost = Math.Max(0, Fin(t.Boost));
            t.BoostMax = Fin(t.BoostMax);
            t.Power = Math.Max(0, Fin(t.Power));
            t.PowerMax = Fin(t.PowerMax);
            t.Gx = Fin(t.Gx);
            t.Gz = Fin(t.Gz);
            t.Drift = Fin(t.Drift);
            t.Bank = Fin(t.Bank);
            if (t.Delta is double delta && (double.IsNaN(delta) || double.IsInfinity(delta))) t.Delta = null;
            if (t.LapTime is double lap && (double.IsNaN(lap) || double.IsInfinity(lap))) t.LapTime = null;
            return t;
        }

        // ---- Colour ----

        public static SKColor Lit(SKColor c, double k) => Kit.Mix(c, White, k);
        public static SKColor Dark(SKColor c, double k) => Kit.Mix(c, Black, k);
        public static double Lum(SKColor c) => (c.Red * .3 + c.Green * .59 + c.Blue * .11) / 255;
        public static double Chroma(SKColor c) => Math.Max(c.Red, Math.Max(c.Green, c.Blue)) - Math.Min(c.Red, Math.Min(c.Green, c.Blue));
        private static double Range(double r, double g, double b) => Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));

        /// <summary>A mix that does not go through grey: halfway is as vivid as both ends.</summary>
        public static SKColor Blend(SKColor a, SKColor b, double k)
        {
            double red = Kit.Lerp(a.Red, b.Red, k), green = Kit.Lerp(a.Green, b.Green, k), blue = Kit.Lerp(a.Blue, b.Blue, k);
            var have = Range(red, green, blue);
            if (have < 8) return Kit.Mix(a, b, k);
            var more = Math.Min(1.6, Kit.Lerp(Range(a.Red, a.Green, a.Blue), Range(b.Red, b.Green, b.Blue), k) / have);
            var middle = (Math.Max(red, Math.Max(green, blue)) + Math.Min(red, Math.Min(green, blue))) / 2;
            byte Out(double x) => (byte)Kit.Round(Kit.Clamp(middle + (x - middle) * more, 0, 255));
            return new SKColor(Out(red), Out(green), Out(blue));
        }

        /// <summary>Livelier: opens the distance between the channels without changing the hue. Grey stays grey.</summary>
        public static SKColor Vivid(SKColor c, double k = .5)
        {
            double hi = Math.Max(c.Red, Math.Max(c.Green, c.Blue)), lo = Math.Min(c.Red, Math.Min(c.Green, c.Blue));
            if (hi - lo < 24) return c;
            byte At(byte v) => (byte)Kit.Round(Kit.Clamp(Kit.Lerp(v, hi * (v - lo) / (hi - lo), k), 0, 255));
            return new SKColor(At(c.Red), At(c.Green), At(c.Blue));
        }

        /// <summary>The hue in degrees, or null for a colour too grey to have one.</summary>
        public static double? Hue(SKColor c)
        {
            double r = c.Red, g = c.Green, b = c.Blue, m = Math.Max(r, Math.Max(g, b)), d = m - Math.Min(r, Math.Min(g, b));
            if (d < 24) return null;
            var h = m == r ? (g - b) / d : m == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return (h * 60 + 360) % 360;
        }

        /// <summary>Two colours whose hues are less than so many degrees apart.</summary>
        public static bool Close(SKColor a, SKColor b, double degrees)
        {
            if (!(Hue(a) is double x) || !(Hue(b) is double y)) return false;
            return Math.Min(Math.Abs(x - y), 360 - Math.Abs(x - y)) < degrees;
        }

        // ---- Gradients ----

        /// <summary>Around (x, y) from <paramref name="rot"/> (radians); each stop at so many degrees.</summary>
        public static Gradient Conic(Ctx c, double rot, double x, double y, params (double deg, SKColor colour, double a)[] stops)
        {
            var g = c.CreateConicGradient(rot, x, y);
            foreach (var (d, col, a) in stops) g.Add(Kit.Clamp(d / 360), Kit.Rgba(col, a));
            return g;
        }

        public static Gradient Linear(Ctx c, double x0, double y0, double x1, double y1, params (double p, SKColor colour, double a)[] stops)
        {
            var g = c.CreateLinearGradient(x0, y0, x1, y1);
            foreach (var (p, col, a) in stops) g.Add(Kit.Clamp(p), Kit.Rgba(col, a));
            return g;
        }

        /// <summary>A soft round light, (rx, ry) wide, fading from its middle as a cosine raised to <paramref name="pow"/>.</summary>
        public static void Glow(Ctx c, double x, double y, double rx, double ry, SKColor colour, double a, double pow = 1.25, int steps = 14)
        {
            if (a <= 0 || !(rx > 0) || !(ry > 0)) return;
            c.Save();
            c.Translate(x, y);
            c.Scale(1, ry / rx);
            var g = c.CreateRadialGradient(0, 0, 0, 0, 0, rx);
            for (var i = 0; i <= steps; i++) g.Add(i / (double)steps, Kit.Rgba(colour, a * Math.Pow(.5 + .5 * Math.Cos(Math.PI * i / steps), pow)));
            c.FillStyle = g;
            c.BeginPath();
            c.Arc(0, 0, rx, 0, Kit.Tau);
            c.Fill();
            c.Restore();
        }

        // ---- Kept pictures ----

        /// <summary>A kept picture goes on the layer pixel on pixel.</summary>
        public static void Put(Ctx c, Layer picture, double alpha = 1)
        {
            if (alpha <= .004) return;
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.GlobalAlpha = Kit.Clamp(alpha);
            c.DrawImage(picture, 0, 0);
            c.Restore();
        }

        /// <summary>Only the part of a kept picture inside a box in the drawing's units, moved by (dx, dy) pixels.</summary>
        public static void PutPart(Ctx c, Layer picture, double x0, double y0, double x1, double y1, double dx = 0, double dy = 0)
        {
            var m = c.GetTransform();
            double a = Math.Max(0, Math.Floor(m.ScaleX * x0 + m.TransX)), b = Math.Max(0, Math.Floor(m.ScaleY * y0 + m.TransY));
            double w = Math.Min(picture.Width, Math.Ceiling(m.ScaleX * x1 + m.TransX)) - a, h = Math.Min(picture.Height, Math.Ceiling(m.ScaleY * y1 + m.TransY)) - b;
            if (!(w > 0) || !(h > 0)) return;
            c.Save();
            c.SetTransform(1, 0, 0, 1, 0, 0);
            c.DrawImage(picture, a, b, w, h, a + Math.Round(dx), b + Math.Round(dy), w, h);
            c.Restore();
        }

        // ---- 3D ----

        /// <summary>
        /// The composer's 3D moves, shrinks and pushes each layer (z: -1 back, 0 light, 1 front) about the middle of the picture
        /// (<see cref="LightComposer"/>); this takes back the share <paramref name="k"/> of that over the transform of now:
        /// k = 1 holds a layer in the light's plane. With <paramref name="t"/> and the sway on, it takes back the G-force's sway too.
        /// </summary>
        public static void Settle(Ctx c, LightInk o, int z, double k, LightState? t = null)
        {
            if (!o.D3 || z == 0 || k == 0) return;
            double w = c.Target.Width, h = c.Target.Height, zoom = 1 + z * .022, s = (1 + (1 - k) * z * .022) / zoom;
            var (gx, gz) = Gee(o, t);
            double tx = w / 2 + k * z * w * (.010 * o.Yaw + gx * .006) / zoom, ty = h / 2 + k * z * h * (.012 - gz * .010) / zoom;
            var pre = SKMatrix.Concat(SKMatrix.CreateTranslation((float)tx, (float)ty), SKMatrix.Concat(SKMatrix.CreateScale((float)s, (float)s), SKMatrix.CreateTranslation((float)(-w / 2), (float)(-h / 2))));
            c.SetTransform(SKMatrix.Concat(pre, c.GetTransform()));
        }

        /// <summary>Only the sway's part of <see cref="Settle"/>, in pixels: to move a kept picture without painting it again.</summary>
        public static (double dx, double dy) Drift(Ctx c, LightInk o, int z, double k, LightState? t)
        {
            if (!o.D3 || z == 0 || k == 0) return (0, 0);
            var (gx, gz) = Gee(o, t);
            var zoom = 1 + z * .022;
            return (k * z * c.Target.Width * gx * .006 / zoom, -k * z * c.Target.Height * gz * .010 / zoom);
        }

        private static (double, double) Gee(LightInk o, LightState? t) =>
            o.Sway && t != null ? (Kit.Clamp(Fin(t.Gx), -3, 3), Kit.Clamp(Fin(t.Gz), -3, 3)) : (0, 0);
    }

    /// <summary>
    /// Pictures painted once and kept, by a key with everything they depend on (the layer's size and units are added to it);
    /// when full, the one unused for longest goes. One per model: the models are used by one thread.
    /// </summary>
    internal sealed class Kept
    {
        private readonly int _most;
        private readonly List<(string key, Layer layer)> _list = new List<(string, Layer)>();
        private readonly StringBuilder _key = new StringBuilder();

        public Kept(int most = 32)
        {
            _most = most;
        }

        /// <summary>The picture for this key, painted by <paramref name="draw"/> in the units of <paramref name="c"/> when it is not kept.</summary>
        public Layer Get(Ctx c, Action<Ctx> draw, params object[] key)
        {
            var m = c.GetTransform();
            _key.Clear();
            _key.Append(c.Target.Width).Append('x').Append(c.Target.Height);
            foreach (var v in new[] { m.ScaleX, m.SkewX, m.TransX, m.SkewY, m.ScaleY, m.TransY }) _key.Append('|').Append(v.ToString("0.###", CultureInfo.InvariantCulture));
            foreach (var part in key)
            {
                _key.Append('|');
                if (part is double d) _key.Append(d.ToString("0.####", CultureInfo.InvariantCulture));
                else if (part is SKColor col) _key.Append((uint)col);
                else _key.Append(part);
            }
            var id = _key.ToString();
            for (var i = _list.Count - 1; i >= 0; i--)
            {
                if (_list[i].key != id) continue;
                var found = _list[i];
                if (i < _list.Count - 1)
                {
                    _list.RemoveAt(i);
                    _list.Add(found);
                }
                return found.layer;
            }
            while (_list.Count >= _most)
            {
                _list[0].layer.Dispose();
                _list.RemoveAt(0);
            }
            var layer = new Layer(c.Target.Width, c.Target.Height);
            layer.C.SetTransform(m);
            draw(layer.C);
            _list.Add((id, layer));
            return layer;
        }
    }
}
