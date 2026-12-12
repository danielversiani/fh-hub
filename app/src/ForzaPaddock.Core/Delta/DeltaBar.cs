using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>What the upper half of the bar compares with. The lower half is always the session best.</summary>
    public enum DeltaTop { CarBest, AnyCar, Previous, Imported, None }

    /// <summary>How the ticks light up between zero and the delta.</summary>
    public enum DeltaLight { Progressive, Even, Tip }

    /// <summary>The delta number: glowing on its own, or on a small dark tag.</summary>
    public enum DeltaNumber { Glow, Tag }

    /// <summary>
    /// How ticks and numbers stand out over a bright sky: a soft drop shadow (the default, the owner
    /// asked for a finer bar), or a thin or strong dark outline.
    /// </summary>
    public enum DeltaOutline { None, Soft, Thin, Strong }

    /// <summary>The bar's letters: Bahnschrift at its normal width (the owner liked the reference's), or condensed.</summary>
    public enum DeltaFont { Regular, Condensed }

    /// <summary>
    /// The bar's built-in models, the way the speedometer has styles (the owner, 2026-11-28: "different
    /// models for the delta bar"). Ruler is his design "A" and stays the default; TwoRulers and Marker are
    /// the mockups "B" and "C" he saw that day; Fill and Compact are mine.
    /// </summary>
    public enum DeltaModel
    {
        /// <summary>"A": one ruler, the upper reference's ticks up, the session best's down.</summary>
        Ruler,
        /// <summary>"B": one ruler per reference, names and times fixed on the left.</summary>
        TwoRulers,
        /// <summary>"C": the session best lights the ruler; the other reference is a small marker over it.</summary>
        Marker,
        /// <summary>A solid bar that fills from zero toward the delta, with the other reference as a marker.</summary>
        Fill,
        /// <summary>Just the numbers: the delta big, a thin bar, the other reference and the estimate small.</summary>
        Compact,
    }

    /// <summary>
    /// The delta bar over the game (the owner's design "A", 2026-11-28, made finer the same day after a
    /// reference image of a drift-angle bar): a row of thin ticks for the reference the player picks
    /// above a row of scale numbers, a row for the session best below it, each lighting from zero to its
    /// delta with its number riding on it; the names and the estimated lap in a row under it all. No box
    /// by default. Every look option is the player's (the owner's wish), kept in the app's settings.
    /// </summary>
    /// <remarks>
    /// The drawing is laid out on a canvas <see cref="Width"/> units wide, about pixels on a 1080p
    /// screen; the box scales it to its width, and its height follows <see cref="Aspect"/>.
    /// </remarks>
    [DataContract]
    public sealed class DeltaBarDesign
    {
        public const float Width = 760f;
        /// <summary>Space above the upper number.</summary>
        public const float Pad = 6f;
        /// <summary>The scales a player can pick, in seconds each side of zero.</summary>
        public static readonly float[] Ranges = { 1f, 2f, 5f };

        [DataMember(Order = 1)] public string top = nameof(DeltaTop.CarBest);
        /// <summary>Seconds from zero to each end of the ruler.</summary>
        [DataMember(Order = 2)] public float range = 2f;
        [DataMember(Order = 3)] public int decimals = 2;
        [DataMember(Order = 4)] public string light = nameof(DeltaLight.Progressive);
        [DataMember(Order = 5)] public string number = nameof(DeltaNumber.Glow);
        [DataMember(Order = 8)] public string fasterColour = "#FFCAFF02";
        /// <summary>
        /// A light coral rather than a deep red: the owner found the red of the first mockup hard to read
        /// over the sky (2026-11-28).
        /// </summary>
        [DataMember(Order = 9)] public string slowerColour = "#FFFF6A5C";
        [DataMember(Order = 10)] public string scaleColour = "#FFFFFFFF";
        [DataMember(Order = 11)] public string textColour = "#FFFFFFFF";
        /// <summary>0–1: how far the neon glow spreads.</summary>
        [DataMember(Order = 12)] public float glow = 0.6f;
        [DataMember(Order = 13)] public string outline = nameof(DeltaOutline.Soft);
        [DataMember(Order = 14)] public bool showEstimate = true;
        /// <summary>The name and time of each reference, in the bottom corners.</summary>
        [DataMember(Order = 15)] public bool showNames = true;
        /// <summary>The box behind the bar: none by default.</summary>
        [DataMember(Order = 16)] public BoxStyle? box = BoxStyle.Bare();
        /// <summary>The estimated lap and the references' times.</summary>
        [DataMember(Order = 17)] public string accentColour = "#FFCAFF02";
        [DataMember(Order = 18)] public string font = nameof(DeltaFont.Regular);
        /// <summary>The unlit ticks take a hint of the faster colour on the left and the slower on the right.</summary>
        [DataMember(Order = 19)] public bool tintScale = true;
        /// <summary>The seconds written between the two rows of ticks.</summary>
        [DataMember(Order = 20)] public bool scaleNumbers = true;
        [DataMember(Order = 21)] public string model = nameof(DeltaModel.Ruler);

        /// <summary>The reader does not run the initialisers above: a file without some options keeps their defaults.</summary>
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new DeltaBarDesign();
            foreach (var field in typeof(DeltaBarDesign).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public DeltaTop Top => Parse(top, DeltaTop.CarBest);
        public DeltaLight Light => Parse(light, DeltaLight.Progressive);
        public DeltaNumber Number => Parse(number, DeltaNumber.Glow);
        public DeltaOutline Outline => Parse(outline, DeltaOutline.Soft);
        public DeltaFont Font => Parse(font, DeltaFont.Regular);
        public DeltaModel Model => Parse(model, DeltaModel.Ruler);
        public BoxStyle Box => box ?? (box = BoxStyle.Bare());

        public bool HasTop => Top != DeltaTop.None;

        /// <summary>Whether the bottom row (names and estimated lap) is drawn.</summary>
        public bool HasBottom => showNames || showEstimate;

        /// <summary>The middle of the band between the two rows of ticks, where the seconds are written (Ruler).</summary>
        public float BandY => Pad + (HasTop ? 52f : 14f);

        /// <summary>The canvas width: 760 units, but the compact model is narrower.</summary>
        public float CanvasWidth => Model == DeltaModel.Compact ? 380f : Width;

        // ---- Where each model puts its rows (canvas units; the painter draws at these) ----

        /// <summary>TwoRulers: the spine of the upper reference's ruler, and of the session best's.</summary>
        public float TopSpine => Pad + 46f;
        public float SessionSpine => HasTop ? TopSpine + 60f : TopSpine;

        /// <summary>Marker and Fill: the session best's ruler (or bar), and its number's baseline under it.</summary>
        public float MarkerSpine => Pad + (HasTop ? 52f : 18f);
        public float MarkerNumber => MarkerSpine + (scaleNumbers ? 50f : 38f);

        /// <summary>Compact: the big number's baseline, and the thin bar under it.</summary>
        public float CompactNumber => Pad + 40f;
        public float CompactBar => CompactNumber + 12f;

        /// <summary>The canvas height: the model and the parts shown set it.</summary>
        public float Height
        {
            get
            {
                switch (Model)
                {
                    case DeltaModel.TwoRulers:
                        return SessionSpine + (scaleNumbers ? 22f : 8f) + (showEstimate ? 30f : 0f) + 8f;
                    case DeltaModel.Marker:
                    case DeltaModel.Fill:
                        return MarkerNumber + (HasBottom ? 52f : 12f);
                    case DeltaModel.Compact:
                        return CompactBar + 8f + (HasTop ? 24f : 0f) + (showEstimate ? 24f : 0f) + 6f;
                    default:
                        return BandY + (HasBottom ? 102f : 68f);
                }
            }
        }

        /// <summary>Height over width: the box keeps this shape (about 1 to 4.7 for the ruler with everything shown).</summary>
        public float Aspect => Height / CanvasWidth;

        public DeltaBarDesign Copy() => Json.Read<DeltaBarDesign>(Json.Write(this)) ?? new DeltaBarDesign();

        /// <summary>Puts every option back in its range (a hand-edited settings file can have anything).</summary>
        public void Clean()
        {
            top = Parse(top, DeltaTop.CarBest).ToString();
            light = Parse(light, DeltaLight.Progressive).ToString();
            number = Parse(number, DeltaNumber.Glow).ToString();
            outline = Parse(outline, DeltaOutline.Soft).ToString();
            font = Parse(font, DeltaFont.Regular).ToString();
            model = Parse(model, DeltaModel.Ruler).ToString();
            var nearest = Ranges[0];
            foreach (var r in Ranges)
                if (Math.Abs(r - range) < Math.Abs(nearest - range)) nearest = r;
            range = float.IsNaN(range) ? 2f : nearest;
            decimals = Math.Max(2, Math.Min(3, decimals));
            glow = Unit(glow, 0.6f);
            var fresh = new DeltaBarDesign();
            fasterColour = Colour(fasterColour, fresh.fasterColour);
            slowerColour = Colour(slowerColour, fresh.slowerColour);
            scaleColour = Colour(scaleColour, fresh.scaleColour);
            textColour = Colour(textColour, fresh.textColour);
            accentColour = Colour(accentColour, fresh.accentColour);
            Box.Clean();
        }

        private static float Unit(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(0f, Math.Min(1f, value));

        private static string Colour(string? text, string fallback) => SpeedoColour.TryParse(text, out var argb) ? SpeedoColour.Text(argb) : fallback;

        private static T Parse<T>(string? text, T fallback) where T : struct =>
            text != null && Enum.TryParse(text, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;
    }

    /// <summary>A pair of colours for faster and slower (the "Cores prontas" choice).</summary>
    public sealed class DeltaPalette
    {
        public DeltaPalette(string id, string faster, string slower)
        {
            Id = id;
            Faster = faster;
            Slower = slower;
        }

        public string Id { get; }
        public string Faster { get; }
        public string Slower { get; }

        public void ApplyTo(DeltaBarDesign d)
        {
            d.fasterColour = Faster;
            d.slowerColour = Slower;
        }

        /// <summary>Pairs that read over sky and over night. Blue and yellow also suit red–green colour blindness.</summary>
        public static readonly IReadOnlyList<DeltaPalette> All = new[]
        {
            new DeltaPalette("lime-coral", "#FFCAFF02", "#FFFF6A5C"),
            new DeltaPalette("green-orange", "#FF3DFF7A", "#FFFF9F1A"),
            new DeltaPalette("cyan-magenta", "#FF22E6FF", "#FFFF4FD8"),
            new DeltaPalette("blue-yellow", "#FF4FB2FF", "#FFFFD23F"),
            new DeltaPalette("green-red", "#FF2BFF88", "#FFFF3B5C"),
        };
    }

    /// <summary>What the bar shows now, from the lap tracker's gaps and the player's choice for the upper half.</summary>
    public sealed class DeltaBarReading
    {
        public DeltaTop TopKind = DeltaTop.CarBest;
        /// <summary>The upper reference here, or null when there is none on this path yet.</summary>
        public RefGap? Top;
        /// <summary>The best since the app opened, or null before the first lap of this route.</summary>
        public RefGap? Session;
        /// <summary>The lap (or run) time at the end, at the present gap; null without any reference.</summary>
        public float? Estimate;
        /// <summary>Where the estimate comes from when there is no session best yet (null: the session best).</summary>
        public DeltaTop? EstimateFrom;
        /// <summary>The estimate is a lap; false for the finish of a sprint.</summary>
        public bool EstimateIsLap = true;

        public static DeltaBarReading From(DeltaState s, DeltaTop top)
        {
            var r = new DeltaBarReading { TopKind = top, Session = s.Session, Top = Pick(s, top) };
            r.Estimate = EstimateOf(r, s);
            return r;
        }

        /// <summary>Made from gaps directly (the demo and the tests).</summary>
        public static DeltaBarReading Of(DeltaTop top, RefGap? upper, RefGap? session, DeltaState? all = null)
        {
            var r = new DeltaBarReading { TopKind = top, Top = top == DeltaTop.None ? null : upper, Session = session };
            r.Estimate = EstimateOf(r, all);
            return r;
        }

        private static RefGap? Pick(DeltaState s, DeltaTop top)
        {
            switch (top)
            {
                case DeltaTop.CarBest: return s.CarBest;
                case DeltaTop.AnyCar: return s.AnyCar;
                case DeltaTop.Previous: return s.Previous;
                case DeltaTop.Imported: return s.Imported;
                default: return null;
            }
        }

        /// <summary>
        /// The session best's time plus the gap now. Before the first lap of the session, the upper
        /// reference's; without one, this car's best, any car's best, then the previous lap.
        /// </summary>
        private static float? EstimateOf(DeltaBarReading r, DeltaState? s)
        {
            var from = r.Session;
            DeltaTop? source = null;
            if (from == null && r.Top != null)
            {
                from = r.Top;
                source = r.TopKind;
            }
            if (from == null && s != null)
            {
                foreach (var kind in new[] { DeltaTop.CarBest, DeltaTop.AnyCar, DeltaTop.Previous })
                {
                    from = Pick(s, kind);
                    source = kind;
                    if (from != null) break;
                }
            }
            if (from == null) return null;
            r.EstimateFrom = source;
            r.EstimateIsLap = from.IsLap;
            return Math.Max(0f, from.Time + from.Delta);
        }
    }

    /// <summary>Numbers as the bar writes them.</summary>
    public static class DeltaText
    {
        /// <summary>
        /// "−0.73", "+1.06", "0.00" (a true minus sign); "—" without a value. The culture gives the decimal
        /// sign (the app passes its language's, "−0,73" in Portuguese); none = invariant.
        /// </summary>
        public static string Gap(float? value, int decimals, IFormatProvider? culture = null)
        {
            if (!value.HasValue || float.IsNaN(value.Value)) return "—";
            var text = Math.Abs(value.Value).ToString("F" + decimals, culture ?? CultureInfo.InvariantCulture);
            if (IsZero(value.Value, decimals)) return text;
            return (value.Value < 0f ? "−" : "+") + text;
        }

        /// <summary>The value rounds to zero at these decimals: drawn in the text colour.</summary>
        public static bool IsZero(float value, int decimals) => Math.Abs(value) < 0.5 * Math.Pow(10, -decimals);

        /// <summary>"1:42.318".</summary>
        public static string LapTime(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            var minutes = (int)(seconds / 60f);
            var rest = seconds - minutes * 60;
            if (rest >= 59.9995f)
            {
                minutes++;
                rest = 0f;
            }
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest.ToString("00.000", CultureInfo.InvariantCulture);
        }

        /// <summary>A scale mark: "−2", "−0.5", "0", "+1" (the culture as in <see cref="Gap"/>).</summary>
        public static string Mark(float value, IFormatProvider? culture = null)
        {
            if (Math.Abs(value) < 1e-4f) return "0";
            var a = Math.Abs(value);
            var c = culture ?? CultureInfo.InvariantCulture;
            var text = Math.Abs(a - Math.Round(a)) < 1e-4 ? a.ToString("0", c) : a.ToString("0.0", c);
            return (value < 0f ? "−" : "+") + text;
        }
    }

    /// <summary>A made-up lap for the preview, the boxes editor and the tests: the gaps drift, sometimes past the scale.</summary>
    public static class DeltaBarDemo
    {
        /// <summary>Seconds of the made-up lap.</summary>
        public const double Lap = 24.0;
        public const float SessionTime = 103.120f, CarBestTime = 102.214f, AnyCarTime = 101.503f, PreviousTime = 103.655f, ImportedTime = 100.874f;

        public static DeltaBarReading At(double t, DeltaTop top, bool firstLap = false)
        {
            var p = (float)(((t % Lap) + Lap) % Lap / Lap);
            var session = SessionGap(p);
            var upper = top == DeltaTop.None ? null : new RefGap { Delta = session + (SessionTime - TimeOf(top)) * p + 0.4f * (top == DeltaTop.Previous ? -1f : 1f) * (float)Math.Sin(Math.PI * p * 3), Time = TimeOf(top), IsLap = true };
            return DeltaBarReading.Of(top, upper, firstLap ? null : new RefGap { Delta = session, Time = SessionTime, IsLap = true });
        }

        /// <summary>A still moment, for pictures that must be the same every time.</summary>
        public static DeltaBarReading Still(DeltaTop top) => At(Lap * 0.62, top);

        private static float TimeOf(DeltaTop top) =>
            top == DeltaTop.AnyCar ? AnyCarTime : top == DeltaTop.Previous ? PreviousTime : top == DeltaTop.Imported ? ImportedTime : CarBestTime;

        private static float SessionGap(float p)
        {
            const double tau = Math.PI * 2;
            var x = Math.Max(0.0, Math.Min(1.0, p / 0.1));
            var start = x * x * (3 - 2 * x);
            return (float)(start * (1.05 * Math.Sin(tau * 0.85 * p + 0.4) + 0.62 * Math.Sin(tau * 2.6 * p + 1.3) + 0.32 * Math.Sin(tau * 5.2 * p + 0.2)));
        }
    }
}
