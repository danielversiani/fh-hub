using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ForzaPaddock.App.Screens;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Sheet;

namespace ForzaPaddock.App.Sheet
{
    /// <summary>
    /// The owner's sheet mode (ADR-0033): turned on and off with a key, it reads each tune he opens
    /// and, once he shows its share code (P), writes the tune's row into the Forza Paddock sheet. A
    /// notice over the game says what happened. Only his edition has it.
    /// </summary>
    internal sealed class SheetMode : IScreenSink
    {
        private readonly MainForm _app;
        private readonly SheetClient _client;
        private readonly SheetBook _book;
        private readonly List<string> _optOut;
        private readonly System.Windows.Forms.Timer _retry = new System.Windows.Forms.Timer { Interval = 60_000 };
        private volatile bool _on;
        private string _lastNotice = "";
        private DateTime _lastNoticeAt;

        public SheetMode(MainForm app)
        {
            _app = app;
            _client = new SheetClient(() => (_app.Settings.SheetUrl.Trim(), _app.Settings.SheetToken), Path.Combine(Paths.Root, "sheet-queue.json"));
            _optOut = OptOutList.Parse(WebView2Host.Text("ForzaPaddock.opt-out.yaml"));
            _book = new SheetBook(t => OptOutList.Has(_optOut, t), TunerName);
            _retry.Tick += (s, e) =>
            {
                if (_client.Waiting > 0) Send(new SheetRow[0]);
            };
            _retry.Start();
        }

        public bool On => _on;

        public SheetClient Client => _client;

        /// <summary>Raised on the window's thread when the mode or the queue changes.</summary>
        public event Action? Changed;

        public static string S(string pt, string en) => T.Portuguese ? pt : en;

        /// <summary>The key: on or off, with a notice over the game.</summary>
        public void Toggle()
        {
            if (!_on && (_app.Settings.SheetUrl.Trim().Length == 0 || _app.Settings.SheetToken.Length == 0))
            {
                Notice(S("Planilha: configure em Configurações › Planilha", "Sheet: set it up in Settings › Sheet"), false, force: true);
                return;
            }
            _on = !_on;
            _app.Overlay.SheetReading = _on;
            Notice(_on ? S("Planilha ligada: abra a tune, role a tabela e aperte P", "Sheet on: open the tune, scroll the table, press P")
                       : S("Planilha desligada", "Sheet off"), _on, force: true);
            Changed?.Invoke();
        }

        /// <summary>On the reading thread: a tune's details, or the share code window.</summary>
        public void Screen(OcrReader ocr, IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride, Box? highlight, ScreenContext context)
        {
            if (!_on) return;
            var now = DateTime.UtcNow;
            if (ShareCodeReader.Title(lines) is OcrLine title)
            {
                // Read twice, the window and then its part alone and larger: both must say the same digits.
                var whole = ShareCodeReader.Read(lines, width, height);
                var part = ShareCodeReader.Code(ocr.ReadPart(bgra, width, height, stride, ShareCodeReader.Area(title, width, height)));
                if (whole != null && whole == part) Handle(_book.Code(whole, now));
                else Notice(S("Código não lido com certeza: feche e aperte P de novo", "Code not read reliably: close it and press P again"), false);
                return;
            }
            var info = context.Info;
            if (info.Kind != ScreenKind.Tunes) return;
            if (context.Car == null)
            {
                Notice(S("Planilha: carro não reconhecido nesta tune", "Sheet: car not recognised on this tune"), false);
                return;
            }
            if (string.IsNullOrWhiteSpace(info.TuneName) || string.IsNullOrWhiteSpace(info.TuneCreator)) return;
            var seen = new TuneSeen(context.Car, info.TuneCreator!.Trim(), info.TuneName!.Trim(), DetailsReader.Read(lines, height));
            if (DetailsReader.NewBadge(lines, width, height) is Box badge && DetailsReader.ClassAndPi(ocr.ReadPart(bgra, width, height, stride, badge, 3f)) is var fromBadge && fromBadge.HasValue)
                seen.Pis.Add(fromBadge.Value);
            if (highlight.HasValue && DetailsReader.ClassAndPi(ocr.ReadPart(bgra, width, height, stride, highlight.Value)) is var fromCard && fromCard.HasValue)
                seen.Pis.Add(fromCard.Value);
            Handle(_book.Seen(seen, now));
        }

        /// <summary>The tuner as the site writes the name ("K1Z Bard" for the "KIZ Bard" read), else as read.</summary>
        private string TunerName(string read)
        {
            var catalog = _app.Catalog.Catalog;
            if (catalog == null) return read;
            var names = catalog.tunes
                .Where(t => Gamertag.Same(t.tunerName, read))
                .GroupBy(t => t.tunerName)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .FirstOrDefault();
            return names ?? read;
        }

        private void Handle(SheetStep step)
        {
            switch (step.News)
            {
                case SheetNews.CodeRead:
                    Notice(S("Código lido: feche a janela do código", "Code read: close the code window"), true, force: true);
                    break;
                case SheetNews.CodeWithoutTune:
                    Notice(S("Código sem tune: abra a tune antes de apertar P", "Code with no tune: open the tune before pressing P"), false, force: true);
                    break;
                case SheetNews.CodeDropped:
                    Notice(S("Código descartado: a tune mudou. Aperte P de novo", "Code dropped: the tune changed. Press P again"), false, force: true);
                    break;
                case SheetNews.Waiting:
                    Notice(S("Falta a classe: fique na tela da tune um instante", "Class missing: stay on the tune screen a moment"), false, force: true);
                    break;
                case SheetNews.OptedOut:
                    Notice(S("Tunador fora do Forza Paddock: não vai para a planilha", "Tuner opted out of Forza Paddock: not added to the sheet"), false, force: true);
                    break;
                case SheetNews.Ready:
                    Send(step.Rows);
                    break;
            }
        }

        private void Send(IReadOnlyList<SheetRow> rows)
        {
            Task.Run(async () =>
            {
                // A send already going on takes these rows too, and says how all of them went.
                var results = rows.Count > 0 ? await _client.SendAsync(rows).ConfigureAwait(false) : await _client.FlushAsync().ConfigureAwait(false);
                if (rows.Count > 0 && results.Count > 0) Notice(Describe(results), results.All(r => r.Ok), force: true);
                // A queued row given up on is said once: it will not be tried again.
                else if (results.Any(r => r.GaveUp)) Notice(Describe(results.Where(r => r.GaveUp).ToList()), false, force: true);
                // Rows that waited in the queue and went now (a failure there says nothing: it is retried each minute).
                else if (results.Count > 0 && results.All(r => r.Ok))
                    Notice(string.Format(T.Culture, S("Na planilha ✓ {0} linha(s) que estavam na fila", "In the sheet ✓ {0} queued row(s)"), results.Count), true, force: true);
                Ui(() => Changed?.Invoke());
            });
        }

        private static string Describe(List<SheetClient.Result> results)
        {
            var elsewhere = results.FirstOrDefault(r => r.Ok && r.Action == "elsewhere");
            if (elsewhere != null && results.All(r => r.Ok))
                return S("Já está na planilha, em ", "Already in the sheet, in ") + elsewhere.Where;
            if (results.All(r => r.Ok))
            {
                var tabs = string.Join(" + ", results.Select(r => r.Row.Tab));
                var action = results.Any(r => r.Action == "added") ? S("linha nova", "new row")
                    : results.Any(r => r.Action == "updated") ? S("completada", "filled in")
                    : S("já estava", "already there");
                return S("Na planilha", "In the sheet") + " ✓ " + tabs + " · " + action;
            }
            var bad = results.First(r => !r.Ok);
            if (bad.GaveUp)
                return S("A planilha não conseguiu escrever em ", "The sheet could not write to ") + bad.Row.Tab + S(" (aba protegida?): ficou de fora", " (protected tab?): left out");
            switch (bad.Error)
            {
                case "offline": return S("Planilha sem resposta: a linha fica na fila", "Sheet not responding: the row stays queued");
                case "no-tab": return S("A planilha não tem a aba ", "The sheet has no tab ") + bad.Row.Tab;
                case "token": return S("Planilha: a chave não confere (cole o script de novo)", "Sheet: wrong secret (paste the script again)");
                case "not-configured": return S("Planilha: o script está sem a chave", "Sheet: the script has no secret");
                case "url": return S("Planilha: endereço do script inválido", "Sheet: invalid script address");
                case "busy": return S("Planilha ocupada: tenta de novo em 1 minuto", "Sheet busy: retrying in a minute");
                case "write": return S("A planilha não escreveu agora: tenta de novo em 1 minuto", "The sheet did not write this time: retrying in a minute");
                default: return S("Planilha recusou: ", "Sheet refused: ") + bad.Error;
            }
        }

        /// <summary>
        /// The notice over the game, from any thread. The same text is not repeated within 10 s unless
        /// <paramref name="force"/> (a reading that keeps failing would blink it).
        /// </summary>
        private void Notice(string text, bool good, bool force = false)
        {
            var now = DateTime.UtcNow;
            if (!force && text == _lastNotice && now - _lastNoticeAt < TimeSpan.FromSeconds(10)) return;
            _lastNotice = text;
            _lastNoticeAt = now;
            Ui(() => _app.Overlay.Notice(text, good ? System.Drawing.Color.FromArgb(0xc6, 0xf0, 0x1e) : System.Drawing.Color.FromArgb(0xff, 0xb0, 0x20)));
        }

        private void Ui(Action action)
        {
            if (!_app.IsHandleCreated || _app.IsDisposed) return;
            try
            {
                _app.BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // The window is closing.
            }
        }
    }
}
