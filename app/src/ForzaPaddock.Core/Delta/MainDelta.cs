using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>Every reference a gap can be to, the session best included (the short tags and names of <see cref="DeltaMainRule"/>).</summary>
    public enum DeltaRef { Session, CarBest, AnyCar, Previous, Imported }

    /// <summary>The main gap and which reference it is to.</summary>
    public sealed class MainGap
    {
        public MainGap(RefGap gap, DeltaRef reference)
        {
            Gap = gap;
            Reference = reference;
        }

        public RefGap Gap { get; }
        public DeltaRef Reference { get; }
        /// <summary>Seconds slower (positive) or faster (negative) than the reference here.</summary>
        public float Delta => Gap.Delta;
        /// <summary>The reference is a whole sprint run, not a lap.</summary>
        public bool IsRun => !Gap.IsLap;
    }

    /// <summary>
    /// The one "main delta" every box that shows a single gap uses (2026-12-21 sweep, T1/T7/T8/T10, sugestão do agente): the HUD
    /// strip, the minimap's estimate, the light and classic speedometers and the delta cards all show the gap the delta bar
    /// draws as its main (biggest) number for the model the player sees, with the bar's decimals and no easing of their own.
    /// The classic models (Ruler, TwoRulers, Marker, Fill, Compact) draw the session best biggest: its gap first, the upper
    /// reference's while the session has no lap here. The cards draw the upper reference first (2026-12-19), the session
    /// best's while that one has none. So the number on any box matches the biggest one on the bar.
    /// </summary>
    public readonly struct DeltaMainRule
    {
        public DeltaMainRule(DeltaTop top, bool upperFirst, int decimals)
        {
            Top = top;
            UpperFirst = upperFirst;
            Decimals = Math.Max(2, Math.Min(3, decimals));
        }

        /// <summary>The bar's upper reference.</summary>
        public DeltaTop Top { get; }
        /// <summary>The upper reference comes before the session best (the cards); false: the session best first (the classic models).</summary>
        public bool UpperFirst { get; }
        /// <summary>The bar's decimals (2 or 3), for every box's delta.</summary>
        public int Decimals { get; }

        /// <summary>The rule of the bar as the player sees it (its design as drawn: the card when it follows the boxes' Cards look).</summary>
        public static DeltaMainRule Of(DeltaBarDesign shown) => new DeltaMainRule(shown.Top, shown.IsCard, shown.decimals);

        /// <summary>
        /// The rule from the kept design and the boxes' look, without making the drawn copy: the bar is a card when its own
        /// model is one, or when it follows the boxes and they are cards (<see cref="DeltaBarDesign.ForBoxes"/>).
        /// </summary>
        public static DeltaMainRule Of(DeltaBarDesign kept, Presets.BoxStyle? boxes) =>
            new DeltaMainRule(kept.Top, kept.IsCard || (boxes != null && !kept.modelPicked && DeltaBarDesign.FollowsCards(boxes)), kept.decimals);

        /// <summary>The default bar's rule (the Ruler, this car's best above).</summary>
        public static DeltaMainRule Default => Of(new DeltaBarDesign());

        /// <summary>The main gap now, or null while neither reference has a lap on this path.</summary>
        public MainGap? Pick(DeltaState s) => Pick(DeltaBarReading.From(s, Top));

        /// <summary>The main gap of a reading the bar already made (the same frame's).</summary>
        public MainGap? Pick(DeltaBarReading r)
        {
            var upper = r.Top == null ? null : new MainGap(r.Top, RefOf(r.TopKind));
            var session = r.Session == null ? null : new MainGap(r.Session, DeltaRef.Session);
            return UpperFirst ? upper ?? session : session ?? upper;
        }

        /// <summary>The reference an upper choice names.</summary>
        public static DeltaRef RefOf(DeltaTop top)
        {
            switch (top)
            {
                case DeltaTop.AnyCar: return DeltaRef.AnyCar;
                case DeltaTop.Previous: return DeltaRef.Previous;
                case DeltaTop.Imported: return DeltaRef.Imported;
                case DeltaTop.CarBest: return DeltaRef.CarBest;
                default: return DeltaRef.Session;
            }
        }

        /// <summary>
        /// The text key of a reference's short tag, for beside a delta number ("vs. sessão"): <c>delta.tag.&lt;DeltaRef&gt;</c>.
        /// Its full name, the one used in menus, titles and labels, is <c>delta.ref.&lt;DeltaRef&gt;</c>.
        /// </summary>
        public static string TagKey(DeltaRef reference) => "delta.tag." + reference;

        /// <summary>The text key of a reference's one name (menus, titles, labels): <c>delta.ref.&lt;DeltaRef&gt;</c>.</summary>
        public static string NameKey(DeltaRef reference) => "delta.ref." + reference;
    }
}
