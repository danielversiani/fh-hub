using System;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Measure
{
    /// <summary>
    /// The player's units, one choice for each kind of number, kept once for the whole app (the owner, 2026-12-21:
    /// "uma configuração central no app e todos os overlays se alimentam dessas informações [...] em vez de travar
    /// metrico/imperial como o jogo faz"). Every overlay, the speedometers of both kinds, the settings' previews and the
    /// OBS pages read this one choice. Part of settings.json since 2026-12-21; a file from before has none, and
    /// <see cref="FromSpeedometer"/> rebuilds what that player saw (the speedometer's km/h or mph and its power unit).
    /// The values are short ASCII words, so the file reads the same in any language.
    /// </summary>
    [DataContract]
    public sealed class UnitChoice
    {
        /// <summary>"kmh" or "mph".</summary>
        [DataMember(Order = 1)] public string speed = Kmh;

        /// <summary>"km" (kilometres and metres) or "mi" (miles and feet): the races' lengths, the HUD's distances, the radar's.</summary>
        [DataMember(Order = 2)] public string distance = Km;

        /// <summary>"c" or "f": the tyres' temperatures.</summary>
        [DataMember(Order = 3)] public string temperature = Celsius;

        /// <summary>"bar", "psi" or "kpa": the turbo's pressure.</summary>
        [DataMember(Order = 4)] public string boost = Bar;

        /// <summary>"cv", "hp" or "kw" (the speedometer's power choice of before, same words).</summary>
        [DataMember(Order = 5)] public string power = Cv;

        /// <summary>"nm", "lbft" or "kgfm": the engine curve's torque.</summary>
        [DataMember(Order = 6)] public string torque = Nm;

        public const string Kmh = "kmh", Mph = "mph";
        public const string Km = "km", Mi = "mi";
        public const string Celsius = "c", Fahrenheit = "f";
        public const string Bar = "bar", Psi = "psi", Kpa = "kpa";
        public const string Cv = "cv", Hp = "hp", Kw = "kw";
        public const string Nm = "nm", LbFt = "lbft", KgfM = "kgfm";

        /// <summary>The choices each kind has, in the order the settings show them (the first is the default).</summary>
        public static readonly string[] Speeds = { Kmh, Mph };
        public static readonly string[] Distances = { Km, Mi };
        public static readonly string[] Temperatures = { Celsius, Fahrenheit };
        public static readonly string[] Boosts = { Bar, Psi, Kpa };
        public static readonly string[] Powers = { Cv, Hp, Kw };
        public static readonly string[] Torques = { Nm, LbFt, KgfM };

        /// <summary>Speeds in miles an hour.</summary>
        public bool InMph => speed == Mph;

        /// <summary>Distances in miles and feet.</summary>
        public bool InMiles => distance == Mi;

        /// <summary>
        /// What a player who chose before this setting existed saw (sugestão do agente): the speed and the power as the
        /// speedometer had them, the distances in miles and the boost in psi with mph (they followed it), the tyres in °C and
        /// the torque in N·m (they were fixed). A new player gets <c>new UnitChoice()</c>: km/h, km, °C, bar, cv, N·m.
        /// </summary>
        public static UnitChoice FromSpeedometer(string? speedUnit, string? powerUnit)
        {
            var mph = speedUnit == Mph;
            return new UnitChoice
            {
                speed = mph ? Mph : Kmh,
                distance = mph ? Mi : Km,
                temperature = Celsius,
                boost = mph ? Psi : Bar,
                power = Pick(powerUnit, Powers),
            }.Normalised();
        }

        /// <summary>Every kind in its imperial unit (the settings' "Tudo imperial"): mph, mi, °F, psi, hp, lb·ft.</summary>
        public static UnitChoice Imperial() => new UnitChoice { speed = Mph, distance = Mi, temperature = Fahrenheit, boost = Psi, power = Hp, torque = LbFt };

        /// <summary>A copy with every value one of its kind's choices (the first one for a value it does not know).</summary>
        public UnitChoice Normalised() => new UnitChoice
        {
            speed = Pick(speed, Speeds),
            distance = Pick(distance, Distances),
            temperature = Pick(temperature, Temperatures),
            boost = Pick(boost, Boosts),
            power = Pick(power, Powers),
            torque = Pick(torque, Torques),
        };

        public UnitChoice Copy() => (UnitChoice)MemberwiseClone();

        /// <summary>The six choices in one short text, for the kept pictures' keys: another unit is another picture.</summary>
        public string Key => string.Join(",", speed, distance, temperature, boost, power, torque);

        /// <summary>Sets one kind's choice by its name ("speed", "distance", ...); false for a name or value it does not know.</summary>
        public bool Set(string kind, string value)
        {
            switch (kind)
            {
                case "speed": return Put(ref speed, value, Speeds);
                case "distance": return Put(ref distance, value, Distances);
                case "temperature": return Put(ref temperature, value, Temperatures);
                case "boost": return Put(ref boost, value, Boosts);
                case "power": return Put(ref power, value, Powers);
                case "torque": return Put(ref torque, value, Torques);
                default: return false;
            }
        }

        /// <summary>One kind's choice by its name, or "" for a name it does not know.</summary>
        public string Get(string kind)
        {
            switch (kind)
            {
                case "speed": return speed;
                case "distance": return distance;
                case "temperature": return temperature;
                case "boost": return boost;
                case "power": return power;
                case "torque": return torque;
                default: return "";
            }
        }

        /// <summary>The kinds, in the order the settings show them.</summary>
        public static readonly string[] Kinds = { "speed", "distance", "temperature", "boost", "power", "torque" };

        /// <summary>The choices of one kind, by its name (none for a name it does not know).</summary>
        public static string[] ChoicesOf(string kind)
        {
            switch (kind)
            {
                case "speed": return Speeds;
                case "distance": return Distances;
                case "temperature": return Temperatures;
                case "boost": return Boosts;
                case "power": return Powers;
                case "torque": return Torques;
                default: return new string[0];
            }
        }

        private static bool Put(ref string field, string value, string[] choices)
        {
            if (Array.IndexOf(choices, value) < 0) return false;
            field = value;
            return true;
        }

        private static string Pick(string? value, string[] choices) => value != null && Array.IndexOf(choices, value) >= 0 ? value : choices[0];

        /// <summary>The reader does not run the initialisers above: a file with only some of the six keeps the defaults for the rest.</summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            speed = Kmh;
            distance = Km;
            temperature = Celsius;
            boost = Bar;
            power = Cv;
            torque = Nm;
        }
    }
}
