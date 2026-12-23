using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Ui;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The window's frame of glass (2026-12-22; <see cref="Glass"/>): where the menu and the panel go, and what moves when the
    /// player opens another part: the menu's neck slides and stretches to it, and the page comes in from that side.
    /// </summary>
    internal sealed partial class MainForm
    {
        /// <summary>The upper and the lower lip of the neck: the one ahead runs, the other follows, so it stretches.</summary>
        private readonly Spring _neckTop = new Spring(), _neckBottom = new Spring();
        private FramePump? _pump;
        private PageTurn? _turn;

        /// <summary>The smallest window: the pages keep the room they had before the glass (672 px at 100%), and it grows with the ground around them.</summary>
        private static Size SmallestWindow => new Size(Theme.S(822), Theme.S(680));

        private static Size FirstSize => new Size(Theme.S(1142), Theme.S(820));

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this, e.ClipRectangle);

        /// <summary>The menu on the left, over the rail and the neck; the rest of the app inside the panel's rim.</summary>
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_main == null || _side == null || WindowState == FormWindowState.Minimized) return;
            var size = ClientSize;
            int margin = Glass.Margin, rail = _side.RailWidth;
            var panel = Rectangle.FromLTRB(margin + rail + Glass.Gap, Glass.Top, size.Width - margin, size.Height - margin);
            if (panel.Width < 40 || panel.Height < 40) return;
            var before = Glass.Backdrop;
            Glass.Lay(this, new Rectangle(margin, Glass.Top, rail, panel.Height), panel);
            _side.SetBounds(0, Glass.Top, panel.Left, size.Height - Glass.Top);
            _top.SetBounds(0, 0, size.Width, Glass.Top);
            // The rim's line stays outside: it is the window's own picture.
            _main.SetBounds(panel.Left + 1, panel.Top + 1, panel.Width - 2, panel.Height - 2);
            AimNeck(jump: true);
            if (Glass.Backdrop != before || levent.AffectedControl == this) Invalidate(true);
        }

        /// <summary>The neck goes to the part chosen.</summary>
        private void AimNeck(bool jump)
        {
            var key = _side.KeyOf(_side.Selected);
            if (key.IsEmpty) return;
            var reach = Theme.S(5);
            _neckTop.To = key.Top - reach;
            _neckBottom.To = key.Bottom + reach;
            if (!jump) return;
            _neckTop.Rest();
            _neckBottom.Rest();
            PlaceNeck();
        }

        private void PlaceNeck()
        {
            _side.KeyMiddle = (_neckTop.At + _neckBottom.At) / 2f;
            Glass.MoveNeck(_neckTop.At, _neckBottom.At);
        }

        /// <summary>Whether a change shows on its way: the window seen, the game not in front, and Windows' animations on.</summary>
        private bool Moves => !IsPreview && Visible && IsHandleCreated && WindowState != FormWindowState.Minimized && !Game.InFront && Glass.Backdrop != null && Glass.MotionAllowed;

        /// <summary>What the menu or a tab was clicked for, until its page is shown.</summary>
        private string? _opening;
        /// <summary>The pictures drawn since the click.</summary>
        private int _openingFrames;

        /// <summary>
        /// The menu and the tabs (the owner, 2026-12-22: "demora um pouco pra mudar, não está muito instantâneo"): the light
        /// goes to what was clicked and the old page begins to leave at once; the new page is made ready in the next pictures
        /// (<see cref="StepFrame"/>), and comes in.
        /// </summary>
        public void Open(string key)
        {
            if (!Find(key, out var section, out var tab, out var page)) return;
            if (page == _page && _opening == null) return;
            if (!Moves && !_forceMotion)
            {
                Go(key);
                return;
            }
            var down = _sections.IndexOf(section) - _sections.FindIndex(s => s.Key == _side.Selected);
            var across = section.Tabs.FindIndex(t => t.key == tab) - section.Tabs.FindIndex(t => t.key == section.Last);
            CoverPage(page, down != 0 ? new PointF(0, Math.Sign(down)) : new PointF(Math.Sign(across), 0));
            _opening = key;
            _openingFrames = 0;
            _side.Select(section.Key);
            if (down == 0) _tabs.SetItems(section.Tabs, tab);
            AimNeck(jump: false);
            _side.Update();
            _tabs.Update();
            if (!_forceMotion) StartMoving();
        }

        /// <summary>The page shown now, in a picture over the page area; not for the 3D analysis, a web page: it has no picture to give.</summary>
        private void CoverPage(Page next, PointF way)
        {
            if (_page == null || _page is AnalysisPage || next is AnalysisPage || _body.Width < 8 || _body.Height < 8 || Glass.Backdrop == null)
            {
                _turn?.Stop();
                return;
            }
            // Taken before a cover still there goes: another click in the middle of a change.
            var leaving = IsPreview ? Photograph(_body) : Seen(_body);
            if (_turn == null || _turn.IsDisposed) _turn = new PageTurn();
            if (_turn.Parent != _main) _main.Controls.Add(_turn);
            _turn.Cover(leaving, _body.Bounds, way, Glass.Backdrop, BodyInWindow.Location);
            // Over the pages, under the tabs.
            _turn.BringToFront();
            _tabs.BringToFront();
        }

        private Rectangle BodyInWindow => new Rectangle(_main.Left + _body.Left, _main.Top + _body.Top, _body.Width, _body.Height);

        private void StartMoving()
        {
            _pump ??= new FramePump(this, StepFrame);
            _pump.Start();
        }

        /// <summary>One picture of the movement (the pump's); false when all is still.</summary>
        private bool StepFrame(float seconds)
        {
            if (_rebuilding || Glass.Backdrop == null)
            {
                _turn?.Stop();
                _opening = null;
                return false;
            }
            var down = _neckTop.To > _neckTop.At;
            var more = _neckTop.Step(down ? 460 : 900, down ? 41 : 54, seconds);
            more |= _neckBottom.Step(down ? 900 : 460, down ? 54 : 41, seconds);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            PlaceNeck();
            var neck = clock.Elapsed.TotalMilliseconds;
            _side.Invalidate();
            // The light in the neck reaches the panel's first pixels.
            var reach = new Rectangle(0, 0, (Glass.Paint?.Reach ?? 0) - _main.Left, _main.Height);
            _header.Invalidate(new Rectangle(0, 0, reach.Width, _header.Height));
            var turning = _turn != null && _turn.Moving && _turn.Step(seconds, BodyInWindow);
            if (_turn == null || !_turn.Moving) Glass.Renew(_body, new Rectangle(0, 0, Glass.Paint?.Reach ?? 0, ClientSize.Height));
            var turn = clock.Elapsed.TotalMilliseconds;
            _side.Update();
            if (IsPreview) _parts = "neck " + neck.ToString("0.0") + ", page " + (turn - neck).ToString("0.0") + " (mixed " + (_turn?.Mixed ?? 0).ToString("0.0") + ", laid " + (_turn?.Laid ?? 0).ToString("0.0") + "), menu " + (clock.Elapsed.TotalMilliseconds - turn).ToString("0.0");
            more |= turning | Prepare();
            if (!more && Theme.CardAlpha < 255) Glass.Renew(_body, new Rectangle(0, 0, Glass.Paint?.Reach ?? 0, ClientSize.Height), through: true);
            return more;
        }

        /// <summary>
        /// The page clicked for, a piece in each picture: one picture with the menu's answer first, then the page put under the
        /// cover, then its own picture, which comes in. True while there is something left to do.
        /// </summary>
        private bool Prepare()
        {
            if (_opening != null)
            {
                if (_openingFrames++ < 1) return true;
                var key = _opening;
                _opening = null;
                if (Find(key, out var section, out var tab, out var page)) Swap(section, tab, page);
                _covered = _turn != null && _turn.Moving;
                return true;
            }
            if (!_covered) return false;
            _covered = false;
            if (_turn == null || !_turn.Moving || Glass.Backdrop == null) return false;
            _turn.Begin(Photograph(_body), Glass.Backdrop, BodyInWindow.Location);
            return true;
        }

        /// <summary>The new page is under the cover and its picture is still to be taken.</summary>
        private bool _covered;

        /// <summary>What the last picture spent its time on (RenderMotion).</summary>
        private string _parts = "";

        // ---- Pictures of the page area ----

        /// <summary>What is on the screen there now, taken from the window itself: quick, and nothing is drawn again.</summary>
        private Bitmap Seen(Control c)
        {
            var at = new Rectangle(Point.Empty, c.Size);
            var picture = new Bitmap(at.Width, at.Height, PixelFormat.Format32bppPArgb);
            var from = GetDC(Handle);
            try
            {
                var where = PointToClient(c.PointToScreen(Point.Empty));
                using (var g = Graphics.FromImage(picture))
                {
                    var to = g.GetHdc();
                    BitBlt(to, 0, 0, at.Width, at.Height, from, where.X, where.Y, 0x00CC0020);
                    g.ReleaseHdc(to);
                }
            }
            finally
            {
                ReleaseDC(Handle, from);
            }
            return picture;
        }

        /// <summary>The pages in the page area drawn into a picture, back to front as they lie.</summary>
        private static Bitmap Photograph(Control body)
        {
            var picture = new Bitmap(body.Width, body.Height, PixelFormat.Format32bppPArgb);
            for (var i = body.Controls.Count - 1; i >= 0; i--)
                if (body.Controls[i].Visible) body.Controls[i].DrawToBitmap(picture, body.Controls[i].Bounds);
            return picture;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool BitBlt(IntPtr to, int x, int y, int width, int height, IntPtr from, int fromX, int fromY, uint how);

        /// <summary>For --preview-window: a change of page in pictures at steady steps, and how long each took to draw (motion.txt).</summary>
        internal void RenderMotion(string folder, string from, string to)
        {
            // Both seen once before: the first time a page shows, Windows makes its controls.
            Go(to);
            Application.DoEvents();
            Go(from);
            Application.DoEvents();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Go(to);
            var plain = watch.ElapsedMilliseconds;
            Application.DoEvents();
            Go(from);
            Application.DoEvents();
            watch.Restart();
            using (Photograph(_body)) { }
            var photo = watch.ElapsedMilliseconds;
            watch.Restart();
            _forceMotion = true;
            Open(to);
            _forceMotion = false;
            var lines = new System.Collections.Generic.List<string> { from + " -> " + to + ": the menu answers in " + watch.ElapsedMilliseconds + " ms (the page alone " + plain + " ms, its picture " + photo + " ms)" };
            var each = "";
            double worst = 0, sum = 0;
            for (var i = 1; i <= 90; i++)
            {
                watch.Restart();
                var more = StepFrame(1f / 60f);
                var took = watch.Elapsed.TotalMilliseconds;
                if (i == 8) lines.Add(_parts);
                each += " " + took.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
                worst = Math.Max(worst, took);
                sum += took;
                if (i == 3 || i == 7 || i == 11) Shoot(System.IO.Path.Combine(folder, "motion-" + from + "-" + to + "-" + i + ".png"));
                if (more) continue;
                lines.Add(i + " pictures, " + (sum / i).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms each, worst " + worst.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
                break;
            }
            lines.Add("each:" + each);
            Shoot(System.IO.Path.Combine(folder, "motion-" + from + "-" + to + "-end.png"));
            System.IO.File.AppendAllLines(System.IO.Path.Combine(folder, "motion.txt"), lines);
        }

        /// <summary>
        /// For --preview-window: on every ground, the least contrast of what is written straight on the glass, measured on the
        /// picture itself, and how long the glass takes to be drawn for another size (glass.txt).
        /// </summary>
        internal void CheckGlass(string folder)
        {
            var lines = new System.Collections.Generic.List<string>();
            var looks = new System.Collections.Generic.List<(string ground, string tone)>();
            foreach (var ground in Core.Look.AppLook.Grounds) looks.Add((ground, ""));
            foreach (var ground in new[] { "slate", "black", "sand", "#ffffff", "#b00020", "#ffd400", "#0038ff", "#808080", "#4b2a7b" })
                foreach (var tone in new[] { "dark", "light" }) looks.Add((ground, tone));
            foreach (var (name, tone) in looks)
            {
                var ground = name + (tone.Length > 0 ? " " + tone : "");
                Look.ground = name[0] == '#' ? Core.Look.AppLook.CustomGround : name;
                if (name[0] == '#') Look.groundColour = name;
                Look.glassTone = tone;
                ApplyLook();
                ClientSize = new Size(ClientSize.Width + 1, ClientSize.Height);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Glass.Lay(this, new Rectangle(Glass.Margin, Glass.Top, _side.RailWidth, _main.Height + 2), Rectangle.Inflate(new Rectangle(_main.Left, _main.Top, _main.Width - 1, _main.Height), 1, 1));
                var took = watch.Elapsed.TotalMilliseconds;
                PerformLayout();
                var picture = Glass.Backdrop;
                if (picture == null) continue;
                double ink = 21, muted = 21, accent = 21;
                long r = 0, gr = 0, b = 0, n = 0;
                void See(Rectangle where, bool menu)
                {
                    for (var y = where.Top; y < where.Bottom; y += 5)
                        for (var x = where.Left; x < where.Right; x += 5)
                        {
                            var at = picture.GetPixel(x, y);
                            int Of(Color c) => c.ToArgb() & 0xffffff;
                            ink = Math.Min(ink, Core.Look.WindowGround.Contrast(Of(Theme.Ink), Of(at)));
                            muted = Math.Min(muted, Core.Look.WindowGround.Contrast(Of(Theme.InkMuted), Of(at)));
                            if (menu) continue;
                            accent = Math.Min(accent, Core.Look.WindowGround.Contrast(Of(Theme.PageAccent), Of(at)));
                            r += at.R;
                            gr += at.G;
                            b += at.B;
                            n++;
                        }
                }
                See(new Rectangle(_main.Left + Theme.S(24), _main.Top + Theme.S(10), _main.Width - Theme.S(48), _main.Height - Theme.S(14)), false);
                See(new Rectangle(Glass.Margin + Theme.S(14), Glass.Top + Theme.S(62), _side.RailWidth - Theme.S(28), _main.Height - Theme.S(100)), true);
                lines.Add(FormattableString.Invariant($"{ground}: title {ink:0.0}, label {muted:0.0}, accent {accent:0.0}; the glass is #{r / n:x2}{gr / n:x2}{b / n:x2} and Back #{Theme.Bg.ToArgb() & 0xffffff:x6}; drawn in {took:0.0} ms"));
            }
            // Laying it on the window, into a picture in memory: a window off the screen is clipped away and would cost nothing.
            if (Glass.Backdrop is Bitmap whole && Glass.Paint is GlassPaint paint)
                using (var memory = new Bitmap(whole.Width, whole.Height, PixelFormat.Format32bppPArgb))
                using (var g = CreateGraphics())
                using (var buffer = BufferedGraphicsManager.Current.Allocate(g, new Rectangle(Point.Empty, whole.Size)))
                {
                    var all = new Rectangle(Point.Empty, whole.Size);
                    double Of(Action draw)
                    {
                        draw();
                        var times = new System.Collections.Generic.List<double>();
                        for (var i = 0; i < 15; i++)
                        {
                            var clock = System.Diagnostics.Stopwatch.StartNew();
                            draw();
                            times.Add(clock.Elapsed.TotalMilliseconds);
                        }
                        times.Sort();
                        return times[7];
                    }
                    var fast = Of(() => Glass.Lay(buffer.Graphics, paint.Pixels, whole.Width, all, 0));
                    var slow = Of(() => Theme.Copy(buffer.Graphics, whole, 0, 0));
                    var dc = buffer.Graphics.GetHdc();
                    Glass.Lay(Graphics.FromHdc(dc), paint.Pixels, whole.Width, all, 0);
                    buffer.Graphics.ReleaseHdc(dc);
                    buffer.Render(Graphics.FromImage(memory));
                    var same = memory.GetPixel(300, 300).ToArgb() == whole.GetPixel(300, 300).ToArgb();
                    lines.Add(FormattableString.Invariant($"laid whole ({whole.Width}x{whole.Height}) in {fast:0.00} ms, with GDI+ {slow:0.00} ms; same picture: {same}"));
                }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "glass.txt"), lines);
        }

        /// <summary>Where the last change of page spent its time (RenderOpenings).</summary>
        private readonly System.Diagnostics.Stopwatch _lap = new System.Diagnostics.Stopwatch();
        private string _laps = "";

        private void Lap(string name)
        {
            if (!IsPreview) return;
            _laps += " " + name + " " + _lap.Elapsed.TotalMilliseconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            _lap.Restart();
        }

        /// <summary>For --preview-window: how long every page takes to open, the first time and again, part by part (open.txt).</summary>
        internal void RenderOpenings(string folder, bool warm)
        {
            var lines = new System.Collections.Generic.List<string>();
            var keys = new System.Collections.Generic.List<string>(_pages.Keys);
            lines.Add("windows made: " + WindowsMade);
            if (warm)
            {
                double longest = 0;
                var all = System.Diagnostics.Stopwatch.StartNew();
                var piece = System.Diagnostics.Stopwatch.StartNew();
                var where = "";
                foreach (var _ in Warm())
                {
                    if (piece.Elapsed.TotalMilliseconds > 60) where += " " + piece.ElapsedMilliseconds;
                    longest = Math.Max(longest, piece.Elapsed.TotalMilliseconds);
                    piece.Restart();
                }
                lines.Add("warm in " + all.ElapsedMilliseconds + " ms, longest piece " + (int)longest + " ms, over 60:" + where + "; windows made: " + WindowsMade);
            }
            for (var round = 1; round <= 2; round++)
                foreach (var key in keys)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    _laps = "";
                    _lap.Restart();
                    Go(key);
                    var took = watch.ElapsedMilliseconds;
                    watch.Restart();
                    using (Photograph(_body)) { }
                    lines.Add(round + " " + key + ": " + took + " ms, drawn in " + watch.ElapsedMilliseconds + " ms;" + _laps);
                    Application.DoEvents();
                }
            System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "open.txt"), lines);
        }

        /// <summary>Every page made and shown once (--preview-window live).</summary>
        internal void OpenAll()
        {
            foreach (var key in new System.Collections.Generic.List<string>(_pages.Keys)) Go(key);
            System.Windows.Forms.Application.DoEvents();
        }

        private bool _forceMotion;
    }
}
