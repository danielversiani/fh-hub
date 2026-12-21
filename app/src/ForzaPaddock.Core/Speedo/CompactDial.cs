using System;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>
    /// How big the compact card's ring of marks may be. The speed stands under its left side, so a scale that goes down there
    /// (a full turn) shrinks, hanging from the same top, until it clears the figures; the card's own arc never does.
    /// </summary>
    public static class CompactDial
    {
        /// <summary>The ring's outer edge in the card's units, when nothing is in its way.</summary>
        public const float Radius = 100f;
        /// <summary>The smallest it gets: with its thickest marks and its gear shrunk with it, all still read.</summary>
        public const float SmallestRadius = 80f;
        /// <summary>The air between the marks and the speed under them (the learned shift point's notch sticks out 4 units).</summary>
        public const float Air = 6f;

        /// <summary>
        /// The ring's radius for a scale (degrees clockwise from the right, as the design keeps them) whose top stays at
        /// <paramref name="top"/>, over a speed that ends at <paramref name="speedRight"/> and starts at <paramref name="speedTop"/>.
        /// </summary>
        public static float RadiusOver(float start, float sweep, float centreX, float top, float speedRight, float speedTop)
        {
            if (Clears(Radius, start, sweep, centreX, top, speedRight, speedTop)) return Radius;
            float from = SmallestRadius, to = Radius;
            for (var i = 0; i < 12; i++)
            {
                var middle = (from + to) / 2f;
                if (Clears(middle, start, sweep, centreX, top, speedRight, speedTop)) from = middle;
                else to = middle;
            }
            return from;
        }

        private static bool Clears(float radius, float start, float sweep, float centreX, float top, float speedRight, float speedTop)
        {
            var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / 2f));
            for (var i = 0; i <= steps; i++)
            {
                var a = (start + sweep * i / steps) * Math.PI / 180.0;
                if (centreX + radius * Math.Cos(a) > speedRight + Air) continue;
                if (top + radius + radius * Math.Sin(a) > speedTop - Air) return false;
            }
            return true;
        }
    }
}
