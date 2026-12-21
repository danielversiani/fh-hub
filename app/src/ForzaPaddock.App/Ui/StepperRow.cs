using System;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// A number set by steps (2026-12-20, for the boxes' text size; the owner: "Um botão em cada caixa com aumentar e diminuir
    /// fonte, por exemplo"): "−", the value, "+", and a button back to the usual value, in the editor rows' look. The mouse
    /// clicks the parts; the keyboard steps with the arrows (or − and +) and goes back with Home, Delete or 0.
    /// </summary>
    internal sealed class StepperRow : EditorRow
    {
        private readonly float _min, _max, _step, _usual;
        private readonly Func<float, string> _format;
        private readonly string _reset;
        private float _value;
        private int _hover;

        /// <param name="usual">The value the reset button goes back to.</param>
        /// <param name="reset">The reset button's words.</param>
        public StepperRow(string label, float min, float max, float step, float usual, Func<float, string> format, string reset) : base(label)
        {
            _min = min;
            _max = max;
            _step = step;
            _usual = usual;
            _format = format;
            _reset = reset;
            _value = usual;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.SpinButton;
            AccessibleName = label;
        }

        protected override AccessibleObject CreateAccessibilityInstance() => new StateAccessible(this, () => AccessibleStates.None, () => _format(_value));

        public event EventHandler? ValueChanged;

        public float Value
        {
            get => _value;
            set => Set(value, raise: true);
        }

        public void SetQuietly(float value) => Set(value, raise: false);

        private void Set(float value, bool raise)
        {
            value = Math.Max(_min, Math.Min(_max, (float)Math.Round(Math.Round(value / _step) * _step, 3)));
            if (Math.Abs(value - _value) < _step / 1000f) return;
            _value = value;
            Invalidate();
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            if (raise) ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        public override int HeightFor(int width) => Theme.S(34);

        // The parts, left to right after the label: "−", the value, "+", then the reset button.
        private Rectangle Minus => new Rectangle(EditorLeft, Theme.S(4), Theme.S(30), Height - Theme.S(8));
        private Rectangle Shown => new Rectangle(Minus.Right + Theme.S(4), Minus.Top, Theme.S(58), Minus.Height);
        private Rectangle Plus => new Rectangle(Shown.Right + Theme.S(4), Minus.Top, Theme.S(30), Minus.Height);
        private Rectangle Reset => new Rectangle(Plus.Right + Theme.S(10), Minus.Top, Math.Max(0, Width - Plus.Right - Theme.S(11)), Minus.Height);

        /// <summary>The part under a point: −1 (minus), 1 (plus), 2 (reset), 0 (none).</summary>
        private int PartAt(Point p) => Minus.Contains(p) ? -1 : Plus.Contains(p) ? 1 : Reset.Contains(p) && Reset.Width > 0 ? 2 : 0;

        private void Act(int part)
        {
            if (!Enabled) return;
            if (part == -1) Value = _value - _step;
            else if (part == 1) Value = _value + _step;
            else if (part == 2) Value = _usual;
        }

        protected override bool IsInputKey(Keys keyData) => Keyboard.IsArrow(keyData) || base.IsInputKey(keyData);

        // The arrows (and − and +) step; Home, Delete and 0 go back to the usual value.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || !Enabled || e.Modifiers != Keys.None) return;
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: case Keys.Subtract: case Keys.OemMinus: Act(-1); break;
                case Keys.Right: case Keys.Up: case Keys.Add: case Keys.Oemplus: Act(1); break;
                case Keys.Home: case Keys.Delete: case Keys.D0: case Keys.NumPad0: Act(2); break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || OverHelp(e.Location)) return;
            Focus();
            Act(PartAt(e.Location));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var part = PartAt(e.Location);
            if (part == _hover) return;
            _hover = part;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            PaintLabel(g, EditorLeft);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            void Key(Rectangle r, string text, int part, bool can)
            {
                var on = Enabled && can;
                var box = new RectangleF(r.Left + 0.5f, r.Top + 0.5f, r.Width - 1f, r.Height - 1f);
                Theme.Fill(g, box, Theme.PillCorner, Theme.Well, on && _hover == part ? Theme.Muted : Theme.BorderStrong);
                TextRenderer.DrawText(g, text, Theme.BodySemibold(10f), r, on ? Theme.Text : Theme.Faint, flags);
            }
            Key(Minus, "\u2212", -1, _value > _min + _step / 1000f);
            TextRenderer.DrawText(g, _format(_value), Theme.BodySemibold(9.5f), Shown, InkOf(Theme.Text), flags);
            Key(Plus, "+", 1, _value < _max - _step / 1000f);
            if (Reset.Width > Theme.S(24))
            {
                var away = Math.Abs(_value - _usual) > _step / 1000f;
                TextRenderer.DrawText(g, _reset, Theme.Body(8.75f), Reset, Enabled && away ? (_hover == 2 ? Theme.Text : Theme.TextSoft) : Theme.Faint,
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
            if (ShowsFocus)
            {
                var ring = Rectangle.Union(Minus, Plus);
                Theme.FocusRing(g, RectangleF.Inflate(ring, Theme.Sf(2), Theme.Sf(2)), Theme.PillCorner, BackColor);
            }
        }
    }
}
