using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the race HUD's cards and of the one-strip HUD (2026-12-19). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> HudTexts = new Dictionary<string, string[]>
        {
            ["box.HudStrip"] = new[] { "HUD numa faixa", "One-strip HUD" },
            ["card.HudStrip"] = new[] { "HUD", "HUD" },
            ["boxinfo.HudStrip"] = new[] { "A volta, o tempo atual, o melhor e o delta lado a lado, numa faixa só. Aparece durante um evento. Os tempos seguem as casas decimais e a marcação de voltas da caixa Tempos. Opções na aba HUD.", "The lap, the time now, the best and the delta side by side, in one strip. Shows during an event. The times follow the Times overlay's decimals and lap flags. Options in the HUD tab." },
            ["boxpage.look.HudStrip"] = new[] { "A corrida inteira em uma linha, para quem prefere uma caixa só.", "The whole race in one line, for those who prefer a single overlay." },
            // The small labels of the laps card and of the strip.
            ["hud.left"] = new[] { "Faltam", "To go" },
            ["strip.lap"] = new[] { "Volta", "Lap" },
            ["strip.progress"] = new[] { "Progresso", "Progress" },
            ["strip.now"] = new[] { "Volta atual", "This lap" },
            ["boxopts.stripBest"] = new[] { "Melhor volta", "Best lap" },
            ["boxopts.stripBest.help"] = new[] { "A melhor volta deste evento. No sprint, que não tem voltas, entra no lugar dela o Alvo escolhido nas opções da caixa Tempos. Numa faixa estreita demais, saem primeiro a distância e o tempo de corrida, depois a melhor volta e por último o delta.", "This event's best lap. In a sprint, which has no laps, the Target chosen in the Times overlay's options takes its place. In a strip that is too narrow, the distance and the race time go first, then the best lap, and the delta last." },
            ["boxopts.stripDelta"] = new[] { "Delta", "Delta" },
            ["boxopts.stripDelta.help"] = new[] { "Quanto você está mais rápido (−) ou mais lento (+) neste ponto da pista: o mesmo número que a barra de delta mostra em destaque, com as cores e as casas decimais dela. Nos modelos clássicos da barra é a melhor da sessão; nos cartões, a referência de cima. Enquanto essa referência não tem volta aqui, vale a outra; sem nenhuma, aparece \"–\". Com espaço, o rótulo diz com qual volta compara (\"vs. sessão\").", "How much faster (−) or slower (+) you are at this point of the track: the same number the delta bar shows largest, with its colours and decimals. On the bar's classic models it is the session best; on the cards, the upper reference. While that reference has no lap here the other one is used; with none, it shows \"–\". With room, the label says which lap it compares with (\"vs. session\")." },
            ["boxopts.stripTotal"] = new[] { "Tempo de corrida", "Race time" },
            ["boxopts.stripTotal.help"] = new[] { "O tempo desde a largada, como o do jogo. No sprint não aparece, porque o tempo atual já é esse.", "The time since the start, like the game's. Not shown in a sprint, where the time now already is it." },
            ["boxopts.stripLeft"] = new[] { "Quanto falta", "Distance left" },
            ["boxopts.stripLeft.help"] = new[] { "A distância até a chegada. Precisa de uma volta sua (ou do sprint inteiro) gravada nesta rota e, num circuito, do total de voltas, que vem do overlay \"Próximas corridas\".", "The distance to the finish. It needs a lap of yours (or the whole sprint) stored on this route and, on a circuit, the lap count, which comes from the \"Upcoming races\" overlay." },
        };
    }
}
