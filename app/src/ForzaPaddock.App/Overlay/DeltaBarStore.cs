using System;
using ForzaPaddock.Core.Delta;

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

        public DeltaBarDesign Design => _settings.DeltaBar!;

        /// <summary>The look changed and is not saved yet.</summary>
        public void Touch()
        {
            Design.Clean();
            Changed?.Invoke();
        }

        public void Save()
        {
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
