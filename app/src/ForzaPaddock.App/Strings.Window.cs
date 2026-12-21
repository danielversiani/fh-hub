using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the app's window as cards (2026-12-19). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> WindowTexts = new Dictionary<string, string[]>
        {
            // The header and the footer (the demo's own lines).
            ["window.brand"] = new[] { "FORZA PADDOCK", "FORZA PADDOCK" },
            ["window.badge"] = new[] { "APP", "APP" },
            ["window.badge.beta"] = new[] { "APP · BETA", "APP · BETA" },
            ["window.footer.game"] = new[] { "FORZA HORIZON 6 DATA OUT", "FORZA HORIZON 6 DATA OUT" },
            ["window.footer.fan"] = new[] { "PROJETO DE FÃS · SEM AFILIAÇÃO", "FAN PROJECT · NOT AFFILIATED" },

            // The boxes' look in one click (Home and Overlays › Layout).
            ["boxlook"] = new[] { "Estilo das caixas", "Overlay style" },
            ["boxlook.short"] = new[] { "Estilo", "Style" },
            ["boxlook.Classic"] = new[] { "Clássico", "Classic" },
            ["boxlook.Cards"] = new[] { "Cartões", "Cards" },
            ["boxlook.help"] = new[] { "Um clique muda o visual de todas as caixas, na tela e no OBS. Cartões: cartão preto arredondado, com rótulo numerado e medidores em bolinhas. Clássico: caixa grafite, como sempre foi. Vale na hora e dá para voltar quando quiser: as cores, a borda e a fonte que você escolheu continuam guardadas. O velocímetro tem os próprios desenhos, na aba dele. Ficam como estão as caixas com estilo próprio, as do HUD no visual Legacy e a barra de delta com um modelo escolhido por você; \"Igualar todas\", no Layout, traz todas junto.", "One click changes the look of every overlay, on screen and in OBS. Cards: a rounded black card with a numbered label and dotted gauges. Classic: the graphite box, as it has always been. It applies at once and you can go back any time: the colours, border and font you chose are kept. The speedometer has its own designs, in its tab. Overlays with a style of their own, the HUD ones in the Legacy look and a delta bar whose model you picked stay as they are; \"Match them all\", in Layout, brings them all along." },
            ["boxlook.others.classic"] = new[] { "Fora dos Cartões, por escolha própria: {0}.", "Not Cards, by their own setting: {0}." },
            ["boxlook.others.cards"] = new[] { "Seguem em Cartões, por escolha própria: {0}.", "Still Cards, by their own setting: {0}." },
            ["boxlook.more"] = new[] { "{0} e mais {1}", "{0} and {1} more" },
            ["boxlook.follow"] = new[] { "Igualar todas", "Match them all" },

            // Overlays › Layout.
            ["layout.now"] = new[] { "Agora", "Now" },
            ["layout.now.label"] = new[] { "Caixas neste preset", "Overlays in this preset" },
            ["obs.state.off"] = new[] { "Desligado", "Off" },
            ["obs.state.on"] = new[] { "Funcionando", "Running" },
            ["obs.state.error"] = new[] { "Com erro", "Error" },
            ["obs.state.sending"] = new[] { "{0} caixas no OBS", "{0} overlays in OBS" },
            ["obs.state.sending.one"] = new[] { "1 caixa no OBS", "1 overlay in OBS" },

            // Settings › Appearance.
            ["about.thirdparty.cardfonts"] = new[] { "SIL Open Font License 1.1. As letras da janela e das caixas em Cartões.", "SIL Open Font License 1.1. The fonts of the window and of the overlays in Cards." },
            ["layout.style.title"] = new[] { "O visual de todas", "The look of them all" },
            ["layout.style.eyebrow"] = new[] { "Padrão das caixas", "Overlay default" },
            ["layout.style.description"] = new[] { "O padrão das caixas: o estilo, o fundo (com cor sólida ou gradiente) e o texto (com fonte, cor e sombra). Cada caixa pode ter o seu na própria aba, e a barra de delta e o velocímetro têm ainda o design deles. A opacidade do fundo fica na página de cada overlay. Sem caixa ou com uma caixa clara, os textos ganham uma sombra para ler sobre o jogo.", "The overlays' default: the style, the background (solid colour or gradient) and the text (font, colour and shadow). Each overlay can have its own in its tab, and the delta bar and the speedometer also have their own design. The background's opacity is on each overlay's page. With no box or a light one, the texts get a shadow so they read over the game." },
            ["style.own.follow"] = new[] { "Cada item segue o padrão (na aba Layout, em \"O visual de todas\") até você escolher outro aqui.", "Each item follows the default (in the Layout tab, under \"The look of them all\") until you choose another one here." },
            ["style.own.follow.picture"] = new[] { "O fundo segue o padrão (na aba Layout, em \"O visual de todas\") até você escolher outro aqui.", "The background follows the default (in the Layout tab, under \"The look of them all\") until you choose another one here." },
            ["look.inUse"] = new[] { "Em uso", "In use" },
            ["look.ground"] = new[] { "Fundo da janela", "Window background" },
            ["look.ground.description"] = new[] { "Os cartões ficam pretos em qualquer fundo.", "The cards stay black on any background." },
            ["look.ground.pick"] = new[] { "Carvão, grafite, preto ou areia", "Charcoal, graphite, black or sand" },
            ["look.ground.warm"] = new[] { "Carvão", "Charcoal" },
            ["look.ground.graphite"] = new[] { "Grafite", "Graphite" },
            ["look.ground.black"] = new[] { "Preto (OLED)", "Black (OLED)" },
            ["look.ground.sand"] = new[] { "Areia", "Sand" },
            ["look.ground.help"] = new[] { "Carvão é o padrão. Grafite é o fundo de antes, o do site. Preto puro fica melhor em telas OLED e em sala escura. Areia é o fundo claro. A janela muda na hora; as caixas sobre o jogo não mudam.", "Charcoal is the default. Graphite is the one from before, the site's. Pure black is better on OLED screens and in a dark room. Sand is the light one. The window changes at once; the overlays over the game do not change." },
            ["look.cb.card"] = new[] { "Paleta para daltonismo", "Colour-blind palette" },
            ["look.cb.short"] = new[] { "Troca as cores com significado nos overlays pela paleta de Okabe e Ito, feita para quem confunde vermelho e verde. Dá para voltar às cores padrão.", "Swaps the meaning colours on the overlays for Okabe and Ito's palette, made for people who confuse red and green. You can go back to the default colours." },
            ["look.cb.bad.short"] = new[] { "Ruim", "Bad" },
            ["look.cb.each"] = new[] { "Cada cor", "Each colour" },
            ["look.dots.card"] = new[] { "Pontos e efeitos", "Dots and effects" },
            ["look.dots.description"] = new[] { "Os números grandes e as barras da janela são feitos de pontos. Quem preferir usa o traço contínuo.", "The window's big numbers and bars are made of dots. If you prefer, use solid ones." },
            ["look.dots"] = new[] { "Estilo dos números", "Number style" },
            ["look.dots.on"] = new[] { "Pontos", "Dots" },
            ["look.dots.off"] = new[] { "Contínuo", "Solid" },
            ["look.dots.help"] = new[] { "Vale para os números grandes, os progressos e os controles deslizantes da janela do app. As caixas sobre o jogo têm o próprio estilo, em Overlays › Layout.", "For the big numbers, the progress bars and the sliders of the app's window. The overlays over the game have their own style, in Overlays › Layout." },
            ["look.corners.help"] = new[] { "Deixa os cartões, os campos e as listas ainda mais arredondados.", "Makes the cards, fields and lists even rounder." },
            ["look.shade"] = new[] { "Sombra dos cartões", "Card shadows" },
            ["look.shade.help"] = new[] { "Uma sombra suave embaixo de cada cartão, que o separa do fundo. Desligada, tudo fica plano.", "A soft shadow under each card that sets it apart from the background. Off, everything is flat." },

            // Home.
            ["home.steps.dataOut.short"] = new[] { "Data Out", "Data Out" },
            ["home.steps.overlays.short"] = new[] { "Caixas ligadas", "Overlays on" },
            ["home.steps.edit.short"] = new[] { "Posições ajustadas", "Positions set" },
            ["home.steps.progress"] = new[] { "Progresso", "Progress" },
            ["home.overlays.on"] = new[] { "Ligadas", "On" },
            ["home.overlays.off"] = new[] { "Desligadas", "Off" },
            ["home.overlays.edit"] = new[] { "Editando", "Editing" },
            ["home.overlays.preset"] = new[] { "Preset {0}", "Preset {0}" },
            ["training.records.kind"] = new[] { "Tipo de recorde", "Kind of record" },
            ["home.lap.gap"] = new[] { "Vs. melhor anterior", "Vs. previous best" },
            ["home.lap.sector.best"] = new[] { "melhor", "best" },
            ["home.connection.label"] = new[] { "Porta da telemetria oficial do jogo, só deste PC.", "The port of the game's official telemetry, from this PC only." },
            ["home.connection.rate"] = new[] { "Pacotes por segundo", "Packets per second" },
            ["home.connection.live"] = new[] { "Recebendo", "Receiving" },
            ["home.connection.idle"] = new[] { "Aguardando", "Waiting" },
            ["home.car"] = new[] { "Carro reconhecido", "Car recognized" },
            ["home.car.tune"] = new[] { "Tune no carro", "Tune on the car" },
            ["home.car.tunes"] = new[] { "Tunes no site", "Tunes on the site" },
            ["home.car.meta"] = new[] { "{0} Meta", "{0} Meta" },
            ["home.car.meta.one"] = new[] { "1 Meta", "1 Meta" },
            ["home.car.best"] = new[] { "Melhor com ele", "Best lap with it" },
            ["home.car.sheet"] = new[] { "Planilha", "Sheet" },
            ["home.car.open"] = new[] { "Ver o carro", "See the car" },
            ["home.car.source.screen"] = new[] { "Lido da tela", "Read from the screen" },
            ["home.car.source.pick"] = new[] { "Lido da tela", "Read from the screen" },
            ["home.car.source.card"] = new[] { "Lido da tela, a confirmar", "Read from the screen, to confirm" },
            ["home.car.source.drive"] = new[] { "Aprendido ao dirigir", "Learned when driving" },
            ["home.car.source.manual"] = new[] { "Escolhido por você", "Chosen by you" },
            ["home.car.source.save"] = new[] { "Palpite pela tune", "Guess from the tune" },
            ["home.car.source.legacy"] = new[] { "A confirmar", "To be confirmed" },
            ["home.car.source.none"] = new[] { "Ainda sem nome ligado", "Not linked to a name yet" },

            ["look.accent.ember"] = new[] { "Laranja vivo", "Bright orange" },
        };
    }
}
