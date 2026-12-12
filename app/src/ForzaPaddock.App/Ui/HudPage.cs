using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The boxes that stand in for the game's own HUD (the owner, 2026-12-10: "total substituição do hud do
    /// jogo, mas naquele estilo modular"): laps, times, position and compass, in one tab, because the
    /// Overlays part already has eleven and four more would not fit its bar at the narrowest window (the
    /// agent's suggestion). At the top, a button makes a whole HUD preset; under it, chips choose one of the
    /// four boxes, shown with what a box's own tab holds (<see cref="BoxPanel"/>).
    /// </summary>
    internal sealed class HudPage : Page
    {
        /// <summary>The tab's boxes, in the order of their chips (the order of the game's HUD, top to bottom).</summary>
        public static readonly BoxKind[] Kinds = { BoxKind.Laps, BoxKind.Times, BoxKind.Position, BoxKind.Compass };

        private readonly MainForm _app;
        private readonly Card _hero;
        private readonly TextBlock _created = new TextBlock("", Theme.Body(9f), Theme.Accent);
        private readonly Segmented _chips;
        private readonly Dictionary<BoxKind, BoxPanel> _panels = new Dictionary<BoxKind, BoxPanel>();
        private BoxKind _shown = Kinds[0];

        public HudPage(MainForm app) : base(T.Get("hud.page.name"))
        {
            _app = app;
            _hero = Content.Add(new Card(T.Get("hud.page.eyebrow"), T.Get("hud.page.title"), T.Get("hud.page.description")) { Highlight = true });
            var make = _hero.Add(new Row { Gap = Theme.S(8) });
            make.Add(new PillButton(T.Get("hud.page.create"), PillKind.Primary, Theme.Glyph.Add, (s, e) => Create()));
            // Which game settings to turn off, and what cannot be replaced.
            make.Add(new HelpIcon(T.Get("hud.page.create.help")));
            _hero.Add(_created);
            _hero.Show(_created, false);

            // The four boxes: one at a time, with its tab's content under the chips.
            var pick = Content.Add(new Row { Gap = Theme.S(12) });
            pick.Add(new TextBlock(T.Get("hud.page.pick"), Theme.BodySemibold(9.5f), Theme.Muted) { SingleLine = true });
            _chips = pick.Add(new Segmented(Kinds.Select(k => (k.ToString(), T.Get("box." + k)))));
            _chips.SetQuietly(_shown.ToString());
            _chips.ValueChanged += (s, e) =>
            {
                foreach (var kind in Kinds)
                    if (kind.ToString() == _chips.Value) Choose(kind);
            };
            foreach (var kind in Kinds)
            {
                var panel = Content.Add(new BoxPanel(app, kind));
                _panels[kind] = panel;
                Content.Show(panel, kind == _shown);
            }
        }

        /// <summary>Shows one of the four boxes (its chip lit).</summary>
        public void Choose(BoxKind kind)
        {
            if (!_panels.ContainsKey(kind)) return;
            _chips.SetQuietly(kind.ToString());
            if (kind != _shown)
            {
                Content.Show(_panels[_shown], false);
                _shown = kind;
                Content.Show(_panels[kind], true);
            }
            _panels[kind].Entered();
            PerformLayout();
            Content.PerformLayout();
        }

        private void Create()
        {
            var name = _app.CreateHudPreset();
            _created.Text = T.Format("hud.page.created", name);
            _hero.Show(_created, true);
            PerformLayout();
            Content.PerformLayout();
        }

        public override void Entered()
        {
            _panels[_shown].Entered();
        }

        public override void Tick() => _panels[_shown].Tick();
    }
}
