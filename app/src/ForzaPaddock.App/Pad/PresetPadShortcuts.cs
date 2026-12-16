using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Pad
{
    /// <summary>
    /// The presets' controller shortcuts (the owner, 2026-12-14: "Quem usar controles que permitem macros pode usar essa
    /// funcionalidade do controle pra mudar os presets (quem sabe fazer funcionar com os botões de função do DualSense
    /// Edge)"): a DualSense button alone (the Edge's Fn and back buttons, the mute button) or a held button and a
    /// pressed one switches presets with the game in front, like the preset keys. Also takes a new shortcut from the
    /// player's hands, for the shortcut field (<see cref="StartTaking"/>).
    /// </summary>
    /// <remarks>
    /// The DualSense is read by <see cref="PadReader.Shared"/> (<see cref="PadReader.UseButtons"/>) only while the window
    /// wants it (<see cref="Hold"/>: a shortcut set and the game in front, or the field waiting). Every report's buttons
    /// come on the reader's thread to <see cref="OnButtons"/>, which only steps a small watch with no allocation and
    /// posts to the window's thread when a shortcut fires (rare): nothing waits on the window, and the window never
    /// waits on the reader. The watch and the shortcuts are replaced whole (<see cref="Arm"/>), never changed in place.
    /// </remarks>
    internal sealed class PresetPadShortcuts
    {
        private readonly Control _ui;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private volatile Armed? _armed;
        private volatile Taking? _taking;
        private int _generation;
        private bool _held;

        /// <summary>The shortcuts watched now, with the watch of their presses (the reader's thread steps it).</summary>
        private sealed class Armed
        {
            public Armed(int generation, IReadOnlyList<PadShortcut> shortcuts)
            {
                Generation = generation;
                Shortcuts = shortcuts;
                Watch = new PadShortcutWatch(shortcuts);
            }

            public int Generation { get; }
            public IReadOnlyList<PadShortcut> Shortcuts { get; }
            public PadShortcutWatch Watch { get; }
        }

        /// <summary>One wait for the player's buttons (the field's), with what the window shows meanwhile.</summary>
        private sealed class Taking
        {
            public readonly PadShortcutCapture Capture = new PadShortcutCapture();
            public readonly long Since;
            public int Done;
            public volatile int Down;
            public volatile bool Refused;

            public Taking(long since) => Since = since;
        }

        public PresetPadShortcuts(Control ui)
        {
            _ui = ui;
            PadReader.Shared.ButtonSink = OnButtons;
        }

        /// <summary>Raised on the window's thread when a shortcut was pressed: the <see cref="Arm"/> generation and its index.</summary>
        public event Action<int, int>? Pressed;

        /// <summary>Raised on the window's thread with the shortcut the player gave while <see cref="Taking"/>.</summary>
        public event Action<PadShortcut>? Taken;

        /// <summary>Some shortcut is watched (window's thread).</summary>
        public bool Any => _armed != null;

        /// <summary>
        /// Watches these shortcuts from now on, with a fresh watch (a button held now never fires). Returns the generation
        /// <see cref="Pressed"/> gives back with each index into <paramref name="shortcuts"/>. Window's thread.
        /// </summary>
        public int Arm(IReadOnlyList<PadShortcut> shortcuts)
        {
            _generation++;
            _armed = shortcuts.Count == 0 ? null : new Armed(_generation, shortcuts);
            return _generation;
        }

        /// <summary>Starts waiting for the player's buttons; no shortcut fires meanwhile. Window's thread.</summary>
        public void StartTaking() => _taking = new Taking(_clock.ElapsedMilliseconds);

        /// <summary>
        /// Stops waiting (taken, cancelled or the field gone). The watch starts afresh, as it was not stepped meanwhile.
        /// Window's thread.
        /// </summary>
        public void StopTaking()
        {
            if (_taking == null) return;
            _taking = null;
            var armed = _armed;
            if (armed != null) _armed = new Armed(armed.Generation, armed.Shortcuts);
        }

        /// <summary>Waiting for the player's buttons.</summary>
        public bool IsTaking => _taking != null;

        /// <summary>How long the wait has lasted (0 when not waiting).</summary>
        public long TakingMs
        {
            get
            {
                var taking = _taking;
                return taking == null ? 0 : _clock.ElapsedMilliseconds - taking.Since;
            }
        }

        /// <summary>The buttons down now while waiting (after those held when it started were let go).</summary>
        public PadButtons TakingDown => (PadButtons)(uint)(_taking?.Down ?? 0);

        /// <summary>While waiting, the last button pressed alone may not be alone.</summary>
        public bool TakingRefused => _taking?.Refused ?? false;

        /// <summary>Takes or lets go of the reader (window's thread, at every tick): wanted while a shortcut can fire or the field waits.</summary>
        public void Hold(bool wanted)
        {
            if (wanted == _held) return;
            _held = wanted;
            if (wanted) PadReader.Shared.UseButtons();
            else PadReader.Shared.ReleaseButtons();
        }

        /// <summary>Each DualSense report's buttons (the reader's thread): quick, no allocation unless something fires.</summary>
        private void OnButtons(PadButtons buttons, long ms, bool fresh)
        {
            var taking = _taking;
            if (taking != null)
            {
                var done = taking.Capture.Step(buttons, out var shortcut);
                taking.Down = (int)(uint)(buttons & PadShortcuts.Usable);
                taking.Refused = taking.Capture.RefusedAlone;
                if (done && Interlocked.Exchange(ref taking.Done, 1) == 0)
                    Post(() =>
                    {
                        if (_taking != taking) return;
                        Taken?.Invoke(shortcut);
                    });
                return;
            }
            var armed = _armed;
            if (armed == null) return;
            var index = armed.Watch.Step(buttons, ms, fresh);
            if (index >= 0) Post(() => Pressed?.Invoke(armed.Generation, index));
        }

        private void Post(Action action)
        {
            try
            {
                if (_ui.IsHandleCreated) _ui.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window is closing (ObjectDisposedException is one too): nothing to switch.
            }
        }
    }
}
