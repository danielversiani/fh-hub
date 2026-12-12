using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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
    /// part and page shown, what the app is receiving and the "turn overlays on" button; the page; the
    /// part's tabs floating at the bottom, like a phone app's; and a footer.
    /// It also holds what the pages share: the telemetry, the overlays, the presets and the stores.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private readonly bool _startHidden;
        /// <summary>Closing for good (the tray's Exit, a restart): the X's trip to the tray does not apply.</summary>
        private bool _exiting;
        private readonly Timer _timer = new Timer { Interval = 100 };
        private readonly NotifyIcon _tray;
        private readonly Header _header;
        private readonly Panel _main = new Panel { Dock = DockStyle.Fill };
        private readonly Panel _body = new Panel { Dock = DockStyle.Fill };
        private readonly SideNav _side = new SideNav();
        private readonly TabBar _tabs = new TabBar();
        private readonly Footer _footer = new Footer();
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
            _header = new Header(() => SetLoaded(!(Overlay?.Loaded ?? false)), () => Go("creator"));
            _body.BackColor = Theme.Bg;
            _main.BackColor = Theme.Bg;
            Speedo = new SpeedoStore(Settings, saves: !preview);
            DeltaBar = new DeltaBarStore(Settings, saves: !preview);
            // The G-force radar's records per car: read in --preview too, never written there.
            Hub = new TelemetryHub(new FileReferenceStore(), Laps, gforce: new FileGForceStore(saves: !preview));
            Hub.SetSpeedoThresholds(Speedo.ThresholdsFor);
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
            ApplyBoxOptions();
            // Every move, resize or box added or removed is saved at once: no "Save" step to forget.
            Overlay.Moved += (s, e) => SavePreset();
            Presets = PresetStore.LoadAll();
            Current = Presets.Find(p => p.Name == Settings.PresetName) ?? Presets[0];
            if (!preview) Overlay.Preset = Current;

            Text = Edition.Title;
            Icon = LoadIcon();
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body();
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.S(1080), Theme.S(760));
            MinimumSize = new Size(Theme.S(760), Theme.S(600));
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            _tray = new NotifyIcon { Icon = Icon, Text = Edition.Title, Visible = !preview };
            var menu = new ContextMenuStrip();
            menu.Items.Add(T.Get("tray.open"), null, (s, e) => ShowFromTray());
            menu.Items.Add(T.Get("button.overlaysOn"), null, (s, e) => SetLoaded(!Overlay.Loaded));
            menu.Items.Add(T.Get("tray.exit"), null, (s, e) => Exit());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowFromTray();

            _main.Controls.Add(_body);
            _main.Controls.Add(_footer);
            _main.Controls.Add(_header);
            _main.Controls.Add(_tabs);
            _tabs.BringToFront();
            _main.Layout += (s, e) => LayoutTabs();
            Controls.Add(_main);
            Controls.Add(_side);

            // The main menu and each part's tabs (the owner's list of 2026-12-03; "Laps" became LABS).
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
            var notes = AddSection("notes", Theme.Glyph.Note, T.Get("nav.notes"));
            AddTab(notes, "notes", Theme.Glyph.Note, T.Get("nav.notes"), new NotesPage(this));
            var connection = AddSection("connection", Theme.Glyph.Plug, T.Get("nav.connection"));
            AddTab(connection, "connection", Theme.Glyph.Plug, T.Get("nav.connection"), new ConnectionPage(this));
            var pad = AddSection("pad", Theme.Glyph.Game, T.Get("nav.pad"));
            // The tab's key differs from the part's ("pad"): Go takes a part's key as the part, so a tab with
            // the same key opened the part's last tab instead (the owner, 2026-12-12: after Xbox, DualSense
            // could not be chosen again).
            AddTab(pad, "dualsense", Theme.Glyph.Game, T.Get("tab.dualsense"), new PadPage(Controller, SaveSettings));
            AddTab(pad, "xbox", Theme.Glyph.Game, T.Get("tab.xbox"), new XboxPage(Xbox, SaveSettings));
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
            Go("home");

            if (preview) return;
            Hub.PacketSink = (p, shiftNow) =>
            {
                Controller.OnPacket(p, shiftNow);
                Xbox.OnPacket(p, shiftNow);
            };
            Xbox.Start();
            Hub.Start(Settings.ListenPort, Settings.RelayPort);
            ApplyObs();
            if (Settings.LoadPresetOnStart || loadPreset) SetLoaded(true);
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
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
        public GarageStore Garage { get; } = new GarageStore();
        public ScreenWatcher? Screens { get; }
        public SpeedoStore Speedo { get; }
        public DeltaBarStore DeltaBar { get; }
        public List<Preset> Presets { get; private set; }
        public Preset Current { get; private set; }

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

        /// <summary>Puts the player's look on the window at once (colours, corners, shadows, glow, menu).</summary>
        public void ApplyLook()
        {
            Look.Clean();
            Theme.Apply(Look, starting: false);
            _side.Names = Look.menuNames;
            _tabs.Reshape();
            LookChanged?.Invoke();
            PerformLayout();
            Invalidate(true);
            LayoutTabs();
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
            else if (f.Fresh) _header.Status.Set(f.Driving ? T.Format("status.receivingShort", f.PacketsPerSecond) : T.Get("status.menuShort"), Theme.Ok);
            else _header.Status.Set(T.Format("status.waitingShort", Settings.ListenPort), Theme.Faint);
            _footer.Status = Overlay.Loaded ? T.Format("footer.loaded", Current.Name) : T.Get("footer.unloaded");
            if (!IsPreview) Updates.RefreshIfOld();
            var newer = Updates.Newer;
            _footer.NewVersion = newer == null ? "" : T.Format("footer.update", newer);
            Controller.Tick();
            Xbox.Tick(Game.InFront);
            _page?.Tick();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
            if (!IsPreview) ApplyHotkey();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Hotkey.WM_HOTKEY && m.WParam.ToInt32() == RecordHotkeyId)
            {
                ToggleRecording(fromHotkey: true);
                return;
            }
#if OWNER
            if (m.Msg == Hotkey.WM_HOTKEY && m.WParam.ToInt32() == SheetHotkeyId)
            {
                SheetMode?.Toggle();
                return;
            }
#endif
            base.WndProc(ref m);
        }

        // ---- Recording laps for the 3D analysis ----

        private const int RecordHotkeyId = 0x4650;
        private bool _hotkeyOn;

        /// <summary>Why the recording keys could not be set ("" when they work, or there are none).</summary>
        public string HotkeyError { get; private set; } = "";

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

        /// <summary>Registers the recording keys from the settings (again after a change).</summary>
        public void ApplyHotkey()
        {
            if (IsPreview || !IsHandleCreated) return;
            if (_hotkeyOn) Hotkey.Unregister(Handle, RecordHotkeyId);
            _hotkeyOn = false;
            HotkeyError = "";
#if OWNER
            if (_sheetHotkeyOn) Hotkey.Unregister(Handle, SheetHotkeyId);
            _sheetHotkeyOn = false;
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
            if (_hotkeyOn) Hotkey.Unregister(Handle, RecordHotkeyId);
#if OWNER
            if (_sheetHotkeyOn) Hotkey.Unregister(Handle, SheetHotkeyId);
#endif
            Overlay.Dispose();
            PadReader.Shared.Dispose();
            ObsServer?.Dispose();
            Screens?.Dispose();
            Hub.Dispose();
            Controller.Dispose();
            Xbox.Dispose();
            _tray.Visible = false;
            _tray.Dispose();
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
            // The Xbox's understeer/oversteer grips follow the Slip tab's sensitivity (ADR-0035).
            Xbox.BalanceSensitivity = options.SlipSensitivity;
        }

        public void ApplyPorts(int listen, int relay)
        {
            Settings.ListenPort = listen;
            Settings.RelayPort = relay;
            SaveSettings();
            Hub.Start(listen, relay);
            Tick();
        }

        public void UsePreset(Preset preset)
        {
            Current = preset;
            if (!IsPreview) Overlay.Preset = preset;
            Settings.PresetName = preset.Name;
            SaveSettings();
            PresetsChanged?.Invoke();
        }

        public void SetBox(BoxKind kind, bool present)
        {
            if (IsPreview) return;
            Overlay.SetBox(kind, present);
            SavePreset();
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

        public void ToggleEditing()
        {
            Overlay.Editing = !Overlay.Editing;
            Tick();
        }

        public void ToggleDemo()
        {
            Hub.SetDemo(!Hub.DemoOn);
            Tick();
        }

        public void NewPreset()
        {
            var name = Dialogs.Ask(this, T.Get("button.newPreset"), T.Get("prompt.newPreset"))?.Trim();
            if (string.IsNullOrEmpty(name)) return;
            var copy = Json.Read<Preset>(Json.Write(Current)) ?? Preset.Default(name!);
            copy.Name = name!;
            Presets.RemoveAll(p => p.Name == name);
            Presets.Add(copy);
            PresetStore.Save(copy);
            UsePreset(copy);
        }

        public void RenamePreset(Preset preset)
        {
            var name = Dialogs.Ask(this, T.Get("button.rename"), T.Get("prompt.renamePreset"), preset.Name)?.Trim();
            if (string.IsNullOrEmpty(name) || name == preset.Name) return;
            if (Presets.Any(p => p != preset && p.Name == name)) return;
            PresetStore.Delete(preset);
            preset.Name = name!;
            PresetStore.Save(preset);
            if (preset == Current)
            {
                Settings.PresetName = preset.Name;
                SaveSettings();
            }
            PresetsChanged?.Invoke();
        }

        public void DeletePreset(Preset preset)
        {
            if (Presets.Count <= 1) return;
            if (!Dialogs.Confirm(this, T.Get("button.delete"), T.Format("prompt.delete", preset.Name), T.Get("button.delete"), danger: true)) return;
            PresetStore.Delete(preset);
            Presets.Remove(preset);
            if (preset == Current) UsePreset(Presets[0]);
            else PresetsChanged?.Invoke();
        }

        private void SavePreset()
        {
            if (!IsPreview) PresetStore.Save(Current);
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
            Presets.Add(preset);
            if (!IsPreview) PresetStore.Save(preset);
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
            var suggested = track + " " + HomePage.LapTime((float)lap.time).Replace(':', '.') + " " + LapsPage.CarOf(this, lap);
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

        /// <summary>Draws every page to a PNG (for --preview).</summary>
        public void RenderPages(string folder, string prefix = "main-")
        {
            foreach (var key in _pages.Keys.ToList())
            {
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

        /// <summary>For --preview: the speedometer's designs, scrolled into view, after <paramref name="setUp"/>.</summary>
        internal void RenderSpeedoBench(string path, Action<Ui.Workbench> setUp)
        {
            Go("speedo");
            var page = (Ui.SpeedoPage)_pages["speedo"];
            setUp(page.Bench);
            page.PerformLayout();
            Application.DoEvents();
            // Its bottom above the tabs that float over the page.
            var top = 0;
            for (Control? c = page.Bench; c != null && c != page.Content; c = c.Parent) top += c.Top;
            page.AutoScrollPosition = new Point(0, Math.Max(0, top + page.Bench.Height + Ui.Theme.S(100) - page.ClientSize.Height));
            page.PerformLayout();
            Application.DoEvents();
            Shoot(path);
            page.AutoScrollPosition = Point.Empty;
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
                    if (c.Visible) c.DrawToBitmap(shot, new Rectangle(_main.Left + c.Left, _main.Top + c.Top, c.Width, c.Height));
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
        /// receiving and the button that turns the overlays on and off (the owner: "Ligar overlays").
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

            public Header(Action toggle, Action support)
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
                Controls.Add(Support);
                Controls.Add(Status);
                Controls.Add(Load);
                Height = Theme.S(76);
            }

            public StatusPill Status { get; } = new StatusPill();

            public PillButton Load { get; }

            public PillButton Support { get; }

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
                Load.SetBounds(right - bw, (Height - bh) / 2 + Theme.ButtonShadow / 2, bw, bh);
                var sw = Math.Max(Theme.S(150), Math.Min(Theme.S(320), Status.PreferredWidth));
                Status.SetBounds(right - bw - Theme.S(12) - sw, (Height - Theme.S(30)) / 2, sw, Theme.S(30));

                // "Back the project", left of the pill: with its name while the title keeps room for the longest
                // page names, its heart alone while it keeps room for most, and none in the narrowest window
                // with the menu's names on (the menu's own entry is right there). Decided on the pill's longest
                // usual text, so the button does not change each time the pill does (a pause, back to the race).
                var steady = right - bw - Theme.S(12) - Math.Max(sw, Theme.S(220));
                var wide = steady - Theme.S(12) - _supportWide - Theme.S(36) >= Theme.S(200);
                _supportShown = wide || steady - Theme.S(12) - _supportIcon - Theme.S(36) >= Theme.S(120);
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
                var roomRight = _supportShown ? Support.Left : Status.Left;
                if (roomRight == _roomRight) return;
                _roomRight = roomRight;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Smooth(g);
                using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, ClientRectangle);
                // The title stops before the heart button, or before the pill when the button is away.
                var room = new Rectangle(Theme.S(24), 0, Math.Max(0, (_supportShown ? Support.Left : Status.Left) - Theme.S(36)), Height);
                var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                var titleFont = Theme.Display(21f);
                var eyebrow = _eyebrow.ToUpper(T.Culture);
                // The collaborators' app says so beside the title, in the accent. When a long title leaves no
                // room for it (English titles in the narrowest window), it goes on the eyebrow's line instead,
                // or, with no eyebrow, the title gives way to it.
                var badge = Edition.Collaborator ? T.Get("edition.collab").ToUpper(T.Culture) : "";
                var gap = Theme.S(14);
                var badgeWidth = badge.Length > 0 ? TextRenderer.MeasureText(g, badge, Theme.Eyebrow, Size.Empty, TextFormatFlags.NoPadding).Width : 0;
                var titleWidth = TextRenderer.MeasureText(g, _title, titleFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                var eyebrowWidth = _eyebrow.Length > 0 ? TextRenderer.MeasureText(g, eyebrow, Theme.Eyebrow, Size.Empty, TextFormatFlags.NoPadding).Width : 0;
                var besideTitle = badge.Length == 0 || titleWidth + gap + badgeWidth <= room.Width;
                var onEyebrow = !besideTitle && _eyebrow.Length > 0 && eyebrowWidth + gap + badgeWidth <= room.Width;
                var titleRoom = besideTitle || onEyebrow ? room.Width : Math.Max(0, room.Width - gap - badgeWidth);
                if (_eyebrow.Length > 0)
                {
                    var middle = Height / 2;
                    TextRenderer.DrawText(g, eyebrow, Theme.Eyebrow, new Rectangle(room.Left, middle - Theme.S(22), room.Width, Theme.S(16)), Theme.Muted, flags);
                    // Tall enough for the descenders ("p", "g") of the condensed display font.
                    TextRenderer.DrawText(g, _title, titleFont, new Rectangle(room.Left, middle - Theme.S(6), titleRoom, Theme.S(36)), Theme.Text, flags);
                    if (onEyebrow)
                        TextRenderer.DrawText(g, badge, Theme.Eyebrow, new Rectangle(room.Left + eyebrowWidth + gap, middle - Theme.S(22), badgeWidth + Theme.S(4), Theme.S(16)), Theme.Accent, flags);
                }
                else
                {
                    TextRenderer.DrawText(g, _title, titleFont, new Rectangle(room.Left, room.Top, titleRoom, room.Height), Theme.Text, flags | TextFormatFlags.VerticalCenter);
                }
                if (badge.Length > 0 && !onEyebrow)
                {
                    var x = room.Left + Math.Min(titleWidth, titleRoom) + gap;
                    TextRenderer.DrawText(g, badge, Theme.Eyebrow,
                                          new Rectangle(x, _eyebrow.Length > 0 ? Height / 2 + Theme.S(2) : 0, badgeWidth + Theme.S(4), _eyebrow.Length > 0 ? Theme.S(20) : Height), Theme.Accent, flags | TextFormatFlags.VerticalCenter);
                }
                using (var p = new Pen(Theme.Border)) g.DrawLine(p, Theme.S(24), Height - 1, Width - Theme.S(24), Height - 1);
            }
        }

        /// <summary>The small print at the bottom: data stays here, and whether the boxes are on.</summary>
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
                using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, ClientRectangle);
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
                var left = T.Get(Edition.Collaborator ? "footer.local.collab" : "footer.local") + "  ·  v" + Application.ProductVersion;
                TextRenderer.DrawText(g, left, Theme.Body(8f), new Rectangle(Theme.S(24), 0, Width / 2, Height - Theme.S(2)), Theme.Faint, flags);
                if (_update.Length > 0)
                {
                    var x = Theme.S(24) + TextRenderer.MeasureText(g, left, Theme.Body(8f), Size.Empty, flags).Width;
                    TextRenderer.DrawText(g, "  ·  " + _update, Theme.BodySemibold(8f), new Rectangle(x, 0, Math.Max(0, Width / 2 - x), Height - Theme.S(2)), Theme.Accent, flags);
                }
                TextRenderer.DrawText(g, _right, Theme.Body(8f), new Rectangle(Width / 2, 0, Width / 2 - Theme.S(24), Height - Theme.S(2)), Theme.Faint, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
            }
        }
    }
}
