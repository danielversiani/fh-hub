using System;
using System.Collections.Generic;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>
    /// The browser canvas' drawing commands over Skia (2026-12-20). The light speedometers were designed in a web page, and
    /// the browser draws its canvas with this same library: with the same commands here, a model ported line by line comes
    /// out the same picture. Angles in radians, sizes in the units of the transform, colours not premultiplied.
    /// </summary>
    internal sealed class Ctx
    {
        private struct State
        {
            public Style Fill, Stroke;
            public double LineWidth, GlobalAlpha, MiterLimit, Blur, ShadowBlur, LetterSpacing, FontSize;
            public SKStrokeCap Cap;
            public SKStrokeJoin Join;
            public SKBlendMode Mode;
            public SKColor Shadow;
            public string Family, Align, Baseline;
            public int Weight;
            public float[]? Dash;
            public bool Smooth;
        }

        private readonly Stack<State> _saved = new Stack<State>();
        private readonly SKPaint _paint = new SKPaint { IsAntialias = true };
        private readonly SKPath _path = new SKPath();
        /// <summary>The transform the path was built in (the browser keeps a path's points where they were put).</summary>
        private SKMatrix _pathIn = SKMatrix.Identity;
        private State _s;

        public Ctx(Layer layer)
        {
            Target = layer;
            G = layer.Canvas;
            _s = new State
            {
                Fill = SKColors.Black, Stroke = SKColors.Black, LineWidth = 1, GlobalAlpha = 1, MiterLimit = 10, Cap = SKStrokeCap.Butt, Join = SKStrokeJoin.Miter,
                Mode = SKBlendMode.SrcOver, Family = "Saira", Weight = 400, FontSize = 10, Align = "left", Baseline = "alphabetic", Smooth = true,
            };
        }

        public Layer Target { get; }
        /// <summary>The canvas under it, for what is not here.</summary>
        public SKCanvas G { get; }

        internal void Forget()
        {
            _paint.Dispose();
            _path.Dispose();
        }

        // ---- Settings, by the browser's names ----

        public Style FillStyle { set => _s.Fill = value; }
        public Style StrokeStyle { set => _s.Stroke = value; }
        public double LineWidth { get => _s.LineWidth; set { if (value > 0) _s.LineWidth = value; } }
        public double GlobalAlpha { get => _s.GlobalAlpha; set { if (value >= 0 && value <= 1) _s.GlobalAlpha = value; } }
        public double MiterLimit { set => _s.MiterLimit = value; }
        /// <summary>"butt", "round" or "square".</summary>
        public string LineCap { set => _s.Cap = value == "round" ? SKStrokeCap.Round : value == "square" ? SKStrokeCap.Square : SKStrokeCap.Butt; }
        /// <summary>"miter", "round" or "bevel".</summary>
        public string LineJoin { set => _s.Join = value == "round" ? SKStrokeJoin.Round : value == "bevel" ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter; }
        /// <summary>The browser's filter "blur(Npx)": N in pixels of the layer, whatever the transform. 0 = none.</summary>
        public double FilterBlur { set => _s.Blur = value; }
        public SKColor ShadowColor { set => _s.Shadow = value; }
        /// <summary>In pixels of the layer, whatever the transform, as in the browser.</summary>
        public double ShadowBlur { set => _s.ShadowBlur = value; }
        public double LetterSpacing { set => _s.LetterSpacing = value; }
        public bool ImageSmoothing { set => _s.Smooth = value; }
        /// <summary>"left", "center" or "right".</summary>
        public string TextAlign { set => _s.Align = value; }
        /// <summary>"alphabetic" or "middle".</summary>
        public string TextBaseline { set => _s.Baseline = value; }

        /// <summary>The browser's globalCompositeOperation.</summary>
        public string Composite
        {
            set
            {
                switch (value)
                {
                    case "source-over": _s.Mode = SKBlendMode.SrcOver; break;
                    case "destination-over": _s.Mode = SKBlendMode.DstOver; break;
                    case "destination-in": _s.Mode = SKBlendMode.DstIn; break;
                    case "destination-out": _s.Mode = SKBlendMode.DstOut; break;
                    case "destination-atop": _s.Mode = SKBlendMode.DstATop; break;
                    case "source-in": _s.Mode = SKBlendMode.SrcIn; break;
                    case "source-out": _s.Mode = SKBlendMode.SrcOut; break;
                    case "source-atop": _s.Mode = SKBlendMode.SrcATop; break;
                    case "copy": _s.Mode = SKBlendMode.Src; break;
                    case "lighter": _s.Mode = SKBlendMode.Plus; break;
                    case "screen": _s.Mode = SKBlendMode.Screen; break;
                    case "multiply": _s.Mode = SKBlendMode.Multiply; break;
                    default: throw new ArgumentException("Unknown composite: " + value);
                }
            }
        }

        public void Font(int weight, double size, string family)
        {
            _s.Weight = weight;
            _s.FontSize = size;
            _s.Family = family;
        }

        public void SetLineDash(params double[] dash)
        {
            if (dash.Length == 0)
            {
                _s.Dash = null;
                return;
            }
            var two = dash.Length % 2 == 0 ? 1 : 2;
            _s.Dash = new float[dash.Length * two];
            for (var i = 0; i < _s.Dash.Length; i++) _s.Dash[i] = (float)dash[i % dash.Length];
        }

        // ---- Transform and state ----

        public void Save()
        {
            _saved.Push(_s);
            G.Save();
        }

        public void Restore()
        {
            if (_saved.Count == 0) return;
            _s = _saved.Pop();
            G.Restore();
        }

        public void Translate(double x, double y) => G.Translate((float)x, (float)y);
        public void Scale(double x, double y) => G.Scale((float)x, (float)y);
        public void Rotate(double radians) => G.RotateRadians((float)radians);
        /// <summary>The browser's transform(a, b, c, d, e, f): x' = a·x + c·y + e, y' = b·x + d·y + f.</summary>
        public void Transform(double a, double b, double c, double d, double e, double f)
        {
            var m = Of(a, b, c, d, e, f);
            G.Concat(in m);
        }
        public void SetTransform(double a, double b, double c, double d, double e, double f) => SetTransform(Of(a, b, c, d, e, f));
        public void SetTransform(SKMatrix m) => G.SetMatrix(in m);
        /// <summary>a = ScaleX, b = SkewY, c = SkewX, d = ScaleY, e = TransX, f = TransY.</summary>
        public SKMatrix GetTransform() => G.TotalMatrix;

        /// <summary>Pixels per unit now (the length of one unit along x).</summary>
        public double PixelsPerUnit
        {
            get
            {
                var m = G.TotalMatrix;
                return Math.Sqrt(m.ScaleX * (double)m.ScaleX + m.SkewY * (double)m.SkewY);
            }
        }

        private static SKMatrix Of(double a, double b, double c, double d, double e, double f) =>
            new SKMatrix((float)a, (float)c, (float)e, (float)b, (float)d, (float)f, 0f, 0f, 1f);

        // ---- The path ----

        /// <summary>The path, brought to the units in use now.</summary>
        private SKPath Here()
        {
            var m = G.TotalMatrix;
            if (m.Equals(_pathIn)) return _path;
            if (!_path.IsEmpty && m.TryInvert(out var back)) _path.Transform(SKMatrix.Concat(back, _pathIn));
            _pathIn = m;
            return _path;
        }

        public void BeginPath()
        {
            _path.Rewind();
            _pathIn = G.TotalMatrix;
        }

        public void MoveTo(double x, double y) => Here().MoveTo((float)x, (float)y);

        public void LineTo(double x, double y)
        {
            var p = Here();
            if (p.IsEmpty) p.MoveTo((float)x, (float)y);
            else p.LineTo((float)x, (float)y);
        }

        public void QuadraticCurveTo(double cx, double cy, double x, double y)
        {
            var p = Here();
            if (p.IsEmpty) p.MoveTo((float)cx, (float)cy);
            p.QuadTo((float)cx, (float)cy, (float)x, (float)y);
        }

        public void BezierCurveTo(double ax, double ay, double bx, double by, double x, double y)
        {
            var p = Here();
            if (p.IsEmpty) p.MoveTo((float)ax, (float)ay);
            p.CubicTo((float)ax, (float)ay, (float)bx, (float)by, (float)x, (float)y);
        }

        public void ClosePath() => Here().Close();
        public void Rect(double x, double y, double w, double h) => Here().AddRect(new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h)));
        public void Arc(double x, double y, double r, double a0, double a1, bool counter = false) => AddArc(Here(), x, y, r, r, a0, a1, counter);

        public void Ellipse(double x, double y, double rx, double ry, double rotation, double a0, double a1, bool counter = false)
        {
            if (rotation == 0)
            {
                AddArc(Here(), x, y, rx, ry, a0, a1, counter);
                return;
            }
            using (var part = new SKPath())
            {
                AddArc(part, 0, 0, rx, ry, a0, a1, counter);
                part.Transform(SKMatrix.Concat(SKMatrix.CreateTranslation((float)x, (float)y), SKMatrix.CreateRotation((float)rotation)));
                var p = Here();
                p.AddPath(part, p.IsEmpty ? SKPathAddMode.Append : SKPathAddMode.Extend);
            }
        }

        public void ArcTo(double x1, double y1, double x2, double y2, double r)
        {
            var p = Here();
            if (p.IsEmpty) p.MoveTo((float)x1, (float)y1);
            p.ArcTo((float)x1, (float)y1, (float)x2, (float)y2, (float)r);
        }

        /// <summary>One radius for the four corners, or four (top left, top right, bottom right, bottom left).</summary>
        public void RoundRect(double x, double y, double w, double h, params double[] radius)
        {
            SKPoint At(int i)
            {
                var r = radius.Length == 0 ? 0 : radius[radius.Length == 4 ? i : radius.Length == 2 ? i % 2 : 0];
                var v = (float)Math.Max(0, Math.Min(Math.Min(Math.Abs(w), Math.Abs(h)) / 2, r));
                return new SKPoint(v, v);
            }
            using (var round = new SKRoundRect())
            {
                round.SetRectRadii(new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h)), new[] { At(0), At(1), At(2), At(3) });
                Here().AddRoundRect(round);
            }
        }

        internal static void AddArc(SKPath p, double x, double y, double rx, double ry, double a0, double a1, bool counter)
        {
            const double full = Math.PI * 2;
            if (double.IsNaN(a0) || double.IsNaN(a1) || double.IsInfinity(a0) || double.IsInfinity(a1)) return;
            // The browser's rule (Chromium's adjustEndAngle): a whole turn or more is the whole circle, and an end on the
            // wrong side of the start goes the given way round to it, so (0, 2π, counter) and (2π, 0) are whole circles too.
            double sweep;
            if (!counter && a1 - a0 >= full) sweep = full;
            else if (counter && a0 - a1 >= full) sweep = -full;
            else if (!counter && a0 > a1) sweep = full - (a0 - a1) % full;
            else if (counter && a0 < a1) sweep = -(full - (a1 - a0) % full);
            else sweep = a1 - a0;
            var fx = (float)(x + Math.Cos(a0) * rx);
            var fy = (float)(y + Math.Sin(a0) * ry);
            if (p.IsEmpty) p.MoveTo(fx, fy);
            else p.LineTo(fx, fy);
            if (sweep == 0 || rx <= 0 || ry <= 0) return;
            var box = new SKRect((float)(x - rx), (float)(y - ry), (float)(x + rx), (float)(y + ry));
            const double deg = 180 / Math.PI;
            // Skia draws no arc of a whole turn this way: two halves.
            var parts = Math.Abs(sweep) > Math.PI * 1.9 ? 2 : 1;
            for (var i = 0; i < parts; i++)
                p.ArcTo(box, (float)((a0 + sweep * i / parts) * deg), (float)(sweep / parts * deg), false);
        }

        // ---- Gradients ----

        public Gradient CreateLinearGradient(double x0, double y0, double x1, double y1) => Pooled(Gradient.Linear(x0, y0, x1, y1));
        public Gradient CreateRadialGradient(double x0, double y0, double r0, double x1, double y1, double r1) => Pooled(Gradient.Radial(x0, y0, r0, x1, y1, r1));
        public Gradient CreateConicGradient(double start, double x, double y) => Pooled(Gradient.Conic(start, x, y));

        /// <summary>The gradients made while drawing this picture: their native parts go when it ends.</summary>
        [ThreadStatic] private static List<Gradient>? _made;

        private static Gradient Pooled(Gradient g)
        {
            (_made ??= new List<Gradient>()).Add(g);
            return g;
        }

        /// <summary>Ends a picture: frees what its gradients held (one made with Gradient.Linear and kept stays).</summary>
        internal static void EndPicture()
        {
            if (_made == null) return;
            foreach (var g in _made) g.Dispose();
            _made.Clear();
        }

        // ---- Painting ----

        private SKPaint Paint(in Style style, bool stroke)
        {
            var p = _paint;
            p.Reset();
            p.IsAntialias = true;
            p.BlendMode = _s.Mode;
            if (style.Gradient != null)
            {
                p.Shader = style.Gradient.Shader;
                p.Color = SKColors.Black.WithAlpha((byte)Math.Round(255 * _s.GlobalAlpha));
            }
            else p.Color = style.Colour.WithAlpha((byte)Math.Round(style.Colour.Alpha * _s.GlobalAlpha));
            if (stroke)
            {
                p.Style = SKPaintStyle.Stroke;
                p.StrokeWidth = (float)_s.LineWidth;
                p.StrokeCap = _s.Cap;
                p.StrokeJoin = _s.Join;
                p.StrokeMiter = (float)_s.MiterLimit;
                if (_s.Dash != null) p.PathEffect = SKPathEffect.CreateDash(_s.Dash, 0);
            }
            Blurred(p);
            return p;
        }

        private void Blurred(SKPaint p)
        {
            if (_s.Blur <= 0) return;
            var s = (float)(_s.Blur / Math.Max(1e-6, PixelsPerUnit));
            p.ImageFilter = SKImageFilter.CreateBlur(s, s);
        }

        /// <summary>
        /// "source-in", "destination-in" and their like wipe everything outside the shape, as in the browser: the drawing goes
        /// on a layer of its own over the whole clip. A shape over the whole picture needs none.
        /// </summary>
        private void Put(Action<SKPaint> draw, SKPaint p, bool covers)
        {
            var m = _s.Mode;
            if (covers || !(m == SKBlendMode.SrcIn || m == SKBlendMode.DstIn || m == SKBlendMode.SrcOut || m == SKBlendMode.DstATop || m == SKBlendMode.Src))
            {
                draw(p);
                return;
            }
            using (var over = new SKPaint { BlendMode = m })
            {
                G.SaveLayer(over);
                p.BlendMode = SKBlendMode.SrcOver;
                draw(p);
                G.Restore();
            }
        }

        private void Draw(in Style style, bool stroke, Action<SKPaint> draw, bool covers = false)
        {
            if (_s.GlobalAlpha <= 0) return;
            if (_s.ShadowBlur > 0 && _s.Shadow.Alpha > 0)
            {
                var p = Paint(style, stroke);
                var s = (float)(_s.ShadowBlur / 2 / Math.Max(1e-6, PixelsPerUnit));
                using (var f = SKImageFilter.CreateDropShadowOnly(0, 0, s, s, _s.Shadow))
                {
                    p.ImageFilter = f;
                    draw(p);
                }
            }
            Put(draw, Paint(style, stroke), covers);
        }

        /// <param name="evenOdd">The browser's fill('evenodd').</param>
        public void Fill(bool evenOdd = false)
        {
            var path = Here();
            path.FillType = evenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
            Draw(_s.Fill, false, p => G.DrawPath(path, p));
        }

        public void Stroke()
        {
            var path = Here();
            Draw(_s.Stroke, true, p => G.DrawPath(path, p));
        }

        public void Fill(Trace trace) => Draw(_s.Fill, false, p => G.DrawPath(trace.Path, p));
        public void Stroke(Trace trace) => Draw(_s.Stroke, true, p => G.DrawPath(trace.Path, p));

        public void Clip(bool evenOdd = false)
        {
            var path = Here();
            path.FillType = evenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
            G.ClipPath(path, SKClipOperation.Intersect, true);
        }

        public void Clip(Trace trace) => G.ClipPath(trace.Path, SKClipOperation.Intersect, true);

        public void FillRect(double x, double y, double w, double h)
        {
            var r = new SKRect((float)Math.Min(x, x + w), (float)Math.Min(y, y + h), (float)Math.Max(x, x + w), (float)Math.Max(y, y + h));
            Draw(_s.Fill, false, p => G.DrawRect(r, p), Covers(r));
        }

        /// <summary>The rectangle takes the whole clip (whose own bounds come a pixel wider than the picture).</summary>
        private bool Covers(SKRect r)
        {
            var clip = G.LocalClipBounds;
            var px = (float)(1.5 / Math.Max(1e-6, PixelsPerUnit));
            return r.Left <= clip.Left + px && r.Top <= clip.Top + px && r.Right >= clip.Right - px && r.Bottom >= clip.Bottom - px;
        }

        public void StrokeRect(double x, double y, double w, double h) =>
            Draw(_s.Stroke, true, p => G.DrawRect(new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h)), p));

        public void ClearRect(double x, double y, double w, double h)
        {
            using (var p = new SKPaint { BlendMode = SKBlendMode.Clear, IsAntialias = true })
                G.DrawRect(new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h)), p);
        }

        // ---- Pictures ----

        public void DrawImage(Layer image, double x, double y) => DrawImage(image, x, y, image.Width, image.Height);
        public void DrawImage(Layer image, double x, double y, double w, double h) => DrawImage(image, 0, 0, image.Width, image.Height, x, y, w, h);

        /// <summary>The part (sx, sy, sw, sh) of a picture into (x, y, w, h).</summary>
        public void DrawImage(Layer image, double sx, double sy, double sw, double sh, double x, double y, double w, double h)
        {
            if (!(w > 0) || !(h > 0) || !(sw > 0) || !(sh > 0) || _s.GlobalAlpha <= 0) return;
            var from = new SKRect((float)sx, (float)sy, (float)(sx + sw), (float)(sy + sh));
            var to = new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h));
            var m = G.TotalMatrix;
            // Pixel on pixel needs no smoothing (and is several times quicker).
            var plain = m.SkewX == 0 && m.SkewY == 0 && Math.Abs(m.ScaleX * w - sw) < .01 && Math.Abs(m.ScaleY * h - sh) < .01 &&
                        Whole(m.ScaleX * x + m.TransX - sx) && Whole(m.ScaleY * y + m.TransY - sy);
            var how = plain || !_s.Smooth ? new SKSamplingOptions(SKFilterMode.Nearest)
                : PixelsPerUnit * w < sw * .75 ? new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear) : new SKSamplingOptions(SKFilterMode.Linear);
            using (var look = image.Look())
            {
                var p = _paint;
                p.Reset();
                p.IsAntialias = !plain;
                p.BlendMode = _s.Mode;
                p.Color = SKColors.Black.WithAlpha((byte)Math.Round(255 * _s.GlobalAlpha));
                Blurred(p);
                Put(q => G.DrawImage(look, from, to, how, q), p, Covers(to));
            }
        }

        private static bool Whole(double v) => Math.Abs(v - Math.Round(v)) < .01;

        // ---- Text ----

        public double MeasureText(string text) => Faces.Width(_s.Family, _s.Weight, text) * _s.FontSize + _s.LetterSpacing * text.Length;
        /// <summary>How tall the ink stands over the baseline (the browser's actualBoundingBoxAscent).</summary>
        public double Ascent(string text) => Faces.Ascent(_s.Family, _s.Weight, text) * _s.FontSize;
        public double Descent(string text) => Faces.Descent(_s.Family, _s.Weight, text) * _s.FontSize;

        public void FillText(string text, double x, double y) => Text(text, x, y, false);
        public void StrokeText(string text, double x, double y) => Text(text, x, y, true);

        private void Text(string text, double x, double y, bool stroke)
        {
            if (string.IsNullOrEmpty(text) || !(_s.FontSize > 0)) return;
            if (_s.Align == "center") x -= MeasureText(text) / 2;
            else if (_s.Align == "right") x -= MeasureText(text);
            if (_s.Baseline == "middle") y += Faces.Ascent(_s.Family, _s.Weight, "x") * _s.FontSize * .64;
            var blob = Faces.Blob(_s.Family, _s.Weight, _s.FontSize, _s.LetterSpacing, text);
            if (blob == null) return;
            Draw(stroke ? _s.Stroke : _s.Fill, stroke, p => G.DrawText(blob, (float)x, (float)y, p));
        }
    }
}
