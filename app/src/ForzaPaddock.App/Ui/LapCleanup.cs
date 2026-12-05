using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Ui
{
    /// <summary>
    /// "Clean up laps": the player chooses what stays (the favourites, the best lap of each car on each
    /// track) and sees how many laps go before saying yes (owner, 2026-11-30).
    /// </summary>
    internal static class LapCleanup
    {
        /// <param name="ghosts">The files of the laps chosen as ghosts: they always stay.</param>
        public static void Ask(IWin32Window owner, LapStore store, ICollection<string> ghosts)
        {
            if (!store.FavoritesKnown)
            {
                Dialogs.Tell(owner, T.Get("laps.clean"), T.Get("laps.favorite.unreadable"));
                return;
            }
            using (var form = Make(store.List(), ghosts, out var going))
            {
                if (form.ShowDialog(owner) != DialogResult.OK) return;
                store.Delete(going().Select(l => l.file).ToList());
            }
        }

        /// <param name="going">The laps to delete with the choices made.</param>
        internal static Form Make(List<LapInfo> laps, ICollection<string> ghosts, out Func<List<LapInfo>> going)
        {
            var form = Dialogs.Frame(T.Get("laps.clean"), out var stack);
            form.ClientSize = new System.Drawing.Size(Theme.S(480), form.ClientSize.Height);
            stack.Add(new TextBlock(T.Get("laps.clean.question"), Theme.Body(9.75f), Theme.Text));
            var choices = stack.Add(new Stack { Gap = Theme.S(4) });
            var favorites = choices.Add(new CheckRow(T.Format("laps.clean.favorites", laps.Count(l => l.favorite))) { Checked = true });
            var best = choices.Add(new CheckRow(T.Format("laps.clean.best", LapLibrary.Best(laps).Count)) { Checked = true });
            var result = stack.Add(new TextBlock("", Theme.BodySemibold(9.75f), Theme.Text));
            var note = T.Get("laps.clean.note");
            var chosen = laps.Count(l => ghosts.Contains(l.file));
            if (chosen > 0) note += " " + T.Get(chosen == 1 ? "laps.clean.ghost" : "laps.clean.ghosts");
            stack.Add(new TextBlock(note, Theme.Body(8.75f), Theme.Muted));
            var yes = Dialogs.Buttons(stack, form, "", PillKind.Danger);

            List<LapInfo> Going() => LapLibrary.ToDelete(laps, favorites.Checked, best.Checked, ghosts);
            void Refresh()
            {
                var gone = Going();
                var stay = laps.Count - gone.Count;
                result.ForeColor = stay == 0 ? Theme.Bad : Theme.Text;
                result.Text = gone.Count == 0
                    ? T.Get("laps.clean.nothing")
                    : T.Format(stay == 0 ? "laps.clean.all" : "laps.clean.result", Count(stay), Size(laps.Sum(l => l.Bytes) - gone.Sum(l => l.Bytes)), Count(gone.Count), Size(gone.Sum(l => l.Bytes)));
                yes.Set(T.Format("laps.clean.yes", Count(gone.Count)));
                yes.Enabled = gone.Count > 0;
                Dialogs.Fit(form, stack);
            }
            favorites.CheckedChanged += (s, e) => Refresh();
            best.CheckedChanged += (s, e) => Refresh();
            Refresh();
            going = Going;
            return form;
        }

        internal static string Count(int laps) => laps == 1 ? T.Get("laps.one") : T.Format("laps.many", laps);

        /// <summary>"35,0 MB", as Windows counts it.</summary>
        internal static string Size(long bytes) => (bytes / 1048576.0).ToString("0.0", T.Culture) + " MB";
    }
}
