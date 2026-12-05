using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>How speed and RPM are laid out: the skeleton of a speedometer.</summary>
    public enum SpeedoLayout
    {
        /// <summary>A round dial: RPM around the circle, speed in the middle.</summary>
        Dial,
        /// <summary>An open arc with a thick fill and big numbers, like racing games show it.</summary>
        Arc,
        /// <summary>A horizontal bar, speed and gear beside it.</summary>
        Bar,
        /// <summary>An upright column, for the side of the screen.</summary>
        Column,
        /// <summary>A race dash: shift lights on top, big gear and speed, a thin RPM line.</summary>
        Digital,
        /// <summary>Two round gauges: speed on the left, RPM on the right.</summary>
        Twin,
        /// <summary>
        /// The game's own speedometer, drawn by the app from the owner's prints (2026-12-04): a thin open
        /// arc, a needle near its edge, the gear in a ring, and three big digits at the bottom right.
        /// </summary>
        Legacy,
    }

    /// <summary>The shape of the RPM fill.</summary>
    public enum SpeedoFill
    {
        Smooth,
        Segments,
        Blocks,
        Ticks,
    }

    /// <summary>The needle of a round gauge.</summary>
    public enum SpeedoNeedle
    {
        None,
        Classic,
        Line,
        Wedge,
        Glow,
    }

    /// <summary>The typeface of the numbers (all come with Windows).</summary>
    public enum SpeedoFont
    {
        /// <summary>Bahnschrift SemiBold Condensed, the app's titles.</summary>
        Condensed,
        /// <summary>Bahnschrift SemiBold, wide.</summary>
        Wide,
        /// <summary>Segoe UI Semibold.</summary>
        Simple,
        /// <summary>Consolas Bold, every digit the same width.</summary>
        Mono,
    }

    /// <summary>The frame around the whole speedometer.</summary>
    public enum SpeedoFrame
    {
        None,
        Plate,
        Bezel,
        Outline,
        Angled,
    }

    /// <summary>The clock at the bottom.</summary>
    public enum SpeedoClock
    {
        Off,
        /// <summary>The PC's clock (the game's time of day is not in the telemetry).</summary>
        Real,
        RaceTime,
        LapTime,
    }

    /// <summary>
    /// What a speedometer looks like (ADR-0025, the owner's request of 2026-11-28: "highly configurable",
    /// like FH Companion's). Every built-in style is one of these, and so is every design of the player's:
    /// there is no second way to build a speedometer, and one painter draws it in the game, in the preview
    /// and in the gallery. Enums are kept as text and colours as "#AARRGGBB", so a file stays readable and
    /// a file from a newer version still opens. Saved in %APPDATA%\ForzaPaddock\speedometers.
    /// </summary>
    [DataContract]
    public sealed class SpeedoDesign
    {
        // General.
        [DataMember(Order = 1)] public string name = "Meu velocímetro";
        [DataMember(Order = 2)] public string layout = nameof(SpeedoLayout.Dial);

        // The gauge.
        /// <summary>Where the RPM arc starts, in degrees clockwise from 3 o'clock.</summary>
        [DataMember(Order = 10)] public float startAngle = 135f;
        [DataMember(Order = 11)] public float sweepAngle = 270f;
        [DataMember(Order = 12)] public float thickness = 10f;
        [DataMember(Order = 13)] public string fill = nameof(SpeedoFill.Smooth);
        [DataMember(Order = 14)] public int segments = 40;
        [DataMember(Order = 15)] public string needle = nameof(SpeedoNeedle.Classic);
        [DataMember(Order = 16)] public bool ticks = true;
        [DataMember(Order = 17)] public bool tickNumbers = true;
        [DataMember(Order = 18)] public int minorTicks = 4;
        /// <summary>The fill goes from the low colour to the high colour along the RPM.</summary>
        [DataMember(Order = 19)] public bool gradient = true;
        /// <summary>Where the red zone starts, as a share of the maximum RPM.</summary>
        [DataMember(Order = 20)] public float redline = 0.9f;

        // Colours.
        [DataMember(Order = 30)] public string background = "#C0101216";
        [DataMember(Order = 31)] public string frameColour = "#FF505A66";
        [DataMember(Order = 32)] public string trackColour = "#40FFFFFF";
        [DataMember(Order = 33)] public string lowColour = "#FFCAFF02";
        [DataMember(Order = 34)] public string highColour = "#FFCAFF02";
        [DataMember(Order = 35)] public string redlineColour = "#FFEF4444";
        [DataMember(Order = 36)] public string needleColour = "#FFEF4444";
        [DataMember(Order = 37)] public string textColour = "#FFF2F4F5";
        [DataMember(Order = 38)] public string dimColour = "#FF9AA1A9";
        [DataMember(Order = 39)] public string accentColour = "#FFCAFF02";

        // Light and motion.
        /// <summary>0 = none, 1 = strong.</summary>
        [DataMember(Order = 50)] public float glow;
        [DataMember(Order = 51)] public bool glowFollowsRpm = true;
        [DataMember(Order = 52)] public bool redlinePulse = true;
        [DataMember(Order = 53)] public bool limiterFlash = true;
        [DataMember(Order = 54)] public bool gearPop = true;
        /// <summary>0 = raw, 0.95 = very slow needle.</summary>
        [DataMember(Order = 55)] public float smoothing = 0.5f;

        // Frame and type.
        [DataMember(Order = 60)] public string frame = nameof(SpeedoFrame.Plate);
        /// <summary>False: no background, the speedometer stands free over the game.</summary>
        [DataMember(Order = 61)] public bool plate = true;
        [DataMember(Order = 62)] public float cornerRadius = 2f;
        [DataMember(Order = 63)] public string font = nameof(SpeedoFont.Condensed);
        [DataMember(Order = 64)] public bool italic;
        [DataMember(Order = 65)] public float speedSize = 1f;
        [DataMember(Order = 66)] public float gearSize = 1f;

        // What it shows.
        [DataMember(Order = 80)] public bool showSpeed = true;
        [DataMember(Order = 81)] public bool showUnit = true;
        [DataMember(Order = 82)] public bool showRpm;
        [DataMember(Order = 83)] public bool showGear = true;
        [DataMember(Order = 84)] public bool showShiftLights;
        [DataMember(Order = 85)] public int shiftLights = 10;
        /// <summary>Where the first shift light comes on, as a share of the red zone's start.</summary>
        [DataMember(Order = 86)] public float shiftLightsFrom = 0f;
        [DataMember(Order = 87)] public bool showShiftArrow = true;
        [DataMember(Order = 88)] public bool showPower;
        [DataMember(Order = 89)] public bool showBoost;
        [DataMember(Order = 90)] public bool showPedals;
        /// <summary>The TC and ABS lights.</summary>
        [DataMember(Order = 91)] public bool showAssists = true;
        /// <summary>The STAB light: warns before the car slides in a corner.</summary>
        [DataMember(Order = 92)] public bool showStability = true;
        [DataMember(Order = 93)] public string clock = nameof(SpeedoClock.Off);
        /// <summary>
        /// The ghost in purple (ADR-0029): a tip on the round dials and a thin line on the others at its
        /// rpm, and its gear, speed and numbers, small, beside the player's.
        /// </summary>
        [DataMember(Order = 94)] public bool showGhost = true;

        /// <summary>A built-in style: never saved over, only copied.</summary>
        [IgnoreDataMember] public bool BuiltIn;

        /// <summary>
        /// The reader does not run the initialisers above: without this, a value missing from a file
        /// (written by hand, or by an older version) would come back as 0, false or empty.
        /// </summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new SpeedoDesign();
            foreach (var field in typeof(SpeedoDesign).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public SpeedoLayout Layout { get => Parse(layout, SpeedoLayout.Dial); set => layout = value.ToString(); }
        public SpeedoFill Fill { get => Parse(fill, SpeedoFill.Smooth); set => fill = value.ToString(); }
        public SpeedoNeedle Needle { get => Parse(needle, SpeedoNeedle.Classic); set => needle = value.ToString(); }
        public SpeedoFrame Frame { get => Parse(frame, SpeedoFrame.Plate); set => frame = value.ToString(); }
        public SpeedoFont Font { get => Parse(font, SpeedoFont.Condensed); set => font = value.ToString(); }
        public SpeedoClock Clock { get => Parse(clock, SpeedoClock.Off); set => clock = value.ToString(); }

        /// <summary>Height over width of each layout; the box over the game keeps it.</summary>
        public float Aspect
        {
            get
            {
                switch (Layout)
                {
                    case SpeedoLayout.Arc: return 0.86f;
                    case SpeedoLayout.Bar: return 0.36f;
                    case SpeedoLayout.Column: return 2.1f;
                    case SpeedoLayout.Digital: return 0.5f;
                    case SpeedoLayout.Twin: return 0.6f;
                    default: return 1f;
                }
            }
        }

        /// <summary>Whether the layout is round, so the needle and the arc angles apply.</summary>
        public bool IsRound => Layout == SpeedoLayout.Dial || Layout == SpeedoLayout.Arc || Layout == SpeedoLayout.Twin || Layout == SpeedoLayout.Legacy;

        private static T Parse<T>(string? text, T fallback) where T : struct =>
            Enum.TryParse(text, true, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;

        /// <summary>A copy that can be changed and saved.</summary>
        public SpeedoDesign Copy()
        {
            var copy = Json.Read<SpeedoDesign>(Json.Write(this)) ?? new SpeedoDesign();
            copy.BuiltIn = false;
            return copy.Clean();
        }

        public string ToJson() => Json.Write(this);

        /// <summary>From a file: every value back in its range, even from a file written by hand.</summary>
        public static SpeedoDesign? FromJson(string text)
        {
            var d = Json.Read<SpeedoDesign>(text);
            return d?.Clean();
        }

        /// <summary>Puts every value in its range and replaces what is missing or unknown.</summary>
        public SpeedoDesign Clean()
        {
            var fresh = new SpeedoDesign();
            name = string.IsNullOrWhiteSpace(name) ? fresh.name : Cut(name.Trim(), 48);
            layout = Layout.ToString();
            fill = Fill.ToString();
            needle = Needle.ToString();
            frame = Frame.ToString();
            font = Font.ToString();
            clock = Clock.ToString();
            startAngle = ((Number(startAngle, 135f) % 360f) + 360f) % 360f;
            sweepAngle = Clamp(Number(sweepAngle, 270f), 60f, 340f);
            thickness = Clamp(Number(thickness, 10f), 1f, 60f);
            segments = Math.Max(4, Math.Min(120, segments));
            minorTicks = Math.Max(0, Math.Min(9, minorTicks));
            redline = Clamp(Number(redline, 0.9f), 0.5f, 1f);
            glow = Clamp(Number(glow, 0f), 0f, 1f);
            smoothing = Clamp(Number(smoothing, 0.5f), 0f, 0.95f);
            cornerRadius = Clamp(Number(cornerRadius, 2f), 0f, 80f);
            speedSize = Clamp(Number(speedSize, 1f), 0.4f, 2.5f);
            gearSize = Clamp(Number(gearSize, 1f), 0.4f, 2.5f);
            shiftLights = Math.Max(3, Math.Min(20, shiftLights));
            shiftLightsFrom = Clamp(Number(shiftLightsFrom, 0f), 0f, 0.95f);
            background = Colour(background, fresh.background);
            frameColour = Colour(frameColour, fresh.frameColour);
            trackColour = Colour(trackColour, fresh.trackColour);
            lowColour = Colour(lowColour, fresh.lowColour);
            highColour = Colour(highColour, fresh.highColour);
            redlineColour = Colour(redlineColour, fresh.redlineColour);
            needleColour = Colour(needleColour, fresh.needleColour);
            textColour = Colour(textColour, fresh.textColour);
            dimColour = Colour(dimColour, fresh.dimColour);
            accentColour = Colour(accentColour, fresh.accentColour);
            return this;
        }

        private static string Cut(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

        private static float Number(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        internal static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        private static string Colour(string? text, string fallback) => SpeedoColour.TryParse(text, out var argb) ? SpeedoColour.Text(argb) : fallback;
    }

    /// <summary>Colours as "#AARRGGBB" (or "#RRGGBB", opaque), read into 0xAARRGGBB.</summary>
    public static class SpeedoColour
    {
        public static bool TryParse(string? text, out uint argb)
        {
            argb = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var t = text!.Trim().TrimStart('#');
            if (t.Length == 6) t = "FF" + t;
            return t.Length == 8 && uint.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out argb);
        }

        public static uint Parse(string? text, uint fallback) => TryParse(text, out var argb) ? argb : fallback;

        public static string Text(uint argb) => "#" + argb.ToString("X8", CultureInfo.InvariantCulture);

        /// <summary>The same colour with another alpha (0–255).</summary>
        public static string WithAlpha(string text, int alpha) =>
            Text(((uint)Math.Max(0, Math.Min(255, alpha)) << 24) | (Parse(text, 0xFF000000) & 0x00FFFFFF));

        public static int Alpha(string text) => (int)(Parse(text, 0xFF000000) >> 24);
    }

    /// <summary>A set of colours to put on any design (the "Tema de cores" choice).</summary>
    public sealed class SpeedoTheme
    {
        public SpeedoTheme(string name, string background, string frame, string track, string low, string high, string redline,
                           string needle, string text, string dim, string accent)
        {
            Name = name;
            Background = background;
            Frame = frame;
            Track = track;
            Low = low;
            High = high;
            Redline = redline;
            Needle = needle;
            Text = text;
            Dim = dim;
            Accent = accent;
        }

        public string Name { get; }
        public string Background { get; }
        public string Frame { get; }
        public string Track { get; }
        public string Low { get; }
        public string High { get; }
        public string Redline { get; }
        public string Needle { get; }
        public string Text { get; }
        public string Dim { get; }
        public string Accent { get; }

        /// <summary>Puts the theme's colours on a design; the background keeps the design's transparency.</summary>
        public void ApplyTo(SpeedoDesign d)
        {
            d.background = SpeedoColour.WithAlpha(Background, SpeedoColour.Alpha(d.background));
            d.frameColour = Frame;
            d.trackColour = Track;
            d.lowColour = Low;
            d.highColour = High;
            d.redlineColour = Redline;
            d.needleColour = Needle;
            d.textColour = Text;
            d.dimColour = Dim;
            d.accentColour = Accent;
        }

        /// <summary>The themes, in the order the list shows them. Names are shown as they are (PT-BR).</summary>
        public static IReadOnlyList<SpeedoTheme> All { get; } = new[]
        {
            new SpeedoTheme("Forza Paddock", "#FF0D0F10", "#FF3A4045", "#30FFFFFF", "#FFCAFF02", "#FFCAFF02", "#FFF87171", "#FFCAFF02", "#FFF2F4F5", "#FF9AA1A9", "#FFCAFF02"),
            new SpeedoTheme("Branco clássico", "#FF121418", "#FFB8C0CA", "#30FFFFFF", "#FFEDEDED", "#FFEDEDED", "#FFE11D48", "#FFFF3B30", "#FFFFFFFF", "#FF9AA3AD", "#FFFF3B30"),
            new SpeedoTheme("Neon", "#FF050510", "#FFFF2BD6", "#30FF2BD6", "#FF00E5FF", "#FFFF2BD6", "#FFFF2B6A", "#FF00E5FF", "#FFE9FDFF", "#FF8DE9F5", "#FFFF2BD6"),
            new SpeedoTheme("Ouro", "#FF14110A", "#FFC9A44C", "#30C9A44C", "#FFE8D08A", "#FFFFC94D", "#FFE0533D", "#FFFFC94D", "#FFFFF4DB", "#FFB3A27A", "#FFFFC94D"),
            new SpeedoTheme("Gelo", "#FF0A1218", "#FF7DD3FC", "#307DD3FC", "#FFBAE6FD", "#FF38BDF8", "#FFF43F5E", "#FFE0F2FE", "#FFF0F9FF", "#FF7FA6BF", "#FF38BDF8"),
            new SpeedoTheme("Laranja de pista", "#FF111111", "#FF2B2B2B", "#22FFFFFF", "#FFFFFFFF", "#FFFF7A00", "#FFFF3B30", "#FFFF7A00", "#FFFFFFFF", "#FF8E8E8E", "#FFFF7A00"),
            new SpeedoTheme("Pôr do sol", "#FF140A26", "#FFB15CFF", "#30B15CFF", "#FFFF7A18", "#FFFF2E97", "#FFFFFFFF", "#FFFF2E97", "#FFFFE3F3", "#FFC9A3E8", "#FFFF2E97"),
            new SpeedoTheme("LCD verde", "#FF061006", "#FF1F3A1F", "#2033FF66", "#FF33FF66", "#FF9DFF4D", "#FFFF5533", "#FF33FF66", "#FF6CFF8E", "#FF2E9C4A", "#FF33FF66"),
            new SpeedoTheme("Vermelho", "#FF140808", "#FF5A1A1A", "#30FFFFFF", "#FFFFFFFF", "#FFFF3B30", "#FFFF3B30", "#FFFF3B30", "#FFFFFFFF", "#FFB08A8A", "#FFFF3B30"),
            new SpeedoTheme("Azul elétrico", "#FF070B16", "#FF2F4A8A", "#302F6BFF", "#FF60A5FA", "#FF2F6BFF", "#FFF87171", "#FFFFFFFF", "#FFEFF6FF", "#FF93A8CC", "#FF60A5FA"),
        };
    }

    /// <summary>The built-in styles (the gallery's first part). Each one is different; none can be saved over.</summary>
    public static class SpeedoStyles
    {
        public static IReadOnlyList<SpeedoDesign> BuiltIn { get; } = Build();

        private static List<SpeedoDesign> Build()
        {
            var list = new List<SpeedoDesign>
            {
                // The site's look: lime segments, condensed type. Arcs stand free over the game by default
                // (the owner, 2026-12-03); the plate and the frame stay one click away in the editor.
                new SpeedoDesign
                {
                    name = "Forza Paddock", layout = "Arc", frame = "None", plate = false, needle = "None", fill = "Segments", segments = 36,
                    thickness = 14f, startAngle = 150f, sweepAngle = 240f, gradient = false, background = "#E00D0F10",
                    frameColour = "#FF3A4045", trackColour = "#2EFFFFFF", lowColour = "#FFCAFF02", highColour = "#FFCAFF02",
                    redlineColour = "#FFF87171", accentColour = "#FFCAFF02", textColour = "#FFF2F4F5", dimColour = "#FF9AA1A9",
                    cornerRadius = 2f, font = "Condensed", glow = 0.15f, showAssists = true, showStability = true,
                },
                // Legacy: the game's own speedometer (the owner's request of 2026-12-03, from their prints of
                // 2026-12-04). Drawn by the app, with Windows' fonts: no file of the game. The red zone starts
                // at 90% of the max RPM and runs to the end of the dial, as in the prints; the speed is cut,
                // not rounded, like the game's (219 where the app's other boxes said 220).
                new SpeedoDesign
                {
                    name = "Legacy", layout = "Legacy", frame = "None", plate = false, needle = "Line", startAngle = 120f, sweepAngle = 240f,
                    background = "#00000000", frameColour = "#FF8C8C8C", trackColour = "#B4C4C4C4", lowColour = "#FFFFFFFF",
                    highColour = "#FFFFFFFF", redlineColour = "#FFFF1A8C", needleColour = "#FFFFFFFF", textColour = "#FFFFFFFF",
                    dimColour = "#FFB4B4B4", accentColour = "#FFFF1A8C", font = "Condensed", italic = true, minorTicks = 0,
                    gradient = false, redlinePulse = false, limiterFlash = false, gearPop = false, smoothing = 0.35f,
                    showStability = false, cornerRadius = 2f,
                },
                // Classic: white dial feel, red needle, chrome ring.
                new SpeedoDesign
                {
                    name = "Analógico clássico", layout = "Dial", frame = "Bezel", needle = "Classic", fill = "Ticks", gradient = false,
                    thickness = 6f, background = "#E8121418", frameColour = "#FFB8C0CA", trackColour = "#00000000", lowColour = "#FFE8E8E8",
                    highColour = "#FFE8E8E8", needleColour = "#FFFF3B30", textColour = "#FFF2F2F2", dimColour = "#FF9AA3AD",
                    accentColour = "#FFFF3B30", font = "Simple", clock = "Real", showRpm = true,
                },
                // A racing-game arc: no plate, thick segments, big italic numbers, gear in a ring.
                new SpeedoDesign
                {
                    name = "Arco esportivo", layout = "Arc", frame = "None", plate = false, needle = "None", fill = "Segments",
                    segments = 46, thickness = 16f, startAngle = 150f, sweepAngle = 240f, background = "#00000000",
                    trackColour = "#55FFFFFF", lowColour = "#FFFFFFFF", highColour = "#FFFFFFFF", redlineColour = "#FFFF2D55",
                    accentColour = "#FFFF2D55", textColour = "#FFFFFFFF", dimColour = "#CCFFFFFF", glow = 0.15f, font = "Condensed",
                    italic = true, speedSize = 1.25f, ticks = false, gradient = false,
                },
                // Neon: two colours that glow brighter with the RPM.
                new SpeedoDesign
                {
                    name = "Brilho neon", layout = "Dial", frame = "Outline", needle = "Glow", fill = "Smooth", thickness = 8f,
                    background = "#B0050510", frameColour = "#FFFF2BD6", trackColour = "#30FF2BD6", lowColour = "#FF00E5FF",
                    highColour = "#FFFF2BD6", redlineColour = "#FFFF2B6A", needleColour = "#FF00E5FF", textColour = "#FFE9FDFF",
                    dimColour = "#FF8DE9F5", accentColour = "#FFFF2BD6", glow = 0.9f, font = "Condensed", tickNumbers = false,
                    minorTicks = 1, cornerRadius = 12f,
                },
                // Race dash: shift lights on top, a huge gear.
                new SpeedoDesign
                {
                    name = "Painel de corrida", layout = "Digital", frame = "Plate", fill = "Smooth", background = "#F0050607",
                    frameColour = "#FF2A2E33", trackColour = "#30FFFFFF", lowColour = "#FF22C55E", highColour = "#FFFACC15",
                    redlineColour = "#FFEF4444", textColour = "#FFFFFFFF", dimColour = "#FF9CA3AF", accentColour = "#FF3B82F6",
                    font = "Mono", showShiftLights = true, shiftLights = 15, shiftLightsFrom = 0.4f, gearSize = 1.35f,
                    showPedals = true, clock = "LapTime", cornerRadius = 6f,
                },
                // A column for the edge of the screen.
                new SpeedoDesign
                {
                    name = "Coluna vertical", layout = "Column", frame = "Plate", fill = "Segments", segments = 30,
                    background = "#C00B0D10", frameColour = "#FF2E3640", trackColour = "#28FFFFFF", lowColour = "#FF22D3EE",
                    highColour = "#FFA78BFA", redlineColour = "#FFF43F5E", textColour = "#FFFFFFFF", dimColour = "#FF94A3B8",
                    accentColour = "#FFA78BFA", font = "Condensed", glow = 0.3f, showBoost = true, cornerRadius = 4f,
                },
                // Just a number and a line.
                new SpeedoDesign
                {
                    name = "Mínimo", layout = "Bar", frame = "None", plate = false, fill = "Smooth", background = "#00000000",
                    trackColour = "#33FFFFFF", lowColour = "#FFFFFFFF", highColour = "#FFFFFFFF", redlineColour = "#FFFF453A",
                    textColour = "#FFFFFFFF", dimColour = "#B3FFFFFF", font = "Simple", showAssists = false, showStability = false,
                    thickness = 4f, gradient = false,
                },
                // Speed and RPM side by side.
                new SpeedoDesign
                {
                    name = "Dois mostradores", layout = "Twin", frame = "Bezel", needle = "Wedge", fill = "Ticks", thickness = 5f,
                    background = "#E00E1013", frameColour = "#FF8792A0", trackColour = "#00000000", lowColour = "#FFEDEDED",
                    highColour = "#FFEDEDED", redlineColour = "#FFE11D48", needleColour = "#FFFF8A00", textColour = "#FFFFFFFF",
                    dimColour = "#FF9AA4B0", accentColour = "#FFFF8A00", gradient = false, clock = "Real", font = "Simple",
                    cornerRadius = 10f,
                },
                // Rally: a row of lights, the gear and the speed, nothing else.
                new SpeedoDesign
                {
                    name = "Rali", layout = "Bar", frame = "Plate", fill = "Blocks", segments = 16, background = "#E0181A1C",
                    frameColour = "#FF3F4448", trackColour = "#26FFFFFF", lowColour = "#FF60A5FA", highColour = "#FFFDE047",
                    redlineColour = "#FFF87171", textColour = "#FFFFFFFF", dimColour = "#FFA3A3A3", accentColour = "#FFFDE047",
                    font = "Condensed", showShiftLights = true, shiftLights = 9, gearSize = 1.3f, cornerRadius = 2f,
                },
                // Eighties green digits.
                new SpeedoDesign
                {
                    name = "LCD retrô", layout = "Digital", frame = "Bezel", fill = "Blocks", segments = 20, background = "#F0061006",
                    frameColour = "#FF1F3A1F", trackColour = "#2033FF66", lowColour = "#FF33FF66", highColour = "#FF9DFF4D",
                    redlineColour = "#FFFF5533", textColour = "#FF6CFF8E", dimColour = "#FF2E9C4A", accentColour = "#FF33FF66",
                    font = "Mono", glow = 0.5f, clock = "Real", cornerRadius = 4f,
                },
                // Sunset and violet, a soft half circle.
                new SpeedoDesign
                {
                    name = "Synthwave", layout = "Arc", frame = "None", plate = false, needle = "None", fill = "Smooth", thickness = 14f,
                    startAngle = 180f, sweepAngle = 180f, background = "#B0140A26", frameColour = "#FFB15CFF", trackColour = "#30B15CFF",
                    lowColour = "#FFFF7A18", highColour = "#FFFF2E97", redlineColour = "#FFFFFFFF", needleColour = "#FFFF2E97",
                    textColour = "#FFFFE3F3", dimColour = "#FFC9A3E8", accentColour = "#FFFF2E97", glow = 0.75f, font = "Condensed",
                    italic = true, clock = "Real", cornerRadius = 14f,
                },
                // Track day: dark, orange needle, segments, the race time.
                new SpeedoDesign
                {
                    name = "Dia de pista", layout = "Dial", frame = "Plate", needle = "Line", fill = "Segments", segments = 60,
                    thickness = 7f, startAngle = 150f, sweepAngle = 240f, background = "#E8111111", frameColour = "#FF2B2B2B",
                    trackColour = "#22FFFFFF", lowColour = "#FFFFFFFF", highColour = "#FFFF7A00", redlineColour = "#FFFF3B30",
                    needleColour = "#FFFF7A00", textColour = "#FFFFFFFF", dimColour = "#FF8E8E8E", accentColour = "#FFFF7A00",
                    font = "Mono", showBoost = true, clock = "RaceTime", showPower = true, cornerRadius = 2f,
                },
                // Angled frame, fine lines, wide type.
                new SpeedoDesign
                {
                    name = "Futurista", layout = "Arc", frame = "None", plate = false, needle = "Line", fill = "Ticks", segments = 72,
                    thickness = 12f, startAngle = 160f, sweepAngle = 220f, background = "#A0081018", frameColour = "#FF5EEAD4",
                    trackColour = "#2A5EEAD4", lowColour = "#FF5EEAD4", highColour = "#FFA7F3D0", redlineColour = "#FFFB7185",
                    needleColour = "#FFFFFFFF", textColour = "#FFE6FFFB", dimColour = "#FF6FB7AE", accentColour = "#FF5EEAD4",
                    glow = 0.45f, font = "Wide", clock = "Real", showBoost = true,
                },
            };
            foreach (var d in list)
            {
                d.Clean();
                d.BuiltIn = true;
            }
            return list;
        }

        /// <summary>The style with this name, or null.</summary>
        public static SpeedoDesign? Find(string? name) =>
            BuiltIn.FirstOrDefault(d => string.Equals(d.name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>A free name for a copy: "Brilho neon (meu)", "Brilho neon (meu 2)"…</summary>
        public static string FreeName(string baseName, IEnumerable<string> taken)
        {
            var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
            var core = baseName;
            var open = core.LastIndexOf(" (", StringComparison.Ordinal);
            if (open > 0 && core.EndsWith(")", StringComparison.Ordinal)) core = core.Substring(0, open);
            var name = core + " (meu)";
            for (var i = 2; used.Contains(name); i++) name = core + " (meu " + i.ToString(CultureInfo.InvariantCulture) + ")";
            return name;
        }
    }
}
