using System;
using System.IO;
using System.Windows.Forms;
using ForzaPaddock.App.Ui;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Collab
{
    /// <summary>
    /// The collaborators' part of the Laps page (ADR-0025 item 3): the invite code, and "Send" on
    /// each lap. A lap is sent only when the player presses Send and confirms.
    /// </summary>
    internal static class CollabUi
    {
        /// <summary>The card on top of the Laps page: the code, or who is signed in.</summary>
        public static Card MakeCard(MainForm app, Action changed)
        {
            var card = new Card(T.Get("collab.card.eyebrow"), T.Get("collab.card.title"));
            Fill(card, app, changed);
            return card;
        }

        private static void Fill(Card card, MainForm app, Action changed)
        {
            card.Clear();
            var signedIn = app.Settings.CollabCode.Length > 0 && app.Settings.CollabName.Length > 0;
            if (signedIn)
            {
                card.Refresh(description: T.Format("collab.card.signedIn", app.Settings.CollabName));
                var row = card.Add(new Row());
                row.Add(new PillButton(T.Get("collab.code.change"), PillKind.Ghost, Theme.Glyph.Edit, (s, e) =>
                {
                    app.Settings.CollabName = "";
                    app.SaveSettings();
                    Fill(card, app, changed);
                    changed();
                }));
                return;
            }
            card.Refresh(description: T.Get("collab.card.code"));
            var entry = card.Add(new Row { Gap = Theme.S(10) });
            var field = new Field(app.Settings.CollabCode, width: 220);
            entry.Add(field);
            var status = new TextBlock("", Theme.Body(9f), Theme.Muted);
            var checking = false;
            async void Check()
            {
                var code = field.Box.Text.Trim();
                if (code.Length == 0 || checking) return;
                checking = true;
                status.Text = T.Get("collab.code.checking");
                status.ForeColor = Theme.Muted;
                card.Refresh();
                var answer = await CollabClient.CheckAsync(code);
                checking = false;
                if (!answer.Ok)
                {
                    status.Text = answer.Problem;
                    status.ForeColor = Theme.Bad;
                    card.Refresh();
                    return;
                }
                app.Settings.CollabCode = code;
                app.Settings.CollabName = answer.Value;
                app.SaveSettings();
                Fill(card, app, changed);
                changed();
            }
            entry.Add(new PillButton(T.Get("collab.code.confirm"), PillKind.Primary, Theme.Glyph.Check, (s, e) => Check()));
            field.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Check();
            };
            card.Add(status);
        }

        /// <summary>The question before sending: what the lap is, and a note.</summary>
        internal static Form SendForm(MainForm app, LapInfo lap, out Segmented kinds, out Field note)
        {
            var form = Dialogs.Frame(T.Get("collab.send.title"), out var stack);
            stack.Add(new TextBlock(HomePage.LapTime((float)lap.time) + "  ·  " + LapsPage.Describe(app, lap), Theme.BodySemibold(9.75f), Theme.Text));
            stack.Add(new TextBlock(T.Get("collab.send.kind"), Theme.Body(9f), Theme.Muted));
            var choice = new Segmented(new[] { ("lap", T.Get("collab.kind.lap")), ("benchmark", T.Get("collab.kind.benchmark")) }) { Value = "lap" };
            stack.Add(new Row()).Add(choice);
            var help = stack.Add(new TextBlock(T.Get("collab.kind.lap.help"), Theme.Body(9f), Theme.Muted));
            choice.ValueChanged += (s, e) =>
            {
                help.Text = T.Get(choice.Value == "benchmark" ? "collab.kind.benchmark.help" : "collab.kind.lap.help");
                Dialogs.Fit(form, stack);
            };
            stack.Add(new TextBlock(T.Get("collab.send.note"), Theme.Body(9f), Theme.Muted));
            note = stack.Add(new Field("", lines: 3));
            stack.Add(new TextBlock(T.Get("collab.send.what"), Theme.Body(8.5f), Theme.Muted));
            Dialogs.Buttons(stack, form, T.Get("collab.send.yes"), PillKind.Primary);
            form.ClientSize = new System.Drawing.Size(Theme.S(480), form.ClientSize.Height);
            Dialogs.Fit(form, stack);
            kinds = choice;
            return form;
        }

        /// <summary>
        /// A check without the window (`--collab-selftest <code> <report file>`, only with
        /// `--collab-api` pointing at a test server, never the site): checks the code and sends the
        /// latest recorded lap as a benchmark, then writes what happened.
        /// </summary>
        public static void SelfTest(string code, string report)
        {
            var lines = new System.Collections.Generic.List<string> { "api: " + CollabClient.Api };
            if (CollabClient.Api.IndexOf("forzapaddock.racing", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                lines.Add("refused: the self-test only sends to a test server");
                File.WriteAllLines(report, lines);
                return;
            }
            var check = CollabClient.CheckAsync(code).GetAwaiter().GetResult();
            lines.Add("check: " + (check.Ok ? "ok, name=" + check.Value : "failed: " + check.Problem));
            var bad = CollabClient.CheckAsync("AAAA-BBBB-CCCC").GetAwaiter().GetResult();
            lines.Add("wrong code: " + (bad.Ok ? "accepted (wrong!)" : "refused: " + bad.Problem));
            var latest = new LapStore(Paths.Laps).List();
            if (latest.Count == 0)
            {
                lines.Add("send: no recorded lap");
            }
            else
            {
                var text = File.ReadAllText(Path.Combine(Paths.Laps, latest[0].file));
                var sent = CollabClient.SendAsync(code, text, "benchmark", "self-test: \"quotes\", accents (ação), new\nline").GetAwaiter().GetResult();
                lines.Add("send " + latest[0].file + " (" + text.Length + " chars): " + (sent.Ok ? "ok, id=" + sent.Value : "failed: " + sent.Problem));
            }
            File.WriteAllLines(report, lines);
        }

        /// <summary>Asks what the lap is and sends it, once: the lists say "sending" until the site answers.</summary>
        public static async void Send(MainForm app, IWin32Window owner, LapInfo lap, SentLaps sent)
        {
            if (sent.StateOf(lap.file).Length > 0) return;
            if (app.Settings.CollabCode.Length == 0 || app.Settings.CollabName.Length == 0)
            {
                Dialogs.Tell(owner, T.Get("collab.send.title"), T.Get("collab.send.needCode"));
                return;
            }
            string kind;
            string note;
            using (var form = SendForm(app, lap, out var kinds, out var field))
            {
                if (form.ShowDialog(owner) != DialogResult.OK) return;
                kind = kinds.Value;
                note = field.Box.Text.Trim();
            }
            var text = app.Laps.Read(lap.file);
            if (text == null)
            {
                Dialogs.Tell(owner, T.Get("collab.send.title"), T.Get("collab.send.missing"));
                return;
            }
            // The tune's name stays on this PC (ADR-0042); the track's condition goes with the lap.
            var whole = Core.Presets.Json.Read<RecordedLap>(text);
            if (whole?.TuneId != null) text = Core.Presets.Json.Write(whole.ForOthers(), indent: false);
            sent.Sending.Add(lap.file);
            app.Laps.NotifyChanged();
            CollabClient.Answer answer;
            try
            {
                answer = await CollabClient.SendAsync(app.Settings.CollabCode, text, kind, note);
                if (answer.Ok) sent.Add(lap.file, kind, answer.Value);
            }
            finally
            {
                sent.Sending.Remove(lap.file);
                app.Laps.NotifyChanged();
            }
            Dialogs.Tell(owner, T.Get("collab.send.title"),
                         answer.Ok ? T.Get(kind == "benchmark" ? "collab.send.doneBenchmark" : "collab.send.done") : answer.Problem);
        }
    }
}
