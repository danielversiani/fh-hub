using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Speedo.Light
{
    /// <summary>One choice of a light speedometer: the piece in a field, or the value of an option.</summary>
    [DataContract]
    public sealed class LightPick
    {
        [DataMember(Order = 1)] public string key = "";
        [DataMember(Order = 2)] public string value = "";
    }

    /// <summary>How a light speedometer looks in one situation, as the player left it.</summary>
    [DataContract]
    public sealed class LightLook
    {
        /// <summary>The two colours, the red zone's and the numbers' (#RRGGBB); empty = the model's own.</summary>
        [DataMember(Order = 1)] public string c1 = "";
        [DataMember(Order = 2)] public string c2 = "";
        [DataMember(Order = 3)] public string hot = "";
        [DataMember(Order = 4)] public string ink = "";
        /// <summary>How much the light spreads: 0 to 1.8.</summary>
        [DataMember(Order = 5)] public float glow = 1f;
        /// <summary>The dark behind the light: 0 (light alone) to 1.4.</summary>
        [DataMember(Order = 6)] public float shade = 1f;
        [DataMember(Order = 7)] public float opacity = 1f;
        [DataMember(Order = 8)] public bool d3;
        /// <summary>In 3D, the layers sway with the g-force.</summary>
        [DataMember(Order = 9)] public bool sway = true;
        /// <summary>For the other side of the screen.</summary>
        [DataMember(Order = 10)] public bool mirror;
        /// <summary>The choices that are not the model's own, by key.</summary>
        [DataMember(Order = 11)] public List<LightPick> picks = new List<LightPick>();
        /// <summary>
        /// The ghost's marks (the owner, 2026-12-21: "Os novos velocímetros não comportam as informações do fantasma, é
        /// importante que tenham essa opção"): its revs on the scale, its gear and its speed, in its colour. On by default, as
        /// on the classic speedometers.
        /// </summary>
        [DataMember(Order = 12)] public bool ghost = true;
        /// <summary>The size of the small texts (units, names, the delta's field), 0.6 to 1.8 of the model's own.</summary>
        [DataMember(Order = 13)] public float text = 1f;
        /// <summary>
        /// The assist lights, each on its own as on the classic speedometers (the owner, 2026-12-21: "Nos velocímetros novos não
        /// tem também como escolher não aparecer as luzes de TCS, STAB, etc."). Off: the light is not drawn at all, lit or not.
        /// </summary>
        [DataMember(Order = 14)] public bool tc = true;
        [DataMember(Order = 15)] public bool abs = true;
        [DataMember(Order = 16)] public bool stab = true;

        public const float MinText = 0.6f, MaxText = 1.8f;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            c1 = c2 = hot = ink = "";
            glow = shade = opacity = text = 1f;
            sway = ghost = tc = abs = stab = true;
            picks = new List<LightPick>();
        }

        public string? Pick(string key)
        {
            foreach (var p in picks)
                if (p.key == key) return p.value;
            return null;
        }

        public void SetPick(string key, string? value)
        {
            picks.RemoveAll(p => p.key == key);
            if (value != null) picks.Add(new LightPick { key = key, value = value });
        }

        public LightLook Clone()
        {
            var copy = (LightLook)MemberwiseClone();
            copy.picks = new List<LightPick>();
            foreach (var p in picks) copy.picks.Add(new LightPick { key = p.key, value = p.value });
            return copy;
        }

        /// <summary>Brings every value into its range (a file may be written by hand).</summary>
        public void Clean()
        {
            c1 = Colour(c1);
            c2 = Colour(c2);
            hot = Colour(hot);
            ink = Colour(ink);
            glow = Clamp(glow, 0f, 1.8f, 1f);
            shade = Clamp(shade, 0f, 1.4f, 1f);
            opacity = Clamp(opacity, 0.3f, 1f, 1f);
            text = (float)Math.Round(Clamp(text, MinText, MaxText, 1f) * 20f) / 20f;
            picks ??= new List<LightPick>();
            picks.RemoveAll(p => p == null || string.IsNullOrEmpty(p.key) || p.value == null);
        }

        private static float Clamp(float v, float min, float max, float fallback) =>
            float.IsNaN(v) || float.IsInfinity(v) ? fallback : Math.Max(min, Math.Min(max, v));

        /// <summary>"#RRGGBB" in capitals (an alpha before it is dropped), or empty when it is not a colour.</summary>
        public static string Colour(string? text)
        {
            var s = (text ?? "").Trim().TrimStart('#');
            if (s.Length == 8) s = s.Substring(2);
            if (s.Length != 6) return "";
            foreach (var ch in s)
                if (!Uri.IsHexDigit(ch)) return "";
            return "#" + s.ToUpperInvariant();
        }
    }

    /// <summary>
    /// A light speedometer's own settings inside its design (2026-12-20): the model and a look for each situation. One
    /// look serves the three until the player asks to set each apart.
    /// </summary>
    [DataContract]
    public sealed class LightSetup
    {
        /// <summary>The model's number: the owner's, from his pictures (1 = "Moldura de luz"…).</summary>
        [DataMember(Order = 1)] public int model = 1;
        [DataMember(Order = 2)] public bool separate;
        [DataMember(Order = 3)] public LightLook road = new LightLook();
        [DataMember(Order = 4)] public LightLook free = new LightLook();
        [DataMember(Order = 5)] public LightLook dirt = new LightLook();
        /// <summary>The model's height over width, kept so the box knows it without the painter.</summary>
        [DataMember(Order = 6)] public float aspect = 0.6f;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            model = 1;
            aspect = 0.6f;
            road = new LightLook();
            free = new LightLook();
            dirt = new LightLook();
        }

        /// <summary>The look for a situation: the one on the road while the three go together.</summary>
        public LightLook For(LightMode mode) =>
            !separate || mode == LightMode.Road ? road : mode == LightMode.Free ? free : dirt;

        /// <summary>Changes the look of a situation, or of the three when they go together.</summary>
        public void Change(LightMode mode, Action<LightLook> change) => change(For(mode));

        /// <summary>Sets the situations apart (each starts as the one look they shared) or together again (the road's).</summary>
        public void Separate(bool apart)
        {
            if (apart && !separate)
            {
                free = road.Clone();
                dirt = road.Clone();
            }
            separate = apart;
        }

        public LightSetup Clone()
        {
            var copy = (LightSetup)MemberwiseClone();
            copy.road = road.Clone();
            copy.free = free.Clone();
            copy.dirt = dirt.Clone();
            return copy;
        }

        public void Clean()
        {
            (road ??= new LightLook()).Clean();
            (free ??= new LightLook()).Clean();
            (dirt ??= new LightLook()).Clean();
            if (model < 1) model = 1;
            if (!(aspect >= 0.1f && aspect <= 4f)) aspect = 0.6f;
        }
    }
}
