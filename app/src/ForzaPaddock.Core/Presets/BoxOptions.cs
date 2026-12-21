using System;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Presets
{
    /// <summary>
    /// The inputs box's models (the owner, 2026-11-28: "the previous one, this current one, maybe another
    /// kind"): his TELEMETRY reference (the default), the first box (trace and bars) and a wheel.
    /// </summary>
    public enum InputsModel
    {
        /// <summary>A vertical label, the trace, three bars and a round dial with the gear and speed.</summary>
        Telemetry,
        /// <summary>The first box: the last seconds of throttle, brake and steering, and two bars.</summary>
        Classic,
        /// <summary>A steering wheel that turns, the pedals as bars, and the gear.</summary>
        Wheel,
    }

    /// <summary>The tyres box: around a car seen from above (the default), or the first 2 × 2 grid.</summary>
    public enum TyresModel { Car, Grid }

    /// <summary>
    /// The upcoming races box's formats (ADR-0030, item 5; the owner chose to have all three): a list
    /// down one side (B, the default: it fits beside the game's menus at 16:9), the routes side by side
    /// (A), or the race on now large with the others small (C).
    /// </summary>
    public enum RacesModel { List, SideBySide, Focus }

    /// <summary>
    /// The look of the laps, times and position boxes: the app's own (the default), or like the game's own
    /// HUD, drawn by the app with its own fonts (a suggestion, after the Legacy speedometer the owner asked for).
    /// </summary>
    public enum HudLook { Paddock, Legacy }

    /// <summary>The compass box: a heading tape (the default), or a ring like the edge of the game's minimap.</summary>
    public enum CompassModel { Tape, Ring }

    /// <summary>
    /// The drift angle box's looks (the owner, 2026-12-11: one like the delta bar's ruler, one simpler and
    /// minimal): a ruler from −range to +range (the default), or a big number over a thin half-arc.
    /// </summary>
    public enum DriftLook { Ruler, Minimal }

    /// <summary>
    /// Where the ruler look writes the drift's number (the owner, 2026-12-11: "pode ficar em baixo em vez de
    /// na esquerda, ou pelo menos dar essa opção de posicionamento"): under the ruler (the default), over
    /// it, on its left (the first layout), on its right, or nowhere (only the ruler and the peak's flag).
    /// Under and over, the ruler takes the box's whole width.
    /// </summary>
    public enum DriftReadoutPlace { Below, Above, Left, Right, Hidden }

    /// <summary>The G-force radar's looks: FH Companion's "Classic circle" (the default, the owner's pick), or only rings and the dot.</summary>
    public enum GForceLook { Classic, Minimal }

    /// <summary>The suspension box's looks: four bars laid out like the car (the default), or four lines over the last seconds.</summary>
    public enum SuspensionLook { Bars, Trace }

    /// <summary>What the suspension box writes under each bar: the travel used in %, or in mm (when the game gives them).</summary>
    public enum SuspensionUnit { Percent, Millimetres }

    /// <summary>
    /// What the standard boxes show and when the slip box warns: the player's, kept in the app's settings
    /// (Overlays page). The look of the boxes is <see cref="BoxStyle"/>; this is their content.
    /// </summary>
    [DataContract]
    public sealed class BoxOptions
    {
        [DataMember(Order = 1)] public string inputs = nameof(InputsModel.Telemetry);
        [DataMember(Order = 2)] public string tyres = nameof(TyresModel.Car);
        [DataMember(Order = 3)] public string slipSensitivity = nameof(SlipSensitivity.Medium);
        [DataMember(Order = 4)] public bool warnSpin = true;
        [DataMember(Order = 5)] public bool warnLock = true;
        [DataMember(Order = 6)] public bool warnUnder = true;
        [DataMember(Order = 7)] public bool warnOver = true;
        /// <summary>The slip box says what the slide cost ("−4 km/h").</summary>
        [DataMember(Order = 8)] public bool slipCost = true;
        /// <summary>The ghost on the pedals' bars (ADR-0029): a thin purple tick at its level.</summary>
        [DataMember(Order = 9)] public bool ghostBars = true;
        /// <summary>The ghost on the pedals' graph: its throttle in solid purple, its brake dashed.</summary>
        [DataMember(Order = 10)] public bool ghostGraph = true;
        /// <summary>Only the ghost's brake, so the box does not fill up.</summary>
        [DataMember(Order = 11)] public bool ghostBrakeOnly;
        /// <summary>The upcoming races box's format (<see cref="RacesModel"/>).</summary>
        [DataMember(Order = 12)] public string races = nameof(RacesModel.List);
        /// <summary>The car suggestion under the routes, at the sign-up (ADR-0030, item 6).</summary>
        [DataMember(Order = 13)] public bool racesCarPick = true;
        /// <summary>Only cars off the meta lists in the suggestion (the box's own button).</summary>
        [DataMember(Order = 14)] public bool racesOffMeta;
        /// <summary>The box hides this many seconds after the last championship screen; 0 = it stays in the menus.</summary>
        [DataMember(Order = 15)] public int racesHide;
        // The boxes that stand in for the game's HUD (2026-12-10).
        /// <summary>The laps box's look (<see cref="HudLook"/>).</summary>
        [DataMember(Order = 16)] public string lapsLook = nameof(HudLook.Paddock);
        /// <summary>The times box's look (<see cref="HudLook"/>).</summary>
        [DataMember(Order = 17)] public string timesLook = nameof(HudLook.Paddock);
        /// <summary>The position box's look (<see cref="HudLook"/>).</summary>
        [DataMember(Order = 18)] public string positionLook = nameof(HudLook.Paddock);
        /// <summary>A thin bar with the lap's (or the race's, when known) progress under the laps.</summary>
        [DataMember(Order = 19)] public bool lapsBar = true;
        /// <summary>The distance left to the finish, when a stored lap of the route gives it.</summary>
        [DataMember(Order = 20)] public bool lapsRemaining = true;
        /// <summary>Which reference the "Target" row shows (<see cref="HudTarget"/>).</summary>
        [DataMember(Order = 21)] public string timesTarget = nameof(HudTarget.CarBest);
        /// <summary>The times box's rows: target, lap, last lap (the game has no such row), best, race time.</summary>
        [DataMember(Order = 22)] public bool timesRowTarget = true;
        [DataMember(Order = 23)] public bool timesRowLap = true;
        [DataMember(Order = 24)] public bool timesRowLast;
        [DataMember(Order = 25)] public bool timesRowBest = true;
        [DataMember(Order = 26)] public bool timesRowTotal = true;
        /// <summary>Decimals of the times, 1–3 (3, like the game).</summary>
        [DataMember(Order = 27)] public int timesDecimals = 3;
        /// <summary>A "!" before the time of a lap with a rewind.</summary>
        [DataMember(Order = 28)] public bool timesFlag = true;
        /// <summary>An arrow and a colour for a few seconds after the position changes.</summary>
        [DataMember(Order = 29)] public bool positionChange = true;
        /// <summary>The compass box's model (<see cref="CompassModel"/>).</summary>
        [DataMember(Order = 30)] public string compassModel = nameof(CompassModel.Tape);
        /// <summary>The heading in degrees on the compass ("247°").</summary>
        [DataMember(Order = 31)] public bool compassDegrees = true;
        // The one-strip HUD's cells besides the lap and the time now, which are always there (2026-12-19, Hud/HudStrip.cs).
        /// <summary>This event's best lap (a sprint: the target of <see cref="timesTarget"/>).</summary>
        [DataMember(Order = 80)] public bool stripBest = true;
        /// <summary>The gap to the delta bar's reference, in its colours.</summary>
        [DataMember(Order = 81)] public bool stripDelta = true;
        /// <summary>The race clock (a sprint's is its time now already).</summary>
        [DataMember(Order = 82)] public bool stripTotal;
        /// <summary>The distance left to the finish.</summary>
        [DataMember(Order = 83)] public bool stripLeft;
        // The car's dynamics (2026-12-11).
        /// <summary>The drift angle box's look (<see cref="Presets.DriftLook"/>).</summary>
        [DataMember(Order = 32)] public string driftLook = nameof(DriftLook.Ruler);
        /// <summary>The ruler's scale, ± degrees: one of <see cref="DriftRangeChoices"/>.</summary>
        [DataMember(Order = 33)] public int driftRange = 60;
        /// <summary>The angle (degrees) a drift needs, <see cref="MinDriftThreshold"/>–<see cref="MaxDriftThreshold"/>.</summary>
        [DataMember(Order = 34)] public int driftThreshold = 10;
        /// <summary>When the drift angle box shows (<see cref="Dynamics.DriftShow"/>).</summary>
        [DataMember(Order = 35)] public string driftShow = nameof(DriftShow.Drifting);
        /// <summary>The drift's peak marked on the box, with its value.</summary>
        [DataMember(Order = 36)] public bool driftPeak = true;
        /// <summary>The G-force radar's look (<see cref="Presets.GForceLook"/>).</summary>
        [DataMember(Order = 37)] public string gforceLook = nameof(GForceLook.Classic);
        /// <summary>The G-force radar's scale (<see cref="Dynamics.GForceScale"/>).</summary>
        [DataMember(Order = 38)] public string gforceScale = nameof(GForceScale.Auto);
        /// <summary>The trail of the last seconds.</summary>
        [DataMember(Order = 39)] public bool gforceTrail = true;
        /// <summary>The trail's length (s), <see cref="MinTrailSeconds"/>–<see cref="MaxTrailSeconds"/>.</summary>
        [DataMember(Order = 40)] public int gforceTrailSeconds = 2;
        /// <summary>The car's envelope (the most it held in each direction).</summary>
        [DataMember(Order = 41)] public bool gforceEnvelope = true;
        /// <summary>The car's peaks on the four sides.</summary>
        [DataMember(Order = 42)] public bool gforcePeaks = true;
        /// <summary>The force the driver feels (outwards in a corner, forwards braking) instead of the car's acceleration.</summary>
        [DataMember(Order = 43)] public bool gforceFelt = true;
        /// <summary>The dot coloured by the G (green to red), else white.</summary>
        [DataMember(Order = 44)] public bool gforceColourByG = true;
        /// <summary>The suspension box's look (<see cref="Presets.SuspensionLook"/>).</summary>
        [DataMember(Order = 45)] public string suspensionLook = nameof(SuspensionLook.Bars);
        /// <summary>The unit under each bar (<see cref="Presets.SuspensionUnit"/>).</summary>
        [DataMember(Order = 46)] public string suspensionUnit = nameof(SuspensionUnit.Percent);
        /// <summary>A bar flashes red at the bump stop and blue with the wheel hanging.</summary>
        [DataMember(Order = 47)] public bool suspensionAlert = true;
        /// <summary>Each wheel's bump-stop hits this lap (the last minute in free roam).</summary>
        [DataMember(Order = 48)] public bool suspensionCount = true;
        /// <summary>The trace's length (s), <see cref="MinTraceSeconds"/>–<see cref="MaxTraceSeconds"/>.</summary>
        [DataMember(Order = 49)] public int suspensionTraceSeconds = 5;
        /// <summary>
        /// The G-force radar's smoothing in %, 0–<see cref="MaxGForceSmoothing"/> (FH Companion's 40 by default):
        /// how much of the value before the G shown keeps.
        /// </summary>
        [DataMember(Order = 50)] public int gforceSmoothing = 40;
        // The drift's number (the owner, 2026-12-11: "dar essa opção de posicionamento, redimensionamento do número, etc.").
        /// <summary>Where the ruler look writes the number (<see cref="Presets.DriftReadoutPlace"/>).</summary>
        [DataMember(Order = 51)] public string driftReadout = nameof(DriftReadoutPlace.Below);
        /// <summary>
        /// The drift's number in % of its natural size for its place, <see cref="MinDriftReadoutSize"/>–<see cref="MaxDriftReadoutSize"/>,
        /// in both looks; the painter makes it smaller when the box has no room for it.
        /// </summary>
        [DataMember(Order = 52)] public int driftReadoutSize = 100;
        /// <summary>The small arrow beside the number, on the side of the slide, in both looks.</summary>
        [DataMember(Order = 53)] public bool driftArrow = true;
        // The controller boxes (the owner, 2026-12-12): the player's own and the ghost's.
        /// <summary>The player's controller box's look (<see cref="Pad.PadLook"/>).</summary>
        [DataMember(Order = 54)] public string padLook = nameof(Pad.PadLook.Auto);
        /// <summary>The ghost's controller box's look (<see cref="Pad.PadLook"/>; Auto = the player's box's look).</summary>
        [DataMember(Order = 55)] public string ghostPadLook = nameof(Pad.PadLook.Auto);
        /// <summary>Where the player's box takes its inputs (<see cref="Pad.PadSourceChoice"/>).</summary>
        [DataMember(Order = 56)] public string padSource = nameof(Pad.PadSourceChoice.Controller);
        /// <summary>The controller looks' lit triggers, bumpers, sticks and middle buttons ("#RRGGBB"), both boxes.</summary>
        [DataMember(Order = 57)] public string padHighlight = DefaultPadColour;
        /// <summary>The controller looks' pressed face buttons and d-pad ("#RRGGBB"), both boxes.</summary>
        [DataMember(Order = 58)] public string padFace = DefaultPadColour;
        /// <summary>How the controller looks' lit parts glow (<see cref="Pad.PadGlow"/>), both boxes.</summary>
        [DataMember(Order = 59)] public string padGlow = nameof(Pad.PadGlow.Soft);
        /// <summary>
        /// The boxes' background plate behind the player's controller drawing: off by default, the controller
        /// floating over the game like the owner's HTML overlay. The minimal look always has it.
        /// </summary>
        [DataMember(Order = 60)] public bool padBackground;
        /// <summary>The same for the ghost's controller box.</summary>
        [DataMember(Order = 61)] public bool ghostPadBackground;
        // The picture boxes (a player's suggestion, passed on by the owner on 2026-12-14), one entry per box in the
        // order of ImageBoxes.Kinds; read them with ImageOf and ImageBackgroundOf, which never fail before Clean.
        /// <summary>
        /// Each picture box's picture: the name of the app's copy of it in its images folder, "" for none. Only names
        /// the app gives are kept (<see cref="ImageBoxes.IsSafeName"/>).
        /// </summary>
        [DataMember(Order = 62)] public string[] images = ImageBoxes.CleanNames(null);
        /// <summary>The boxes' background plate behind each picture: off by default, the picture alone over the game.</summary>
        [DataMember(Order = 63)] public bool[] imageBackgrounds = ImageBoxes.CleanFlags(null);
        // The times box's flag for wall and car hits (the owner, 2026-12-15), under timesFlag.
        /// <summary>A lap with a wall or car hit gets the "!" too (estimated: <see cref="HitJudge"/>).</summary>
        [DataMember(Order = 64)] public bool timesHits = true;
        /// <summary>The smallest hit that flags a lap (<see cref="HitSize"/>: Light, Medium or Strong; Medium by default).</summary>
        [DataMember(Order = 65)] public string timesHitMin = nameof(HitSize.Medium);
        // The owner's requests of 2026-12-15 (the car box always on, free colours).
        /// <summary>When the car box shows (<see cref="CarBoxShow"/>): after a car change and standing (the first rule), or all the time while driving.</summary>
        [DataMember(Order = 67)] public string carShow = nameof(CarBoxShow.Change);
        /// <summary>The laps box's progress bar ("#RRGGBB"): the app's lime by default, as before 2026-12-15.</summary>
        [DataMember(Order = 68)] public string lapsBarColour = DefaultLapsBarColour;
        // The colours of the meanings every box shares (2026-12-18, item A7 of the UX pass: a ready palette for colour-blind
        // players, Look/ColourBlindPalette.cs). The overlays' own by default; BoxPainter reads them at each picture.
        /// <summary>Good: grip to spare, a place won, the throttle, a lap that is the best ("#RRGGBB"): the overlays' green by default.</summary>
        [DataMember(Order = 69)] public string goodColour = DefaultGoodColour;
        /// <summary>Bad: past the limit, a place lost, the brake, a hot tyre, the bump stop ("#RRGGBB"): the overlays' red by default.</summary>
        [DataMember(Order = 70)] public string badColour = DefaultBadColour;
        /// <summary>A warning: near the limit, a warm tyre, a flagged lap ("#RRGGBB"): the overlays' amber by default.</summary>
        [DataMember(Order = 71)] public string warnColour = DefaultWarnColour;
        /// <summary>Cold: a cold tyre, a wheel hanging ("#RRGGBB"): the overlays' blue by default.</summary>
        [DataMember(Order = 72)] public string coldColour = DefaultColdColour;
        // The upcoming races (the owner, 2026-12-19: "tem que ter opção de ver o desenho da pista", and the season and weather).
        /// <summary>The upcoming races' track drawings; off leaves their room to the texts.</summary>
        [DataMember(Order = 90)] public bool racesTrack = true;
        /// <summary>Each race's season, weather and time of day, when the sign-up said them.</summary>
        [DataMember(Order = 91)] public bool racesConditions = true;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new BoxOptions();
            foreach (var field in typeof(BoxOptions).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        /// <summary>
        /// The members that stay the app's, whatever the preset (the agent's suggestion, 2026-12-14): every other member
        /// is part of a preset's snapshot (<see cref="PresetLooks"/>). The slip box's sensitivity, which also sets the Xbox
        /// controller's understeer and oversteer grips (ADR-0035); the angle a drift needs, which says what a drift is,
        /// not how its box looks; and the races box's "only off the meta" button, which the player flips on the box itself
        /// at a sign-up.
        /// </summary>
        public static readonly string[] AppWide = { nameof(slipSensitivity), nameof(driftThreshold), nameof(racesOffMeta) };

        /// <summary>Takes the <see cref="AppWide"/> members from <paramref name="from"/>, the rest left as it is.</summary>
        public void KeepAppWide(BoxOptions from)
        {
            foreach (var name in AppWide)
            {
                var field = typeof(BoxOptions).GetField(name, BindingFlags.Instance | BindingFlags.Public)!;
                field.SetValue(this, field.GetValue(from));
            }
        }

        public InputsModel Inputs => Parse(inputs, InputsModel.Telemetry);
        public TyresModel Tyres => Parse(tyres, TyresModel.Car);
        public SlipSensitivity SlipSensitivity => Parse(slipSensitivity, SlipSensitivity.Medium);
        public RacesModel Races => Parse(races, RacesModel.List);
        public HudLook LapsLook => Parse(lapsLook, HudLook.Paddock);
        public HudLook TimesLook => Parse(timesLook, HudLook.Paddock);
        public HudLook PositionLook => Parse(positionLook, HudLook.Paddock);
        public HudTarget TimesTarget => Parse(timesTarget, HudTarget.CarBest);
        /// <summary>The smallest hit that flags a lap; never None (that would flag every lap's "no hit").</summary>
        public HitSize TimesHitMin
        {
            get
            {
                var size = Parse(timesHitMin, HitSize.Medium);
                return size == HitSize.None ? HitSize.Medium : size;
            }
        }

        /// <summary>The choices for <see cref="timesHitMin"/>, the most sensitive first.</summary>
        public static readonly string[] HitSizeChoices = { nameof(HitSize.Light), nameof(HitSize.Medium), nameof(HitSize.Strong) };
        public CompassModel Compass => Parse(compassModel, CompassModel.Tape);
        public DriftLook DriftLook => Parse(driftLook, DriftLook.Ruler);
        public DriftShow DriftShow => Parse(driftShow, DriftShow.Drifting);
        public DriftReadoutPlace DriftReadout => Parse(driftReadout, DriftReadoutPlace.Below);
        public GForceLook GForceLook => Parse(gforceLook, GForceLook.Classic);
        public GForceScale GForceScale => Parse(gforceScale, GForceScale.Auto);
        public SuspensionLook SuspensionLook => Parse(suspensionLook, SuspensionLook.Bars);
        public SuspensionUnit SuspensionUnit => Parse(suspensionUnit, SuspensionUnit.Percent);
        public Pad.PadLook PadLook => Parse(padLook, Pad.PadLook.Auto);
        public Pad.PadLook GhostPadLook => Parse(ghostPadLook, Pad.PadLook.Auto);
        public Pad.PadSourceChoice PadSource => Parse(padSource, Pad.PadSourceChoice.Controller);
        public Pad.PadGlow PadGlow => Parse(padGlow, Pad.PadGlow.Soft);
        public CarBoxShow CarShow => Parse(carShow, CarBoxShow.Change);

        /// <summary>The laps box's bar by default: the overlays' lime (BoxPainter.Accent), the colour it always had.</summary>
        public const string DefaultLapsBarColour = "#CAFF02";

        /// <summary>
        /// The swatches offered for <see cref="lapsBarColour"/> (the agent's suggestion): the overlays' lime, white, blue,
        /// green, red and amber; any other colour comes from "Personalizada…".
        /// </summary>
        public static readonly string[] LapsBarChoices = { DefaultLapsBarColour, "#FFFFFF", "#3B82F6", "#10B981", "#F5455F", "#F59E0B" };

        /// <summary>The meanings' colours by default: the green, red, amber and blue the overlays always had (BoxPainter's).</summary>
        public const string DefaultGoodColour = "#3DDC84";
        public const string DefaultBadColour = "#FF5A5A";
        public const string DefaultWarnColour = "#FFB020";
        public const string DefaultColdColour = "#4AA3FF";

        /// <summary>The controller looks' colours by default: white, like the owner's HTML overlay.</summary>
        public const string DefaultPadColour = "#FFFFFF";

        /// <summary>
        /// The looks in the order the options offer them: Auto, the two DualSense looks (the photo first, the one
        /// Auto picks), the three Xbox looks (the black photo first, the one Auto picks since 2026-12-15, then the
        /// white photo and the drawing) and the minimal one. Not the enum's order, which only grows at its end.
        /// </summary>
        public static readonly Pad.PadLook[] PadLookChoices =
        {
            Pad.PadLook.Auto, Pad.PadLook.DualSensePhoto, Pad.PadLook.DualSense,
            Pad.PadLook.XboxPhotoBlack, Pad.PadLook.XboxPhotoWhite, Pad.PadLook.Xbox, Pad.PadLook.Minimal,
        };

        /// <summary>The colours offered for <see cref="padHighlight"/> (the owner's HTML overlay's): white, lime, blue, green.</summary>
        public static readonly string[] PadHighlightChoices = { "#FFFFFF", "#B8E600", "#3B82F6", "#10B981" };

        /// <summary>The colours offered for <see cref="padFace"/> (the owner's HTML overlay's): white, lime, blue, red.</summary>
        public static readonly string[] PadFaceChoices = { "#FFFFFF", "#B8E600", "#3B82F6", "#F5455F" };

        /// <summary>
        /// The look the player's controller box draws: its choice, or for Auto the controller read (the photo
        /// DualSense for a DualSense, the black photo Xbox for anything else or none).
        /// </summary>
        public Pad.PadLook ResolvePadLook(Pad.PadFamily family) => Resolve(PadLook, family);

        /// <summary>
        /// The look the ghost's controller box draws: its choice, or for Auto the player's box's look, so the
        /// two match side by side.
        /// </summary>
        public Pad.PadLook ResolveGhostPadLook(Pad.PadFamily family) =>
            GhostPadLook == Pad.PadLook.Auto ? ResolvePadLook(family) : GhostPadLook;

        /// <summary>
        /// Auto: the photo DualSense for a DualSense (since 2026-12-12, the owner's own picture: "Pq não usar a
        /// foto do meu html?"), and since 2026-12-15 the black photo Xbox wherever it drew the Xbox: an Xbox
        /// controller, another one or none (the game's values, the ghost's), so the Inputs tab's example, which
        /// acts out an Xbox with no controller found, shows what the overlay shows (the agent's suggestion when the
        /// owner asked for the photo Xbox). A build without a photo's pictures draws its drawing instead (the app).
        /// </summary>
        private static Pad.PadLook Resolve(Pad.PadLook look, Pad.PadFamily family) =>
            look != Pad.PadLook.Auto ? look : family == Pad.PadFamily.DualSense ? Pad.PadLook.DualSensePhoto : Pad.PadLook.XboxPhotoBlack;

        /// <summary>A colour as "#RRGGBB" ("#rgb" and a missing "#" are taken too), or <paramref name="fallback"/> when it is not one.</summary>
        public static string CleanColour(string? text, string fallback = DefaultPadColour) =>
            Look.AppLook.TryParse(text, out var rgb) ? "#" + (rgb & 0xffffff).ToString("X6", System.Globalization.CultureInfo.InvariantCulture) : fallback;

        /// <summary>The choices for <see cref="timesDecimals"/>.</summary>
        public const int MinDecimals = 1, MaxDecimals = 3;

        /// <summary>The choices for <see cref="racesHide"/>, in seconds.</summary>
        public static readonly int[] RacesHideChoices = { 0, 15, 30, 60 };

        /// <summary>The choices for <see cref="driftRange"/>, in ± degrees.</summary>
        public static readonly int[] DriftRangeChoices = { 45, 60, 90 };

        /// <summary>The ranges of <see cref="driftThreshold"/> (degrees), <see cref="gforceTrailSeconds"/> and <see cref="suspensionTraceSeconds"/> (s), and <see cref="gforceSmoothing"/> (%).</summary>
        public const int MinDriftThreshold = 5, MaxDriftThreshold = 30;
        public const int MinTrailSeconds = 1, MaxTrailSeconds = 5;
        public const int MinTraceSeconds = 2, MaxTraceSeconds = 10;
        public const int MaxGForceSmoothing = 90;

        /// <summary>The range of <see cref="driftReadoutSize"/> (%).</summary>
        public const int MinDriftReadoutSize = 50, MaxDriftReadoutSize = 200;

        public void Clean()
        {
            inputs = Inputs.ToString();
            tyres = Tyres.ToString();
            slipSensitivity = SlipSensitivity.ToString();
            races = Races.ToString();
            if (Array.IndexOf(RacesHideChoices, racesHide) < 0) racesHide = 0;
            lapsLook = LapsLook.ToString();
            timesLook = TimesLook.ToString();
            positionLook = PositionLook.ToString();
            timesTarget = TimesTarget.ToString();
            compassModel = Compass.ToString();
            timesDecimals = Math.Max(MinDecimals, Math.Min(MaxDecimals, timesDecimals));
            timesHitMin = TimesHitMin.ToString();
            driftLook = DriftLook.ToString();
            if (Array.IndexOf(DriftRangeChoices, driftRange) < 0) driftRange = 60;
            driftThreshold = Math.Max(MinDriftThreshold, Math.Min(MaxDriftThreshold, driftThreshold));
            driftShow = DriftShow.ToString();
            gforceLook = GForceLook.ToString();
            gforceScale = GForceScale.ToString();
            gforceTrailSeconds = Math.Max(MinTrailSeconds, Math.Min(MaxTrailSeconds, gforceTrailSeconds));
            suspensionLook = SuspensionLook.ToString();
            suspensionUnit = SuspensionUnit.ToString();
            suspensionTraceSeconds = Math.Max(MinTraceSeconds, Math.Min(MaxTraceSeconds, suspensionTraceSeconds));
            gforceSmoothing = Math.Max(0, Math.Min(MaxGForceSmoothing, gforceSmoothing));
            driftReadout = DriftReadout.ToString();
            driftReadoutSize = Math.Max(MinDriftReadoutSize, Math.Min(MaxDriftReadoutSize, driftReadoutSize));
            padLook = PadLook.ToString();
            ghostPadLook = GhostPadLook.ToString();
            padSource = PadSource.ToString();
            padGlow = PadGlow.ToString();
            padHighlight = CleanColour(padHighlight);
            padFace = CleanColour(padFace);
            carShow = CarShow.ToString();
            lapsBarColour = CleanColour(lapsBarColour, DefaultLapsBarColour);
            goodColour = CleanColour(goodColour, DefaultGoodColour);
            badColour = CleanColour(badColour, DefaultBadColour);
            warnColour = CleanColour(warnColour, DefaultWarnColour);
            coldColour = CleanColour(coldColour, DefaultColdColour);
            images = ImageBoxes.CleanNames(images);
            imageBackgrounds = ImageBoxes.CleanFlags(imageBackgrounds);
        }

        /// <summary>A picture box's picture (the name of the app's copy), "" for none, for any other box and for a name the app does not give.</summary>
        public string ImageOf(BoxKind kind)
        {
            var slot = ImageBoxes.SlotOf(kind);
            var name = slot >= 0 && images != null && slot < images.Length ? images[slot] : null;
            return name != null && ImageBoxes.IsSafeName(name) ? name : "";
        }

        /// <summary>Whether a picture box draws the boxes' background plate behind its picture.</summary>
        public bool ImageBackgroundOf(BoxKind kind)
        {
            var slot = ImageBoxes.SlotOf(kind);
            return slot >= 0 && imageBackgrounds != null && slot < imageBackgrounds.Length && imageBackgrounds[slot];
        }

        /// <summary>Gives a picture box its picture ("" for none); any other box is left alone.</summary>
        public void SetImage(BoxKind kind, string name)
        {
            var slot = ImageBoxes.SlotOf(kind);
            if (slot < 0) return;
            images = ImageBoxes.CleanNames(images);
            images[slot] = ImageBoxes.IsSafeName(name) ? name : "";
        }

        /// <summary>Turns a picture box's background plate on or off; any other box is left alone.</summary>
        public void SetImageBackground(BoxKind kind, bool on)
        {
            var slot = ImageBoxes.SlotOf(kind);
            if (slot < 0) return;
            imageBackgrounds = ImageBoxes.CleanFlags(imageBackgrounds);
            imageBackgrounds[slot] = on;
        }

        /// <summary>
        /// Puts the drift and G-force choices the session's trackers use on it (the threshold, when the drift
        /// box shows, the smoothing); call it inside the hub's Configure, like <see cref="ApplyTo(SlipJudge)"/>.
        /// </summary>
        public void ApplyDynamicsTo(TelemetrySession session)
        {
            session.DriftThreshold = Math.Max(MinDriftThreshold, Math.Min(MaxDriftThreshold, driftThreshold));
            session.DriftShow = DriftShow;
            session.GForceSmoothing = Math.Max(0, Math.Min(MaxGForceSmoothing, gforceSmoothing)) / 100f;
        }

        /// <summary>Puts the slip choices on the session's judge.</summary>
        public void ApplyTo(SlipJudge judge)
        {
            judge.Sensitivity = SlipSensitivity;
            judge.WarnSpin = warnSpin;
            judge.WarnLock = warnLock;
            judge.WarnUnder = warnUnder;
            judge.WarnOver = warnOver;
        }

        private static T Parse<T>(string? text, T fallback) where T : struct =>
            text != null && Enum.TryParse(text, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;
    }
}
