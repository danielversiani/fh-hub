using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ForzaPaddock.App.Screens
{
    /// <summary>One of the app's own boxes on the screen.</summary>
    internal readonly struct OwnBox
    {
        public OwnBox(Rectangle bounds, IntPtr handle, bool seeThrough = true)
        {
            Bounds = bounds;
            Handle = handle;
            SeeThrough = seeThrough;
        }

        public Rectangle Bounds { get; }
        public IntPtr Handle { get; }

        /// <summary>
        /// The game is read behind it (<see cref="Screens.SeeThrough"/>); false = it is only blanked out.
        /// Every time a box is left out of the captures, it also vanishes from what captures the screen
        /// (Moonlight, OBS): read once a second, it blinks there (owner, 2026-12-04, with the upcoming
        /// races box). So only the boxes that may cover what a reading needs are left out, and only
        /// when that reading is on.
        /// </summary>
        public bool SeeThrough { get; }
    }

    /// <summary>
    /// Copies the screen as if the app's boxes were not there. A box over the car list or the tune's
    /// details hides what the app needs to read: the app lost the screen, hid the box, found the
    /// screen again and showed the box, over and over (owner, 2026-12-01).
    /// </summary>
    /// <remarks>
    /// For the moment of the copy, Windows leaves the boxes out of screen captures
    /// (WDA_EXCLUDEFROMCAPTURE, Windows 10 2004 and later). It is not left on: the boxes would never
    /// be in the player's screenshots and recordings. Only the app's own windows change; nothing of
    /// the game is touched.
    /// </remarks>
    internal static class SeeThrough
    {
        private const uint Normal = 0x0;
        private const uint ExcludeFromCapture = 0x11;

        /// <summary>Runs <paramref name="copy"/> without the boxes. False, and not run, when Windows cannot.</summary>
        public static bool Copy(IReadOnlyList<OwnBox> boxes, Action copy)
        {
            var changed = 0;
            try
            {
                for (; changed < boxes.Count; changed++)
                    if (!SetWindowDisplayAffinity(boxes[changed].Handle, ExcludeFromCapture)) return false;
                // It counts from the next picture Windows puts together: wait for two, to be sure.
                if (DwmFlush() != 0 || DwmFlush() != 0) return false;
                copy();
                return true;
            }
            finally
            {
                for (var i = 0; i < changed; i++) SetWindowDisplayAffinity(boxes[i].Handle, Normal);
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();
    }
}
