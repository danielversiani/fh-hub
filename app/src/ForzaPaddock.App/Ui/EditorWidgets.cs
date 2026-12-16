using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>A scrolling column of controls (the editor's panes): a Stack inside a panel that scrolls.</summary>
    internal class ScrollStack : Panel
    {
        public ScrollStack()
        {
            BackColor = Theme.Surface;
            Controls.Add(Content);
            AutoScroll = true;
            Theme.DarkScroll(this);
        }

        // Made before the constructor runs: turning AutoScroll on lays the panel out.
        public Stack Content { get; } = new Stack { Gap = Theme.S(4) };

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            Content.BackColor = BackColor;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            var width = ClientSize.Width;
            var height = Content.HeightFor(width);
            Content.SetBounds(0, AutoScrollPosition.Y, width, height);
            AutoScrollMinSize = new Size(0, height);
            base.OnLayout(levent);
        }
    }

    /// <summary>The app's dark look for drop-down menus (the choices of a <see cref="Choice"/>, the tray menu).</summary>
    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new Colours())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Faint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = new Rectangle(e.ImageRectangle.X, e.Item.ContentRectangle.Y, e.ImageRectangle.Width, e.Item.ContentRectangle.Height);
            TextRenderer.DrawText(e.Graphics, Theme.Glyph.Check, Theme.Icon(9f), r, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private sealed class Colours : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Surface2;
            public override Color ImageMarginGradientBegin => Theme.Surface2;
            public override Color ImageMarginGradientMiddle => Theme.Surface2;
            public override Color ImageMarginGradientEnd => Theme.Surface2;
            public override Color MenuBorder => Theme.BorderStrong;
            public override Color MenuItemBorder => Theme.Raised;
            public override Color MenuItemSelected => Theme.Raised;
            public override Color MenuItemSelectedGradientBegin => Theme.Raised;
            public override Color MenuItemSelectedGradientEnd => Theme.Raised;
            public override Color MenuItemPressedGradientBegin => Theme.Raised;
            public override Color MenuItemPressedGradientEnd => Theme.Raised;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Border;
            public override Color CheckBackground => Theme.Surface2;
            public override Color CheckSelectedBackground => Theme.Raised;
            public override Color CheckPressedBackground => Theme.Raised;
        }
    }

    /// <summary>Base of the editor's rows: a label on the left, painted on the colour behind.</summary>
    internal abstract class EditorRow : Control, IMeasure, IRuled
    {
        private readonly HelpSpot _help;

        public bool Ruled => true;

        protected EditorRow(string label)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = label;
            Font = Theme.Body(9f);
            _help = new HelpSpot(this);
        }

        /// <summary>What the setting does, in the note of the "i" after the label ("" = no "i").</summary>
        public string Help
        {
            get => _help.Text;
            set
            {
                _help.Text = value ?? "";
                Invalidate();
            }
        }

        /// <summary>The mouse is on the "i": a click there only reads the note.</summary>
        protected bool OverHelp(Point p) => _help.Over(p);

        protected bool MouseOnHelp => _help.Over(PointToClient(MousePosition));

        /// <summary>Draws the "i" right after a label drawn from x over the given width.</summary>
        protected void PaintHelpAfter(Graphics g, string label, int x, int room) => PaintHelpAfter(g, label, x, room, 0, Height);

        /// <summary>The same for a label on a line of its own (<paramref name="top"/>, <paramref name="height"/>): the "i" centred on that line.</summary>
        protected void PaintHelpAfter(Graphics g, string label, int x, int room, int top, int height)
        {
            if (Help.Length == 0) return;
            var w = Math.Min(Math.Max(0, room - HelpTip.Size - Theme.S(6)), TextRenderer.MeasureText(g, label, Font, Size.Empty, TextFormatFlags.NoPadding).Width);
            _help.Paint(g, x + w + Theme.S(6), top, height);
        }

        /// <summary>The room the label has, less the "i".</summary>
        protected int LabelRoom(int room) => Help.Length == 0 ? room : Math.Max(0, room - HelpTip.Size - Theme.S(6));

        /// <summary>Where the editing part starts, as a share of the width.</summary>
        public float LabelShare { get; set; } = 0.46f;

        protected int EditorLeft => (int)(Width * LabelShare);

        public abstract int HeightFor(int width);

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected void PaintLabel(Graphics g, int width)
        {
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var room = width - Theme.S(6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, LabelRoom(room), Height), Enabled ? Theme.Text : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, 0, room);
        }
    }

    /// <summary>A number on a track: drag or click to set it, the wheel to nudge it.</summary>
    internal sealed class SliderRow : EditorRow
    {
        private readonly float _min;
        private readonly float _max;
        private readonly float _step;
        private readonly Func<float, string> _format;
        private float _value;
        private bool _dragging;

        public SliderRow(string label, float min, float max, float step = 1f, Func<float, string>? format = null) : base(label)
        {
            _min = min;
            _max = max;
            _step = step;
            _format = format ?? (v => v.ToString("0", T.Culture));
            _value = min;
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        /// <summary>A short text after the value (for example the light's reading now).</summary>
        public string Note { get; set; } = "";

        public float Value
        {
            get => _value;
            set => Set(value, raise: true);
        }

        public void SetQuietly(float value) => Set(value, raise: false);

        private void Set(float value, bool raise)
        {
            value = Math.Max(_min, Math.Min(_max, (float)Math.Round(value / _step) * _step));
            if (Math.Abs(value - _value) < _step / 1000f) return;
            _value = value;
            Invalidate();
            if (raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        public override int HeightFor(int width) => Theme.S(30);

        private Rectangle Track => new Rectangle(EditorLeft, 0, Width - EditorLeft - Theme.S(52), Height);

        private void SetFrom(int x)
        {
            var t = Track;
            if (t.Width <= 0) return;
            Value = _min + (_max - _min) * Math.Max(0f, Math.Min(1f, (x - t.Left) / (float)t.Width));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left || OverHelp(e.Location)) return;
            _dragging = true;
            Capture = true;
            SetFrom(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) SetFrom(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
            Capture = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // The wheel scrolls the pane, as everywhere else; Shift with the wheel nudges the value.
            if (Enabled && (ModifierKeys & Keys.Shift) != 0) Value += Math.Sign(e.Delta) * _step;
            else base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var t = Track;
            var y = Height / 2f;
            var share = (_value - _min) / Math.Max(0.0001f, _max - _min);
            Theme.Fill(g, new RectangleF(t.Left, y - Theme.Sf(2), t.Width, Theme.Sf(4)), Theme.Sf(1), Theme.Raised);
            if (Enabled) Theme.FillAccent(g, new RectangleF(t.Left, y - Theme.Sf(2), t.Width * share, Theme.Sf(4)), Theme.Sf(1));
            else Theme.Fill(g, new RectangleF(t.Left, y - Theme.Sf(2), t.Width * share, Theme.Sf(4)), Theme.Sf(1), Theme.Faint);
            var knob = new RectangleF(t.Left + t.Width * share - Theme.Sf(6), y - Theme.Sf(8), Theme.Sf(12), Theme.Sf(16));
            Theme.Fill(g, knob, Theme.Corner, Enabled ? Theme.Accent : Theme.Faint, Theme.OnAccent);
            // The note (a reading now) goes at the end of the label's space, the value after the track.
            if (Note.Length > 0)
                TextRenderer.DrawText(g, Note, Theme.Body(8.5f), new Rectangle(0, 0, EditorLeft - Theme.S(12), Height), Theme.Faint,
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            var text = _format(_value);
            TextRenderer.DrawText(g, text, Theme.Body(8.75f), new Rectangle(t.Right + Theme.S(8), 0, Width - t.Right - Theme.S(8), Height), Enabled ? Theme.Muted : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A small square box and its label: on or off.</summary>
    internal sealed class CheckRow : EditorRow
    {
        private bool _checked;

        public CheckRow(string label) : base(label)
        {
            Cursor = Cursors.Hand;
        }

        public event EventHandler? CheckedChanged;

        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(bool value)
        {
            _checked = value;
            Invalidate();
        }

        public override int HeightFor(int width) => Theme.S(28);

        protected override void OnClick(EventArgs e)
        {
            if (Enabled && !MouseOnHelp) Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var box = new RectangleF(0.5f, (Height - Theme.S(16)) / 2f, Theme.S(16), Theme.S(16));
            Theme.Fill(g, box, Theme.Corner, _checked && Enabled ? Theme.Accent : Theme.Surface2, _checked && Enabled ? Theme.Accent : Theme.BorderStrong);
            if (_checked)
                TextRenderer.DrawText(g, Theme.Glyph.Check, Theme.Icon(8f), Rectangle.Round(box), Enabled ? Theme.OnAccent : Theme.Faint,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var room = Width - Theme.S(26);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(26), 0, LabelRoom(room), Height), Enabled ? Theme.Text : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, Theme.S(26), room);
        }
    }

    /// <summary>A choice from a short list: a box with the current one that opens the list.</summary>
    internal sealed class ChoiceRow : EditorRow
    {
        private readonly List<(string value, string label)> _options = new List<(string, string)>();
        private string _value = "";
        private bool _hover;

        public ChoiceRow(string label, IEnumerable<(string value, string label)> options, string placeholder = "") : base(label)
        {
            _options.AddRange(options);
            Placeholder = placeholder;
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        /// <summary>Shown when no option is chosen (a list of actions, like the colour themes).</summary>
        public string Placeholder { get; }

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            Invalidate();
        }

        /// <summary>Another list of choices (the one chosen stays).</summary>
        public void SetOptions(IEnumerable<(string value, string label)> options)
        {
            _options.Clear();
            _options.AddRange(options);
            Invalidate();
        }

        public override int HeightFor(int width) => Theme.S(34);

        private Rectangle Box => new Rectangle(EditorLeft, Theme.S(3), Width - EditorLeft - 1, Height - Theme.S(6));

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled || MouseOnHelp) return;
            var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = true, Font = Theme.Body(9.5f) };
            foreach (var (value, label) in _options)
            {
                var item = new ToolStripMenuItem(label) { Checked = value == _value, ForeColor = Theme.Text };
                var chosen = value;
                item.Click += (s, a) => Value = chosen;
                menu.Items.Add(item);
            }
            menu.Closed += (s, a) => BeginInvoke(new Action(menu.Dispose));
            var box = Box;
            menu.MinimumSize = new Size(box.Width, 0);
            menu.Show(this, new Point(box.Left, box.Bottom + Theme.S(2)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var box = Box;
            Theme.Fill(g, new RectangleF(box.Left + 0.5f, box.Top + 0.5f, box.Width - 1f, box.Height - 1f), Theme.Corner, Theme.Surface2,
                       _hover && Enabled ? Theme.Muted : Theme.BorderStrong);
            var label = _options.Find(o => o.value == _value).label ?? Placeholder;
            TextRenderer.DrawText(g, label, Theme.Body(9f), new Rectangle(box.Left + Theme.S(10), box.Top, box.Width - Theme.S(34), box.Height),
                                  Enabled ? (_options.Exists(o => o.value == _value) ? Theme.Text : Theme.Muted) : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "", Theme.Icon(8f), new Rectangle(box.Right - Theme.S(26), box.Top, Theme.S(20), box.Height), Theme.Muted,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A colour: a swatch and its code; a click opens Windows' colour picker.</summary>
    internal sealed class ColourRow : EditorRow
    {
        private Color _colour = Color.White;

        public ColourRow(string label) : base(label)
        {
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ColourChanged;

        public Color Colour => _colour;

        public void SetQuietly(Color colour)
        {
            _colour = colour;
            Invalidate();
        }

        public override int HeightFor(int width) => Theme.S(30);

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled || MouseOnHelp) return;
            using (var dialog = new ColorDialog { Color = Color.FromArgb(255, _colour), FullOpen = true, AnyColor = true })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                // The picker has no transparency: the colour keeps the one it had.
                _colour = Color.FromArgb(_colour.A, dialog.Color);
                Invalidate();
                ColourChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var swatch = new Rectangle(EditorLeft, Theme.S(5), Theme.S(40), Height - Theme.S(10));
            // A checker under it, so a see-through colour shows as one.
            using (var dark = new SolidBrush(Color.FromArgb(0x40, 0x40, 0x40)))
            using (var light = new SolidBrush(Color.FromArgb(0x80, 0x80, 0x80)))
            {
                var cell = Math.Max(3, Theme.S(5));
                for (var y = swatch.Top; y < swatch.Bottom; y += cell)
                    for (var x = swatch.Left; x < swatch.Right; x += cell)
                        g.FillRectangle(((x - swatch.Left) / cell + (y - swatch.Top) / cell) % 2 == 0 ? dark : light, x, y, Math.Min(cell, swatch.Right - x), Math.Min(cell, swatch.Bottom - y));
            }
            using (var b = new SolidBrush(_colour)) g.FillRectangle(b, swatch);
            using (var p = new Pen(Theme.BorderStrong)) g.DrawRectangle(p, swatch);
            var code = "#" + _colour.R.ToString("X2", CultureInfo.InvariantCulture) + _colour.G.ToString("X2", CultureInfo.InvariantCulture) + _colour.B.ToString("X2", CultureInfo.InvariantCulture);
            TextRenderer.DrawText(g, code, Theme.Body(8.5f), new Rectangle(swatch.Right + Theme.S(10), 0, Width - swatch.Right - Theme.S(10), Height), Enabled ? Theme.Muted : Theme.Faint,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A section title that opens and closes the rows under it.</summary>
    internal sealed class SectionHeader : Control, IMeasure
    {
        private readonly Stack _stack;
        private readonly List<Control> _rows = new List<Control>();
        private bool _open;

        public SectionHeader(Stack stack, string title, bool open)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _stack = stack;
            _open = open;
            Text = title;
            Cursor = Cursors.Hand;
        }

        /// <summary>Raised after the section opened or closed (the pane scrolls to fit).</summary>
        public event EventHandler? Toggled;

        public bool Open => _open;

        public T Add<T>(T row) where T : Control
        {
            _stack.Add(row);
            _rows.Add(row);
            _stack.Show(row, _open);
            return row;
        }

        public int HeightFor(int width) => Theme.S(38);

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _open = !_open;
            foreach (var row in _rows) _stack.Show(row, _open);
            Invalidate();
            Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(Theme.Border)) g.DrawLine(p, 0, Theme.S(4), Width, Theme.S(4));
            TextRenderer.DrawText(g, _open ? "" : "", Theme.Icon(8f), new Rectangle(0, Theme.S(4), Theme.S(16), Height - Theme.S(4)), Theme.Accent,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Text.ToUpper(T.Culture), Theme.Eyebrow, new Rectangle(Theme.S(22), Theme.S(4), Width - Theme.S(22), Height - Theme.S(4)),
                                  _open ? Theme.Accent : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>A few options side by side, one lit (the units and the frame rate).</summary>
    internal sealed class Segmented : Control, IMeasure, IMeasureWidth
    {
        private readonly List<(string value, string label)> _options = new List<(string, string)>();
        private string _value = "";
        private int _hover = -1;

        public Segmented(IEnumerable<(string value, string label)> options)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _options.AddRange(options);
            Font = Theme.BodySemibold(9f);
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        public string Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public void SetQuietly(string value)
        {
            _value = value;
            Invalidate();
        }

        /// <summary>
        /// Every option as wide as the widest label plus room on both sides (2026-11-28: "1920 × 1080"
        /// did not fit a fixed cell and its ends were cut off).
        /// </summary>
        private int Cell
        {
            get
            {
                var widest = 0;
                foreach (var option in _options)
                    widest = Math.Max(widest, TextRenderer.MeasureText(option.label, Font, Size.Empty, TextFormatFlags.NoPadding).Width);
                return Math.Max(Theme.S(58), widest + Theme.S(22));
            }
        }

        public int PreferredWidth => Cell * _options.Count;

        public int HeightFor(int width) => Theme.S(32);

        private int IndexAt(int x) => x < 0 ? -1 : Math.Min(_options.Count - 1, x / Cell);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = IndexAt(e.X);
            if (i != _hover)
            {
                _hover = i;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var i = IndexAt(e.X);
            if (i >= 0) Value = _options[i].value;
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            var all = new RectangleF(0.5f, 0.5f, Cell * _options.Count - 1f, Height - 1f);
            Theme.Fill(g, all, Theme.Corner, Theme.Surface2, Theme.BorderStrong);
            for (var i = 0; i < _options.Count; i++)
            {
                var r = new Rectangle(i * Cell, 0, Cell, Height);
                var on = _options[i].value == _value;
                if (on) Theme.FillAccent(g, new RectangleF(r.Left + 2.5f, r.Top + 2.5f, r.Width - 5f, r.Height - 5f), Theme.Corner);
                else if (i == _hover) Theme.Fill(g, new RectangleF(r.Left + 2.5f, r.Top + 2.5f, r.Width - 5f, r.Height - 5f), Theme.Corner, Theme.Raised);
                TextRenderer.DrawText(g, _options[i].label, Font, r, on ? Theme.OnAccent : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
