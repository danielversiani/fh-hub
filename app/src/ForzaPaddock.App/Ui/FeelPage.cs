using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.App.Pad;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The vibration of the controllers, one page (ADR-0043; the owner approved the drawing on 2026-12-23): at the left, still
    /// while the page scrolls, the controller's photo with the parts that vibrate lit, the switch that stops everything, the
    /// overall strength and where the vibration goes; at the right the preset in use and the effects, each a line that opens
    /// its settings. The Xbox (the tablet's too) and the DualSense share the page, chosen at the top. The link, the motors'
    /// tests and the first steps wait in a closed part at the end. It replaced the DualSense and the Xbox pages.
    /// </summary>
    internal sealed class FeelPage : Page, IReveal
    {
        /// <summary>The controller shown last, kept when the window is built again; null before the page was seen.</summary>
        private static bool? _lastXbox;

        private readonly MainForm _app;
        private readonly Action _save;
        private readonly XboxFeelSide _xbox;
        private readonly PadFeelSide _sony;
        private readonly Segmented _device;
        private readonly FeelStage _stage = new FeelStage();
        private readonly FeelPane _pane;
        private readonly FeelPresetsPanel _presets;
        private readonly PillButton _preset;
        private readonly PillButton _discard;
        private readonly PillButton _update;
        private readonly Row _presetRow;
        private FeelSide _side;
        /// <summary>The part of the controller picked on the photo, or -1.</summary>
        private int _pick = -1;
        private bool _presetsOpen;
        /// <summary>A feel preset put its values in: the rows show them again once the page shows with the game behind.</summary>
        private bool _reload;
        private readonly Action _fitPane;

        public FeelPage(MainForm app, XboxLab xbox, TabletOutput tablet, PadLab sony, AppSettings settings, Action save) : base(T.Get("page.feel"))
        {
            _app = app;
            _save = save;
            _device = new Segmented(new[] { ("xbox", T.Get(Edition.Owner ? "feel.device.xboxTablet" : "feel.device.xbox")), ("dualsense", "DualSense") }) { AccessibleName = T.Get("feel.device") };

            // The preset in use: its name opens the list; what changed since is kept or dropped beside it.
            _presetRow = Content.Add(new Row { Gap = Theme.S(8) });
            _preset = _presetRow.Add(new PillButton("", PillKind.Secondary, Theme.Glyph.List, (s, e) => OpenPresets(!_presetsOpen)));
            _presetRow.Spring();
            _discard = _presetRow.Add(new PillButton(T.Get("presets.discard"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => _app.DiscardFeelChanges()));
            _update = _presetRow.Add(new PillButton(T.Get("presets.update"), PillKind.Primary, Theme.Glyph.Check, (s, e) => _app.UpdateFeelPreset()));
            _presets = new FeelPresetsPanel(app, this);
            Content.Add(_presets.Card);
            Content.Show(_presets.Card, false);
            app.FeelApplied += () => _reload = true;

            _xbox = new XboxFeelSide(this, xbox, tablet, settings);
            _sony = new PadFeelSide(this, sony);
            _pane = new FeelPane(_device, _stage);
            foreach (var side in new FeelSide[] { _xbox, _sony })
            {
                Content.Add(side.Body);
                _pane.Add(side.Controls);
                foreach (var row in side.Rows) row.Load();
            }
            _side = _lastXbox ?? (xbox.Feel.live || !sony.Feel.live) ? (FeelSide)_xbox : _sony;
            _fitPane = Pin(_pane, room => _pane.PlaceIn(room));

            _device.SetQuietly(_side.Key);
            _device.ValueChanged += (s, e) => Use(_device.Value == _xbox.Key ? (FeelSide)_xbox : _sony);
            _stage.Picked += Pick;
            ShowSide();
            // The effect that matters most comes open, so the page says at once what a click does.
            _xbox.Rows[0].SetOpen(true);
            _sony.Rows[0].SetOpen(true);
            ShowPreset();
            Idle();
        }

        // It looks for the controller.
        public override bool ReadsAhead => false;

        public override IEnumerable<Control> Beside => new Control[] { _pane };

        public override void Entered()
        {
            _presets.Entered();
            Reload();
            _side.Entered();
            ShowPreset();
            Idle();
        }

        public override void Tick()
        {
            if (_reload && !_app.Game.InFront) Reload();
            if (_presetsOpen) _presets.Tick();
            ShowPreset();
            _side.Tick();
        }

        private void Reload()
        {
            if (!_reload) return;
            _reload = false;
            _xbox.Load();
            _sony.Load();
            Idle();
        }

        // ---- The controller chosen ----

        private void Use(FeelSide side)
        {
            if (_side == side) return;
            _side = side;
            _lastXbox = side == _xbox;
            _pick = -1;
            _device.SetQuietly(side.Key);
            ShowSide();
            side.Entered();
            Idle();
            AutoScrollPosition = Point.Empty;
        }

        private void ShowSide()
        {
            _stage.Xbox = _side == _xbox;
            foreach (var side in new FeelSide[] { _xbox, _sony })
            {
                Content.Show(side.Body, side == _side);
                _pane.Show(side.Controls, side == _side);
            }
            FitPane();
            PerformLayout();
        }

        /// <summary>What is beside the photo took another height.</summary>
        public void FitPane()
        {
            _fitPane();
            _pane.Fit();
        }

        // ---- The effects ----

        /// <summary>Opens an effect's settings and closes the one that was open; the line clicked stays under the mouse.</summary>
        public void Toggle(FeelRow row)
        {
            var before = TopOf(row);
            var open = !row.IsOpen;
            foreach (var other in _side.Rows)
                if (other != row) other.SetOpen(false);
            row.SetOpen(open);
            _pick = -1;
            PerformLayout();
            if (IsHandleCreated)
            {
                var y = -AutoScrollPosition.Y + TopOf(row) - before;
                // And all of it in sight, when it fits.
                var foot = before + row.Height + Theme.S(24) - ClientSize.Height;
                if (open && foot > 0) y += Math.Min(foot, Math.Max(0, before - Theme.S(12)));
                AutoScrollPosition = new Point(0, Math.Max(0, y));
            }
            Idle();
        }

        /// <summary>Where a control is in the page now.</summary>
        private int TopOf(Control c)
        {
            var y = 0;
            for (Control? p = c; p != null && p != this; p = p.Parent) y += p.Top;
            return y;
        }

        /// <summary>A setting changed: the numbers pulled into range, shown and saved.</summary>
        public void Changed(FeelRow row)
        {
            _side.Clean();
            row.Load();
            Idle();
            _save();
        }

        /// <summary>The switch, the overall strength or an output changed.</summary>
        public void Changed()
        {
            Idle();
            _save();
        }

        /// <summary>A part of the controller was picked on the photo: only the effects felt there stay lit; again, all of them.</summary>
        private void Pick(int zone)
        {
            _pick = _pick == zone ? -1 : zone;
            _stage.Stop();
            Idle();
        }

        /// <summary>Lights the photo as the effect lights the motors, while it is tried.</summary>
        public void Play(FeelRow row, Func<long, XboxMotors> at, long ms, Func<long, string> note) => _stage.Play(row.FullName, at, ms, note);

        public void Play(string name, Func<long, XboxMotors> at, long ms, string note) => _stage.Play(name, at, ms, _ => note);

        /// <summary>The photo and its two lines while nothing plays.</summary>
        public void Idle()
        {
            var open = _side.Rows.FirstOrDefault(r => r.IsOpen);
            foreach (var row in _side.Rows) row.Head.Dim = _pick >= 0 && FeelStage.Lights(row.Where)[_pick] <= 0f;
            if (!_side.Live)
            {
                _stage.Show(new float[4], T.Get("feel.still"), T.Get("feel.still.note"));
                return;
            }
            if (_pick >= 0)
            {
                var lights = new float[4];
                lights[_pick] = 0.65f;
                var name = _side.ZoneName(_pick);
                var n = _side.Rows.Count(r => r.On && FeelStage.Lights(r.Where)[_pick] > 0f);
                _stage.Show(lights, name.Substring(0, 1).ToUpper(T.Culture) + name.Substring(1), n == 1 ? T.Get("feel.zone.one") : T.Format("feel.zone.count", n));
                return;
            }
            if (open == null)
            {
                _stage.Show(new float[4], "", T.Get("feel.zone.hint"));
                return;
            }
            _stage.Show(FeelStage.Lights(open.Where).Select(v => v > 0f ? 0.65f : 0f).ToArray(), open.FullName, _side.PlaceName(open.Where));
        }

        // ---- The presets ----

        private void OpenPresets(bool open)
        {
            _presetsOpen = open;
            if (open) _presets.Entered();
            Content.Show(_presets.Card, open);
            PerformLayout();
        }

        private void ShowPreset()
        {
            _preset.Set(T.Format("feel.preset", _app.CurrentFeel.Name));
            var modified = _app.FeelModified;
            if (_update.Enabled == modified && _update.Visible == modified) return;
            _update.Enabled = _discard.Enabled = modified;
            _update.Visible = _discard.Visible = modified;
            _presetRow.PerformLayout();
        }

        /// <summary>For the previews: a controller, one of its effects open (−1: none), the closed part open.</summary>
        internal void Pose(string side, int open, bool link)
        {
            Use(side == _xbox.Key ? (FeelSide)_xbox : _sony);
            for (var i = 0; i < _side.Rows.Count; i++)
                if (_side.Rows[i].IsOpen != (i == open)) Toggle(_side.Rows[i]);
            if (link)
                foreach (var section in _side.Body.Shown.OfType<Card>().SelectMany(c => c.Shown).OfType<SectionHeader>().ToList()) section.SetOpen(true);
        }

        /// <summary>For the previews: a setting changed (nothing is saved), or the presets' list open.</summary>
        internal void PoseTop(bool changed, bool presets)
        {
            if (changed)
            {
                _side.Rows[0].On = !_side.Rows[0].On;
                Changed(_side.Rows[0]);
            }
            if (presets) OpenPresets(true);
        }

        /// <summary>For the previews: every part of the photo lit, as in a test, with nothing sent to a controller.</summary>
        internal void PoseLit() => _stage.Play("", _ => new XboxMotors(1f, 1f, 1f, 1f), 60000, _ => "");

        /// <summary>For the check of the clicks: the effects of the controller shown, and the photo.</summary>
        internal IReadOnlyList<FeelRow> RowsShown => _side.Rows;

        internal FeelStage Stage => _stage;

        // ---- The settings search ----

        public void Reveal(Control target)
        {
            for (Control? c = target; c != null && c != this; c = c.Parent)
            {
                if (c == _presets.Card && !_presetsOpen) OpenPresets(true);
                if (c == _xbox.Body || c == _xbox.Controls) Use(_xbox);
                if (c == _sony.Body || c == _sony.Controls) Use(_sony);
                if (c is FeelRow row && !row.IsOpen) Toggle(row);
            }
        }
    }

    /// <summary>One controller's part of the vibration page: what goes beside the photo and its effects.</summary>
    internal abstract class FeelSide
    {
        protected readonly FeelPage Page;

        protected FeelSide(FeelPage page, string key, string name)
        {
            Page = page;
            Key = key;
            // The settings search says which controller a row is of by this.
            Body = new Stack { Gap = Theme.S(16), Tag = name };
            Controls = new Stack { Gap = Theme.S(8), Tag = name };
        }

        public string Key { get; }

        /// <summary>The cards of effects, and the closed part with the link and the tests.</summary>
        public Stack Body { get; }

        /// <summary>The switch, the overall strength and the outputs.</summary>
        public Stack Controls { get; }

        public List<FeelRow> Rows { get; } = new List<FeelRow>();

        /// <summary>The vibration is on.</summary>
        public abstract bool Live { get; }

        /// <summary>The part of the controller, in the middle of a sentence ("gatilho esquerdo").</summary>
        public abstract string ZoneName(int zone);

        /// <summary>Where an effect is felt, in words.</summary>
        public string PlaceName(XboxMotors where)
        {
            var on = FeelStage.Lights(where).Select((v, i) => (v, i)).Where(p => p.v > 0f).Select(p => p.i).ToList();
            if (on.Count == 1) return ZoneName(on[0]);
            var body = T.Get("feel.zone." + Key + ".body");
            return on.Count == 2 ? body : T.Format("feel.zone.and", ZoneName(FeelStage.RightTrigger), body);
        }

        public abstract void Clean();

        public abstract void Load();

        public abstract void Entered();

        public abstract void Tick();

        protected Card Group(string title, IEnumerable<FeelRow> rows)
        {
            var card = Body.Add(new Card("", title) { Gap = Theme.S(1), HeadGap = Theme.S(6) });
            foreach (var row in rows)
            {
                card.Add(row);
                Rows.Add(row);
            }
            return card;
        }

        /// <summary>The closed part at the end: the link, the tests of the motors and the first steps.</summary>
        protected SectionHeader Closed(out Card card)
        {
            var into = Body.Add(new Card { Gap = Theme.S(10) });
            card = into;
            var section = into.Add(new SectionHeader(into, T.Get("feel.link"), open: false) { Bare = true });
            section.Toggled += (s, e) =>
            {
                Sizing.Relayout(into);
                LinkToggled();
            };
            return section;
        }

        protected virtual void LinkToggled()
        {
        }

        protected static void Say(TextBlock block, string text, Color colour)
        {
            if (block.Text == text && block.ForeColor == colour) return;
            block.Text = text;
            block.ForeColor = colour;
            block.Parent?.PerformLayout();
            block.Invalidate();
        }

        protected static string Percent(float v) => v.ToString("0", T.Culture) + "%";
    }

    /// <summary>
    /// What stays beside the page: the controller chosen, its photo and its switches. At the left when the window is wide; over
    /// the page, lower and with the photo beside the switches, when it is not. The photo gives in when the window is low.
    /// </summary>
    internal sealed class FeelPane : Stack
    {
        private readonly Card _card = new Card { Gap = Theme.S(8) };
        private readonly Split _split;
        private readonly Segmented _device;
        private int _most;

        public FeelPane(Segmented device, FeelStage stage)
        {
            _device = device;
            Padding = new Padding(Theme.S(24), Theme.S(4), 0, Theme.S(8));
            _split = new Split(stage);
            base.Add(_card);
            _card.Padding = new Padding(Theme.S(18), Theme.S(16), Theme.S(18) + Theme.CardShadow, Theme.S(12) + Theme.CardShadow);
            _card.Add(device);
            _card.Add(_split);
        }

        public new T Add<T>(T controls) where T : Control => _split.AddPart(controls);

        public new void Show(Control controls, bool shown) => _split.ShowPart(controls, shown);

        /// <summary>The side it docks to in this room, and how much of it it takes.</summary>
        public (DockStyle side, int size) PlaceIn(Size room)
        {
            var wide = room.Width >= Theme.S(860);
            _split.Beside = !wide;
            Padding = new Padding(Theme.S(24), Theme.S(4), wide ? 0 : Theme.S(24), Theme.S(8));
            _most = room.Height;
            if (wide)
            {
                var width = Math.Max(Theme.S(316), Math.Min(Theme.S(440), (int)(room.Width * 0.38f)));
                Shrink(width);
                return (DockStyle.Left, width);
            }
            _split.StageRoom = Theme.S(196);
            // As wide as the cards under it, which leave room for the page's scroll bar.
            Padding = new Padding(Theme.S(24), Theme.S(4), Theme.S(24) + SystemInformation.VerticalScrollBarWidth, Theme.S(8));
            return (DockStyle.Top, HeightFor(room.Width));
        }

        /// <summary>The photo gets what the switches leave.</summary>
        private void Shrink(int width)
        {
            var around = Padding.Vertical + _card.Padding.Vertical + _device.HeightFor(0) + _card.Gap;
            _split.StageRoom = Math.Max(Theme.S(120), _most - around - _split.PartsHeight(width - Padding.Horizontal - _card.Padding.Horizontal) - Theme.S(8));
        }

        /// <summary>Another controller is shown: its switches may take another height.</summary>
        public void Fit()
        {
            if (!_split.Beside && _most > 0 && Width > 0) Shrink(Width);
            PerformLayout();
            _card.PerformLayout();
            _split.PerformLayout();
        }

        /// <summary>The photo, and under it or beside it what goes with it.</summary>
        private sealed class Split : Surface, IMeasure
        {
            private readonly FeelStage _stage;
            private readonly List<Control> _parts = new List<Control>();
            private readonly HashSet<Control> _hidden = new HashSet<Control>();

            public Split(FeelStage stage)
            {
                _stage = stage;
                Controls.Add(stage);
            }

            public bool Beside { get; set; }

            /// <summary>The most height the photo may take.</summary>
            public int StageRoom { get; set; } = Theme.S(300);

            public T AddPart<T>(T part) where T : Control
            {
                _parts.Add(part);
                part.BackColor = BackColor;
                Controls.Add(part);
                return part;
            }

            public void ShowPart(Control part, bool shown)
            {
                if (shown) _hidden.Remove(part);
                else _hidden.Add(part);
                part.Visible = shown;
            }

            protected override void OnBackColorChanged(EventArgs e)
            {
                base.OnBackColorChanged(e);
                foreach (Control c in Controls) c.BackColor = BackColor;
            }

            private IEnumerable<Control> Showing => _parts.Where(p => !_hidden.Contains(p));

            private static int Gap => Theme.S(20);

            private static int StageWidth(int width) => (int)(width * 0.42f);

            /// <summary>The tallest of the two controllers' switches, so the photo keeps its size from one to the other.</summary>
            public int PartsHeight(int width) => Tallest(_parts, width);

            private int Tallest(IEnumerable<Control> parts, int width) =>
                parts.Select(p => Sizing.HeightFor(p, Beside ? width - StageWidth(width) - Gap : width)).DefaultIfEmpty(0).Max();

            private int StageHeight(int width) => Math.Min(StageRoom, _stage.HeightFor(width));

            public int HeightFor(int width) => Beside
                ? Math.Max(StageHeight(StageWidth(width)), Tallest(Showing, width))
                : StageHeight(width) + Theme.S(4) + Tallest(Showing, width);

            protected override void OnLayout(LayoutEventArgs e)
            {
                var w = ClientSize.Width;
                if (w <= 0) return;
                if (Beside)
                {
                    var stage = StageWidth(w);
                    _stage.SetBounds(0, 0, stage, StageHeight(stage));
                    foreach (var part in Showing) part.SetBounds(stage + Gap, 0, w - stage - Gap, Sizing.HeightFor(part, w - stage - Gap));
                    return;
                }
                var h = StageHeight(w);
                _stage.SetBounds(0, 0, w, h);
                foreach (var part in Showing) part.SetBounds(0, h + Theme.S(4), w, Sizing.HeightFor(part, w));
            }
        }
    }
}
