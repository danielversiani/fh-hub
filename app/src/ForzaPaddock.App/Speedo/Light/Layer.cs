using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace ForzaPaddock.App.Speedo.Light
{
    /// <summary>A gradient, with the browser canvas' rules: its points are in the units in use when it paints.</summary>
    internal sealed class Gradient : IDisposable
    {
        private readonly int _kind;
        private readonly double[] _at;
        private readonly List<float> _stops = new List<float>();
        private readonly List<SKColor> _colours = new List<SKColor>();
        private SKShader? _shader;

        private Gradient(int kind, params double[] at)
        {
            _kind = kind;
            _at = at;
        }

        // Made straight from here, a gradient may be kept from picture to picture; the ones of Ctx live for one picture.
        public static Gradient Linear(double x0, double y0, double x1, double y1) => new Gradient(0, x0, y0, x1, y1);
        public static Gradient Radial(double x0, double y0, double r0, double x1, double y1, double r1) => new Gradient(1, x0, y0, r0, x1, y1, r1);
        /// <summary>Around a point, clockwise from an angle in radians.</summary>
        public static Gradient Conic(double start, double x, double y) => new Gradient(2, start, x, y);

        /// <summary>Adds a colour; two at one place make a hard edge, in the order added.</summary>
        public Gradient Add(double offset, SKColor colour)
        {
            var p = (float)Math.Max(0, Math.Min(1, double.IsNaN(offset) ? 0 : offset));
            var i = _stops.Count;
            while (i > 0 && _stops[i - 1] > p) i--;
            _stops.Insert(i, p);
            _colours.Insert(i, colour);
            Dispose();
            return this;
        }

        internal SKShader? Shader
        {
            get
            {
                if (_shader != null || _colours.Count == 0) return _shader;
                if (_colours.Count == 1) return _shader = SKShader.CreateColor(_colours[0]);
                var colours = _colours.ToArray();
                var stops = _stops.ToArray();
                switch (_kind)
                {
                    case 0:
                        _shader = SKShader.CreateLinearGradient(P(_at[0], _at[1]), P(_at[2], _at[3]), colours, stops, SKShaderTileMode.Clamp);
                        break;
                    case 1:
                        _shader = _at[0] == _at[3] && _at[1] == _at[4] && _at[2] == 0
                            ? SKShader.CreateRadialGradient(P(_at[0], _at[1]), (float)Math.Max(1e-4, _at[5]), colours, stops, SKShaderTileMode.Clamp)
                            : SKShader.CreateTwoPointConicalGradient(P(_at[0], _at[1]), (float)_at[2], P(_at[3], _at[4]), (float)_at[5], colours, stops, SKShaderTileMode.Clamp);
                        break;
                    default:
                        _shader = SKShader.CreateSweepGradient(P(_at[1], _at[2]), colours, stops, SKMatrix.CreateRotation((float)_at[0], (float)_at[1], (float)_at[2]));
                        break;
                }
                return _shader;
            }
        }

        private static SKPoint P(double x, double y) => new SKPoint((float)x, (float)y);

        /// <summary>Lets go of the native part; the gradient still works (it is made again when used).</summary>
        public void Dispose()
        {
            _shader?.Dispose();
            _shader = null;
        }
    }

    /// <summary>What fills or strokes: a colour or a gradient.</summary>
    internal readonly struct Style
    {
        public readonly SKColor Colour;
        public readonly Gradient? Gradient;

        public Style(SKColor colour)
        {
            Colour = colour;
            Gradient = null;
        }

        public Style(Gradient gradient)
        {
            Colour = SKColors.Black;
            Gradient = gradient;
        }

        public static implicit operator Style(SKColor c) => new Style(c);
        public static implicit operator Style(Gradient g) => new Style(g);
        public static implicit operator Style(string hex) => new Style(Kit.Hex(hex));
    }

    /// <summary>A kept path (the browser's Path2D).</summary>
    internal sealed class Trace
    {
        internal readonly SKPath Path = new SKPath();

        public void MoveTo(double x, double y) => Path.MoveTo((float)x, (float)y);

        public void LineTo(double x, double y)
        {
            if (Path.IsEmpty) Path.MoveTo((float)x, (float)y);
            else Path.LineTo((float)x, (float)y);
        }

        public void QuadraticCurveTo(double cx, double cy, double x, double y) => Path.QuadTo((float)cx, (float)cy, (float)x, (float)y);
        public void BezierCurveTo(double ax, double ay, double bx, double by, double x, double y) => Path.CubicTo((float)ax, (float)ay, (float)bx, (float)by, (float)x, (float)y);
        public void Arc(double x, double y, double r, double a0, double a1, bool counter = false) => Ctx.AddArc(Path, x, y, r, r, a0, a1, counter);
        public void Rect(double x, double y, double w, double h) => Path.AddRect(new SKRect((float)x, (float)y, (float)(x + w), (float)(y + h)));
        public void ClosePath() => Path.Close();
    }

    /// <summary>An off-screen picture with its drawing side (the mock-up's extra "canvas"): premultiplied BGRA.</summary>
    internal sealed class Layer : IDisposable
    {
        private bool _owned;
        private SKSurface? _surface;
        private Ctx? _ctx;

        public Layer(int width, int height)
        {
            Make(width, height);
        }

        /// <summary>Draws straight into pixels that belong to someone else (who keeps them while the layer lives).</summary>
        public Layer(IntPtr pixels, int width, int height, int rowBytes)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
            RowBytes = rowBytes;
        }

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int RowBytes { get; private set; }
        public IntPtr Pixels { get; private set; }

        public SKImageInfo Info => new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul);

        private void Make(int width, int height)
        {
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);
            RowBytes = Width * 4;
            Pixels = Marshal.AllocHGlobal((IntPtr)((long)RowBytes * Height));
            GC.AddMemoryPressure((long)RowBytes * Height);
            _owned = true;
            Wipe();
        }

        public SKCanvas Canvas => (_surface ??= SKSurface.Create(Info, Pixels, RowBytes)).Canvas;

        /// <summary>The drawing side. One for the layer's whole life, so its settings stay between uses, as in a browser.</summary>
        public Ctx C => _ctx ??= new Ctx(this);

        /// <summary>Another size (the picture is lost, the settings too); at the same size, nothing.</summary>
        public bool Fit(int width, int height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);
            if (width == Width && height == Height) return false;
            Free();
            Make(width, height);
            return true;
        }

        /// <summary>Makes it transparent, whatever the transform or the clip.</summary>
        public void Wipe()
        {
            for (var y = 0; y < Height; y++) RtlZeroMemory(Pixels + y * RowBytes, (UIntPtr)(uint)(Width * 4));
        }

        /// <summary>The picture now, without copying it: use it and dispose it before drawing on the layer again.</summary>
        public SKImage Look() => SKImage.FromPixels(Info, Pixels, RowBytes);

        private void Free()
        {
            _ctx?.Forget();
            _ctx = null;
            _surface?.Dispose();
            _surface = null;
            if (_owned && Pixels != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(Pixels);
                GC.RemoveMemoryPressure((long)RowBytes * Height);
            }
            Pixels = IntPtr.Zero;
        }

        public void Dispose()
        {
            Free();
            GC.SuppressFinalize(this);
        }

        ~Layer()
        {
            if (_owned && Pixels != IntPtr.Zero) Marshal.FreeHGlobal(Pixels);
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory")]
        private static extern void RtlZeroMemory(IntPtr at, UIntPtr bytes);
    }
}
