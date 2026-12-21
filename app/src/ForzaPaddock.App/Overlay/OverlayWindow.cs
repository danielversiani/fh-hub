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
    /// the game, except while editing: a click on a box then makes it the active window, so the arrow keys
    /// can move it (<see cref="Nudge"/>; the UX pass of 2026-12-18, item A8). It is the app's own window:
    /// nothing is injected into the game.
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
        private const int MA_ACTIVATE = 1;
        private const int MA_NOACTIVATE = 3;
        private const int WM_LBUTTONDOWN = 0x201;
        private const int WM_LBUTTONDBLCLK = 0x203;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTBOTTOMRIGHT = 17;
        /// <summary>The resize corner's reach at 1080p, in pixels; more on a bigger screen (<see cref="Grip"/>).</summary>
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
        // The box is the active window (only possible while editing): the one the arrow keys move.
        private bool _active;
        // The screen's height over 1080, at least 1 (A1 of the 2026-12-21 sweep): the editing frame's name, its resize
        // corner and the text size's buttons grow with it. Measured when the window is made or moves, not at every picture.
        private float _screenScale = 1f;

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

        /// <summary>
        /// A key's step on the box while editing (A8): <paramref name="dx"/> and <paramref name="dy"/> are −1, 0 or 1 (the
        /// arrow's direction), <paramref name="big"/> is Shift held (the big step), <paramref name="resize"/> is Ctrl held
        /// (the bottom-right corner moves instead of the box) and <paramref name="free"/> is Alt held (no magnet, as in a drag).
        /// </summary>
        public delegate void NudgeHandler(OverlayWindow box, int dx, int dy, bool big, bool resize, bool free);

        /// <summary>
        /// What an arrow key does to the box while it is the active window in edit mode, or null for nothing. The box is
        /// only ever active while editing: a click on it then activates it (<see cref="WndProc"/>, WM_MOUSEACTIVATE), and
        /// the last box clicked or dragged is the one the keys move. The geometry (steps, magnet, screen, saving) is the
        /// manager's, like <see cref="Snap"/>.
        /// </summary>
        public NudgeHandler? Nudge { get; set; }

        /// <summary>
        /// The box's text size while editing, as a share of the app's own (the owner, 2026-12-20: "Um botão em cada caixa com
        /// aumentar e diminuir fonte, por exemplo"), or null for a box whose text has no such size (the speedometers, whose
        /// pieces are resized one by one in their free layout, and the picture boxes). With it, the box shows two buttons while
        /// editing, "A−" and "A+" with the size between them (<see cref="TextButtons"/>), and Ctrl with + or − (Ctrl+0: back to
        /// 100%) does the same while the box is the active window.
        /// </summary>
        public Func<float>? TextSize { get; set; }

        /// <summary>
        /// A step of the box's text size asked for while editing: +1 or −1 (a button or Ctrl with + or −), 0 for the app's own
        /// size (Ctrl+0). The manager changes it, keeps it and draws the box again.
        /// </summary>
        public event Action<OverlayWindow, int>? TextSizeStep;

        /// <summary>
        /// The box's title size while editing, on top of its text size (the owner, 2026-12-21: "o título está gigante enquanto o
        /// texto de dentro da caixa ficou bom"), or null for a box with no title of its own. With it, a second row of keys, "T−",
        /// the size, "T+", sits under the text size's, and Ctrl+Shift with + or − (Ctrl+Shift+0: back to 100%) does the same.
        /// </summary>
        public Func<float>? TitleSize { get; set; }

        /// <summary>A step of the box's title size asked for while editing, like <see cref="TextSizeStep"/>.</summary>
        public event Action<OverlayWindow, int>? TitleSizeStep;

        /// <summary>
        /// The box's name on its editing frame, or "" for a window that never has one (the notice). Since the sweep of
        /// 2026-12-21 (A1) the window draws the frame itself (<see cref="PaintEditFrame"/>), so the name and the resize corner
        /// follow the screen's size like the text size's buttons; before, they kept 8 to 11 px and 14 px on any screen.
        /// </summary>
        public string EditName { get; set; } = "";

        /// <summary>
        /// Esc pressed while the box is the active window in edit mode (A5 of the 2026-12-21 sweep): the player asks to end
        /// the editing from over the game, without going back to the app. The manager passes it on.
        /// </summary>
        public event EventHandler? EndEditing;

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
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
                // Outside edit mode the mouse goes through the box and a click on it can never activate it (the game keeps
                // the focus). While editing, a click activates the box so the arrow keys reach it (A8).
                if (!_editing) cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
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
                // While editing, only the text size buttons are the window's client area (WM_NCHITTEST): the hand is theirs.
                Cursor = value ? Cursors.Hand : Cursors.Default;
                if (!IsHandleCreated) return;
                _clickable = false;
                // The same two styles CreateParams gives a box made in that mode (WS_EX_NOACTIVATE is read by Windows at
                // each click, so changing it here is enough, as for WS_EX_TRANSPARENT).
                var ex = GetWindowLong(Handle, GWL_EXSTYLE);
                ex = value ? ex & ~(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE) : ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                SetWindowLong(Handle, GWL_EXSTYLE, ex);
            }
        }

        /// <summary>
        /// The arrow keys while the box is the active window in edit mode (A8): each one is a step for
        /// <see cref="Nudge"/>, with Shift, Ctrl and Alt as its options, and goes no further (nothing else scrolls or
        /// moves). Any other key, and every key outside edit mode, is left to the form as before.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Esc alone ends the editing (A5, 2026-12-21): the box keys were the only ones over the game, and none ended it.
            if (_editing && keyData == Keys.Escape && EndEditing != null)
            {
                EndEditing(this, EventArgs.Empty);
                return true;
            }
            // The text size's keys (2026-12-20, the agent's suggestion: the browsers' zoom keys): Ctrl with + or − (the main
            // keys or the keypad's), Ctrl+0 back to 100%. Ctrl with an arrow still resizes the box.
            if (_editing && TextSize != null && (keyData & Keys.Control) != 0 && (keyData & Keys.Alt) == 0)
            {
                var step = 0;
                var known = true;
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Oemplus:
                    case Keys.Add:
                        step = 1;
                        break;
                    case Keys.OemMinus:
                    case Keys.Subtract:
                        step = -1;
                        break;
                    case Keys.D0:
                    case Keys.NumPad0:
                        break;
                    default:
                        known = false;
                        break;
                }
                if (known)
                {
                    // With Shift, the title's size (2026-12-21); Ctrl+Shift+0 comes as Ctrl+Shift+D0 too.
                    if ((keyData & Keys.Shift) != 0)
                    {
                        if (TitleSize == null) return true;
                        TitleSizeStep?.Invoke(this, step);
                    }
                    else TextSizeStep?.Invoke(this, step);
                    return true;
                }
            }
            if (_editing && Nudge != null)
            {
                int dx = 0, dy = 0;
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Left: dx = -1; break;
                    case Keys.Right: dx = 1; break;
                    case Keys.Up: dy = -1; break;
                    case Keys.Down: dy = 1; break;
                }
                if (dx != 0 || dy != 0)
                {
                    Nudge(this, dx, dy, (keyData & Keys.Shift) != 0, (keyData & Keys.Control) != 0, (keyData & Keys.Alt) != 0);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>The box became the one the keys move: its editing frame turns solid at once (<see cref="Render"/>).</summary>
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _active = true;
            if (_editing && _lastPaint != null && IsHandleCreated && Visible) Render(_lastPaint);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _active = false;
            if (_editing && _lastPaint != null && IsHandleCreated && Visible) Render(_lastPaint);
        }

        /// <summary>
        /// Over the editing frame of the box the keys move (A8, the agent's suggestion): the same frame, solid instead of
        /// dashed, so the player sees which box the arrows will move. Never for OBS (its pictures are drawn apart while editing).
        /// </summary>
        private static void PaintSelected(Graphics g, Rectangle r)
        {
            using (var pen = new Pen(BoxPainter.Accent, 2f))
                g.DrawRectangle(pen, 1, 1, r.Width - 3, r.Height - 3);
        }

        /// <summary>The resize corner's reach, in pixels: 18 at 1080p, more on a bigger screen (A1, 2026-12-21).</summary>
        private int Grip => (int)Math.Round(ResizeGrip * _screenScale);

        /// <summary>Measures the screen the box is on (<see cref="_screenScale"/>).</summary>
        private void MeasureScreen()
        {
            if (!IsHandleCreated) return;
            _screenScale = Math.Max(1f, Screen.FromHandle(Handle).Bounds.Height / 1080f);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            MeasureScreen();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            MeasureScreen();
        }

        /// <summary>
        /// The size of the editing frame's name, in pixels (A1, 2026-12-21): 12 px at 1080p and more on a bigger screen
        /// (16 px at 1440p), 10 px (scaled the same) in a low box. Never the box's own text size: the frame is the app's.
        /// </summary>
        private float TagPixels(float height) => Math.Max(10f * _screenScale, Math.Min(12f * _screenScale, height * 0.14f));

        /// <summary>
        /// The editing frame (moved here from BoxPainter.PaintEditing on 2026-12-21, A1): a dashed lime outline, the box's
        /// name on a lime tag at the top right (cut with "…" when the box is narrower than it) and the lime resize corner,
        /// all at the screen's scale.
        /// </summary>
        private void PaintEditFrame(Graphics g, Rectangle r)
        {
            using (var pen = new Pen(BoxPainter.Accent, 2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                g.DrawRectangle(pen, 1, 1, r.Width - 3, r.Height - 3);
            var font = ButtonFont(TagPixels(r.Height));
            using (var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                var size = g.MeasureString(EditName, font, PointF.Empty, format);
                var width = Math.Min(size.Width, Math.Max(8f, r.Width - 16f));
                var tag = new RectangleF(r.Right - width - 8f, 2f, width + 6f, size.Height);
                using (var bg = new SolidBrush(BoxPainter.Accent)) g.FillRectangle(bg, tag);
                using (var b = new SolidBrush(Color.Black)) g.DrawString(EditName, font, b, new RectangleF(tag.X + 3f, tag.Y, width, tag.Height), format);
            }
            var side = (int)Math.Round(14f * _screenScale);
            using (var grip = new SolidBrush(BoxPainter.Accent))
                g.FillPolygon(grip, new[] { new Point(r.Right - 2, r.Bottom - 2 - side), new Point(r.Right - 2, r.Bottom - 2), new Point(r.Right - 2 - side, r.Bottom - 2) });
        }

        /// <summary>
        /// Where the text size's buttons sit in the box while editing (2026-12-20): "A−", the size, "A+", in a row inside the
        /// top-right corner under the box's name tag, or inside the top-left corner when the box is too low for that. About
        /// 24 px at 1080p and more on a bigger screen (32 px at 1440p, the agent's suggestion: big enough to hit with the
        /// mouse on the owner's 3440×1440), smaller only when the box itself is small. Empty rectangles when the box has no
        /// text size.
        /// </summary>
        /// <param name="row">0 for the text size's keys, 1 for the title's under them (2026-12-21; empty when the box has no title
        /// size or no room for a second row).</param>
        private void TextButtons(out RectangleF minus, out RectangleF value, out RectangleF plus, int row = 0)
        {
            minus = value = plus = RectangleF.Empty;
            if (TextSize == null || (row == 1 && TitleSize == null)) return;
            var w = (float)ClientSize.Width;
            var h = (float)ClientSize.Height;
            var side = 24f * _screenScale;
            // The row is about four buttons wide: smaller in a small box, never under 14 px.
            side = Math.Max(14f, Math.Min(side, Math.Min((w - 12f) / 4.2f, (h - 8f) / 1.6f)));
            var gap = Math.Max(2f, side * 0.12f);
            var valueWidth = side * 1.9f;
            var total = side * 2f + valueWidth + gap * 2f;
            // Under the name tag (PaintEditFrame, from the top), clear of the resize grip.
            var name = TagPixels(h);
            var top = 2f + name * 1.5f + 4f;
            var left = w - 6f - total;
            var rows = TitleSize != null ? 2 : 1;
            if (top + side * rows + gap * (rows - 1) > h - Grip - 2f)
            {
                top = 6f;
                left = 6f;
            }
            if (row == 1)
            {
                top += side + gap;
                if (top + side > h - 2f) return;
            }
            minus = new RectangleF(left, top, side, side);
            value = new RectangleF(minus.Right + gap, top, valueWidth, side);
            plus = new RectangleF(value.Right + gap, top, side, side);
        }

        private static readonly System.Collections.Generic.Dictionary<int, Font> ButtonFonts = new System.Collections.Generic.Dictionary<int, Font>();

        private static Font ButtonFont(float pixels)
        {
            var key = (int)Math.Round(pixels * 2f);
            if (!ButtonFonts.TryGetValue(key, out var font))
            {
                font = new Font("Segoe UI Semibold", key / 2f, FontStyle.Regular, GraphicsUnit.Pixel);
                ButtonFonts[key] = font;
            }
            return font;
        }

        /// <summary>
        /// The text size's buttons over the box while editing: two lime keys with dark letters, like the box's name tag, and the
        /// size on a dark plate between them. A key at its end of the range is faded (a click on it does nothing).
        /// </summary>
        private void PaintTextButtons(Graphics g, float size, int row = 0)
        {
            TextButtons(out var minus, out var value, out var plus, row);
            if (minus.IsEmpty) return;
            var low = row == 1 ? Core.Presets.BoxStyle.MinTitleSize : Core.Presets.BoxStyle.MinTextSize;
            var high = row == 1 ? Core.Presets.BoxStyle.MaxTitleSize : Core.Presets.BoxStyle.MaxTextSize;
            var letter = row == 1 ? "T" : "A";
            var font = ButtonFont(minus.Height * 0.5f);
            var small = ButtonFont(minus.Height * 0.44f);
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var plate = new SolidBrush(Color.FromArgb(225, 7, 9, 10)))
            using (var white = new SolidBrush(Color.White))
            {
                void Key(RectangleF r, string text, bool can)
                {
                    using (var fill = new SolidBrush(Color.FromArgb(can ? 255 : 110, BoxPainter.Accent)))
                    using (var dark = new SolidBrush(Color.FromArgb(can ? 255 : 150, 0, 0, 0)))
                    {
                        g.FillRectangle(fill, r);
                        g.DrawString(text, font, dark, r, format);
                    }
                }
                Key(minus, letter + "\u2212", size > low + 0.001f);
                g.FillRectangle(plate, value);
                using (var edge = new Pen(BoxPainter.Accent, 1f)) g.DrawRectangle(edge, value.X, value.Y, value.Width - 1f, value.Height - 1f);
                var percent = ((int)Math.Round(size * 100f)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
                g.DrawString(percent, small, white, value, format);
                Key(plus, letter + "+", size < high - 0.001f);
            }
        }

        /// <summary>Which text size button a point (box pixels) is on: −1, +1, or 0 for none.</summary>
        private int TextButtonAt(Point p, int row = 0)
        {
            if (!_editing || TextSize == null) return 0;
            TextButtons(out var minus, out _, out var plus, row);
            return minus.Contains(p) ? -1 : plus.Contains(p) ? 1 : 0;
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
                    // The editing frame, its name and its resize corner (A1, 2026-12-21: drawn here, at the screen's scale).
                    if (_editing && EditName.Length > 0) PaintEditFrame(g, new Rectangle(Point.Empty, size));
                    if (_editing && _active) PaintSelected(g, new Rectangle(Point.Empty, size));
                    // The text size's buttons (2026-12-20), on every box that has one while the boxes are placed.
                    if (_editing && TextSize != null) PaintTextButtons(g, TextSize());
                    if (_editing && TextSize != null && TitleSize != null) PaintTextButtons(g, TitleSize(), 1);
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
            // A click on the box never takes the focus from the game, except while editing: then the click makes the box
            // the active window (WS_EX_NOACTIVATE is off, see Editing), so the arrow keys move it (A8). Only a click does
            // it: the boxes are shown and placed without activation as before.
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(_editing ? MA_ACTIVATE : MA_NOACTIVATE);
                return;
            }
            if (m.Msg == WM_LBUTTONDOWN && !_editing && _hot.HasValue)
            {
                var at = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                if (_hot.Value.Contains(at)) HotClicked?.Invoke(this, EventArgs.Empty);
                return;
            }
            // A click on a text size button while editing (2026-12-20): a step, and nothing else (no drag). A quick second
            // click comes as a double click: one more step.
            if ((m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK) && _editing)
            {
                var at = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                var step = TextButtonAt(at);
                if (step != 0)
                {
                    TextSizeStep?.Invoke(this, step);
                    m.Result = IntPtr.Zero;
                    return;
                }
                var titleStep = TextButtonAt(at, 1);
                if (titleStep != 0)
                {
                    TitleSizeStep?.Invoke(this, titleStep);
                    m.Result = IntPtr.Zero;
                    return;
                }
            }
            if (m.Msg == WM_NCHITTEST && _editing)
            {
                var screen = new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16)));
                var p = PointToClient(screen);
                // Over a text size button the mouse clicks it (a client area); anywhere else it drags the box or its corner.
                m.Result = new IntPtr(TextButtonAt(p) != 0 || TextButtonAt(p, 1) != 0 ? HTCLIENT : p.X >= Width - Grip && p.Y >= Height - Grip ? HTBOTTOMRIGHT : HTCAPTION);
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
