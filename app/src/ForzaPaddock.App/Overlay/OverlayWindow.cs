using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// One box on top of the game: a borderless, always-on-top window with per-pixel transparency.
    /// Clicks go through it to the game, except while editing, when it can be dragged and resized.
    /// It is the app's own window: nothing is injected into the game.
    /// </summary>
    internal sealed class OverlayWindow : Form
    {
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x8000000;
        private const int WS_EX_TOPMOST = 0x8;
        private const int GWL_EXSTYLE = -20;
        private const int WM_NCHITTEST = 0x84;
        private const int WM_EXITSIZEMOVE = 0x232;
        private const int HTCAPTION = 2;
        private const int HTBOTTOMRIGHT = 17;
        private const int ResizeGrip = 18;

        private bool _editing;
        private Bitmap? _buffer;

        public OverlayWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            MinimumSize = new Size(60, 30);
        }

        /// <summary>Raised when the player has moved or resized the box.</summary>
        public event EventHandler? Placed;

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                if (!_editing) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public bool Editing
        {
            get => _editing;
            set
            {
                if (_editing == value) return;
                _editing = value;
                if (!IsHandleCreated) return;
                var ex = GetWindowLong(Handle, GWL_EXSTYLE);
                ex = value ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
                SetWindowLong(Handle, GWL_EXSTYLE, ex);
            }
        }

        /// <summary>Draws the box with <paramref name="paint"/> and puts it on screen.</summary>
        public void Render(Action<Graphics, Rectangle> paint)
        {
            var size = ClientSize;
            if (size.Width <= 0 || size.Height <= 0) return;
            if (_buffer == null || _buffer.Size != size)
            {
                _buffer?.Dispose();
                _buffer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            }
            using (var g = Graphics.FromImage(_buffer))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                paint(g, new Rectangle(Point.Empty, size));
            }
            Present(_buffer);
        }

        /// <summary>Keeps the box above the game, which can take the top spot when it gets focus.</summary>
        public void KeepOnTop()
        {
            if (IsHandleCreated && Visible)
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && _editing)
            {
                var screen = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                var p = PointToClient(screen);
                m.Result = new IntPtr(p.X >= Width - ResizeGrip && p.Y >= Height - ResizeGrip ? HTBOTTOMRIGHT : HTCAPTION);
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WM_EXITSIZEMOVE) Placed?.Invoke(this, EventArgs.Empty);
        }

        private void Present(Bitmap bitmap)
        {
            var screenDc = GetDC(IntPtr.Zero);
            var memDc = CreateCompatibleDC(screenDc);
            var hBitmap = IntPtr.Zero;
            var old = IntPtr.Zero;
            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memDc, hBitmap);
                var size = new SIZE { cx = bitmap.Width, cy = bitmap.Height };
                var source = new POINT();
                var top = new POINT { x = Left, y = Top };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref source, 0, ref blend, 2);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    SelectObject(memDc, old);
                    DeleteObject(hBitmap);
                }
                DeleteDC(memDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _buffer?.Dispose();
            base.Dispose(disposing);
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
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }
}
