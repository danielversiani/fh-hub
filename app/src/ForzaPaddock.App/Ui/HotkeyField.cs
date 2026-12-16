using System;
using System.Drawing;
using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Where the player sets a key combination: click, then press the keys. Esc cancels, Backspace or
    /// Delete clears it (only Backspace when the field takes Delete as a key, <see cref="AllowBare"/>).
    /// </summary>
    internal sealed class HotkeyField : Control, IMeasure, IMeasureWidth
    {
        private bool _waiting;
        private string _value = "";

        /// <summary>
        /// The field waiting for keys now, if any. The app lets go of its own keys meanwhile (MainForm.ApplyHotkey), so
        /// a key it holds reaches the field instead of setting off what it does (the record key, a preset's key).
        /// </summary>
        public static HotkeyField? Capturing { get; private set; }

        /// <summary>Raised when a field starts or stops waiting for keys.</summary>
        public static event Action? CapturingChanged;

        /// <summary>
        /// Also a key alone from <see cref="Hotkey.Bare"/> (Delete, Insert, the numeric keypad…): the preset keys
        /// (2026-12-14). Delete is then a key, and only Backspace clears the field.
        /// </summary>
        public bool AllowBare { get; set; }

        public HotkeyField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        /// <summary>Raised when the player set or cleared the keys.</summary>
        public event EventHandler? ValueChanged;

        /// <summary>"Ctrl+Alt+R", or "" for none.</summary>
        public string Value
        {
            get => _value;
            set
            {
                _value = value ?? "";
                Invalidate();
            }
        }

        public int HeightFor(int width) => Theme.S(34);

        public int PreferredWidth => Theme.S(190);

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            Wait(true);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Wait(false);
        }

        /// <summary>Starts or stops waiting for keys, and says so to the app (<see cref="Capturing"/>).</summary>
        private void Wait(bool on)
        {
            _waiting = on;
            var was = Capturing;
            if (on) Capturing = this;
            else if (Capturing == this) Capturing = null;
            Invalidate();
            if (was != Capturing) CapturingChanged?.Invoke();
        }

        protected override void Dispose(bool disposing)
        {
            // A field taken off the page while waiting (its list rebuilt) gives the app its keys back.
            if (Capturing == this)
            {
                Capturing = null;
                CapturingChanged?.Invoke();
            }
            base.Dispose(disposing);
        }

        protected override bool IsInputKey(Keys keyData) => _waiting || base.IsInputKey(keyData);

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!_waiting) return base.ProcessCmdKey(ref msg, keyData);
            Take(keyData);
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_waiting)
            {
                Take(e.KeyData);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        private void Take(Keys keys)
        {
            var key = keys & Keys.KeyCode;
            if (key == Keys.Escape)
            {
                Wait(false);
                return;
            }
            if (key == Keys.Back || (key == Keys.Delete && !AllowBare))
            {
                Wait(false);
                Value = "";
                ValueChanged?.Invoke(this, EventArgs.Empty);
                return;
            }
            // Only modifiers so far, or a key that needs Ctrl or Alt: wait for more.
            if (!Hotkey.Usable(keys, AllowBare)) return;
            Wait(false);
            Value = Hotkey.Text(keys);
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            using (var b = new SolidBrush(Theme.Surface2)) g.FillRectangle(b, ClientRectangle);
            using (var p = new Pen(_waiting || Focused ? Theme.Accent : Theme.Border)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            var text = _waiting ? T.Get("hotkey.press") : _value.Length > 0 ? _value : T.Get("hotkey.none");
            var colour = _waiting ? Theme.Accent : _value.Length > 0 ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, text, Theme.Body(9.5f), new Rectangle(Theme.S(10), 0, Width - Theme.S(20), Height), colour,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
