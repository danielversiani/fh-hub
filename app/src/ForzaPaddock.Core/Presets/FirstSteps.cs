using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The Home's "Primeiros passos" card (item A10 of the UX pass, 2026-12-18; the agent's suggestion): three steps a
    /// player who just installed the app takes, each ticked on its own as it happens. Two are read live each tick
    /// (the game's Data Out arriving; the overlays on, with a box in the setup); the third, the edit mode opened once,
    /// happens on another page, so it is kept here, with whether the card was put away. Part of settings.json since
    /// 2026-12-18: an older file has neither flag, so the card shows, and nothing here is ever written over a value
    /// the player's copy already had.
    /// </summary>
    [DataContract]
    public sealed class FirstSteps
    {
        /// <summary>"Editar caixas" was opened once (MainForm.ToggleEditing).</summary>
        [DataMember(Order = 1)] public bool editOpened;

        /// <summary>The card was put away for good: "Entendi, esconder", or the three steps seen done together.</summary>
        [DataMember(Order = 2)] public bool dismissed;

        /// <summary>The three steps are done at this moment.</summary>
        public bool AllDone(bool receiving, bool overlaysOn) => receiving && overlaysOn && editOpened;

        /// <summary>Whether the card is on the Home now: not put away, and a step still to do.</summary>
        public bool Shown(bool receiving, bool overlaysOn) => !dismissed && !AllDone(receiving, overlaysOn);

        /// <summary>The edit mode was opened: true the first time (the settings are worth writing).</summary>
        public bool MarkEditOpened()
        {
            if (editOpened) return false;
            editOpened = true;
            return true;
        }

        /// <summary>Puts the card away for good: true when it was not yet (the settings are worth writing).</summary>
        public bool Dismiss()
        {
            if (dismissed) return false;
            dismissed = true;
            return true;
        }

        /// <summary>
        /// A tick of the Home: once the three steps are done together, the card is put away for good, so Data Out
        /// stopping later (the game closed) never brings it back. True when that just happened (the settings are
        /// worth writing).
        /// </summary>
        public bool Settle(bool receiving, bool overlaysOn) => !dismissed && AllDone(receiving, overlaysOn) && Dismiss();
    }
}
