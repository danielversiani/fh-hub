using System;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// "Estilo das caixas: Clássico | Cartões", on the Home and in Overlays › Layout (the owner, 2026-12-19): one click changes
    /// the look every box follows. Boxes with a look of their own keep it, and are named here, with a button that puts them
    /// back with the rest. On the Home it is one line: the names are in the "i", the button is left to the Layout.
    /// </summary>
    internal sealed class BoxLookSwitch : Stack
    {
        private readonly MainForm _app;
        private readonly Segmented _look = new Segmented(Enum.GetNames(typeof(BoxLookStyle)).Select(n => (n, T.Get("boxlook." + n)))) { AccessibleName = T.Get("boxlook") };
        private readonly TextBlock _others = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Flow _note = new Flow { Centred = true, Gap = Theme.S(10), LineGap = Theme.S(6) };
        private readonly HelpIcon _help = new HelpIcon(T.Get("boxlook.help"));
        private readonly bool _small;

        /// <param name="small">The Home's: a short name beside the choice, and nothing under it.</param>
        public BoxLookSwitch(MainForm app, bool small = false)
        {
            _app = app;
            _small = small;
            Gap = Theme.S(8);
            // The choice goes under its name in a narrow card.
            var row = Add(new Row { Gap = Theme.S(8), Wrap = true });
            row.Add(Parts.Label(T.Get(small ? "boxlook.short" : "boxlook")));
            row.Group();
            row.Add(_look);
            row.Add(_help);
            if (!small)
            {
                _note.Add(_others, Theme.S(150));
                _note.Add(new PillButton(T.Get("boxlook.follow"), PillKind.Ghost, null, (s, e) => MatchAll()), 0);
                Add(_note);
            }
            _look.ValueChanged += (s, e) => Change(style => SharedLook.Set(style, _look.Value == nameof(BoxLookStyle.Cards) ? BoxLookStyle.Cards : BoxLookStyle.Classic));
            Load();
        }

        /// <summary>The look changed here.</summary>
        public event Action? Changed;

        /// <summary>Shows the look in use (it may have changed on the other page, or with the preset).</summary>
        public void Load()
        {
            var style = _app.Settings.Boxes;
            if (style == null) return;
            _look.SetQuietly(style.LookStyle.ToString());
            var others = SharedLook.Others(style, _app.Settings.BoxOptions, _app.DeltaBar.Design);
            // Three names, then how many more.
            var names = string.Join(", ", others.Take(3).Select(k => T.Get("box." + k)));
            if (others.Count > 3) names = T.Format("boxlook.more", names, others.Count - 3);
            var text = others.Count == 0 ? "" : T.Format(style.IsCards ? "boxlook.others.classic" : "boxlook.others.cards", names);
            if (_small)
            {
                _help.Help = text.Length == 0 ? T.Get("boxlook.help") : text + "\n\n" + T.Get("boxlook.help");
                return;
            }
            if (_others.Text != text) _others.Text = text;
            if (_note.Visible != others.Count > 0 || !IsHandleCreated) Show(_note, others.Count > 0);
        }

        /// <summary>Every box in the shared look, with the game-like HUD boxes and a delta bar model picked by hand.</summary>
        private void MatchAll() => Change(style =>
        {
            SharedLook.MakeAllFollow(style, _app.Settings.BoxOptions, _app.DeltaBar.Design);
            _app.ApplyBoxOptions();
            _app.DeltaBar.Touch();
        });

        private void Change(Action<BoxStyle> change)
        {
            var style = _app.Settings.Boxes;
            if (style == null) return;
            change(style);
            style.Clean();
            _app.SaveSettings();
            Load();
            Sizing.Relayout(this);
            Changed?.Invoke();
        }
    }
}
