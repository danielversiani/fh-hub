using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// One effect on the vibration page (ADR-0043): a line with a small controller that shows where it is felt, its name, its
    /// intensity and its switch; a click opens its settings under it, one effect at a time.
    /// </summary>
    internal abstract class FeelRow : Stack
    {
        protected readonly FeelPage Owner;
        /// <summary>The settings under the line.</summary>
        protected readonly Stack Details;
        private readonly HashSet<Control> _always = new HashSet<Control>();

        protected FeelRow(FeelPage owner, string name, string sub, string help)
        {
            Owner = owner;
            Gap = 0;
            Ruled = true;
            Head = Add(new FeelHead(name, sub, help));
            Details = Add(new Stack { Gap = Theme.S(6), Padding = new Padding(Theme.S(42), 0, 0, Theme.S(16)) });
            Show(Details, false);
            Head.Pressed += () => Owner.Toggle(this);
            Head.Switched += on => Changed(() => On = on);
        }

        public FeelHead Head { get; }

        public bool IsOpen => Head.Open;

        /// <summary>The effect is on.</summary>
        public abstract bool On { get; set; }

        /// <summary>The parts of the controller it is felt on, with the choices now.</summary>
        public abstract XboxMotors Where { get; }

        /// <summary>The effect as the player would name it, with what sets it apart ("Roda travando no freio").</summary>
        public string FullName => Head.Sub.Length == 0 ? Head.Text : Head.Text + " " + Head.Sub;

        public void SetOpen(bool open)
        {
            if (Head.Open == open) return;
            Head.Open = open;
            Show(Details, open);
            Sizing.Relayout(this);
        }

        /// <summary>The line and the settings from the feel again (a preset put its values in).</summary>
        public void Load()
        {
            FillRows();
            Head.Set(On, Where, Intensity);
            foreach (Control row in Details.Controls) row.Enabled = On || _always.Contains(row);
            // An effect that is off has nothing to try.
            foreach (var button in _tries) button.Enabled = On;
        }

        protected abstract string Intensity { get; }

        /// <summary>Puts the feel's numbers in the settings' rows, without raising their events.</summary>
        protected abstract void FillRows();

        /// <summary>The effect back to how it came.</summary>
        public abstract void Reset();

        protected void Changed(Action change)
        {
            change();
            Owner.Changed(this);
        }

        protected static string Percent(float v) => v.ToString("0", T.Culture) + "%";

        /// <summary>"Onde sentir": the places as pills beside their label.</summary>
        protected Segmented Places(IEnumerable<(string value, string label)> places, string help)
        {
            var row = Details.Add(new Row { Gap = Theme.S(8), Wrap = true, GroupGap = Theme.S(6), Ruled = true });
            row.Add(new TextBlock(T.Get("pad.cue.place"), Theme.Body(9f)) { SingleLine = true });
            row.Add(new HelpIcon(help));
            row.Group();
            return row.Add(new Segmented(places) { AccessibleName = T.Get("pad.cue.place") });
        }

        /// <summary>"Ajuste fino": the numbers few players need, closed.</summary>
        protected SectionHeader Fine()
        {
            var fine = Details.Add(new SectionHeader(Details, T.Get("feel.fine"), open: false));
            fine.Toggled += (s, e) => Sizing.Relayout(Details);
            _always.Add(fine);
            return fine;
        }

        /// <summary>The last line: the buttons that try the effect and the one that puts it back to how it came.</summary>
        protected void Buttons(params (string label, Action test)[] tests)
        {
            var tries = tests.Select(t => new PillButton(t.label, PillKind.Primary, Theme.Glyph.Play, (s, e) => t.test())).ToList();
            var row = Details.Add(new Row { Gap = Theme.S(8), Wrap = true });
            foreach (var button in tries)
            {
                row.Group();
                row.Add(button);
            }
            row.Group();
            row.Add(new PillButton(T.Get("pad.live.defaults"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => Changed(Reset)));
            _always.Add(row);
            _tries.AddRange(tries);
        }

        private readonly List<PillButton> _tries = new List<PillButton>();
    }

    /// <summary>An effect's line: where it is felt, its name, its intensity and its switch. Enter opens it; Space turns it on or off.</summary>
    internal sealed class FeelHead : Control, IMeasure
    {
        private readonly HelpSpot _help;
        private bool _open, _dim, _on, _hover;
        private XboxMotors _where = XboxMotors.Off;
        private string _value = "";

        public FeelHead(string name, string sub, string help)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Text = name;
            Sub = sub;
            _help = new HelpSpot(this) { Text = help };
            AccessibleRole = AccessibleRole.OutlineButton;
            AccessibleName = sub.Length == 0 ? name : name + " " + sub;
            AccessibleDescription = help;
            Cursor = Cursors.Hand;
        }

        public string Sub { get; }

        public string Help => _help.Text;

        /// <summary>A click on the line, or Enter.</summary>
        public event Action? Pressed;

        /// <summary>The switch was turned.</summary>
        public event Action<bool>? Switched;

        public bool Open
        {
            get => _open;
            set
            {
                _open = value;
                Invalidate();
            }
        }

        /// <summary>Another part of the controller was picked: this effect is not felt there.</summary>
        public bool Dim
        {
            get => _dim;
            set
            {
                if (_dim == value) return;
                _dim = value;
                Invalidate();
            }
        }

        public void Set(bool on, XboxMotors where, string value)
        {
            if (_on == on && _where.Equals(where) && _value == value) return;
            _on = on;
            _where = where;
            _value = value;
            Invalidate();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this,
            () => (_open ? AccessibleStates.Expanded : AccessibleStates.Collapsed) | (_on ? AccessibleStates.Checked : AccessibleStates.None),
            () => T.Get(_on ? "feel.state.on" : "feel.state.off") + ", " + _value);

        public int HeightFor(int width) => Theme.S(48);

        private int SwitchWidth => Theme.S(42);

        private Rectangle SwitchAt => new Rectangle(Width - Theme.S(26) - SwitchWidth, (Height - Theme.S(22)) / 2, SwitchWidth, Theme.S(22));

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

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_help.Over(e.Location) && Cursor != Cursors.Hand) Cursor = Cursors.Hand;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || _help.Over(e.Location)) return;
            // The switch takes the clicks round it too: a miss would open the row instead.
            var near = Rectangle.Inflate(SwitchAt, Theme.S(6), Height);
            if (near.Contains(e.Location)) Switched?.Invoke(!_on);
            else Pressed?.Invoke();
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Modifiers != Keys.None) return;
            if (e.KeyCode == Keys.Enter) Pressed?.Invoke();
            else if (e.KeyCode == Keys.Space) Switched?.Invoke(!_on);
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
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

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Color Ink(Color colour) => _dim ? Theme.Mix(BackColor, Theme.On(BackColor, colour), 0.35f) : Theme.On(BackColor, colour);
            var ink = Ink(_on ? Theme.Text : Theme.Muted);
            Mini(g, new RectangleF(0, (Height - Theme.Sf(22)) / 2f, Theme.Sf(30), Theme.Sf(22)), ink);

            var sw = SwitchAt;
            var value = Theme.Display(12f);
            var valueWidth = Math.Max(Theme.S(46), TextRenderer.MeasureText(g, "100%", value, Size.Empty, TextFormatFlags.NoPadding).Width);
            var valueAt = new Rectangle(sw.Left - Theme.S(14) - valueWidth, 0, valueWidth, Height);
            TextRenderer.DrawText(g, _value, value, valueAt, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            var x = Theme.S(42);
            var room = valueAt.Left - Theme.S(10) - x;
            var helps = _open && _help.Text.Length > 0;
            if (helps) room -= HelpTip.Size + Theme.S(8);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var font = Theme.BodySemibold(10.25f);
            var small = Theme.Body(9.25f);
            var wide = Math.Min(room, TextRenderer.MeasureText(g, Text, font, Size.Empty, TextFormatFlags.NoPadding).Width);
            var subWide = Sub.Length == 0 ? 0 : TextRenderer.MeasureText(g, Sub, small, Size.Empty, TextFormatFlags.NoPadding).Width;
            var twoLines = subWide > 0 && wide + Theme.S(6) + subWide > room;
            if (twoLines)
            {
                TextRenderer.DrawText(g, Text, font, new Rectangle(x, Theme.S(5), room, Theme.S(21)), ink, flags);
                TextRenderer.DrawText(g, Sub, small, new Rectangle(x, Theme.S(24), room, Theme.S(18)), Ink(Theme.Muted), flags);
            }
            else
            {
                TextRenderer.DrawText(g, Text, font, new Rectangle(x, 0, wide, Height), ink, flags);
                if (subWide > 0) TextRenderer.DrawText(g, Sub, small, new Rectangle(x + wide + Theme.S(6), Theme.S(1), room - wide - Theme.S(6), Height), Ink(Theme.Muted), flags);
            }
            if (!helps) _help.Gone();
            else _help.Paint(g, x + (twoLines ? wide : wide + (subWide > 0 ? subWide + Theme.S(6) : 0)) + Theme.S(8), twoLines ? Theme.S(5) : 0, twoLines ? Theme.S(21) : Height);

            Toggle.Switch(g, sw, _on, _hover, BackColor);
            TextRenderer.DrawText(g, _open ? "\uE70D" : "\uE76C", Theme.Icon(8f), new Rectangle(Width - Theme.S(16), 0, Theme.S(16), Height), Ink(_hover ? Theme.Text : Theme.Muted),
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) Theme.FocusRing(g, new RectangleF(1f, 3f, Width - 2f, Height - 6f), Theme.Corner, BackColor);
        }

        /// <summary>A small controller with the parts that vibrate filled in.</summary>
        private void Mini(Graphics g, RectangleF at, Color ink)
        {
            var state = g.Save();
            g.TranslateTransform(at.Left, at.Top);
            var k = at.Width / 30f;
            g.ScaleTransform(k, k);
            using (var body = new GraphicsPath())
            using (var pen = new Pen(Color.FromArgb(150, ink), 1.4f))
            using (var fill = new SolidBrush(ink))
            {
                body.AddLine(8f, 5f, 22f, 5f);
                body.AddBezier(22f, 5f, 26f, 5f, 29f, 18f, 27.5f, 20.5f);
                body.AddBezier(27.5f, 20.5f, 25.5f, 23f, 22f, 16.5f, 20.5f, 15.5f);
                body.AddLine(20.5f, 15.5f, 9.5f, 15.5f);
                body.AddBezier(9.5f, 15.5f, 8f, 16.5f, 4.5f, 23f, 2.5f, 20.5f);
                body.AddBezier(2.5f, 20.5f, 1f, 18f, 4f, 5f, 8f, 5f);
                body.CloseFigure();
                g.DrawPath(pen, body);
                if (_where.LeftTrigger > 0f) Theme.Fill(g, new RectangleF(6f, 0.5f, 6f, 4f), 1.5f, ink);
                if (_where.RightTrigger > 0f) Theme.Fill(g, new RectangleF(18f, 0.5f, 6f, 4f), 1.5f, ink);
                if (_where.LeftMotor > 0f) g.FillEllipse(fill, 2.2f, 11.7f, 6.6f, 6.6f);
                if (_where.RightMotor > 0f) g.FillEllipse(fill, 21.2f, 11.7f, 6.6f, 6.6f);
            }
            g.Restore(state);
        }
    }

    /// <summary>
    /// How early a slip effect warns, drawn: the tyre holding, the warning before it lets go (wider the earlier it comes) and
    /// the tyre lost. Each part says its name, so the colours are not needed to read it.
    /// </summary>
    internal sealed class WarnBand : Control, IMeasure
    {
        private float _value;

        public WarnBand()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = T.Get("feel.band");
        }

        /// <summary>The warning knocks faster and faster (the DualSense), so its bars get closer, instead of even taps.</summary>
        public bool Quickens { get; set; }

        /// <summary>The sensitivity, 0–1.</summary>
        public float Value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                _value = value;
                Invalidate();
            }
        }

        public int HeightFor(int width) => Theme.S(30);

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
            Color Shade(Color c) => Enabled ? c : Theme.Mix(BackColor, c, 0.35f);
            var r = new RectangleF(0f, Theme.S(1), Width, Height - Theme.S(2));
            var lost = r.Width * 0.25f;
            var warn = r.Width * 0.55f * _value;
            var ink = Color.FromArgb(0x14, 0x18, 0x1a);
            using (var clip = Theme.Round(r, Theme.Sf(9)))
            {
                var state = g.Save();
                g.SetClip(clip);
                using (var b = new SolidBrush(Theme.Mix(BackColor, Theme.On(BackColor, Theme.Text), 0.16f))) g.FillRectangle(b, r);
                using (var b = new SolidBrush(Shade(Color.FromArgb(0xd8, 0x34, 0x2b)))) g.FillRectangle(b, r.Right - lost, r.Top, lost, r.Height);
                if (warn > 0f)
                {
                    var from = r.Right - lost - warn;
                    using (var b = new SolidBrush(Shade(Color.FromArgb(0xf6, 0xcf, 0x6a)))) g.FillRectangle(b, from, r.Top, warn, r.Height);
                    // The taps: bars with gaps between them.
                    using (var b = new SolidBrush(Shade(Color.FromArgb(0xe7, 0xa3, 0x00))))
                        for (var x = from; x < r.Right - lost;)
                        {
                            var step = Quickens ? Theme.Sf(22) - Theme.Sf(16) * (x - from) / warn : Theme.Sf(15);
                            g.FillRectangle(b, x, r.Top, Math.Min(step * 0.6f, r.Right - lost - x), r.Height);
                            x += step;
                        }
                }
                g.Restore(state);
            }
            Word(g, T.Get("feel.band.hold"), new RectangleF(r.Left, r.Top, r.Width - lost - warn, r.Height), Theme.On(BackColor, Enabled ? Theme.Text : Theme.Faint), null);
            Word(g, T.Get("feel.band.warn"), new RectangleF(r.Right - lost - warn, r.Top, warn, r.Height), ink, Shade(Color.FromArgb(0xff, 0xf3, 0xcc)));
            Word(g, T.Get("feel.band.lost"), new RectangleF(r.Right - lost, r.Top, lost, r.Height), Color.White, null);
        }

        /// <summary>A part's name in its middle, when it fits.</summary>
        private static void Word(Graphics g, string word, RectangleF part, Color ink, Color? plate)
        {
            var font = Theme.BodySemibold(8.75f);
            var size = TextRenderer.MeasureText(g, word, font, Size.Empty, TextFormatFlags.NoPadding);
            var around = plate.HasValue ? Theme.S(14) : Theme.S(6);
            if (size.Width + around > part.Width) return;
            var at = new Rectangle((int)(part.Left + (part.Width - size.Width) / 2f), (int)(part.Top + (part.Height - size.Height) / 2f), size.Width, size.Height);
            if (plate.HasValue) Theme.Fill(g, RectangleF.Inflate(at, Theme.Sf(6), Theme.Sf(1)), Theme.Sf(5), plate.Value);
            TextRenderer.DrawText(g, word, font, at, ink, TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Something the vibration goes to: a dot, its name, how it is, and a switch when it has one.</summary>
    internal sealed class OutputLine : Control, IMeasure, IRuled
    {
        private string _state = "";
        private bool _ok, _bad, _on, _hover;

        public OutputLine(string name, bool switched)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, switched);
            Text = name;
            HasSwitch = switched;
            AccessibleRole = switched ? AccessibleRole.CheckButton : AccessibleRole.StaticText;
            if (switched) Cursor = Cursors.Hand;
        }

        public bool Ruled => true;

        private bool HasSwitch { get; }

        public event Action<bool>? Switched;

        /// <param name="ok">It is receiving (the dot is filled).</param>
        /// <param name="bad">Something is wrong with it.</param>
        public void Set(string name, string state, bool ok, bool bad, bool on = false)
        {
            if (Text == name && _state == state && _ok == ok && _bad == bad && _on == on) return;
            Text = name;
            _state = state;
            _ok = ok;
            _bad = bad;
            _on = on;
            AccessibleDescription = state;
            Invalidate();
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => _on ? AccessibleStates.Checked : AccessibleStates.None, () => _state);

        public int HeightFor(int width) => Theme.S(40);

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
            if (HasSwitch) Switched?.Invoke(!_on);
        }

        protected override bool IsInputKey(Keys keyData) => keyData == Keys.Enter || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!e.Handled && HasSwitch && Keyboard.Presses(e)) Switched?.Invoke(!_on);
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

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            var d = Theme.Sf(9);
            var dot = new RectangleF(Theme.Sf(1), (Height - d) / 2f, d, d);
            if (_ok) Theme.Fill(g, dot, d / 2f, Theme.On(BackColor, Theme.Ok));
            else Theme.Line(g, dot, d / 2f, Theme.On(BackColor, _bad ? Theme.Bad : Theme.Muted), Theme.Sf(1.6f));
            var x = Theme.S(18);
            var right = Width - (HasSwitch ? Theme.S(42) + Theme.S(10) : 0);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            var font = Theme.BodySemibold(9.5f);
            var wide = Math.Min(right - x, TextRenderer.MeasureText(g, Text, font, Size.Empty, TextFormatFlags.NoPadding).Width);
            TextRenderer.DrawText(g, Text, font, new Rectangle(x, 0, wide, Height), Theme.On(BackColor, Theme.Text), flags);
            x += wide + Theme.S(8);
            TextRenderer.DrawText(g, _state, Theme.Body(8.75f), new Rectangle(x, 0, Math.Max(0, right - x), Height), Theme.On(BackColor, _bad ? Theme.Bad : Theme.Muted), flags);
            if (!HasSwitch) return;
            var sw = new RectangleF(Width - Theme.S(42), (Height - Theme.S(22)) / 2f, Theme.S(42), Theme.S(22));
            Toggle.Switch(g, sw, _on, _hover, BackColor);
            if (Focused && ShowFocusCues) Theme.FocusRing(g, RectangleF.Inflate(sw, -1f, -1f), Theme.PillCorner, BackColor);
        }
    }
}
