using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the upcoming races as a card: the track and its conditions (2026-12-19). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> RacesTexts = new Dictionary<string, string[]>
        {
            ["boxopts.racesTrack"] = new[] { "Desenho da pista", "Track drawing" },
            ["boxopts.racesTrack.help"] = new[] { "O desenho de cada rota: o da sua própria volta, quando há uma, ou o do app. No visual de cartões, todas as rotas conhecidas têm desenho, em pontos; no clássico, só as que o app consegue ligar numa linha. Desligado, o espaço fica para os textos.", "Each route's drawing: your own lap's when there is one, or the app's. In the cards look every known route has one, in dots; in the classic look, only the ones the app can join into a line. Off, its room goes to the texts." },
            ["boxopts.racesConditions"] = new[] { "Condições da corrida", "Race conditions" },
            ["boxopts.racesConditions.help"] = new[] { "A estação, o clima e a hora de cada corrida, como a tela de inscrição diz. O que não foi lido não aparece. Conferido em telas do jogo em inglês; com o jogo em português, o app procura as palavras mais prováveis.", "Each race's season, weather and time of day, as the sign-up screen says. What was not read does not show. Checked on the game's screens in English; with the game in Portuguese, the app looks for the likeliest words." },
            ["races.card.read"] = new[] { "Lido da tela", "Read on screen" },
            ["races.card.over"] = new[] { "Encerrado", "Finished" },
            ["races.card.now"] = new[] { "Agora", "Now" },
            ["races.card.later"] = new[] { "Próxima", "Next" },
            ["races.card.done"] = new[] { "Feita", "Done" },
            ["races.card.missed"] = new[] { "Não corrida", "Not raced" },
            ["races.card.of"] = new[] { "{0} de {1}", "{0} of {1}" },
            ["races.card.best"] = new[] { "Seu melhor: {0}", "Your best: {0}" },
            ["races.card.noBest"] = new[] { "Sem volta sua com este carro", "No lap with this car yet" },
            ["races.card.noBestRun"] = new[] { "Sem tempo seu com este carro", "No run with this car yet" },
            ["races.card.tuneOn"] = new[] { "A tune {0} serve", "The tune {0} fits" },
            ["races.card.tuneShort"] = new[] { "{0} serve", "{0} fits" },
            ["races.card.tune"] = new[] { "Tune que serve: {0}", "Tune that fits: {0}" },
            ["races.surface.Asphalt"] = new[] { "Asfalto", "Asphalt" },
            ["races.surface.Dirt"] = new[] { "Terra", "Dirt" },
            ["races.surface.CrossCountry"] = new[] { "Cross-country", "Cross-country" },
            ["races.season.Spring"] = new[] { "Primavera", "Spring" },
            ["races.season.Summer"] = new[] { "Verão", "Summer" },
            ["races.season.Autumn"] = new[] { "Outono", "Autumn" },
            ["races.season.Winter"] = new[] { "Inverno", "Winter" },
            ["races.time.Sunrise"] = new[] { "Amanhecer", "Sunrise" },
            ["races.time.Morning"] = new[] { "Manhã", "Morning" },
            ["races.time.Midday"] = new[] { "Meio-dia", "Midday" },
            ["races.time.EarlyAfternoon"] = new[] { "Início da tarde", "Early afternoon" },
            ["races.time.Afternoon"] = new[] { "Tarde", "Afternoon" },
            ["races.time.LateAfternoon"] = new[] { "Fim de tarde", "Late afternoon" },
            ["races.time.Sunset"] = new[] { "Pôr do sol", "Sunset" },
            ["races.time.Evening"] = new[] { "Anoitecer", "Evening" },
            ["races.time.Night"] = new[] { "Noite", "Night" },
            ["races.weather.Clear"] = new[] { "Limpo", "Clear" },
            ["races.weather.PartlyCloudy"] = new[] { "Poucas nuvens", "Partly cloudy" },
            ["races.weather.Cloudy"] = new[] { "Nublado", "Cloudy" },
            ["races.weather.LightRain"] = new[] { "Chuva fraca", "Light rain" },
            ["races.weather.Rain"] = new[] { "Chuva", "Rain" },
            ["races.weather.HeavyRain"] = new[] { "Chuva forte", "Heavy rain" },
            ["races.weather.Storm"] = new[] { "Tempestade", "Storm" },
            ["races.weather.Fog"] = new[] { "Neblina", "Fog" },
            ["races.weather.Snow"] = new[] { "Neve", "Snow" },
            ["races.weather.Blizzard"] = new[] { "Nevasca", "Blizzard" },
        };
    }
}
