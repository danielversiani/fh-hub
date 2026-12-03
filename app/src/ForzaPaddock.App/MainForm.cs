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
    /// The app's window: a header with the page's name, what the app is receiving and the logo; the
    /// pages; a floating dock to switch them (Wisp's layout, in the site's colours); and a footer.
    /// It also holds what the pages share: the telemetry, the overlays, the presets and the stores.
    /// </summary>
    internal sealed class MainForm : Form
    {
        private readonly bool _startHidden;
        private readonly Timer _timer = new Timer { Interval = 100 };
        private readonly NotifyIcon _tray;
        private readonly Header _header = new Header();
        private readonly Panel _body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        private readonly DockNav _dock = new DockNav();
        private readonly Footer _footer = new Footer();
        private readonly Dictionary<string, Page> _pages = new Dictionary<string, Page>();
        private readonly Dictionary<int, string> _carNames = new Dictionary<int, string>();
        private AnalysisForm? _analysis;
        private Page? _page;
        private Frame? _sample;

        /// <param name="preview">Only drawn to pictures (--preview): no port, no tray icon, no saving.</param>
        /// <param name="loadPreset">Turn the boxes on at once (after a restart, when they were on).</param>
        /// <param name="lapsFolder">Another folder of laps (--preview with a copy); the player's when null.</param>
        public MainForm(bool startHidden, bool preview = false, bool loadPreset = false, string? lapsFolder = null)
        {
            Laps = new LapStore(lapsFolder ?? Paths.Laps);
#if COLLABORATOR
            _sent = Collab.SentLaps.Load(Laps.Folder);
#endif
            _startHidden = startHidden;
            IsPreview = preview;
            Theme.Init();
            Settings = AppSettings.Load();
            Speedo = new SpeedoStore(Settings, saves: !preview);
            DeltaBar = new DeltaBarStore(Settings, saves: !preview);
            Hub = new TelemetryHub(new FileReferenceStore(), Laps);
            Hub.SetSpeedoThresholds(Speedo.ThresholdsFor);
            if (!preview)
            {
                Catalog.Start();
                News.Start();
                Updates.Start();
                Screens = new ScreenWatcher(Catalog, Garage, Hub.LastCar);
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
            Overlay = new OverlayManager(Hub, Game, Screens, Catalog, Speedo, DeltaBar)
            {
                OnlyWithGameInFront = Settings.OnlyWithGameInFront,
                OnScreen = Settings.BoxesOnScreen,
                BoxStyle = Settings.Boxes,
            };
            Overlay.Garage = Garage;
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
            menu.Items.Add(T.Get("button.load"), null, (s, e) => SetLoaded(!Overlay.Loaded));
            menu.Items.Add(T.Get("tray.exit"), null, (s, e) => Close());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) => ShowFromTray();

            Controls.Add(_body);
            Controls.Add(_footer);
            Controls.Add(_header);
            Controls.Add(_dock);
            _dock.BringToFront();

            AddPage("home", Theme.Glyph.Home, T.Get("nav.home"), new HomePage(this));
            AddPage("overlays", Theme.Glyph.Layers, T.Get("nav.overlays"), new OverlaysPage(this));
            AddPage("speedo", Theme.Glyph.Speed, T.Get("nav.speedo"), new SpeedoPage(this));
            AddPage("delta", Theme.Glyph.Timer, T.Get("nav.delta"), new DeltaPage(this));
            AddPage("laps", Theme.Glyph.Chart, T.Get("nav.laps"), new LapsPage(this));
            AddPage("notes", Theme.Glyph.Note, T.Get("nav.notes"), new NotesPage(this));
            AddPage("connection", Theme.Glyph.Plug, T.Get("nav.connection"), new ConnectionPage(this));
            AddPage("pad", Theme.Glyph.Game, T.Get("nav.pad"), new PadPage(Controller, SaveSettings));
            AddPage("settings", Theme.Glyph.Settings, T.Get("nav.settings"), new SettingsPage(this));
            _dock.Chosen += Go;
            Go("home");

            if (preview) return;
            Hub.PacketSink = Controller.OnPacket;
            Hub.Start(Settings.ListenPort, Settings.RelayPort);
            ApplyObs();
            if (Settings.LoadPresetOnStart || loadPreset) SetLoaded(true);
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        // What the pages share.
        public bool IsPreview { get; }
        public AppSettings Settings { get; }
        public TelemetryHub Hub { get; }
        public OverlayManager Overlay { get; }
        /// <summary>The game's window: which screen it is on and whether it is in front.</summary>
        public GameWindow Game { get; } = new GameWindow();
        /// <summary>The DualSense (ADR-0026): it writes to the controller only when the player tests an effect or turns the live effects on.</summary>
        public PadLab Controller { get; } = new PadLab();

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

        private void AddPage(string key, string glyph, string label, Page page)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _pages[key] = page;
            _body.Controls.Add(page);
            _dock.Add(key, glyph, label);
        }

        /// <summary>Shows a page.</summary>
        public void Go(string key)
        {
            if (!_pages.TryGetValue(key, out var page)) return;
            if (_page != null) _page.Visible = false;
            _page = page;
            page.Visible = true;
            _dock.Select(key);
            _header.Title = page.Title;
            page.Entered();
            page.PerformLayout();
            Tick();
        }

        /// <summary>The telemetry now (a moment of a made-up lap in --preview).</summary>
        public Frame Live()
        {
            if (!IsPreview) return Hub.Snapshot();
            return _sample ??= OverlayManager.SampleFrame();
        }

        /// <summary>A car's name from its number, once the app has learned it (else "").</summary>
        public string CarName(int ordinal)
        {
            if (_carNames.TryGetValue(ordinal, out var known)) return known;
            var id = Garage.View().Ordinals.CarOf(ordinal);
            var name = id == null ? null : Catalog.Catalog?.cars.FirstOrDefault(c => c.id == id)?.name;
            if (name != null) _carNames[ordinal] = name;
            return name ?? "";
        }

        private void Tick()
        {
            var f = Live();
            if (Hub.Error != null) _header.Status.Set(T.Get("status.busyShort"), Theme.Bad);
            else if (Hub.DemoOn) _header.Status.Set(T.Get("status.demoShort"), Theme.Accent);
            else if (f.Fresh) _header.Status.Set(f.Driving ? T.Format("status.receivingShort", f.PacketsPerSecond) : T.Get("status.menuShort"), Theme.Ok);
            else _header.Status.Set(T.Format("status.waitingShort", Settings.ListenPort), Theme.Faint);
            _footer.Status = Overlay.Loaded ? T.Format("footer.loaded", Current.Name) : T.Get("footer.unloaded");
            if (!IsPreview) Updates.RefreshIfOld();
            var newer = Updates.Newer;
            _footer.NewVersion = newer == null ? "" : T.Format("footer.update", newer);
            Controller.Tick();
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
            base.WndProc(ref m);
        }

        // ---- Recording laps for the 3D analysis ----

        private const int RecordHotkeyId = 0x4650;
        private bool _hotkeyOn;

        /// <summary>Why the recording keys could not be set ("" when they work, or there are none).</summary>
        public string HotkeyError { get; private set; } = "";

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

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            var height = Theme.S(76);
            _dock.FitTo(ClientSize.Width - Theme.S(24));
            var width = _dock.PreferredWidth;
            _dock.SetBounds((ClientSize.Width - width) / 2, ClientSize.Height - _footer.Height - height - Theme.S(8), width, height);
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

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && !IsPreview) Hide();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Dispose();
            if (_hotkeyOn) Hotkey.Unregister(Handle, RecordHotkeyId);
            Overlay.Dispose();
            ObsServer?.Dispose();
            Screens?.Dispose();
            Hub.Dispose();
            Controller.Dispose();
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
            Hub.Configure(s =>
            {
                options.ApplyTo(s.Slip);
                s.Speedo.SlopeAware = slope;
            });
            Overlay.Options = options;
            Overlay.Radar = Settings.Radar;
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
            Close();
            System.Diagnostics.Process.Start(exe, args);
        }

        public void SetLoaded(bool loaded)
        {
            Overlay.Loaded = loaded;
            if (_tray.ContextMenuStrip != null) _tray.ContextMenuStrip.Items[1].Text = loaded ? T.Get("button.unload") : T.Get("button.load");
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

        /// <summary>The 3D analysis, on a given lap when one is named.</summary>
        public void OpenAnalysis(string? file)
        {
            if (_analysis == null || _analysis.IsDisposed)
            {
                _analysis = new AnalysisForm(Laps, this) { Icon = Icon };
                if (file != null) _analysis.ShowLap(file);
                _analysis.Show();
            }
            else
            {
                if (file != null) _analysis.ShowLap(file);
                _analysis.WindowState = FormWindowState.Normal;
                _analysis.Activate();
            }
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

        private void Shoot(string path)
        {
            using (var shot = new Bitmap(ClientSize.Width, ClientSize.Height))
            {
                for (var i = Controls.Count - 1; i >= 0; i--)
                {
                    var c = Controls[i];
                    if (c.Visible) c.DrawToBitmap(shot, c.Bounds);
                }
                shot.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        private static Icon LoadIcon()
        {
            using (var s = typeof(MainForm).Assembly.GetManifestResourceStream("ForzaPaddock.icon.ico"))
                return s != null ? new Icon(s) : SystemIcons.Application;
        }

        /// <summary>The page's name on the left, the status pill in the middle, the logo on the right.</summary>
        private sealed class Header : Surface
        {
            private string _title = "";

            public Header()
            {
                Dock = DockStyle.Top;
                Height = Theme.S(76);
                Controls.Add(Status);
            }

            // Made before the constructor runs: setting Height lays the header out.
            public StatusPill Status { get; } = new StatusPill();

            public string Title
            {
                get => _title;
                set
                {
                    _title = value;
                    Invalidate();
                }
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                var w = Math.Min(Theme.S(420), Width - Theme.S(400));
                Status.SetBounds((Width - w) / 2, (Height - Theme.S(30)) / 2, Math.Max(Theme.S(160), w), Theme.S(30));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Smooth(g);
                using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, ClientRectangle);
                TextRenderer.DrawText(g, _title.ToUpper(System.Globalization.CultureInfo.CurrentCulture), Theme.Display(22f), new Rectangle(Theme.S(24), 0, Theme.S(320), Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                var logo = new RectangleF(Width - Theme.S(24) - Theme.S(176), (Height - Theme.S(30)) / 2f, Theme.S(30), Theme.S(30));
                Theme.Logo(g, logo);
                if (Edition.Collaborator)
                {
                    // The collaborators' app says so under the name, in the site's lime.
                    var middle = Height / 2;
                    TextRenderer.DrawText(g, "FORZA PADDOCK", Theme.Display(14f), new Rectangle((int)logo.Right + Theme.S(10), middle - Theme.S(19), Theme.S(150), Theme.S(22)), Theme.Text, TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, T.Get("edition.collab").ToUpper(System.Globalization.CultureInfo.CurrentCulture), Theme.Eyebrow, new Rectangle((int)logo.Right + Theme.S(11), middle + Theme.S(3), Theme.S(150), Theme.S(16)), Theme.Accent, TextFormatFlags.Top | TextFormatFlags.NoPadding);
                }
                else
                {
                    TextRenderer.DrawText(g, "FORZA PADDOCK", Theme.Display(14f), new Rectangle((int)logo.Right + Theme.S(10), 0, Theme.S(150), Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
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
