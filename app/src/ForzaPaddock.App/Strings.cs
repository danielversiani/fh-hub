using System.Collections.Generic;
using System.Globalization;

namespace ForzaPaddock.App
{
    /// <summary>Interface texts in Portuguese and English, picked from the Windows language.</summary>
    internal static class T
    {
        public static readonly bool Portuguese =
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";

        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            // key: { pt-BR, en }
            ["app.subtitle"] = new[] { "Caixas sobre a tela do jogo", "Boxes over the game screen" },
            ["status.waiting"] = new[] { "Aguardando o Data Out na porta {0}", "Waiting for Data Out on port {0}" },
            ["status.receiving"] = new[] { "Recebendo telemetria ({0} pacotes/s)", "Receiving telemetry ({0} packets/s)" },
            ["status.menu"] = new[] { "Recebendo do jogo, fora do carro (menu ou pausa)", "Receiving from the game, out of the car (menu or pause)" },
            ["status.demo"] = new[] { "Teste sem o jogo: telemetria inventada", "Test without the game: made-up telemetry" },
            ["status.portBusy"] = new[] { "A porta {0} já está em uso por outro programa (SimHub? FH Companion?). Escolha outra ou feche o programa.", "Port {0} is already used by another program (SimHub? FH Companion?). Pick another or close that program." },
            ["status.car"] = new[] { "Carro {0} · {1} {2} · {3}", "Car {0} · {1} {2} · {3}" },
            ["group.telemetry"] = new[] { "Telemetria (Data Out)", "Telemetry (Data Out)" },
            ["label.listen"] = new[] { "Porta do Data Out", "Data Out port" },
            ["label.relay"] = new[] { "Repassar para a porta (0 = não)", "Forward to port (0 = off)" },
            ["button.apply"] = new[] { "Aplicar", "Apply" },
            ["help.dataOut"] = new[] {
                "No jogo: Configurações › HUD e jogabilidade › Data Out: Ligado, IP 127.0.0.1 e a porta acima. Para as caixas aparecerem por cima, o jogo precisa estar em \"janela sem bordas\". Se o SimHub já recebe o Data Out, use aqui a porta para onde ele repassa (por exemplo 5301); ou mande o jogo para o app e ponha a porta do SimHub em \"Repassar\".",
                "In the game: Settings › HUD and Gameplay › Data Out: On, IP 127.0.0.1 and the port above. For the boxes to show on top, the game must run in \"borderless window\". If SimHub already receives Data Out, use here the port it forwards to (for example 5301); or send the game to the app and put SimHub's port in \"Forward\"." },
            ["group.boxes"] = new[] { "Caixas", "Boxes" },
            ["label.preset"] = new[] { "Preset", "Preset" },
            ["button.load"] = new[] { "Carregar preset", "Load preset" },
            ["button.unload"] = new[] { "Descarregar", "Unload" },
            ["button.edit"] = new[] { "Editar caixas", "Edit boxes" },
            ["button.editDone"] = new[] { "Terminar edição", "Done editing" },
            ["button.save"] = new[] { "Salvar", "Save" },
            ["button.new"] = new[] { "Novo…", "New…" },
            ["button.delete"] = new[] { "Apagar", "Delete" },
            ["label.inPreset"] = new[] { "Caixas neste preset:", "Boxes in this preset:" },
            ["help.edit"] = new[] {
                "Arraste as caixas para onde quiser; puxe o canto de baixo à direita para mudar o tamanho. Depois clique em Salvar.",
                "Drag the boxes where you want them; pull the bottom-right corner to resize. Then click Save." },
            ["check.autostart"] = new[] { "Abrir com o Windows", "Start with Windows" },
            ["check.autoload"] = new[] { "Carregar o preset ao abrir", "Load the preset on start" },
            ["check.onlyGame"] = new[] { "Só mostrar com o jogo na frente", "Show only with the game in front" },
            ["button.demo"] = new[] { "Testar sem o jogo", "Test without the game" },
            ["button.analysis"] = new[] { "Análise 3D das voltas", "3D lap analysis" },
            ["analysis.title"] = new[] { "Forza Paddock · Análise 3D", "Forza Paddock · 3D analysis" },
            ["analysis.noRuntime"] = new[] {
                "A análise 3D usa o WebView2 da Microsoft, que não está neste Windows. Quer abrir a página para instalá-lo?",
                "The 3D analysis uses Microsoft's WebView2, which this Windows does not have. Open the page to install it?" },
            ["button.demoStop"] = new[] { "Parar o teste", "Stop the test" },
            ["link.folder"] = new[] { "Abrir a pasta dos dados do app", "Open the app's data folder" },
            ["prompt.newPreset"] = new[] { "Nome do novo preset:", "Name of the new preset:" },
            ["prompt.delete"] = new[] { "Apagar o preset \"{0}\"?", "Delete the preset \"{0}\"?" },
            ["preset.default"] = new[] { "Padrão", "Default" },
            ["tray.open"] = new[] { "Abrir", "Open" },
            ["tray.exit"] = new[] { "Sair", "Exit" },
            ["already.running"] = new[] { "O Forza Paddock já está aberto (veja perto do relógio).", "Forza Paddock is already open (look near the clock)." },
            ["ok"] = new[] { "OK", "OK" },
            ["cancel"] = new[] { "Cancelar", "Cancel" },

            // Box names and texts.
            ["box.Delta"] = new[] { "Delta da volta", "Lap delta" },
            ["box.Inputs"] = new[] { "Pedais e volante", "Pedals and steering" },
            ["box.Tyres"] = new[] { "Pneus", "Tyres" },
            ["box.Slip"] = new[] { "Escorregamento", "Slip" },
            ["box.Car"] = new[] { "Carro atual", "Current car" },
            ["delta.title"] = new[] { "DELTA", "DELTA" },
            ["delta.lap"] = new[] { "Volta {0}", "Lap {0}" },
            ["delta.run"] = new[] { "Corrida", "Run" },
            ["delta.ref"] = new[] { "Ref {0}", "Ref {0}" },
            ["delta.noRef"] = new[] { "sem referência ainda", "no reference yet" },
            ["delta.best"] = new[] { "Melhor volta!", "Best lap!" },
            ["inputs.title"] = new[] { "PEDAIS E VOLANTE", "PEDALS AND STEERING" },
            ["tyres.title"] = new[] { "PNEUS", "TYRES" },
            ["slip.spin"] = new[] { "PATINANDO", "WHEELSPIN" },
            ["slip.lock"] = new[] { "RODA TRAVANDO", "WHEEL LOCK" },
            ["slip.under"] = new[] { "SAINDO DE FRENTE", "UNDERSTEER" },
            ["slip.over"] = new[] { "SAINDO DE TRASEIRA", "OVERSTEER" },
            ["slip.ok"] = new[] { "ADERÊNCIA OK", "GRIP OK" },
            ["car.title"] = new[] { "CARRO", "CAR" },
            ["car.number"] = new[] { "Carro {0}", "Car {0}" },
            ["car.cylinders"] = new[] { "{0} cil.", "{0} cyl." },
            ["car.nameLater"] = new[] { "nome: na próxima etapa", "name: next stage" },
        };

        public static string Get(string key)
        {
            string[] pair;
            if (!Texts.TryGetValue(key, out pair)) return key;
            return Portuguese ? pair[0] : pair[1];
        }

        public static string Format(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Get(key), args);
    }
}
