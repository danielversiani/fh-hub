using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// Home: a notice when a newer version of the app is out, a card each for the overlays, the last
    /// lap and the connection, then what changed in the reference lists (owner, 2026-11-28: the site's
    /// updates as a list, instead of the live dashboard).
    /// </summary>
    internal sealed class HomePage : Page
    {
        private readonly MainForm _app;
        private readonly Card _update = new Card(T.Get("update.eyebrow")) { Highlight = true };
        private bool _updateShown = true;
        private readonly Card _overlays = new Card(T.Get("home.overlays.eyebrow"));
        private readonly TextBlock _overlayState = new TextBlock("", Theme.BodySemibold(9.25f), Theme.Muted);
        private readonly PillButton _load;
        private readonly Card _lap = new Card(T.Get("home.lap.eyebrow"));
        private readonly Card _connection = new Card(T.Get("home.connection.eyebrow"));
        private readonly TextBlock _connectionState = new TextBlock("", Theme.BodySemibold(9.25f), Theme.Muted);
        private readonly Card _newsCard = new Card(T.Get("news.eyebrow"), T.Get("news.title"), T.Get("news.description"));
        private readonly TextBlock _newsState = new TextBlock("", Theme.Body(8.75f), Theme.Muted);
        private readonly NewsList _news = new NewsList();
        private string? _lastLapFile;

        public HomePage(MainForm app) : base(T.Get("page.home"))
        {
            _app = app;
            Content.Add(_update);
            _update.Add(new Row()).Add(new PillButton(T.Get("update.download"), PillKind.Primary, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start(Edition.DownloadUrl)));
            var columns = Content.Add(new Columns());

            _overlays.Add(_overlayState);
            var row = _overlays.Add(new Row());
            _load = row.Add(new PillButton(T.Get("button.load"), PillKind.Primary, Theme.Glyph.Play, (s, e) => _app.SetLoaded(!_app.Overlay.Loaded)));
            row.Add(new PillButton(T.Get("home.adjust"), PillKind.Ghost, null, (s, e) => _app.Go("overlays")));
            columns.Add(_overlays);

            var lapRow = _lap.Add(new Row());
            lapRow.Add(new PillButton(T.Get("button.analysisShort"), PillKind.Secondary, Theme.Glyph.Chart, (s, e) => _app.OpenAnalysis(_lastLapFile)));
            columns.Add(_lap);

            _connection.Add(_connectionState);
            var connRow = _connection.Add(new Row());
            connRow.Add(new PillButton(T.Get("home.connectionButton"), PillKind.Secondary, Theme.Glyph.Plug, (s, e) => _app.Go("connection")));
            columns.Add(_connection);

            _newsCard.Add(_newsState);
            _newsCard.Add(_news);
            Content.Add(_newsCard);

            _app.Laps.Changed += () =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(RefreshLap));
            };
            _app.News.Changed += () =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(RefreshNews));
            };
            _app.Updates.Changed += () =>
            {
                if (IsHandleCreated) BeginInvoke(new Action(RefreshUpdate));
            };
            RefreshNews();
            RefreshUpdate();
        }

        /// <summary>The notice shows only while a newer version is out.</summary>
        private void RefreshUpdate()
        {
            var newer = _app.Updates.Newer;
            if (newer != null)
            {
                var title = T.Format("update.title", newer);
                if (_update.Title != title)
                    _update.Refresh(title, T.Format(Edition.Collaborator ? "update.description.collab" : "update.description", Screens.UpdateStore.Current));
            }
            if (_updateShown == (newer != null)) return;
            _updateShown = newer != null;
            Content.Show(_update, _updateShown);
            Sizing.Relayout(Content);
        }

        public override void Entered()
        {
            RefreshLap();
            RefreshNews();
            RefreshUpdate();
            if (!_app.IsPreview) _app.News.RefreshIfOld(TimeSpan.FromHours(1));
            Tick();
        }

        public override void Tick()
        {
            var f = _app.Live();
            var preset = _app.Setup;
            var count = preset.Boxes.Count(b => b.KindValue.HasValue);
            if (_overlays.Title != preset.Name) _overlays.Refresh(preset.Name, T.Format("home.overlays.description", count));
            var loaded = _app.Overlay.Loaded;
            _overlayState.Text = _app.Overlay.Editing ? T.Get("home.overlays.editing") : loaded ? T.Get("home.overlays.loaded") : T.Get("home.overlays.unloaded");
            _overlayState.ForeColor = loaded ? Theme.Accent : Theme.Muted;
            _load.Set(loaded ? T.Get("button.unload") : T.Get("button.load"), loaded ? PillKind.Secondary : PillKind.Primary, loaded ? Theme.Glyph.Stop : Theme.Glyph.Play);

            var title = T.Format("home.connection.title", _app.Settings.ListenPort);
            if (_connection.Title != title) _connection.Refresh(title, T.Get("home.connection.description"));
            _connectionState.Text = _app.Hub.Error != null ? T.Get("home.connection.busy")
                : f.Fresh ? T.Format("home.connection.receiving", f.PacketsPerSecond) : T.Get("home.connection.waiting");
            _connectionState.ForeColor = _app.Hub.Error != null ? Theme.Bad : f.Fresh ? Theme.Ok : Theme.Muted;
        }

        private void RefreshNews()
        {
            var feed = _app.News.Feed;
            var busy = _app.News.Busy;
            string state;
            if (feed == null) state = busy ? T.Get("news.loading") : T.Get("news.none");
            else if (!feed.sources.Any(s => s.items.Count > 0)) state = T.Get("news.empty");
            else
            {
                var built = feed.GeneratedAt;
                state = built.HasValue ? T.Format("news.built", built.Value.ToLocalTime().ToString("d MMM, HH:mm", T.Culture)) : "";
                if (busy) state += (state.Length > 0 ? "  ·  " : "") + T.Get("news.refreshing");
            }
            if (_newsState.Text != state) _newsState.Text = state;
            _news.Show(feed);
            Sizing.Relayout(Content);
        }

        /// <summary>Every long list of the updates opened, as clicks on "show all" do (used by --preview).</summary>
        internal void OpenAllNews()
        {
            foreach (var id in _news.LongLists) _news.Toggle(id);
        }

        /// <summary>The heights that must agree once a list opened: page, its scroll range, the card and the list.</summary>
        internal string NewsHeights() =>
            "content " + Content.Height + ", scroll range " + AutoScrollMinSize.Height + ", card " + _newsCard.Height + " (needs " + _newsCard.HeightFor(_newsCard.Width) +
            "), list " + _news.Height + " (needs " + _news.HeightFor(_news.Width) + ")";

        private void RefreshLap()
        {
            var last = _app.Laps.List().FirstOrDefault();
            _lastLapFile = last?.file;
            if (last == null)
            {
                _lap.Refresh(T.Get("home.lap.none"), T.Get("home.lap.noneDescription"));
                return;
            }
            _lap.Refresh(LapTime((float)last.time), LapsPage.Describe(_app, last));
        }

        internal static string LapTime(float seconds)
        {
            if (seconds < 0) seconds = 0;
            var m = (int)(seconds / 60);
            var s = seconds - m * 60;
            return m.ToString(CultureInfo.InvariantCulture) + ":" + s.ToString("00.000", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Overlays: load the preset, place the boxes, choose which boxes, and the presets.</summary>
    internal sealed class OverlaysPage : Page
    {
        private readonly MainForm _app;
        private readonly Card _current = new Card(T.Get("overlays.current.eyebrow")) { Highlight = true };
        private readonly PillButton _load;
        private readonly PillButton _edit;
        private readonly PillButton _demo;
        private readonly TextBlock _editHelp = new TextBlock(T.Get("help.edit"), Theme.Body(9f), Theme.Accent);
        /// <summary>The edit grid's options (the owner, 2026-12-15), under the help while the boxes are placed.</summary>
        private readonly Stack _gridRows = new Stack { Gap = Theme.S(2) };
        private readonly CheckRow _gridShow = new CheckRow(T.Get("grid.show")) { Help = T.Get("grid.show.help") };
        private readonly CheckRow _gridSnap = new CheckRow(T.Get("grid.snap")) { Help = T.Get("grid.snap.help") };
        private readonly ChoiceRow _gridSize = new ChoiceRow(T.Get("grid.size"),
            GridSnap.SizeChoices.Select(n => (n.ToString(CultureInfo.InvariantCulture), T.Format("grid.size.px", n)))) { Help = T.Get("grid.size.help") };
        private readonly Card _boxes = new Card(T.Get("overlays.boxes.eyebrow"), T.Get("overlays.boxes.title"), T.Get("overlays.boxes.description"));
        private readonly Dictionary<BoxKind, Toggle> _toggles = new Dictionary<BoxKind, Toggle>();
        private readonly Card _presets = new Card(T.Get("overlays.presets.eyebrow"), T.Get("overlays.presets.title"), T.Get("overlays.presets.description"));
        private readonly Card _style = new Card(T.Get("boxstyle.eyebrow"), T.Get("boxstyle.title"), T.Get("boxstyle.description"));
        private readonly BoxStyleRows _styleRows;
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
        /// <summary>Each preset's controller shortcut field and the line beside it (the owner, 2026-12-14), made again with the list.</summary>
        private readonly List<(Preset? preset, PadShortcutField field, TextBlock status)> _pads = new List<(Preset?, PadShortcutField, TextBlock)>();
        /// <summary>A controller shortcut just refused for a preset, and why (null: the next preset's), until it changes or the page is left.</summary>
        private readonly Dictionary<Preset, string> _padRefused = new Dictionary<Preset, string>();
        private string _nextPadRefused = "";

        public OverlaysPage(MainForm app) : base(T.Get("tab.layout"))
        {
            _app = app;
            Content.Add(_current);
            var row = _current.Add(new Row());
            _load = row.Add(new PillButton(T.Get("button.load"), PillKind.Primary, Theme.Glyph.Play, (s, e) => _app.SetLoaded(!_app.Overlay.Loaded)));
            _edit = row.Add(new PillButton(T.Get("button.edit"), PillKind.Secondary, Theme.Glyph.Edit, (s, e) => _app.ToggleEditing()));
            _demo = row.Add(new PillButton(T.Get("button.demo"), PillKind.Ghost, Theme.Glyph.Game, (s, e) => _app.ToggleDemo()));
            _current.Add(_editHelp);
            _current.Show(_editHelp, false);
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

            Content.Add(_boxes);
            foreach (BoxKind kind in Enum.GetValues(typeof(BoxKind)))
            {
                var toggle = _boxes.Add(new Toggle(T.Get("box." + kind), T.Get("boxinfo." + kind)));
                var k = kind;
                toggle.CheckedChanged += (s, e) => _app.SetBox(k, toggle.Checked);
                _toggles[kind] = toggle;
            }
            // The background of the boxes.
            Content.Add(_style);
            _styleRows = new BoxStyleRows(() => _app.Settings.Boxes!, () =>
            {
                _saveTimer.Stop();
                _saveTimer.Start();
                // The picture's example below is still (it draws itself again only when a picture changes): it follows
                // the background and the whole box's opacity at once, as the other examples do at their next step.
                if (_pictures.TryGetValue(_picture, out var shown)) shown.RedrawExample();
            }, c => _style.Add(c), backgroundOpacity: false, text: true);
            _saveTimer.Tick += (s, e) =>
            {
                _saveTimer.Stop();
                _app.SaveSettings();
            };

            // The player's pictures (a player's suggestion, passed on by the owner on 2026-12-14), here under the
            // background they can show, as the Overlays bar has no room for another tab (the agent's suggestion).
            // Chips choose one of the four boxes, shown with what a box's own tab holds (BoxPanel.Image.cs).
            var pictures = Content.Add(new Card(T.Get("images.eyebrow"), T.Get("images.title"), T.Get("images.description")));
            var pick = pictures.Add(new Row { Gap = Theme.S(12) });
            pick.Add(new TextBlock(T.Get("images.choose"), Theme.BodySemibold(9.5f), Theme.Muted) { SingleLine = true });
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

            // OBS.
            Content.Add(_obs);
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

            Content.Add(_presets);
            _app.PresetsChanged += Rebuild;
            // The feel presets' names, for each preset's link (2026-12-15).
            _app.FeelListChanged += Rebuild;
            Rebuild();
        }

        public override void Entered()
        {
            _refused.Clear();
            _nextRefused = "";
            _padRefused.Clear();
            _nextPadRefused = "";
            _loading = true;
            _styleRows.Load();
            _obsOn.SetQuietly(_app.Settings.ObsOn);
            _network.SetQuietly(_app.Settings.ObsNetwork);
            _onScreen.SetQuietly(_app.Settings.BoxesOnScreen);
            _canvas.SetQuietly(_app.Settings.ObsWidth.ToString(CultureInfo.InvariantCulture) + "x" + _app.Settings.ObsHeight.ToString(CultureInfo.InvariantCulture));
            LoadGrid();
            _loading = false;
            _pictures[_picture].Entered();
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
            row.Add(new TextBlock(name, Theme.BodySemibold(9.5f)) { SingleLine = true });
            row.Add(new TextBlock(url, Theme.Body(9.5f), Theme.Accent) { SingleLine = true }, fill: true);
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
            _load.Set(loaded ? T.Get("button.unload") : T.Get("button.load"), loaded ? PillKind.Secondary : PillKind.Primary, loaded ? Theme.Glyph.Stop : Theme.Glyph.Play);
            var editing = _app.Overlay.Editing;
            _edit.Set(editing ? T.Get("button.editDone") : T.Get("button.edit"), editing ? PillKind.Primary : PillKind.Secondary, editing ? Theme.Glyph.Check : Theme.Glyph.Edit);
            if (_editHelp.Visible != editing) _current.Show(_editHelp, editing);
            if (_gridRows.Visible != editing) _current.Show(_gridRows, editing);
            _demo.Set(_app.Hub.DemoOn ? T.Get("button.demoStop") : T.Get("button.demo"));
            var description = editing ? T.Get("overlays.current.editing") : loaded ? T.Get("overlays.current.loaded") : T.Get("overlays.current.unloaded");
            // The preset's name, and whether the setup on screen differs from it (2026-12-14, presets as a snapshot).
            var title = _app.Current.Name + (_app.CurrentModified ? " · " + T.Get("presets.modified") : "");
            if (_current.Title != title || _current.Description != description) _current.Refresh(title, description);

            // What reaches OBS now, box by box: tells a slow app from a slow OBS (2026-11-28).
            var server = _app.ObsServer;
            var rates = server != null && server.Running ? server.Rates() : null;
            var text = rates == null ? "" : rates.Count == 0 ? T.Get("obs.rates.none")
                : T.Format("obs.rates", string.Join("  ·  ", _app.Setup.Boxes
                    .Where(b => b.KindValue.HasValue && rates.ContainsKey(Overlay.OverlayManager.ObsId(b.KindValue.Value)))
                    .Select(b => T.Get("box." + b.KindValue!.Value) + " " + Math.Round(rates[Overlay.OverlayManager.ObsId(b.KindValue!.Value)]).ToString(CultureInfo.InvariantCulture) + "/s")));
            // OBS open but not recording: two pictures a second, on purpose (2026-11-29).
            if (rates != null && rates.Count > 0 && !server!.AnyLive()) text += " " + T.Get("obs.idle");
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
        private void Rebuild()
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
                var use = row.Add(new PillButton(inUse ? T.Get("overlays.presets.inUse") : T.Get("overlays.presets.use"), inUse ? PillKind.Ghost : PillKind.Primary, inUse ? Theme.Glyph.Check : null, (s, e) => _app.UsePreset(p)));
                use.Enabled = !inUse;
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
            RefreshKeys();
            PerformLayout();
            Tick();
        }
    }

    /// <summary>Laps: the 3D analysis and every lap recorded.</summary>
    internal sealed class LapsPage : Page
    {
        private readonly MainForm _app;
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
        private readonly CheckRow _onlyFavorites = new CheckRow(T.Get("laps.filter.favorites"));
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
            var hero = Content.Add(new Card(T.Get("laps.hero.eyebrow"), T.Get("laps.hero.title"), T.Get("laps.hero.description")) { Highlight = true });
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
            Content.Add(_list);
            _head = _list.Add(new Row());
            _head.Add(_count, fill: true);
            _head.Add(new PillButton(T.Get("laps.clean"), PillKind.Secondary, Theme.Glyph.Delete, (s, e) => LapCleanup.Ask(FindForm(), _app.Laps, _app.GhostFiles())));
            _list.Add(_filters);
            _filters.Add(_track);
            _filters.Add(_car);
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
            _app.Imported.Store.Changed += () =>
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() =>
                    {
                        if (Visible) RebuildImported();
                    }));
            };
            _track.ValueChanged += (s, e) =>
            {
                _trackLap = _tracks.Find(t => t.Oldest.file == _track.Value)?.Oldest;
                Filter();
            };
            _car.ValueChanged += (s, e) => Filter();
            _onlyFavorites.CheckedChanged += (s, e) => Filter();
            _app.Laps.Changed += () =>
            {
                if (IsHandleCreated)
                    BeginInvoke(new Action(() =>
                    {
                        // Out of sight, the list is read again when the page comes back.
                        if (Visible) Rebuild();
                    }));
            };
        }

        public override void Entered()
        {
            _hotkey.Value = _app.Settings.RecordHotkey;
            RefreshRecording();
            Rebuild();
        }

        public override void Tick() => RefreshRecording();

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
            (_car.Value.Length == 0 || lap.carOrdinal.ToString(CultureInfo.InvariantCulture) == _car.Value);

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
        private readonly Card _status = new Card(T.Get("connection.status.eyebrow")) { Highlight = true };
        private readonly Stat _rate = new Stat(T.Get("connection.rate"));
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
            stats.Add(_rate);
            stats.Add(_age);
            stats.Add(_car);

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
                game.Add(new TextBlock(i.ToString(CultureInfo.InvariantCulture) + ".  " + T.Get("connection.game.step" + i), Theme.Body(9.5f)));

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
            _portMessage.ForeColor = _app.Hub.Error != null ? Theme.Bad : Theme.Ok;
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
            _rate.Value = f.Fresh ? f.PacketsPerSecond.ToString(CultureInfo.InvariantCulture) + "/s" : "0/s";
            _rate.ValueColor = f.Fresh ? Theme.Ok : Theme.Text;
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

            var data = Content.Add(new Card(T.Get("settings.data.eyebrow"), T.Get(Edition.Collaborator ? "settings.data.title.collab" : "settings.data.title"), T.Get(Edition.Collaborator ? "settings.data.description.collab" : "settings.data.description")));
            var row = data.Add(new Row());
            row.Add(new PillButton(T.Get("link.folder"), PillKind.Secondary, Theme.Glyph.Folder, (s, e) => app.OpenDataFolder(null)));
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
            var about = Content.Add(new Card(T.Get("settings.about.eyebrow"), Edition.Title + " " + Application.ProductVersion, T.Get("settings.about.description")));
            var links = about.Add(new Row());
            links.Add(new PillButton("forzapaddock.racing", PillKind.Secondary, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start("https://forzapaddock.racing")));

            var licence = Content.Add(new Card(T.Get("about.licence.eyebrow"), T.Get("about.licence.title"), T.Get("about.licence.description")));
            licence.Add(new TextBlock(T.Get("about.licence.rights"), Theme.Body(9f), Theme.Muted));
            var licenceLinks = licence.Add(new Row());
            licenceLinks.Add(new PillButton(T.Get("about.licence.read"), PillKind.Secondary, Theme.Glyph.List, (s, e) => Dialogs.ShowText(FindForm(), T.Get("about.licence.read"), Licences.Project())));
            licenceLinks.Add(new PillButton(T.Get("about.licence.source"), PillKind.Ghost, Theme.Glyph.Open, (s, e) => System.Diagnostics.Process.Start(Licences.RepoUrl)));

            var parts = Content.Add(new Card(T.Get("about.thirdparty.eyebrow"), T.Get("about.thirdparty.title"), T.Get("about.thirdparty.description")));
            foreach (var (name, key) in new[] { ("three.js", "about.thirdparty.three"), ("Microsoft WebView2 SDK", "about.thirdparty.webview2"), ("Barlow", "about.thirdparty.barlow"), ("Rajdhani, Orbitron, Oswald, Saira", "about.thirdparty.boxfonts") })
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
