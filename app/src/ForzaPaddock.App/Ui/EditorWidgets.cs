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
            _ = new SlimScroll(this, Content);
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

        /// <summary>Round corners on the list that opens (Windows 11 draws them).</summary>
        protected override void Initialize(ToolStrip toolStrip)
        {
            base.Initialize(toolStrip);
            if (!(toolStrip is ToolStripDropDown list)) return;
            if (list.IsHandleCreated) Theme.RoundWindow(list.Handle);
            else list.HandleCreated += (s, e) => Theme.RoundWindow(list.Handle);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Faint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = new Rectangle(e.ImageRectangle.X, e.Item.ContentRectangle.Y, e.ImageRectangle.Width, e.Item.ContentRectangle.Height);
            TextRenderer.DrawText(e.Graphics, Theme.Glyph.Check, Theme.Icon(9f), r, Theme.AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private sealed class Colours : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.Surface2;
            public override Color ImageMarginGradientBegin => Theme.Surface2;
            public override Color ImageMarginGradientMiddle => Theme.Surface2;
            public override Color ImageMarginGradientEnd => Theme.Surface2;
            public override Color MenuBorder => Theme.Border;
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
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Text = label;
            Font = Theme.Body(9f);
            _help = new HelpSpot(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        /// <summary>The keyboard is on this row, and Windows shows where it is (after a Tab, not after a click).</summary>
        protected bool ShowsFocus => Focused && ShowFocusCues;

        /// <summary>Space or Enter on the row: what a click on it does (nothing by default).</summary>
        protected virtual void Press()
        {
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && Enabled && Keyboard.Presses(e)) Press();
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

        /// <summary>The box a choice is made in: a black pill with a hairline, lit by the mouse or the keyboard.</summary>
        protected void PaintBox(Graphics g, Rectangle box, bool hover)
        {
            var r = new RectangleF(box.Left + 0.5f, box.Top + 0.5f, box.Width - 1f, box.Height - 1f);
            Theme.Fill(g, r, Theme.PillCorner, Theme.Well, ShowsFocus ? Theme.AccentText : hover && Enabled ? Theme.Muted : Theme.BorderStrong);
            TextRenderer.DrawText(g, "\uE70D", Theme.Icon(8f), new Rectangle(box.Right - Theme.S(28), box.Top, Theme.S(20), box.Height), Theme.Muted,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
        }

        /// <summary>A text's colour on the row: greyed while the row is off.</summary>
        protected Color InkOf(Color colour) => Theme.On(BackColor, Enabled ? colour : Theme.Faint);

        /// <summary>What the setting does, in the note of the "i" after the label ("" = no "i").</summary>
        public string Help
        {
            get => _help.Text;
            set
            {
                _help.Text = value ?? "";
                AccessibleDescription = _help.Text;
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
            var room = width - Theme.S(6);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, LabelRoom(room), Height), InkOf(Theme.Text),
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            PaintHelpAfter(g, Text, 0, room);
        }
    }

    /// <summary>A number on a track: drag or click to set it, the wheel to nudge it.</summary>
    internal sealed class SliderRow : EditorRow
    {
        private readonly float _min;
        private float _max;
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
            AccessibleRole = AccessibleRole.Slider;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.None, () => _format(_value));

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        // The arrows move a step, Page Up and Page Down ten, Home and End go to the ends.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || !Enabled || e.Modifiers != Keys.None) return;
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Value -= _step; break;
                case Keys.Right: case Keys.Up: Value += _step; break;
                case Keys.PageDown: Value -= _step * 10; break;
                case Keys.PageUp: Value += _step * 10; break;
                case Keys.Home: Value = _min; break;
                case Keys.End: Value = _max; break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        public event EventHandler? ValueChanged;

        /// <summary>A short text after the value (for example the light's reading now); drawn again only when it is another.</summary>
        public string Note
        {
            get => _note;
            set
            {
                if (_note == value) return;
                _note = value;
                Invalidate();
            }
        }

        private string _note = "";

        public float Value
        {
            get => _value;
            set => Set(value, raise: true);
        }

        public void SetQuietly(float value) => Set(value, raise: false);

        /// <summary>Another end for the track (what the layout can draw); the value is the caller's to set again, quietly.</summary>
        public void SetMax(float max)
        {
            if (_max == max) return;
            _max = max;
            Invalidate();
        }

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
            // The demo's dots, lit up to a round knob with a gap of the card around it.
            Theme.DotTrack(g, new RectangleF(t.Left, y - Theme.Sf(5), t.Width, Theme.Sf(10)), share, Enabled ? (Color?)null : Theme.Faint);
            var d = Theme.Sf(16);
            var knob = new RectangleF(t.Left + (t.Width - d) * share, y - d / 2f, d, d);
            using (var gap = new SolidBrush(BackColor)) g.FillEllipse(gap, RectangleF.Inflate(knob, Theme.Sf(3), Theme.Sf(3)));
            if (ShowsFocus) Theme.FocusRing(g, RectangleF.Inflate(knob, Theme.Sf(2), Theme.Sf(2)), d, BackColor);
            if (Enabled) Theme.FillAccent(g, RectangleF.Inflate(knob, -Theme.Sf(1), -Theme.Sf(1)), d / 2f);
            else Theme.Fill(g, RectangleF.Inflate(knob, -Theme.Sf(1), -Theme.Sf(1)), d / 2f, Theme.Unlit);
            // The note (a reading now) goes at the end of the label's space, the value after the track.
            if (Note.Length > 0)
                TextRenderer.DrawText(g, Note, Theme.Body(8.5f), new Rectangle(0, 0, EditorLeft - Theme.S(12), Height), Theme.On(BackColor, Theme.Faint),
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            var text = _format(_value);
            TextRenderer.DrawText(g, text, Theme.Body(8.75f), new Rectangle(t.Right + Theme.S(8), 0, Width - t.Right - Theme.S(8), Height), InkOf(Theme.TextSoft),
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
            AccessibleRole = AccessibleRole.CheckButton;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => _checked ? AccessibleStates.Checked : AccessibleStates.None);

        protected override void Press() => Checked = !Checked;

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
            var box = new RectangleF(1f, (Height - Theme.S(16)) / 2f, Theme.S(16), Theme.S(16));
            if (_checked && Enabled) Theme.FillAccent(g, box, Theme.Corner);
            else Theme.Fill(g, box, Theme.Corner, Theme.Well, ShowsFocus ? Theme.AccentText : Theme.BorderStrong);
            if (ShowsFocus && _checked) Theme.Line(g, RectangleF.Inflate(box, Theme.Sf(1), Theme.Sf(1)), Theme.Corner, Theme.On(BackColor, Theme.Text), 1.5f);
            if (_checked)
                TextRenderer.DrawText(g, Theme.Glyph.Check, Theme.Icon(8f), Rectangle.Round(box), Enabled ? Theme.OnAccent : Theme.Faint,
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            var room = Width - Theme.S(26);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(26), 0, LabelRoom(room), Height), InkOf(Theme.Text),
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
            AccessibleRole = AccessibleRole.ComboBox;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.HasPopup, () => _options.Find(o => o.value == _value).label ?? Placeholder);

        protected override void Press() => Open();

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
            if (Enabled && !MouseOnHelp) Open();
        }

        private void Open()
        {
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
            PaintBox(g, box, _hover);
            var label = _options.Find(o => o.value == _value).label ?? Placeholder;
            TextRenderer.DrawText(g, label, Theme.Body(9f), new Rectangle(box.Left + Theme.S(13), box.Top, box.Width - Theme.S(42), box.Height),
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
            AccessibleRole = AccessibleRole.PushButton;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.HasPopup, () => Code);

        protected override void Press() => Pick();

        private string Code => "#" + (_colour.ToArgb() & 0xffffff).ToString("X6", CultureInfo.InvariantCulture);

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
            if (Enabled && !MouseOnHelp) Pick();
        }

        private void Pick()
        {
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
            var round = new RectangleF(swatch.Left + 0.5f, swatch.Top + 0.5f, swatch.Width - 1f, swatch.Height - 1f);
            // A checker under a see-through colour, so it shows as one.
            if (_colour.A < 255)
                using (var path = Theme.Round(round, Theme.PillCorner))
                using (var checks = new System.Drawing.Drawing2D.HatchBrush(System.Drawing.Drawing2D.HatchStyle.LargeCheckerBoard, Color.FromArgb(0x80, 0x80, 0x80), Color.FromArgb(0x40, 0x40, 0x40)))
                    g.FillPath(checks, path);
            Theme.Fill(g, round, Theme.PillCorner, _colour, ShowsFocus ? Theme.AccentText : Theme.BorderStrong);
            TextRenderer.DrawText(g, Code, Theme.Mono(8.5f, bold: false), new Rectangle(swatch.Right + Theme.S(10), 0, Width - swatch.Right - Theme.S(10), Height), InkOf(Theme.TextSoft),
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
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.OutlineButton;
            _stack = stack;
            _open = open;
            Text = title;
            Cursor = Cursors.Hand;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => _open ? AccessibleStates.Expanded : AccessibleStates.Collapsed);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && Keyboard.Presses(e)) SetOpen(!_open);
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        /// <summary>Without the line over it (a card with only this section).</summary>
        public bool Bare { get; set; }

        /// <summary>Raised after the section opened or closed (the pane scrolls to fit).</summary>
        public event EventHandler? Toggled;

        public bool Open => _open;

        /// <summary>The rows under this title (the settings search maps each row to its section).</summary>
        public IReadOnlyList<Control> Rows => _rows;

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
            SetOpen(!_open);
        }

        /// <summary>Opens or closes the section as a click does (the settings search opens one to show a row in it).</summary>
        public void SetOpen(bool open)
        {
            if (_open == open) return;
            _open = open;
            foreach (var row in _rows) _stack.Show(row, _open);
            Invalidate();
            Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (!Bare)
                using (var p = new Pen(Theme.HairlineOn(BackColor))) g.DrawLine(p, 0, Theme.S(4), Width, Theme.S(4));
            TextRenderer.DrawText(g, _open ? "" : "", Theme.Icon(8f), new Rectangle(0, Theme.S(4), Theme.S(16), Height - Theme.S(4)), Theme.On(BackColor, Theme.Accent),
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            Track.Fit(g, Text.ToUpper(T.Culture), new Rectangle(Theme.S(22), Theme.S(4), Width - Theme.S(22), Height - Theme.S(4)),
                      Theme.On(BackColor, _open ? Theme.Text : Theme.Muted), TextFormatFlags.Left);
            if (Focused && ShowFocusCues)
            {
                Theme.Smooth(g);
                Theme.FocusRing(g, new RectangleF(1f, Theme.S(4) + 3f, Width - 2f, Height - Theme.S(4) - 5f), Theme.Corner, BackColor);
            }
        }
    }

    /// <summary>
    /// A few options side by side as pills, one of them solid (the demo of 2026-12-19: "Pontos / Contínuo"): the units, the
    /// frame rate, which speedometer. The arrows move the choice with the keyboard.
    /// </summary>
    internal sealed class Segmented : Control, IMeasure, IMeasureWidth, ISqueeze
    {
        private readonly List<(string value, string label)> _options = new List<(string, string)>();
        private string _value = "";
        private int _hover = -1;

        public Segmented(IEnumerable<(string value, string label)> options)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.RadioButton;
            _options.AddRange(options);
            Cursor = Cursors.Hand;
        }

        public event EventHandler? ValueChanged;

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.None, () => _options.Find(o => o.value == _value).label);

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
            if (_value == value) return;
            _value = value;
            Invalidate();
        }

        private static int Gap => Theme.S(6);

        private static int Pad => Theme.S(24);

        private string Shown(int i) => _options[i].label;

        private int WidthOf(int i, bool tight) => Math.Max(Theme.S(40), (tight ? Track.NameTightest(Shown(i)) + Theme.S(14) : Track.NameWidth(Shown(i)) + Pad));

        private int Total(bool tight)
        {
            var w = Gap * Math.Max(0, _options.Count - 1);
            for (var i = 0; i < _options.Count; i++) w += WidthOf(i, tight);
            return w;
        }

        public int PreferredWidth => Total(false);

        public int TightestWidth => Total(true);

        public int HeightFor(int width) => Theme.S(32);

        /// <summary>Where each pill is: as wide as its text, all a little narrower when the row has no room for them.</summary>
        private Rectangle RectOf(int at)
        {
            var natural = PreferredWidth;
            var share = natural > Width && natural > 0 ? Math.Max(0f, (natural - Width) / (float)Math.Max(1, natural - TightestWidth)) : 0f;
            var x = 0;
            for (var i = 0; ; i++)
            {
                var w = WidthOf(i, false);
                if (share > 0) w -= (int)Math.Ceiling((w - WidthOf(i, true)) * Math.Min(1f, share));
                if (i == at) return new Rectangle(x, Theme.S(1), w, Height - Theme.S(2));
                x += w + Gap;
            }
        }

        private int IndexAt(int x)
        {
            for (var i = 0; i < _options.Count; i++)
            {
                var r = RectOf(i);
                if (x >= r.Left - Gap / 2 && x < r.Right + Gap / 2) return i;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var i = IndexAt(e.X);
            if (i != _hover)
            {
                _hover = i;
                Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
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

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled || _options.Count == 0) return;
            var way = Keyboard.Arrow(e);
            if (way != 0) Value = _options[Math.Max(0, Math.Min(_options.Count - 1, _options.FindIndex(o => o.value == _value) + way))].value;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            for (var i = 0; i < _options.Count; i++)
            {
                var on = _options[i].value == _value;
                Choice(g, RectOf(i), Shown(i), on, i == _hover && Enabled, Enabled, BackColor);
                if (on && Focused && ShowFocusCues)
                    Theme.Line(g, RectangleF.Inflate(RectOf(i), -Theme.Sf(3.5f), -Theme.Sf(3.5f)), Theme.PillCorner, Theme.OnPillOn(BackColor), 1.5f);
            }
        }

        /// <summary>One pill of a choice: solid and light when chosen, else an outline with a muted text.</summary>
        public static void Choice(Graphics g, Rectangle r, string text, bool on, bool hover, bool enabled, Color back)
        {
            var box = new RectangleF(r.Left + 0.5f, r.Top + 0.5f, r.Width - 1f, r.Height - 1f);
            if (on) Theme.Fill(g, box, Theme.PillCorner, enabled ? Theme.PillOn(back) : Theme.Mix(back, Theme.PillOn(back), 0.45f));
            else
            {
                if (hover) Theme.Fill(g, box, Theme.PillCorner, Theme.SoftOn(back));
                Theme.Line(g, box, Theme.PillCorner, Theme.LineOn(back));
            }
            var ink = on ? Theme.OnPillOn(back) : Theme.On(back, hover ? Theme.Text : enabled ? Theme.Muted : Theme.Faint);
            Track.Name(g, text, new Rectangle(r.Left + Theme.S(6), r.Top, r.Width - Theme.S(12), r.Height), ink, TextFormatFlags.HorizontalCenter);
        }
    }
}
