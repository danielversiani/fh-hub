using System;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The "i" beside a setting and the note it opens on hover (the owner, 2026-12-03: "Um ícone 'i' ao
    /// lado de cada opção de configuração explicando o que ela faz. Abre a caixa quando para o mouse em
    /// cima"). One note window serves the whole app; the side menu uses it for the names too.
    /// </summary>
    internal static class HelpTip
    {
        private static TipWindow? _window;
        private static object? _owner;

        /// <summary>The icon's size.</summary>
        public static int Size => Theme.S(16);

        /// <summary>Draws the "i": a thin circle, lit in the accent while the mouse is on it.</summary>
        public static void Draw(Graphics g, Rectangle r, bool hot)
        {
            var colour = hot ? Theme.Accent : Theme.Muted;
            using (var p = new Pen(hot ? Theme.Accent : Theme.BorderStrong, Math.Max(1f, Theme.K)))
                g.DrawEllipse(p, r.Left + 0.5f, r.Top + 0.5f, r.Width - 1.5f, r.Height - 1.5f);
            TextRenderer.DrawText(g, "i", Theme.BodySemibold(7f), r, colour, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>Shows the note under <paramref name="anchor"/> (in the control's coordinates).</summary>
        public static void Show(Control control, Rectangle anchor, string text, bool beside = false)
        {
            if (text.Length == 0 || control.IsDisposed || !control.IsHandleCreated) return;
            var form = control.FindForm();
            if (form == null || !form.Visible) return;
            if (_window == null || _window.IsDisposed) _window = new TipWindow();
            if (ReferenceEquals(_owner, control) && _window.Visible && _window.Text == text) return;
            _owner = control;
            var screenAnchor = control.RectangleToScreen(anchor);
            _window.ShowFor(form, screenAnchor, text, beside);
        }

        /// <summary>Hides the note if this control opened it.</summary>
        public static void Hide(Control control)
        {
            if (!ReferenceEquals(_owner, control)) return;
            _owner = null;
            if (_window != null && !_window.IsDisposed) _window.Hide();
        }

        /// <summary>The note: dark text on the light box, with the site's hard shadow.</summary>
        private sealed class TipWindow : Form
        {
            private const int MaxWidth = 280;

            public TipWindow()
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Theme.Text;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                    return cp;
                }
            }

            private int Pad => Theme.S(10);

            private int ShadowOffset => Theme.Shadows ? Theme.S(3) : 0;

            public void ShowFor(Form owner, Rectangle anchor, string text, bool beside)
            {
                Text = text;
                var font = Theme.Body(8.75f);
                var size = TextRenderer.MeasureText(text, font, new Size(Theme.S(MaxWidth), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                var w = size.Width + Pad * 2 + ShadowOffset;
                var h = size.Height + Pad * 2 - Theme.S(2) + ShadowOffset;
                var area = Screen.FromRectangle(anchor).WorkingArea;
                int x, y;
                if (beside)
                {
                    x = anchor.Right + Theme.S(10);
                    y = anchor.Top + (anchor.Height - h) / 2;
                }
                else
                {
                    x = anchor.Left - Theme.S(8);
                    y = anchor.Bottom + Theme.S(8);
                    if (y + h > area.Bottom) y = anchor.Top - Theme.S(8) - h;
                }
                x = Math.Max(area.Left, Math.Min(x, area.Right - w));
                y = Math.Max(area.Top, Math.Min(y, area.Bottom - h));
                SetBounds(x, y, w, h);
                // The box and its shadow only, so the screen shows in the two corners the shadow leaves.
                var s = ShadowOffset;
                var region = new Region(new Rectangle(0, 0, w - s, h - s));
                if (s > 0) region.Union(new Rectangle(s, s, w - s, h - s));
                Region?.Dispose();
                Region = region;
                if (Owner != owner) Owner = owner;
                Invalidate();
                if (!Visible) Show(owner);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var s = ShadowOffset;
                g.Clear(Color.Black);
                using (var b = new SolidBrush(Theme.Text)) g.FillRectangle(b, 0, 0, Width - s, Height - s);
                TextRenderer.DrawText(g, Text, Theme.Body(8.75f), new Rectangle(Pad, Pad - Theme.S(1), Width - s - Pad * 2, Height - s - Pad * 2 + Theme.S(2)),
                                      Color.FromArgb(0x0d, 0x0f, 0x10), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
        }
    }

    /// <summary>The "i" on its own, for a row made of other parts (a label and a choice).</summary>
    internal sealed class HelpIcon : Control, IMeasure, IMeasureWidth
    {
        private bool _hot;

        public HelpIcon(string help)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Help = help;
            Cursor = Cursors.Help;
            Size = new Size(HelpTip.Size + Theme.S(4), HelpTip.Size + Theme.S(4));
            AccessibleName = help;
        }

        public string Help { get; set; }

        public int PreferredWidth => HelpTip.Size + Theme.S(4);

        public int HeightFor(int width) => HelpTip.Size + Theme.S(4);

        private Rectangle Icon => new Rectangle((Width - HelpTip.Size) / 2, (Height - HelpTip.Size) / 2, HelpTip.Size, HelpTip.Size);

        protected override void OnMouseEnter(EventArgs e)
        {
            _hot = true;
            Invalidate();
            HelpTip.Show(this, Icon, Help);
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hot = false;
            Invalidate();
            HelpTip.Hide(this);
            base.OnMouseLeave(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            if (!Visible) HelpTip.Hide(this);
            base.OnVisibleChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillRectangle(b, ClientRectangle);
            HelpTip.Draw(g, Icon, _hot);
        }
    }

    /// <summary>
    /// The "i" built into a row: it sits after the row's label and opens the note while the mouse is on it.
    /// The row asks <see cref="Over"/> so a click on the "i" does not change the setting.
    /// </summary>
    internal sealed class HelpSpot
    {
        private readonly Control _row;
        private bool _hot;

        public HelpSpot(Control row)
        {
            _row = row;
            row.MouseMove += (s, e) => Track(e.Location);
            row.MouseLeave += (s, e) => Track(new Point(-1, -1));
            row.VisibleChanged += (s, e) =>
            {
                if (!row.Visible) Track(new Point(-1, -1));
            };
        }

        public string Text { get; set; } = "";

        /// <summary>Where the "i" is drawn now (empty when the row has no help).</summary>
        public Rectangle Bounds { get; private set; }

        public bool Over(Point p) => Text.Length > 0 && Bounds.Contains(p);

        /// <summary>Draws the "i" with its left edge at x, centred on the line from top to bottom.</summary>
        public void Paint(Graphics g, int x, int top, int height)
        {
            if (Text.Length == 0)
            {
                Bounds = Rectangle.Empty;
                return;
            }
            Bounds = new Rectangle(x, top + (height - HelpTip.Size) / 2, HelpTip.Size, HelpTip.Size);
            HelpTip.Draw(g, Bounds, _hot);
        }

        private void Track(Point p)
        {
            var hot = Over(p);
            if (hot == _hot) return;
            _hot = hot;
            _row.Cursor = hot ? Cursors.Help : (_row is EditorRow || _row is Toggle ? Cursors.Hand : Cursors.Default);
            _row.Invalidate(Bounds);
            if (hot) HelpTip.Show(_row, Bounds, Text);
            else HelpTip.Hide(_row);
        }
    }
}
