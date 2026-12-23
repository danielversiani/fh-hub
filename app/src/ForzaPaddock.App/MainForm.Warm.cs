using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Ui;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The pages made ready before they are asked for (2026-12-22; the owner: "Na hora que clica em um botão do menu, demora um
    /// pouco pra mudar"). Windows makes a page's controls the first time it shows: from 0.1 to 0.5 s, and the page then reads
    /// its values. Here that is done a little at a time while the window is seen, the player's hands are still and the game is
    /// not in front.
    /// </summary>
    internal sealed partial class MainForm
    {
        private readonly Timer _warmTimer = new Timer { Interval = 40 };
        private IEnumerator<bool>? _warming;

        /// <summary>From the start: after the window opens, and after it is built again.</summary>
        private void WarmLater()
        {
            if (IsPreview) return;
            _warming = null;
            _warmTimer.Stop();
            _warmTimer.Interval = 900;
            _warmTimer.Start();
        }

        private void WarmTick(object? sender, EventArgs e)
        {
            _warmTimer.Interval = 40;
            if (!Visible || !IsHandleCreated || WindowState == FormWindowState.Minimized || Game.InFront || _rebuilding || _opening != null || (_pump != null && _pump.Running)) return;
            if (StillFor() < 350) return;
            _warming ??= Warm().GetEnumerator();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 10)
                if (!_warming.MoveNext())
                {
                    _warmTimer.Stop();
                    _warming = null;
                    return;
                }
        }

        /// <summary>The work, in pieces: every page's controls, one by one, then its layout, then its values.</summary>
        internal IEnumerable<bool> Warm()
        {
            foreach (var page in new List<Page>(_pages.Values))
            {
                // The 3D analysis is a browser: only when it is wanted.
                if (page is AnalysisPage || page.IsDisposed || page == _page) continue;
                var left = new Stack<Control>();
                left.Push(page);
                while (left.Count > 0)
                {
                    var c = left.Pop();
                    if (c.IsDisposed) continue;
                    if (!c.IsHandleCreated)
                    {
                        _ = c.Handle;
                        yield return true;
                    }
                    for (var i = c.Controls.Count - 1; i >= 0; i--) left.Push(c.Controls[i]);
                }
                if (page.IsDisposed || page == _page) continue;
                if (page.Size != _body.ClientSize) page.Bounds = new Rectangle(Point.Empty, _body.ClientSize);
                yield return true;
                if (page.IsDisposed || page == _page || !page.ReadsAhead) continue;
                page.Entered();
                yield return true;
            }
        }

        /// <summary>How long the mouse and the keyboard have been still, in ms.</summary>
        private static long StillFor()
        {
            var last = new LASTINPUTINFO { Size = 8 };
            return GetLastInputInfo(ref last) ? unchecked((uint)Environment.TickCount - last.Time) : long.MaxValue;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint Size;
            public uint Time;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        /// <summary>The controls Windows keeps for the app now (it allows 10,000).</summary>
        [DllImport("user32.dll")]
        private static extern int GetGuiResources(IntPtr process, int what);

        internal static int WindowsMade => GetGuiResources(System.Diagnostics.Process.GetCurrentProcess().Handle, 1);
    }
}
