using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App
{
    /// <summary>
    /// A key combination that works with the game in front ("Ctrl+Alt+R"), registered with Windows for
    /// the app's window (the owner asked to start and stop recording laps without leaving the game).
    /// </summary>
    internal static class Hotkey
    {
        public const int WM_HOTKEY = 0x0312;
        private const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        /// <summary>Reads "Ctrl+Alt+R"; false for an empty or unknown text.</summary>
        public static bool TryParse(string? text, out Keys keys)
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
                        if (!Enum.TryParse(part, true, out Keys key) || (keys & Keys.KeyCode) != Keys.None) return false;
                        keys |= key;
                        break;
                }
            }
            return Usable(keys);
        }

        /// <summary>A key plus at least one of Ctrl and Alt, or a function key alone: nothing that typing would set off.</summary>
        public static bool Usable(Keys keys)
        {
            var key = keys & Keys.KeyCode;
            if (key == Keys.None || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin) return false;
            var function = key >= Keys.F1 && key <= Keys.F24;
            return function || (keys & (Keys.Control | Keys.Alt)) != Keys.None;
        }

        /// <summary>"Ctrl+Alt+R".</summary>
        public static string Text(Keys keys)
        {
            var parts = new List<string>();
            if ((keys & Keys.Control) != 0) parts.Add("Ctrl");
            if ((keys & Keys.Alt) != 0) parts.Add("Alt");
            if ((keys & Keys.Shift) != 0) parts.Add("Shift");
            var key = keys & Keys.KeyCode;
            var name = key >= Keys.D0 && key <= Keys.D9 ? ((int)(key - Keys.D0)).ToString(System.Globalization.CultureInfo.InvariantCulture) : key.ToString();
            parts.Add(name);
            return string.Join("+", parts);
        }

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
