using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The player's inputs (the owner, 2026-12-12: the controller boxes, one for the player and one for the
    /// ghost): the pedals and steering box and the two controller boxes in one tab, the "Pedais" tab before,
    /// because the Overlays bar has no room for another tab (the agent's suggestion, like the Dynamics tab).
    /// Chips choose one of the three boxes, shown with what a box's own tab holds (<see cref="BoxPanel"/>).
    /// While a controller box's example shows, the app reads the controller, so the example follows it.
    /// </summary>
    internal sealed class CommandsPage : Page
    {
        /// <summary>The tab's boxes, in the order of their chips.</summary>
        public static readonly BoxKind[] Kinds = { BoxKind.Inputs, BoxKind.Pad, BoxKind.GhostPad };

        private readonly MainForm _app;
        private readonly Segmented _chips;
        private readonly Dictionary<BoxKind, BoxPanel> _panels = new Dictionary<BoxKind, BoxPanel>();
        private readonly PadReaderHold _reader = new PadReaderHold();
        private BoxKind _shown = Kinds[0];

        public CommandsPage(MainForm app) : base(T.Get("commands.page.name"))
        {
            _app = app;
            Content.Add(new Card(T.Get("commands.page.eyebrow"), T.Get("commands.page.title"), T.Get("commands.page.description")) { Highlight = true });

            // The three boxes: one at a time, with its tab's content under the chips.
            var pick = Content.Add(new Row { Gap = Theme.S(12) });
            pick.Add(new TextBlock(T.Get("commands.page.pick"), Theme.BodySemibold(9.5f), Theme.Muted) { SingleLine = true });
            _chips = pick.Add(new Segmented(Kinds.Select(k => (k.ToString(), T.Get("commands.page.chip." + k)))));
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

        /// <summary>Shows one of the three boxes (its chip lit).</summary>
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
            HoldReader();
            PerformLayout();
            Content.PerformLayout();
        }

        public override void Entered()
        {
            _panels[_shown].Entered();
            HoldReader();
        }

        public override void Tick()
        {
            HoldReader();
            _panels[_shown].Tick();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            // Leaving the tab lets the controller go (the app's clock only ticks the page in front).
            HoldReader();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _reader.Want(false);
            base.Dispose(disposing);
        }

        /// <summary>
        /// The controller is read while a controller box's example moves on this tab (never in --preview), by
        /// the overlays' own rule (<see cref="PadBoxes.ReadsController"/>): the player's box when its source is
        /// the controller, the ghost's when its Auto look follows the controller found.
        /// </summary>
        private void HoldReader()
        {
            var options = _app.Settings.BoxOptions;
            var wanted = !_app.IsPreview && options != null && _app.Animates(this) && PadBoxes.ReadsController(_shown, options);
            _reader.Want(wanted);
        }
    }
}
