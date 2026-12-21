using System.Windows.Forms;
using ForzaPaddock.Core;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// The window of a beta that is over (the owner, 2026-12-21: "Venceu derruba tudo"): what happened, a button to the new
    /// version and one to close. Shown when the app opens past its term, or when the term ends while it is open; the app then
    /// closes. The player's presets, laps and settings stay in the app's data folder for the new copy.
    /// </summary>
    internal static class BetaOver
    {
        public static void Show(IWin32Window? owner, BetaTerm.Verdict verdict)
        {
            if (owner is Control control && control.IsDisposed) owner = null;
            using (var form = Dialogs.Frame(T.Get("beta.over.title"), out var stack))
            {
                form.ShowInTaskbar = true;
                form.TopMost = true;
                if (owner == null) form.StartPosition = FormStartPosition.CenterScreen;
                stack.Add(new TextBlock(T.Get(verdict.Retired ? "beta.over.retired" : "beta.over.text"), Theme.Body(9.75f), Theme.Text));
                var row = stack.Add(new Row());
                row.Spring();
                row.Add(new PillButton(T.Get("beta.over.close"), PillKind.Ghost, null, (s, e) => form.DialogResult = DialogResult.Cancel));
                row.Add(new PillButton(T.Get("update.download"), PillKind.Primary, Theme.Glyph.Open, (s, e) =>
                {
                    try
                    {
                        System.Diagnostics.Process.Start(Edition.DownloadUrl);
                    }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        // No browser to open it: the window says where to go anyway.
                    }
                    form.DialogResult = DialogResult.OK;
                }));
                Dialogs.Fit(form, stack);
                form.ShowDialog(owner);
            }
        }
    }
}
