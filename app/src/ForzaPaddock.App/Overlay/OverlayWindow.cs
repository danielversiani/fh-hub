using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// One box on top of the game: a borderless, always-on-top window with per-pixel transparency.
    /// Clicks go through it to the game, except while editing, when it can be dragged and resized, and
    /// over a box's own button (<see cref="HotArea"/>, ADR-0030 item 9). It never takes the focus from
    /// the game. It is the app's own window: nothing is injected into the game.
    /// </summary>
    /// <remarks>
    /// Cost (owner, 2026-11-29: the game lost 15 to 20 frames a second with the app on): the box is drawn
    /// straight into the window's own picture in memory (premultiplied, the format Windows composes), not
    /// into a bitmap copied into a new one at every picture; and a picture the same as the one on the
    /// screen is not sent again, so Windows does not compose the screen again for nothing.
    /// </remarks>
    internal sealed class OverlayWindow : Form
    {
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x8000000;
        private const int WS_EX_TOPMOST = 0x8;
        private const int GWL_EXSTYLE = -20;
        private const int WM_NCHITTEST = 0x84;
        private const int WM_ENTERSIZEMOVE = 0x231;
        private const int WM_EXITSIZEMOVE = 0x232;
        private const int WM_SIZING = 0x214;
        private const int WM_MOVING = 0x216;
        private const int VK_MENU = 0x12;
        private const int WM_MOUSEACTIVATE = 0x21;
        private const int MA_NOACTIVATE = 3;
        private const int WM_LBUTTONDOWN = 0x201;
        private const int HTCAPTION = 2;
        private const int HTBOTTOMRIGHT = 17;
        private const int ResizeGrip = 18;

        private bool _editing;
        // A part of the box that takes the mouse (a button), and whether the mouse is let in now.
        private RectangleF? _hot;
        private bool _clickable;
        // The window's picture: a section of memory GDI and GDI+ both draw in, kept between pictures.
        private Bitmap? _buffer;
        private IntPtr _dc, _section, _previous, _bits;
        private Size _size;
        // The last picture put on the screen, to skip sending the same one again.
        private byte[] _shown = new byte[0];
        private bool _shownValid;
        // The last drawing, to draw the box again at once when its size changes (owner, 2026-12-05: some
        // speedometers kept their old picture, cut, while the box was resized).
        private Action<Graphics, Rectangle>? _lastPaint;
        private bool _rendering;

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

        /// <summary>
        /// The shape the box keeps while the player resizes it (height over width), or null for a free
        /// shape. The speedometer and the delta bar have their design's shape: without it, the box took any
        /// shape while dragged and jumped back to the design's when editing ended.
        /// </summary>
        public float? KeepAspect { get; set; }

        /// <summary>The narrowest the player can make the box, in pixels (the delta bar: half its design, DeltaBarPainter.MinWidth).</summary>
        public int MinWidth { get; set; }

        /// <summary>
        /// The edit grid's magnet (the owner, 2026-12-15, "Com ímã"): while editing, where the box lands for where the drag
        /// puts it (screen pixels; true while its corner is pulled), or null for no magnet. Asked at every step of the drag,
        /// so it must be cheap. Holding Alt skips it: the box goes exactly where the mouse takes it.
        /// </summary>
        public Func<OverlayWindow, Rectangle, bool, Rectangle>? Snap { get; set; }

        /// <summary>Alt is held now (asked of the keyboard itself: the drag's own loop has the mouse, and maybe not the keys).</summary>
        private static bool AltHeld => (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;

        /// <summary>Where the window is now, asked of Windows itself.</summary>
        public Rectangle ScreenRect
        {
            get
            {
                if (!IsHandleCreated || !GetWindowRect(Handle, out var r)) return Bounds;
                return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
            }
        }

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
                _clickable = false;
                Cursor = Cursors.Default;
                var ex = GetWindowLong(Handle, GWL_EXSTYLE);
                ex = value ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
                SetWindowLong(Handle, GWL_EXSTYLE, ex);
            }
        }

        /// <summary>
        /// A button in the box (box pixels), or null: only there does the mouse click the box instead of
        /// the game. Windows cannot let a click through one part of a window and not another, so the
        /// overlay asks <see cref="FollowCursor"/> at every tick whether the cursor is over it.
        /// </summary>
        public RectangleF? HotArea
        {
            get => _hot;
            set
            {
                _hot = value;
                if (value == null) FollowCursor();
            }
        }

        /// <summary>Raised when the player clicks <see cref="HotArea"/>.</summary>
        public event EventHandler? HotClicked;

        /// <summary>Lets the mouse in while the cursor is over <see cref="HotArea"/>, and out again after.</summary>
        public void FollowCursor()
        {
            if (!IsHandleCreated || _editing) return;
            var over = _hot.HasValue && Visible && _hot.Value.Contains(PointToClient(Cursor.Position));
            if (over == _clickable) return;
            _clickable = over;
            Cursor = over ? Cursors.Hand : Cursors.Default;
            var ex = GetWindowLong(Handle, GWL_EXSTYLE);
            ex = over ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT;
            SetWindowLong(Handle, GWL_EXSTYLE, ex);
        }

        /// <summary>The last picture drawn (premultiplied; reused for OBS when the sizes match), or null.</summary>
        public Bitmap? Picture => _buffer;

        /// <summary>Pictures sent to the screen and pictures skipped as the same as the last (for the bench).</summary>
        public int Sent { get; private set; }
        public int Skipped { get; private set; }

        private byte _alpha = 255;

        /// <summary>
        /// The whole box's opacity (<see cref="Core.Presets.BoxStyle.boxOpacity"/>), 0–255. Windows applies
        /// it when it puts the picture on the screen, so it costs nothing and needs no new picture.
        /// </summary>
        public byte Alpha
        {
            get => _alpha;
            set
            {
                if (_alpha == value) return;
                _alpha = value;
                if (_shownValid && _dc != IntPtr.Zero) Present();
            }
        }

        /// <summary>Draws the box with <paramref name="paint"/> and puts it on screen when it changed.</summary>
        public void Render(Action<Graphics, Rectangle> paint)
        {
            _lastPaint = paint;
            var size = ClientSize;
            if (size.Width <= 0 || size.Height <= 0 || _rendering) return;
            if (!Allocate(size)) return;
            _rendering = true;
            try
            {
                using (var g = Graphics.FromImage(_buffer!))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    paint(g, new Rectangle(Point.Empty, size));
                }
                GdiFlush();
                var length = _size.Width * 4 * _size.Height;
                if (_shownValid && memcmp(_bits, _shown, (UIntPtr)length) == 0)
                {
                    Skipped++;
                    return;
                }
                Marshal.Copy(_bits, _shown, 0, length);
                _shownValid = true;
                Present();
                Sent++;
            }
            finally
            {
                _rendering = false;
            }
        }

        /// <summary>
        /// A new size (the player dragging the corner, or the box placed again): the box is drawn again at
        /// once at that size. The speedometer and the delta bar are only drawn when their numbers change,
        /// so without this they showed their old picture, cut or small, until the needle moved.
        /// </summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_lastPaint != null && IsHandleCreated && Visible) Render(_lastPaint);
        }

        /// <summary>Keeps the box above the game, which can take the top spot when it gets focus.</summary>
        public void KeepOnTop()
        {
            if (IsHandleCreated && Visible)
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // Shown again: the next picture goes to the screen even if it is the same as the last.
            _shownValid = false;
        }

        protected override void WndProc(ref Message m)
        {
            // A click on the box never takes the focus from the game.
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(MA_NOACTIVATE);
                return;
            }
            if (m.Msg == WM_LBUTTONDOWN && !_editing && _hot.HasValue)
            {
                var at = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                if (_hot.Value.Contains(at)) HotClicked?.Invoke(this, EventArgs.Empty);
                return;
            }
            if (m.Msg == WM_NCHITTEST && _editing)
            {
                var screen = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                var p = PointToClient(screen);
                m.Result = new IntPtr(p.X >= Width - ResizeGrip && p.Y >= Height - ResizeGrip ? HTBOTTOMRIGHT : HTCAPTION);
                return;
            }
            // While the box is dragged, the edit grid's magnet puts it on the nearest line (not with Alt held).
            if (m.Msg == WM_MOVING && _editing && Snap != null && !AltHeld)
            {
                var r = Marshal.PtrToStructure<RECT>(m.LParam);
                var at = Snap(this, Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom), false);
                r = new RECT { left = at.Left, top = at.Top, right = at.Right, bottom = at.Bottom };
                Marshal.StructureToPtr(r, m.LParam, false);
                m.Result = new IntPtr(1);
                return;
            }
            // While the corner is dragged, the magnet puts its edges on the nearest lines (not with Alt held), and the box
            // keeps its shape and its smallest width.
            var snapping = m.Msg == WM_SIZING && _editing && Snap != null && !AltHeld;
            if (m.Msg == WM_SIZING && _editing && (KeepAspect.HasValue || MinWidth > 0 || snapping))
            {
                var r = Marshal.PtrToStructure<RECT>(m.LParam);
                if (snapping)
                {
                    var at = Snap!(this, Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom), true);
                    r.right = at.Right;
                    r.bottom = at.Bottom;
                }
                var width = Math.Max(Math.Max(MinWidth, MinimumSize.Width), r.right - r.left);
                r.right = r.left + width;
                if (KeepAspect.HasValue) r.bottom = r.top + Math.Max(MinimumSize.Height, (int)Math.Round(width * KeepAspect.Value));
                Marshal.StructureToPtr(r, m.LParam, false);
                m.Result = new IntPtr(1);
                return;
            }
            // A drag of the box or of its corner: the boxes drawn from pictures make new sizes roughly until it ends.
            if (m.Msg == WM_ENTERSIZEMOVE) BoxPainter.Resizing = true;
            base.WndProc(ref m);
            if (m.Msg == WM_EXITSIZEMOVE)
            {
                BoxPainter.Resizing = false;
                _shownValid = false;
                Placed?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>The picture's memory at this size, made again only when the size changes.</summary>
        private bool Allocate(Size size)
        {
            if (_buffer != null && _size == size) return true;
            Free();
            var screenDc = GetDC(IntPtr.Zero);
            try
            {
                _dc = CreateCompatibleDC(screenDc);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
            // Top-down rows (negative height), 32 bits a pixel: the layout a GDI+ bitmap expects.
            var info = new BITMAPINFOHEADER { biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = size.Width, biHeight = -size.Height, biPlanes = 1, biBitCount = 32 };
            _section = CreateDIBSection(_dc, ref info, 0, out _bits, IntPtr.Zero, 0);
            if (_section == IntPtr.Zero || _bits == IntPtr.Zero)
            {
                Free();
                return false;
            }
            _previous = SelectObject(_dc, _section);
            _buffer = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, _bits);
            _size = size;
            _shown = new byte[size.Width * 4 * size.Height];
            _shownValid = false;
            return true;
        }

        private void Free()
        {
            _buffer?.Dispose();
            _buffer = null;
            if (_dc != IntPtr.Zero && _previous != IntPtr.Zero) SelectObject(_dc, _previous);
            if (_section != IntPtr.Zero) DeleteObject(_section);
            if (_dc != IntPtr.Zero) DeleteDC(_dc);
            _dc = _section = _previous = _bits = IntPtr.Zero;
            _size = Size.Empty;
            _shownValid = false;
        }

        private void Present()
        {
            var size = new SIZE { cx = _size.Width, cy = _size.Height };
            var source = new POINT();
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = _alpha, AlphaFormat = 1 };
            // No position: the picture never moves the window. Only the player's drag and Bounds do, so a
            // picture drawn while the box is dragged cannot put it back where it was.
            UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, _dc, ref source, 0, ref blend, 2);
        }

        protected override void Dispose(bool disposing)
        {
            Free();
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x, y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left, top, right, bottom;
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
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize,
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

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int memcmp(IntPtr a, byte[] b, UIntPtr count);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
    }
}
