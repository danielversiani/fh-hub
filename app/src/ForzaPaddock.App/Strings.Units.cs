using System.Collections.Generic;

namespace ForzaPaddock.App
{
    /// <summary>Texts of the app's units (Ajustes › Geral › Unidades, 2026-12-21). Same form as Strings.cs: key, then { pt-BR, en }.</summary>
    internal static partial class T
    {
        private static readonly Dictionary<string, string[]> UnitTexts = new Dictionary<string, string[]>
        {
            ["units.eyebrow"] = new[] { "Unidades", "Units" },
            ["units.title"] = new[] { "Unidades de medida", "Units of measure" },
            ["units.description"] = new[] { "Uma escolha para o app todo: os overlays, os velocímetros, as prévias e as páginas do OBS usam estas unidades. Misture como quiser, não precisa ser tudo métrico ou tudo imperial.", "One choice for the whole app: the overlays, the speedometers, the previews and the OBS pages use these units. Mix them as you like; it does not have to be all metric or all imperial." },
            ["units.speed"] = new[] { "Velocidade", "Speed" },
            ["units.speed.help"] = new[] { "A velocidade nos velocímetros, nos pedais e no escorregamento (a velocidade perdida).", "The speed on the speedometers, the pedals and the slip overlay (the speed lost)." },
            ["units.distance"] = new[] { "Distância", "Distance" },
            ["units.distance.help"] = new[] { "O tamanho das corridas, o que falta até a chegada no HUD e as distâncias do radar do fantasma: quilômetros e metros, ou milhas e pés.", "The races' lengths, the distance left in the HUD and the ghost radar's distances: kilometres and metres, or miles and feet." },
            ["units.temperature"] = new[] { "Temperatura", "Temperature" },
            ["units.temperature.help"] = new[] { "A temperatura dos pneus, com a janela ideal na legenda. As cores não mudam: frio abaixo de 60 °C (140 °F), quente a partir de 105 °C (221 °F).", "The tyres' temperature, with the ideal window in the legend. The colours do not change: cold under 60 °C (140 °F), hot from 105 °C (221 °F)." },
            ["units.boost"] = new[] { "Pressão do turbo", "Boost pressure" },
            ["units.boost.help"] = new[] { "O turbo nos velocímetros. Em kPa sem casas decimais (1 bar = 100 kPa = 14,5 psi).", "The boost on the speedometers. In kPa without decimals (1 bar = 100 kPa = 14.5 psi)." },
            ["units.power"] = new[] { "Potência", "Power" },
            ["units.power.help"] = new[] { "A potência nos velocímetros e na curva do motor: cv (cavalo-vapor), hp (cavalo mecânico, 1,4% maior que o cv) ou kW.", "The power on the speedometers and the engine curve: PS (metric horsepower), hp (mechanical, 1.4% more than a PS) or kW." },
            ["units.torque"] = new[] { "Torque", "Torque" },
            ["units.torque.help"] = new[] { "O torque da curva do motor, na aba Velocímetro.", "The torque of the engine curve, in the Speedometer tab." },
            ["units.km"] = new[] { "km e m", "km and m" },
            ["units.mi"] = new[] { "mi e ft", "mi and ft" },
            ["units.metric"] = new[] { "Tudo métrico", "All metric" },
            ["units.imperial"] = new[] { "Tudo imperial", "All imperial" },
            ["units.speedo.moved"] = new[] { "As unidades (velocidade, potência, turbo) ficam em Ajustes › Geral › Unidades e valem para todos os overlays.", "The units (speed, power, boost) are in Settings › General › Units and apply to every overlay." },
            ["units.open"] = new[] { "Abrir Unidades", "Open Units" },
        };
    }
}
