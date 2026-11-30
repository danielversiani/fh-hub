using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ForzaPaddock.App
{
    /// <summary>
    /// Finds the game's window, only to know which screen it is on and whether it is in front.
    /// Nothing is read from the game process itself (ADR-0025).
    /// </summary>
    internal sealed class GameWindow
    {
        public const string ProcessName = "forzahorizon6";

        private IntPtr _window = IntPtr.Zero;
        private int _processId;
        private DateTime _lastLookup = DateTime.MinValue;

        private Rectangle _bounds;
        private IntPtr _boundsOf = new IntPtr(-1);
        private DateTime _boundsAt = DateTime.MinValue;

        /// <summary>The screen the game is on (the main screen when the game is not running), looked up once a second.</summary>
        public Rectangle ScreenBounds
        {
            get
            {
                Refresh();
                var now = DateTime.UtcNow;
                if (_boundsOf == _window && (now - _boundsAt).TotalSeconds < 1) return _bounds;
                _bounds = _window != IntPtr.Zero ? Screen.FromHandle(_window).Bounds : Screen.PrimaryScreen.Bounds;
                _boundsOf = _window;
                _boundsAt = now;
                return _bounds;
            }
        }

        public bool Running
        {
            get
            {
                Refresh();
                return _window != IntPtr.Zero;
            }
        }

        public bool InFront
        {
            get
            {
                Refresh();
                if (_processId == 0) return false;
                uint pid;
                GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                return pid == _processId;
            }
        }

        private void Refresh()
        {
            // A lookup lists every process: every 2 s while the game is not found, every 10 s once it is.
            var age = (DateTime.UtcNow - _lastLookup).TotalSeconds;
            if (_window == IntPtr.Zero ? age < 2 : age < 10 && IsWindow(_window)) return;
            _lastLookup = DateTime.UtcNow;
            _window = IntPtr.Zero;
            _processId = 0;
            foreach (var p in Process.GetProcessesByName(ProcessName))
            {
                using (p)
                {
                    if (p.MainWindowHandle == IntPtr.Zero) continue;
                    _window = p.MainWindowHandle;
                    _processId = p.Id;
                    return;
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);
    }
}
