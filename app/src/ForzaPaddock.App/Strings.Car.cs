using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the car, the tunes and the notes as cards (2026-12-19). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> CarTexts = new Dictionary<string, string[]>
        {
            // The car's pill: what is known of the car.
            ["carcard.read"] = new[] { "Lido da tela", "Read on screen" },
            ["carcard.confirmed"] = new[] { "Confirmado", "Confirmed" },
            ["carcard.guess"] = new[] { "A confirmar", "To confirm" },
            ["carcard.unnamed"] = new[] { "Ainda sem nome", "No name yet" },
            ["carcard.noCar"] = new[] { "Nenhum carro ainda", "No car yet" },
            ["carcard.tune"] = new[] { "Tune", "Tune" },
            // The tunes' table.
            ["carcard.dataToday"] = new[] { "Atualizado hoje", "Updated today" },
            ["carcard.dataOf"] = new[] { "Dados de {0}", "Data from {0}" },
            ["carcard.noData"] = new[] { "Sem dados", "No data" },
            ["carcard.unknown"] = new[] { "Não reconhecido", "Not recognised" },
            ["carcard.head.tune"] = new[] { "Tune \u00b7 tunador", "Tune \u00b7 tuner" },
            ["carcard.head.code"] = new[] { "Código", "Code" },
            ["carcard.head.class"] = new[] { "Classe", "Class" },
            ["carcard.head.surface"] = new[] { "Piso", "Surface" },
            ["carcard.surface.road"] = new[] { "Asfalto", "Road" },
            ["carcard.surface.dirt"] = new[] { "Terra", "Dirt" },
            ["carcard.surface.cross-country"] = new[] { "Cross-country", "Cross-country" },
            ["carcard.pick"] = new[] { "Recomendado", "Our pick" },
            ["carcard.onScreen"] = new[] { "Na tela", "On screen" },
            ["carcard.onCar"] = new[] { "No carro", "On the car" },
            ["carcard.listed"] = new[] { "Esta tune está no Forza Paddock", "This tune is on Forza Paddock" },
            ["carcard.count.one"] = new[] { "1 tune", "1 tune" },
            ["carcard.count.all"] = new[] { "{0} tunes", "{0} tunes" },
            ["carcard.count.some"] = new[] { "{0} de {1} tunes", "{0} of {1} tunes" },
            ["carcard.rest"] = new[] { "o resto no site", "the rest on the site" },
            ["carcard.where"] = new[] { "Nos menus de carros e de tunes", "In the car and tune menus" },
            // The notes.
            ["carcard.inPaddock"] = new[] { "No Forza Paddock", "On Forza Paddock" },
            ["carcard.likely"] = new[] { "Provável", "Likely" },
            ["carcard.notes.car"] = new[] { "Sobre o carro", "About the car" },
            ["carcard.notes.tune"] = new[] { "Nesta tune", "On this tune" },
        };
    }
}
