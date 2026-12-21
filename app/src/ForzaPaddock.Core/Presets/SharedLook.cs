using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The one-click switch between the classic boxes and the cards (the owner, 2026-12-19): it sets the look every box
    /// follows. A box the player gave a look of its own keeps it; <see cref="Others"/> tells which, and
    /// <see cref="MakeAllFollow"/> puts them back with the rest.
    /// </summary>
    public static class SharedLook
    {
        public static void Set(BoxStyle boxes, BoxLookStyle look) => boxes.look = look.ToString();

        /// <summary>
        /// The boxes drawn in the other look than the shared one by the player's own choice: a look given to the box, the
        /// game-like look of the laps, times and position boxes (no card, whatever the shared look), or a delta bar model
        /// picked by hand.
        /// </summary>
        public static IReadOnlyList<BoxKind> Others(BoxStyle boxes, BoxOptions? options = null, DeltaBarDesign? delta = null)
        {
            var others = new List<BoxKind>();
            foreach (BoxKind kind in Enum.GetValues(typeof(BoxKind)))
                if (IsOther(kind, boxes, options, delta)) others.Add(kind);
            return others;
        }

        private static bool IsOther(BoxKind kind, BoxStyle boxes, BoxOptions? options, DeltaBarDesign? delta)
        {
            if (kind == BoxKind.Delta && delta != null && delta.modelPicked) return delta.IsCard != boxes.IsCards;
            if (boxes.LookOf(kind)?.look != null && boxes.ForBox(kind).LookStyle != boxes.LookStyle) return true;
            return boxes.IsCards && options != null && LikeTheGame(kind, options);
        }

        private static bool LikeTheGame(BoxKind kind, BoxOptions options)
        {
            switch (kind)
            {
                case BoxKind.Laps: return options.LapsLook == HudLook.Legacy;
                case BoxKind.Times: return options.TimesLook == HudLook.Legacy;
                case BoxKind.Position: return options.PositionLook == HudLook.Legacy;
                default: return false;
            }
        }

        /// <summary>
        /// Every box takes the shared look again; the rest of what a box has of its own (colours, font) stays. The boxes
        /// <see cref="Others"/> names for another reason come along too: the game-like look goes back to the app's, and the
        /// delta bar follows the boxes once more (its model stays for the classic look, unless it is a card).
        /// </summary>
        public static void MakeAllFollow(BoxStyle boxes, BoxOptions? options = null, DeltaBarDesign? delta = null)
        {
            var others = Others(boxes, options, delta);
            foreach (BoxKind kind in Enum.GetValues(typeof(BoxKind)))
                if (boxes.LookOf(kind)?.look != null) boxes.SetLook(kind, own => own.look = null);
            foreach (var kind in others)
            {
                var app = nameof(HudLook.Paddock);
                if (kind == BoxKind.Laps && options != null && boxes.IsCards) options.lapsLook = app;
                if (kind == BoxKind.Times && options != null && boxes.IsCards) options.timesLook = app;
                if (kind == BoxKind.Position && options != null && boxes.IsCards) options.positionLook = app;
                if (kind != BoxKind.Delta || delta == null) continue;
                delta.modelPicked = false;
                if (delta.IsCard) delta.model = nameof(DeltaModel.Ruler);
            }
        }
    }
}
