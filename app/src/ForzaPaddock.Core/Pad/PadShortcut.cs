using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// A controller button (or two) that switches presets with the game in front, like a preset's key (the owner,
    /// 2026-12-14: "Quem usar controles que permitem macros pode usar essa funcionalidade do controle pra mudar os
    /// presets (quem sabe fazer funcionar com os botões de função do DualSense Edge)"). Either one button alone, only
    /// those the game is not expected to use (<see cref="PadShortcuts.Alone"/>: the DualSense Edge's Fn and back buttons
    /// and the mute button), or a held button and a pressed one ("Create+Right": hold Create, press right).
    /// </summary>
    /// <remarks>
    /// Kept as text in the preset's file and the settings, by stable English names (<see cref="PadShortcuts.Name"/>),
    /// whatever the app's language: "LeftFn", "Create+Right". The DualSense only, read by its HID input reports.
    /// </remarks>
    public readonly struct PadShortcut : IEquatable<PadShortcut>
    {
        private PadShortcut(PadButtons hold, PadButtons press)
        {
            Hold = hold;
            Press = press;
        }

        /// <summary>The button held first (<see cref="PadButtons.None"/> for a button alone).</summary>
        public PadButtons Hold { get; }

        /// <summary>The button whose press switches the preset (<see cref="PadButtons.None"/> = no shortcut).</summary>
        public PadButtons Press { get; }

        /// <summary>No shortcut.</summary>
        public static PadShortcut None => default;

        public bool IsNone => Press == PadButtons.None;

        /// <summary>One button alone, without a held one.</summary>
        public bool IsAlone => Hold == PadButtons.None && Press != PadButtons.None;

        /// <summary>
        /// A shortcut the app takes: one known button pressed, and either a held one (another known button) or none,
        /// when the pressed one may be alone (<see cref="PadShortcuts.Alone"/>). <see cref="None"/> is not valid.
        /// </summary>
        public bool Valid =>
            PadShortcuts.IsOne(Press) && (Press & PadShortcuts.Usable) == Press
            && (Hold == PadButtons.None ? (Press & PadShortcuts.Alone) != 0 : PadShortcuts.IsOne(Hold) && (Hold & PadShortcuts.Usable) == Hold && Hold != Press);

        /// <summary>A button alone (valid only for <see cref="PadShortcuts.Alone"/>).</summary>
        public static PadShortcut Of(PadButtons press) => new PadShortcut(PadButtons.None, press);

        /// <summary>Hold <paramref name="hold"/>, then press <paramref name="press"/>.</summary>
        public static PadShortcut Of(PadButtons hold, PadButtons press) => new PadShortcut(hold, press);

        /// <summary>
        /// Reads "LeftFn" or "Create+Right" (the names of <see cref="PadShortcuts.Name"/>, any case, spaces allowed).
        /// False, with <see cref="None"/>, for an empty text, an unknown name, more than two buttons or a shortcut that
        /// is not <see cref="Valid"/>.
        /// </summary>
        public static bool TryParse(string? text, out PadShortcut shortcut)
        {
            shortcut = None;
            if (text == null || text.Trim().Length == 0) return false;
            var parts = text.Split('+');
            if (parts.Length > 2) return false;
            var buttons = new PadButtons[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                if (!PadShortcuts.TryButton(parts[i].Trim(), out buttons[i])) return false;
            var read = parts.Length == 1 ? Of(buttons[0]) : Of(buttons[0], buttons[1]);
            if (!read.Valid) return false;
            shortcut = read;
            return true;
        }

        /// <summary>The stored form: "LeftFn", "Create+Right"; "" for <see cref="None"/>.</summary>
        public string Text => IsNone ? "" : Hold == PadButtons.None ? PadShortcuts.Name(Press) : PadShortcuts.Name(Hold) + "+" + PadShortcuts.Name(Press);

        public override string ToString() => Text;

        public bool Equals(PadShortcut other) => Hold == other.Hold && Press == other.Press;

        public override bool Equals(object? obj) => obj is PadShortcut other && Equals(other);

        public override int GetHashCode() => ((int)Hold * 397) ^ (int)Press;

        public static bool operator ==(PadShortcut a, PadShortcut b) => a.Equals(b);

        public static bool operator !=(PadShortcut a, PadShortcut b) => !a.Equals(b);
    }

    /// <summary>The buttons a <see cref="PadShortcut"/> takes, their stored names, and how long a press locks it.</summary>
    public static class PadShortcuts
    {
        /// <summary>
        /// The buttons that may switch a preset alone (the agent's suggestion): the DualSense Edge's two Fn buttons and
        /// two back buttons, and the mute button, which the game is not expected to use. Every other button needs a
        /// held one, so driving never switches a preset by itself.
        /// </summary>
        public const PadButtons Alone = PadButtons.LeftFunction | PadButtons.RightFunction | PadButtons.LeftPaddle | PadButtons.RightPaddle | PadButtons.Mute;

        /// <summary>The DualSense Edge's own buttons (the plain DualSense has none of them).</summary>
        public const PadButtons EdgeOnly = PadButtons.LeftFunction | PadButtons.RightFunction | PadButtons.LeftPaddle | PadButtons.RightPaddle;

        /// <summary>
        /// The buttons that only the full input report carries (USB, or Bluetooth's report 0x31): over Bluetooth's short
        /// report they are never seen.
        /// </summary>
        public const PadButtons FullReportOnly = EdgeOnly | PadButtons.Mute;

        /// <summary>
        /// A second press of the same shortcut within this many milliseconds of the first does nothing (a bounce, or a
        /// report repeated over Bluetooth; the agent's suggestion).
        /// </summary>
        public const long RepeatMs = 250;

        // Every DualSense button by its stored name, in the order the app lists them. L2 and R2 are left out: they are
        // the pedals. PadButtons.Share is the Xbox's.
        private static readonly (PadButtons button, string name)[] Names =
        {
            (PadButtons.LeftFunction, "LeftFn"), (PadButtons.RightFunction, "RightFn"),
            (PadButtons.LeftPaddle, "LeftBack"), (PadButtons.RightPaddle, "RightBack"), (PadButtons.Mute, "Mute"),
            (PadButtons.View, "Create"), (PadButtons.Menu, "Options"), (PadButtons.Guide, "PS"), (PadButtons.Touchpad, "Touchpad"),
            (PadButtons.South, "Cross"), (PadButtons.East, "Circle"), (PadButtons.West, "Square"), (PadButtons.North, "Triangle"),
            (PadButtons.Up, "Up"), (PadButtons.Down, "Down"), (PadButtons.Left, "Left"), (PadButtons.Right, "Right"),
            (PadButtons.LeftBumper, "L1"), (PadButtons.RightBumper, "R1"), (PadButtons.LeftStick, "L3"), (PadButtons.RightStick, "R3"),
        };

        /// <summary>Every button a shortcut may use.</summary>
        public static readonly PadButtons Usable = All();

        /// <summary>The buttons in the app's order (for the window's names).</summary>
        public static IEnumerable<PadButtons> Buttons
        {
            get
            {
                foreach (var (button, _) in Names) yield return button;
            }
        }

        /// <summary>A button's stored name ("LeftFn", "Create"); "" for none, several or an unknown one.</summary>
        public static string Name(PadButtons button)
        {
            foreach (var (b, name) in Names)
                if (b == button) return name;
            return "";
        }

        /// <summary>A stored name back to its button (any case).</summary>
        public static bool TryButton(string name, out PadButtons button)
        {
            foreach (var (b, n) in Names)
            {
                if (!string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) continue;
                button = b;
                return true;
            }
            button = PadButtons.None;
            return false;
        }

        /// <summary>Exactly one button.</summary>
        public static bool IsOne(PadButtons buttons) => buttons != PadButtons.None && (buttons & (buttons - 1)) == 0;

        /// <summary>The lowest of these buttons (one of them; <see cref="PadButtons.None"/> for none).</summary>
        public static PadButtons Lowest(PadButtons buttons) => buttons & (PadButtons)(~(uint)buttons + 1);

        private static PadButtons All()
        {
            var all = PadButtons.None;
            foreach (var (button, _) in Names) all |= button;
            return all;
        }
    }

    /// <summary>
    /// Tells when one of the shortcuts is pressed, report by report (the reader's thread; not thread-safe, one per
    /// reader). Once per press: a shortcut fires when its button goes down (with the held one down), never again
    /// while it stays down, and not within <see cref="PadShortcuts.RepeatMs"/> of its last time. A button alone that is
    /// also another shortcut's held button fires when it is let go instead, and only if no other button went down
    /// meanwhile: holding it for the other shortcut never fires it. A button alone that is also another shortcut's
    /// pressed button ("LeftFn" and "Create+LeftFn") gives way while that one's held button is down: the combination
    /// fires, never both (the review of 2026-12-14).
    /// </summary>
    public sealed class PadShortcutWatch
    {
        private readonly PadShortcut[] _shortcuts;
        private readonly bool[] _onRelease;
        /// <summary>For a button alone: the held buttons of the combinations it is the pressed button of.</summary>
        private readonly PadButtons[] _yield;
        private readonly bool[] _armed;
        private readonly long[] _last;
        private PadButtons _before;
        private bool _primed;

        public PadShortcutWatch(IReadOnlyList<PadShortcut> shortcuts)
        {
            if (shortcuts == null) throw new ArgumentNullException(nameof(shortcuts));
            _shortcuts = new PadShortcut[shortcuts.Count];
            for (var i = 0; i < _shortcuts.Length; i++) _shortcuts[i] = shortcuts[i];
            _onRelease = new bool[_shortcuts.Length];
            _yield = new PadButtons[_shortcuts.Length];
            _armed = new bool[_shortcuts.Length];
            _last = new long[_shortcuts.Length];
            for (var i = 0; i < _shortcuts.Length; i++)
            {
                _last[i] = long.MinValue / 2;
                if (!_shortcuts[i].IsAlone) continue;
                foreach (var other in _shortcuts)
                {
                    if (other.IsAlone || other.IsNone) continue;
                    if (other.Hold == _shortcuts[i].Press) _onRelease[i] = true;
                    if (other.Press == _shortcuts[i].Press) _yield[i] |= other.Hold;
                }
            }
        }

        /// <summary>How many shortcuts it watches (the indexes <see cref="Step"/> gives back).</summary>
        public int Count => _shortcuts.Length;

        /// <summary>
        /// The buttons of one report at <paramref name="ms"/> (any steady clock). Returns the index of the shortcut that
        /// fires, or -1. The first report, and the first after <paramref name="fresh"/> (the controller opened again),
        /// only says what is down: a button already held then never fires.
        /// </summary>
        public int Step(PadButtons buttons, long ms, bool fresh = false)
        {
            buttons &= PadShortcuts.Usable;
            if (!_primed || fresh)
            {
                _primed = true;
                _before = buttons;
                for (var i = 0; i < _armed.Length; i++) _armed[i] = false;
                return -1;
            }
            var down = buttons & ~_before;
            var up = _before & ~buttons;
            var fired = -1;
            for (var i = 0; i < _shortcuts.Length; i++)
            {
                var s = _shortcuts[i];
                if (s.IsNone) continue;
                bool now;
                if (_onRelease[i])
                {
                    // Down alone: armed. Another button down meanwhile: it was held for another shortcut. Down with the held
                    // button of a combination it is the pressed button of: that combination's.
                    if ((down & s.Press) != 0) _armed[i] = (down & ~s.Press) == PadButtons.None && (buttons & _yield[i]) == PadButtons.None;
                    else if (_armed[i] && (down & ~s.Press) != PadButtons.None) _armed[i] = false;
                    now = _armed[i] && (up & s.Press) != 0;
                    if (now) _armed[i] = false;
                }
                else now = (down & s.Press) != 0 && (s.IsAlone ? (buttons & _yield[i]) == PadButtons.None : (buttons & s.Hold) != 0);
                if (!now || ms - _last[i] < PadShortcuts.RepeatMs) continue;
                _last[i] = ms;
                if (fired < 0) fired = i;
            }
            _before = buttons;
            return fired;
        }
    }

    /// <summary>
    /// Takes a shortcut from the player's hands, like a key field waits for keys ("aperte os botões agora"): hold one
    /// button and press another, or press and let go a button that may be alone (<see cref="PadShortcuts.Alone"/>).
    /// Buttons already down when it starts count only once let go; two buttons going down in the same report are
    /// ignored until everything is let go (which one was held is not known). Not thread-safe: one reader thread.
    /// </summary>
    public sealed class PadShortcutCapture
    {
        private PadButtons _ignored;
        private PadButtons _before;
        private PadButtons _first;
        private bool _primed;
        private bool _spoiled;

        /// <summary>The buttons down now (for the window to show).</summary>
        public PadButtons Down { get; private set; }

        /// <summary>
        /// The last button pressed and let go alone was not one that may be alone: the window says to hold one and press
        /// another. Cleared by the next press.
        /// </summary>
        public bool RefusedAlone { get; private set; }

        /// <summary>The buttons of one report; true, with the shortcut, once it is taken.</summary>
        public bool Step(PadButtons buttons, out PadShortcut shortcut)
        {
            shortcut = PadShortcut.None;
            buttons &= PadShortcuts.Usable;
            if (!_primed)
            {
                _primed = true;
                _ignored = buttons;
                _before = PadButtons.None;
                Down = buttons;
                return false;
            }
            Down = buttons;
            // A button held when it started counts once it was let go.
            _ignored &= buttons;
            buttons &= ~_ignored;
            var down = buttons & ~_before;
            _before = buttons;
            if (_spoiled)
            {
                if (buttons == PadButtons.None) _spoiled = false;
                return false;
            }
            if (_first == PadButtons.None)
            {
                if (down == PadButtons.None) return false;
                RefusedAlone = false;
                if (!PadShortcuts.IsOne(down))
                {
                    _spoiled = true;
                    return false;
                }
                _first = down;
                return false;
            }
            if ((buttons & _first) == 0)
            {
                // Let go: taken alone if it may be alone, else the window says why.
                var first = _first;
                _first = PadButtons.None;
                if ((first & PadShortcuts.Alone) != 0)
                {
                    shortcut = PadShortcut.Of(first);
                    return true;
                }
                RefusedAlone = true;
                if (buttons != PadButtons.None) _spoiled = true;
                return false;
            }
            var press = down & ~_first;
            if (press == PadButtons.None) return false;
            if (!PadShortcuts.IsOne(press))
            {
                _first = PadButtons.None;
                _spoiled = true;
                return false;
            }
            shortcut = PadShortcut.Of(_first, press);
            return shortcut.Valid;
        }
    }
}
