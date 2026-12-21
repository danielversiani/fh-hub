using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Where the player sets a preset's controller shortcut (the owner, 2026-12-14), like <see cref="HotkeyField"/> for a
    /// key: click, then press on the DualSense (a button alone, or hold one and press another). The app reads the
    /// controller meanwhile (MainForm, <see cref="Capturing"/>) and gives the buttons back with <see cref="Take"/>.
    /// Esc cancels, Backspace or Delete clears it.
    /// </summary>
    internal sealed class PadShortcutField : Control, IMeasure, IMeasureWidth
    {
        private bool _waiting;
        private string _value = "";

        /// <summary>The field waiting for the controller now, if any (one at a time).</summary>
        public static PadShortcutField? Capturing { get; private set; }

        /// <summary>Raised when a field starts or stops waiting.</summary>
        public static event Action? CapturingChanged;

        public PadShortcutField()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        /// <summary>Raised when the player set or cleared the shortcut.</summary>
        public event EventHandler? ValueChanged;

        /// <summary>The stored form ("LeftFn", "Create+Right"), or "" for none.</summary>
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

        /// <summary>A shortcut in the player's words: "Create + →", "Fn esquerdo"; "" for none or one the app does not read.</summary>
        public static string Describe(string stored) => PadShortcut.TryParse(stored, out var shortcut) ? Describe(shortcut) : "";

        public static string Describe(PadShortcut shortcut) =>
            shortcut.IsNone ? "" : shortcut.IsAlone ? ButtonName(shortcut.Press) : ButtonName(shortcut.Hold) + " + " + ButtonName(shortcut.Press);

        /// <summary>Several buttons in the player's words, in the app's order ("Create, →").</summary>
        public static string Names(PadButtons buttons)
        {
            var names = new List<string>();
            foreach (var button in PadShortcuts.Buttons)
                if ((buttons & button) != 0) names.Add(ButtonName(button));
            return string.Join(", ", names);
        }

        public static string ButtonName(PadButtons button) => T.Get("padkey.btn." + PadShortcuts.Name(button));

        /// <summary>The shortcut the player gave on the controller (window's thread): it becomes the value.</summary>
        public void Take(PadShortcut shortcut)
        {
            if (!_waiting || !shortcut.Valid) return;
            Wait(false);
            Value = shortcut.Text;
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }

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

        /// <summary>Starts or stops waiting for the controller, and says so to the app (<see cref="Capturing"/>).</summary>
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
            // A field taken off the page while waiting (its list rebuilt) stops the wait.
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
            Key(keyData & Keys.KeyCode);
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!_waiting)
            {
                base.OnKeyDown(e);
                return;
            }
            Key(e.KeyCode);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        /// <summary>A key while waiting: Esc cancels, Backspace or Delete clears; the others do nothing (the buttons count).</summary>
        private void Key(Keys key)
        {
            if (key == Keys.Escape) Wait(false);
            else if (key == Keys.Back || key == Keys.Delete)
            {
                Wait(false);
                Value = "";
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) => CardGround.Paint(e.Graphics, this);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Smooth(g);
            Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.FieldCorner, Theme.Well, _waiting || Focused ? Theme.AccentText : Theme.BorderStrong);
            var described = Describe(_value);
            var text = _waiting ? T.Get("padkey.press") : described.Length > 0 ? described : T.Get("hotkey.none");
            var colour = _waiting ? Theme.AccentText : described.Length > 0 ? Theme.Text : Theme.Muted;
            TextRenderer.DrawText(g, text, Theme.Body(9.5f), new Rectangle(Theme.S(12), 0, Width - Theme.S(24), Height), colour,
                                  TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
