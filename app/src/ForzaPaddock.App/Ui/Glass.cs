using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Speedo.Light;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The window's frame of glass (the owner, 2026-12-22, the "vidro e luz por baixo" look he approved for the site and the
    /// app): the slate ground with a faint track, the frosted panel the pages lie on and the menu's rail, joined by a neck at
    /// the part chosen. It is one picture of the whole window (<see cref="Backdrop"/>), blurred once, and every control paints
    /// the slice of it that is behind it (<see cref="CardGround"/>), so nothing is blurred while the window works.
    /// Drawn by Skia (<see cref="GlassPaint"/>); without it (<see cref="SkiaHost"/>) the window is flat, in the ground's colour.
    /// This class does not touch Skia's types.
    /// </summary>
    internal static class Glass
    {
        private static Control? _host;
        private static GlassPaint? _paint;

        /// <summary>The window's picture as it is now, or null: flat.</summary>
        public static Bitmap? Backdrop => _paint?.Picture;

        /// <summary>The Skia side, while there is a picture.</summary>
        public static GlassPaint? Paint => _paint;

        // ---- The frame's measures (at 100%) ----

        /// <summary>The ground showing around the glass: wider since 2026-12-23, so the menu and the cards stand out from it (the owner).</summary>
        public static int Margin => Theme.S(30);

        /// <summary>Where the glass starts: over it, on the ground, is the window's strip (<see cref="TopStrip"/>).</summary>
        public static int Top => Theme.S(78);

        /// <summary>Between the rail and the panel: what the neck crosses.</summary>
        public static int Gap => Theme.S(14);

        public static float PanelCorner => Theme.Sf(28);

        /// <summary>
        /// Draws the frame again for a window of another size or look. The neck is left where it was; the menu moves it
        /// (<see cref="MoveNeck"/>).
        /// </summary>
        public static void Lay(Control host, Rectangle rail, Rectangle panel)
        {
            if (host.ClientSize.Width < 8 || host.ClientSize.Height < 8) return;
            if (!SkiaHost.Ready)
            {
                _host = null;
                return;
            }
            _host = host;
            var paint = _paint ??= new GlassPaint();
            paint.Lay(host.ClientSize, rail, panel);
        }

        /// <summary>The neck between two heights of the window, and the light behind it.</summary>
        public static void MoveNeck(float top, float bottom) => _paint?.MoveNeck(top, bottom);

        /// <summary>The window is gone.</summary>
        public static void Leave(Control host)
        {
            if (_host != host) return;
            _host = null;
            _paint?.Dispose();
            _paint = null;
        }

        /// <summary>
        /// Paints what is behind a control of the window: the slice of the picture it covers. False for a control that is not in
        /// the window (a dialog), or with no picture.
        /// </summary>
        /// <param name="cut">The drawing has a shape set as its clip, to be kept: slower.</param>
        public static bool Slice(Graphics g, Control c, Rectangle part, bool cut = false)
        {
            var picture = _host == null ? null : Backdrop;
            if (picture == null || !Where(c, out var at)) return false;
            // Outwards: with half-pixel drawing on, the clip starts at half a pixel.
            var clip = g.VisibleClipBounds;
            part.Intersect(Rectangle.FromLTRB((int)Math.Floor(clip.Left - 0.5f), (int)Math.Floor(clip.Top - 0.5f), (int)Math.Ceiling(clip.Right + 0.5f), (int)Math.Ceiling(clip.Bottom + 0.5f)));
            if (part.Width <= 0 || part.Height <= 0) return true;
            part.Intersect(new Rectangle(-at.X, -at.Y, picture.Width, picture.Height));
            if (part.Width <= 0 || part.Height <= 0) return true;
            if (!cut)
            {
                Lay(g, _paint!.Pixels + (part.Top + at.Y) * picture.Width * 4, picture.Width, new Rectangle(part.Left, part.Top, part.Width, part.Height), part.Left + at.X);
                return true;
            }
            var state = g.Save();
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(picture, part, part.Left + at.X, part.Top + at.Y, part.Width, part.Height, GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }

        /// <summary>
        /// Lays rows of pixels down as they are, through Windows' own drawing: a window of 2560x1380 takes 0.3 ms in memory, and
        /// 3.8 with GDI+ (--preview-window glass, 2026-12-22), which is slower still straight on a window.
        /// </summary>
        /// <param name="rows">The first row wanted, from its first pixel.</param>
        /// <param name="wide">The pixels in a row of the picture.</param>
        public static void Lay(Graphics g, IntPtr rows, int wide, Rectangle to, int from)
        {
            var info = new BITMAPINFOHEADER { Size = 40, Width = wide, Height = -to.Height, Planes = 1, BitCount = 32 };
            var dc = g.GetHdc();
            try
            {
                SetDIBitsToDevice(dc, to.Left, to.Top, (uint)to.Width, (uint)to.Height, from, 0, 0, (uint)to.Height, rows, ref info, 0);
            }
            finally
            {
                g.ReleaseHdc(dc);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        [DllImport("gdi32.dll")]
        private static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, uint width, uint height, int fromX, int fromY, uint start, uint lines, IntPtr bits, ref BITMAPINFOHEADER info, uint usage);

        /// <summary>Where a control is in the window.</summary>
        private static bool Where(Control c, out Point at)
        {
            at = Point.Empty;
            for (Control? p = c; p != null; p = p.Parent)
            {
                if (p == _host) return true;
                at.Offset(p.Location);
            }
            return false;
        }

        /// <summary>
        /// What lies straight on the glass is drawn again (it moved over the picture, or the picture changed): the containers
        /// and what is written on the page, and of each card only its rim, where the glass shows.
        /// </summary>
        /// <param name="within">Only what touches this part of the window, or all of it.</param>
        /// <param name="through">The whole of the cards the glass shows through, and not only their rims.</param>
        public static void Renew(Control c, Rectangle? within = null, bool through = false)
        {
            if (_host == null || !c.Visible) return;
            if (within is Rectangle w)
            {
                if (!Where(c, out var at) || !w.IntersectsWith(new Rectangle(at, c.Size))) return;
            }
            if (c is Card card)
            {
                // Through a card that is not solid, all of it.
                if (through && Theme.CardAlpha < 255) card.Invalidate(true);
                else card.Invalidate(card.Rim());
                return;
            }
            if (Theme.OnPage(c.BackColor)) c.Invalidate();
            else return;
            foreach (Control child in c.Controls) Renew(child, within, through);
        }

        // ---- The chosen thing: a dark block with the light under it ----

        private static readonly System.Collections.Generic.Dictionary<string, Bitmap> Keys = new System.Collections.Generic.Dictionary<string, Bitmap>();

        /// <summary>How far the light spreads around the block.</summary>
        private static Padding Spread => new Padding(Theme.S(16), Theme.S(8), Theme.S(16), Theme.S(30));

        /// <summary>
        /// The one highlight of the look (the owner: "o elemento de destaque"): an opaque dark block lit from below in the
        /// accent. For what is chosen; never the only sign of it.
        /// </summary>
        public static void Lit(Graphics g, RectangleF r, float radius)
        {
            var size = Size.Round(r.Size);
            if (size.Width < 2 || size.Height < 2) return;
            if (!SkiaHost.Ready)
            {
                Theme.Fill(g, r, radius, Theme.KeyFoot, Theme.KeyMuted);
                var line = new RectangleF(r.Left + r.Width * 0.2f, r.Bottom - Theme.Sf(3), r.Width * 0.6f, Theme.Sf(3));
                Theme.FillAccent(g, line, Theme.Sf(1.5f));
                return;
            }
            var key = size.Width + "x" + size.Height + "|" + radius + "|" + Theme.K + "|" + Theme.Accent.ToArgb() + "|" + Theme.Accent2.ToArgb() + "|" + Theme.KeyTop.ToArgb() + "|" + Theme.KeyFoot.ToArgb() + "|" + Theme.GlowPower;
            if (!Keys.TryGetValue(key, out var picture))
            {
                if (Keys.Count > 24)
                {
                    foreach (var old in Keys.Values) old.Dispose();
                    Keys.Clear();
                }
                Keys[key] = picture = GlassPaint.LitBlock(size, radius, Spread);
            }
            Theme.Copy(g, picture, (int)Math.Round(r.Left) - Spread.Left, (int)Math.Round(r.Top) - Spread.Top);
        }

        // ---- Movement ----

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(int action, int param, [MarshalAs(UnmanagedType.Bool)] out bool value, int flags);

        /// <summary>Windows' "Animation effects" is on (Settings › Accessibility): off, everything changes at once.</summary>
        public static bool MotionAllowed
        {
            get
            {
                const int SPI_GETCLIENTAREAANIMATION = 0x1042;
                return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, out var on, 0) || on;
            }
        }
    }

    /// <summary>A value that goes to its place as if pulled by a spring.</summary>
    internal sealed class Spring
    {
        public float At;
        public float To;
        private float _speed;

        /// <summary>Whether it still moves after <paramref name="seconds"/>.</summary>
        public bool Step(float stiffness, float damping, float seconds)
        {
            const int steps = 4;
            var dt = Math.Min(0.034f, seconds) / steps;
            for (var i = 0; i < steps; i++)
            {
                _speed += (stiffness * (To - At) - damping * _speed) * dt;
                At += _speed * dt;
            }
            if (Math.Abs(To - At) >= 0.4f || Math.Abs(_speed) >= 6f) return true;
            Rest();
            return false;
        }

        public void Rest()
        {
            At = To;
            _speed = 0;
        }
    }

    /// <summary>
    /// Calls back once per picture of the screen while something moves: a thread waits for Windows' composer and asks the
    /// window's thread for the next one, never two at a time.
    /// </summary>
    internal sealed class FramePump
    {
        private readonly Control _owner;
        private readonly Func<float, bool> _frame;
        private bool _running;

        /// <param name="frame">Draws the next picture, given the seconds since the last; false once all is still.</param>
        public FramePump(Control owner, Func<float, bool> frame)
        {
            _owner = owner;
            _frame = frame;
        }

        public bool Running => _running;

        public void Start()
        {
            if (_running || !_owner.IsHandleCreated) return;
            _running = true;
            var thread = new System.Threading.Thread(Wait) { IsBackground = true, Name = "window frames" };
            thread.Start();
        }

        private void Wait()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var last = 0.0;
            var more = true;
            while (more)
            {
                if (DwmFlush() != 0) System.Threading.Thread.Sleep(15);
                try
                {
                    _owner.Invoke(new Action(() =>
                    {
                        var now = clock.Elapsed.TotalSeconds;
                        more = !_owner.IsDisposed && _frame((float)Math.Max(0.001, now - last));
                        last = now;
                        if (!more) _running = false;
                    }));
                }
                catch (InvalidOperationException)
                {
                    // The window went away.
                    _running = false;
                    return;
                }
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();
    }
}
