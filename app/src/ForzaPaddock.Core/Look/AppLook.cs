using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Look
{
    /// <summary>A ready accent: one colour, or two for a two-tone theme.</summary>
    public sealed class AccentPreset
    {
        public AccentPreset(string key, string accent, string accent2 = "")
        {
            Key = key;
            Accent = accent;
            Accent2 = accent2;
        }

        /// <summary>The name's key in the app's texts ("look.accent." + key).</summary>
        public string Key { get; }

        public string Accent { get; }

        /// <summary>The second tone ("" for one colour).</summary>
        public string Accent2 { get; }
    }

    /// <summary>
    /// How the app's window looks, all the player's (the owner, 2026-12-03: "Customização granular é um
    /// conceito que deve ser transversal no projeto"): the accent colour, one or two tones, the text on it,
    /// the corners, the shadows, the glow, the glass in the 3D analysis, the background, the text size and
    /// the side menu. The defaults are the site's look. The boxes over the game have their own colours.
    /// </summary>
    [DataContract]
    public sealed class AppLook
    {
        public const string DefaultAccent = "#caff02";

        /// <summary>The ready accents, in the order the Appearance page shows them.</summary>
        public static readonly IReadOnlyList<AccentPreset> Presets = new[]
        {
            new AccentPreset("lime", DefaultAccent),
            new AccentPreset("blue", "#4da3ff"),
            new AccentPreset("cyan", "#22d3ee"),
            new AccentPreset("orange", "#ff8a1f"),
            // The cards' demo's own (the owner's pick of the look, 2026-12-19).
            new AccentPreset("ember", "#ff4d1f"),
            new AccentPreset("red", "#ff4d5e"),
            new AccentPreset("purple", "#a78bfa"),
            new AccentPreset("pink", "#ee5c9c"),
            new AccentPreset("white", "#f2f4f5"),
            new AccentPreset("vaporwave", "#ff71ce", "#01cdfe"),
            new AccentPreset("sunset", "#ff8a1f", "#ee5c9c"),
            new AccentPreset("aurora", "#22d3ee", "#a78bfa"),
        };

        /// <summary>A ready accent's key, or "custom" for the player's own colours.</summary>
        [DataMember(Order = 1)] public string preset = "lime";
        /// <summary>The accent, "#rrggbb".</summary>
        [DataMember(Order = 2)] public string accent = DefaultAccent;
        /// <summary>The second tone, "#rrggbb", or "" for one colour.</summary>
        [DataMember(Order = 3)] public string accent2 = "";
        /// <summary>The text on the accent: "auto" (the more legible), "dark" or "light".</summary>
        [DataMember(Order = 4)] public string textOnAccent = "auto";
        /// <summary>The site's square corners (2 px) or slightly rounded ones.</summary>
        [DataMember(Order = 5)] public bool softCorners;
        /// <summary>The site's hard shadows.</summary>
        [DataMember(Order = 6)] public bool shadows = true;
        /// <summary>A soft glow only on what is lit or live (the status dot, the chosen thing); how much: <see cref="glowStrength"/>.</summary>
        [DataMember(Order = 7)] public bool glow = true;
        /// <summary>The 3D analysis' floating panels show, blurred, what is behind them.</summary>
        [DataMember(Order = 8)] public bool glass = true;
        /// <summary>Pure black instead of the site's graphite (OLED screens, dark rooms).</summary>
        [DataMember(Order = 9)] public bool blackBackground;
        /// <summary>The app's text size, in percent (90–130).</summary>
        [DataMember(Order = 10)] public int textSize = 100;
        /// <summary>The side menu shows the names next to the icons (off: icons, names on hover).</summary>
        [DataMember(Order = 11)] public bool menuNames;

        /// <summary>
        /// What is behind the window's cards (the demo of 2026-12-19): one of <see cref="Grounds"/>; "" in a file from before,
        /// taken from <see cref="blackBackground"/>. The cards stay black on any of them.
        /// </summary>
        [DataMember(Order = 12)] public string ground = "";
        /// <summary>The window's big numbers and progress in dots (the cards' dot matrix); off: plain numbers and solid bars.</summary>
        [DataMember(Order = 13)] public bool dots = true;

        /// <summary>The grounds, in the order the Appearance page shows them: slate (the glass look's), warm charcoal, graphite, black, sand.</summary>
        public static readonly IReadOnlyList<string> Grounds = new[] { "slate", "warm", "graphite", "black", "sand" };

        /// <summary>
        /// The look the file was written with: <see cref="GlassEdition"/> since the glass and the slate ground (2026-12-22); 0 in
        /// a file from before, which moves to the slate once. Another ground picked after that stays.
        /// </summary>
        [DataMember(Order = 14)] public int edition = GlassEdition;
        public const int GlassEdition = 2;

        /// <summary><see cref="ground"/> when it is a colour of the player's (<see cref="groundColour"/>).</summary>
        public const string CustomGround = "custom";
        /// <summary>The player's own ground, "#rrggbb"; kept while a ready one is in use.</summary>
        [DataMember(Order = 15)] public string groundColour = "";
        /// <summary>The cards' colour, "#rrggbb", or "" for the ground's own cards.</summary>
        [DataMember(Order = 16)] public string cardColour = "";
        /// <summary>How much of the glass shows through the cards: 0 solid, 100 all glass.</summary>
        [DataMember(Order = 17)] public int cardGlass;
        /// <summary>The menu's and the page's glass: "dark", "light", or "" for the ground's own.</summary>
        [DataMember(Order = 18)] public string glassTone = "";
        /// <summary>The light under what is chosen, in percent; 0 is <see cref="glow"/> off.</summary>
        [DataMember(Order = 19)] public int glowStrength = 100;
        public const int MaxGlowStrength = 160;

        public const int MinTextSize = 90;
        public const int MaxTextSize = 130;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new AppLook();
            foreach (var field in typeof(AppLook).GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!field.IsStatic) field.SetValue(this, field.GetValue(fresh));
            // Said by the file, or it is from before.
            edition = 0;
        }

        /// <summary>A file written by hand or by an older version comes back usable.</summary>
        public void Clean()
        {
            accent = TryParse(accent, out var a) ? Hex(a) : DefaultAccent;
            accent2 = TryParse(accent2, out var b) ? Hex(b) : "";
            if (accent2 == accent) accent2 = "";
            // A file from before the glass: black (OLED) stays black, the rest moves to the slate, once.
            if (edition < GlassEdition)
            {
                ground = ground == "black" || (ground.Length == 0 && blackBackground) ? "black" : "slate";
                edition = GlassEdition;
            }
            if (!Known(ground)) ground = blackBackground ? "black" : "slate";
            blackBackground = ground == "black";
            groundColour = TryParse(groundColour, out var c) ? Hex(c) : "";
            if (ground == CustomGround && groundColour.Length == 0) ground = "slate";
            cardColour = TryParse(cardColour, out var d) ? Hex(d) : "";
            cardGlass = Math.Max(0, Math.Min(100, cardGlass));
            if (glassTone != "dark" && glassTone != "light") glassTone = "";
            glowStrength = glow ? Math.Max(0, Math.Min(MaxGlowStrength, glowStrength)) : 0;
            glow = glowStrength > 0;
            if (textOnAccent != "dark" && textOnAccent != "light") textOnAccent = "auto";
            textSize = Math.Max(MinTextSize, Math.Min(MaxTextSize, (int)Math.Round(textSize / 5.0) * 5));
            var known = Find(preset);
            if (known == null || known.Accent != accent || known.Accent2 != accent2) preset = MatchPreset(accent, accent2);
        }

        private static bool Known(string? name)
        {
            if (name == CustomGround) return true;
            foreach (var g in Grounds) if (g == name) return true;
            return false;
        }

        /// <summary>Takes a ready accent.</summary>
        public void Use(AccentPreset p)
        {
            preset = p.Key;
            accent = p.Accent;
            accent2 = p.Accent2;
        }

        /// <summary>The player's own colours (the second may be "").</summary>
        public void UseCustom(string first, string second)
        {
            if (TryParse(first, out var a)) accent = Hex(a);
            accent2 = TryParse(second, out var b) ? Hex(b) : "";
            if (accent2 == accent) accent2 = "";
            preset = MatchPreset(accent, accent2);
        }

        public bool TwoTone => accent2.Length > 0;

        /// <summary>Dark text on the accent (else light), by the player's choice or by legibility.</summary>
        public bool DarkText
        {
            get
            {
                if (textOnAccent == "dark") return true;
                if (textOnAccent == "light") return false;
                var l = Luminance(accent);
                if (TwoTone) l = Math.Min(l, Luminance(accent2));
                return DarkReadsBetter(l);
            }
        }

        public static AccentPreset? Find(string key)
        {
            foreach (var p in Presets) if (p.Key == key) return p;
            return null;
        }

        private static string MatchPreset(string a, string b)
        {
            foreach (var p in Presets) if (p.Accent == a && p.Accent2 == b) return p.Key;
            return "custom";
        }

        /// <summary>Dark text (#0d0d0d) reads better than white on a colour this light.</summary>
        public static bool DarkReadsBetter(double luminance) =>
            (luminance + 0.05) / (0.0042 + 0.05) >= 1.05 / (luminance + 0.05);

        /// <summary>The colour's relative luminance (WCAG), 0 for black to 1 for white.</summary>
        public static double Luminance(string hex)
        {
            if (!TryParse(hex, out var rgb)) return 0;
            double Channel(int shift)
            {
                var c = ((rgb >> shift) & 0xff) / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Channel(16) + 0.7152 * Channel(8) + 0.0722 * Channel(0);
        }

        /// <summary>"#rgb" or "#rrggbb" (the "#" may be left out), as 0xRRGGBB.</summary>
        public static bool TryParse(string? text, out int rgb)
        {
            rgb = 0;
            var t = (text ?? "").Trim().TrimStart('#');
            if (t.Length == 3) t = new string(new[] { t[0], t[0], t[1], t[1], t[2], t[2] });
            return t.Length == 6 && int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
        }

        public static string Hex(int rgb) => "#" + (rgb & 0xffffff).ToString("x6", CultureInfo.InvariantCulture);
    }
}
