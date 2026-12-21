using System;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>
    /// Where the card that stands in for the player's bar goes (<see cref="DeltaBarDesign.ForBoxes"/>, 2026-12-19): the cards
    /// are taller for their width than the bars, so at the bar's width the card would be a third taller. It keeps the bar's
    /// height instead, narrower, at the same relative place between the screen's sides (a centred bar gives a centred card,
    /// one against a side a card against it), and what the player does to the card is kept as the bar's place, so going from
    /// one look to the other moves nothing. At the default place it is the size of the demo's card.
    /// </summary>
    public static class DeltaCardPlace
    {
        /// <summary>The card is never narrower than this share of the bar's width (a bar with its rows off is very low).</summary>
        public const double MinShare = 0.75;

        /// <summary>The share of the placed width the design drawn takes: 1 for the player's own.</summary>
        public static double Share(DeltaBarDesign kept, DeltaBarDesign shown) =>
            ReferenceEquals(kept, shown) ? 1.0 : Math.Max(MinShare, Math.Min(1.0, kept.Aspect / (double)shown.Aspect));

        /// <summary>
        /// The left edge of a box <paramref name="to"/> wide at the same relative place between the screen's sides as one
        /// <paramref name="from"/> wide at <paramref name="x"/> (all shares of the screen's width).
        /// </summary>
        public static double Left(double x, double from, double to) =>
            from >= 1.0 ? (1.0 - to) / 2.0 : x / (1.0 - from) * (1.0 - to);
    }
}
