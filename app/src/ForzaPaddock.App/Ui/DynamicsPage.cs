using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The car's dynamics (the owner, 2026-12-11: "vamos fazer umas opções pra angulo de drift, uma pra um
    /// radar de força G e outro pra suspensao"): the drift angle, the G-force radar and the suspension in one
    /// tab, because the Overlays part already had twelve (the agent's suggestion, like the HUD tab). Chips
    /// choose one of the three boxes, shown with what a box's own tab holds (<see cref="BoxPanel"/>); under
    /// the G-force radar, a card with the records of the car in use and a button to clear them.
    /// </summary>
    internal sealed class DynamicsPage : Page
    {
        /// <summary>The tab's boxes, in the order of their chips.</summary>
        public static readonly BoxKind[] Kinds = { BoxKind.Drift, BoxKind.GForce, BoxKind.Suspension };

        /// <summary>How often the records card looks at the car in use (the tab ticks ten times a second).</summary>
        private const int RefreshMs = 500;

        private readonly MainForm _app;
        private readonly Segmented _chips;
        private readonly Dictionary<BoxKind, BoxPanel> _panels = new Dictionary<BoxKind, BoxPanel>();
        private readonly Card _records;
        private readonly TextBlock _car = new TextBlock("", Theme.BodySemibold(10.5f), Theme.Text);
        private readonly TextBlock _values = new TextBlock("", Theme.Body(9.25f), Theme.Muted);
        private readonly TextBlock _learning = new TextBlock("", Theme.Body(9.25f), Theme.Muted);
        private BoxKind _shown = Kinds[0];
        private string _recordsShown = "";
        private DateTime _checkedAt = DateTime.MinValue;

        public DynamicsPage(MainForm app) : base(T.Get("dynamics.page.name"))
        {
            _app = app;
            Content.Add(new Card(T.Get("dynamics.page.eyebrow"), T.Get("dynamics.page.title"), T.Get("dynamics.page.description")) { Highlight = true });

            // The three boxes: one at a time, with its tab's content under the chips.
            var pick = Content.Add(new Row { Gap = Theme.S(12) });
            pick.Add(new TextBlock(T.Get("dynamics.page.pick"), Theme.BodySemibold(9.5f), Theme.Muted) { SingleLine = true });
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

            // The G-force radar's records of the car in use, and the button that clears them.
            _records = Content.Add(new Card(T.Get("gforce.records.eyebrow"), T.Get("gforce.records.title"), T.Get("gforce.records.description")));
            _records.Add(_car);
            _records.Add(_values);
            _records.Add(_learning);
            var buttons = _records.Add(new Row { Gap = Theme.S(6) });
            buttons.Add(new PillButton(T.Get("gforce.reset"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => Reset()));
            buttons.Add(new HelpIcon(T.Get("gforce.reset.help")));
            Content.Show(_records, _shown == BoxKind.GForce);
            Refresh(force: true);
        }

        /// <summary>Shows one of the three boxes (its chip lit), and the records card with the G-force radar.</summary>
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
            Content.Show(_records, kind == BoxKind.GForce);
            _panels[kind].Entered();
            if (kind == BoxKind.GForce) Refresh(force: true);
            PerformLayout();
            Content.PerformLayout();
        }

        public override void Entered()
        {
            _panels[_shown].Entered();
            if (_shown == BoxKind.GForce) Refresh(force: true);
        }

        public override void Tick()
        {
            _panels[_shown].Tick();
            if (_shown == BoxKind.GForce && (DateTime.UtcNow - _checkedAt).TotalMilliseconds >= RefreshMs) Refresh(force: false);
        }

        /// <summary>The records of the car in use, from the radar's reading (kept per car on this PC, in gforce.json).</summary>
        private void Refresh(bool force)
        {
            _checkedAt = DateTime.UtcNow;
            var g = _app.Live().GForce;
            string car, values, learning;
            if (g.Car == 0)
            {
                car = T.Get("gforce.records.none");
                values = "";
                learning = "";
            }
            else
            {
                car = T.Format("gforce.records.car", CarLabel(g.Car), Duration(g.DrivingSeconds));
                values = T.Format("gforce.records.values", G(g.Limit), G(g.Right), G(g.Left), G(g.Accel), G(g.Brake));
                learning = g.LimitKnown ? "" : T.Get("gforce.records.learning");
            }
            var shown = car + "|" + values + "|" + learning;
            if (!force && shown == _recordsShown) return;
            _recordsShown = shown;
            _car.Text = car;
            _values.Text = values;
            _learning.Text = learning;
            _records.Show(_values, values.Length > 0);
            _records.Show(_learning, learning.Length > 0);
            _records.PerformLayout();
            Content.PerformLayout();
        }

        /// <summary>The car's name when the app has learned it, else its number.</summary>
        private string CarLabel(int ordinal)
        {
            if (ordinal == SyntheticDrive.DemoCar) return T.Get("gforce.records.demo");
            var name = _app.CarName(ordinal);
            return name.Length > 0 ? name : T.Format("gforce.records.number", ordinal);
        }

        private static string G(float value) => value.ToString("0.00", T.Culture);

        private static string Duration(float seconds)
        {
            if (seconds < 60f) return T.Format("gforce.records.seconds", ((int)seconds).ToString(CultureInfo.InvariantCulture));
            return T.Format("gforce.records.minutes", ((int)(seconds / 60f)).ToString(CultureInfo.InvariantCulture));
        }

        private void Reset()
        {
            if (_app.IsPreview) return;
            var car = _app.Live().GForce.Car;
            if (car == 0)
            {
                Refresh(force: true);
                return;
            }
            if (!Dialogs.Confirm(_app, T.Get("gforce.reset.title"), T.Format("gforce.reset.question", CarLabel(car)), T.Get("gforce.reset.confirm"), danger: true)) return;
            // The car named in the question, even if the game changed car while it was open.
            _app.Hub.ResetGForceCar(car);
            Refresh(force: true);
        }
    }
}
