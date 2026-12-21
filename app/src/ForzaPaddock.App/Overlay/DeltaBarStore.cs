using System;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Overlay
{
    /// <summary>
    /// The delta bar's look, kept in the app's settings. The page changes it in place; the bar over the
    /// game is drawn again at once, and the file is written when the player stops changing it.
    /// </summary>
    internal sealed class DeltaBarStore
    {
        private readonly AppSettings _settings;
        private readonly bool _saves;

        /// <param name="saves">False in --preview: nothing is written to the player's folder.</param>
        public DeltaBarStore(AppSettings settings, bool saves = true)
        {
            _settings = settings;
            _saves = saves;
            if (_settings.DeltaBar == null) _settings.DeltaBar = new DeltaBarDesign();
            _settings.DeltaBar.Clean();
        }

        /// <summary>Raised when the look changed: the bar over the game is drawn again.</summary>
        public event Action? Changed;

        /// <summary>The design as kept: what the file and the presets have.</summary>
        public DeltaBarDesign Design => _settings.DeltaBar!;

        /// <summary>
        /// The design as drawn (2026-12-19): the kept one, or a card in its place while the boxes are cards and the player has
        /// picked no model himself (<see cref="DeltaBarDesign.ForBoxes"/>). Asked for at every picture: the card is made
        /// once, until the design or the boxes' look changes.
        /// </summary>
        public DeltaBarDesign Shown
        {
            get
            {
                var boxes = _settings.Boxes;
                var shown = ShownFor(boxes);
                // The bar's text size (2026-12-20): kept with the boxes' look, as the delta bar's own (BoxKind.Delta), and put
                // on the design drawn at every ask, so a change shows at the next picture.
                shown.TextScale = boxes?.TextSizeOf(BoxKind.Delta) ?? 1f;
                return shown;
            }
        }

        private DeltaBarDesign ShownFor(BoxStyle? boxes)
        {
            if (boxes == null || (!boxes.IsCards && boxes.ownLook == null)) return Design;
            var look = (boxes.LookOf(BoxKind.Delta)?.look ?? boxes.look, boxes.fill, boxes.BackgroundOf(BoxKind.Delta), boxes.BoxOpacityOf(BoxKind.Delta));
            if (_shown == null || !_shownFor.Equals(look))
            {
                _shown = Design.ForBoxes(boxes);
                _shownFor = look;
            }
            return _shown;
        }

        /// <summary>The share of the bar's placed width that is drawn (<see cref="DeltaCardPlace"/>): less than 1 only for the card in its place.</summary>
        public double Share => DeltaCardPlace.Share(Design, Shown);

        private DeltaBarDesign? _shown;
        private (string look, string fill, float background, float whole) _shownFor;

        /// <summary>
        /// Changes what the player sees: the kept design, or the card shown in its place (<see cref="DeltaBarDesign.TakeEdit"/>).
        /// Not saved yet.
        /// </summary>
        public void Edit(Action<DeltaBarDesign> change)
        {
            var shown = Shown;
            change(shown);
            if (!ReferenceEquals(shown, Design)) Design.TakeEdit(shown, _settings.Boxes!);
            Touch();
        }

        /// <summary>The look changed and is not saved yet.</summary>
        public void Touch()
        {
            _shown = null;
            Design.Clean();
            Changed?.Invoke();
        }

        public void Save()
        {
            _shown = null;
            Design.Clean();
            if (_saves) _settings.Save();
            Changed?.Invoke();
        }

        /// <summary>Back to the owner's design, with its defaults.</summary>
        public void Reset()
        {
            _settings.DeltaBar = new DeltaBarDesign();
            Save();
        }
    }
}
