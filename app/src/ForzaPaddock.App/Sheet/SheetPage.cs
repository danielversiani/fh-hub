using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ForzaPaddock.App.Ui;

namespace ForzaPaddock.App.Sheet
{
    /// <summary>
    /// Settings › Sheet, in the owner's edition only (ADR-0033): the key, the script's address, the
    /// secret (copied into the script, never shown) and a test of the whole path.
    /// </summary>
    internal sealed class SheetPage : Page
    {
        private static string S(string pt, string en) => SheetMode.S(pt, en);

        private readonly MainForm _app;
        private readonly SheetMode _mode;
        private readonly HotkeyField _hotkey = new HotkeyField();
        private readonly TextBlock _hotkeyStatus = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly TextBlock _state = new TextBlock("", Theme.Body(9.5f), Theme.Muted);
        private readonly TextBlock _test = new TextBlock("", Theme.Body(9f), Theme.Muted);
        private readonly Field _url;
        private readonly PillButton _toggle;

        public SheetPage(MainForm app, SheetMode mode) : base(S("Planilha", "Sheet"))
        {
            _app = app;
            _mode = mode;
            var hero = Content.Add(new Card(S("Só no app do dono", "Owner's app only"), S("Preencher a planilha do Forza Paddock", "Fill in the Forza Paddock sheet"),
                S("Com o modo ligado, abra uma tune no jogo, role a tabela até \"Drivetrain\" e aperte P para mostrar o código. Quando você fechar a janela do código, o app escreve a linha na aba da classe e do piso (o piso vem do nome da tune). Dificuldade e notas ficam com você: a linha só vai para o site depois que você põe a dificuldade.",
                  "With the mode on, open a tune in the game, scroll the table down to \"Drivetrain\" and press P to show the code. When you close the code window, the app writes the row into the class and surface tab (the surface comes from the tune's name). Difficulty and notes stay yours: the row only goes to the site after you set the difficulty.")) { Highlight = true });
            var row = hero.Add(new Row());
            _toggle = row.Add(new PillButton(S("Ligar", "Turn on"), PillKind.Primary, Theme.Glyph.Play, (s, e) => _mode.Toggle()));
            hero.Add(_state);
            var keys = hero.Add(new Row { Gap = Theme.S(10) });
            keys.Add(new TextBlock(S("Atalho", "Shortcut"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            keys.Add(_hotkey);
            keys.Add(_hotkeyStatus, fill: true);
            _hotkey.ValueChanged += (s, e) =>
            {
                _app.Settings.SheetHotkey = _hotkey.Value;
                _app.SaveSettings();
                _app.ApplyHotkey();
                RefreshState();
            };

            var setup = Content.Add(new Card(S("Configuração única", "One-time setup"), S("O script da planilha", "The sheet's script"),
                S("1. Aperte \"Copiar o script\". 2. Na planilha, abra Extensões › Apps Script, apague o que houver, cole e salve. 3. Implantar › Nova implantação › App da Web, executar como \"Eu\", acesso \"Qualquer pessoa\", e autorize. 4. Cole aqui o endereço do app da Web (termina em /exec) e aperte \"Testar\".",
                  "1. Press \"Copy the script\". 2. In the sheet, open Extensions › Apps Script, delete what is there, paste and save. 3. Deploy › New deployment › Web app, execute as \"Me\", access \"Anyone\", and authorise. 4. Paste the web app's address here (it ends in /exec) and press \"Test\".")));
            var buttons = setup.Add(new Row());
            buttons.Add(new PillButton(S("Copiar o script", "Copy the script"), PillKind.Secondary, Theme.Glyph.Export, (s, e) => CopyScript()));
            buttons.Add(new PillButton(S("Testar", "Test"), PillKind.Secondary, Theme.Glyph.Check, (s, e) => Test()));
            buttons.Add(new PillButton(S("Trocar a chave", "New secret"), PillKind.Ghost, Theme.Glyph.Repair, (s, e) => NewSecret()));
            var address = setup.Add(new Row { Gap = Theme.S(10) });
            address.Add(new TextBlock(S("Endereço", "Address"), Theme.Body(9f), Theme.Muted) { SingleLine = true });
            _url = address.Add(new Field(app.Settings.SheetUrl, width: 520));
            _url.Box.HandleCreated += (s, e) => _url.Cue = "https://script.google.com/macros/s/…/exec";
            _url.Box.Leave += (s, e) => SaveUrl();
            _url.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) SaveUrl();
            };
            setup.Add(_test);
            _mode.Changed += RefreshState;
        }

        public override void Entered()
        {
            _hotkey.Value = _app.Settings.SheetHotkey;
            RefreshState();
        }

        public override void Tick() => RefreshState();

        private void RefreshState()
        {
            var on = _mode.On;
            _toggle.Set(on ? S("Desligar", "Turn off") : S("Ligar", "Turn on"), on ? PillKind.Danger : PillKind.Primary, on ? Theme.Glyph.Stop : Theme.Glyph.Play);
            var waiting = _mode.Client.Waiting;
            var state = (on ? S("Ligado: lendo as telas de tune.", "On: reading the tune screens.") : S("Desligado.", "Off."))
                        + (waiting > 0 ? " " + string.Format(T.Culture, S("{0} linha(s) esperando para ir à planilha.", "{0} row(s) waiting for the sheet."), waiting) : "");
            if (_state.Text != state)
            {
                _state.Text = state;
                _state.ForeColor = on ? Theme.Accent : Theme.Muted;
                PerformLayout();
            }
            var keys = _app.SheetHotkeyError.Length > 0 ? _app.SheetHotkeyError
                : _app.Settings.SheetHotkey.Length > 0 ? S("Liga e desliga o modo com o jogo na frente.", "Turns the mode on and off with the game in front.")
                : S("Sem atalho: use o botão.", "No shortcut: use the button.");
            if (_hotkeyStatus.Text != keys) _hotkeyStatus.Text = keys;
        }

        private void SaveUrl()
        {
            var url = _url.Box.Text.Trim();
            if (url == _app.Settings.SheetUrl) return;
            _app.Settings.SheetUrl = url;
            _app.SaveSettings();
        }

        private void CopyScript()
        {
            if (_app.Settings.SheetToken.Length == 0)
            {
                _app.Settings.SheetToken = SheetClient.NewToken();
                _app.SaveSettings();
            }
            try
            {
                // The secret stays out of the Windows clipboard history and the cloud clipboard.
                var data = new DataObject();
                data.SetData(DataFormats.UnicodeText, SheetClient.Script(_app.Settings.SheetToken));
                data.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));
                data.SetData("CanIncludeInClipboardHistory", new System.IO.MemoryStream(new byte[4]));
                data.SetData("CanUploadToCloudClipboard", new System.IO.MemoryStream(new byte[4]));
                Clipboard.SetDataObject(data, true);
                Say(S("Script copiado, já com a sua chave. Cole no Apps Script da planilha. Não mande este texto para ninguém.",
                      "Script copied, with your secret in it. Paste it into the sheet's Apps Script. Do not send this text to anyone."), false);
            }
            catch (Exception ex) when (ex is ExternalException || ex is InvalidOperationException)
            {
                Say(S("Não deu para copiar: tente de novo.", "Could not copy: try again."), true);
            }
        }

        private void NewSecret()
        {
            if (!Dialogs.Confirm(FindForm(), S("Trocar a chave", "New secret"),
                    S("O script que está na planilha deixa de aceitar o app até você copiar e colar o script de novo (e implantar uma nova versão). Trocar?",
                      "The script in the sheet stops accepting the app until you copy and paste the script again (and deploy a new version). Change it?"),
                    S("Trocar", "Change"), danger: true)) return;
            _app.Settings.SheetToken = SheetClient.NewToken();
            _app.SaveSettings();
            CopyScript();
        }

        private async void Test()
        {
            SaveUrl();
            if (_app.Settings.SheetUrl.Length == 0 || _app.Settings.SheetToken.Length == 0)
            {
                Say(S("Copie o script e cole o endereço antes de testar.", "Copy the script and paste the address before testing."), true);
                return;
            }
            Say(S("Testando…", "Testing…"), false);
            var (ok, tabs, error) = await SheetClient.TestAsync(_app.Settings.SheetUrl, _app.Settings.SheetToken);
            if (ok)
            {
                Say(string.Format(T.Culture, S("Tudo certo: o script respondeu e vê {0} abas de classe.", "All good: the script answered and sees {0} class tabs."), tabs), false);
                return;
            }
            switch (error)
            {
                case "token":
                    Say(S("A chave não confere: copie o script de novo, cole e implante uma nova versão.", "The secret does not match: copy the script again, paste it and deploy a new version."), true);
                    break;
                case "not-configured":
                    Say(S("O script na planilha está sem a chave: copie o script por aqui, não do repositório.", "The script in the sheet has no secret: copy it from here, not from the repository."), true);
                    break;
                case "url":
                    Say(S("O endereço precisa começar com https:// (o do app da Web, terminando em /exec).", "The address must start with https:// (the web app's, ending in /exec)."), true);
                    break;
                case "offline":
                    Say(S("Sem resposta: confira a internet e o endereço.", "No answer: check the internet and the address."), true);
                    break;
                case "not-script":
                    Say(S("O endereço respondeu com uma página, não com o script: confira o acesso \"Qualquer pessoa\" na implantação.", "The address answered with a page, not the script: check the \"Anyone\" access in the deployment."), true);
                    break;
                default:
                    Say(S("O script recusou: ", "The script refused: ") + error, true);
                    break;
            }
        }

        private void Say(string text, bool bad)
        {
            _test.Text = text;
            _test.ForeColor = bad ? Theme.Bad : Theme.Muted;
            PerformLayout();
        }
    }
}
