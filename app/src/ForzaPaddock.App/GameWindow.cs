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

        /// <summary>The screen the game is on (the main screen when the game is not running).</summary>
        public Rectangle ScreenBounds
        {
            get
            {
                Refresh();
                return _window != IntPtr.Zero ? Screen.FromHandle(_window).Bounds : Screen.PrimaryScreen.Bounds;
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
            if ((DateTime.UtcNow - _lastLookup).TotalSeconds < 2 && (_window == IntPtr.Zero || IsWindow(_window))) return;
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
