using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Look;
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
        /// <summary>
        /// The delta of the cards' demo (the owner, 2026-12-19): a black card with its numbered label, a ruler of dots lit from
        /// the centre to the gap, the limits at its sides and the gap big, in dots. One reference: the upper one, or the
        /// session best when there is none; or both, the session best in a slimmer row under it (<see cref="DeltaBarDesign.cardTwoRefs"/>).
        /// </summary>
        Card,
        /// <summary>The demo's wide card: the ruler of dots, the big gap, then the gap of each of the three sectors.</summary>
        CardWide,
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
        /// <summary>
        /// The player picked the model himself, in the delta tab. While he has not, the bar follows the boxes' look: a card
        /// when they are cards (<see cref="ForBoxes"/>, 2026-12-19).
        /// </summary>
        [DataMember(Order = 22)] public bool modelPicked;
        /// <summary>
        /// The card models' own frame, apart from <see cref="box"/>: those start with a card and the others with no box, and
        /// going from one model to another changes neither.
        /// </summary>
        [DataMember(Order = 23)] public BoxStyle? cardBox = CardFrame();
        /// <summary>The estimated lap on the card models: off by default, as in the demo, whatever <see cref="showEstimate"/> says of the others.</summary>
        [DataMember(Order = 24)] public bool cardEstimate;
        /// <summary>
        /// The typeface of the bar's text on the models before the cards (the owner, 2026-12-20: "Barra de delta antiga não dá pra
        /// mudar a fonte como nos outros"), from the boxes' list: "" for the bar's own Bahnschrift (normal or condensed, as
        /// <see cref="font"/> says), else a family's name, one that ships with the app or one installed on the PC. The dot
        /// matrix ("Doto") writes the numbers in dots and leaves the words in Bahnschrift, as on the boxes. A name this PC does
        /// not have draws the bar's own, without a word. The cards keep their own typefaces.
        /// </summary>
        [DataMember(Order = 25)] public string typeface = "";
        /// <summary>
        /// The card models follow two references, as the older ones do (the owner, 2026-12-20: "Nos novos não tem a opção de
        /// acompanhar dois tempos. Um em cima e outro em baixo"): the upper one the player picks on top, the session best in a
        /// slimmer row under it; the card grows in height, its width stays. Off by default: one reference, as in the demo.
        /// </summary>
        [DataMember(Order = 26)] public bool cardTwoRefs;

        /// <summary>The frame a card model starts with: the cards' own, at the opacity of the boxes'.</summary>
        public static BoxStyle CardFrame() => new BoxStyle { look = nameof(BoxLookStyle.Cards), border = false };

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
        /// <summary>One of the two models in the cards' language.</summary>
        public bool IsCard => IsCardModel(Model);
        public static bool IsCardModel(DeltaModel model) => model == DeltaModel.Card || model == DeltaModel.CardWide;
        /// <summary>What sits behind the bar: the card models' frame, or the others' box.</summary>
        public BoxStyle Box => IsCard ? cardBox ?? (cardBox = CardFrame()) : box ?? (box = BoxStyle.Bare());
        /// <summary>The estimated lap is drawn (each family of models has its own choice).</summary>
        public bool ShowsEstimate => IsCard ? cardEstimate : showEstimate;
        /// <summary>The pictures behind the bar, in both families of models (the names of the app's copies).</summary>
        public IEnumerable<string> Images
        {
            get
            {
                foreach (var style in new[] { box, cardBox })
                    if (style != null)
                        foreach (var name in style.Images) yield return name;
            }
        }

        public bool HasTop => Top != DeltaTop.None;

        /// <summary>A card drawn with its second row, the session best's: the option is on and there is an upper reference to put over it.</summary>
        public bool CardTwoRows => IsCard && cardTwoRefs && HasTop;

        /// <summary>The height the session best's row adds to a card, and to the wide one.</summary>
        public const float CardSecondRow = 48f, CardWideSecondRow = 36f;

        /// <summary>Whether the bottom row (names and estimated lap) is drawn.</summary>
        public bool HasBottom => showNames || showEstimate;

        /// <summary>The middle of the band between the two rows of ticks, where the seconds are written (Ruler).</summary>
        public float BandY => Pad + (HasTop ? 52f : 14f);

        /// <summary>The demo's sizes of the two cards.</summary>
        public const float CardWidth = 440f, CardWideWidth = 694f;

        /// <summary>The canvas width: 760 units, but the compact model and the cards are narrower.</summary>
        public float CanvasWidth
        {
            get
            {
                switch (Model)
                {
                    case DeltaModel.Compact: return 380f;
                    case DeltaModel.Card: return CardWidth;
                    case DeltaModel.CardWide: return CardWideWidth;
                    default: return Width;
                }
            }
        }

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
                    // The demo's heights; the card gives the estimated lap a row of its own, the wide one has room for it at the top.
                    case DeltaModel.Card:
                        return 123f + (CardTwoRows ? CardSecondRow : 0f) + (cardEstimate ? 28f : 0f);
                    case DeltaModel.CardWide:
                        return 118f + (CardTwoRows ? CardWideSecondRow : 0f);
                    default:
                        return BandY + (HasBottom ? 102f : 68f);
                }
            }
        }

        /// <summary>Height over width: the box keeps this shape (about 1 to 4.7 for the ruler with everything shown).</summary>
        public float Aspect => Height / CanvasWidth;

        /// <summary>
        /// The size of the bar's text as drawn, 1 for its own (the owner, 2026-12-20: "controlar o tamanho das letras ali na hora
        /// de editar o layout"): the delta bar's own text size among the boxes' (<see cref="BoxLook.textSize"/> of
        /// <see cref="BoxKind.Delta"/>), put here by the app before each picture. Never written to a file (the boxes' look
        /// keeps it), and the bar's shape does not change with it.
        /// </summary>
        public float TextScale
        {
            get => _textScale ?? 1f;
            set => _textScale = float.IsNaN(value) || float.IsInfinity(value) || value == 1f ? (float?)null
                : Math.Max(BoxStyle.MinTextSize, Math.Min(BoxStyle.MaxTextSize, value));
        }

        private float? _textScale;

        public DeltaBarDesign Copy() => Json.Read<DeltaBarDesign>(Json.Write(this)) ?? new DeltaBarDesign();

        // ---- The boxes' look ----

        /// <summary>The boxes are cards, as far as the delta bar goes: their shared look, or the one given to this box.</summary>
        public static bool FollowsCards(BoxStyle boxes) => boxes.ForBox(BoxKind.Delta).IsCards;

        /// <summary>
        /// The design to draw beside boxes of this style (the owner's wish of 2026-12-19 that the cards reach every box): while
        /// they are cards, a bar whose model was never picked by hand is the card, in the player's own colours and options,
        /// its frame filled and as opaque as theirs (until he changes the frame itself). Any other is this one. The result is
        /// made for drawing: the kept design does not change, so the classic look brings his bar back.
        /// </summary>
        public DeltaBarDesign ForBoxes(BoxStyle? boxes)
        {
            if (boxes == null || modelPicked || !FollowsCards(boxes)) return this;
            var card = Copy();
            card.model = nameof(DeltaModel.Card);
            if (SameFrame(cardBox, CardFrame()))
            {
                card.cardBox = CardFrame();
                card.cardBox.fill = boxes.fill;
                card.cardBox.opacity = boxes.BackgroundOf(BoxKind.Delta);
                card.cardBox.boxOpacity = boxes.BoxOpacityOf(BoxKind.Delta);
            }
            card.Clean();
            return card;
        }

        private static bool SameFrame(BoxStyle? one, BoxStyle? other)
        {
            if (one == null || other == null) return one == other;
            var (a, b) = (one.Copy(), other.Copy());
            a.Clean();
            b.Clean();
            return Json.Write(a, indent: false) == Json.Write(b, indent: false);
        }

        /// <summary>
        /// Takes what the player changed on <paramref name="shown"/>, the card <see cref="ForBoxes"/> made of this design. Only
        /// picking a model pins it: after any other change (a colour, the reference, the frame) the bar keeps following the
        /// boxes, and the classic look brings back his model, with the change in it where that model has the same option.
        /// </summary>
        public void TakeEdit(DeltaBarDesign shown, BoxStyle boxes)
        {
            if (ReferenceEquals(shown, this)) return;
            shown.Clean();
            var made = ForBoxes(boxes);
            var mine = shown.Copy();
            mine.modelPicked = shown.modelPicked || shown.Model != made.Model;
            if (!mine.modelPicked) mine.model = model;
            // The frame is his only once he changes it, or with a card he picked: until then it goes on as the boxes'.
            if (!(mine.modelPicked && mine.IsCard) && SameFrame(shown.cardBox, made.cardBox)) mine.cardBox = cardBox;
            foreach (var field in typeof(DeltaBarDesign).GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!field.IsLiteral && !field.IsInitOnly) field.SetValue(this, field.GetValue(mine));
        }

        /// <summary>Puts every option back in its range (a hand-edited settings file can have anything).</summary>
        public void Clean()
        {
            top = Parse(top, DeltaTop.CarBest).ToString();
            light = Parse(light, DeltaLight.Progressive).ToString();
            number = Parse(number, DeltaNumber.Glow).ToString();
            outline = Parse(outline, DeltaOutline.Soft).ToString();
            font = Parse(font, DeltaFont.Regular).ToString();
            model = Parse(model, DeltaModel.Ruler).ToString();
            typeface = BoxStyle.FontName(typeface) ?? "";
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
            (box ??= BoxStyle.Bare()).Clean();
            (cardBox ??= CardFrame()).Clean();
            // The model alone says card or ruler (A4 of the 2026-12-21 sweep): the "Estilo" row under Fundo is gone, so a frame
            // saved with it (a card's frame on a ruler, a classic box on a card) goes back to its family's look.
            box.look = nameof(BoxLookStyle.Classic);
            cardBox.look = nameof(BoxLookStyle.Cards);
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
        private DeltaState? _state;
        private SectorGaps? _sectors;

        /// <summary>
        /// The one gap a card shows (2026-12-19): the upper reference's, the one the player chooses, or the session best's
        /// when he chose none or there is none here yet. The cards' half of <see cref="DeltaMainRule"/>, the rule every other box
        /// follows (the classic models' main gap is the session best's).
        /// </summary>
        public RefGap? Main => Top ?? Session;

        /// <summary><see cref="Main"/> is the session best's.</summary>
        public bool MainIsSession => Top == null && Session != null;

        /// <summary>The sectors' gaps to <see cref="Main"/>'s reference; worked out the first time it is asked for (only one model shows them).</summary>
        public SectorGaps Sectors
        {
            get => _sectors ?? (_sectors = _state == null ? new SectorGaps() : SectorGaps.Of(_state, MainIsSession ? DeltaTop.None : TopKind));
            set => _sectors = value;
        }

        /// <summary>
        /// The sectors a wide card shows. With its two references (2026-12-20) they are always the upper reference's, so while
        /// it has no lap here they wait ("—", the car's sector still marked) beside its greyed row, rather than show the
        /// session best's (<see cref="Sectors"/> takes <see cref="Main"/>'s) under the upper one's name.
        /// </summary>
        public SectorGaps SectorsFor(bool twoRows)
        {
            var sectors = Sectors;
            return twoRows && Top == null ? new SectorGaps { Current = sectors.Current } : sectors;
        }

        public static DeltaBarReading From(DeltaState s, DeltaTop top)
        {
            var r = new DeltaBarReading { TopKind = top, Session = s.Session, Top = Pick(s, top), _state = s };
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

    /// <summary>
    /// Numbers as every box writes them (2026-12-21 sweep, T16/T18, sugestão do agente): the one place for gaps, lap times,
    /// clocks and the "no value yet" mark. The culture gives the decimal sign: the app passes its language's
    /// (<c>T.Culture</c>), so Portuguese reads "1:23,456", "+0,433", "23,45 s" and English a dot; none = invariant.
    /// </summary>
    public static class DeltaText
    {
        /// <summary>The one mark for a number that has no value yet (an en dash), drawn in the slot's main colour.</summary>
        public const string None = "–";

        /// <summary>
        /// "−0.73", "+1.06", "0.00" (a true minus sign); <see cref="None"/> without a value. The culture gives the decimal
        /// sign (the app passes its language's, "−0,73" in Portuguese); none = invariant.
        /// </summary>
        public static string Gap(float? value, int decimals, IFormatProvider? culture = null)
        {
            if (!value.HasValue || float.IsNaN(value.Value)) return None;
            var text = Math.Abs(value.Value).ToString("F" + decimals, culture ?? CultureInfo.InvariantCulture);
            if (IsZero(value.Value, decimals)) return text;
            return (value.Value < 0f ? "−" : "+") + text;
        }

        /// <summary>The value rounds to zero at these decimals: drawn in the text colour.</summary>
        public static bool IsZero(float value, int decimals) => Math.Abs(value) < 0.5 * Math.Pow(10, -decimals);

        /// <summary>"1:42.318" (rounded to the millisecond); "1:42,318" with the Portuguese culture.</summary>
        public static string LapTime(float seconds, IFormatProvider? culture = null)
        {
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            var minutes = (int)(seconds / 60f);
            var rest = seconds - minutes * 60;
            if (rest >= 59.9995f)
            {
                minutes++;
                rest = 0f;
            }
            return minutes.ToString(CultureInfo.InvariantCulture) + ":" + rest.ToString("00.000", culture ?? CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A running time as the boxes write it: "0:42.531", or "00:42.531" in the game's look (two-figure minutes), with
        /// 1 to 3 decimals (the Times option). Rounded to the whole millisecond first (a lap of 171.532 s is held as
        /// 171.53199… in a float, and must not lose that millisecond), then cut to <paramref name="decimals"/> like a
        /// running clock. The culture gives the decimal sign ("0:42,531" in Portuguese).
        /// </summary>
        public static string Clock(float seconds, int decimals, IFormatProvider? culture = null, bool twoFigureMinutes = false)
        {
            decimals = Math.Max(BoxOptions.MinDecimals, Math.Min(BoxOptions.MaxDecimals, decimals));
            if (float.IsNaN(seconds) || seconds < 0f) seconds = 0f;
            // About 27 hours at most, so the milliseconds always fit.
            seconds = Math.Min(seconds, 99999f);
            var unit = decimals == 1 ? 10L : decimals == 2 ? 100L : 1000L;
            var ms = (long)Math.Round(seconds * 1000.0, MidpointRounding.AwayFromZero);
            var ticks = ms / (1000L / unit);
            var minutes = ticks / (60L * unit);
            var rest = ticks - minutes * 60L * unit;
            return minutes.ToString(twoFigureMinutes ? "00" : "0", CultureInfo.InvariantCulture) + ":" +
                   (rest / unit).ToString("00", CultureInfo.InvariantCulture) + DecimalSign(culture) +
                   (rest % unit).ToString(decimals == 1 ? "0" : decimals == 2 ? "00" : "000", CultureInfo.InvariantCulture);
        }

        /// <summary>A time that does not exist yet: "-:--.---", or the game's "--:--.---" (the culture's decimal sign).</summary>
        public static string Dashes(int decimals, IFormatProvider? culture = null, bool twoFigureMinutes = false)
        {
            decimals = Math.Max(BoxOptions.MinDecimals, Math.Min(BoxOptions.MaxDecimals, decimals));
            return (twoFigureMinutes ? "--:--" : "-:--") + DecimalSign(culture) + new string('-', decimals);
        }

        /// <summary>Plain seconds with the culture's decimal sign: "23.45" / "23,45" (the caller adds " s").</summary>
        public static string Seconds(float seconds, int decimals, IFormatProvider? culture = null) =>
            (float.IsNaN(seconds) ? 0f : seconds).ToString("F" + Math.Max(0, decimals), culture ?? CultureInfo.InvariantCulture);

        /// <summary>The culture's decimal sign: "." invariant and English, "," in Portuguese.</summary>
        public static string DecimalSign(IFormatProvider? culture) =>
            NumberFormatInfo.GetInstance(culture ?? CultureInfo.InvariantCulture).NumberDecimalSeparator;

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
            var upper = top == DeltaTop.None ? null : new RefGap { Delta = UpperGap(p, top), Time = TimeOf(top), IsLap = true };
            var r = DeltaBarReading.Of(top, upper, firstLap ? null : new RefGap { Delta = SessionGap(p), Time = SessionTime, IsLap = true });
            r.Sectors = Sectors(p, q => top == DeltaTop.None ? SessionGap(q) : UpperGap(q, top));
            return r;
        }

        /// <summary>
        /// The made-up lap's sectors: the whole last lap's at the start of the next, then each one's gap once it is done and the
        /// last lap's (the same made-up lap), held, until then.
        /// </summary>
        private static SectorGaps Sectors(float p, Func<float, float> gap)
        {
            var finished = p < Held;
            var sectors = new SectorGaps { Finished = finished, Current = finished ? -1 : Math.Min(SectorState.Count - 1, (int)(p * SectorState.Count)) };
            for (var k = 0; k < SectorState.Count; k++)
            {
                sectors.Gaps[k] = gap((k + 1f) / SectorState.Count) - gap((float)k / SectorState.Count);
                sectors.Held[k] = !finished && k >= sectors.Current;
            }
            return sectors;
        }

        /// <summary>The share of the made-up lap that still shows the last one's sectors.</summary>
        public const float Held = 0.06f;

        private static float UpperGap(float p, DeltaTop top) =>
            SessionGap(p) + (SessionTime - TimeOf(top)) * p + 0.4f * (top == DeltaTop.Previous ? -1f : 1f) * (float)Math.Sin(Math.PI * p * 3);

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
