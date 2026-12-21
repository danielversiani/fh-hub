using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows.Forms;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ForzaPaddock.App
{
    /// <summary>
    /// The 3D lap analysis (ADR-0025): the page from src/telemetry3d in WebView2. The page asks for the
    /// list of laps and for lap files by message; nothing is loaded from the internet. Since 2026-12-03
    /// it lives inside the main window, in LABS (the owner: "Seria mais interessante tudo estar contido
    /// dentro da mesma janela"); <see cref="AnalysisForm"/> hosts it alone only for --preview-3d.
    /// Since 2026-12-20 it also shows the lap being driven, live (the owner: "Pra quem vai usar duas telas, seria
    /// interessante na parte Labs ser possível ver a volta 3d com telemetria em tempo real"): see <see cref="LiveTick"/>.
    /// </summary>
    internal sealed class AnalysisView : UserControl
    {
        private static bool _loaderSet;
        private readonly WebView2 _web = new WebView2 { Dock = DockStyle.Fill };
        private readonly LapStore _laps;
        private readonly MainForm? _app;
        private bool _started;
        private bool _ready;
        private string? _select;

        /// <summary>The page is in live mode (its "Ao vivo" button): the lap being driven goes to it a few times a second.</summary>
        private bool _live;
        private readonly Timer _liveTimer = new Timer { Interval = LiveMs };
        private LiveCursor _liveCursor;
        /// <summary>The page has a lap being driven (false once the event ended, so it says so once).</summary>
        private bool _liveIn;
        private string _liveGhost = "";
        /// <summary>When rows of the lap being shown were last taken back (a rewind, or the car driven backwards).</summary>
        private DateTime _liveCutAt = DateTime.MinValue;

        /// <summary>
        /// 25 batches a second: the arrow moves smoothly enough and the page has little to do with each. A hidden view
        /// looks again only twice a second.
        /// </summary>
        private const int LiveMs = 40, HiddenMs = 500;

        /// <summary>
        /// Rows taken back from the lap being shown send it again whole and the page builds it again: at most twice a
        /// second. Driving backwards takes rows back at every packet (the game's distance goes down), and a whole lap at
        /// every batch would weigh on the PC while the game runs.
        /// </summary>
        private const int CutMs = 500;

        /// <param name="app">Sends, deletes and renames, knows the cars' names and the look; none in --preview-3d.</param>
        public AnalysisView(LapStore laps, MainForm? app = null)
        {
            _laps = laps;
            _app = app;
            BackColor = Ui.Theme.Stage;
            Controls.Add(_web);
            _liveTimer.Tick += LiveTick;
            _laps.Changed += OnChanged;
            if (_app != null)
            {
                _app.LookChanged += PostLook;
                _app.Imported.Store.Changed += OnChanged;
            }
        }

        /// <summary>Raised once the page shows its first laps (used by --preview-3d).</summary>
        public event EventHandler? Shown3D;

        public CoreWebView2? Core => _web.CoreWebView2;

        /// <summary>Starts WebView2 the first time the view is shown (it costs memory, so not before).</summary>
        public async void Start()
        {
            if (_started) return;
            _started = true;
            await StartAsync();
        }

        private async Task StartAsync()
        {
            try
            {
                if (!_loaderSet)
                {
                    CoreWebView2Environment.SetLoaderDllFolderPath(WebView2Host.LoaderFolder());
                    _loaderSet = true;
                }
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Paths.Local, "webview2-data"));
                await _web.EnsureCoreWebView2Async(env);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                // The app's own dialog: a MessageBox would label its buttons in the Windows language.
                if (Ui.Dialogs.Confirm(FindForm(), T.Get("analysis.title"), T.Get("analysis.noRuntime"), T.Get("analysis.install")))
                    Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                return;
            }
            // The window may have been built again while the browser started (MainForm.RebuildUi): this view is gone.
            if (IsDisposed || _web.IsDisposed) return;
            var core = _web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.WebMessageReceived += OnMessage;
            core.NavigateToString(Page());
        }

        private static string Page()
        {
            // A "</script" inside the bundle would end the tag early.
            var script = WebView2Host.ViewerScript().Replace("</script", "<\\/script");
            var lang = T.Portuguese ? "pt-BR" : "en";
            return "<!doctype html><html lang=\"" + lang + "\"><head><meta charset=\"utf-8\">" +
                   "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>Forza Paddock</title></head>" +
                   "<body><script>" + script + "</script></body></html>";
        }

        private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            var message = Json.Read<PageMessage>(e.WebMessageAsJson);
            if (message == null) return;
            switch (message.type)
            {
                case "ready":
                    _ready = true;
                    PostLook();
                    PostPrefs();
                    PostList();
                    if (_select != null) PostSelect(_select);
                    break;
                case "load":
                    // Another player's lap (imported), or one of the player's own.
                    var text = ImportedLaps.IsId(message.file ?? "", out var imported)
                        ? _app?.Imported.Store.Read(imported)
                        : _laps.Read(message.file ?? "");
                    if (text != null)
                        _web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"lap\",\"file\":" + JsonString(message.file!) + ",\"data\":" + text + "}");
                    break;
                case "prefs":
                    if (_app != null && message.text != null && message.text.Length <= 8192)
                    {
                        _app.Settings.AnalysisPrefs = message.text;
                        _app.SaveSettings();
                    }
                    break;
                case "shown":
                    Shown3D?.Invoke(this, EventArgs.Empty);
                    break;
                case "favorite":
                case "send":
                case "delete":
                case "rename":
                case "export":
                    // After this event: a question inside it would hold the page up.
                    BeginInvoke(new Action(() => Act(message.type, message.file ?? "")));
                    break;
                case "import":
                    BeginInvoke(new Action(Import));
                    break;
                case "live":
                    _live = message.on && _app != null;
                    // From the lap's first row: the page starts it again.
                    _liveCursor = default;
                    _liveIn = false;
                    _liveGhost = "";
                    _liveTimer.Interval = LiveMs;
                    _liveTimer.Enabled = _live;
                    break;
            }
        }

        /// <summary>
        /// Live mode: the rows of the lap being driven that the page has not had (in one message, never one per packet),
        /// with the ghost the overlays follow. Only while the view can be seen: not with the LABS tab or the window
        /// hidden, the window minimized, or the window behind the game on the game's screen (one screen: nothing to
        /// see there, and the game keeps all the PC). Posting a message takes no focus.
        /// </summary>
        private void LiveTick(object? sender, EventArgs e)
        {
            var app = _app;
            var core = _web.CoreWebView2;
            if (!_live || !_ready || app == null || core == null || IsDisposed) return;
            var form = FindForm();
            var seen = Visible && form != null && form.Visible && form.WindowState != FormWindowState.Minimized &&
                       !(app.Game.InFront && Screen.FromControl(form).Bounds == app.Game.ScreenBounds);
            _liveTimer.Interval = seen ? LiveMs : HiddenMs;
            if (!seen) return;
            var live = app.Hub.ReadLive(_liveCursor);
            var ghost = LiveMessage.Ghost(app.Hub.CurrentGhost());
            if (!live.InLap)
            {
                if (!_liveIn) return;
                _liveIn = false;
                core.PostWebMessageAsJson(LiveMessage.Over(ghost));
                return;
            }
            // Nothing new: no message.
            if (_liveIn && !live.Reset && live.Rows.Length == 0 && ghost == _liveGhost) return;
            if (_liveIn && live.Reset && live.Cursor.Lap == _liveCursor.Lap)
            {
                // The same lap with rows taken back: whole again, but not at every batch.
                var now = DateTime.UtcNow;
                if ((now - _liveCutAt).TotalMilliseconds < CutMs) return;
                _liveCutAt = now;
            }
            _liveCursor = live.Cursor;
            _liveIn = true;
            _liveGhost = ghost;
            core.PostWebMessageAsJson(LiveMessage.Rows(live, ghost, live.Reset ? app.CarName(live.CarOrdinal) : null));
        }

        /// <summary>
        /// The buttons beside each lap, the same as in the app's list, and naming a track. Another player's
        /// lap has no star, "send" or "export": only deleting and naming its track.
        /// </summary>
        private void Act(string action, string file)
        {
            if (IsDisposed) return;
            var owner = (IWin32Window?)FindForm() ?? this;
            if (ImportedLaps.IsId(file, out _))
            {
                var other = _app?.ImportedList().Find(l => l.file == file);
                if (other == null) return;
                if (action == "delete") _app!.DeleteImported(owner, other);
                else if (action == "rename") _app!.RenameTrack(owner, other);
                return;
            }
            var lap = _laps.List().Find(l => l.file == file);
            if (lap == null) return;
            if (_app == null)
            {
                if (action == "favorite") _laps.SetFavorite(file, !lap.favorite);
                return;
            }
            if (action == "favorite") _app.ToggleFavorite(owner, lap);
            else if (action == "send") _app.SendLap(owner, lap);
            else if (action == "rename") _app.RenameTrack(owner, lap);
            else if (action == "export") _app.ExportLap(owner, lap);
            else _app.DeleteLap(owner, lap);
        }

        /// <summary>Asks for another player's lap file; once in, it is shown as B (beside A when on A's track).</summary>
        private void Import()
        {
            if (_app == null || IsDisposed) return;
            var id = _app.ImportLap((IWin32Window?)FindForm() ?? this);
            if (id == null) return;
            PostList();
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"select\",\"file\":" + JsonString(id) + ",\"slot\":\"b\"}");
        }

        private void PostList()
        {
            var lang = T.Portuguese ? "pt-br" : "en";
            var laps = _laps.List();
            foreach (var lap in laps)
            {
                lap.carName = _app?.CarName(lap.carOrdinal) ?? "";
                lap.sent = _app?.SentAs(lap.file) ?? "";
            }
            _app?.NameLaps(laps);
            if (_app != null) laps.AddRange(_app.ImportedList());
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"list\",\"lang\":\"" + lang + "\",\"canSend\":" + (Edition.Collaborator ? "true" : "false") +
                                                    ",\"canRename\":" + (_app != null ? "true" : "false") +
                                                    ",\"laps\":" + Json.Write(laps, indent: false).Trim() + "}");
        }

        /// <summary>The app's look (Settings › Appearance): the accent, its text, the corners, the glass and the glow.</summary>
        private void PostLook()
        {
            // Dark on any ground of the window, the sand too (the window passes its own colour to its controls).
            BackColor = Ui.Theme.Stage;
            if (!_ready || _web.CoreWebView2 == null) return;
            var look = _app?.Look ?? new Core.Look.AppLook();
            string Hex(Color c) => "#" + (c.ToArgb() & 0xffffff).ToString("x6", CultureInfo.InvariantCulture);
            string Bool(bool b) => b ? "true" : "false";
            var accent = Ui.Theme.Accent;
            var json = "{\"type\":\"look\",\"accent\":\"" + Hex(accent) + "\",\"accent2\":\"" + (Ui.Theme.TwoTone ? Hex(Ui.Theme.Accent2) : "") +
                       "\",\"onAccent\":\"" + Hex(Ui.Theme.OnAccent) + "\",\"bg\":\"" + Hex(Ui.Theme.Stage) + "\",\"glass\":" + Bool(look.glass) +
                       ",\"glow\":" + Bool(look.glow) + ",\"soft\":" + Bool(look.softCorners) + ",\"shadows\":" + Bool(look.shadows) +
                       // The ghost's colour on the overlays (ADR-0029), for the ghost in live.
                       ",\"ghost\":\"" + Hex(Speedo.SpeedoPainter.GhostColour) + "\"}";
            _web.CoreWebView2.PostWebMessageAsJson(json);
        }

        /// <summary>The page's choices of last time (it has no storage of its own in WebView2's blank page).</summary>
        private void PostPrefs()
        {
            var text = _app?.Settings.AnalysisPrefs;
            if (string.IsNullOrEmpty(text)) return;
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"prefs\",\"text\":" + JsonString(text!) + "}");
        }

        /// <summary>Shows this lap as A (the "Open" button of the app's lap list).</summary>
        public void ShowLap(string file)
        {
            _select = file;
            if (_ready) PostSelect(file);
        }

        private void PostSelect(string file) =>
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"select\",\"file\":" + JsonString(file) + "}");

        /// <summary>A lap recorded, deleted, marked, sent or named: the list follows.</summary>
        private void OnChanged()
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(() =>
                {
                    if (_ready && !IsDisposed) PostList();
                }));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _liveTimer.Dispose();
                _laps.Changed -= OnChanged;
                if (_app != null)
                {
                    _app.LookChanged -= PostLook;
                    _app.Imported.Store.Changed -= OnChanged;
                }
            }
            base.Dispose(disposing);
        }

        private static string JsonString(string value) => Json.Write(value, indent: false).Trim();

        [DataContract]
        private sealed class PageMessage
        {
#pragma warning disable IDE1006 // JSON names, as the page sends them
            [DataMember] public string type = "";
            [DataMember] public string? file = null;
            [DataMember] public string? text = null;
            /// <summary>"live": on or off.</summary>
            [DataMember] public bool on = false;
#pragma warning restore IDE1006
        }

        /// <summary>Writes the current view to a PNG (for --preview-3d).</summary>
        public async Task CaptureAsync(string path)
        {
            using (var stream = File.Create(path))
                await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        }

        /// <summary>Presses a key in the page (for --preview-3d: 1–8 switch the graph).</summary>
        public Task PressAsync(string key) =>
            _web.CoreWebView2.ExecuteScriptAsync("window.dispatchEvent(new KeyboardEvent('keydown', { key: " +
                                                 JsonString(key) + " }));");
    }

    /// <summary>The 3D analysis alone in a window: only for the pictures of --preview-3d.</summary>
    internal sealed class AnalysisForm : Form
    {
        private readonly AnalysisView _view;

        /// <param name="app">A main window kept hidden, for the view as in the app (other players' laps, export, import).</param>
        public AnalysisForm(LapStore laps, MainForm? app = null)
        {
            Text = T.Get("analysis.title");
            BackColor = Ui.Theme.Stage;
            HandleCreated += (s, e) => Ui.Theme.DarkTitleBar(this);
            _view = new AnalysisView(laps, app) { Dock = DockStyle.Fill };
            Controls.Add(_view);
            Load += (s, e) => _view.Start();
            _view.Shown3D += (s, e) => Shown3D?.Invoke(this, e);
        }

        public event EventHandler? Shown3D;

        public CoreWebView2? Core => _view.Core;

        public Task CaptureAsync(string path) => _view.CaptureAsync(path);

        public Task PressAsync(string key) => _view.PressAsync(key);
    }
}
