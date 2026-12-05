using System.Windows.Forms;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// LABS › 3D analysis: the 3D view of the laps inside the main window (the owner, 2026-12-03: "Não
    /// sou muito fã da ideia de quando abrimos a análise 3d isso abre outra janela"). WebView2 starts the
    /// first time the tab is opened. The page ends above the tabs floating at the bottom, so the
    /// timeline is never under them.
    /// </summary>
    internal sealed class AnalysisPage : Page
    {
        private readonly AnalysisView? _view;

        public AnalysisPage(MainForm app) : base(T.Get("tab.analysis"))
        {
            AutoScroll = false;
            if (app.IsPreview)
            {
                // The pictures of --preview draw the window without WebView2; --preview-3d draws the page.
                Content.Add(new Card(T.Get("analysis.eyebrow"), T.Get("tab.analysis"), T.Get("analysis.previewNote")));
                return;
            }
            Content.Visible = false;
            Padding = new Padding(0, 0, 0, Theme.S(80));
            _view = new AnalysisView(app.Laps, app) { Dock = DockStyle.Fill };
            Controls.Add(_view);
        }

        public override void Entered() => _view?.Start();

        /// <summary>Shows this lap as A (the "Open" button of the lap list, and the home page's last lap).</summary>
        public void ShowLap(string file) => _view?.ShowLap(file);
    }
}
