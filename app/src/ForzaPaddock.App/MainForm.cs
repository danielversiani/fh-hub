using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Overlay;
using ForzaPaddock.App.Pad;
using ForzaPaddock.App.Screens;
using ForzaPaddock.App.Speedo;
using ForzaPaddock.App.Ui;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The app's window (the owner's layout of 2026-12-03): the main menu on the left, a header with the
    /// part and page shown, what the app is receiving and the "turn overlays on" button; under it the overlay
    /// presets as chips (2026-12-19); the page; the part's tabs floating at the bottom, like a phone app's; and
    /// a footer.
    /// It also holds what the pages share: the telemetry, the overlays, the presets and the stores.
    /// </summary>
    internal sealed partial class MainForm : Form
    {
        private readonly bool _startHidden;
        /// <summary>Closing for good (the tray's Exit, a restart): the X's trip to the tray does not apply.</summary>
        private bool _exiting;
        private readonly Timer _timer = new Timer { Interval = 100 };
        /// <summary>Builds the window again a moment after the text size changed (<see cref="RebuildSoon"/>).</summary>
        private readonly Timer _rebuildTimer = new Timer { Interval = 350 };
        private readonly NotifyIcon _tray;
        /// <summary>The tray's "Editar caixas" / "Terminar edição" (A5 of the 2026-12-21 sweep).</summary>
        private ToolStripMenuItem? _trayEdit;
        // The window's parts: made by BuildUi, and made again on another scale or text size (RebuildUi, 2026-12-18).
        private Header _header;
        private Panel _main;
        private Panel _body;
        private SideNav _side;
        private TabBar _tabs;
        private Footer _footer;
        /// <summary>The settings search (A6, 2026-12-18): a box over the page, opened by Ctrl+F or the header's magnifier.</summary>
        private SettingsSearch _search;
        /// <summary>The overlay presets as chips under the header (the owner, 2026-12-19), one click to switch.</summary>
        private PresetChips _chips;
        private bool _rebuilding;
        /// <summary>Every page, by its tab's key.</summary>
        private readonly Dictionary<string, Page> _pages = new Dictionary<string, Page>();
        private readonly List<Section> _sections = new List<Section>();
        private readonly Dictionary<string, Section> _sectionOf = new Dictionary<string, Section>();
        private readonly Dictionary<int, string> _carNames = new Dictionary<int, string>();
        private int _carNamesVersion;
        private AnalysisPage? _analysis;
        private Page? _page;
        private Frame? _sample;

        /// <param name="preview">Only drawn to pictures (--preview): no port, no tray icon, no saving.</param>
        /// <param name="loadPreset">Turn the boxes on at once (after a restart, when they were on).</param>
        /// <param name="lapsFolder">Another folder of laps (--preview with a copy); the player's when null.</param>
        public MainForm(bool startHidden, bool preview = false, bool loadPreset = false, string? lapsFolder = null)
        {
            Laps = new LapStore(lapsFolder ?? Paths.Laps);
            _lapsCopy = lapsFolder != null;
            // The routes' shapes (pnpm app:routes) name each lap by its shape; the answers are kept apart
            // from the laps (and in the pictures' folder for --preview, so a copy's laps stay untouched).
            Routes = new LapRoutes(Laps, RouteMatcher.Load(WebView2Host.Text("ForzaPaddock.routes.json")),
                                   Path.Combine(preview && lapsFolder != null ? Laps.Folder + "-routes" : Paths.Local, "lap-routes.json"));
            // Other players' laps (2026-12-04), in a folder of their own; named by shape the same way.
            Imported = new ImportedLaps(lapsFolder != null ? Laps.Folder + "-imported" : Paths.Imported);
            ImportedRoutes = new LapRoutes(Imported.Store, Routes.Matcher,
                                           Path.Combine(preview && lapsFolder != null ? Laps.Folder + "-routes" : Paths.Local, "imported-routes.json"));
#if COLLABORATOR
            _sent = Collab.SentLaps.Load(Laps.Folder);
#endif
            _startHidden = startHidden;
            IsPreview = preview;
            // --preview may learn in memory (the Notes and Car tabs guess car numbers) but writes nothing.
            Garage.Saves = !preview;
            Theme.Init();
            Settings = AppSettings.Load();
            if (Settings.Look == null) Settings.Look = new Core.Look.AppLook();
            Settings.Look.Clean();
            // The pictures of --preview keep the site's look, whatever the player chose.
            Look = preview ? new Core.Look.AppLook() : Settings.Look;
            Speedo = new SpeedoStore(Settings, saves: !preview);
            DeltaBar = new DeltaBarStore(Settings, saves: !preview);
            // The G-force radar's records per car: read in --preview too, never written there.
            Hub = new TelemetryHub(new FileReferenceStore(), Laps, gforce: new FileGForceStore(saves: !preview));
            Hub.SetSpeedoThresholds(Speedo.ThresholdsFor);
            // The Treino part (ADR-0036, stage 0): its sounds and the lap records list; read in --preview, never written there.
            TrainingCues = new Training.TrainingStore(saves: !preview);
            LapRecords = new Training.RecordsStore(Laps, Routes.Matcher,
                                                   preview && lapsFolder != null ? Laps.Folder + "-records.json" : Training.TrainingStore.RecordsFile, saves: !preview);
            if (Settings.Ghosts == null) Settings.Ghosts = new List<Core.Delta.GhostPick>();
            if (!preview)
            {
                Imported.Store.Changed += GiveImportedToHub;
                GiveImportedToHub();
                Laps.Changed += GiveGhostsToHub;
                Imported.Store.Changed += GiveGhostsToHub;
                GiveGhostsToHub();
            }
            if (!preview)
            {
                Catalog.Start();
                News.Start();
                Updates.Start();
                Screens = new ScreenWatcher(Catalog, Garage);
            }
            else
            {
                Catalog.LoadNow();
            }
            if (Settings.Boxes == null) Settings.Boxes = Core.Presets.BoxStyle.Standard();
            Settings.Boxes.Clean();
            if (Settings.BoxOptions == null) Settings.BoxOptions = new Core.Presets.BoxOptions();
            Settings.BoxOptions.Clean();
            if (Settings.Radar == null) Settings.Radar = new Core.Delta.GhostRadarDesign();
            Settings.Radar.Clean();
            if (Settings.Pad == null) Settings.Pad = new Core.Pad.PadFeel();
            Settings.Pad.Clean();
            Controller.Feel = Settings.Pad;
            if (Settings.Xbox == null) Settings.Xbox = new Core.Pad.XboxFeel();
            Settings.Xbox.Clean();
            Xbox = new XboxLab(preview) { Feel = Settings.Xbox };
            // The tablet output (ADR-0038): the same effects and settings, sent to the tablet's app.
            Tablet = new TabletOutput(preview) { Feel = Settings.Xbox };
            // The feel presets (2026-12-15, MainForm.Feel.cs): the feel above is the one in use, each preset a copy in feel-presets\.
            LoadFeelPresets();
            PadShortcuts = new PresetPadShortcuts(this);
            Overlay = new OverlayManager(Hub, Game, Screens, Catalog, Speedo, DeltaBar)
            {
                OnlyWithGameInFront = Settings.OnlyWithGameInFront,
                OnScreen = Settings.BoxesOnScreen,
                BoxStyle = Settings.Boxes,
            };
            Overlay.Garage = Garage;
            // The upcoming races box (ADR-0030): the screens, the packets and the player's own laps.
            Races = new RacesWatch(Laps, Routes, Garage, Catalog, CarName, new RacesLog(preview));
            if (Screens != null) Screens.Races = Races;
            Overlay.Races = Races;
#if OWNER
            // The owner's sheet mode (ADR-0033): it reads the tune screens while it is on.
            if (!preview && Screens != null)
            {
                SheetMode = new Sheet.SheetMode(this);
                Screens.Sheet = SheetMode;
            }
#endif
            // The box's own button changed an option: kept like any other.
            Overlay.OptionsChanged += (s, e) => SaveSettings();
            // Esc on a box while editing ends the editing (A5 of the 2026-12-21 sweep), after the key is handled.
            Overlay.EndEditingAsked += (s, e) => BeginInvoke(new Action(() =>
            {
                if (Overlay.Editing) ToggleEditing(fromGame: true);
            }));
            ApplyBoxOptions();
            // Presets as a snapshot (the owner's decision of 2026-12-14): a move, a resize or a box added or removed changes
            // the setup on screen at once and marks the preset changed; the preset keeps its snapshot until "Atualizar
            // preset" (before, every move was written into the preset at once).
            Overlay.Moved += (s, e) => LiveBoxesChanged();
            Presets = PresetStore.LoadAll();
            // A preset from before the snapshots gets the looks in use, once: nothing changes on screen.
            var inUse = CaptureLive();
            foreach (var p in Presets)
                if (PresetSnapshot.Migrate(p, inUse) && !preview) PresetStore.SaveQuietly(p);
            Current = Presets.Find(p => p.Name == Settings.PresetName) ?? Presets[0];
            foreach (var draft in preview ? new List<Preset>() : DraftStore.LoadAll())
            {
                if (Presets.Any(p => p.Name == draft.Name) && !_drafts.ContainsKey(draft.Name)) _drafts[draft.Name] = draft;
                else _orphanDrafts.Add(draft);
            }
            // The setup on screen is the one left when the app closed (settings.json, with the looks). Without it (a file from
            // before 2026-12-14, written since by an older app, or naming a preset deleted by hand), the whole state of
            // entering the preset goes on screen, as when the player picks it: its draft's boxes and looks, else its
            // snapshot's (the review of 2026-12-14: the looks left in settings.json could be another preset's, and the
            // draft's looks were lost). On a plain update the snapshot was just given the looks in use: nothing changes.
            _drafts.TryGetValue(Current.Name, out var own);
            var kept = Settings.LiveBoxes != null && Settings.LivePreset == Current.Name;
            Setup = new Preset { Name = Current.Name, Boxes = PresetSnapshot.CopyBoxes(kept ? Settings.LiveBoxes! : Current.Boxes) };
            Settings.LiveBoxes = Setup.Boxes;
            Settings.LivePreset = Current.Name;
            if (!kept)
            {
                var (boxes, looks) = PresetSnapshot.OnEnter(Current, own, Current.Looks ?? inUse);
                PutLive(boxes, looks);
                Settings.PresetName = Current.Name;
                // Kept before the draft's file goes: its changes are in settings.json now.
                SaveSettings();
            }
            // The preset in use never has a draft: its changes are the setup on screen.
            if (_drafts.Remove(Current.Name) && !preview) DraftStore.Delete(Current.Name);
            Speedo.Renamed += SpeedometerRenamed;
            Speedo.Changed += () => _liveDirty = true;
            DeltaBar.Changed += () => _liveDirty = true;
            RefreshModified();
            if (!preview) Overlay.Preset = Setup;

            Text = Edition.Title;
            Icon = LoadIcon();
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body();
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.S(1080), Theme.S(760));
            // 620 since the Treino part (2026-12-13): with an eighth part, the menu's last top item met Settings at 600.
            MinimumSize = new Size(Theme.S(760), Theme.S(620));
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            _tray = new NotifyIcon { Icon = Icon, Text = Edition.Title, Visible = !preview };
            var menu = new ContextMenuStrip();
            menu.Items.Add(T.Get("tray.open"), null, (s, e) => ShowFromTray());
            menu.Items.Add(T.Get("button.overlaysOn"), null, (s, e) => SetLoaded(!Overlay.Loaded));
            // The edit mode from the tray too (A5 of the 2026-12-21 sweep): a player over the game ends it without the window.
            _trayEdit = (ToolStripMenuItem)menu.Items.Add(T.Get("button.edit"), null, (s, e) => ToggleEditing(fromGame: !Visible || WindowState == FormWindowState.Minimized));
            menu.Items.Add(T.Get("tray.exit"), null, (s, e) => Exit());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowFromTray();

            BuildUi();
            Go("home");
            _rebuildTimer.Tick += (s, e) => RebuildTick();

            if (preview) return;
            Hub.PacketSink = (p, shiftNow) =>
            {
                Controller.OnPacket(p, shiftNow);
                Xbox.OnPacket(p, shiftNow);
                Tablet.OnPacket(p, shiftNow);
            };
            Xbox.Start();
            // Only the owner's edition sends to the tablet (the owner, 2026-12-15: "É algo bem nichado que faz sentido pra mim
            // só"); the other editions never turn it on, even with a settings file that has it on.
            Tablet.Configure(Edition.Owner && Settings.TabletOn, Settings.TabletAddress, Settings.TabletPort, Settings.TabletCode);
            // Every finished lap goes to the records list (recorded or not); a rewind across the line takes one back.
            Hub.LapDone += LapRecords.OnLapDone;
            Hub.LapTakenBack += LapRecords.OnLapTakenBack;
            LapRecords.Start();
            Hub.Start(Settings.ListenPort, Settings.RelayPort);
            ApplyObs();
            if (Settings.LoadPresetOnStart || loadPreset) SetLoaded(true);
            // A key field waiting for keys: the app's own keys are let go until it is done (see ApplyHotkey).
            HotkeyField.CapturingChanged += ApplyHotkey;
            // The presets' controller shortcuts (2026-12-14): the field waiting for the controller, a shortcut pressed,
            // a shortcut taken from the player's hands.
            PadShortcutField.CapturingChanged += PadCapturingChanged;
            PadShortcuts.Pressed += PresetFromPad;
            PadShortcuts.Taken += shortcut => PadShortcutField.Capturing?.Take(shortcut);
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        /// <summary>
        /// Makes the window's parts, the main menu, the header, the page area, the floating tabs and the footer, then
        /// every part of the app with its tabs and pages (the owner's list of 2026-12-03; "Laps" became LABS). The
        /// constructor calls it once; <see cref="RebuildUi"/> calls it again, since the controls take their sizes and
        /// fonts when they are made (Theme.S, Theme.Body) and another screen scale or text size needs new ones.
        /// </summary>
        [MemberNotNull(nameof(_header), nameof(_main), nameof(_body), nameof(_side), nameof(_tabs), nameof(_footer), nameof(_search), nameof(_chips))]
        private void BuildUi()
        {
            _header = new Header(() => SetLoaded(!(Overlay?.Loaded ?? false)), () => Go("creator"), OpenSearch);
            _main = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            _body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            _side = new SideNav();
            _tabs = new TabBar();
            _footer = new Footer();
            // The preset chips (the owner, 2026-12-19: "trazer pra cima os presets de overlay pra facilitar a troca quando
            // for fazer pelo app e não pelos atalhos"): docked at the top like the header, and added before it, so they
            // sit under it (docked controls stack in the reverse of the order added).
            _chips = new PresetChips(this);
            _main.Controls.Add(_body);
            _main.Controls.Add(_footer);
            _main.Controls.Add(_chips);
            _main.Controls.Add(_header);
            _main.Controls.Add(_tabs);
            _tabs.BringToFront();
            // The chips hear of presets added, renamed, deleted or chosen, and of the "alterado" mark flipping (the tick
            // raises it too). Subscribed here only: RebuildUi clears the event before building the window again.
            PresetsChanged += _chips.Refresh;
            // Over everything in the page area; it places itself under the preset chips when opened.
            _search = new SettingsSearch(SearchableTabs, Go);
            _main.Controls.Add(_search);
            _search.BringToFront();
            _main.Layout += (s, e) => LayoutTabs();
            Controls.Add(_main);
            Controls.Add(_side);

            // The main menu and each part's tabs.
            var home = AddSection("home", Theme.Glyph.Home, T.Get("nav.home"));
            AddTab(home, "home", Theme.Glyph.Home, T.Get("nav.home"), new HomePage(this));
            var overlays = AddSection("overlays", Theme.Glyph.Layers, T.Get("nav.overlays"));
            AddTab(overlays, "layout", Theme.Glyph.Grid, T.Get("tab.layout"), new OverlaysPage(this));
            // One tab per overlay (the owner, 2026-12-03), in the order of the boxes.
            AddTab(overlays, "delta", Theme.Glyph.Timer, T.Get("tab.delta"), new DeltaPage(this));
            AddTab(overlays, "radar", Theme.Glyph.Radar, T.Get("tab.radar"), new RadarPage(this));
            // The pedals and the two controller boxes (2026-12-12) share the "Comandos" tab: the bar has no room for more tabs.
            AddTab(overlays, "inputs", Theme.Glyph.Pedals, T.Get("tab.inputs"), new CommandsPage(this));
            AddTab(overlays, "tyres", Theme.Glyph.Tyre, T.Get("tab.tyres"), new BoxPage(this, BoxKind.Tyres));
            AddTab(overlays, "slip", Theme.Glyph.Slip, T.Get("tab.slip"), new BoxPage(this, BoxKind.Slip));
            AddTab(overlays, "car", Theme.Glyph.Car, T.Get("tab.car"), new BoxPage(this, BoxKind.Car));
            AddTab(overlays, "tunes", Theme.Glyph.Tunes, T.Get("tab.tunes"), new BoxPage(this, BoxKind.Tunes));
            AddTab(overlays, "carnotes", Theme.Glyph.Note, T.Get("tab.carnotes"), new BoxPage(this, BoxKind.CarNotes));
            AddTab(overlays, "races", Theme.Glyph.Flag, T.Get("tab.races"), new BoxPage(this, BoxKind.Races));
            AddTab(overlays, "speedo", Theme.Glyph.Speed, T.Get("tab.speedo"), new SpeedoPage(this));
            // The four boxes that stand in for the game's HUD share one tab (2026-12-10): four more would not
            // fit the bar at the narrowest window.
            AddTab(overlays, "hud", Theme.Glyph.Hud, T.Get("tab.hud"), new HudPage(this));
            // The car's dynamics (2026-12-11): the drift angle, the G-force radar and the suspension, one tab for the three.
            AddTab(overlays, "dynamics", Theme.Glyph.Dynamics, T.Get("tab.dynamics"), new DynamicsPage(this));
            // LABS: the 3D analysis inside the window (the owner, 2026-12-03) and every lap recorded.
            var labs = AddSection("labs", Theme.Glyph.Chart, T.Get("nav.labs"));
            _analysis = new AnalysisPage(this);
            AddTab(labs, "analysis", Theme.Glyph.Chart, T.Get("tab.analysis"), _analysis);
            AddTab(labs, "laps", Theme.Glyph.List, T.Get("nav.laps"), new LapsPage(this));
            // Treino (ADR-0036; the owner, 2026-12-13: "beleza, por enquanto pode ser"), right after LABS: the cues, the
            // ghost's cues, the track tips, the lap records, the summary and the sectors of ADR-0031. Stage 0 has the
            // sounds and the records; the other tabs say what comes and when.
            var training = AddSection("training", Theme.Glyph.Training, T.Get("nav.training"));
            AddTab(training, "cues", Theme.Glyph.Volume, T.Get("tab.training.cues"), new CuesPage(this, TrainingCues));
            AddTab(training, "ghostcues", Theme.Glyph.Radar, T.Get("tab.training.ghost"), new SoonPage("ghost"));
            AddTab(training, "tips", Theme.Glyph.Bulb, T.Get("tab.training.tips"), new SoonPage("tips"));
            AddTab(training, "records", Theme.Glyph.Star, T.Get("tab.training.records"), new RecordsPage(this, LapRecords));
            AddTab(training, "summary", Theme.Glyph.List, T.Get("tab.training.summary"), new SoonPage("summary"));
            AddTab(training, "sectors", Theme.Glyph.Timer, T.Get("tab.training.sectors"), new SoonPage("sectors"));
            var notes = AddSection("notes", Theme.Glyph.Note, T.Get("nav.notes"));
            AddTab(notes, "notes", Theme.Glyph.Note, T.Get("nav.notes"), new NotesPage(this));
            var connection = AddSection("connection", Theme.Glyph.Plug, T.Get("nav.connection"));
            AddTab(connection, "connection", Theme.Glyph.Plug, T.Get("nav.connection"), new ConnectionPage(this));
            var pad = AddSection("pad", Theme.Glyph.Game, T.Get("nav.pad"));
            // The tab's key differs from the part's ("pad"): Go takes a part's key as the part, so a tab with
            // the same key opened the part's last tab instead (the owner, 2026-12-12: after Xbox, DualSense
            // could not be chosen again).
            AddTab(pad, "dualsense", Theme.Glyph.Game, T.Get("tab.dualsense"), new PadPage(this, Controller, SaveFeel));
            AddTab(pad, "xbox", Theme.Glyph.Game, T.Get("tab.xbox"), new XboxPage(this, Xbox, Tablet, Settings, SaveFeel));
            // Backing the project (the owner, 2026-12-12): who makes the app, his contacts and the donation
            // pages, one page; the header's heart button opens it too.
            var creator = AddSection("creator", Theme.Glyph.Heart, T.Get("nav.creator"));
            AddTab(creator, "creator", Theme.Glyph.Heart, T.Get("nav.creator"), new CreatorPage());
            var settings = AddSection("settings", Theme.Glyph.Settings, T.Get("nav.settings"), bottom: true);
            AddTab(settings, "general", Theme.Glyph.Settings, T.Get("tab.general"), new GeneralSettingsPage(this));
#if OWNER
            if (SheetMode != null) AddTab(settings, "sheet", Theme.Glyph.List, Sheet.SheetMode.S("Planilha", "Sheet"), new Sheet.SheetPage(this, SheetMode));
#endif
            AddTab(settings, "appearance", Theme.Glyph.Palette, T.Get("tab.appearance"), new AppearancePage(this));
            AddTab(settings, "language", Theme.Glyph.Globe, T.Get("tab.language"), new LanguagePage(this));
            AddTab(settings, "support", Theme.Glyph.Repair, T.Get("tab.support"), new SupportPage(this));
            AddTab(settings, "about", Theme.Glyph.Info, T.Get("tab.about"), new AboutPage());
            _side.Chosen += Go;
            _tabs.Chosen += Go;
            _side.Names = Look.menuNames;
        }

        /// <summary>
        /// Builds the window again at the scale and text size of the moment (2026-12-18: the scale of the monitor the
        /// window is on, and the text size live). The controls take Theme.S sizes and Theme fonts
        /// when they are made, and the pages are many, so measuring every one again would mean touching each of them:
        /// instead the code that builds the window at the start builds it again (<see cref="BuildUi"/>), and what runs
        /// stays as it is: the telemetry, the overlays, the settings, the presets, the stores. What goes is the pages'
        /// own moment (a design being arranged; the 3D analysis, which loads its laps again when its tab is shown) and
        /// their scroll, except the page shown, which comes back to the same place.
        /// </summary>
        /// <param name="scrollScale">How much the page grew (the new scale over the old), for its scroll.</param>
        public void RebuildUi(float scrollScale = 1f)
        {
            if (IsDisposed || Disposing || _rebuilding) return;
            _rebuilding = true;
            try
            {
                var tab = "home";
                foreach (var p in _pages) if (p.Value == _page) tab = p.Key;
                var lasts = _sections.ToDictionary(s => s.Key, s => s.Last);
                var scroll = _page == null ? 0 : -_page.AutoScrollPosition.Y;
                SuspendLayout();
                HelpTip.HideAll();
                var old = Controls.Cast<Control>().ToList();
                Controls.Clear();
                // The pages hear of changes through these events and are about to go; the new ones subscribe again.
                // Every subscriber lives in the window (checked 2026-12-18): one outside it would have to subscribe
                // again after a rebuild.
                PresetsChanged = null;
                RecordingChanged = null;
                GhostsChanged = null;
                FeelPresetsChanged = null;
                FeelApplied = null;
                FeelListChanged = null;
                foreach (var c in old) c.Dispose();
                _pages.Clear();
                _sections.Clear();
                _sectionOf.Clear();
                _page = null;
                _analysis = null;
                _pageStale = false;
                // The text size the player chose since (Theme.Apply) takes effect now.
                Theme.Commit();
                Font = Theme.Body();
                BackColor = Theme.Bg;
                if (IsHandleCreated) Theme.DarkTitleBar(this);
                BuildUi();
                foreach (var s in _sections)
                    if (lasts.TryGetValue(s.Key, out var last)) s.Last = last;
                MinimumSize = new Size(Theme.S(760), Theme.S(620));
                ResumeLayout(true);
                Go(_pages.ContainsKey(tab) ? tab : "home");
                if (scroll > 0 && _page != null) _page.AutoScrollPosition = new Point(0, (int)Math.Round(scroll * scrollScale));
            }
            finally
            {
                _rebuilding = false;
            }
        }

        /// <summary>
        /// The text size changed (Appearance): the window is built again a moment after the last
        /// change, never with the mouse button down, so the steps of a slider become one rebuild, and the page that
        /// asked is not disposed inside its own click (its slider keeps the mouse until the button is up).
        /// </summary>
        private void RebuildSoon()
        {
            _rebuildTimer.Stop();
            _rebuildTimer.Start();
        }

        private void RebuildTick()
        {
            // Still dragging: the timer tries again at its next tick.
            if ((Control.MouseButtons & MouseButtons.Left) != 0) return;
            _rebuildTimer.Stop();
            RebuildUi();
        }

        // What the pages share.
        public bool IsPreview { get; }

        /// <summary>How the window looks (Settings › Appearance); the site's look in --preview.</summary>
        public Core.Look.AppLook Look { get; }
        public AppSettings Settings { get; }
        public TelemetryHub Hub { get; }
        public OverlayManager Overlay { get; }
        /// <summary>The game's window: which screen it is on and whether it is in front.</summary>
        public GameWindow Game { get; } = new GameWindow();
        /// <summary>The DualSense (ADR-0026): it writes to the controller only when the player tests an effect or turns the live effects on.</summary>
        public PadLab Controller { get; } = new PadLab();
        /// <summary>The Xbox controller (ADR-0028): its four motors, only when the player tests one or turns the live effects on.</summary>
        public XboxLab Xbox { get; }
        /// <summary>The Xbox effects sent to the tablet's app while streaming (ADR-0038), only once the player turns it on.</summary>
        public TabletOutput Tablet { get; }
        /// <summary>The presets' controller shortcuts (the owner, 2026-12-14): the DualSense read only while one can fire.</summary>
        public PresetPadShortcuts PadShortcuts { get; }
        /// <summary>The training cues' settings and sound (Treino › Avisos, ADR-0036).</summary>
        public Training.TrainingStore TrainingCues { get; }
        /// <summary>The lap records list (Treino › Recordes, ADR-0036 item 8).</summary>
        public Training.RecordsStore LapRecords { get; }

        /// <summary>
        /// A page's moving preview is worth drawing now: shown, the window not minimized, and the game not
        /// in front. Behind the game nobody sees it, and each picture costs (owner, 2026-11-29: the game lost
        /// frames with the app on).
        /// </summary>
        public bool Animates(Control preview) => preview.Visible && WindowState != FormWindowState.Minimized && !Game.InFront;
        public LapStore Laps { get; }
        public CatalogStore Catalog { get; } = new CatalogStore();
        public NewsStore News { get; } = new NewsStore();
        /// <summary>Whether a newer version of the app is out (the site's /data/app.json).</summary>
        public UpdateStore Updates { get; } = new UpdateStore();

        /// <summary>The beta's term ended while the app was open: its window is up, the app closes after it.</summary>
        private bool _betaOver;
        public GarageStore Garage { get; } = new GarageStore();
        public ScreenWatcher? Screens { get; }
        public SpeedoStore Speedo { get; }
        public DeltaBarStore DeltaBar { get; }
        public List<Preset> Presets { get; private set; }

        /// <summary>The preset in use, as saved: its snapshot (2026-12-14). What is on screen is <see cref="Setup"/>.</summary>
        public Preset Current { get; private set; }

        /// <summary>
        /// The setup on screen (2026-12-14, presets as a snapshot): the boxes and their places, under the name of the preset
        /// in use; its looks are the settings' (DeltaBar, Boxes, BoxOptions, Radar, SpeedoDesign*). The boxes and the pages
        /// show it; "Atualizar preset" writes it into <see cref="Current"/>.
        /// </summary>
        public Preset Setup { get; private set; }

        /// <summary>Whether the setup on screen differs from the preset in use's snapshot ("alterado").</summary>
        public bool CurrentModified { get; private set; }

        /// <summary>What the player is told after a preset was put on screen ("" = nothing): a speedometer's design gone since.</summary>
        public string PresetNotice { get; private set; } = "";

        /// <summary>The changes left on the other presets when the player switched, by preset name (presets\drafts).</summary>
        private readonly Dictionary<string, Preset> _drafts = new Dictionary<string, Preset>(StringComparer.Ordinal);

        /// <summary>Drafts of presets no longer there: only their pictures count (a copy is never deleted while one shows it).</summary>
        private readonly List<Preset> _orphanDrafts = new List<Preset>();

        /// <summary>The setup on screen may have changed: <see cref="CurrentModified"/> is worked out again at the next tick.</summary>
        private bool _liveDirty;

        /// <summary>A preset was put on screen: the page shown reads its values again once the game is behind.</summary>
        private bool _pageStale;

        /// <summary>Raised after a preset is added, renamed, deleted or chosen.</summary>
        public event Action? PresetsChanged;

        /// <summary>A part of the app: an icon in the main menu and its tabs at the bottom.</summary>
        private sealed class Section
        {
            public Section(string key, string label)
            {
                Key = key;
                Label = label;
            }

            public string Key { get; }
            public string Label { get; }
            public List<(string key, string glyph, string label)> Tabs { get; } = new List<(string, string, string)>();
            /// <summary>The tab shown last, shown again when the part is chosen.</summary>
            public string Last { get; set; } = "";
        }

        private Section AddSection(string key, string glyph, string label, bool bottom = false)
        {
            var section = new Section(key, label);
            _sections.Add(section);
            _side.Add(key, glyph, label, bottom);
            return section;
        }

        private void AddTab(Section section, string key, string glyph, string label, Page page)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _pages[key] = page;
            _sectionOf[key] = section;
            section.Tabs.Add((key, glyph, label));
            _body.Controls.Add(page);
        }

        /// <summary>Shows a part of the app (its last tab) or a tab.</summary>
        public void Go(string key)
        {
            var section = _sections.Find(s => s.Key == key);
            string tab;
            if (section != null) tab = section.Last.Length > 0 ? section.Last : section.Tabs[0].key;
            else if (_sectionOf.TryGetValue(key, out section)) tab = key;
            else return;
            if (!_pages.TryGetValue(tab, out var page)) return;
            if (_page != null && _page != page) _page.Visible = false;
            _page = page;
            _pageStale = false;
            section.Last = tab;
            page.Visible = true;
            _side.Select(section.Key);
            _tabs.SetItems(section.Tabs, tab);
            _tabs.Visible = section.Tabs.Count > 1;
            // One page alone has no tabs: its name is enough.
            _header.Set(section.Tabs.Count > 1 ? section.Label : "", page.Title);
            page.Entered();
            page.PerformLayout();
            LayoutTabs();
            Tick();
        }

        /// <summary>Every tab with its part's name, for the settings search (<see cref="SettingsSearch"/>).</summary>
        private IEnumerable<(string section, string tabKey, string tab, Page page)> SearchableTabs()
        {
            foreach (var section in _sections)
                foreach (var (key, _, label) in section.Tabs)
                    if (_pages.TryGetValue(key, out var page)) yield return (section.Label, key, label, page);
        }

        /// <summary>Opens the settings search under the preset chips (Ctrl+F anywhere in the window, or the header's magnifier).</summary>
        private void OpenSearch()
        {
            if (_rebuilding || IsDisposed) return;
            _search.Open(_chips.Bottom);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Ctrl+F anywhere in the window (A6, 2026-12-18). A key field waiting for keys takes them before the window
            // sees them (HotkeyField.ProcessCmdKey), so a shortcut being recorded is not read as this.
            if (keyData == (Keys.Control | Keys.F))
            {
                OpenSearch();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>
        /// Puts the player's look on the window at once (colours, background, corners, shadows, glow, menu). The text size was
        /// taken by the controls when they were made: the window is built again a moment later
        /// (<see cref="RebuildSoon"/>; until 2026-12-18 it waited for the app to open again).
        /// </summary>
        public void ApplyLook()
        {
            Look.Clean();
            Color page = Theme.Bg, accent = Theme.Accent, accentText = Theme.AccentText;
            var rebuild = Theme.Apply(Look, starting: false);
            if (page != Theme.Bg || accent != Theme.Accent)
            {
                SuspendLayout();
                rebuild |= !Theme.Recolour(this, page, accent, accentText);
                ResumeLayout(false);
                if (IsHandleCreated) Theme.DarkTitleBar(this);
            }
            _side.Names = Look.menuNames;
            _tabs.Reshape();
            LookChanged?.Invoke();
            PerformLayout();
            Invalidate(true);
            LayoutTabs();
            if (rebuild) RebuildSoon();
        }

        /// <summary>Raised after the player changes the look (the 3D analysis takes the colours too).</summary>
        public event Action? LookChanged;

        /// <summary>The telemetry now (a moment of a made-up lap in --preview).</summary>
        public Frame Live()
        {
            if (!IsPreview) return Hub.Snapshot();
            return _sample ??= OverlayManager.SampleFrame();
        }

        /// <summary>
        /// A car's name from its number, once the app has learned it (else ""). Kept until a link changes
        /// (the tunes screen, driving off or the player correcting one), then looked up again.
        /// </summary>
        public string CarName(int ordinal)
        {
            var version = Garage.LinksVersion;
            if (version != _carNamesVersion)
            {
                _carNames.Clear();
                _carNamesVersion = version;
            }
            if (_carNames.TryGetValue(ordinal, out var known)) return known;
            var id = Garage.LinkOf(ordinal)?.CarId;
            var name = id == null ? null : Catalog.Catalog?.cars.FirstOrDefault(c => c.id == id)?.name;
            if (name != null) _carNames[ordinal] = name;
            return name ?? "";
        }

        private void Tick()
        {
            var f = Live();
            _header.Loaded = Overlay.Loaded;
            if (Hub.Error != null) _header.Status.Set(T.Get("status.busyShort"), Theme.Bad);
            else if (Hub.DemoOn) _header.Status.Set(T.Get("status.demoShort"), Theme.Accent);
            else if (f.Fresh) _header.Status.Set(f.Driving ? T.Format("status.receivingShort", f.PacketsPerSecond) : T.Get("status.menuShort"), Theme.Accent);
            else _header.Status.Set(T.Format("status.waitingShort", Settings.ListenPort), Theme.Faint);
            _footer.Status = Overlay.Loaded ? T.Format("footer.loaded", Current.Name) : T.Get("footer.unloaded");
            if (!IsPreview) Updates.RefreshIfOld();
            // A beta whose term ends while it is open (2026-12-21): it says so and closes; nothing keeps running.
            if (!IsPreview && !_betaOver && Updates.Term.Is == Core.BetaTerm.State.Over)
            {
                _betaOver = true;
                var term = Updates.Term;
                BeginInvoke(new Action(() =>
                {
                    Ui.BetaOver.Show(Visible ? this : null, term);
                    Exit();
                }));
            }
            var newer = Updates.Newer;
            _footer.NewVersion = newer == null ? "" : T.Format("footer.update", newer);
            Controller.Tick();
            Xbox.Tick(Game.InFront);
            Tablet.Tick();
            // The records list reads the stored laps only with the game behind (the first time, hundreds of files).
            LapRecords.Paused = Game.InFront;
            // The preset keys follow the game: registered while it is in front, let go when it is not.
            if (!IsPreview && IsHandleCreated && Game.InFront != _presetKeysFront) ApplyPresetHotkeys();
            HoldPadReader();
            if (_liveDirty) RefreshModified();
            // The feel presets' "alterado" and their automatic switch at a race start (2026-12-15).
            FeelTick(f);
            // A preset put on screen by its key: the page behind the game shows its values once the player is back.
            if (_pageStale && !Game.InFront)
            {
                _pageStale = false;
                _page?.Entered();
            }
            _page?.Tick();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Opened on a monitor with another scale than the primary's (the window centres on the mouse's screen, and
            // Theme.Init read the primary): its scale from the start, before the first paint. No WM_DPICHANGED comes
            // for a window made where it is.
            // Not for the site's pictures (--preview lays the window out off screen, where "its monitor" is whichever
            // is nearest): they keep the primary's scale, the same on every PC.
            var before = Theme.K;
            if (!IsPreview && Theme.SetDpi(WindowDpi()))
            {
                RebuildUi(Theme.K / before);
                ClientSize = new Size(Theme.S(1080), Theme.S(760));
                CenterToScreen();
            }
            Theme.DarkTitleBar(this);
            if (!IsPreview) ApplyHotkey();
        }

        /// <summary>WM_DPICHANGED: the window is on a monitor with another scale (the app is per-monitor aware, app.manifest).</summary>
        private const int WM_DPICHANGED = 0x02E0;

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        /// <summary>The DPI of the monitor the window is on (Windows 10 1607+), or 0 when Windows cannot say.</summary>
        private int WindowDpi()
        {
            try
            {
                return (int)GetDpiForWindow(Handle);
            }
            catch (EntryPointNotFoundException)
            {
                return 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        /// <summary>
        /// Takes the scale of the monitor the window moved to (A4, 2026-12-18): Theme.K follows it, the window is built
        /// again and takes the bounds Windows suggests (the same size in inches, so the window neither grows nor
        /// shrinks on the way). The overlays are left alone: they follow the game's screen on their own.
        /// </summary>
        private void TakeMonitorScale(int dpi, Rectangle suggested)
        {
            var before = Theme.K;
            if (Theme.SetDpi(dpi)) RebuildUi(Theme.K / before);
            if (!suggested.IsEmpty) Bounds = suggested;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED && !IsPreview)
            {
                // LOWORD(wParam) is the new DPI; lParam points at the bounds Windows suggests for the window there.
                // Handled here, not left to WinForms: on .NET Framework it scales nothing without an app.config
                // opt-in, and the controls are made again anyway (RebuildUi). DefWndProc keeps Windows' own bookkeeping.
                DefWndProc(ref m);
                var dpi = (int)((long)m.WParam & 0xffff);
                var suggested = m.LParam == IntPtr.Zero ? Rectangle.Empty : Marshal.PtrToStructure<RECT>(m.LParam).ToRectangle();
                TakeMonitorScale(dpi, suggested);
                return;
            }
            if (m.Msg == Hotkey.WM_HOTKEY && m.WParam.ToInt32() == RecordHotkeyId)
            {
                ToggleRecording(fromHotkey: true);
                return;
            }
            if (m.Msg == Hotkey.WM_HOTKEY && m.WParam.ToInt32() == EditHotkeyId)
            {
                ToggleEditing(fromGame: true);
                return;
            }
#if OWNER
            if (m.Msg == Hotkey.WM_HOTKEY && m.WParam.ToInt32() == SheetHotkeyId)
            {
                SheetMode?.Toggle();
                return;
            }
#endif
            // The presets' keys, both kinds (MainForm.Shortcuts.cs).
            if (m.Msg == Hotkey.WM_HOTKEY && _presetKeys.ContainsKey(m.WParam.ToInt32()))
            {
                PresetFromKey(m.WParam.ToInt32());
                return;
            }
            base.WndProc(ref m);
        }

        // ---- Recording laps for the 3D analysis ----

        private const int RecordHotkeyId = 0x4650;
        private bool _hotkeyOn;

        /// <summary>Why the recording keys could not be set ("" when they work, or there are none).</summary>
        public string HotkeyError { get; private set; } = "";

        /// <summary>The edit mode's key (A5 of the 2026-12-21 sweep; <see cref="AppSettings.EditHotkey"/>).</summary>
        private const int EditHotkeyId = 0x4652;
        private bool _editHotkeyOn;

        /// <summary>Why the edit mode's key could not be set ("" when it works, or there is none).</summary>
        public string EditHotkeyError { get; private set; } = "";

#if OWNER
        /// <summary>The owner's sheet mode (ADR-0033), or null in --preview or without the OCR.</summary>
        public Sheet.SheetMode? SheetMode { get; private set; }
        private const int SheetHotkeyId = 0x4651;
        private bool _sheetHotkeyOn;
#endif

        /// <summary>Why the sheet mode's keys could not be set (the owner's edition; "" otherwise).</summary>
        public string SheetHotkeyError { get; private set; } = "";

        /// <summary>Raised when recording starts or stops.</summary>
        public event Action? RecordingChanged;

        public void ToggleRecording(bool fromHotkey = false)
        {
            Hub.RecordingLaps = !Hub.RecordingLaps;
            RecordingChanged?.Invoke();
            // With the game in front the window is not seen: a notice over the game says what happened.
            if (fromHotkey || !Visible || WindowState == FormWindowState.Minimized)
                Overlay.Notice(Hub.RecordingLaps ? T.Get("laps.record.on") : T.Get("laps.record.off"), Hub.RecordingLaps);
        }

        /// <summary>
        /// Registers the recording keys from the settings (again after a change), and the preset keys. While a key field
        /// waits for keys (<see cref="HotkeyField.Capturing"/>), every key of the app is let go, so the keys pressed reach
        /// the field instead of setting off what they do; the field gives them back when it is done.
        /// </summary>
        public void ApplyHotkey()
        {
            if (IsPreview || !IsHandleCreated) return;
            if (_hotkeyOn) Hotkey.Unregister(Handle, RecordHotkeyId);
            _hotkeyOn = false;
            if (_editHotkeyOn) Hotkey.Unregister(Handle, EditHotkeyId);
            _editHotkeyOn = false;
#if OWNER
            if (_sheetHotkeyOn) Hotkey.Unregister(Handle, SheetHotkeyId);
            _sheetHotkeyOn = false;
#endif
            ApplyPresetHotkeys();
            if (HotkeyField.Capturing != null) return;
            HotkeyError = "";
            EditHotkeyError = "";
            if (Hotkey.TryParse(Settings.EditHotkey, out var editKeys))
            {
                _editHotkeyOn = Hotkey.Register(Handle, EditHotkeyId, editKeys);
                if (!_editHotkeyOn) EditHotkeyError = T.Format("laps.hotkey.taken", Hotkey.Text(editKeys));
            }
#if OWNER
            SheetHotkeyError = "";
            if (SheetMode != null && Hotkey.TryParse(Settings.SheetHotkey, out var sheetKeys))
            {
                _sheetHotkeyOn = Hotkey.Register(Handle, SheetHotkeyId, sheetKeys);
                if (!_sheetHotkeyOn) SheetHotkeyError = T.Format("laps.hotkey.taken", Hotkey.Text(sheetKeys));
            }
#endif
            if (!Hotkey.TryParse(Settings.RecordHotkey, out var keys)) return;
            _hotkeyOn = Hotkey.Register(Handle, RecordHotkeyId, keys);
            if (!_hotkeyOn) HotkeyError = T.Format("laps.hotkey.taken", Hotkey.Text(keys));
        }

        // ---- OBS ----

        /// <summary>The boxes for OBS, or null when it is off.</summary>
        public Obs.ObsServer? ObsServer { get; private set; }

        /// <summary>Starts, restarts or stops the OBS server from the settings.</summary>
        public void ApplyObs()
        {
            Overlay.Obs = null;
            ObsServer?.Dispose();
            ObsServer = null;
            Overlay.ObsSize = new Size(Math.Max(320, Settings.ObsWidth), Math.Max(180, Settings.ObsHeight));
            Overlay.OnScreen = Settings.BoxesOnScreen;
            if (IsPreview || !Settings.ObsOn) return;
            ObsServer = new Obs.ObsServer(Settings.ObsPort, Settings.ObsNetwork);
            ObsServer.Start();
            if (ObsServer.Running) Overlay.Obs = ObsServer;
        }

        /// <summary>The tabs float at the bottom of the page, over it, centred.</summary>
        private void LayoutTabs()
        {
            var room = _main.ClientSize.Width;
            _tabs.FitTo(room - Theme.S(24));
            var width = _tabs.PreferredWidth;
            var height = _tabs.PreferredHeight;
            _tabs.SetBounds((room - width) / 2, _main.ClientSize.Height - _footer.Height - height - Theme.S(8), width, height);
        }

        protected override void SetVisibleCore(bool value)
        {
            // Started with Windows: stay in the tray until the player opens the window.
            if (_startHidden && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        /// <summary>
        /// The X closes the app, unless the player chose to send it to the tray (Settings › General). The
        /// tray's Exit, a restart and Windows shutting down always close. Minimising is a normal minimise
        /// (the owner's request, 2026-12-04: it used to hide the window in the tray).
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && !IsPreview && Settings.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }

        /// <summary>Closes the app for good, even with "close to the tray" on.</summary>
        public void Exit()
        {
            _exiting = true;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Dispose();
            _rebuildTimer.Dispose();
            if (_hotkeyOn) Hotkey.Unregister(Handle, RecordHotkeyId);
            if (_editHotkeyOn) Hotkey.Unregister(Handle, EditHotkeyId);
#if OWNER
            if (_sheetHotkeyOn) Hotkey.Unregister(Handle, SheetHotkeyId);
#endif
            HotkeyField.CapturingChanged -= ApplyHotkey;
            UnregisterPresetKeys();
            PadShortcutField.CapturingChanged -= PadCapturingChanged;
            PadShortcuts.Hold(false);
            PadReader.Shared.ButtonSink = null;
            Overlay.Dispose();
            PadReader.Shared.Dispose();
            ObsServer?.Dispose();
            Screens?.Dispose();
            Hub.Dispose();
            // After the telemetry: the last lap is in, and the list is written once more.
            LapRecords.Dispose();
            TrainingCues.Dispose();
            Controller.Dispose();
            Xbox.Dispose();
            // After the telemetry: the last "zero now" datagrams go to the tablet, up to 0.3 s.
            Tablet.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
            // The files a switch wrote on a worker thread (Paths.WriteTextSoon): up to 2 s for the last of them.
            Paths.Flush(2000);
            base.OnFormClosed(e);
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // Actions the pages call.

        public void SaveSettings()
        {
            if (!IsPreview) Settings.Save();
            // Almost every look is changed by a page that then saves: the preset's "alterado" is worked out again.
            _liveDirty = true;
        }

        /// <summary>Puts the boxes' options, the radar's and the slope choice where they are used.</summary>
        public void ApplyBoxOptions()
        {
            var options = Settings.BoxOptions!;
            options.Clean();
            Settings.Radar!.Clean();
            var slope = Settings.SlopeAware;
            var basis = Settings.Radar.Basis;
            var target = options.TimesTarget;
            Hub.Configure(s =>
            {
                options.ApplyTo(s.Slip);
                s.Speedo.SlopeAware = slope;
                s.Laps.SectorBasis = basis;
                // The times box's "Target" row (its option).
                s.HudTarget = target;
                // The drift angle's threshold and when its box shows, the G-force radar's smoothing.
                options.ApplyDynamicsTo(s);
            });
            Overlay.Options = options;
            Overlay.Radar = Settings.Radar;
            // The player's controller box: the controller itself, or what the game receives.
            Hub.PadSource = options.PadSource;
            _liveDirty = true;
        }

        public void ApplyPorts(int listen, int relay)
        {
            Settings.ListenPort = listen;
            Settings.RelayPort = relay;
            SaveSettings();
            Hub.Start(listen, relay);
            Tick();
        }

        /// <summary>
        /// Chooses a preset ("Use" in the window, or its key with the game in front: PresetFromKey) and puts its snapshot on
        /// screen, boxes, places and looks (the owner's decision of 2026-12-14). The changes not written into the preset
        /// left are kept as its draft, and the chosen preset's own draft, when it has one, comes back instead of its
        /// snapshot, still marked changed (the agent's suggestion). No dialog and no window activated on the way: the
        /// key calls it with the game in front.
        /// </summary>
        public void UsePreset(Preset preset) => SwitchTo(preset, keepDraft: true);

        /// <param name="keepDraft">False when the preset left is deleted, or its changes went into a new preset.</param>
        private void SwitchTo(Preset preset, bool keepDraft)
        {
            if (keepDraft && preset != Current && Presets.Contains(Current)) KeepDraft();
            Current = preset;
            _drafts.TryGetValue(preset.Name, out var draft);
            // Every preset has its snapshot once read (PresetSnapshot.Migrate): the looks on screen are only a fallback.
            var (boxes, looks) = PresetSnapshot.OnEnter(preset, draft, preset.Looks ?? CaptureLive());
            PutLive(boxes, looks);
            Settings.PresetName = preset.Name;
            SaveSettings();
            // Its changes are the setup on screen now (in settings.json): the draft's file goes.
            if (draft != null) DropDraft(preset.Name);
            RefreshModified(quiet: true);
            // Its linked feel preset, if it has one (2026-12-15, Preset.FeelPreset).
            FollowFeelLink(preset);
            PresetsChanged?.Invoke();
        }

        /// <summary>The looks on screen now, as a preset's snapshot keeps them (copies).</summary>
        private PresetLooks CaptureLive() =>
            PresetLooks.Capture(DeltaBar.Design, Settings.Radar!, Settings.Boxes!, Settings.BoxOptions!, Speedo.SlotNames);

        /// <summary>A speedometer's kept name as the design it shows: a design gone since and the default are the same.</summary>
        private string SpeedometerShown(string name) => Speedo.Shown(name);

        /// <summary>
        /// Puts boxes and looks on screen: the looks into the settings' own objects (the pages and the boxes keep them), the
        /// boxes' places into <see cref="Setup"/>. A speedometer whose design is gone shows the first style, with a notice.
        /// Written to settings.json by the caller.
        /// </summary>
        private void PutLive(List<BoxPlacement> boxes, PresetLooks looks)
        {
            var names = looks.ApplyTo(DeltaBar.Design, Settings.Radar!, Settings.Boxes!, Settings.BoxOptions!);
            var gone = looks.MissingSpeedometers(Speedo.Exists);
            foreach (var (slot, _) in gone) names[slot] = "";
            PresetNotice = string.Join(" ", gone.Select(g => T.Format("presets.speedoGone", T.Get("box." + Core.Speedo.SpeedoSlots.KindOf(g.slot)), Current.Name, g.name)));
            Speedo.SetSlotNames(names);
            Setup.Name = Current.Name;
            Setup.Boxes = boxes;
            Settings.LiveBoxes = boxes;
            Settings.LivePreset = Current.Name;
            ApplyBoxOptions();
            DeltaBar.Touch();
            if (!IsPreview) Overlay.Preset = Setup;
            _pageStale = true;
        }

        /// <summary>
        /// Leaving the preset in use: its changes not written into it become its draft, or its draft goes when there are
        /// none. Worked out only when something may have changed.
        /// </summary>
        private void KeepDraft()
        {
            var draft = !_liveDirty && !CurrentModified ? null : PresetSnapshot.DraftOnLeave(Current, Setup.Boxes, CaptureLive(), SpeedometerShown);
            if (draft == null)
            {
                DropDraft(Current.Name);
                return;
            }
            _drafts[Current.Name] = draft;
            if (!IsPreview) DraftStore.Save(draft);
        }

        private void DropDraft(string name)
        {
            if (_drafts.Remove(name) && !IsPreview) DraftStore.Delete(name);
        }

        /// <summary>
        /// A preset takes a name (new, renamed, the HUD's): a draft of that name is not its. One left by a preset of that name
        /// deleted outside the app goes too (file names ignore case), and its pictures unless something else shows them.
        /// </summary>
        private void ClaimName(string name)
        {
            var gone = _orphanDrafts.Where(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (_drafts.TryGetValue(name, out var own)) gone.Add(own);
            if (gone.Count == 0) return;
            _orphanDrafts.RemoveAll(d => gone.Contains(d));
            _drafts.Remove(name);
            if (!IsPreview) DraftStore.Delete(name);
            ReleaseImages(gone.SelectMany(d => d.Looks?.Images ?? Enumerable.Empty<string>()));
        }

        /// <summary>Works out again whether the setup on screen differs from the preset's snapshot; the pages hear of a change.</summary>
        private void RefreshModified(bool quiet = false)
        {
            _liveDirty = false;
            var modified = PresetSnapshot.Modified(Current, Setup.Boxes, CaptureLive(), SpeedometerShown);
            if (modified == CurrentModified) return;
            CurrentModified = modified;
            if (!quiet) PresetsChanged?.Invoke();
        }

        /// <summary>Whether a preset has changes not written into it: the one in use on screen, any other in its draft.</summary>
        public bool IsModified(Preset preset) => preset == Current ? CurrentModified : _drafts.ContainsKey(preset.Name);

        /// <summary>
        /// "Atualizar preset" (the owner, 2026-12-14: "tem que criar um botão de atualizar o preset"): the setup on screen,
        /// boxes, places and looks, becomes the preset's snapshot.
        /// </summary>
        public void UpdatePreset()
        {
            foreach (var b in Setup.Boxes) b.Clamp();
            var before = Current.Looks?.Images.ToList() ?? new List<string>();
            Current.Boxes = PresetSnapshot.CopyBoxes(Setup.Boxes);
            Current.Looks = CaptureLive();
            if (!IsPreview) PresetStore.Save(Current);
            DropDraft(Current.Name);
            PresetNotice = "";
            SaveSettings();
            ReleaseImages(before);
            RefreshModified(quiet: true);
            PresetsChanged?.Invoke();
        }

        /// <summary>"Descartar alterações": the preset's snapshot goes back on screen, after the player confirms.</summary>
        public void DiscardChanges()
        {
            if (!Dialogs.Confirm(this, T.Get("presets.discard"), T.Format("presets.discard.confirm", Current.Name), T.Get("presets.discard"), danger: true)) return;
            var before = LiveImages();
            DropDraft(Current.Name);
            var (boxes, looks) = PresetSnapshot.OnEnter(Current, null, Current.Looks ?? CaptureLive());
            PutLive(boxes, looks);
            SaveSettings();
            ReleaseImages(before);
            RefreshModified(quiet: true);
            PresetsChanged?.Invoke();
        }

        /// <summary>A box was moved, resized, added or removed on screen: kept in settings.json, the preset marked changed.</summary>
        private void LiveBoxesChanged()
        {
            Settings.LiveBoxes = Setup.Boxes;
            Settings.LivePreset = Current.Name;
            SaveSettings();
        }

        /// <summary>A design of the library was renamed: every snapshot and draft that showed it follows it.</summary>
        private void SpeedometerRenamed(string from, string to)
        {
            foreach (var preset in Presets)
                if (preset.Looks != null && preset.Looks.RenameSpeedometer(from, to) && !IsPreview) PresetStore.SaveQuietly(preset);
            foreach (var draft in _drafts.Values)
                if (draft.Looks != null && draft.Looks.RenameSpeedometer(from, to) && !IsPreview) DraftStore.Save(draft);
            _liveDirty = true;
        }

        /// <summary>The pictures on screen now: the picture boxes' and the boxes' background pictures, the delta bar's included.</summary>
        private List<string> LiveImages() => PresetLooks.ImagesOf(Settings.BoxOptions, Settings.Boxes, DeltaBar.Design).ToList();

        /// <summary>
        /// Every picture still shown somewhere: on screen, in a preset's snapshot or in a draft (2026-12-14). A copy is
        /// deleted only when none of them shows it.
        /// </summary>
        public HashSet<string> ImagesInUse() =>
            PresetSnapshot.ImagesInUse(LiveImages(), Presets.Concat(_drafts.Values).Concat(_orphanDrafts));

        /// <summary>The copies of these pictures that nothing shows any more are deleted (never in --preview).</summary>
        private void ReleaseImages(IEnumerable<string> before)
        {
            if (IsPreview) return;
            var inUse = ImagesInUse();
            foreach (var name in before.Distinct(StringComparer.OrdinalIgnoreCase))
                if (!inUse.Contains(name)) ImageArt.Release(name, inUse);
        }

        public void SetBox(BoxKind kind, bool present)
        {
            if (IsPreview) return;
            Overlay.SetBox(kind, present);
            LiveBoxesChanged();
            PresetsChanged?.Invoke();
        }

        /// <summary>Puts a box of the setup at a place in shares of the screen (its centre and width), turned on if it was off.</summary>
        public void PlaceBox(BoxKind kind, double centreX, double centreY, double width)
        {
            if (IsPreview) return;
            Overlay.PlaceBox(kind, centreX, centreY, width);
            LiveBoxesChanged();
            PresetsChanged?.Invoke();
        }

        /// <summary>
        /// Closes the app and opens it again (a new language), with the boxes on if they were. The new
        /// copy waits for this one to let go of the Data Out port.
        /// </summary>
        public void Restart()
        {
            if (IsPreview) return;
            SaveSettings();
            var args = "--restarted" + (Overlay.Loaded ? " --load-preset" : "");
            var exe = Application.ExecutablePath;
            Exit();
            System.Diagnostics.Process.Start(exe, args);
        }

        public void SetLoaded(bool loaded)
        {
            Overlay.Loaded = loaded;
            if (_tray.ContextMenuStrip != null) _tray.ContextMenuStrip.Items[1].Text = loaded ? T.Get("button.overlaysOff") : T.Get("button.overlaysOn");
            Tick();
        }

        /// <param name="fromGame">
        /// Asked from over the game (Esc on a box, the edit key, the tray with the window away): a notice over the game says
        /// what happened, as for the recording key.
        /// </param>
        public void ToggleEditing(bool fromGame = false)
        {
            Overlay.Editing = !Overlay.Editing;
            // The Home's first steps (item A10 of the UX pass, 2026-12-18): the edit mode opened once is remembered. This
            // is the only place the edit mode is turned on or off: the Layout's button, the tray, the edit key and Esc on a
            // box (A5 of the 2026-12-21 sweep).
            if (Overlay.Editing && (Settings.FirstSteps ??= new FirstSteps()).MarkEditOpened()) SaveSettings();
            if (_trayEdit != null) _trayEdit.Text = T.Get(Overlay.Editing ? "button.editDone" : "button.edit");
            // The edit button first in the presets row (2026-12-21) says the same.
            _chips?.Refresh();
            if (fromGame) Overlay.Notice(T.Get(Overlay.Editing ? "edit.notice.on" : "edit.notice.off"), Overlay.Editing ? Theme.Accent : Color.FromArgb(0x9a, 0xa1, 0xa9));
            Tick();
        }

        /// <summary>
        /// Gives the edit mode its key ("" = none), the same way as <see cref="SetNextPresetHotkey"/>: refused, with the reason
        /// given back, when another of the app's keys already is that key; "" when it was set.
        /// </summary>
        public string SetEditHotkey(string keys)
        {
            var holder = KeyHolder(EditOwner, Hotkey.Canonical(keys), ShortcutSide.App);
            if (holder.Length > 0) return holder;
            Settings.EditHotkey = keys;
            SaveSettings();
            ApplyHotkey();
            return "";
        }

        public void ToggleDemo()
        {
            Hub.SetDemo(!Hub.DemoOn);
            Tick();
        }

        /// <summary>
        /// "Novo preset": the setup on screen, boxes, places and looks, as a new preset. Its changes go into the new one, so
        /// the preset left keeps its snapshot, without a draft ("salvar como"; the agent's suggestion).
        /// </summary>
        public void NewPreset()
        {
            var name = Dialogs.Ask(this, T.Get("button.newPreset"), T.Get("prompt.newPreset"))?.Trim();
            if (string.IsNullOrEmpty(name)) return;
            // A name already taken (its file, as Windows names files: case ignored) replaces that preset only once the
            // player says so (the review of 2026-12-14: it was replaced without a word, its snapshot, draft, key and
            // controller button lost). Its key and controller button go to the new one (the agent's suggestion).
            var replaced = PresetsNamed(name!);
            if ((replaced.Count > 0 || (!IsPreview && PresetStore.FileTaken(name!)))
                && !Dialogs.Confirm(this, T.Get("button.newPreset"), T.Format("presets.replace.confirm", replaced.Count > 0 ? replaced[0].Name : name!), T.Get("presets.replace"), danger: true))
                return;
            foreach (var b in Setup.Boxes) b.Clamp();
            // Otherwise a key and a controller shortcut belong to one preset: the copy starts without them.
            var copy = new Preset
            {
                Name = name!, Boxes = PresetSnapshot.CopyBoxes(Setup.Boxes), Looks = CaptureLive(),
                Hotkey = replaced.Count > 0 ? replaced[0].Hotkey : "", PadShortcut = replaced.Count > 0 ? replaced[0].PadShortcut : "",
                FeelPreset = replaced.Count > 0 ? replaced[0].FeelPreset : "",
            };
            var images = new List<string>();
            foreach (var p in replaced)
            {
                images.AddRange(p.Looks?.Images ?? Enumerable.Empty<string>());
                if (_drafts.TryGetValue(p.Name, out var draft)) images.AddRange(draft.Looks?.Images ?? Enumerable.Empty<string>());
                Presets.Remove(p);
                DropDraft(p.Name);
            }
            ClaimName(name!);
            Presets.Add(copy);
            if (!IsPreview) PresetStore.Save(copy);
            SwitchTo(copy, keepDraft: false);
            ReleaseImages(images);
            ApplyPresetHotkeys();
        }

        /// <summary>
        /// The presets whose file a preset of this name would write over: the same file name as Windows reads it (case
        /// ignored, the characters a file name cannot have replaced). <paramref name="except"/> is left out.
        /// </summary>
        private List<Preset> PresetsNamed(string name, Preset? except = null)
        {
            var file = PresetStore.FileOf(name);
            return Presets.Where(p => p != except && string.Equals(PresetStore.FileOf(p.Name), file, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public void RenamePreset(Preset preset)
        {
            var name = Dialogs.Ask(this, T.Get("button.rename"), T.Get("prompt.renamePreset"), preset.Name)?.Trim();
            if (string.IsNullOrEmpty(name) || name == preset.Name) return;
            // Another preset's file, or a file not loaded, is never written over (the review of 2026-12-14: "a" next to
            // "A" did); a change of case only keeps the preset's own file.
            var ownFile = string.Equals(PresetStore.FileOf(name!), PresetStore.FileOf(preset.Name), StringComparison.OrdinalIgnoreCase);
            if (PresetsNamed(name!, preset).Count > 0 || (!IsPreview && !ownFile && PresetStore.FileTaken(name!)))
            {
                Dialogs.Tell(this, T.Get("button.rename"), T.Format("presets.nameTaken", name!));
                return;
            }
            var old = preset.Name;
            PresetStore.Delete(preset);
            preset.Name = name!;
            PresetStore.Save(preset);
            // Its draft goes with it; a draft left by a preset of the new name before is not its.
            ClaimName(preset.Name);
            if (_drafts.TryGetValue(old, out var draft))
            {
                DropDraft(old);
                draft.Name = preset.Name;
                _drafts[preset.Name] = draft;
                if (!IsPreview) DraftStore.Save(draft);
            }
            if (preset == Current)
            {
                Setup.Name = preset.Name;
                Settings.PresetName = preset.Name;
                Settings.LivePreset = preset.Name;
                SaveSettings();
            }
            // The key goes with the preset (it is in the preset's file); the reasons given name the presets.
            ApplyPresetHotkeys();
            PresetsChanged?.Invoke();
        }

        public void DeletePreset(Preset preset)
        {
            if (Presets.Count <= 1) return;
            if (!Dialogs.Confirm(this, T.Get("button.delete"), T.Format("prompt.delete", preset.Name), T.Get("button.delete"), danger: true)) return;
            // Its pictures (and, for the one in use, those on screen) go unless another preset, a draft or the screen shows them.
            var before = (preset.Looks?.Images ?? Enumerable.Empty<string>())
                .Concat(_drafts.TryGetValue(preset.Name, out var draft) ? draft.Looks?.Images ?? Enumerable.Empty<string>() : Enumerable.Empty<string>())
                .Concat(preset == Current ? LiveImages() : new List<string>()).ToList();
            PresetStore.Delete(preset);
            Presets.Remove(preset);
            DropDraft(preset.Name);
            ApplyPresetHotkeys();
            if (preset == Current) SwitchTo(Presets[0], keepDraft: false);
            else PresetsChanged?.Invoke();
            ReleaseImages(before);
        }

        /// <summary>
        /// "Criar preset HUD completa" (the HUD tab): a new preset laid out like the game's own HUD
        /// (<see cref="Preset.Hud"/>), named "HUD Forza Paddock" (with a number when the name is taken),
        /// chosen and loaded, so the boxes show over the game at once. Returns its name.
        /// </summary>
        public string CreateHudPreset()
        {
            var first = T.Get("hud.preset.name");
            var name = first;
            // Preset files are named after the preset, and Windows' file names ignore case. A file of that
            // name not loaded (unreadable, or renamed by hand) is never written over either.
            for (var n = 2; Presets.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) || (!IsPreview && PresetStore.FileTaken(name)); n++)
                name = first + " " + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var preset = Preset.Hud(name);
            // Its boxes are the HUD's; its looks, the ones on screen (2026-12-14).
            preset.Looks = CaptureLive();
            ClaimName(name);
            Presets.Add(preset);
            if (!IsPreview) PresetStore.Save(preset);
            ApplyPresetHotkeys();
            UsePreset(preset);
            if (!IsPreview) SetLoaded(true);
            return name;
        }

        // ---- Recorded laps: the Laps page and the 3D analysis use the same actions ----

#if COLLABORATOR
        // One copy for both: two would write over each other's list of sent laps.
        private readonly Collab.SentLaps _sent;
#endif

        /// <summary>This edition sends laps (the collaborators' one).</summary>
        public bool CanSend => Edition.Collaborator;

        /// <summary>"lap" or "benchmark" for a lap already sent, "sending" meanwhile, "" otherwise.</summary>
        public string SentAs(string file)
        {
#if COLLABORATOR
            return _sent.StateOf(file);
#else
            return "";
#endif
        }

        /// <summary>Asks what the lap is and sends it (nothing happens in the public edition).</summary>
        public void SendLap(IWin32Window owner, LapInfo lap)
        {
#if COLLABORATOR
            Collab.CollabUi.Send(this, owner, lap, _sent);
#endif
        }

        public void ToggleFavorite(IWin32Window owner, LapInfo lap)
        {
            if (!Laps.SetFavorite(lap.file, !lap.favorite))
                Dialogs.Tell(owner, T.Get("laps.favorite.add"), T.Get("laps.favorite.unreadable"));
        }

        /// <summary>Deletes a lap after asking.</summary>
        public void DeleteLap(IWin32Window owner, LapInfo lap)
        {
            var question = T.Format("laps.delete.question", HomePage.LapTime((float)lap.time) + "  ·  " + LapsPage.Describe(this, lap));
            if (lap.favorite) question += " " + T.Get("laps.delete.favorite");
            if (Dialogs.Confirm(owner, T.Get("laps.delete"), question, T.Get("button.delete"), danger: true)) Laps.Delete(new[] { lap.file });
        }

        /// <summary>The 3D analysis (LABS), on a given lap when one is named.</summary>
        public void OpenAnalysis(string? file)
        {
            if (file != null) _analysis?.ShowLap(file);
            Go("analysis");
        }

        /// <summary>Which route each lap is (by shape), worked out once per lap file.</summary>
        public LapRoutes Routes { get; }

        /// <summary>The upcoming races box's data (ADR-0030).</summary>
        public RacesWatch Races { get; }

        /// <summary>Laps other players exported (LABS › Voltas, the 3D analysis and the delta bar).</summary>
        public ImportedLaps Imported { get; }

        private LapRoutes ImportedRoutes { get; }

        /// <summary>The route's name, the "custom" mark and the player's name for the track, on each lap.</summary>
        public void NameLaps(List<LapInfo> laps)
        {
            Routes.Name(laps, Settings.TrackNames ?? new List<TrackName>());
            // Laps not worked out yet: in the background, then the lists show their names. The pictures of
            // --preview only on a copy of the laps.
            if (!IsPreview || _lapsCopy) FindRoutes(Routes, Laps, laps);
        }

        /// <summary>
        /// The imported laps, named like the player's own, with their driver and with
        /// <see cref="ImportedLaps.Prefix"/> before each file name (so the lists and the 3D view tell them apart).
        /// </summary>
        public List<LapInfo> ImportedList()
        {
            var laps = Imported.List();
            foreach (var lap in laps) lap.carName = CarName(lap.carOrdinal);
            ImportedRoutes.Name(laps, Settings.TrackNames ?? new List<TrackName>());
            if (!IsPreview || _lapsCopy) FindRoutes(ImportedRoutes, Imported.Store, laps);
            foreach (var lap in laps) lap.file = ImportedLaps.Id(lap.file);
            return laps;
        }

        /// <summary>For --preview on a copy of the laps: every lap's route worked out before the pictures.</summary>
        internal void FillRoutesNow()
        {
            Routes.Fill(Laps.List());
            ImportedRoutes.Fill(Imported.Store.List());
        }

        private readonly HashSet<LapRoutes> _findingRoutes = new HashSet<LapRoutes>();
        private readonly bool _lapsCopy;

        private void FindRoutes(LapRoutes routes, LapStore store, List<LapInfo> laps)
        {
            if (_findingRoutes.Contains(routes) || laps.All(l => routes.TryGet(l.file, out _))) return;
            _findingRoutes.Add(routes);
            var all = store.List();
            System.Threading.Tasks.Task.Run(() =>
            {
                bool added;
                try
                {
                    added = routes.Fill(all);
                }
                catch (IOException)
                {
                    added = false;
                }
                if (IsDisposed || !IsHandleCreated)
                {
                    _findingRoutes.Remove(routes);
                    return;
                }
                BeginInvoke(new Action(() =>
                {
                    _findingRoutes.Remove(routes);
                    if (added) store.NotifyChanged();
                }));
            });
        }

        /// <summary>The delta bar's "imported lap" reference: every imported lap, read in the background.</summary>
        private void GiveImportedToHub()
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    Hub.SetImportedLaps(Imported.References());
                }
                catch (IOException)
                {
                    // Read again at the next import or delete.
                }
            });
        }

        private readonly object _ghostsLock = new object();
        private int _ghostsStamp;

        /// <summary>
        /// The ghosts the player chose (LABS › Voltas; ADR-0029, stage 3), read in the background and given
        /// to the tracker in their order; a lap that is gone (deleted) comes off the list. Called from any
        /// thread: the laps' store changes when a lap is recorded while driving.
        /// </summary>
        private void GiveGhostsToHub()
        {
            List<Core.Delta.GhostPick> picks;
            lock (_ghostsLock) picks = Settings.Ghosts!.ToList();
            var stamp = System.Threading.Interlocked.Increment(ref _ghostsStamp);
            System.Threading.Tasks.Task.Run(() =>
            {
                var refs = new List<LapReference>();
                var gone = new List<string>();
                foreach (var pick in picks)
                {
                    var imported = ImportedLaps.IsId(pick.file, out var name);
                    var store = imported ? Imported.Store : Laps;
                    var file = imported ? name : pick.file;
                    try
                    {
                        if (!File.Exists(Path.Combine(store.Folder, file)))
                        {
                            gone.Add(pick.file);
                            continue;
                        }
                        var text = store.Read(file);
                        var lap = text == null ? null : Json.Read<RecordedLap>(text);
                        if (lap == null) continue;
                        var r = SharedLap.Reference(lap, imported ? Imported.Driver(name) : "");
                        if (r.Samples.Count >= 2) refs.Add(r);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                    {
                        // Read again at the next change.
                    }
                }
                // A later call (another change meanwhile) has the newer list.
                if (stamp != System.Threading.Volatile.Read(ref _ghostsStamp)) return;
                Hub.SetChosenGhosts(refs);
                if (gone.Count == 0 || IsDisposed || !IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    bool changed;
                    lock (_ghostsLock) changed = Core.Delta.GhostPicks.Prune(Settings.Ghosts!, gone);
                    if (!changed) return;
                    SaveSettings();
                    GhostsChanged?.Invoke();
                }));
            });
        }

        /// <summary>The chosen ghosts changed (the lap list redraws their marks).</summary>
        public event Action? GhostsChanged;

        /// <summary>The lap's number among the ghosts chosen for its track (1 to 3), or 0.</summary>
        public int GhostNumber(LapInfo lap)
        {
            lock (_ghostsLock) return Core.Delta.GhostPicks.Number(Settings.Ghosts!, lap);
        }

        /// <summary>The player's own laps chosen as ghosts (a clean-up keeps them).</summary>
        public HashSet<string> GhostFiles()
        {
            lock (_ghostsLock) return new HashSet<string>(Settings.Ghosts!.Select(p => p.file), StringComparer.Ordinal);
        }

        /// <summary>"Usar como fantasma nesta pista": makes the lap a ghost of its track, or stops it being one.</summary>
        public void ToggleGhost(IWin32Window owner, LapInfo lap)
        {
            Core.Delta.GhostToggle done;
            lock (_ghostsLock) done = Core.Delta.GhostPicks.Toggle(Settings.Ghosts!, lap);
            if (done == Core.Delta.GhostToggle.Full)
            {
                Dialogs.Tell(owner, T.Get("laps.ghost.add"), T.Format("laps.ghost.full", Core.Delta.GhostPicks.Max));
                return;
            }
            SaveSettings();
            if (!IsPreview) GiveGhostsToHub();
            GhostsChanged?.Invoke();
        }

        /// <summary>Asks for a lap file another player exported and keeps it; shows it in the 3D analysis as B when asked.</summary>
        public string? ImportLap(IWin32Window owner)
        {
            using (var dialog = new OpenFileDialog
            {
                Title = T.Get("laps.import"),
                Filter = T.Get("laps.import.filter") + " (*" + SharedLap.Extension + ")|*" + SharedLap.Extension + "|" + T.Get("laps.import.any") + " (*.*)|*.*",
                CheckFileExists = true,
            })
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return null;
                var file = Imported.Import(dialog.FileName, out var problem);
                if (file == null)
                {
                    Dialogs.Tell(owner, T.Get("laps.import"), T.Get("laps.import.problem." + problem));
                    return null;
                }
                return ImportedLaps.Id(file);
            }
        }

        /// <summary>Saves one of the player's laps as a file for another player (with the name chosen in LABS › Voltas).</summary>
        public void ExportLap(IWin32Window owner, LapInfo lap)
        {
            var text = Laps.Read(lap.file);
            var recorded = text == null ? null : Json.Read<RecordedLap>(text);
            if (recorded == null)
            {
                Dialogs.Tell(owner, T.Get("laps.export"), T.Get("laps.export.unreadable"));
                return;
            }
            var named = new List<LapInfo> { lap };
            NameLaps(named);
            var track = lap.trackName.Length > 0 ? lap.trackName : lap.route.Length > 0 ? lap.route : T.Get(lap.isLap ? "laps.circuit" : "laps.sprint");
            var suggested = track + " " + Core.Delta.DeltaText.LapTime((float)lap.time, System.Globalization.CultureInfo.InvariantCulture).Replace(':', '.') + " " + LapsPage.CarOf(this, lap);
            foreach (var bad in Path.GetInvalidFileNameChars()) suggested = suggested.Replace(bad, ' ');
            using (var dialog = new SaveFileDialog
            {
                Title = T.Get("laps.export"),
                Filter = T.Get("laps.import.filter") + " (*" + SharedLap.Extension + ")|*" + SharedLap.Extension,
                DefaultExt = SharedLap.Extension.TrimStart('.'),
                AddExtension = true,
                FileName = suggested.Trim() + SharedLap.Extension,
                OverwritePrompt = true,
            })
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, SharedLap.Write(recorded, Settings.ExportName ?? "", Application.ProductVersion), new System.Text.UTF8Encoding(false));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Dialogs.Tell(owner, T.Get("laps.export"), T.Format("laps.export.failed", T.SystemError(e)));
                    return;
                }
                Dialogs.Tell(owner, T.Get("laps.export"), T.Get("laps.export.done"));
            }
        }

        /// <summary>Deletes another player's lap after asking.</summary>
        public void DeleteImported(IWin32Window owner, LapInfo lap)
        {
            if (!ImportedLaps.IsId(lap.file, out var file)) return;
            var by = lap.by.Length > 0 ? lap.by + "  ·  " : "";
            var question = T.Format("laps.imported.delete.question", by + HomePage.LapTime((float)lap.time) + "  ·  " + LapsPage.Describe(this, lap));
            if (Dialogs.Confirm(owner, T.Get("laps.delete"), question, T.Get("button.delete"), danger: true)) Imported.Delete(new[] { file });
        }

        /// <summary>The player's own name for a track (an EventLab route, or any other); empty takes it away.</summary>
        public void RenameTrack(IWin32Window owner, LapInfo lap)
        {
            var names = Settings.TrackNames ??= new List<TrackName>();
            var current = TrackName.For(lap, names);
            var name = Dialogs.Ask(owner, T.Get("laps.renameTrack"), T.Get("laps.renameTrack.question"), current?.name ?? "")?.Trim();
            if (name == null) return;
            if (current != null) names.Remove(current);
            if (name.Length > 0) names.Add(TrackName.From(lap, name.Length > 60 ? name.Substring(0, 60) : name));
            SaveSettings();
            Laps.NotifyChanged();
        }

        public void OpenDataFolder(string? sub)
        {
            var folder = sub == null ? Paths.Root : Path.Combine(Paths.Root, sub);
            Directory.CreateDirectory(folder);
            Process.Start("explorer.exe", "\"" + folder + "\"");
        }

        /// <summary>The window of the pictures never takes the focus from the game (or from what the player is typing in).</summary>
        protected override bool ShowWithoutActivation => IsPreview;

        /// <summary>Draws every page to a PNG (for --preview).</summary>
        public void RenderPages(string folder, string prefix = "main-", string[]? only = null)
        {
            foreach (var key in _pages.Keys.ToList())
            {
                if (only != null && !only.Contains(key)) continue;
                // A key naming both a menu part and one of its tabs would open the part's last tab: show that tab.
                var part = _sections.Find(s => s.Key == key);
                if (part != null && part.Tabs.Any(t => t.key == key)) part.Last = key;
                Go(key);
                foreach (var page in _pages.Values) page.Tick();
                PerformLayout();
                Application.DoEvents();
                // The window's inside only, drawn back to front: a whole-window capture puts the dock
                // under the page and draws an unthemed title bar.
                Shoot(Path.Combine(folder, prefix + key + ".png"));
                // A page taller than the window: its bottom too.
                var shown = _pages[key];
                if (shown.Content.Height > shown.ClientSize.Height * 2)
                {
                    shown.AutoScrollPosition = new Point(0, shown.Content.Height / 2 - shown.ClientSize.Height / 3);
                    shown.PerformLayout();
                    Application.DoEvents();
                    Shoot(Path.Combine(folder, prefix + key + "-middle.png"));
                }
                // A very tall page (the controller's): one shot per screen too, so nothing in between is missed.
                if (shown.Content.Height > shown.ClientSize.Height * 3)
                {
                    var step = shown.ClientSize.Height * 4 / 5;
                    for (int y = step, n = 1; y < shown.Content.Height - shown.ClientSize.Height; y += step, n++)
                    {
                        shown.AutoScrollPosition = new Point(0, y);
                        shown.PerformLayout();
                        Application.DoEvents();
                        Shoot(Path.Combine(folder, prefix + key + "-p" + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png"));
                    }
                }
                if (shown.Content.Height > shown.ClientSize.Height + Theme.S(40))
                {
                    shown.AutoScrollPosition = new Point(0, shown.Content.Height);
                    shown.PerformLayout();
                    Application.DoEvents();
                    Shoot(Path.Combine(folder, prefix + key + "-end.png"));
                    shown.AutoScrollPosition = Point.Empty;
                }
            }
        }

        /// <summary>
        /// For --preview: the home page with every long list of updates opened by "show all", as a click
        /// does (no layout of the whole window in between), its heights in news-open.txt and its bottom.
        /// </summary>
        internal void RenderNewsOpen(string folder)
        {
            Go("home");
            Application.DoEvents();
            var home = (Ui.HomePage)_pages["home"];
            var report = "before: " + home.NewsHeights() + Environment.NewLine;
            home.OpenAllNews();
            Application.DoEvents();
            report += "after:  " + home.NewsHeights() + Environment.NewLine;
            File.WriteAllText(Path.Combine(folder, "news-open.txt"), report);
            home.AutoScrollPosition = new Point(0, home.Content.Height);
            Application.DoEvents();
            Shoot(Path.Combine(folder, "main-home-open-end.png"));
            home.OpenAllNews();
            home.AutoScrollPosition = Point.Empty;
        }

        /// <summary>For --preview: the HUD tab with each of its boxes chosen (main-hud-laps.png…), and its bottom.</summary>
        internal void RenderHudBoxes(string folder, string prefix = "main-hud-")
        {
            Go("hud");
            var page = (HudPage)_pages["hud"];
            foreach (var kind in HudPage.Kinds)
            {
                page.Choose(kind);
                page.AutoScrollPosition = Point.Empty;
                page.PerformLayout();
                Application.DoEvents();
                var name = prefix + kind.ToString().ToLowerInvariant();
                Shoot(Path.Combine(folder, name + ".png"));
                if (page.Content.Height <= page.ClientSize.Height + Theme.S(40)) continue;
                page.AutoScrollPosition = new Point(0, page.Content.Height);
                page.PerformLayout();
                Application.DoEvents();
                Shoot(Path.Combine(folder, name + "-end.png"));
            }
            page.Choose(HudPage.Kinds[0]);
            page.AutoScrollPosition = Point.Empty;
        }

        /// <summary>For --preview: the Dynamics tab with each of its boxes chosen (main-dynamics-drift.png…), and its bottom.</summary>
        internal void RenderDynamicsBoxes(string folder, string prefix = "main-dynamics-")
        {
            Go("dynamics");
            var page = (DynamicsPage)_pages["dynamics"];
            foreach (var kind in DynamicsPage.Kinds)
            {
                page.Choose(kind);
                page.AutoScrollPosition = Point.Empty;
                page.PerformLayout();
                Application.DoEvents();
                var name = prefix + kind.ToString().ToLowerInvariant();
                Shoot(Path.Combine(folder, name + ".png"));
                if (page.Content.Height <= page.ClientSize.Height + Theme.S(40)) continue;
                page.AutoScrollPosition = new Point(0, page.Content.Height);
                page.PerformLayout();
                Application.DoEvents();
                Shoot(Path.Combine(folder, name + "-end.png"));
            }
            page.Choose(DynamicsPage.Kinds[0]);
            page.AutoScrollPosition = Point.Empty;
        }

        /// <summary>For --preview: the Inputs tab with each of its boxes chosen (main-commands-inputs.png…), and its bottom.</summary>
        internal void RenderCommandsBoxes(string folder, string prefix = "main-commands-")
        {
            Go("inputs");
            var page = (CommandsPage)_pages["inputs"];
            foreach (var kind in CommandsPage.Kinds)
            {
                page.Choose(kind);
                page.AutoScrollPosition = Point.Empty;
                page.PerformLayout();
                Application.DoEvents();
                var name = prefix + kind.ToString().ToLowerInvariant();
                Shoot(Path.Combine(folder, name + ".png"));
                if (page.Content.Height <= page.ClientSize.Height + Theme.S(40)) continue;
                page.AutoScrollPosition = new Point(0, page.Content.Height);
                page.PerformLayout();
                Application.DoEvents();
                Shoot(Path.Combine(folder, name + "-end.png"));
            }
            page.Choose(CommandsPage.Kinds[0]);
            page.AutoScrollPosition = Point.Empty;
        }

        /// <summary>
        /// For --preview: the Speedometer tab with the second speedometer picked (main-speedo-2.png, 2026-12-13), then
        /// its bench showing Legacy with only its small dials (speedo-slot2-gauges.png); the first picked again after.
        /// </summary>
        internal void RenderSpeedoSlots(string folder)
        {
            Go("speedo");
            var page = (Ui.SpeedoPage)_pages["speedo"];
            page.Choose(BoxKind.Speedometer2);
            page.AutoScrollPosition = Point.Empty;
            page.PerformLayout();
            Application.DoEvents();
            Shoot(Path.Combine(folder, "main-speedo-2.png"));
            var gauges = Core.Speedo.SpeedoStyles.Find("Legacy Mostradores");
            if (gauges != null) RenderSpeedoBench(Path.Combine(folder, "speedo-slot2-gauges.png"), bench => bench.ShowForPicture(gauges, false, null));
            page.Choose(BoxKind.Speedometer);
            page.AutoScrollPosition = Point.Empty;
        }

        /// <summary>The speedometer's page set to a design by its name, for the pictures of --preview-window.</summary>
        internal void ShowDesign(string name, bool inGame, string? scene)
        {
            var bench = ((Ui.SpeedoPage)_pages["speedo"]).Bench;
            if (Core.Speedo.SpeedoStyles.Find(name) is Core.Speedo.SpeedoDesign d) bench.ShowForPicture(d, false, null);
            bench.View.InGame = inGame;
            if (scene != null) bench.View.Scene = scene;
        }

        /// <summary>For --preview: the speedometer's designs, scrolled into view, after <paramref name="setUp"/>.</summary>
        internal void RenderSpeedoBench(string path, Action<Ui.Workbench> setUp)
        {
            Go("speedo");
            var page = (Ui.SpeedoPage)_pages["speedo"];
            setUp(page.Bench);
            page.PerformLayout();
            Application.DoEvents();
            // The stage is pinned over the settings, which show from their top.
            page.AutoScrollPosition = Point.Empty;
            page.PerformLayout();
            Application.DoEvents();
            Shoot(path);
            page.AutoScrollPosition = Point.Empty;
        }

        /// <summary>A page by its tab's key (--preview-window's clicks).</summary>
        internal Page PageOf(string key) => _pages[key];

        /// <summary>The settings search open over the page, with a text typed (--preview-window).</summary>
        internal void RenderSearch(string folder, string text)
        {
            OpenSearch();
            _search.Type(text);
            Application.DoEvents();
            Shoot(System.IO.Path.Combine(folder, "search.png"));
            _search.Dismiss();
        }

        private void Shoot(string path)
        {
            using (var shot = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                _side.DrawToBitmap(shot, _side.Bounds);
                // The right side part by part, back to front: drawn whole, the tabs would end up under the page.
                for (var i = _main.Controls.Count - 1; i >= 0; i--)
                {
                    var c = _main.Controls[i];
                    if (!c.Visible) continue;
                    if (c == _body)
                    {
                        // Same for a page and the scroll bar over it.
                        for (var p = c.Controls.Count - 1; p >= 0; p--)
                            if (c.Controls[p].Visible) c.Controls[p].DrawToBitmap(shot, new Rectangle(_main.Left + c.Left + c.Controls[p].Left, _main.Top + c.Top + c.Controls[p].Top, c.Controls[p].Width, c.Controls[p].Height));
                        continue;
                    }
                    var at = new Rectangle(_main.Left + c.Left, _main.Top + c.Top, c.Width, c.Height);
                    if (c.Region == null)
                    {
                        c.DrawToBitmap(shot, at);
                        continue;
                    }
                    // A control of another shape (the tabs): only its region, as on the screen.
                    using (var alone = new Bitmap(c.Width, c.Height))
                    using (var g = Graphics.FromImage(shot))
                    using (var shape = c.Region.Clone())
                    {
                        c.DrawToBitmap(alone, new Rectangle(Point.Empty, c.Size));
                        shape.Translate(at.Left, at.Top);
                        g.Clip = shape;
                        g.DrawImageUnscaled(alone, at.Location);
                    }
                }
                shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        private static Icon LoadIcon()
        {
            using (var s = typeof(MainForm).Assembly.GetManifestResourceStream("ForzaPaddock.icon.ico"))
                return s != null ? new Icon(s) : SystemIcons.Application;
        }

        /// <summary>
        /// The part and the page on the left; on the right the button that backs the project, what the app is
        /// receiving and the button that turns the overlays on and off (the owner: "Ligar overlays"). Since 2026-12-19, as in the
        /// demo: the app's name in spaced capitals with "APP · BETA" in the accent over the page's title, and everything as
        /// pills. It sits on the page, so on the sand it is written in dark ink.
        /// </summary>
        private sealed class Header : Surface
        {
            private string _eyebrow = "";
            private string _title = "";
            private bool _loaded;
            private readonly string _supportLabel = T.Get("nav.creator");
            /// <summary>"Back the project" with its name, and with its heart only.</summary>
            private readonly int _supportWide;
            private readonly int _supportIcon;
            private bool _supportShown = true;
            /// <summary>Where the title's room ends, to draw the title again when it moves.</summary>
            private int _roomRight = -1;

            public Header(Action toggle, Action support, Action search)
            {
                Dock = DockStyle.Top;
                Load = new PillButton(T.Get("button.overlaysOn"), PillKind.Primary, Theme.Glyph.Play, (s, e) => toggle());
                // "Apoie o projeto" (the owner, 2026-12-12: "um botão pra isso, levar para doações (apoie o projeto,
                // em vez de apoie o criador)"): it opens the part of the menu with the same name. In a narrow
                // window only its heart, with the name on hover.
                Support = new PillButton(_supportLabel, PillKind.Ghost, Theme.Glyph.Heart, (s, e) => support()) { AccessibleName = _supportLabel };
                _supportWide = Support.PreferredWidth;
                _supportIcon = Theme.S(40) + Theme.ButtonShadow;
                Support.MouseEnter += (s, e) =>
                {
                    if (Support.Text.Length == 0) HelpTip.Show(Support, Support.ClientRectangle, _supportLabel);
                };
                Support.MouseLeave += (s, e) => HelpTip.Hide(Support);
                Support.MouseDown += (s, e) => HelpTip.Hide(Support);
                // The settings search (A6, 2026-12-18): a magnifier alone, left of the heart, its name on hover.
                var searchLabel = T.Get("search.button");
                Search = new PillButton("", PillKind.Ghost, Theme.Glyph.Search, (s, e) => search()) { AccessibleName = searchLabel };
                Search.MouseEnter += (s, e) => HelpTip.Show(Search, Search.ClientRectangle, searchLabel);
                Search.MouseLeave += (s, e) => HelpTip.Hide(Search);
                Search.MouseDown += (s, e) => HelpTip.Hide(Search);
                Controls.Add(Search);
                Controls.Add(Support);
                Controls.Add(Status);
                Controls.Add(Load);
                Height = Theme.S(76);
            }

            public StatusPill Status { get; } = new StatusPill();

            public PillButton Load { get; }

            public PillButton Support { get; }

            /// <summary>The magnifier that opens the settings search; always shown, a square button like the heart alone.</summary>
            public PillButton Search { get; }

            public bool Loaded
            {
                get => _loaded;
                set
                {
                    if (_loaded == value && Load.Text.Length > 0) return;
                    _loaded = value;
                    Load.Set(value ? T.Get("button.overlaysOff") : T.Get("button.overlaysOn"), value ? PillKind.Secondary : PillKind.Primary, value ? Theme.Glyph.Stop : Theme.Glyph.Play);
                    PerformLayout();
                }
            }

            public void Set(string eyebrow, string title)
            {
                _eyebrow = eyebrow;
                _title = title;
                Invalidate();
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                var right = Width - Theme.S(24);
                var bw = Load.PreferredWidth;
                var bh = Load.HeightFor(bw);
                Load.SetBounds(right - bw + Theme.ButtonShadow, (Height - bh) / 2 + Theme.ButtonShadow / 2, bw, bh);
                // What the app receives gives in before the title does: its words are drawn closer, then smaller.
                var sw = Math.Max(Status.TightestWidth, Math.Min(Math.Min(Theme.S(340), Status.PreferredWidth), right - bw - Theme.S(12) - _supportIcon - Theme.S(48) - Theme.S(170)));
                Status.SetBounds(right - bw - Theme.S(12) - sw, (Height - Theme.S(30)) / 2, sw, Theme.S(30));

                // "Back the project", left of the pill: with its name while the title keeps room for the longest
                // page names, its heart alone while it keeps room for most, and none in the narrowest window
                // with the menu's names on (the menu's own entry is right there). Decided on the pill's longest
                // usual text, so the button does not change each time the pill does (a pause, back to the race).
                // The magnifier (a square button, like the heart alone) always stays: its room is taken off first.
                var steady = right - bw - Theme.S(12) - Math.Max(sw, Theme.S(220)) - Theme.S(12) - _supportIcon;
                var wide = steady - Theme.S(12) - _supportWide - Theme.S(36) >= Theme.S(200);
                _supportShown = wide || steady - Theme.S(12) - _supportIcon - Theme.S(36) >= Theme.S(96);
                var text = wide ? _supportLabel : "";
                if (Support.Text != text)
                {
                    // Not PillButton.Set, which would lay the header out again from inside its layout.
                    Support.Text = text;
                    Support.Invalidate();
                }
                Support.Visible = _supportShown;
                if (!_supportShown || wide) HelpTip.Hide(Support);
                var supportWidth = wide ? _supportWide : _supportIcon;
                var supportHeight = Support.HeightFor(supportWidth);
                Support.SetBounds(Status.Left - Theme.S(12) - supportWidth, (Height - supportHeight) / 2 + Theme.ButtonShadow / 2, supportWidth, supportHeight);
                var searchHeight = Search.HeightFor(_supportIcon);
                Search.SetBounds((_supportShown ? Support.Left : Status.Left) - Theme.S(12) - _supportIcon, (Height - searchHeight) / 2 + Theme.ButtonShadow / 2, _supportIcon, searchHeight);
                var roomRight = Search.Left;
                if (roomRight == _roomRight) return;
                _roomRight = roomRight;
                Invalidate();
            }

            /// <summary>What follows the app's name: the collaborators' copy says so, the others "APP · BETA" while it is one.</summary>
            private static string Badge => Edition.Collaborator ? T.Get("edition.collab").ToUpper(T.Culture)
                : T.Get(Application.ProductVersion.IndexOf("beta", StringComparison.OrdinalIgnoreCase) >= 0 ? "window.badge.beta" : "window.badge");

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Smooth(g);
                // The title stops before the magnifier (which sits before the heart, or before the pill when the heart is away).
                var room = new Rectangle(Theme.S(24), 0, Math.Max(0, Search.Left - Theme.S(36)), Height);
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                var titleFont = Theme.Display(21f);
                // With the largest texts the title gives in a little, so both lines keep to the header.
                var tall = titleFont.GetHeight(g);
                if (tall > Theme.S(37)) titleFont = Theme.Display(21f * Theme.S(37) / tall);
                var middle = Height / 2;
                // The name, then the badge while there is room for both.
                var brand = new Rectangle(room.Left, middle - Theme.S(23), room.Width, Theme.S(18));
                const TextFormatFlags line = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
                var name = T.Get("window.brand");
                var brandFont = Theme.Mono(9f);
                var spacing = Track.WidthOf(name, brandFont, Track.Wide) <= room.Width ? Track.Wide : 0;
                var brandWidth = Track.WidthOf(name, brandFont, spacing);
                Track.Draw(g, name, brandFont, brand, Theme.Ink, spacing, line);
                var badge = Badge;
                var gap = Theme.S(14);
                if (brandWidth + gap + Track.WidthOf(badge, Theme.Eyebrow, Track.Normal) <= room.Width)
                    Track.Draw(g, badge, Theme.Eyebrow, new Rectangle(brand.Left + brandWidth + gap, brand.Top, room.Width, brand.Height), Theme.PageAccent, Track.Normal, line);
                // "Overlays / Layout", or the page alone when there is no room for the part (the menu shows which it is).
                // Tall enough for the descenders ("p", "g") of the condensed display font.
                var title = new Rectangle(room.Left, middle - Theme.S(5), room.Width, Theme.S(42));
                if (_eyebrow.Length > 0)
                {
                    var part = _eyebrow + " / ";
                    var partWidth = TextRenderer.MeasureText(g, part, titleFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                    if (partWidth + TextRenderer.MeasureText(g, _title, titleFont, Size.Empty, TextFormatFlags.NoPadding).Width <= room.Width)
                    {
                        TextRenderer.DrawText(g, part, titleFont, title, Theme.InkMuted, flags);
                        title.X += partWidth;
                        title.Width -= partWidth;
                    }
                }
                TextRenderer.DrawText(g, _title, titleFont, title, Theme.Ink, flags);
                using (var p = new Pen(Theme.PageLine)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            }
        }

        /// <summary>
        /// The small print at the bottom, the demo's line (2026-12-19) with what it always told: the version, where the data goes
        /// and a newer version at the left; whether the boxes are on, and that this is a fan project, at the right. What does not
        /// fit goes first from the general (the game's name, the fan note, which About has too).
        /// </summary>
        private sealed class Footer : Surface
        {
            private string _right = "";
            private string _update = "";

            public Footer()
            {
                Dock = DockStyle.Bottom;
                Height = Theme.S(30);
            }

            public string Status
            {
                get => _right;
                set
                {
                    if (_right == value) return;
                    _right = value;
                    Invalidate();
                }
            }

            /// <summary>"new version: 0.1.1-beta.3" after this copy's version, or empty.</summary>
            public string NewVersion
            {
                get => _update;
                set
                {
                    if (_update == value) return;
                    _update = value;
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                using (var p = new Pen(Theme.PageLine)) g.DrawLine(p, 0, 0, Width, 0);
                const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                const string dot = " · ";
                var font = Theme.Mono(7.5f);
                int Wide(string s) => Track.WidthOf(s, font, Track.Normal);
                var version = Application.ProductVersion.ToUpper(T.Culture);
                var data = T.Get(Edition.Collaborator ? "footer.local.collab" : "footer.local").ToUpper(T.Culture);
                var status = _right.ToUpper(T.Culture);
                var update = _update.Length > 0 ? dot + _update.ToUpper(T.Culture) : "";
                var lefts = new[] { version + dot + T.Get("window.footer.game") + dot + data, version + dot + data, version };
                var rights = new[] { status + (status.Length > 0 ? dot : "") + T.Get("window.footer.fan"), status };
                var room = Width - Theme.S(48) - Theme.S(24) - (update.Length > 0 ? Wide(update) : 0);
                // The longest pair that fits: the fan note goes first, then the game's name, then where the data goes.
                string left = lefts[2], right = rights[1];
                foreach (var (l, r) in new[] { (lefts[0], rights[0]), (lefts[1], rights[0]), (lefts[0], rights[1]), (lefts[1], rights[1]) })
                    if (Wide(l) + Wide(r) <= room)
                    {
                        left = l;
                        right = r;
                        break;
                    }
                var area = new Rectangle(Theme.S(24), 1, Width - Theme.S(48), Height - 1);
                Track.Draw(g, left, font, area, Theme.InkMuted, Track.Normal, flags);
                if (update.Length > 0) Track.Draw(g, update, font, new Rectangle(area.Left + Wide(left), area.Top, area.Width, area.Height), Theme.PageAccent, Track.Normal, flags);
                Track.Draw(g, right, font, area, Theme.InkMuted, Track.Normal, flags | TextFormatFlags.Right);
            }
        }
    }
}
