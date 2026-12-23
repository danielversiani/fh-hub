using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// A page changing for another, in pictures laid over the page area (2026-12-22): the one that leaves fades towards where it
    /// goes, the one that comes slides in from the menu's side, both over the glass, which stays. The real page is under it all
    /// the time, already in its place, and shows when the pictures go: its last picture is the page itself, so nothing blinks.
    /// </summary>
    internal sealed class PageTurn : Control
    {
        /// <summary>The page that leaves is gone, and the one that comes is in its place, after these (0.42 for both until the
        /// owner found the change slow, 2026-12-22).</summary>
        private const float LeaveSeconds = 0.13f, ComeSeconds = 0.26f;

        private Bitmap? _leaving, _coming, _now;
        private PointF _way;
        private float _out, _in;

        public PageTurn()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.None;
            Visible = false;
        }

        /// <summary>There is a page on its way.</summary>
        public bool Moving => _leaving != null;

        /// <summary>Puts the picture of the page that leaves over the page area; it begins to go before the other one is ready.</summary>
        /// <param name="glass">What is behind it now: what is the same in the picture is not the page's, and does not move.</param>
        /// <param name="at">Where the page area is in the window.</param>
        public void Cover(Bitmap leaving, Rectangle where, PointF way, Bitmap glass, Point at)
        {
            Stop();
            _leaving = leaving;
            _now = new Bitmap(leaving.Width, leaving.Height, PixelFormat.Format32bppPArgb);
            _out = _in = 0;
            _way = way;
            Bounds = where;
            using (var g = Graphics.FromImage(_now))
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImageUnscaled(leaving, 0, 0);
            }
            Lift(leaving, glass, at);
            Visible = true;
            Update();
        }

        /// <summary>The other page is in its place under this: its picture, and in it comes.</summary>
        public void Begin(Bitmap coming, Bitmap glass, Point at)
        {
            _coming?.Dispose();
            _coming = coming;
            Lift(_coming, glass, at);
        }

        /// <summary>The next moment; false at the end, with the pictures gone.</summary>
        public bool Step(float seconds, Rectangle inWindow)
        {
            if (_leaving == null || _now == null || !(Glass.Paint is GlassPaint paint)) return false;
            // A slow picture is a step like any other, not a jump.
            seconds = Math.Min(seconds, 0.034f);
            _out = Math.Min(1f, _out + seconds / LeaveSeconds);
            if (_coming != null) _in = Math.Min(1f, _in + seconds / ComeSeconds);
            if (_in >= 1f)
            {
                // The last picture is the page as it is. It stays on the screen as this control goes, and the page is drawn
                // over it, piece by piece, with nothing to see.
                Compose(paint, inWindow);
                Invalidate();
                Update();
                const int NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoRedraw = 0x8, NoActivate = 0x10, Hide = 0x80;
                SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, NoSize | NoMove | NoZOrder | NoRedraw | NoActivate | Hide);
                var under = Bounds;
                Stop();
                Parent?.Invalidate(under, true);
                return false;
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Compose(paint, inWindow);
            Mixed = clock.Elapsed.TotalMilliseconds;
            Invalidate();
            Update();
            Laid = clock.Elapsed.TotalMilliseconds - Mixed;
            return true;
        }

        /// <summary>What the last moment took to mix and to lay on the window, in ms (RenderMotion).</summary>
        internal double Mixed, Laid;

        private void Compose(GlassPaint paint, Rectangle inWindow)
        {
            var all = new Rectangle(0, 0, _now!.Width, _now.Height);
            var to = _now.LockBits(all, ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var a = _leaving!.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            var b = _coming?.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                paint.Turn(to, new Rectangle(inWindow.Location, all.Size), a, b, _way, _out, _in);
            }
            finally
            {
                _now.UnlockBits(to);
                _leaving.UnlockBits(a);
                if (b != null) _coming!.UnlockBits(b);
            }
        }

        public void Stop()
        {
            Visible = false;
            _leaving?.Dispose();
            _coming?.Dispose();
            _now?.Dispose();
            _leaving = _coming = _now = null;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);

        /// <summary>Keeps of a page's picture only what is not the glass behind it.</summary>
        private static void Lift(Bitmap page, Bitmap glass, Point at)
        {
            var w = Math.Min(page.Width, glass.Width - at.X);
            var h = Math.Min(page.Height, glass.Height - at.Y);
            if (w <= 0 || h <= 0) return;
            var a = page.LockBits(new Rectangle(0, 0, page.Width, page.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            var b = glass.LockBits(new Rectangle(at.X, at.Y, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            System.Threading.Tasks.Parallel.For(0, 8, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)) }, band =>
            {
                var row = new int[a.Width];
                var behind = new int[w];
                for (var y = a.Height * band / 8; y < a.Height * (band + 1) / 8; y++)
                {
                    Marshal.Copy(a.Scan0 + y * a.Stride, row, 0, row.Length);
                    if (y < h) Marshal.Copy(b.Scan0 + y * b.Stride, behind, 0, w);
                    for (var x = 0; x < row.Length; x++)
                        row[x] = y < h && x < w && ((row[x] ^ behind[x]) & 0xffffff) == 0 ? 0 : row[x] | unchecked((int)0xff000000);
                    Marshal.Copy(row, 0, a.Scan0 + y * a.Stride, row.Length);
                }
            });
            page.UnlockBits(a);
            glass.UnlockBits(b);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_now == null) return;
            var all = new Rectangle(0, 0, _now.Width, _now.Height);
            var bits = _now.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            Glass.Lay(e.Graphics, bits.Scan0, _now.Width, all, 0);
            _now.UnlockBits(bits);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _now != null) Stop();
            base.Dispose(disposing);
        }
    }
}
