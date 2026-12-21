using System;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>How warm a tyre is, in the words of the tyres box's card.</summary>
    public enum TyreHeat
    {
        /// <summary>No reading.</summary>
        None,
        Cold,
        /// <summary>In the window: the app's own "good" (and the way up to it).</summary>
        Window,
        Hot,
        /// <summary>Where the classic box turns red.</summary>
        VeryHot,
    }

    /// <summary>
    /// The tyres' temperature window (°C), one rule for every look of the tyres box: the classic box's colours (cold under 60,
    /// good up to 105, a warning beyond, red from 120), as words, marks and a headline for the card (the owner, 2026-12-19:
    /// "A caixa de pneus eu não acho que ficou muito boa de entender o que está acontecendo").
    /// </summary>
    public static class TyreWindow
    {
        /// <summary>Under this a tyre is cold.</summary>
        public const float ColdBelow = 60f;
        /// <summary>From here it is hot.</summary>
        public const float HotFrom = 105f;
        /// <summary>From here it is very hot.</summary>
        public const float VeryHotFrom = 120f;
        /// <summary>The card's meter runs from here to <see cref="ScaleTo"/>.</summary>
        public const float ScaleFrom = 30f;
        public const float ScaleTo = 135f;

        public static TyreHeat HeatOf(float celsius) =>
            !(celsius > 0f) ? TyreHeat.None : celsius < ColdBelow ? TyreHeat.Cold : celsius < HotFrom ? TyreHeat.Window
                : celsius < VeryHotFrom ? TyreHeat.Hot : TyreHeat.VeryHot;

        /// <summary>
        /// A temperature as the card writes it, in whole degrees: its word, colour and meter come from this, so 59.6 °C is
        /// "60°" and in the window, never "60°" and cold.
        /// </summary>
        public static float Read(float celsius) => float.IsNaN(celsius) || float.IsInfinity(celsius) ? 0f : (float)Math.Round(celsius, MidpointRounding.AwayFromZero);

        /// <summary>The four tyres as the card writes them.</summary>
        public static WheelSet Read(WheelSet celsius) => new WheelSet(Read(celsius.FrontLeft), Read(celsius.FrontRight), Read(celsius.RearLeft), Read(celsius.RearRight));

        /// <summary>Where a temperature falls on the card's meter, 0–1.</summary>
        public static float Share(float celsius) =>
            float.IsNaN(celsius) ? 0f : Math.Max(0f, Math.Min(1f, (celsius - ScaleFrom) / (ScaleTo - ScaleFrom)));

        /// <summary>
        /// What the card says first: the tyres that need attention and why. The hottest problem wins: the very hot tyres, else
        /// the hot ones, else the cold ones; <see cref="TyreHeat.Window"/> with no tyre when all are fine.
        /// </summary>
        /// <param name="wheels">Which tyres, one bit each in <see cref="WheelSet"/>'s order (1 front left, 2 front right, 4 rear left, 8 rear right).</param>
        public static TyreHeat Headline(WheelSet celsius, out int wheels)
        {
            int veryHot = 0, hot = 0, cold = 0, known = 0;
            for (var i = 0; i < 4; i++)
            {
                var heat = HeatOf(celsius[i]);
                if (heat != TyreHeat.None) known |= 1 << i;
                if (heat == TyreHeat.Cold) cold |= 1 << i;
                if (heat == TyreHeat.Hot) hot |= 1 << i;
                if (heat == TyreHeat.VeryHot) veryHot |= 1 << i;
            }
            wheels = veryHot != 0 ? veryHot : hot != 0 ? hot : cold;
            return veryHot != 0 ? TyreHeat.VeryHot : hot != 0 ? TyreHeat.Hot : cold != 0 ? TyreHeat.Cold : known != 0 ? TyreHeat.Window : TyreHeat.None;
        }
    }
}
