using System;
using System.Diagnostics;
using System.Drawing;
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
    /// list of laps and for lap files by message; nothing is loaded from the internet.
    /// </summary>
    internal sealed class AnalysisForm : Form
    {
        private static bool _loaderSet;
        private readonly WebView2 _web = new WebView2 { Dock = DockStyle.Fill };
        private readonly LapStore _laps;
        private readonly MainForm? _app;
        private bool _ready;
        private string? _select;

        /// <param name="app">Sends and deletes laps, and knows the cars' names; none in --preview-3d.</param>
        public AnalysisForm(LapStore laps, MainForm? app = null)
        {
            _laps = laps;
            _app = app;
            Text = T.Get("analysis.title");
            BackColor = Ui.Theme.Bg;
            HandleCreated += (s, e) => Ui.Theme.DarkTitleBar(this);
            StartPosition = FormStartPosition.CenterScreen;
            var screen = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(screen.Width * 3 / 4, screen.Height * 3 / 4);
            Controls.Add(_web);
            Load += async (s, e) => await StartAsync();
            _laps.Changed += OnChanged;
        }

        /// <summary>Raised once the page shows its first laps (used by --preview-3d).</summary>
        public event EventHandler? Shown3D;

        public CoreWebView2? Core => _web.CoreWebView2;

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
                if (MessageBox.Show(this, T.Get("analysis.noRuntime"), "Forza Paddock", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                Close();
                return;
            }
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
                    PostList();
                    if (_select != null) PostSelect(_select);
                    break;
                case "load":
                    var text = _laps.Read(message.file ?? "");
                    if (text != null)
                        _web.CoreWebView2.PostWebMessageAsJson("{\"type\":\"lap\",\"file\":" + JsonString(message.file!) + ",\"data\":" + text + "}");
                    break;
                case "shown":
                    Shown3D?.Invoke(this, EventArgs.Empty);
                    break;
                case "favorite":
                case "send":
                case "delete":
                    // After this event: a question inside it would hold the page up.
                    BeginInvoke(new Action(() => Act(message.type, message.file ?? "")));
                    break;
            }
        }

        /// <summary>The buttons beside each lap, the same as in the app's list.</summary>
        private void Act(string action, string file)
        {
            var lap = _laps.List().Find(l => l.file == file);
            if (lap == null || IsDisposed) return;
            if (_app == null)
            {
                if (action == "favorite") _laps.SetFavorite(file, !lap.favorite);
                return;
            }
            if (action == "favorite") _app.ToggleFavorite(this, lap);
            else if (action == "send") _app.SendLap(this, lap);
            else _app.DeleteLap(this, lap);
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
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"list\",\"lang\":\"" + lang + "\",\"canSend\":" + (Edition.Collaborator ? "true" : "false") +
                                                    ",\"laps\":" + Json.Write(laps, indent: false).Trim() + "}");
        }

        /// <summary>Shows this lap as A (the "Open" button of the app's lap list).</summary>
        public void ShowLap(string file)
        {
            _select = file;
            if (_ready) PostSelect(file);
        }

        private void PostSelect(string file) =>
            _web.CoreWebView2?.PostWebMessageAsJson("{\"type\":\"select\",\"file\":" + JsonString(file) + "}");

        /// <summary>A lap recorded, deleted, marked or sent while the window is open: the list follows.</summary>
        private void OnChanged()
        {
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(() =>
                {
                    if (_ready && !IsDisposed) PostList();
                }));
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _laps.Changed -= OnChanged;
            base.OnFormClosed(e);
        }

        private static string JsonString(string value) => Json.Write(value, indent: false).Trim();

        [DataContract]
        private sealed class PageMessage
        {
#pragma warning disable IDE1006 // JSON names, as the page sends them
            [DataMember] public string type = "";
            [DataMember] public string? file = null;
#pragma warning restore IDE1006
        }

        /// <summary>Writes the current view to a PNG (for --preview-3d).</summary>
        public async Task CaptureAsync(string path)
        {
            using (var stream = File.Create(path))
                await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        }

        /// <summary>Presses a key in the page (for --preview-3d: 1–7 switch the graph).</summary>
        public Task PressAsync(string key) =>
            _web.CoreWebView2.ExecuteScriptAsync("window.dispatchEvent(new KeyboardEvent('keydown', { key: " +
                                                 JsonString(key) + " }));");
    }
}
