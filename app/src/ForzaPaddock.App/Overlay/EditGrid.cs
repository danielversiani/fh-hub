using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The grid over the screen while the boxes are placed (the owner, 2026-12-15: "um grid que aparece no modo editar
    /// overlays pra ajudar a posicionar e centralizar os overlays na tela"): thin lines every few pixels from the screen's
    /// centre outwards, and the two centre lines in the overlays' lime. A window of its own over the whole screen that
    /// never takes the mouse nor the focus, kept just under the boxes. It is drawn once (and again only when the screen or
    /// the size changes): the picture is handed to Windows and the app's copy let go at once, so it costs nothing while it
    /// stands. It exists only while editing, and never goes to OBS (the OBS pages get the boxes' own pictures).
    /// </summary>
    internal sealed class EditGrid : IDisposable
    {
        private GridWindow? _window;
        private Rectangle _drawnOn, _failedOn;
        private int _drawnSize, _failedSize;

        /// <summary>The grid is on the screen now.</summary>
        public bool Visible => _window != null && _window.Visible;

        /// <summary>
        /// Shows the grid over <paramref name="screen"/> with lines every <paramref name="size"/> px, drawing it only when
        /// either changed.
        /// </summary>
        /// <returns>Whether it was just shown or drawn again: the caller puts it under the boxes now (<see cref="PutUnder"/>).</returns>
        public bool Show(Rectangle screen, int size)
        {
            if (screen.Width <= 0 || screen.Height <= 0) return false;
            _window ??= new GridWindow();
            if (_drawnOn == screen && _drawnSize == size && _window.Visible) return false;
            // A picture that could not be made is not tried again at every tick, only for another screen or size.
            if (_failedOn == screen && _failedSize == size) return false;
            if (_window.Bounds != screen) _window.Bounds = screen;
            if (!_window.Draw(screen, size))
            {
                // No memory for the picture: no grid, the boxes still move (and snap).
                _window.Hide();
                _drawnOn = Rectangle.Empty;
                _failedOn = screen;
                _failedSize = size;
                return false;
            }
            _failedOn = Rectangle.Empty;
            if (!_window.Visible) _window.Show();
            _drawnOn = screen;
            _drawnSize = size;
            return true;
        }

        /// <summary>Hides the grid; its picture goes with the window's (Windows keeps it, not the app).</summary>
        public void Hide()
        {
            _failedOn = Rectangle.Empty;
            if (_window == null || !_window.Visible) return;
            _window.Hide();
            _drawnOn = Rectangle.Empty;
        }

        /// <summary>Puts the grid back over the game, which can take the top spot (with no box to go under).</summary>
        public void KeepOnTop()
        {
            if (Visible) _window!.KeepOnTop();
        }

        /// <summary>
        /// Puts the grid right under <paramref name="box"/>, the lowest of the boxes once they are all raised: over the game
        /// (a window under a topmost one stays topmost), never over a box, in one move.
        /// </summary>
        public void PutUnder(IntPtr box)
        {
            if (Visible) _window!.PutUnder(box);
        }

        public void Dispose()
        {
            _window?.Dispose();
            _window = null;
        }

        /// <summary>The window itself: layered, see-through to the mouse, never active, always on top.</summary>
        private sealed class GridWindow : Form
        {
            private const int WS_EX_LAYERED = 0x80000;
            private const int WS_EX_TRANSPARENT = 0x20;
            private const int WS_EX_TOOLWINDOW = 0x80;
            private const int WS_EX_NOACTIVATE = 0x8000000;
            private const int WS_EX_TOPMOST = 0x8;
            private const int WM_MOUSEACTIVATE = 0x21;
            private const int MA_NOACTIVATE = 3;
            private const int WM_NCHITTEST = 0x84;
            private const int HTTRANSPARENT = -1;

            /// <summary>The lines: faint white, a little stronger every fourth line from the centre; the centre lines in the overlays' lime.</summary>
            private static readonly Color Minor = Color.FromArgb(34, 255, 255, 255);
            private static readonly Color Major = Color.FromArgb(70, 255, 255, 255);
            private static readonly Color Centre = Color.FromArgb(210, BoxPainter.Accent);

            public GridWindow()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    m.Result = new IntPtr(MA_NOACTIVATE);
                    return;
                }
                if (m.Msg == WM_NCHITTEST)
                {
                    m.Result = new IntPtr(HTTRANSPARENT);
                    return;
                }
                base.WndProc(ref m);
            }

            public void KeepOnTop()
            {
                if (IsHandleCreated && Visible) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
            }

            /// <summary>Right under another window in the z-order (no move, no size, no activation).</summary>
            public void PutUnder(IntPtr above)
            {
                if (IsHandleCreated && Visible) SetWindowPos(Handle, above, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
            }

            /// <summary>Draws the grid at the screen's size and hands it to Windows, which keeps it; false when there was no memory for it.</summary>
            public bool Draw(Rectangle screen, int size)
            {
                IntPtr screenDc = GetDC(IntPtr.Zero), dc = IntPtr.Zero, section = IntPtr.Zero, previous = IntPtr.Zero;
                try
                {
                    dc = CreateCompatibleDC(screenDc);
                    var info = new BITMAPINFOHEADER { biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = screen.Width, biHeight = -screen.Height, biPlanes = 1, biBitCount = 32 };
                    section = CreateDIBSection(dc, ref info, 0, out var bits, IntPtr.Zero, 0);
                    if (section == IntPtr.Zero || bits == IntPtr.Zero) return false;
                    previous = SelectObject(dc, section);
                    using (var picture = new Bitmap(screen.Width, screen.Height, screen.Width * 4, PixelFormat.Format32bppPArgb, bits))
                    using (var g = Graphics.FromImage(picture))
                    {
                        g.Clear(Color.Transparent);
                        PaintLines(g, screen.Width, screen.Height, size);
                    }
                    GdiFlush();
                    var at = new POINT { x = screen.Left, y = screen.Top };
                    var extent = new SIZE { cx = screen.Width, cy = screen.Height };
                    var source = new POINT();
                    var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                    return UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref extent, dc, ref source, 0, ref blend, 2);
                }
                finally
                {
                    if (dc != IntPtr.Zero && previous != IntPtr.Zero) SelectObject(dc, previous);
                    if (section != IntPtr.Zero) DeleteObject(section);
                    if (dc != IntPtr.Zero) DeleteDC(dc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }

            /// <summary>The lines, whole pixels (no smoothing, so a 1 px line stays 1 px).</summary>
            private static void PaintLines(Graphics g, int width, int height, int size)
            {
                var across = GridSnap.Lines(0, width, size);
                var down = GridSnap.Lines(0, height, size);
                int midX = GridSnap.Middle(0, width), midY = GridSnap.Middle(0, height);
                using (var minor = new SolidBrush(Minor))
                using (var major = new SolidBrush(Major))
                using (var centre = new SolidBrush(Centre))
                {
                    foreach (var x in across)
                    {
                        if (x == midX) continue;
                        g.FillRectangle(Math.Abs(x - midX) / size % 4 == 0 ? major : minor, x, 0, 1, height);
                    }
                    foreach (var y in down)
                    {
                        if (y == midY) continue;
                        g.FillRectangle(Math.Abs(y - midY) / size % 4 == 0 ? major : minor, 0, y, width, 1);
                    }
                    // The centre lines, 2 px, on both sides of the middle pixel's edge.
                    g.FillRectangle(centre, midX - 1, 0, 2, height);
                    g.FillRectangle(centre, 0, midY - 1, width, 2);
                }
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct POINT
            {
                public int x, y;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct SIZE
            {
                public int cx, cy;
            }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            private struct BLENDFUNCTION
            {
                public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct BITMAPINFOHEADER
            {
                public int biSize;
                public int biWidth;
                public int biHeight;
                public short biPlanes;
                public short biBitCount;
                public int biCompression;
                public int biSizeImage;
                public int biXPelsPerMeter;
                public int biYPelsPerMeter;
                public int biClrUsed;
                public int biClrImportant;
            }

            [DllImport("user32.dll", SetLastError = true)]
            private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
                                                           IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

            [DllImport("user32.dll")]
            private static extern IntPtr GetDC(IntPtr hWnd);

            [DllImport("user32.dll")]
            private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

            [DllImport("gdi32.dll")]
            private static extern bool GdiFlush();

            [DllImport("gdi32.dll")]
            private static extern bool DeleteDC(IntPtr hdc);

            [DllImport("gdi32.dll")]
            private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteObject(IntPtr hObject);

            [DllImport("user32.dll")]
            private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        }
    }
}
