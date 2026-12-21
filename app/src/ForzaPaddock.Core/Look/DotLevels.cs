using System;

namespace ForzaPaddock.Core.Look
{
    /// <summary>
    /// How many dots of a row light up for a value (2026-12-19, the cards' meters). A dot lights when the value passes its
    /// middle, so a level short of a mark never looks past it; but any value at all lights the first one, so a little
    /// pedal or steering never looks like none.
    /// </summary>
    public static class DotLevels
    {
        /// <summary>Under this share a value is none (a controller's rest).</summary>
        public const float None = 0.005f;
        /// <summary>Under this a stick is centred.</summary>
        public const float Centred = 0.01f;

        /// <summary>The lit dots of a row of <paramref name="count"/>, from its start, for a value of 0 to 1.</summary>
        public static int Lit(int count, float value)
        {
            if (count <= 0 || float.IsNaN(value) || value <= None) return 0;
            return Math.Max(1, Math.Min(count, (int)Math.Floor(value * count + 0.5f)));
        }

        /// <summary>The lit dots on the side <paramref name="value"/> points to (−1 to 1), from the middle of a row with <paramref name="half"/> dots a side.</summary>
        public static int FromMiddle(int half, float value) => Math.Abs(value) <= Centred ? 0 : Lit(half, Math.Abs(value));
    }
}
