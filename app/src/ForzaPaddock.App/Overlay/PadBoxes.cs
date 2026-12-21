using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// What the controller boxes (2026-12-12) show while the boxes are placed and in the Inputs tab's
    /// examples: the controller when it is read, the game's and the ghost's values when they are live, and a
    /// made-up round of every button otherwise (<see cref="PadDemo"/>).
    /// </summary>
    internal static class PadBoxes
    {
        public static bool Is(BoxKind kind) => kind == BoxKind.Pad || kind == BoxKind.GhostPad;

        /// <summary>
        /// Whether a controller box needs the controller read: the player's when its source is the controller,
        /// and the ghost's when its Auto look follows the controller found (both looks on Auto). The overlays
        /// and the Inputs tab's examples hold the reader by this same rule, so the look matches in both.
        /// </summary>
        public static bool ReadsController(BoxKind kind, BoxOptions options) =>
            options.PadSource == PadSourceChoice.Controller
            && (kind == BoxKind.Pad || (kind == BoxKind.GhostPad && options.GhostPadLook == PadLook.Auto && options.PadLook == PadLook.Auto));

        /// <summary>
        /// Whether a controller box can show the photo DualSense with these options: the player's look or the
        /// ghost's is the photo, or the player's Auto (which the ghost's Auto follows) looks for a controller and
        /// can find a DualSense. The overlay then reads the photo's pictures ahead (<see cref="PadPhotoArt.Warm"/>).
        /// </summary>
        public static bool MayShowPhoto(BoxOptions options) =>
            PadPhotoArt.Shipped
            && (options.PadLook == PadLook.DualSensePhoto || options.GhostPadLook == PadLook.DualSensePhoto
                || (options.PadLook == PadLook.Auto && options.PadSource == PadSourceChoice.Controller));

        /// <summary>
        /// Whether a controller box can show the photo Xbox in that colour (2026-12-15) with these options: the
        /// player's look or the ghost's is that photo, or (the black one) the player's Auto, which picks it for
        /// anything but a DualSense and which the ghost's Auto follows. The overlay then reads its pictures ahead
        /// (<see cref="XboxPhotoArt.Warm"/>).
        /// </summary>
        public static bool MayShowXboxPhoto(BoxOptions options, bool white)
        {
            if (!XboxPhotoArt.Shipped) return false;
            var look = white ? PadLook.XboxPhotoWhite : PadLook.XboxPhotoBlack;
            return options.PadLook == look || options.GhostPadLook == look || (!white && options.PadLook == PadLook.Auto);
        }

        /// <summary>
        /// Puts both boxes' values in <paramref name="into"/>: the player's controller when the hub put it in
        /// <paramref name="live"/> (its source is the controller and one is read), the game's and the ghost's
        /// values of <paramref name="live"/> when <paramref name="driving"/>, else the made-up round at
        /// <paramref name="seconds"/>. Returns whether the values of <paramref name="kind"/>'s box are live.
        /// </summary>
        public static bool Fill(Frame into, Frame live, bool driving, BoxKind kind, BoxOptions options, double seconds)
        {
            bool own;
            if (live.Pad.Source == PadSource.Controller || (driving && live.Pad.Source == PadSource.Game))
            {
                into.Pad = live.Pad;
                own = true;
            }
            else
            {
                into.Pad = Demo(options, seconds);
                own = false;
            }
            var ghost = driving && live.GhostPad.Source == PadSource.Ghost;
            into.GhostPad = ghost ? live.GhostPad : PadDemo.Ghost(seconds);
            return kind == BoxKind.GhostPad ? ghost : own;
        }

        /// <summary>
        /// The made-up controller of the player's box: the family read when the reader runs, else the one its
        /// look names (a DualSense for either DualSense look; an Xbox for Auto and the minimal look, like Auto
        /// with no controller).
        /// </summary>
        public static PadInputs Demo(BoxOptions options, double seconds)
        {
            var family = PadReader.Shared.Family;
            if (family == PadFamily.Unknown) family = options.PadLook.IsDualSense() ? PadFamily.DualSense : PadFamily.Xbox;
            return PadDemo.At(seconds, family);
        }
    }

    /// <summary>
    /// One user's hold on the shared controller reader (<see cref="PadReader.Shared"/>): <see cref="Want"/> at
    /// every tick says whether it is needed now, and the reader is taken or let go only when that changes.
    /// UI thread only.
    /// </summary>
    internal sealed class PadReaderHold
    {
        private bool _held;

        public bool Held => _held;

        public void Want(bool wanted)
        {
            if (wanted == _held) return;
            _held = wanted;
            if (wanted) PadReader.Shared.Use();
            else PadReader.Shared.Release();
        }
    }
}
