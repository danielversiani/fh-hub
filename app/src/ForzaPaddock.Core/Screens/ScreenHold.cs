using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Screens
{
    /// <summary>
    /// How a screen looks, in a few thousand spots: tells whether there is anything new in it since it
    /// was read, without reading it again. Pure arithmetic, so it is tested without the game.
    /// </summary>
    public sealed class ScreenLook
    {
        /// <summary>One spot every this many pixels, across and down.</summary>
        private const int Step = 8;
        /// <summary>A spot changed when its brightness (0 to 255) moved more than this.</summary>
        private const int Change = 24;
        /// <summary>
        /// The share of spots that may change in a screen that is still the same: a counter in a
        /// corner, the mouse. Moving the game's lime frame to another card changes far more.
        /// </summary>
        private const double Allowed = 0.0005;

        private const short Unseen = -1;

        private readonly short[] _spots;
        private readonly int _across;

        private ScreenLook(short[] spots, int across)
        {
            _spots = spots;
            _across = across;
        }

        /// <param name="covered">What hides the game there (the app's own boxes), left out.</param>
        public static ScreenLook Of(byte[] bgra, int width, int height, int stride, IReadOnlyList<Box> covered)
        {
            var across = width / Step;
            var down = height / Step;
            var spots = new short[across * down];
            for (var j = 0; j < down; j++)
            {
                for (var i = 0; i < across; i++)
                {
                    // Not in straight rows: the lime frame is only 3 pixels wide on a 1440p screen, and
                    // would fit between them.
                    var x = i * Step + j * 3 % Step;
                    var y = j * Step + i * 3 % Step;
                    if (IsCovered(covered, x, y))
                    {
                        spots[j * across + i] = Unseen;
                        continue;
                    }
                    var at = y * stride + x * 4;
                    spots[j * across + i] = (short)((bgra[at] + 2 * bgra[at + 1] + bgra[at + 2]) / 4);
                }
            }
            return new ScreenLook(spots, across);
        }

        /// <summary>
        /// Nothing here is different from the picture that was read, or was hidden in it. What is hidden
        /// now does not count: it says nothing.
        /// </summary>
        public bool AddsNothingTo(ScreenLook? read)
        {
            if (read == null || read._across != _across || read._spots.Length != _spots.Length) return false;
            var allowed = (int)(_spots.Length * Allowed);
            var seen = false;
            for (var i = 0; i < _spots.Length; i++)
            {
                if (_spots[i] == Unseen) continue;
                seen = true;
                var isNew = read._spots[i] == Unseen || Math.Abs(_spots[i] - read._spots[i]) > Change;
                if (isNew && --allowed < 0) return false;
            }
            return seen;
        }

        private static bool IsCovered(IReadOnlyList<Box> covered, int x, int y)
        {
            for (var i = 0; i < covered.Count; i++)
                if (covered[i].Contains(x, y)) return true;
            return false;
        }
    }

    /// <summary>
    /// What the context boxes go on showing from one reading to the next. A single bad reading (a card
    /// still sliding in, a letter the OCR missed) must not make them blink (owner, 2026-12-01).
    /// </summary>
    public sealed class ScreenHold
    {
        /// <summary>What is shown is let go after this many worse readings in a row.</summary>
        public const int MissesToLetGo = 2;

        private int _misses;

        public ScreenContext? Shown { get; private set; }

        /// <summary>The last reading was worse than what is shown: read again soon, to be sure.</summary>
        public bool Unsure => _misses > 0;

        /// <summary>Takes a new reading, and returns what to show.</summary>
        public ScreenContext Take(ScreenContext read)
        {
            if (Shown != null && Worth(read) < Worth(Shown) && ++_misses < MissesToLetGo) return Shown;
            _misses = 0;
            Shown = read;
            return read;
        }

        /// <summary>The same screen, with what the app knows about it brought up to date (notes, tunes).</summary>
        public ScreenContext Refresh(ScreenContext same) => Shown = same;

        /// <summary>Out of the menus: what was on the screen says nothing about the next one.</summary>
        public void Clear()
        {
            Shown = null;
            _misses = 0;
        }

        private static int Worth(ScreenContext s) => !s.HasSomethingToShow ? 0 : s.Car == null ? 1 : 2;
    }
}
