using System;
using System.Globalization;

namespace ForzaPaddock.Core.Measure
{
    /// <summary>
    /// Numbers in the player's units (<see cref="UnitChoice"/>), the one place for the conversions and the unit's names
    /// (2026-12-21, sugestão do agente), in the style of Delta.DeltaText: the culture gives the decimal sign (the app passes
    /// its language's, <c>T.Culture</c>, so Portuguese reads "2,4 km"), none = invariant. The game sends metres, metres a
    /// second, psi, watts, N·m; the tyres come here in °C (Telemetry.Packet turns the game's °F once).
    /// </summary>
    public static class UnitText
    {
        public const float MetresPerMile = 1609.344f;
        public const float MetresPerFoot = 0.3048f;
        public const float BarPerPsi = 0.0689475729f;
        public const float KpaPerPsi = 6.89475729f;
        public const float LbFtPerNm = 0.737562149f;
        public const float KgfMPerNm = 0.101971621f;

        private static IFormatProvider Of(IFormatProvider? culture) => culture ?? CultureInfo.InvariantCulture;

        // ---- Speed ----

        /// <summary>A speed (m/s) in the chosen unit.</summary>
        public static float Speed(float metresPerSecond, string unit) => metresPerSecond * (unit == UnitChoice.Mph ? 2.2369363f : 3.6f);

        /// <summary>"km/h" or "mph".</summary>
        public static string SpeedLabel(string unit) => unit == UnitChoice.Mph ? "mph" : "km/h";

        // ---- Distance ----

        /// <summary>A race's length (km) in the chosen unit: kilometres, or miles.</summary>
        public static float Long(float km, string unit) => unit == UnitChoice.Mi ? km * 1000f / MetresPerMile : km;

        /// <summary>"km" or "mi".</summary>
        public static string LongLabel(string unit) => unit == UnitChoice.Mi ? "mi" : "km";

        /// <summary>"m" or "ft".</summary>
        public static string ShortLabel(string unit) => unit == UnitChoice.Mi ? "ft" : "m";

        /// <summary>
        /// A distance on the way, as the HUD writes it: "2.4 km" from 995 m, else "850 m" to the nearest 10; with miles
        /// "1.5 mi" from about 0.1 mi, else "900 ft" to the nearest 10.
        /// </summary>
        public static string Distance(float metres, string unit, IFormatProvider? culture = null)
        {
            var c = Of(culture);
            metres = float.IsNaN(metres) ? 0f : Math.Max(0f, metres);
            if (unit == UnitChoice.Mi)
            {
                var miles = metres / MetresPerMile;
                if (miles >= 0.095f) return miles.ToString("0.0", c) + " mi";
                return (Math.Round(metres / MetresPerFoot / 10.0) * 10.0).ToString("0", c) + " ft";
            }
            if (metres >= 995f) return (metres / 1000f).ToString("0.0", c) + " km";
            return (Math.Round(metres / 10.0) * 10.0).ToString("0", c) + " m";
        }

        /// <summary>A short distance in whole metres or feet: "12 m", "39 ft" (the radar's).</summary>
        public static string Near(float metres, string unit, IFormatProvider? culture = null) =>
            unit == UnitChoice.Mi ? (metres / MetresPerFoot).ToString("0", Of(culture)) + " ft" : metres.ToString("0", Of(culture)) + " m";

        /// <summary>A distance setting kept in metres, as its option reads: "50 m", or about the same in feet to the nearest 10.</summary>
        public static string Setting(float metres, string unit, IFormatProvider? culture = null) =>
            unit == UnitChoice.Mi ? (Math.Round(metres / MetresPerFoot / 10.0) * 10.0).ToString("0", Of(culture)) + " ft" : metres.ToString("0", Of(culture)) + " m";

        // ---- Temperature ----

        /// <summary>A temperature (°C) in the chosen unit.</summary>
        public static float Temperature(float celsius, string unit) => unit == UnitChoice.Fahrenheit ? celsius * 1.8f + 32f : celsius;

        /// <summary>A temperature (°C) in whole degrees of the chosen unit, without the sign: "85", "185".</summary>
        public static string Degrees(float celsius, string unit) =>
            ((int)Math.Round(Temperature(celsius, unit), MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

        /// <summary>"°C" or "°F".</summary>
        public static string TemperatureLabel(string unit) => unit == UnitChoice.Fahrenheit ? "°F" : "°C";

        // ---- Boost ----

        /// <summary>A boost (psi, as the game sends it) in the chosen unit.</summary>
        public static float Boost(float psi, string unit) => unit == UnitChoice.Psi ? psi : unit == UnitChoice.Kpa ? psi * KpaPerPsi : psi * BarPerPsi;

        /// <summary>How many psi one of the chosen unit is (1 for psi).</summary>
        public static float BoostFactor(string unit) => Boost(1f, unit);

        /// <summary>"bar", "psi" or "kPa".</summary>
        public static string BoostLabel(string unit) => unit == UnitChoice.Psi ? "psi" : unit == UnitChoice.Kpa ? "kPa" : "bar";

        /// <summary>The decimals a boost shows: one in bar and psi, none in kPa (its numbers are a hundred times bar's).</summary>
        public static int BoostDecimals(string unit) => unit == UnitChoice.Kpa ? 0 : 1;

        /// <summary>A boost (psi) as a number of the chosen unit, never under zero: "1,2" bar, "17,4" psi, "120" kPa.</summary>
        public static string BoostNumber(float psi, string unit, IFormatProvider? culture = null) =>
            float.IsNaN(psi) ? "–" : Math.Max(0f, Boost(psi, unit)).ToString("F" + BoostDecimals(unit), Of(culture));

        // ---- Power ----

        /// <summary>A power (W) in the chosen unit: "hp" (mechanical), "cv" (metric) or "kw".</summary>
        public static float Power(float watts, string unit) => Speedo.SpeedoMath.PowerIn(watts, unit);

        // ---- Torque ----

        /// <summary>A torque (N·m) in the chosen unit.</summary>
        public static float Torque(float newtonMetres, string unit) =>
            unit == UnitChoice.LbFt ? newtonMetres * LbFtPerNm : unit == UnitChoice.KgfM ? newtonMetres * KgfMPerNm : newtonMetres;

        /// <summary>"N·m", "lb·ft" or "kgf·m".</summary>
        public static string TorqueLabel(string unit) => unit == UnitChoice.LbFt ? "lb·ft" : unit == UnitChoice.KgfM ? "kgf·m" : "N·m";

        /// <summary>A torque (N·m) as its number: whole N·m and lb·ft, one decimal in kgf·m ("52,9").</summary>
        public static string TorqueNumber(float newtonMetres, string unit, IFormatProvider? culture = null) =>
            Torque(newtonMetres, unit).ToString(unit == UnitChoice.KgfM ? "N1" : "N0", Of(culture));
    }
}
