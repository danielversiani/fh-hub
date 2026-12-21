using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo.Light;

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
        /// <summary>
        /// A car's full dash, wide and low, for the bottom of the screen (the owner's idea of 2026-12-04, from
        /// another game's cockpit; round 2 of the mockup): a wide oval rev counter under a hood with shift
        /// lights on its brow, two small displays in its wings, and paddle shifters on the sides.
        /// </summary>
        Panel,
        /// <summary>
        /// A wide, low dash in the language of the cards (the owner, 2026-12-19, on the demo: "eu prefiro o tacômetro pra
        /// cima, em baixo da shiftlight, e usando barrinhas em vez de bolinhas, mas dá pra ter as duas coisas como opção"):
        /// the shift lights on top, the RPM as a row of bars (or dots) right under them, then the gear big in the middle,
        /// the speed on the left and the RPM with the learned shift point on the right.
        /// </summary>
        Wide,
        /// <summary>
        /// The small card of the same demo (the owner, 2026-12-19: everything in it goes into the app), taller than wide: the
        /// shift lights on top, the RPM as small bars (or dots) around a big gear, the speed below on the left and the RPM in
        /// numbers on the right.
        /// </summary>
        Compact,
        /// <summary>
        /// Made of light seen through, like a hologram over the game (the owner's round of pictures, 2026-12-20; ADR-0040):
        /// which model and how it looks are in <see cref="SpeedoDesign.light"/>, and the other options do not apply.
        /// </summary>
        Light,
    }

    /// <summary>
    /// How the shift lights are laid out. Legacy's crown and straight bar were its own until 2026-12-15; since then every
    /// model offers them (the owner: "Deixar o \"legacy extras\" disponível pra qualquer velocimetro").
    /// </summary>
    public enum SpeedoLightShape
    {
        /// <summary>A row of round lights inside the gauge.</summary>
        Row,
        /// <summary>An arc of lights over the dial, centred on 12 o'clock (on the models without a round dial, a gentle arc in the lights' place).</summary>
        Crown,
        /// <summary>A straight bar of slanted lights over the dial (on the other models, in the lights' place).</summary>
        Straight,
    }

    /// <summary>The shift lights' colours.</summary>
    public enum SpeedoLightColours
    {
        /// <summary>Green, yellow, then the red zone's colour.</summary>
        Classic,
        /// <summary>The design's text colour, then its red zone's colour (white and pink on Legacy).</summary>
        Design,
    }

    /// <summary>A small dial beside the speedometer (Legacy's, the owner's request of 2026-12-07; every model's since 2026-12-15).</summary>
    public enum SpeedoSatellite
    {
        None,
        Boost,
        Power,
        /// <summary>The g-force: where the car's weight is being thrown.</summary>
        GForce,
    }

    /// <summary>The shape of the RPM fill.</summary>
    public enum SpeedoFill
    {
        Smooth,
        Segments,
        Blocks,
        Ticks,
        /// <summary>A row of round dots, one per segment (the cards' meters, 2026-12-19; the owner wants bars and dots as options).</summary>
        Dots,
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

    /// <summary>The typeface of the numbers (Windows' own, and Barlow, which ships inside the app).</summary>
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
        /// <summary>Barlow Medium, the site's typeface and Legacy's (SIL Open Font License, inside the app).</summary>
        Barlow,
        /// <summary>
        /// Digits drawn as a 5×7 matrix of dots by the app itself (the cards' big numbers, 2026-12-19; no font file). The wide
        /// dash and the compact card draw their big numbers with it; the other layouts fall back to the condensed face until they learn it.
        /// </summary>
        Dots,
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
    public sealed partial class SpeedoDesign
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
        // Order 20 was "redline", the red zone's start as a share of the max rpm: since 2026-12-07 it is where
        // each engine cuts, learned (SpeedoMath.RedFrom). Old files that still carry it are read without it.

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
        /// <summary>Where the first shift light comes on, as a share of the gear's ideal zone (0 = its start).</summary>
        [DataMember(Order = 86)] public float shiftLightsFrom = 0f;
        [DataMember(Order = 87)] public bool showShiftArrow = true;
        [DataMember(Order = 88)] public bool showPower;
        [DataMember(Order = 89)] public bool showBoost;
        [DataMember(Order = 90)] public bool showPedals;
        /// <summary>
        /// The TC and ABS lights were one option until 2026-12-12 (now <see cref="showTc"/> and <see cref="showAbs"/>).
        /// Files keep its name, written as "either light on", so an older app reads them as before; a design saved
        /// before the split takes both lights from it (<see cref="SplitAssists"/>). The painters never read it.
        /// </summary>
        [DataMember(Name = "showAssists", Order = 91)]
        private bool AssistsBeforeSplit
        {
            get => showTc || showAbs;
            set => _assistsBeforeSplit = value;
        }
        private bool _assistsBeforeSplit = true;
        /// <summary>The STAB light: warns before the car slides in a corner.</summary>
        [DataMember(Order = 92)] public bool showStability = true;
        [DataMember(Order = 93)] public string clock = nameof(SpeedoClock.Off);
        /// <summary>
        /// The ghost in purple (ADR-0029): a tip on the round dials and a thin line on the others at its
        /// rpm, and its gear, speed and numbers, small, beside the player's.
        /// </summary>
        [DataMember(Order = 94)] public bool showGhost = true;

        // The shift lights' look and Legacy's extras (the owner's request of 2026-12-07: "lightbar" and the
        // features of the other models, every piece the player's choice). Legacy's own until 2026-12-15, every
        // model's since (the owner: "Deixar o \"legacy extras\" disponível pra qualquer velocimetro"); each model
        // keeps its look until the player turns one on.
        /// <summary>The model's own lights (a row), a crown of lights or a straight bar of slanted lights.</summary>
        [DataMember(Order = 95)] public string lightShape = nameof(SpeedoLightShape.Row);
        [DataMember(Order = 96)] public string lightColours = nameof(SpeedoLightColours.Classic);
        /// <summary>The lights come on from both ends toward the middle, not from the left.</summary>
        [DataMember(Order = 97)] public bool lightsFromEnds;
        /// <summary>The small dial on the upper left and the one on the lower left (beside the others on the wide models, over the Column).</summary>
        [DataMember(Order = 98)] public string dialTop = nameof(SpeedoSatellite.None);
        [DataMember(Order = 99)] public string dialBottom = nameof(SpeedoSatellite.None);
        /// <summary>
        /// Legacy: TC and STAB as two more pieces of the ring around LC and ABS. The other models: their TC, ABS and STAB
        /// lights as pieces of a ring, in Legacy's look, where their lights are.
        /// </summary>
        [DataMember(Order = 100)] public bool ringChips;
        /// <summary>An up and a down chevron by the gear (Legacy's ring; inside the other models' gear box, or by their ring).</summary>
        [DataMember(Order = 101)] public bool gearChevrons;
        /// <summary>
        /// Written by every save since the extras are every model's (2026-12-15). Before, the editor hid them on the
        /// other models but kept their values when the model changed, so a design made from a Legacy style and turned
        /// into another model may carry a crown, small dials or chevrons it never showed: a file without this mark
        /// drops them on a model other than Legacy, so it looks as it did (<see cref="ExtrasEverywhere"/>). An older
        /// app skips it.
        /// </summary>
        [DataMember(Name = "extrasEverywhere", Order = 107)]
        private bool _extrasEverywhere = true;

        // Where the player put each piece (the owner's request of 2026-12-08, SpeedoParts.cs).
        /// <summary>The pieces moved, resized or hidden; empty = the model's own arrangement.</summary>
        [DataMember(Order = 102)] public List<SpeedoPlace> places = new List<SpeedoPlace>();
        /// <summary>The box's height over width since the first piece was placed: it stays, whatever is turned on later.</summary>
        [DataMember(Order = 103)] public float placesAspect;
        /// <summary>The model the pieces were placed in: another model starts from its own arrangement.</summary>
        [DataMember(Order = 104)] public string placesLayout = "";

        // The TC and ABS lights, each on its own (the owner, 2026-12-12: "TCS e ABS estão em um checkbox juntos, tem
        // que ter a opção de ligar/desligar cada um desses individualmente").
        /// <summary>The TC light; on Legacy, the TC piece of the ring (with <see cref="ringChips"/>).</summary>
        [DataMember(Order = 105)] public bool showTc = true;
        /// <summary>The ABS light; on Legacy, the LC and ABS pieces of the ring.</summary>
        [DataMember(Order = 106)] public bool showAbs = true;

        /// <summary>The model of light and its looks, on <see cref="SpeedoLayout.Light"/> only (2026-12-20); left out of the file on the others.</summary>
        [DataMember(Order = 108, EmitDefaultValue = false)] public LightSetup? light;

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
            // A file without even the old option (hand-written) shows both lights.
            _assistsBeforeSplit = true;
            // A file without the mark was saved when only Legacy had the extras.
            _extrasEverywhere = false;
        }

        /// <summary>
        /// What an older file needs once read (the reader allows one such step per type): <see cref="SplitAssists"/>
        /// and <see cref="ExtrasEverywhere"/>.
        /// </summary>
        [OnDeserialized]
        private void AfterReading(StreamingContext context)
        {
            SplitAssists();
            ExtrasEverywhere();
        }

        /// <summary>
        /// A design saved before TC and ABS had options of their own has neither: both follow the old one. One saved
        /// since wrote the old one as "either on", so this changes nothing.
        /// </summary>
        private void SplitAssists()
        {
            if (_assistsBeforeSplit) return;
            showTc = false;
            showAbs = false;
        }

        /// <summary>
        /// A design saved when only Legacy had the extras: on another model they never showed, so they go (the review of
        /// 2026-12-15). Legacy keeps them, and every save from now on writes the mark.
        /// </summary>
        private void ExtrasEverywhere()
        {
            if (!_extrasEverywhere && Layout != SpeedoLayout.Legacy)
            {
                lightShape = nameof(SpeedoLightShape.Row);
                dialTop = nameof(SpeedoSatellite.None);
                dialBottom = nameof(SpeedoSatellite.None);
                ringChips = false;
                gearChevrons = false;
            }
            _extrasEverywhere = true;
        }

        public SpeedoLayout Layout { get => Parse(layout, SpeedoLayout.Dial); set => layout = value.ToString(); }
        public SpeedoFill Fill { get => Parse(fill, SpeedoFill.Smooth); set => fill = value.ToString(); }
        public SpeedoNeedle Needle { get => Parse(needle, SpeedoNeedle.Classic); set => needle = value.ToString(); }
        public SpeedoFrame Frame { get => Parse(frame, SpeedoFrame.Plate); set => frame = value.ToString(); }
        public SpeedoFont Font { get => Parse(font, SpeedoFont.Condensed); set => font = value.ToString(); }
        public SpeedoClock Clock { get => Parse(clock, SpeedoClock.Off); set => clock = value.ToString(); }
        public SpeedoLightShape LightShape { get => Parse(lightShape, SpeedoLightShape.Row); set => lightShape = value.ToString(); }
        public SpeedoLightColours LightColours { get => Parse(lightColours, SpeedoLightColours.Classic); set => lightColours = value.ToString(); }
        public SpeedoSatellite DialTop { get => Parse(dialTop, SpeedoSatellite.None); set => dialTop = value.ToString(); }
        public SpeedoSatellite DialBottom { get => Parse(dialBottom, SpeedoSatellite.None); set => dialBottom = value.ToString(); }

        /// <summary>
        /// Height over width of the box; the box over the game keeps it. Once the player places a piece it is
        /// locked (the owner, 2026-12-08: "a única coisa que vai ser travada é o tamanho (proporção) da caixa
        /// externa").
        /// </summary>
        public float Aspect => places.Count > 0 && placesAspect > 0f ? placesAspect : NaturalAspect;

        /// <summary>
        /// Height over width of each layout as it comes, with what is turned on: the small dials beside a model other
        /// than Legacy make room for themselves (<see cref="Satellites"/>), as Legacy's do.
        /// </summary>
        public float NaturalAspect
        {
            get
            {
                var model = ModelAspect;
                if (Layout == SpeedoLayout.Legacy || !HasSatellites) return model;
                var room = Satellites;
                return (Units * model + room.Top + room.Bottom) / (Units + room.Left);
            }
        }

        /// <summary>Height over width of the model itself, without the small dials beside it (Legacy: with its extras).</summary>
        public float ModelAspect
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
                    case SpeedoLayout.Legacy: return LegacyFrame.Height / LegacyFrame.Width;
                    case SpeedoLayout.Panel: return PanelHeight / PanelWidth;
                    // The demo's card: 420 × 246.
                    case SpeedoLayout.Wide: return 0.585f;
                    // The demo's card: 260 × 300.
                    case SpeedoLayout.Compact: return CompactHeight / Units;
                    case SpeedoLayout.Light: return light?.aspect ?? 0.6f;
                    default: return 1f;
                }
            }
        }

        /// <summary>
        /// Where the small dials sit beside a model other than Legacy (2026-12-15), in the model's own units (its box is 300
        /// wide and 300 × <see cref="ModelAspect"/> tall; negative = left of it or above it), and the room they add. The
        /// agent's suggestion: by the round dials, hugging the rev counter as Legacy's do; on the Column, side by side over
        /// it; on the others, one over the other on the left, or side by side when the model is too low for that. The
        /// places stay the same with one dial or two, except side by side, where a dial alone takes the place nearest
        /// the model.
        /// </summary>
        public SatelliteRoom Satellites
        {
            get
            {
                const float gap = 4f;
                var height = Units * ModelAspect;
                switch (Layout)
                {
                    case SpeedoLayout.Dial:
                    case SpeedoLayout.Arc:
                    {
                        // Legacy's arrangement around the rev counter: its centre and its band's radius.
                        var cy = Layout == SpeedoLayout.Arc ? 148f : 150f;
                        var big = Layout == SpeedoLayout.Arc ? 118f : 120f;
                        var r = SatelliteRadius * big;
                        var reach = SatelliteDistance * big;
                        var x = 150f + reach * (float)Math.Cos(SatelliteTopAngle * Math.PI / 180.0);
                        var topY = cy + reach * (float)Math.Sin(SatelliteTopAngle * Math.PI / 180.0);
                        var bottomY = cy + reach * (float)Math.Sin(SatelliteBottomAngle * Math.PI / 180.0);
                        var left = Math.Max(0f, r * 1.06f - x + 2f);
                        var top = Math.Max(0f, r * 1.06f - topY + 2f);
                        var bottom = Math.Max(0f, bottomY + r * 1.06f - height + 2f);
                        return new SatelliteRoom(x, topY, x, bottomY, r, left, top, bottom);
                    }
                    case SpeedoLayout.Column:
                    {
                        var size = 130f;
                        var r = size / 2.12f;
                        var y = -(size / 2f + gap);
                        return new SatelliteRoom(150f - size / 2f - gap / 2f, y, 150f + size / 2f + gap / 2f, y, r, 0f, size + 2f * gap, 0f);
                    }
                    default:
                    {
                        var stacked = (height - 3f * gap) / 2f;
                        if (stacked >= 60f)
                        {
                            var size = Math.Min(130f, stacked);
                            var x = -(size / 2f + gap);
                            return new SatelliteRoom(x, gap + size / 2f, x, height - gap - size / 2f, size / 2.12f, size + 2f * gap, 0f, 0f);
                        }
                        var side = Math.Max(20f, Math.Min(130f, height - 2f * gap));
                        var near = -(side / 2f + gap);
                        var far = -(side * 1.5f + 2f * gap);
                        var both = DialTop != SpeedoSatellite.None && DialBottom != SpeedoSatellite.None;
                        return new SatelliteRoom(both ? far : near, height / 2f, near, height / 2f, side / 2.12f, both ? 2f * side + 3f * gap : side + 2f * gap, 0f, 0f);
                    }
                }
            }
        }

        /// <summary>
        /// Where the model sits in a box <see cref="Units"/> wide and <paramref name="boxHeight"/> tall with the small dials
        /// beside it: its scale and its top left corner, the model and the dials centred together. Without small dials,
        /// and on Legacy (which makes its own room), it fills the box.
        /// </summary>
        public (float scale, float x, float y) ModelFrame(float boxHeight)
        {
            if (Layout == SpeedoLayout.Legacy || !HasSatellites) return (1f, 0f, 0f);
            var room = Satellites;
            var width = Units + room.Left;
            var height = Units * ModelAspect + room.Top + room.Bottom;
            var s = Math.Min(Units / width, boxHeight / height);
            return (s, (Units - width * s) / 2f + room.Left * s, (boxHeight - height * s) / 2f + room.Top * s);
        }

        /// <summary>The Panel's drawing, in its own units (the mockup's): wide and low, paddles included.</summary>
        public const float PanelWidth = 1820f;
        public const float PanelHeight = 376f;

        /// <summary>The compact card's height, in its units (300 across): the demo's 260 × 300.</summary>
        public const float CompactHeight = 346f;

        /// <summary>Where Legacy's small dials sit: their centres this far from the dial's, in parts of its radius R.</summary>
        public const float SatelliteDistance = 1.46f;
        /// <summary>A small dial's radius, in parts of R.</summary>
        public const float SatelliteRadius = 0.4f;
        /// <summary>The small dials' angles around the dial (degrees clockwise from 3 o'clock): above and below 9 o'clock.</summary>
        public const float SatelliteTopAngle = 203f;
        public const float SatelliteBottomAngle = 157f;

        /// <summary>Whether the speedometer has a small dial beside it.</summary>
        public bool HasSatellites => Layout != SpeedoLayout.Light && (DialTop != SpeedoSatellite.None || DialBottom != SpeedoSatellite.None);

        /// <summary>
        /// Legacy's box around its dial's centre, in parts of its radius R: the dial alone is 1.087 R each way
        /// (300 units over R = 138); lights over it raise the top, small dials widen the left.
        /// </summary>
        public LegacyBox LegacyFrame
        {
            get
            {
                const float plain = 150f / 138f;
                var top = plain;
                if (showShiftLights && LightShape == SpeedoLightShape.Crown) top = 1.21f;
                if (showShiftLights && LightShape == SpeedoLightShape.Straight) top = 1.31f;
                var left = plain;
                if (HasSatellites)
                    left = -SatelliteDistance * (float)Math.Cos(SatelliteTopAngle * Math.PI / 180.0) + SatelliteRadius + 0.06f;
                return new LegacyBox(left, top, plain, plain);
            }
        }

        /// <summary>Whether the layout is round, so the needle and the arc angles apply.</summary>
        public bool IsRound => Layout == SpeedoLayout.Dial || Layout == SpeedoLayout.Arc || Layout == SpeedoLayout.Twin || Layout == SpeedoLayout.Legacy;

        /// <summary>Whether the layout has a scale with marks, numbers and a needle (the round ones and the Painel).</summary>
        public bool HasDial => IsRound || Layout == SpeedoLayout.Panel;

        /// <summary>Whether the RPM runs along an arc, so its start and its sweep apply (the round ones and the compact card).</summary>
        public bool HasArc => IsRound || Layout == SpeedoLayout.Compact;

        /// <summary>Whether the RPM scale can carry its numbers (the ones with a dial, and the compact card inside its arc).</summary>
        public bool HasScaleNumbers => HasDial || Layout == SpeedoLayout.Compact;

        // Where the compact card's numbers have no more room (2026-12-19): the sliders end there, so no part of them does nothing.
        /// <summary>The compact card's largest speed: the shift of its baseline to the end of the arc over it.</summary>
        public const float CompactSpeedSizeTo = 1.4f;
        /// <summary>The compact card's largest gear: its corners reach the marks around it.</summary>
        public const float CompactGearSizeTo = 1.35f;

        /// <summary>The largest speed that the layout draws, for the slider's end; what the design keeps is never changed.</summary>
        public float SpeedSizeTo => Layout == SpeedoLayout.Compact ? CompactSpeedSizeTo : Layout == SpeedoLayout.Wide ? 1f : 2.5f;

        /// <summary>The largest gear that the layout draws, for the slider's end.</summary>
        public float GearSizeTo => Layout == SpeedoLayout.Compact ? CompactGearSizeTo : Layout == SpeedoLayout.Wide ? 1f : 2.5f;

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
            lightShape = LightShape.ToString();
            lightColours = LightColours.ToString();
            dialTop = DialTop.ToString();
            dialBottom = DialBottom.ToString();
            startAngle = ((Number(startAngle, 135f) % 360f) + 360f) % 360f;
            sweepAngle = Clamp(Number(sweepAngle, 270f), 60f, 340f);
            thickness = Clamp(Number(thickness, 10f), 1f, 60f);
            segments = Math.Max(4, Math.Min(120, segments));
            minorTicks = Math.Max(0, Math.Min(9, minorTicks));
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
            if (Layout != SpeedoLayout.Light) light = null;
            else
            {
                (light ??= new LightSetup()).Clean();
                places?.Clear();
            }
            CleanPlaces();
            return this;
        }

        private static string Cut(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

        private static float Number(float value, float fallback) => float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;

        internal static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));

        private static string Colour(string? text, string fallback) => SpeedoColour.TryParse(text, out var argb) ? SpeedoColour.Text(argb) : fallback;
    }

    /// <summary>Legacy's box around its dial's centre, each side in parts of the arc's radius R.</summary>
    public readonly struct LegacyBox
    {
        public LegacyBox(float left, float top, float right, float bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public float Left { get; }
        public float Top { get; }
        public float Right { get; }
        public float Bottom { get; }
        public float Width => Left + Right;
        public float Height => Top + Bottom;
    }

    /// <summary>
    /// The small dials beside a model other than Legacy: their centres and radius in the model's own units, and the room
    /// they add to its left, top and bottom (<see cref="SpeedoDesign.Satellites"/>).
    /// </summary>
    public readonly struct SatelliteRoom
    {
        public SatelliteRoom(float topX, float topY, float bottomX, float bottomY, float radius, float left, float top, float bottom)
        {
            TopX = topX;
            TopY = topY;
            BottomX = bottomX;
            BottomY = bottomY;
            Radius = radius;
            Left = left;
            Top = top;
            Bottom = bottom;
        }

        public float TopX { get; }
        public float TopY { get; }
        public float BottomX { get; }
        public float BottomY { get; }
        public float Radius { get; }
        public float Left { get; }
        public float Top { get; }
        public float Bottom { get; }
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
                    cornerRadius = 2f, font = "Condensed", glow = 0.15f, showTc = true, showAbs = true, showStability = true,
                },
                // Legacy: the game's own speedometer (the owner's request of 2026-12-03, from their prints of
                // 2026-12-04). Drawn by the app in Barlow, a free font inside it: no file of the game. Its greys
                // are white seen through, as in the game (the same share over the prints' light and dark
                // grounds): the arc 29%, the unit 52%, the numbers a little less. The red zone starts
                // at 90% of the max RPM and runs to the end of the dial, as in the prints; the speed is cut,
                // not rounded, like the game's (219 where the app's other boxes said 220).
                new SpeedoDesign
                {
                    name = "Legacy", layout = "Legacy", frame = "None", plate = false, needle = "Line", startAngle = 120f, sweepAngle = 240f,
                    background = "#00000000", frameColour = "#FF8C8C8C", trackColour = "#4AF5F5F5", lowColour = "#FFFFFFFF",
                    highColour = "#FFFFFFFF", redlineColour = "#FFFF1A8C", needleColour = "#FFFFFFFF", textColour = "#FFFFFFFF",
                    dimColour = "#85FFFFFF", accentColour = "#FFFF1A8C", font = "Barlow", italic = true, minorTicks = 0,
                    gradient = false, redlinePulse = false, limiterFlash = false, gearPop = false, smoothing = 0.35f,
                    cornerRadius = 2f,
                },
                // Legacy with extras (the owner's request of 2026-12-07; mockups A and B, every piece an option):
                // a crown of lights over the dial, the g-force and the boost beside it, the pedals inside it,
                // and TC and STAB in the ring.
                new SpeedoDesign
                {
                    name = "Legacy Coroa", layout = "Legacy", frame = "None", plate = false, needle = "Line", startAngle = 120f, sweepAngle = 240f,
                    background = "#00000000", frameColour = "#FF8C8C8C", trackColour = "#4AF5F5F5", lowColour = "#FFFFFFFF",
                    highColour = "#FFFFFFFF", redlineColour = "#FFFF1A8C", needleColour = "#FFFFFFFF", textColour = "#FFFFFFFF",
                    dimColour = "#85FFFFFF", accentColour = "#FFFF1A8C", font = "Barlow", italic = true, minorTicks = 0,
                    gradient = false, redlinePulse = false, limiterFlash = false, gearPop = false, smoothing = 0.35f,
                    cornerRadius = 2f, showShiftLights = true, shiftLights = 15, lightShape = "Crown", dialTop = "GForce",
                    dialBottom = "Boost", showPedals = true, ringChips = true, showStability = true, glow = 0.5f, glowFollowsRpm = false,
                },
                // The other mockup: a straight bar of lights in Legacy's white and pink, lighting from the ends,
                // the power and the boost beside the dial, and chevrons for up and down.
                new SpeedoDesign
                {
                    name = "Legacy Instrumentos", layout = "Legacy", frame = "None", plate = false, needle = "Line", startAngle = 120f, sweepAngle = 240f,
                    background = "#00000000", frameColour = "#FF8C8C8C", trackColour = "#4AF5F5F5", lowColour = "#FFFFFFFF",
                    highColour = "#FFFFFFFF", redlineColour = "#FFFF1A8C", needleColour = "#FFFFFFFF", textColour = "#FFFFFFFF",
                    dimColour = "#85FFFFFF", accentColour = "#FFFF1A8C", font = "Barlow", italic = true, minorTicks = 0,
                    gradient = false, redlinePulse = false, limiterFlash = false, gearPop = false, smoothing = 0.35f,
                    cornerRadius = 2f, showShiftLights = true, shiftLights = 15, lightShape = "Straight",
                    lightColours = "Design", lightsFromEnds = true, dialTop = "Power", dialBottom = "Boost", gearChevrons = true, glow = 0.5f, glowFollowsRpm = false,
                },
                // Only Legacy's small dials, the turbo and the g-force, side by side in a box twice as wide as tall: for
                // a second speedometer beside another one (the owner, 2026-12-13: "mander o legacy (ou só algumas partes
                // do legacy como os gauges extras) e usar um outro velocimetro em outro lugar"). The first built-in style
                // with pieces placed (the agent's suggestion): the rev counter hidden, each dial 2.4 times its size.
                new SpeedoDesign
                {
                    name = "Legacy Mostradores", layout = "Legacy", frame = "None", plate = false, needle = "Line", startAngle = 120f, sweepAngle = 240f,
                    background = "#00000000", frameColour = "#FF8C8C8C", trackColour = "#4AF5F5F5", lowColour = "#FFFFFFFF",
                    highColour = "#FFFFFFFF", redlineColour = "#FFFF1A8C", needleColour = "#FFFFFFFF", textColour = "#FFFFFFFF",
                    dimColour = "#85FFFFFF", accentColour = "#FFFF1A8C", font = "Barlow", italic = true, minorTicks = 0,
                    gradient = false, redlinePulse = false, limiterFlash = false, gearPop = false, smoothing = 0.35f, cornerRadius = 2f,
                    showSpeed = false, showUnit = false, showGear = false, showShiftArrow = false, showTc = false, showAbs = false,
                    showStability = false, dialTop = "Boost", dialBottom = "GForce",
                    places = new List<SpeedoPlace>
                    {
                        new SpeedoPlace { part = nameof(SpeedoPart.Tach), hidden = true },
                        new SpeedoPlace { part = nameof(SpeedoPart.DialTop), moved = true, x = 75f, y = 75f, size = 2.4f },
                        new SpeedoPlace { part = nameof(SpeedoPart.DialBottom), moved = true, x = 225f, y = 75f, size = 2.4f },
                    },
                    placesAspect = 0.5f, placesLayout = "Legacy",
                },
                // The car's full dash (the owner's pick of 2026-12-04, round 2): a wide oval rev counter under a
                // hood, shift lights on its brow, boost and power on the left, the lap and the hour on the right,
                // carbon paddles on the sides. Red from the car's limiter; the lime notch is the learned shift point.
                new SpeedoDesign
                {
                    name = "Painel", layout = "Panel", frame = "None", plate = true, needle = "Wedge", background = "#F50D1113",
                    frameColour = "#FF5D666C", trackColour = "#30FFFFFF", lowColour = "#FFCAFF02", highColour = "#FFCAFF02",
                    redlineColour = "#FFFF4A3D", needleColour = "#FFFF5A36", textColour = "#FFEEF1F3", dimColour = "#FF7D878E",
                    accentColour = "#FFCAFF02", font = "Simple", redlinePulse = false, smoothing = 0.4f,
                    showShiftLights = true, shiftLights = 15, shiftLightsFrom = 0f, showRpm = true, showBoost = true, showPower = true,
                    showPedals = true, clock = "LapTime", cornerRadius = 2f, glow = 0.6f, glowFollowsRpm = false,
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
                    textColour = "#FFFFFFFF", dimColour = "#B3FFFFFF", font = "Simple", showTc = false, showAbs = false, showStability = false,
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
                // The cards' dash (the owner, 2026-12-19): a black rounded card, the shift lights on top, the RPM as a
                // row of bars right under them, the gear big in the middle in dot-matrix digits, the speed on the left,
                // the RPM and the learned shift point on the right. Bars by default; dots are the fill option.
                new SpeedoDesign
                {
                    name = "Painel largo", layout = "Wide", frame = "None", plate = true, needle = "None", fill = "Segments",
                    segments = 32, thickness = 10f, background = "#F5100F0E", frameColour = "#FF2A2724", trackColour = "#2EFFFFFF",
                    lowColour = "#FFF2EFE9", highColour = "#FFF2EFE9", redlineColour = "#FFE23B3B", needleColour = "#FFFF4D1F",
                    textColour = "#FFF2EFE9", dimColour = "#FFA39D95", accentColour = "#FFFF4D1F", font = "Dots", gradient = false,
                    redlinePulse = false, glow = 0f, smoothing = 0.4f, showShiftLights = true, shiftLights = 12, shiftLightsFrom = 0f,
                    showRpm = true, showUnit = true, showPedals = false, clock = "Off", cornerRadius = 14f,
                },
                // The demo's other speedometer (2026-12-19), in the same colours: a small card taller than wide, the RPM as
                // small bars around the gear. Bars by default here too, and the shift lights over them, as the owner asked
                // for the wide one ("em baixo da shiftlight, e usando barrinhas em vez de bolinhas").
                new SpeedoDesign
                {
                    name = "Compacto", layout = "Compact", frame = "None", plate = true, needle = "None", fill = "Segments",
                    segments = 44, thickness = 13f, startAngle = 140f, sweepAngle = 260f, ticks = false, tickNumbers = false,
                    background = "#F5100F0E", frameColour = "#FF2A2724", trackColour = "#2EFFFFFF", lowColour = "#FFF2EFE9",
                    highColour = "#FFF2EFE9", redlineColour = "#FFE23B3B", needleColour = "#FFFF4D1F", textColour = "#FFF2EFE9",
                    dimColour = "#FFA39D95", accentColour = "#FFFF4D1F", font = "Dots", gradient = false, redlinePulse = false, glow = 0f,
                    smoothing = 0.4f, showShiftLights = true, shiftLights = 12, shiftLightsFrom = 0f, showRpm = true, showUnit = true,
                    showPedals = false, clock = "Off", cornerRadius = 14f,
                },
            };
            // The speedometers of light (2026-12-20), from the owner's pictures; the numbers are his.
            list.Add(OfLight("Arco com caixa", 6, 540f / 950f));
            list.Add(OfLight("Moldura de luz", 1, 492f / 1272f));
            list.Add(OfLight("Barra dobrada", 2, 540f / 880f));
            list.Add(OfLight("Monocelha", 3, 434f / 1200f));
            list.Add(OfLight("Anel de fios", 4, 1f));
            list.Add(OfLight("Painel holográfico", 5, 470f / 1500f));
            // Round 4 (2026-12-21): the modern classic, the turbine with its side tab, and the open hexagon.
            list.Add(OfLight("Clássico moderno", 7, 620f / 600f));
            list.Add(OfLight("Turbina", 9, 620f / 720f));
            list.Add(OfLight("Hexágono aberto", 10, 470f / 1200f));
            foreach (var d in list)
            {
                d.Clean();
                d.BuiltIn = true;
            }
            return list;
        }

        private static SpeedoDesign OfLight(string name, int model, float aspect) => new SpeedoDesign
        {
            name = name, layout = nameof(SpeedoLayout.Light), frame = "None", plate = false, background = "#00000000", smoothing = 0.35f,
            light = new LightSetup { model = model, aspect = aspect },
        };

        /// <summary>The style with this name, or null.</summary>
        public static SpeedoDesign? Find(string? name) =>
            BuiltIn.FirstOrDefault(d => string.Equals(d.name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// A free name for a copy: "Brilho neon (meu)", "Brilho neon (meu 2)"… The app passes the word in its
        /// language ("mine" in English: "Neon glow (mine)").
        /// </summary>
        public static string FreeName(string baseName, IEnumerable<string> taken, string mine = "meu")
        {
            var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
            var core = baseName;
            var open = core.LastIndexOf(" (", StringComparison.Ordinal);
            if (open > 0 && core.EndsWith(")", StringComparison.Ordinal)) core = core.Substring(0, open);
            var name = core + " (" + mine + ")";
            for (var i = 2; used.Contains(name); i++) name = core + " (" + mine + " " + i.ToString(CultureInfo.InvariantCulture) + ")";
            return name;
        }
    }
}
