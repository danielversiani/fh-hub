using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App
{
    /// <summary>
    /// A key combination that works with the game in front ("Ctrl+Alt+R"), registered with Windows for
    /// the app's window (the owner asked to start and stop recording laps without leaving the game; since
    /// 2026-12-14 the presets have keys too, a player's suggestion passed on by the owner).
    /// </summary>
    internal static class Hotkey
    {
        public const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>
        /// Keys written under a name of their own: "PageDown" rather than the enum's "Next" for the same key, and the
        /// numeric keypad's signs with "NumPad" in front ("NumPadAdd": a bare "+" would split the text).
        /// </summary>
        private static readonly (Keys key, string name)[] Names =
        {
            (Keys.PageUp, "PageUp"), (Keys.PageDown, "PageDown"), (Keys.Multiply, "NumPadMultiply"), (Keys.Add, "NumPadAdd"),
            (Keys.Subtract, "NumPadSubtract"), (Keys.Decimal, "NumPadDecimal"), (Keys.Divide, "NumPadDivide"),
        };

        /// <summary>Reads "Ctrl+Alt+R"; false for an empty or unknown text.</summary>
        /// <param name="bare">Also takes a key alone that typing in the game never needs (the preset keys, <see cref="Usable"/>).</param>
        public static bool TryParse(string? text, out Keys keys, bool bare = false)
        {
            keys = Keys.None;
            if (string.IsNullOrWhiteSpace(text)) return false;
            foreach (var part in text!.Split('+').Select(p => p.Trim()))
            {
                switch (part.ToLowerInvariant())
                {
                    case "ctrl":
                        keys |= Keys.Control;
                        break;
                    case "alt":
                        keys |= Keys.Alt;
                        break;
                    case "shift":
                        keys |= Keys.Shift;
                        break;
                    default:
                        if (!TryKey(part, out var key) || (keys & Keys.KeyCode) != Keys.None) return false;
                        keys |= key;
                        break;
                }
            }
            return Usable(keys, bare);
        }

        /// <summary>
        /// One key's name, as <see cref="Text"/> writes it. A digit is the number row's key: Enum.TryParse would take "1"
        /// as the value 1, the left mouse button (so "Ctrl+Alt+1" never worked). Numbers, lists and modifiers are refused.
        /// </summary>
        private static bool TryKey(string part, out Keys key)
        {
            key = Keys.None;
            if (part.Length == 0) return false;
            if (part.Length == 1 && part[0] >= '0' && part[0] <= '9')
            {
                key = Keys.D0 + (part[0] - '0');
                return true;
            }
            foreach (var (named, name) in Names)
            {
                if (!string.Equals(part, name, StringComparison.OrdinalIgnoreCase)) continue;
                key = named;
                return true;
            }
            if ((part[0] >= '0' && part[0] <= '9') || part[0] == '-' || part[0] == '+' || part.IndexOf(',') >= 0) return false;
            if (!Enum.TryParse(part, true, out key)) return false;
            return (key & ~Keys.KeyCode) == Keys.None;
        }

        /// <summary>
        /// A key plus at least one of Ctrl and Alt, or a function key alone: nothing that typing would set off. With
        /// <paramref name="bare"/> (the preset keys, 2026-12-14), also <see cref="Bare"/> keys alone, Shift or not.
        /// </summary>
        public static bool Usable(Keys keys, bool bare = false)
        {
            var key = keys & Keys.KeyCode;
            if (key == Keys.None || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return false;
            var function = key >= Keys.F1 && key <= Keys.F24;
            return function || (keys & (Keys.Control | Keys.Alt)) != Keys.None || (bare && Bare(key));
        }

        /// <summary>
        /// The keys a preset key may be alone (the player who suggested the keys wanted Delete): Insert, Delete, Home, End,
        /// Page Up, Page Down, Pause, Scroll Lock and the numeric keypad's (NumPad0 to Divide). Never letters, digits,
        /// arrows, Space, Enter, Tab, Esc or Backspace, which typing and the game's menus use.
        /// </summary>
        public static bool Bare(Keys key) =>
            key == Keys.Insert || key == Keys.Delete || key == Keys.Home || key == Keys.End || key == Keys.PageUp || key == Keys.PageDown
            || key == Keys.Pause || key == Keys.Scroll || (key >= Keys.NumPad0 && key <= Keys.Divide);

        /// <summary>"Ctrl+Alt+R".</summary>
        public static string Text(Keys keys)
        {
            var parts = new List<string>();
            if ((keys & Keys.Control) != 0) parts.Add("Ctrl");
            if ((keys & Keys.Alt) != 0) parts.Add("Alt");
            if ((keys & Keys.Shift) != 0) parts.Add("Shift");
            var key = keys & Keys.KeyCode;
            var name = key >= Keys.D0 && key <= Keys.D9 ? ((int)(key - Keys.D0)).ToString(System.Globalization.CultureInfo.InvariantCulture) : key.ToString();
            foreach (var (named, own) in Names)
                if (named == key) name = own;
            parts.Add(name);
            return string.Join("+", parts);
        }

        /// <summary>
        /// One text per combination ("ctrl+alt+r" and "Alt+Ctrl+R" both "Ctrl+Alt+R"), or "" for none or one the app does not
        /// take: what the presets' shortcuts are compared by (Core.Presets.ShortcutPlan, 2026-12-15).
        /// </summary>
        public static string Canonical(string? text, bool bare = false) => TryParse(text, out var keys, bare) ? Text(keys) : "";

        /// <summary>Registers the combination for this window; false when another program has it.</summary>
        public static bool Register(IntPtr window, int id, Keys keys)
        {
            uint modifiers = MOD_NOREPEAT;
            if ((keys & Keys.Control) != 0) modifiers |= MOD_CONTROL;
            if ((keys & Keys.Alt) != 0) modifiers |= MOD_ALT;
            if ((keys & Keys.Shift) != 0) modifiers |= MOD_SHIFT;
            return RegisterHotKey(window, id, modifiers, (uint)(keys & Keys.KeyCode));
        }

        public static void Unregister(IntPtr window, int id) => UnregisterHotKey(window, id);
    }
}
