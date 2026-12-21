using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// The pedals' trace with only the samples a graph of its size can show (2026-12-19): the box is drawn at every picture,
    /// and most of its cost was lines between samples of the same value or under a pixel apart.
    /// </summary>
    public static class TraceThinning
    {
        /// <summary>
        /// Leaves out a sample inside a flat stretch (it changes nothing), and one in the same slot of time as the one before
        /// it where the line does not bend by more than <paramref name="step"/>. The slots are fixed on the game's clock, so the
        /// same samples stay as the graph moves and the line never shimmers.
        /// </summary>
        /// <param name="slotMs">A slot of time, from the graph's width (a pixel or so); under 1 only the flat stretches go.</param>
        /// <param name="step">The bend (in the values' 0 to 1) too small to see, from the graph's height.</param>
        /// <param name="steering">Whether the steering is drawn too.</param>
        public static InputSample[] Thin(InputSample[] trace, float slotMs, float step, bool steering)
        {
            if (trace.Length < 3) return trace;
            var slot = (uint)Math.Max(1f, slotMs);
            var kept = new List<InputSample>(trace.Length / 2 + 2) { trace[0] };
            for (var i = 1; i < trace.Length - 1; i++)
            {
                var s = trace[i];
                var before = trace[i - 1];
                var after = trace[i + 1];
                var rest = Same(before, s, steering);
                var still = Same(s, after, steering);
                if (rest && still) continue;
                if (rest || still || s.T / slot != before.T / slot || Bends(before, s, after, step, steering)) kept.Add(s);
            }
            kept.Add(trace[trace.Length - 1]);
            return kept.ToArray();
        }

        // Equals, so a missing ghost (NaN) is the same as a missing ghost.
        private static bool Same(InputSample a, InputSample b, bool steering) =>
            a.Throttle == b.Throttle && a.Brake == b.Brake && (!steering || a.Steer == b.Steer) && a.GhostThrottle.Equals(b.GhostThrottle) && a.GhostBrake.Equals(b.GhostBrake);

        private static bool Bends(InputSample a, InputSample b, InputSample c, float step, bool steering) =>
            Bends(a.Throttle, b.Throttle, c.Throttle, step) || Bends(a.Brake, b.Brake, c.Brake, step) || (steering && Bends(a.Steer, b.Steer, c.Steer, step))
            || Bends(a.GhostThrottle, b.GhostThrottle, c.GhostThrottle, step) || Bends(a.GhostBrake, b.GhostBrake, c.GhostBrake, step);

        /// <summary>The middle value against the line between the other two; a ghost that comes or goes there is a bend too.</summary>
        private static bool Bends(float a, float b, float c, float step) =>
            float.IsNaN(b) ? !float.IsNaN(a) || !float.IsNaN(c) : !(Math.Abs(a + c - 2f * b) <= step * 2f);
    }
}
