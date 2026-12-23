using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SkiaSharp;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The drawing of <see cref="Glass"/>: only made once Skia is there. The picture's memory is shared between Skia, which
    /// draws it, and GDI+, which lays slices of it under the controls. The frost is the ground itself, blurred once; moving the
    /// neck cuts it again along another outline and blurs nothing.
    /// </summary>
    internal sealed class GlassPaint : IDisposable
    {
        private int _w, _h;
        private string _made = "";
        private IntPtr _pixels;
        private SKSurface? _surface;
        private SKImage? _ground, _frost;
        private Rectangle _rail, _panel;
        private float _top, _bottom;

        public Bitmap? Picture { get; private set; }

        /// <summary>The picture's own memory, row after row.</summary>
        public IntPtr Pixels => _pixels;

        /// <summary>The part of the window the neck and its light can change: from its left edge to here.</summary>
        public int Reach => _panel.Left + Theme.S(120);

        public void Lay(Size size, Rectangle rail, Rectangle panel)
        {
            var ground = Theme.Ground;
            var look = ground.Name + ground.Middle + "," + ground.Tint + "," + ground.TintAlpha + "," + Theme.K + Theme.Accent.ToArgb() + Theme.Accent2.ToArgb() + Theme.GlowPower;
            var made = size + look;
            if (made == _made && rail == _rail && panel == _panel) return;
            _rail = rail;
            _panel = panel;
            if (made != _made)
            {
                _made = made;
                if (size.Width != _w || size.Height != _h || _surface == null)
                {
                    Free();
                    _w = size.Width;
                    _h = size.Height;
                    _pixels = Marshal.AllocHGlobal(_w * _h * 4);
                    _surface = SKSurface.Create(new SKImageInfo(_w, _h, SKColorType.Bgra8888, SKAlphaType.Premul), _pixels, _w * 4);
                    Picture = new Bitmap(_w, _h, _w * 4, PixelFormat.Format32bppPArgb, _pixels);
                }
                _ground?.Dispose();
                _frost?.Dispose();
                _ground = Draw(_w, _h, Ground);
                _frost = Draw(_w, _h, Frost);
            }
            Compose(_w);
        }

        public void MoveNeck(float top, float bottom)
        {
            if (Math.Abs(top - _top) < 0.05f && Math.Abs(bottom - _bottom) < 0.05f) return;
            _top = top;
            _bottom = bottom;
            Compose(Reach);
        }

        /// <summary>A light as strong as the player wants it.</summary>
        private static int Power(int alpha) => Math.Min(255, (int)(alpha * Theme.GlowPower));

        private static SKColor Of(Color c, int alpha = 255) => new SKColor(c.R, c.G, c.B, (byte)alpha);

        private static SKImage Draw(int w, int h, Action<SKCanvas> draw)
        {
            using (var s = SKSurface.Create(new SKImageInfo(Math.Max(1, w), Math.Max(1, h), SKColorType.Bgra8888, SKAlphaType.Premul)))
            {
                draw(s.Canvas);
                return s.Snapshot();
            }
        }

        private void Ground(SKCanvas c)
        {
            var g = Theme.Ground;
            var colours = new[] { Of(Theme.FromRgb(g.Top)), Of(Theme.FromRgb(g.Middle)), Of(Theme.FromRgb(g.Foot)) };
            using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(_w * 0.4f, _h), colours, new[] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp))
            using (var p = new SKPaint { Shader = shader }) c.DrawRect(0, 0, _w, _h, p);
            // The track of the approved concept, kept to a hint; its shape keeps the window's height so it never squeezes.
            using (var fade = new SKPaint { Color = SKColors.White.WithAlpha((byte)g.Track) }) c.SaveLayer(fade);
            var k = Math.Max(_w / 1240f, _h / 760f);
            c.Scale(k, k);
            using (var road = SKPath.ParseSvgPathData("M-120 640C180 700 330 560 420 390S700 40 980 130s240 420 420 420"))
                foreach (var (colour, width, dashed) in new[] { ("#aeb8b6", 236f, false), ("#96504a", 236f, true), ("#8f9b9b", 206f, false), ("#2c3338", 196f, false) })
                    using (var dash = dashed ? SKPathEffect.CreateDash(new[] { 46f, 46f }, 0) : null)
                    using (var p = new SKPaint { Style = SKPaintStyle.Stroke, IsAntialias = true, StrokeWidth = width, Color = SKColor.Parse(colour), PathEffect = dash })
                        c.DrawPath(road, p);
            c.Restore();
        }

        private void Frost(SKCanvas c)
        {
            // Made small and large again: the same blur, for almost nothing.
            var k = Math.Max(4f, Theme.Sf(24));
            var small = new SKRect(0, 0, _w / k, _h / k);
            using (var mini = Draw((int)Math.Ceiling(small.Width), (int)Math.Ceiling(small.Height), m => m.DrawImage(_ground!, small, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))))
                c.DrawImage(mini, new SKRect(0, 0, mini.Width * k, mini.Height * k), new SKSamplingOptions(new SKCubicResampler(1f, 0f)));
            var g = Theme.Ground;
            c.DrawColor(Of(Theme.FromRgb(g.Tint), g.TintAlpha), SKBlendMode.SrcOver);
            using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(_w * 0.3f, _h * 0.7f), new[] { SKColors.White.WithAlpha(16), SKColors.White.WithAlpha(0) }, SKShaderTileMode.Clamp))
            using (var p = new SKPaint { Shader = shader }) c.DrawRect(0, 0, _w, _h, p);
        }

        /// <summary>The rail, the panel and the neck between them, one line around.</summary>
        private SKPath Outline()
        {
            float corner = Math.Min(Glass.PanelCorner, _panel.Height / 2f), round = Math.Min(_rail.Width / 2f, Theme.Sf(32)), f = (_panel.Left - _rail.Right) / 2f;
            float x0 = _rail.Left, x1 = _rail.Right, l = _panel.Left, r = _panel.Right, t = _panel.Top, b = _panel.Bottom;
            var top = Math.Max(_top, t + corner + f);
            var bottom = Math.Min(_bottom, b - corner - f);
            var p = new SKPath();
            void Arc(float radius, float x, float y, bool clockwise = true) =>
                p.ArcTo(radius, radius, 0, SKPathArcSize.Small, clockwise ? SKPathDirection.Clockwise : SKPathDirection.CounterClockwise, x, y);
            p.MoveTo(x0, t + round);
            Arc(round, x0 + round, t);
            p.LineTo(x1 - round, t);
            Arc(round, x1, t + round);
            if (bottom - top > f * 2)
            {
                p.LineTo(x1, top - f);
                Arc(f, x1 + f, top, false);
                Arc(f, l, top - f, false);
            }
            else
            {
                p.LineTo(x1, b - round);
                Arc(round, x1 - round, b);
                p.LineTo(x0 + round, b);
                Arc(round, x0, b - round);
                p.Close();
                p.MoveTo(l, b - corner);
            }
            p.LineTo(l, t + corner);
            Arc(corner, l + corner, t);
            p.LineTo(r - corner, t);
            Arc(corner, r, t + corner);
            p.LineTo(r, b - corner);
            Arc(corner, r - corner, b);
            p.LineTo(l + corner, b);
            Arc(corner, l, b - corner);
            if (bottom - top > f * 2)
            {
                p.LineTo(l, bottom + f);
                Arc(f, x1 + f, bottom, false);
                Arc(f, x1, bottom + f, false);
                p.LineTo(x1, b - round);
                Arc(round, x1 - round, b);
                p.LineTo(x0 + round, b);
                Arc(round, x0, b - round);
            }
            p.Close();
            return p;
        }

        private void Compose(int width)
        {
            if (_surface == null || _ground == null || _frost == null) return;
            var c = _surface.Canvas;
            c.Save();
            c.ClipRect(new SKRect(0, 0, Math.Min(width, _w), _h));
            c.DrawImage(_ground, 0, 0);
            using (var outline = Outline())
            {
                c.Save();
                c.ClipPath(outline, SKClipOperation.Intersect, true);
                c.DrawImage(_frost, 0, 0);
                if (Theme.Glow && _bottom > _top)
                {
                    // The light of the part chosen, spreading through the neck.
                    var middle = new SKPoint(_rail.Right + Theme.Sf(12), (_top + _bottom) / 2f);
                    var radius = Theme.Sf(118);
                    using (var shader = SKShader.CreateRadialGradient(middle, radius, new[] { Of(Theme.Accent, Power(52)), Of(Theme.Accent, Power(15)), Of(Theme.Accent, 0) }, new[] { 0f, 0.45f, 1f }, SKShaderTileMode.Clamp))
                    using (var p = new SKPaint { Shader = shader }) c.DrawRect(middle.X - radius, middle.Y - radius, radius * 2, radius * 2, p);
                }
                c.Restore();
                // The rim catches the light at the top left.
                using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, _panel.Top), new SKPoint(_w * 0.35f, _h), new[] { SKColors.White.WithAlpha(120), SKColors.White.WithAlpha(40), SKColors.White.WithAlpha(22) }, SKShaderTileMode.Clamp))
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Theme.Sf(1.4f), Shader = shader }) c.DrawPath(outline, p);
            }
            c.Restore();
            _surface.Flush();
        }

        /// <summary>The block lit from below, with room around it for the light (<see cref="Glass.Lit"/>).</summary>
        public static Bitmap LitBlock(Size size, float radius, Padding spread)
        {
            var w = size.Width + spread.Horizontal;
            var h = size.Height + spread.Vertical;
            var picture = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var bits = picture.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            using (var s = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), bits.Scan0, bits.Stride))
            {
                var c = s.Canvas;
                c.Clear(SKColors.Transparent);
                var r = new SKRect(spread.Left, spread.Top, spread.Left + size.Width, spread.Top + size.Height);
                SKShader Across(float inset, int alpha) => SKShader.CreateLinearGradient(new SKPoint(r.Left + inset, 0), new SKPoint(r.Right - inset, 0), new[] { Of(Theme.Accent, alpha), Of(Theme.Accent2, alpha) }, SKShaderTileMode.Clamp);
                void Under(float down, float inset, float blur, int alpha)
                {
                    var box = new SKRect(r.Left + Theme.Sf(inset), r.Top + Theme.Sf(down), r.Right - Theme.Sf(inset), r.Bottom + Theme.Sf(down));
                    using (var shader = Across(0, alpha))
                    using (var soft = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Theme.Sf(blur)))
                    using (var p = new SKPaint { IsAntialias = true, Shader = shader, MaskFilter = soft }) c.DrawRoundRect(box, radius, radius, p);
                }
                if (Theme.Glow)
                {
                    Under(12, 11, 7, Power(130));
                    Under(5, 5, 3.2f, Power(215));
                }
                using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, r.Top), new SKPoint(0, r.Bottom), new[] { Of(Theme.KeyTop), Of(Theme.KeyFoot) }, SKShaderTileMode.Clamp))
                using (var p = new SKPaint { IsAntialias = true, Shader = shader }) c.DrawRoundRect(r, radius, radius, p);
                using (var p = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, Color = SKColors.White.WithAlpha(26), StrokeWidth = Math.Max(1f, Theme.K) })
                    c.DrawRoundRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), radius, radius, p);
                if (Theme.Glow)
                {
                    c.Save();
                    using (var shape = new SKRoundRect(r, radius, radius)) c.ClipRoundRect(shape, SKClipOperation.Intersect, true);
                    var rise = Math.Min(r.Height / 2f, Theme.Sf(18));
                    using (var shader = SKShader.CreateLinearGradient(new SKPoint(0, r.Bottom - rise), new SKPoint(0, r.Bottom), new[] { Of(Theme.Accent, 0), Of(Theme.Accent, Power(90)) }, SKShaderTileMode.Clamp))
                    using (var p = new SKPaint { Shader = shader }) c.DrawRect(r.Left, r.Bottom - rise, r.Width, rise, p);
                    c.Restore();
                }
                // The bright line where the light touches the block.
                float x0 = r.Left + Math.Max(radius * 0.6f, r.Width * 0.08f), x1 = r.Right - Math.Max(radius * 0.6f, r.Width * 0.08f);
                // It stays, fainter, with the light off: what is chosen keeps its mark.
                var line = Math.Max(120, Power(255));
                using (var shader = SKShader.CreateLinearGradient(new SKPoint(x0, 0), new SKPoint(x1, 0), new[] { Of(Theme.Accent, 0), Of(Theme.Accent, line), SKColors.White.WithAlpha((byte)line), Of(Theme.Accent2, line), Of(Theme.Accent2, 0) }, new[] { 0f, 0.28f, 0.5f, 0.72f, 1f }, SKShaderTileMode.Clamp))
                using (var p = new SKPaint { IsAntialias = true, StrokeWidth = Theme.Sf(2.2f), StrokeCap = SKStrokeCap.Round, Shader = shader }) c.DrawLine(x0, r.Bottom - 0.5f, x1, r.Bottom - 0.5f, p);
                c.Flush();
            }
            picture.UnlockBits(bits);
            return picture;
        }

        // ---- A page changing for another ----

        /// <summary>
        /// Draws a moment of a page's change over a part of the window: the glass as it is now, the page that leaves going up in
        /// smoke and the one that comes in from the menu's side. Straight into <paramref name="to"/>, as large as the part.
        /// </summary>
        /// <param name="way">Where the new page comes from: x −1 or 1 (tabs), y −1 or 1 (the menu).</param>
        /// <param name="gone">How far the page that leaves is, 0 to 1.</param>
        /// <param name="come">How far the one that comes is.</param>
        public void Turn(BitmapData to, Rectangle part, BitmapData? leaving, BitmapData? coming, PointF way, float gone, float come)
        {
            var ease = 1f - (float)Math.Pow(1f - come, 3);
            var far = Theme.Sf(48);
            // Whole pixels everywhere: a picture laid between two pixels costs several times more.
            var pages = new[]
            {
                (page: leaving, x: Math.Round(-way.X * far * gone * 0.6f), y: Math.Round(-way.Y * far * gone * 0.6f), alpha: 1f - gone),
                (page: coming, x: Math.Round((way.X * far - (way.Y != 0 ? Theme.Sf(34) : 0)) * (1f - ease)), y: Math.Round(way.Y * far * (1f - ease)), alpha: Math.Min(1f, ease * 1.1f)),
            };
            // In bands, a few at a time: a large window has millions of pixels to mix for every picture.
            var bands = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2));
            var tall = (part.Height + bands - 1) / bands;
            System.Threading.Tasks.Parallel.For(0, bands, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = bands }, band =>
            {
                var top = band * tall;
                var height = Math.Min(tall, part.Height - top);
                if (height <= 0) return;
                using (var s = SKSurface.Create(new SKImageInfo(part.Width, height, SKColorType.Bgra8888, SKAlphaType.Premul), to.Scan0 + top * to.Stride, to.Stride))
                {
                    void Lay(IntPtr pixels, int w, int h, int stride, SKAlphaType kind, float x, float y, float alpha)
                    {
                        using (var map = new SKPixmap(new SKImageInfo(w, h, SKColorType.Bgra8888, kind), pixels, stride))
                        using (var picture = SKImage.FromPixels(map))
                        using (var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)(255 * alpha)) })
                            s.Canvas.DrawImage(picture, x, y - top, paint);
                    }
                    Lay(_pixels, _w, _h, _w * 4, SKAlphaType.Opaque, -part.Left, -part.Top, 1f);
                    foreach (var (page, x, y, alpha) in pages)
                        if (page != null && alpha > 0.004f) Lay(page.Scan0, page.Width, page.Height, page.Stride, SKAlphaType.Premul, (float)x, (float)y, alpha);
                    s.Canvas.Flush();
                }
            });
        }

        private void Free()
        {
            Picture?.Dispose();
            Picture = null;
            _surface?.Dispose();
            _surface = null;
            if (_pixels != IntPtr.Zero) Marshal.FreeHGlobal(_pixels);
            _pixels = IntPtr.Zero;
        }

        public void Dispose()
        {
            Free();
            _ground?.Dispose();
            _frost?.Dispose();
            _ground = _frost = null;
            _made = "";
        }
    }
}
