using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the delta bar's card look and of its sectors (2026-12-19). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> DeltaTexts = new Dictionary<string, string[]>
        {
            ["deltabar.model.Card"] = new[] { "Cartão", "Card" },
            ["deltabar.model.CardWide"] = new[] { "Cartão largo com setores", "Wide card with sectors" },
            ["deltabar.model.cards.help"] = new[] { "Cartão: a diferença grande em pontos, sobre uma régua de pontos que acende do centro. Cartão largo: o mesmo numa faixa, com o ganho ou a perda em cada setor (S1, S2 e S3); os três da volta que acabou ficam por alguns segundos na volta seguinte. Os cartões mostram uma referência (a de cima ou, sem ela, a melhor da sessão) ou as duas, com \"Cartões com duas referências\" ligado. Enquanto você não escolher um modelo aqui, a barra vira Cartão sozinha quando o estilo das caixas é Cartões, com as suas cores, e volta ao modelo dela no Clássico.", "Card: the gap big in dots, over a ruler of dots that lights from the centre. Wide card: the same in one strip, with the time won or lost in each sector (S1, S2 and S3); the three of the lap just finished stay for a few seconds of the next one. The cards show one reference (the upper one or, without it, the session best), or both with \"Cards with two references\" on. Until you pick a model here, the bar turns into the Card by itself while the overlays' style is Cards, in your colours, and goes back to its own model in Classic." },
            // One name per reference everywhere (2026-12-21 sweep, T12, sugestão do agente): delta.ref.* in menus, titles and
            // labels, delta.tag.* beside a delta number; the cards' "vs." names say the same.
            ["delta.ref.Session"] = new[] { "Melhor da sessão", "Session best" },
            ["delta.ref.CarBest"] = new[] { "Seu melhor com este carro", "Your best with this car" },
            ["delta.ref.AnyCar"] = new[] { "Seu melhor na classe", "Your best in class" },
            ["delta.ref.Previous"] = new[] { "Volta anterior", "Previous lap" },
            ["delta.ref.Imported"] = new[] { "Volta importada", "Imported lap" },
            ["delta.tag.Session"] = new[] { "vs. sessão", "vs. session" },
            ["delta.tag.CarBest"] = new[] { "vs. seu melhor", "vs. your best" },
            ["delta.tag.AnyCar"] = new[] { "vs. classe", "vs. class" },
            ["delta.tag.Previous"] = new[] { "vs. anterior", "vs. previous" },
            ["delta.tag.Imported"] = new[] { "vs. importada", "vs. imported" },
            ["deltabar.vs.CarBest"] = new[] { "vs. seu melhor com este carro", "vs. your best with this car" },
            ["deltabar.vs.CarBestRun"] = new[] { "vs. seu melhor com este carro", "vs. your best with this car" },
            ["deltabar.vs.AnyCar"] = new[] { "vs. seu melhor na classe", "vs. your best in class" },
            ["deltabar.vs.AnyCarRun"] = new[] { "vs. seu melhor na classe", "vs. your best in class" },
            ["deltabar.vs.Previous"] = new[] { "vs. volta anterior", "vs. previous lap" },
            ["deltabar.vs.PreviousRun"] = new[] { "vs. tentativa anterior", "vs. previous run" },
            ["deltabar.vs.Imported"] = new[] { "vs. volta importada", "vs. imported lap" },
            ["deltabar.vs.ImportedRun"] = new[] { "vs. volta importada", "vs. imported lap" },
            ["deltabar.vs.ImportedBy"] = new[] { "vs. {0}", "vs. {0}" },
            ["deltabar.vs.Session"] = new[] { "vs. melhor da sessão", "vs. session best" },
            ["deltabar.vs.SessionRun"] = new[] { "vs. melhor da sessão", "vs. session best" },
            ["deltabar.vs.none"] = new[] { "ainda sem volta", "no lap yet" },
            ["deltabar.cardTwoRefs"] = new[] { "Cartões com duas referências", "Cards with two references" },
            ["deltabar.cardTwoRefs.help"] = new[] { "Nos cartões, mostra também a melhor da sessão, numa linha mais fina embaixo da referência de cima, com a régua de pontos alinhada à de cima, como os modelos antigos fazem. O cartão fica mais alto; a largura não muda. Com \"Nenhuma\" na referência de cima, o cartão já mostra a sessão.", "On the cards, also shows the session best, in a slimmer row under the upper reference, its ruler of dots lined up with the upper one, as the older models do. The card gets taller; its width stays. With \"None\" as the upper reference, the card already shows the session." },
            ["deltabar.typeface.help"] = new[] { "A fonte dos números e dos nomes da barra, na mesma lista das outras caixas. \"Fonte do app\" é a Bahnschrift de sempre. A Doto escreve os números em pontos quando estão grandes o bastante; os nomes continuam na Bahnschrift, para dar para ler. Em qualquer fonte as letras ficam da mesma altura, e um nome que não couber é cortado com reticências. Os cartões usam as fontes deles.", "The font of the bar's numbers and names, from the same list as the other overlays. \"App font\" is the usual Bahnschrift. Doto writes the numbers in dots when they are big enough; the names stay in Bahnschrift, so they can be read. In any font the letters keep the same height, and a name that does not fit is cut with an ellipsis. The cards use their own fonts." },
            ["deltabar.models.preview"] = new[] { "Modelos da barra de delta, em miniatura", "Delta bar models, in miniature" },
        };
    }
}
