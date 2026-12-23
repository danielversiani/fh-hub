using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>Overlays: load the preset, place the boxes, choose which boxes, and the presets.</summary>
    internal sealed class OverlaysPage : Page
    {
        private readonly MainForm _app;
        private readonly Card _current = new Card(T.Get("layout.now"));
        private readonly StatusPill _state = new StatusPill();
        /// <summary>How many boxes the preset has, of all the app has ("13/26", the demo of 2026-12-19).</summary>
        private readonly BigNumber _count = new BigNumber(label: T.Get("layout.now.label"));
        private readonly TextBlock _name = Parts.Number("", points: 15f);
        private readonly TextBlock _about = new TextBlock("", Theme.Body(9.25f), Theme.TextSoft);
        private readonly PillButton _demo;
        private readonly TextBlock _editHelp = new TextBlock(T.Get("help.edit"), Theme.Body(9f), Theme.Accent);
        /// <summary>The arrow keys while editing (item A8 of the UX pass, 2026-12-18).</summary>
        private readonly TextBlock _editKeys = new TextBlock(T.Get("help.edit.keys"), Theme.Body(9f), Theme.Muted);
        /// <summary>The edit grid's options (the owner, 2026-12-15), under the help while the boxes are placed.</summary>
        private readonly Stack _gridRows = new Stack { Gap = Theme.S(2) };
        private readonly CheckRow _gridShow = new CheckRow(T.Get("grid.show")) { Help = T.Get("grid.show.help") };
        private readonly CheckRow _gridSnap = new CheckRow(T.Get("grid.snap")) { Help = T.Get("grid.snap.help") };
        private readonly ChoiceRow _gridSize = new ChoiceRow(T.Get("grid.size"),
            GridSnap.SizeChoices.Select(n => (n.ToString(CultureInfo.InvariantCulture), T.Format("grid.size.px", n)))) { Help = T.Get("grid.size.help") };
        private readonly Card _boxes = new Card(T.Get("overlays.boxes.eyebrow"), T.Get("overlays.boxes.title"), T.Get("overlays.boxes.description"));
        private readonly Dictionary<BoxKind, Toggle> _toggles = new Dictionary<BoxKind, Toggle>();
        private readonly Card _presets = new Card(T.Get("overlays.presets.eyebrow"), T.Get("overlays.presets.title"), T.Get("overlays.presets.description"));
        // Its eyebrow is not "Estilo das caixas" again (A13 of the 2026-12-21 sweep): the switch inside already starts with it.
        private readonly Card _style = new Card(T.Get("layout.style.eyebrow"), T.Get("layout.style.title"), T.Get("layout.style.description"));
        private readonly BoxStyleRows _styleRows;
        private readonly BoxLookSwitch _lookSwitch;
        private readonly StatusPill _obsState = new StatusPill();
        private readonly Card _obs = new Card(T.Get("obs.eyebrow"), T.Get("obs.title"), T.Get("obs.description"));
        private readonly Toggle _obsOn = new Toggle(T.Get("obs.on"), T.Get("obs.on.description"));
        private readonly Toggle _onScreen = new Toggle(T.Get("obs.screen"), T.Get("obs.screen.description"));
        private readonly Toggle _network = new Toggle(T.Get("obs.network"), T.Get("obs.network.description"));
        private readonly ChoiceRow _canvas = new ChoiceRow(T.Get("obs.canvas"), new[]
        {
            ("1280x720", "1280 × 720 (16:9)"), ("1920x1080", "1920 × 1080 (16:9)"), ("2560x1440", "2560 × 1440 (16:9)"),
            ("2560x1080", "2560 × 1080 (21:9)"), ("3440x1440", "3440 × 1440 (21:9)"), ("3840x1600", "3840 × 1600 (21:9)"),
            ("3840x1080", "3840 × 1080 (32:9)"), ("5120x1440", "5120 × 1440 (32:9)"),
        });
        private readonly TextBlock _obsStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _obsRates = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Stack _links = new Stack { Gap = Theme.S(6), Ruled = true };
        // A slider sends many changes a second: the settings file is written once they stop.
        private readonly Timer _saveTimer = new Timer { Interval = 400 };
        private bool _loading;
        /// <summary>The player's pictures (2026-12-14): chips choose one of the four boxes, shown like a box's own tab.</summary>
        private readonly Segmented _pictureChips;
        private readonly Dictionary<BoxKind, BoxPanel> _pictures = new Dictionary<BoxKind, BoxPanel>();
        private BoxKind _picture = BoxKind.Image;
        /// <summary>
        /// Each preset's key field and the line beside it (a player's suggestion, passed on by the owner on 2026-12-14),
        /// made again with the list.
        /// </summary>
        private readonly List<(Preset preset, TextBlock status)> _keys = new List<(Preset, TextBlock)>();
        /// <summary>A key just refused for a preset, and why: shown until that preset's key changes or the page is left.</summary>
        private readonly Dictionary<Preset, string> _refused = new Dictionary<Preset, string>();
        private TextBlock? _nextKeyStatus;
        private string _nextRefused = "";
        /// <summary>The edit mode's key (A5 of the 2026-12-21 sweep), beside the edit button, and why it was refused.</summary>
        private readonly HotkeyField _editKey = new HotkeyField();
        private readonly TextBlock _editKeyStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private string _editRefused = "";
        /// <summary>Each preset's controller shortcut field and the line beside it (the owner, 2026-12-14), made again with the list.</summary>
        private readonly List<(Preset? preset, PadShortcutField field, TextBlock status)> _pads = new List<(Preset?, PadShortcutField, TextBlock)>();
        /// <summary>A controller shortcut just refused for a preset, and why (null: the next preset's), until it changes or the page is left.</summary>
        private readonly Dictionary<Preset, string> _padRefused = new Dictionary<Preset, string>();
        private string _nextPadRefused = "";

        public OverlaysPage(MainForm app) : base(T.Get("tab.layout"))
        {
            _app = app;
            Content.Add(_current);
            _current.AddCorner(_state);
            var now = _current.Add(new Flow { Gap = Theme.S(28) });
            now.Add(_count, Theme.S(230), 0.5f);
            var preset = new Stack { Gap = Theme.S(6) };
            preset.Add(_name);
            preset.Add(_about);
            now.Add(preset, Theme.S(300));
            // The switch and the edit mode are on the bar at the window's top (PresetChips, 2026-12-22): here, the edit mode's key
            // (A5 of the 2026-12-21 sweep, none by default: it starts and ends the editing from the game) and the test.
            var editKey = _current.Add(new Row { Gap = Theme.S(10), Wrap = true });
            editKey.Add(new TextBlock(T.Get("edit.hotkey"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            editKey.Add(_editKey);
            editKey.Add(new HelpIcon(T.Get("edit.hotkey.help")));
            _demo = editKey.Add(new PillButton(T.Get("button.demo"), PillKind.Ghost, Theme.Glyph.Game, (s, e) => _app.ToggleDemo()));
            _current.Add(_editKeyStatus);
            _editKey.Value = _app.Settings.EditHotkey;
            _editKey.ValueChanged += (s, e) =>
            {
                _editRefused = _app.SetEditHotkey(_editKey.Value);
                if (_editRefused.Length > 0) _editKey.Value = _app.Settings.EditHotkey;
                RefreshKeys();
            };
            _current.Add(_editHelp);
            _current.Show(_editHelp, false);
            _current.Add(_editKeys);
            _current.Show(_editKeys, false);
            // The edit grid (2026-12-15): shown with the help, while the boxes are placed; the overlays follow at once.
            _gridRows.Add(_gridShow);
            _gridRows.Add(_gridSnap);
            _gridRows.Add(_gridSize);
            _current.Add(_gridRows);
            _current.Show(_gridRows, false);
            _gridShow.CheckedChanged += (s, e) => ChangeGrid(() => _app.Settings.EditGrid = _gridShow.Checked);
            _gridSnap.CheckedChanged += (s, e) => ChangeGrid(() => _app.Settings.EditSnap = _gridSnap.Checked);
            _gridSize.ValueChanged += (s, e) => ChangeGrid(() => _app.Settings.EditGridSize = int.Parse(_gridSize.Value, CultureInfo.InvariantCulture));
            LoadGrid();

            // Two columns of switches, one in a narrow window (the demo of 2026-12-19): read down, then the other.
            Content.Add(_boxes);
            var sides = _boxes.Add(new Columns { Gap = Theme.S(32), StackBelow = Theme.S(640) });
            var left = sides.Add(new Stack { Gap = Theme.S(10) });
            var right = sides.Add(new Stack { Gap = Theme.S(10) });
            var kinds = (BoxKind[])Enum.GetValues(typeof(BoxKind));
            foreach (var kind in kinds)
            {
                var toggle = (Array.IndexOf(kinds, kind) < (kinds.Length + 1) / 2 ? left : right).Add(new Toggle(T.Get("box." + kind), T.Get("boxinfo." + kind)));
                var k = kind;
                toggle.CheckedChanged += (s, e) => _app.SetBox(k, toggle.Checked);
                _toggles[kind] = toggle;
            }
            // Then the presets: what the two cards above make, kept (the demo's order).
            Content.Add(_presets);
            // The boxes' shared look: the one-click choice first, then its options.
            Content.Add(_style);
            _lookSwitch = _style.Add(new BoxLookSwitch(app));
            _lookSwitch.Changed += () =>
            {
                _loading = true;
                _styleRows!.Load();
                _loading = false;
                if (_pictures.TryGetValue(_picture, out var shown)) shown.RedrawExample();
            };
            _styleRows = new BoxStyleRows(() => _app.Settings.Boxes!, () =>
            {
                _saveTimer.Stop();
                _saveTimer.Start();
                // The picture's example below is still (it draws itself again only when a picture changes): it follows
                // the background and the whole box's opacity at once, as the other examples do at their next step.
                if (_pictures.TryGetValue(_picture, out var shown)) shown.RedrawExample();
            }, c => _style.Add(c), backgroundOpacity: false, text: true, look: false);
            // Back to the default look (A10 of the 2026-12-21 sweep), asked first: the shared background and text only.
            _style.Add(new Row()).Add(new PillButton(T.Get("look.reset"), PillKind.Ghost, Theme.Glyph.Undo, (s, e) => ResetSharedLook()));
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };

            AddObs();

            // The player's pictures (a player's suggestion, passed on by the owner on 2026-12-14), here under the
            // background they can show, as the Overlays bar has no room for another tab (the agent's suggestion).
            // Chips choose one of the four boxes, shown with what a box's own tab holds (BoxPanel.Image.cs).
            var pictures = Content.Add(new Card(T.Get("images.eyebrow"), T.Get("images.title"), T.Get("images.description")));
            var pick = pictures.Add(new Row { Gap = Theme.S(12) });
            pick.Add(Parts.Label(T.Get("images.choose")));
            _pictureChips = pick.Add(new Segmented(ImageBoxes.Kinds.Select(k => (k.ToString(), T.Get("box." + k)))));
            _pictureChips.SetQuietly(_picture.ToString());
            _pictureChips.ValueChanged += (s, e) =>
            {
                foreach (var kind in ImageBoxes.Kinds)
                    if (kind.ToString() == _pictureChips.Value) ChoosePicture(kind);
            };
            foreach (var kind in ImageBoxes.Kinds)
            {
                var panel = Content.Add(new BoxPanel(app, kind));
                _pictures[kind] = panel;
                Content.Show(panel, kind == _picture);
            }

            _app.PresetsChanged += Follow;
            // The feel presets' names, for each preset's link (2026-12-15).
            _app.FeelListChanged += Follow;
            Rebuild();
        }

        /// <summary>
        /// The shared look back to the app's (A10 of the 2026-12-21 sweep), after a question: the background (kind, colours,
        /// fill, border, bar, corners, the whole box's opacity) and the text (font, colour, shadow). The style (Classic or
        /// Cards), the background opacity kept for the boxes that never had their own, and each box's own look, opacity and
        /// picture stay as they are.
        /// </summary>
        private void ResetSharedLook()
        {
            if (!Dialogs.Confirm(FindForm(), T.Get("look.reset"), T.Get("look.reset.layout.question"), T.Get("look.reset.yes"))) return;
            var style = _app.Settings.Boxes ??= BoxStyle.Standard();
            var fresh = BoxStyle.Standard();
            style.fill = fresh.fill;
            style.colour = fresh.colour;
            style.gradient = fresh.gradient;
            style.colour2 = fresh.colour2;
            style.border = fresh.border;
            style.borderWidth = fresh.borderWidth;
            style.borderColour = fresh.borderColour;
            style.stripe = fresh.stripe;
            style.corner = fresh.corner;
            style.boxOpacity = fresh.boxOpacity;
            style.font = fresh.font;
            style.textColour = fresh.textColour;
            style.textShadow = fresh.textShadow;
            style.shadowColour = fresh.shadowColour;
            style.shadowDistance = fresh.shadowDistance;
            style.Clean();
            _loading = true;
            _styleRows.Load();
            _loading = false;
            _app.SaveSettings();
            if (_pictures.TryGetValue(_picture, out var shown)) shown.RedrawExample();
        }

        /// <summary>The boxes in OBS: the switch, the addresses and the scene.</summary>
        private void AddObs()
        {
            Content.Add(_obs);
            _obs.AddCorner(_obsState);
            _obs.Add(_obsOn);
            _obs.Add(_obsStatus);
            _obs.Add(_obsRates);
            _obs.Add(_links);
            _obs.Add(_canvas);
            _obs.Add(_onScreen);
            _obs.Add(_network);
            _obs.Add(new TextBlock(T.Get("obs.howto"), Theme.Body(9f), Theme.Muted));
            _obsOn.CheckedChanged += (s, e) => ChangeObs(() => _app.Settings.ObsOn = _obsOn.Checked);
            _network.CheckedChanged += (s, e) => ChangeObs(() => _app.Settings.ObsNetwork = _network.Checked);
            _onScreen.CheckedChanged += (s, e) => ChangeObs(() => _app.Settings.BoxesOnScreen = _onScreen.Checked);
            _canvas.ValueChanged += (s, e) => ChangeObs(() =>
            {
                var size = _canvas.Value.Split('x');
                _app.Settings.ObsWidth = int.Parse(size[0], CultureInfo.InvariantCulture);
                _app.Settings.ObsHeight = int.Parse(size[1], CultureInfo.InvariantCulture);
            });
        }

        public override void Entered()
        {
            _refused.Clear();
            _nextRefused = "";
            _editRefused = "";
            _editKey.Value = _app.Settings.EditHotkey;
            _padRefused.Clear();
            _nextPadRefused = "";
            _loading = true;
            _styleRows.Load();
            _lookSwitch.Load();
            _obsOn.SetQuietly(_app.Settings.ObsOn);
            _network.SetQuietly(_app.Settings.ObsNetwork);
            _onScreen.SetQuietly(_app.Settings.BoxesOnScreen);
            _canvas.SetQuietly(_app.Settings.ObsWidth.ToString(CultureInfo.InvariantCulture) + "x" + _app.Settings.ObsHeight.ToString(CultureInfo.InvariantCulture));
            LoadGrid();
            _loading = false;
            _pictures[_picture].Entered();
            if (_stale) Rebuild();
            Links();
            Tick();
        }

        /// <summary>Shows one of the four picture boxes (its chip lit).</summary>
        public void ChoosePicture(BoxKind kind)
        {
            if (!_pictures.ContainsKey(kind)) return;
            _pictureChips.SetQuietly(kind.ToString());
            if (kind != _picture)
            {
                Content.Show(_pictures[_picture], false);
                _picture = kind;
                Content.Show(_pictures[kind], true);
            }
            _pictures[kind].Entered();
            PerformLayout();
            Content.PerformLayout();
        }

        /// <summary>The edit grid's saved options on the rows and on the overlays (an old or edited size becomes the default).</summary>
        private void LoadGrid()
        {
            var s = _app.Settings;
            s.EditGridSize = GridSnap.CleanSize(s.EditGridSize);
            _gridShow.SetQuietly(s.EditGrid);
            _gridSnap.SetQuietly(s.EditSnap);
            _gridSize.SetQuietly(s.EditGridSize.ToString(CultureInfo.InvariantCulture));
            _app.Overlay.SetGrid(s.EditGrid, s.EditSnap, s.EditGridSize);
        }

        /// <summary>An edit grid option changed: the grid on the screen follows at once, the file is written in a moment.</summary>
        private void ChangeGrid(Action change)
        {
            if (_loading) return;
            change();
            var s = _app.Settings;
            _app.Overlay.SetGrid(s.EditGrid, s.EditSnap, s.EditGridSize);
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void ChangeObs(Action change)
        {
            if (_loading) return;
            change();
            _app.SaveSettings();
            _app.ApplyObs();
            Links();
        }

        /// <summary>The links to paste in OBS: all the boxes in their places, and each box of the preset alone.</summary>
        private void Links()
        {
            _links.Clear();
            var server = _app.ObsServer;
            if (!_app.Settings.ObsOn)
            {
                _obsStatus.Text = T.Get("obs.off");
            }
            else if (server == null && _app.IsPreview)
            {
                // The --preview pictures start no server: the address it would have, not a made-up error.
                _obsStatus.Text = T.Format("obs.running", "http://127.0.0.1:" + _app.Settings.ObsPort.ToString(CultureInfo.InvariantCulture));
            }
            else if (server == null || !server.Running)
            {
                _obsStatus.Text = server?.Error == "busy" ? T.Format("obs.busy", _app.Settings.ObsPort) : T.Format("obs.error", server?.Error ?? "");
            }
            else
            {
                _obsStatus.Text = T.Format("obs.running", server.Url(""));
                Link(T.Get("obs.layout"), server.Url("/layout"));
                foreach (var b in _app.Setup.Boxes)
                    if (b.KindValue.HasValue) Link(T.Get("box." + b.KindValue.Value), server.Url("/box/" + Overlay.OverlayManager.ObsId(b.KindValue.Value)));
            }
            PerformLayout();
        }

        private void Link(string name, string url)
        {
            var row = _links.Add(new Row { Gap = Theme.S(10), Ruled = true });
            row.Add(new TextBlock(name, Theme.BodySemibold(9.5f)) { SingleLine = true }, fill: true);
            row.Add(new CodeBox(url) { AccessibleName = url }, fill: true);
            PillButton? copy = null;
            copy = row.Add(new PillButton(T.Get("obs.copy"), PillKind.Secondary, null, (s, e) =>
            {
                try
                {
                    Clipboard.SetText(url);
                    copy!.Set(T.Get("obs.copied"));
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    // The clipboard is busy: the link is on the screen to copy by hand.
                }
            }));
        }

        public override void Tick()
        {
            var loaded = _app.Overlay.Loaded;
            var editing = _app.Overlay.Editing;
            // The light is for what is on, not for the page's first card (2026-12-22).
            _current.Highlight = loaded || editing;
            if (_editHelp.Visible != editing) _current.Show(_editHelp, editing);
            if (_editKeys.Visible != editing) _current.Show(_editKeys, editing);
            if (_gridRows.Visible != editing) _current.Show(_gridRows, editing);
            _demo.Set(_app.Hub.DemoOn ? T.Get("button.demoStop") : T.Get("button.demo"));
            var description = editing ? T.Get("overlays.current.editing") : loaded ? T.Get("overlays.current.loaded") : T.Get("overlays.current.unloaded");
            // The preset's name, and whether the setup on screen differs from it (2026-12-14, presets as a snapshot).
            var title = _app.Current.Name + (_app.CurrentModified ? " · " + T.Get("presets.modified") : "");
            if (_name.Text != title) _name.Text = title;
            if (_about.Text != description) _about.Text = description;
            var boxes = _app.Setup.Boxes.Count(b => b.KindValue.HasValue).ToString(CultureInfo.InvariantCulture) + "/" + _toggles.Count.ToString(CultureInfo.InvariantCulture);
            if (_count.Value != boxes) _count.Value = boxes;
            _state.Set(T.Get(editing ? "home.overlays.edit" : loaded ? "home.overlays.on" : "home.overlays.off"), loaded || editing ? Theme.Accent : Theme.Faint);

            // What reaches OBS now, box by box: tells a slow app from a slow OBS (2026-11-28).
            var server = _app.ObsServer;
            var rates = server != null && server.Running ? server.Rates() : null;
            var obsOn = _app.Settings.ObsOn;
            var obsBad = obsOn && !_app.IsPreview && (server == null || !server.Running);
            _obsState.Set(!obsOn ? T.Get("obs.state.off") : obsBad ? T.Get("obs.state.error")
                : rates != null && rates.Count > 0 ? T.Format(rates.Count == 1 ? "obs.state.sending.one" : "obs.state.sending", rates.Count) : T.Get("obs.state.on"),
                !obsOn ? Theme.Faint : obsBad ? Theme.Bad : Theme.Accent);
            var text = rates == null ? "" : rates.Count == 0 ? T.Get("obs.rates.none")
                : T.Format("obs.rates", string.Join("  ·  ", _app.Setup.Boxes
                    .Where(b => b.KindValue.HasValue && rates.ContainsKey(Overlay.OverlayManager.ObsId(b.KindValue.Value)))
                    .Select(b => T.Get("box." + b.KindValue!.Value) + " " + Math.Round(rates[Overlay.OverlayManager.ObsId(b.KindValue!.Value)]).ToString(CultureInfo.InvariantCulture) + "/s")));
            // OBS open but not recording: two pictures a second, on purpose (2026-11-29).
            if (rates != null && rates.Count > 0 && !server!.AnyLive()) text += " " + T.Get("obs.idle");
            // OBS keeps a page open for days: one from an earlier app cannot load itself again (2026-12-16).
            if (server != null && server.Running && server.OldPage()) text = (text + " " + T.Get("obs.oldPage")).Trim();
            if (_obsRates.Text != text)
            {
                _obsRates.Text = text;
                _obs.PerformLayout();
            }
            _pictures[_picture].Tick();
            RefreshKeys();
        }

        /// <summary>The line beside each key: why it was refused, or why it cannot work (another program has it), or nothing.</summary>
        private void RefreshKeys()
        {
            // The edit mode's key: why it was refused, or why it cannot work, or what it does.
            var edit = _editRefused.Length > 0 ? _editRefused : _app.EditHotkeyError.Length > 0 ? _app.EditHotkeyError
                : T.Get(_app.Settings.EditHotkey.Length > 0 ? "edit.hotkey.on" : "edit.hotkey.off");
            var bad = _editRefused.Length > 0 || _app.EditHotkeyError.Length > 0;
            if (_editKeyStatus.Text != edit) _editKeyStatus.Text = edit;
            var colour = bad ? Theme.Bad : Theme.Muted;
            if (_editKeyStatus.ForeColor != colour) _editKeyStatus.ForeColor = colour;
            foreach (var (preset, status) in _keys)
            {
                var text = _refused.TryGetValue(preset, out var why) ? why : _app.PresetHotkeyError(preset);
                if (status.Text != text) status.Text = text;
            }
            RefreshPads();
            if (_nextKeyStatus == null) return;
            var next = _nextRefused.Length > 0 ? _nextRefused : _app.NextPresetHotkeyError;
            if (_nextKeyStatus.Text != next) _nextKeyStatus.Text = next;
        }

        /// <summary>
        /// The line beside each controller shortcut: while its field waits, what the app reads on the controller (the
        /// buttons held, no DualSense, Bluetooth's short report); else why it was refused, or why it cannot work.
        /// </summary>
        private void RefreshPads()
        {
            foreach (var (preset, field, status) in _pads)
            {
                string text;
                var colour = Theme.Bad;
                if (PadShortcutField.Capturing == field)
                {
                    var (hint, warn) = _app.PadCaptureHint();
                    text = hint;
                    colour = warn ? Theme.Warn : Theme.Muted;
                }
                else if (preset == null) text = _nextPadRefused.Length > 0 ? _nextPadRefused : _app.NextPresetPadError;
                else text = _padRefused.TryGetValue(preset, out var why) ? why : _app.PresetPadError(preset);
                if (status.ForeColor != colour) status.ForeColor = colour;
                if (status.Text != text) status.Text = text;
            }
        }

        /// <summary>A row with a controller shortcut field: its name, the field, an optional "i" and the line beside it.</summary>
        private (PadShortcutField field, TextBlock status) PadRow(string label, string shortcut, string help = "")
        {
            var row = _presets.Add(new Row { Gap = Theme.S(10) });
            row.Add(new TextBlock(label, Theme.Body(9f), Theme.Muted) { SingleLine = true });
            var field = row.Add(new PadShortcutField { Value = shortcut });
            if (help.Length > 0) row.Add(new HelpIcon(help));
            var status = row.Add(new TextBlock("", Theme.Body(9f), Theme.Bad), fill: true);
            return (field, status);
        }

        /// <summary>A row with a key field: its name, the field, an optional "i" and the line that says what went wrong.</summary>
        private (HotkeyField field, TextBlock status) KeyRow(string label, string keys, string help = "")
        {
            var row = _presets.Add(new Row { Gap = Theme.S(10) });
            row.Add(new TextBlock(label, Theme.Body(9f), Theme.Muted) { SingleLine = true });
            var field = row.Add(new HotkeyField { AllowBare = true, Value = keys });
            if (help.Length > 0) row.Add(new HelpIcon(help));
            var status = row.Add(new TextBlock("", Theme.Body(9f), Theme.Bad), fill: true);
            return (field, status);
        }

        /// <summary>The preset list and the switches, after a preset is added, renamed, deleted or chosen.</summary>
        private bool _stale;

        /// <summary>
        /// The presets changed: the list is made again now when it is seen, else when the page is next shown (2026-12-22: out of
        /// sight it took most of the 0.3 s a preset took to come on screen).
        /// </summary>
        private void Follow()
        {
            if (Visible) Rebuild();
            else _stale = true;
        }

        private void Rebuild()
        {
            _stale = false;
            // Laid out once, at the end, and not after every row.
            _presets.SuspendLayout();
            try
            {
                Fill();
            }
            finally
            {
                _presets.ResumeLayout(true);
            }
            _presets.Refresh();
            RefreshKeys();
            PerformLayout();
            Tick();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && _stale) Rebuild();
        }

        private void Fill()
        {
            foreach (var pair in _toggles) pair.Value.SetQuietly(_app.Setup.Find(pair.Key) != null);
            Links();
            _presets.Clear();
            _keys.Clear();
            _pads.Clear();
            _nextKeyStatus = null;
            foreach (var gone in _refused.Keys.Where(k => !_app.Presets.Contains(k)).ToList()) _refused.Remove(gone);
            foreach (var gone in _padRefused.Keys.Where(k => !_app.Presets.Contains(k)).ToList()) _padRefused.Remove(gone);
            // The preset in use against the setup on screen (the owner's decision of 2026-12-14: a preset is a "foto" of the
            // overlays, written "no momento em que a pessoa salva ou atualiza"): update it, or put its snapshot back.
            var modified = _app.CurrentModified;
            var state = _presets.Add(new Row { Gap = Theme.S(10) });
            var update = state.Add(new PillButton(T.Get("presets.update"), modified ? PillKind.Primary : PillKind.Secondary, Theme.Glyph.Check, (s, e) => _app.UpdatePreset()));
            update.Enabled = modified;
            var discard = state.Add(new PillButton(T.Get("presets.discard"), PillKind.Secondary, Theme.Glyph.Undo, (s, e) => _app.DiscardChanges()));
            discard.Enabled = modified;
            state.Add(new HelpIcon(T.Get("presets.update.help")));
            _presets.Add(new TextBlock(T.Format(modified ? "presets.state.modified" : "presets.state.saved", _app.Current.Name), Theme.Body(9f), modified ? Theme.Warn : Theme.Muted));
            // A speedometer's design gone since the preset was saved: it shows the first style.
            if (_app.PresetNotice.Length > 0) _presets.Add(new TextBlock(_app.PresetNotice, Theme.Body(9f), Theme.Warn));
            _presets.Add(new Divider());
            foreach (var preset in _app.Presets)
            {
                var p = preset;
                var inUse = p == _app.Current;
                var row = _presets.Add(new Row());
                var name = new TextBlock(p.Name, Theme.BodySemibold(10.5f)) { SingleLine = true };
                row.Add(name, fill: true);
                // Changes not written into it: on screen for the one in use, kept as its draft for the others.
                if (_app.IsModified(p)) row.Add(new TextBlock(T.Get("presets.modified"), Theme.BodySemibold(9f), Theme.Warn) { SingleLine = true });
                row.Add(new TextBlock(T.Format("overlays.presets.count", p.Boxes.Count(b => b.KindValue.HasValue)), Theme.Body(9f), Theme.Muted));
                if (inUse) row.Add(new StatusPill(T.Get("overlays.presets.inUse"), Theme.Accent));
                else row.Add(new PillButton(T.Get("overlays.presets.use"), PillKind.Primary, null, (s, e) => _app.UsePreset(p)));
                row.Add(new PillButton(T.Get("button.rename"), PillKind.Secondary, Theme.Glyph.Rename, (s, e) => _app.RenamePreset(p)));
                var delete = row.Add(new PillButton(T.Get("button.delete"), PillKind.Danger, Theme.Glyph.Delete, (s, e) => _app.DeletePreset(p)));
                delete.Enabled = _app.Presets.Count > 1;
                // The preset's key, under its row (2026-12-14).
                var (keyField, keyStatus) = KeyRow(T.Get("presets.hotkey"), p.Hotkey);
                keyField.ValueChanged += (s, e) =>
                {
                    var why = _app.SetPresetHotkey(p, keyField.Value);
                    if (why.Length > 0)
                    {
                        _refused[p] = why;
                        keyField.Value = p.Hotkey;
                    }
                    else _refused.Remove(p);
                    RefreshKeys();
                };
                _keys.Add((preset: p, status: keyStatus));
                // Its controller shortcut, under the key (the owner, 2026-12-14).
                var (padField, padStatus) = PadRow(T.Get("presets.pad"), p.PadShortcut);
                padField.ValueChanged += (s, e) =>
                {
                    var why = _app.SetPresetPadShortcut(p, padField.Value);
                    if (why.Length > 0)
                    {
                        _padRefused[p] = why;
                        padField.Value = p.PadShortcut;
                    }
                    else _padRefused.Remove(p);
                    RefreshPads();
                };
                _pads.Add((p, padField, padStatus));
                // The feel preset it brings when it becomes the one in use (2026-12-15; "(não trocar)" by default).
                var feels = new[] { ("", T.Get("feelpreset.none")) }.Concat(_app.FeelPresets.Select(f => (f.Name, f.Name)));
                var link = _presets.Add(new ChoiceRow(T.Get("feelpreset.link"), feels) { Help = T.Get("feelpreset.link.help") });
                link.SetQuietly(_app.FindFeel(p.FeelPreset)?.Name ?? "");
                link.ValueChanged += (s, e) => _app.SetFeelLink(p, link.Value);
                _presets.Add(new Divider());
            }
            var add = _presets.Add(new Row());
            add.Add(new PillButton(T.Get("button.newPreset"), PillKind.Secondary, Theme.Glyph.Add, (s, e) => _app.NewPreset()));
            // The key that goes to the next preset in the list (2026-12-14), and what the keys do.
            var (nextField, nextStatus) = KeyRow(T.Get("presets.hotkey.next"), _app.Settings.NextPresetHotkey, T.Get("presets.hotkey.next.help"));
            nextField.ValueChanged += (s, e) =>
            {
                _nextRefused = _app.SetNextPresetHotkey(nextField.Value);
                if (_nextRefused.Length > 0) nextField.Value = _app.Settings.NextPresetHotkey;
                RefreshKeys();
            };
            _nextKeyStatus = nextStatus;
            // The controller shortcut that goes to the next preset (2026-12-14).
            var (nextPad, nextPadStatus) = PadRow(T.Get("presets.pad.next"), _app.Settings.NextPresetPadShortcut, T.Get("presets.pad.next.help"));
            nextPad.ValueChanged += (s, e) =>
            {
                _nextPadRefused = _app.SetNextPresetPadShortcut(nextPad.Value);
                if (_nextPadRefused.Length > 0) nextPad.Value = _app.Settings.NextPresetPadShortcut;
                RefreshPads();
            };
            _pads.Add((null, nextPad, nextPadStatus));
            _presets.Add(new TextBlock(T.Get("presets.hotkey.help"), Theme.Body(9f), Theme.Muted));
            _presets.Add(new TextBlock(T.Get("presets.pad.help"), Theme.Body(9f), Theme.Muted));
        }
    }

    /// <summary>Laps: the 3D analysis and every lap recorded.</summary>
    internal sealed class LapsPage : Page
    {
        private readonly MainForm _app;
        // Store subscriptions, taken off in Dispose (the window is built again on a DPI or text-size change).
        private readonly Action _onImported;
        private readonly Action _onLaps;
        private readonly Card _list = new Card(T.Get("laps.list.eyebrow"), T.Get("laps.list.title"), T.Get("laps.list.description"));
        private readonly PillButton _record;
        private readonly TextBlock _recordStatus = new TextBlock("", Theme.BodySemibold(9.5f), Theme.Muted);
        private readonly HotkeyField _hotkey = new HotkeyField();
        // Wraps rather than cutting the hint short in the narrow window.
        private readonly TextBlock _hotkeyStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _count = new TextBlock("", Theme.Body(9f), Theme.Muted) { SingleLine = true };
        private readonly Row _head;
        private readonly Columns _filters = new Columns { Gap = Theme.S(20), StackBelow = Theme.S(620) };
        private readonly ChoiceRow _track = new ChoiceRow(T.Get("laps.filter.track"), new (string, string)[0]) { LabelShare = 0.24f };
        private readonly ChoiceRow _car = new ChoiceRow(T.Get("laps.filter.car"), new (string, string)[0]) { LabelShare = 0.24f };
        private readonly ChoiceRow _surface = new ChoiceRow(T.Get("laps.filter.condition"), new[]
        {
            ("", T.Get("laps.filter.allConditions")), (nameof(TrackSurface.Dry), T.Get("track.Dry")), (nameof(TrackSurface.Wet), T.Get("track.Wet")),
            (nameof(TrackSurface.Snow), T.Get("track.Snow")), (nameof(TrackSurface.Unknown), T.Get("track.Unknown")),
        }) { LabelShare = 0.24f };
        private readonly CheckRow _onlyFavorites = new CheckRow(T.Get("laps.filter.favorites"));
        // The track's condition (ADR-0042): what the app knows now, the player's pick and the reading's switch.
        private readonly TextBlock _conditionNow = new TextBlock("", Theme.BodySemibold(9.5f), Theme.Muted);
        private readonly Segmented _conditionPick = new Segmented(new[]
        {
            ("", T.Get("track.auto")), (nameof(TrackSurface.Dry), T.Get("track.Dry")), (nameof(TrackSurface.Wet), T.Get("track.Wet")), (nameof(TrackSurface.Snow), T.Get("track.Snow")),
        });
        private readonly CheckRow _conditionReading = new CheckRow(T.Get("track.reading")) { Help = T.Get("track.reading.help") };
        private readonly TextBlock _empty = new TextBlock("", Theme.Body(9.5f), Theme.Muted);
        private readonly LapList _laps;
        /// <summary>Other players' laps (2026-12-04): imported, with the driver's name.</summary>
        private readonly Card _shared = new Card(T.Get("laps.imported.eyebrow"), T.Get("laps.imported.title"), T.Get("laps.imported.description"));
        private readonly Field _exportName;
        private readonly TextBlock _importedEmpty = new TextBlock(T.Get("laps.imported.none"), Theme.Body(9.5f), Theme.Muted);
        private readonly LapList _importedLaps;
        /// <summary>A lap of the track chosen in the filter (its number can change when laps are deleted).</summary>
        private LapInfo? _trackLap;
        private List<LapInfo> _all = new List<LapInfo>();
        private List<LapTrack> _tracks = new List<LapTrack>();

        public LapsPage(MainForm app) : base(T.Get("page.laps"))
        {
            _app = app;
#if COLLABORATOR
            Content.Add(Collab.CollabUi.MakeCard(app, () => Rebuild()));
#endif
            var hero = Content.Add(new Card(T.Get("laps.hero.eyebrow"), T.Get("laps.hero.title"), T.Get("laps.hero.description")));
            var row = hero.Add(new Row());
            _record = row.Add(new PillButton(T.Get("laps.record.start"), PillKind.Primary, Theme.Glyph.Record, (s, e) => _app.ToggleRecording()));
            row.Add(new PillButton(T.Get("button.analysisShort"), PillKind.Secondary, Theme.Glyph.Chart, (s, e) => _app.OpenAnalysis(null)));
            row.Add(new PillButton(T.Get("laps.folder"), PillKind.Ghost, Theme.Glyph.Folder, (s, e) => _app.OpenDataFolder("laps")));
            hero.Add(_recordStatus);
            var keys = hero.Add(new Row { Gap = Theme.S(10) });
            keys.Add(new TextBlock(T.Get("laps.hotkey"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            keys.Add(_hotkey);
            keys.Add(_hotkeyStatus, fill: true);
            _hotkey.ValueChanged += (s, e) =>
            {
                _app.Settings.RecordHotkey = _hotkey.Value;
                _app.SaveSettings();
                _app.ApplyHotkey();
                RefreshRecording();
            };
            _app.RecordingChanged += RefreshRecording;
            var condition = Content.Add(new Card(T.Get("track.eyebrow"), T.Get("track.title"), T.Get("track.description")));
            condition.Add(_conditionNow);
            _conditionPick.AccessibleName = T.Get("track.title");
            _conditionPick.SetQuietly("");
            _conditionPick.ValueChanged += (s, e) =>
            {
                _app.Races.Condition.Pick(TrackState.Of(null, null, _conditionPick.Value)?.Surface ?? TrackSurface.Unknown, DateTime.UtcNow);
                RefreshCondition();
            };
            condition.Add(_conditionPick);
            _conditionReading.SetQuietly(!_app.Settings.ConditionReadingOff);
            _conditionReading.CheckedChanged += (s, e) =>
            {
                _app.Settings.ConditionReadingOff = !_conditionReading.Checked;
                _app.Overlay.ReadsCondition = _conditionReading.Checked;
                _app.SaveSettings();
                RefreshCondition();
            };
            condition.Add(_conditionReading);
            Content.Add(_list);
            _head = _list.Add(new Row());
            _head.Add(_count, fill: true);
            _head.Add(new PillButton(T.Get("laps.clean"), PillKind.Secondary, Theme.Glyph.Delete, (s, e) => LapCleanup.Ask(FindForm(), _app.Laps, _app.GhostFiles())));
            _list.Add(_filters);
            _filters.Add(_track);
            _filters.Add(_car);
            _filters.Add(_surface);
            _filters.Add(_onlyFavorites);
            _list.Add(_empty);
            _laps = _list.Add(new LapList(app));

            Content.Add(_shared);
            var share = _shared.Add(new Row());
            share.Add(new PillButton(T.Get("laps.import"), PillKind.Secondary, Theme.Glyph.Import, (s, e) =>
            {
                var id = _app.ImportLap(FindForm());
                if (id != null) _app.OpenAnalysis(id);
            }));
            share.Add(new PillButton(T.Get("laps.imported.folder"), PillKind.Ghost, Theme.Glyph.Folder, (s, e) => _app.OpenDataFolder("imported")));
            var name = _shared.Add(new Row { Gap = Theme.S(10) });
            name.Add(new TextBlock(T.Get("laps.exportName"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            _exportName = name.Add(new Field(app.Settings.ExportName ?? "", width: 240));
            _exportName.Box.HandleCreated += (s, e) => _exportName.Cue = T.Get("laps.exportName.cue");
            _exportName.Box.MaxLength = Core.Telemetry.SharedLap.MaxDriver;
            _exportName.Box.Leave += (s, e) => SaveExportName();
            _exportName.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) SaveExportName();
            };
            _shared.Add(_importedEmpty);
            _importedLaps = _shared.Add(new LapList(app, imported: true));
            _onImported = () =>
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() =>
                    {
                        if (Visible) RebuildImported();
                    }));
            };
            _app.Imported.Store.Changed += _onImported;
            _track.ValueChanged += (s, e) =>
            {
                _trackLap = _tracks.Find(t => t.Oldest.file == _track.Value)?.Oldest;
                Filter();
            };
            _car.ValueChanged += (s, e) => Filter();
            _surface.SetQuietly("");
            _surface.ValueChanged += (s, e) => Filter();
            _onlyFavorites.CheckedChanged += (s, e) => Filter();
            _onLaps = () =>
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() =>
                    {
                        // Out of sight, the list is read again when the page comes back.
                        if (Visible) Rebuild();
                    }));
            };
            _app.Laps.Changed += _onLaps;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _app.Imported.Store.Changed -= _onImported;
                _app.Laps.Changed -= _onLaps;
            }
            base.Dispose(disposing);
        }

        public override void Entered()
        {
            _hotkey.Value = _app.Settings.RecordHotkey;
            RefreshRecording();
            RefreshCondition();
            Rebuild();
        }

        public override void Tick()
        {
            RefreshRecording();
            RefreshCondition();
        }

        /// <summary>What the app knows of the track now, and from where; the pick goes back to Automatic once its event is over.</summary>
        private void RefreshCondition()
        {
            var picked = _app.Races.Condition.Picked;
            var pick = picked == TrackSurface.Unknown ? "" : picked.ToString();
            if (_conditionPick.Value != pick) _conditionPick.SetQuietly(pick);
            var track = _app.IsPreview ? null : _app.Races.Track();
            var text = track != null ? T.Format(track.Picked ? "track.now.picked" : "track.now.read", TrackText.Of(track))
                : T.Get(_app.Settings.ConditionReadingOff ? "track.now.off" : _app.Screens != null && !_app.Screens.Available ? "track.now.noOcr" : "track.now.none");
            if (_conditionNow.Text == text) return;
            _conditionNow.Text = text;
            _conditionNow.ForeColor = track != null ? Theme.AccentText : Theme.Muted;
            PerformLayout();
        }

        private void RefreshRecording()
        {
            var on = _app.Hub.RecordingLaps;
            _record.Set(on ? T.Get("laps.record.stop") : T.Get("laps.record.start"), on ? PillKind.Danger : PillKind.Primary, on ? Theme.Glyph.Stop : Theme.Glyph.Record);
            var status = on ? T.Get("laps.record.statusOn") : T.Get("laps.record.statusOff");
            if (_recordStatus.Text != status)
            {
                _recordStatus.Text = status;
                _recordStatus.ForeColor = on ? Theme.Accent : Theme.Muted;
                PerformLayout();
            }
            var keys = _app.HotkeyError.Length > 0 ? _app.HotkeyError : _app.Settings.RecordHotkey.Length > 0 ? T.Get("laps.hotkey.help") : T.Get("laps.hotkey.off");
            if (_hotkeyStatus.Text != keys) _hotkeyStatus.Text = keys;
        }

        private void SaveExportName()
        {
            var clean = Core.Telemetry.SharedLap.CleanName(_exportName.Box.Text);
            if (clean == (_app.Settings.ExportName ?? "")) return;
            _app.Settings.ExportName = clean;
            _app.SaveSettings();
        }

        /// <summary>Other players' laps, by track like the player's own.</summary>
        private void RebuildImported()
        {
            var laps = _app.ImportedList();
            _shared.Show(_importedEmpty, laps.Count == 0);
            _shared.Show(_importedLaps, laps.Count > 0);
            _importedLaps.Show(LapLibrary.Tracks(laps).Select(t => (t, t.Laps.ToList())), new HashSet<string>());
            PerformLayout();
        }

        /// <summary>Reads the laps again, with the filters as they were when they still make sense.</summary>
        private void Rebuild()
        {
            _all = _app.Laps.List();
            _app.NameLaps(_all);
            _tracks = LapLibrary.Tracks(_all);
            var track = _trackLap == null ? null : _tracks.Find(t => LapLibrary.SameTrack(t.Oldest, _trackLap));
            _trackLap = track?.Oldest;
            _track.SetOptions(new[] { ("", T.Get("laps.filter.allTracks")) }.Concat(_tracks.Select(t => (t.Oldest.file, TrackName(t)))));
            _track.SetQuietly(track?.Oldest.file ?? "");
            var cars = _all.GroupBy(l => l.carOrdinal)
                .Select(g => (value: g.Key.ToString(CultureInfo.InvariantCulture), label: CarName(_app, g.Key)))
                .OrderBy(c => c.label, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            _car.SetOptions(new[] { ("", T.Get("laps.filter.allCars")) }.Concat(cars));
            if (!cars.Any(c => c.value == _car.Value)) _car.SetQuietly("");
            Filter();
        }

        private void Filter()
        {
            var shown = _tracks
                .Where(t => _trackLap == null || t.Oldest == _trackLap)
                .Select(t => (track: t, laps: t.Laps.Where(Matches).ToList()))
                .Where(t => t.laps.Count > 0)
                .ToList();
            var count = shown.Sum(t => t.laps.Count);
            var text = LapCleanup.Count(_all.Count) + "  ·  " + LapCleanup.Size(_all.Sum(l => l.Bytes));
            var favorites = _all.Count(l => l.favorite);
            if (favorites > 0) text += "  ·  " + (favorites == 1 ? T.Get("laps.favorites.one") : T.Format("laps.favorites.many", favorites));
            if (count < _all.Count) text = T.Format("laps.showing", count) + "  ·  " + text;
            _count.Text = text;
            _empty.Text = T.Get(_all.Count == 0 ? "laps.none" : "laps.filter.none");
            _list.Show(_head, _all.Count > 0);
            _list.Show(_filters, _all.Count > 0);
            _list.Show(_empty, count == 0);
            _list.Show(_laps, count > 0);
            // The best are of all the laps, whatever the filters hide.
            _laps.Show(shown, LapLibrary.Best(_all));
            RebuildImported();
        }

        private bool Matches(LapInfo lap) =>
            (!_onlyFavorites.Checked || lap.favorite) &&
            (_car.Value.Length == 0 || lap.carOrdinal.ToString(CultureInfo.InvariantCulture) == _car.Value) &&
            (_surface.Value.Length == 0 || (lap.Track?.Surface ?? TrackSurface.Unknown).ToString() == _surface.Value);

        /// <summary>"Circuito 3 · 4,7 km", as the 3D analysis names it.</summary>
        /// <summary>
        /// The player's name for the track, else the game's route found by its shape, else "Circuit 3";
        /// then the length, and "custom" when no route of the game has its shape (an EventLab route).
        /// </summary>
        internal static string TrackName(LapTrack track)
        {
            var named = track.Laps.Select(l => l.trackName).FirstOrDefault(n => n.Length > 0);
            var route = track.Laps.Select(l => l.route).FirstOrDefault(n => n.Length > 0);
            var name = named ?? route ?? T.Get(track.IsLap ? "laps.circuit" : "laps.sprint") + " " + track.Number.ToString(CultureInfo.InvariantCulture);
            if (track.Metres > 0) name += " · " + (track.Metres / 1000).ToString("0.#", T.Culture) + " km";
            if (route == null && track.Laps.Any(l => l.custom)) name += " · " + T.Get("laps.custom");
            return name;
        }

        private static string CarName(MainForm app, int ordinal)
        {
            var name = app.CarName(ordinal);
            return name.Length > 0 ? name : T.Format("car.number", ordinal);
        }

        /// <summary>The car's name, or its number, and its class.</summary>
        internal static string CarOf(MainForm app, LapInfo lap) =>
            CarName(app, lap.carOrdinal) + " " + Packet.ClassName(lap.carClass);

        /// <summary>"30/11 14:36"; in English "30 Nov 14:36" (a US player would read 30/11 as month first).</summary>
        internal static string When(LapInfo lap) =>
            DateTime.TryParse(lap.recordedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)
                ? at.ToLocalTime().ToString(T.Portuguese ? "dd/MM HH:mm" : "d MMM HH:mm", T.Culture)
                : "";

        /// <summary>"Circuito · 1,1 km · 2010 Lamborghini… · 27/11 15:39".</summary>
        internal static string Describe(MainForm app, LapInfo lap)
        {
            var parts = new List<string> { lap.isLap ? T.Get("laps.circuit") : T.Get("laps.sprint") };
            if (lap.metres > 0) parts.Add((lap.metres / 1000).ToString("0.0", T.Culture) + " km");
            parts.Add(CarOf(app, lap));
            var when = When(lap);
            if (when.Length > 0) parts.Add(when);
            return string.Join("  ·  ", parts);
        }
    }

    /// <summary>Connection: the Data Out port, the relay, and how to set the game and SimHub.</summary>
    internal sealed class ConnectionPage : Page
    {
        private readonly MainForm _app;
        private readonly Card _status = new Card(T.Get("connection.status.eyebrow"));
        private readonly StatusPill _state = new StatusPill();
        private readonly BigNumber _port = new BigNumber(label: T.Get("label.listen"));
        private readonly BigNumber _rate = new BigNumber(label: T.Get("connection.rate"));
        private readonly DotPulse _pulse = new DotPulse();
        private readonly Stat _age = new Stat(T.Get("connection.age"));
        private readonly Stat _car = new Stat(T.Get("connection.car"));
        private readonly Field _listen;
        private readonly Field _relay;
        private readonly TextBlock _portMessage = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private long _lastPacketAt = -1;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public ConnectionPage(MainForm app) : base(T.Get("page.connection"))
        {
            _app = app;
            Content.Add(_status);
            var stats = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            // As Home's card (the owner's demo, 2026-12-19): the port and the rate big, the dotted pulse while packets arrive.
            _status.AddCorner(_state);
            stats.Add(_port);
            stats.Add(_rate);
            stats.Add(_pulse);
            var more = _status.Add(new Columns { StackBelow = 0, Gap = Theme.S(12) });
            more.Add(_age);
            more.Add(_car);

            var ports = Content.Add(new Card(T.Get("connection.ports.eyebrow"), T.Get("connection.ports.title"), T.Get("connection.ports.description")));
            var row = ports.Add(new Row { Gap = Theme.S(10) });
            row.Add(new TextBlock(T.Get("label.listen"), Theme.BodySemibold(9.25f)));
            _listen = row.Add(new Field(_app.Settings.ListenPort.ToString(CultureInfo.InvariantCulture), numeric: true, width: 90));
            row.Add(new TextBlock(T.Get("label.relayShort"), Theme.BodySemibold(9.25f)));
            _relay = row.Add(new Field(_app.Settings.RelayPort.ToString(CultureInfo.InvariantCulture), numeric: true, width: 90));
            row.Add(new PillButton(T.Get("button.apply"), PillKind.Primary, Theme.Glyph.Check, (s, e) => Apply()));
            ports.Add(_portMessage);

            var game = Content.Add(new Card(T.Get("connection.game.eyebrow"), T.Get("connection.game.title")));
            for (var i = 1; i <= 4; i++)
                game.Add(Parts.Step(i, T.Get("connection.game.step" + i)));

            var simhub = Content.Add(new Card(T.Get("connection.simhub.eyebrow"), T.Get("connection.simhub.title")));
            simhub.Add(new TextBlock(T.Get("connection.simhub.text"), Theme.Body(9.5f), Theme.Muted));
        }

        private void Apply()
        {
            int listen, relay;
            if (!int.TryParse(_listen.Box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out listen) || listen < 1 || listen > 65535 ||
                !int.TryParse(_relay.Box.Text.Length == 0 ? "0" : _relay.Box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out relay) || relay > 65535)
            {
                _portMessage.Text = T.Get("connection.ports.invalid");
                _portMessage.ForeColor = Theme.Bad;
                return;
            }
            _app.ApplyPorts(listen, relay);
            _portMessage.Text = _app.Hub.Error ?? T.Format("connection.ports.applied", listen);
            _portMessage.ForeColor = _app.Hub.Error != null ? Theme.Bad : Theme.Accent;
        }

        public override void Entered() => Tick();

        public override void Tick()
        {
            var f = _app.Live();
            if (f.Fresh) _lastPacketAt = _clock.ElapsedMilliseconds;
            string title, description;
            if (_app.Hub.Error != null)
            {
                title = T.Get("connection.status.busy");
                description = _app.Hub.Error;
            }
            else if (_app.Hub.DemoOn)
            {
                title = T.Get("status.demo");
                description = T.Get("connection.status.demo");
            }
            else if (f.Fresh)
            {
                title = f.Driving ? T.Get("connection.status.driving") : T.Get("connection.status.menu");
                description = T.Format("connection.status.port", _app.Settings.ListenPort);
            }
            else
            {
                title = T.Format("status.waiting", _app.Settings.ListenPort);
                description = T.Get("connection.status.waitingHelp");
            }
            if (_status.Title != title || _status.Description != description) _status.Refresh(title, description);
            var busy = _app.Hub.Error != null;
            var live = f.Fresh && !busy;
            _state.Set(T.Get(busy ? "status.busyShort" : live ? "home.connection.live" : "home.connection.idle"), busy ? Theme.Bad : live ? Theme.Accent : Theme.Faint);
            _port.Value = _app.Settings.ListenPort.ToString(CultureInfo.InvariantCulture);
            _rate.Value = live ? f.PacketsPerSecond.ToString("0", T.Culture) : "0";
            _pulse.Live = live;
            _age.Value = _lastPacketAt < 0 ? "—" : FormatAge((_clock.ElapsedMilliseconds - _lastPacketAt) / 1000.0);
            var p = f.Packet;
            _car.Value = p != null && p.HasCar ? "#" + p.CarOrdinal.ToString(CultureInfo.InvariantCulture) + "  " + Packet.ClassName(p.CarClass) + " " + p.CarPerformanceIndex.ToString(CultureInfo.InvariantCulture) : "—";
        }

        private static string FormatAge(double seconds) =>
            seconds < 1 ? T.Get("connection.now") : seconds < 120 ? ((int)seconds).ToString(CultureInfo.InvariantCulture) + " s" : ((int)(seconds / 60)).ToString(CultureInfo.InvariantCulture) + " min";
    }

    /// <summary>Settings › General: start with Windows, the boxes' behaviour and the data folder.</summary>
    internal sealed class GeneralSettingsPage : Page
    {
        public GeneralSettingsPage(MainForm app) : base(T.Get("tab.general"))
        {
            var start = Content.Add(new Card(T.Get("settings.start.eyebrow"), T.Get("settings.start.title")));
            var autostart = start.Add(new Toggle(T.Get("check.autostart"), T.Get("settings.autostart.description"), Autostart.Enabled));
            autostart.CheckedChanged += (s, e) => Autostart.Enabled = autostart.Checked;
            var autoload = start.Add(new Toggle(T.Get("check.autoload"), T.Get("settings.autoload.description"), app.Settings.LoadPresetOnStart));
            autoload.CheckedChanged += (s, e) =>
            {
                app.Settings.LoadPresetOnStart = autoload.Checked;
                app.SaveSettings();
            };
            var toTray = start.Add(new Toggle(T.Get("check.closeToTray"), T.Get("settings.closeToTray.description"), app.Settings.CloseToTray));
            toTray.CheckedChanged += (s, e) =>
            {
                app.Settings.CloseToTray = toTray.Checked;
                app.SaveSettings();
            };

            var boxes = Content.Add(new Card(T.Get("settings.boxes.eyebrow"), T.Get("settings.boxes.title")));
            var onlyGame = boxes.Add(new Toggle(T.Get("check.onlyGame"), T.Get("settings.onlyGame.description"), app.Settings.OnlyWithGameInFront));
            onlyGame.CheckedChanged += (s, e) =>
            {
                app.Settings.OnlyWithGameInFront = onlyGame.Checked;
                app.Overlay.OnlyWithGameInFront = onlyGame.Checked;
                app.SaveSettings();
            };

            AddUnits(app);

            var data = Content.Add(new Card(T.Get("settings.data.eyebrow"), T.Get(Edition.Collaborator ? "settings.data.title.collab" : "settings.data.title"), T.Get(Edition.Collaborator ? "settings.data.description.collab" : "settings.data.description")));
            var row = data.Add(new Row());
            row.Add(new PillButton(T.Get("link.folder"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => app.OpenDataFolder(null)));
        }

        /// <summary>
        /// The app's units (the owner, 2026-12-21: "uma configuração central no app e todos os overlays se alimentam dessas
        /// informações"): one row for each kind, each on its own, so the player mixes them; a change is kept and every
        /// overlay, speedometer and preview draws with it at once. The "Tudo métrico" / "Tudo imperial" shortcuts are a
        /// sugestão do agente.
        /// </summary>
        private void AddUnits(MainForm app)
        {
            var card = Content.Add(new Card(T.Get("units.eyebrow"), T.Get("units.title"), T.Get("units.description")));
            var rows = new List<(string kind, SegmentRow row)>();
            void Apply(Core.Measure.UnitChoice units)
            {
                app.Speedo.SetUnits(units);
                ForzaPaddock.App.Overlay.BoxPainter.ShownUnits = app.Speedo.Units.Choice;
                foreach (var (kind, row) in rows) row.SetQuietly(units.Get(kind));
            }
            foreach (var kind in Core.Measure.UnitChoice.Kinds)
            {
                var row = card.Add(new SegmentRow(T.Get("units." + kind), Core.Measure.UnitChoice.ChoicesOf(kind).Select(v => (v, UnitName(v)))) { Help = T.Help("units." + kind) });
                row.SetQuietly(app.Speedo.Units.Choice.Get(kind));
                var which = kind;
                row.ValueChanged += (s, e) =>
                {
                    var units = app.Speedo.Units.Choice;
                    if (units.Set(which, row.Value)) Apply(units);
                };
                rows.Add((kind, row));
            }
            var quick = card.Add(new Row { Gap = Theme.S(10), Wrap = true });
            quick.Add(new PillButton(T.Get("units.metric"), PillKind.Secondary, null, (s, e) => Apply(new Core.Measure.UnitChoice())));
            quick.Add(new PillButton(T.Get("units.imperial"), PillKind.Secondary, null, (s, e) => Apply(Core.Measure.UnitChoice.Imperial())));
        }

        /// <summary>A unit as its choice reads: "km/h", "km e m", "°C", "kPa", "cv" ("PS" in English), "lb·ft".</summary>
        private static string UnitName(string unit)
        {
            switch (unit)
            {
                case Core.Measure.UnitChoice.Kmh: case Core.Measure.UnitChoice.Mph: return Core.Measure.UnitText.SpeedLabel(unit);
                case Core.Measure.UnitChoice.Km: return T.Get("units.km");
                case Core.Measure.UnitChoice.Mi: return T.Get("units.mi");
                case Core.Measure.UnitChoice.Celsius: case Core.Measure.UnitChoice.Fahrenheit: return Core.Measure.UnitText.TemperatureLabel(unit);
                case Core.Measure.UnitChoice.Bar: case Core.Measure.UnitChoice.Psi: case Core.Measure.UnitChoice.Kpa: return Core.Measure.UnitText.BoostLabel(unit);
                case Core.Measure.UnitChoice.Cv: case Core.Measure.UnitChoice.Hp: case Core.Measure.UnitChoice.Kw: return ForzaPaddock.App.Speedo.SpeedoUnits.LabelOf(unit);
                default: return Core.Measure.UnitText.TorqueLabel(unit);
            }
        }
    }

    /// <summary>Settings › Language: automatic (Windows'), Portuguese or English; the app restarts to change.</summary>
    internal sealed class LanguagePage : Page
    {
        public LanguagePage(MainForm app) : base(T.Get("tab.language"))
        {
            var language = Content.Add(new Card(T.Get("settings.language.eyebrow"), T.Get("settings.language.title"), T.Get("settings.language.description")));
            var languages = new Segmented(new[] { ("auto", T.Get("language.auto")), ("pt", T.Get("language.pt")), ("en", T.Get("language.en")) })
            {
                Value = app.Settings.Language == "pt" || app.Settings.Language == "en" ? app.Settings.Language : "auto",
            };
            languages.ValueChanged += (s, e) =>
            {
                app.Settings.Language = languages.Value;
                app.SaveSettings();
                if (Dialogs.Confirm(FindForm(), T.Get("language.restart.title"), T.Get("language.restart.question"), T.Get("language.restart.yes")))
                    app.Restart();
            };
            language.Add(new Row()).Add(languages);
        }
    }

    /// <summary>Settings › Support: the game's packets as they arrive, to look into a problem a player reports.</summary>
    internal sealed class SupportPage : Page
    {
        private readonly MainForm _app;
        private readonly Toggle _record;

        public SupportPage(MainForm app) : base(T.Get("tab.support"))
        {
            _app = app;
            var support = Content.Add(new Card(T.Get("settings.support.eyebrow"), T.Get("settings.support.title"), T.Get("settings.support.description")));
            _record = support.Add(new Toggle(T.Get("settings.support.toggle"), T.Get("settings.support.toggle.description")));
            _record.CheckedChanged += (s, e) =>
            {
                if (_record.Checked) app.Hub.StartRecording();
                else app.Hub.StopRecording();
            };
            support.Add(new Row()).Add(new PillButton(T.Get("settings.support.folder"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => app.OpenDataFolder("diagnostics")));
        }

        public override void Entered() => Tick();

        public override void Tick() => _record.SetQuietly(_app.Hub.RecordingTo != null);
    }

    /// <summary>Settings › About: the version, the site, the app's licence and the parts from other projects (ADR-0032).</summary>
    internal sealed class AboutPage : Page
    {
        public AboutPage() : base(T.Get("tab.about"))
        {
            var about = Content.Add(new Card(T.Get("settings.about.eyebrow"), Edition.Title + " " + Application.ProductVersion));
            about.Description = T.Get("settings.about.description");
            // What the window's footer said until 2026-12-22.
            about.Add(new TextBlock(T.Get("settings.about.fan") + " " + T.Get(Edition.Collaborator ? "footer.local.collab" : "footer.local") + ".", Theme.Body(9f), Theme.Muted));
            var links = about.Add(new Row());
            links.Add(new PillButton("forzapaddock.racing", PillKind.Secondary, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start("https://forzapaddock.racing")));

            var licence = Content.Add(new Card(T.Get("about.licence.eyebrow"), T.Get("about.licence.title"), T.Get("about.licence.description")));
            licence.Add(new TextBlock(T.Get("about.licence.rights"), Theme.Body(9f), Theme.Muted));
            var licenceLinks = licence.Add(new Row());
            licenceLinks.Add(new PillButton(T.Get("about.licence.read"), PillKind.Secondary, Theme.Glyph.List, (s, e) => Dialogs.ShowText(FindForm(), T.Get("about.licence.read"), Licences.Project())));
            licenceLinks.Add(new PillButton(T.Get("about.licence.source"), PillKind.Ghost, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start(Licences.RepoUrl)));

            var parts = Content.Add(new Card(T.Get("about.thirdparty.eyebrow"), T.Get("about.thirdparty.title"), T.Get("about.thirdparty.description")));
            foreach (var (name, key) in new[] { ("three.js", "about.thirdparty.three"), ("Microsoft WebView2 SDK", "about.thirdparty.webview2"), ("Barlow", "about.thirdparty.barlow"), ("Space Mono, Doto, Barlow Condensed", "about.thirdparty.cardfonts"), ("Rajdhani, Orbitron, Oswald, Saira", "about.thirdparty.boxfonts") })
            {
                var row = parts.Add(new Row { Ruled = true, Gap = Theme.S(12) });
                row.Add(new TextBlock(name, Theme.BodySemibold(9.75f)));
                row.Add(new TextBlock(T.Get(key), Theme.Body(9f), Theme.Muted), fill: true);
            }
            parts.Add(new TextBlock(T.Get("about.thirdparty.ideas"), Theme.Body(9f), Theme.Muted));
            var partsLinks = parts.Add(new Row());
            partsLinks.Add(new PillButton(T.Get("about.thirdparty.read"), PillKind.Secondary, Theme.Glyph.List, (s, e) => Dialogs.ShowText(FindForm(), T.Get("about.thirdparty.read"), Licences.ThirdParty())));
        }
    }
}
