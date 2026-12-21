using System.Collections.Generic;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Dynamics;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>The kinds of box a preset can hold.</summary>
    public enum BoxKind
    {
        Delta,
        /// <summary>The ghost of the delta's reference seen from above (a radar), alone or with the bar.</summary>
        Radar,
        Inputs,
        Tyres,
        Slip,
        Car,
        /// <summary>A context box: the Forza Paddock's tunes for the car on a car or tune screen.</summary>
        Tunes,
        /// <summary>A context box: the car on screen, the tune on it and the player's notes.</summary>
        CarNotes,
        /// <summary>The configurable speedometer (its look is a <see cref="SpeedoDesign"/>).</summary>
        Speedometer,
        /// <summary>A context box: the routes of the championship the player is in, and a car to pick (ADR-0030).</summary>
        Races,
        // The boxes that stand in for the game's own HUD (the owner, 2026-12-10), from Frame.Hud.
        /// <summary>The lap counter ("2/3"), or the progress in a sprint ("47%").</summary>
        Laps,
        /// <summary>The game's timing rows: target, lap, last, best and race time.</summary>
        Times,
        /// <summary>The race position and its last change.</summary>
        Position,
        /// <summary>The heading (free roam too); north is taken as +Z, not checked against the game.</summary>
        Compass,
        // The car's dynamics (the owner, 2026-12-11), from Frame.Drift, Frame.GForce and Frame.Suspension.
        /// <summary>The drift angle: where the car points against where it goes.</summary>
        Drift,
        /// <summary>The G-force radar (after FH Companion's G-meter): the G now, its trail and the car's records.</summary>
        GForce,
        /// <summary>The four wheels' suspension travel, bump-stop hits and hanging wheels.</summary>
        Suspension,
        // The controller boxes (the owner, 2026-12-12), from Frame.Pad and Frame.GhostPad.
        /// <summary>The player's own inputs on a controller: the controller itself, or what the game receives.</summary>
        Pad,
        /// <summary>The ghost's inputs on a controller: the same ghost the delta bar and the ghost marks follow.</summary>
        GhostPad,
        // More speedometers (the owner, 2026-12-13: "dar a possibilidade da pessoa usar mais de um velocímetro"), each
        // with its own design and place (SpeedoSlots). Saved by name, so they come last and nothing before them moves.
        /// <summary>A second speedometer, with a design of its own.</summary>
        Speedometer2,
        /// <summary>A third speedometer, with a design of its own.</summary>
        Speedometer3,
        // The race's numbers in one strip (the owner, 2026-12-19, from the cards' demo: "todos os overlays novos que foram
        // desenhados"). Saved by name, so its place here is free.
        /// <summary>The lap, the time now, the best and the delta side by side in one thin box.</summary>
        HudStrip,
        // The player's own pictures (a player's suggestion, passed on by the owner on 2026-12-14: a team logo, the
        // channel's name, a gamertag), one picture per box (ImageBoxes). Saved by name, so they come last too.
        /// <summary>The first picture box.</summary>
        Image,
        /// <summary>The second picture box.</summary>
        Image2,
        /// <summary>The third picture box.</summary>
        Image3,
        /// <summary>The fourth picture box.</summary>
        Image4,
    }

    /// <summary>Everything the boxes draw, taken at one moment.</summary>
    public sealed class Frame
    {
        public Packet? Packet;
        /// <summary>A packet arrived in the last second.</summary>
        public bool Fresh;
        public int PacketsPerSecond;
        public DeltaState Delta = DeltaState.None;
        public InputSample[] Trace = new InputSample[0];
        /// <summary>The tyres right now (any small slide shows here).</summary>
        public SlipState Slip = new SlipState();
        /// <summary>What the slip box warns about now: only slides worth it (see <see cref="SlipJudge"/>).</summary>
        public SlipState SlipAlert = new SlipState();
        /// <summary>The last warning, for the moments the box stays up after it.</summary>
        public SlipState LastSlip = new SlipState();
        /// <summary>A warning came in the last moments, so the slip box stays up a little.</summary>
        public bool SlipRecently;
        /// <summary>The car changed a few seconds ago.</summary>
        public bool CarJustChanged;
        /// <summary>What the screen shows, read by OCR in the menus (null when not read).</summary>
        public ScreenContext? Screen;
        /// <summary>The car's name and its likely tune, when the app knows them (the car box).</summary>
        public Garage.CarInfo? Car;
        /// <summary>The speedometer's reading from the last packet.</summary>
        public SpeedoReading Speedo = new SpeedoReading();
        /// <summary>The championship the player is in, and the car to pick for it (null when none).</summary>
        public Races.RacesBoard? Races;
        /// <summary>What the boxes standing in for the game's HUD show (laps, times, position, heading).</summary>
        public HudReading Hud = HudReading.None;
        /// <summary>The drift angle and the drift on now (the drift angle box).</summary>
        public DriftReading Drift = DriftReading.None;
        /// <summary>The G now, its trail and the car's records (the G-force radar).</summary>
        public GForceReading GForce = GForceReading.None;
        /// <summary>The four wheels' suspension (the suspension box).</summary>
        public SuspensionReading Suspension = SuspensionReading.None;
        /// <summary>
        /// The player's controller box (the owner, 2026-12-12): what the game receives while driving
        /// (<see cref="Pad.PadSource.Game"/>); the app puts the physical controller's reading here instead when
        /// the box's source is the controller and one is found.
        /// </summary>
        public Pad.PadInputs Pad = Core.Pad.PadInputs.Nothing;
        /// <summary>The ghost's controller box: what the ghost of the marks did at the player's place (ADR-0029).</summary>
        public Pad.PadInputs GhostPad = Core.Pad.PadInputs.Nothing;

        /// <summary>
        /// The game keeps sending a car whose world stands still: the loading screens before an event (the owner's print of
        /// 2026-12-21, the speedometer and the car box over "Total Ultimate Skills"). The car's place, speeds, forces and
        /// engine have not moved for <see cref="TelemetrySession.FrozenMs"/>: not driving, so the driving boxes hide.
        /// </summary>
        public bool Frozen;

        public bool Driving => Fresh && Packet != null && Packet.HasCar && !Frozen;

        /// <summary>Below this (km/h) the car stands.</summary>
        public const float StandingKmh = 5f;

        /// <summary>
        /// No car moving and no race clock running. The game's sign-up shows over the world with the car
        /// standing and the Data Out still sending (the owner's print of 2026-12-04, with the app's
        /// speedometer at 0 km/h on it): not driving, for the upcoming races box.
        /// </summary>
        public bool Standing => !Driving || (Packet!.SpeedKmh < StandingKmh && !Packet.InTimedEvent);
    }

    /// <summary>
    /// When the car box shows (the owner, 2026-12-15: "Dar a opção do overlay \"carro\" de permanecer visivel na tela,
    /// exceto em menus e telas de loading"): for a few seconds after a car change and with the car standing (the first
    /// rule, the default), or all the time while driving. Never in the menus, a pause or a loading screen: the game sends
    /// no car there (<see cref="Frame.Driving"/>).
    /// </summary>
    public enum CarBoxShow { Change, Driving }

    /// <summary>
    /// When each box shows by itself, once a preset is loaded (ADR-0025). These are the first rules
    /// of the prototype, to be adjusted with the owner.
    /// </summary>
    public static class BoxRules
    {
        /// <param name="carShow">When the car box shows (its option, <see cref="CarBoxShow"/>).</param>
        public static bool ShouldShow(BoxKind kind, Frame f, CarBoxShow carShow = CarBoxShow.Change)
        {
            // Context boxes follow the screen, not the driving.
            if (kind == BoxKind.Tunes) return f.Screen != null && f.Screen.HasSomethingToShow;
            // The notes come up with the tunes on the tunes screen, even for a car not recognised (they say
            // so); on a car grid only for a car the site knows (the owner, 2026-12-08).
            if (kind == BoxKind.CarNotes)
                return f.Screen != null && f.Screen.Info.Kind != ScreenKind.None && (f.Screen.Car != null || f.Screen.Info.Kind == ScreenKind.Tunes);
            // In the menus between the races of a championship; it hides when the car moves (ADR-0030, item 4).
            if (kind == BoxKind.Races) return f.Races != null && f.Races.Visible && f.Standing;
            if (!f.Driving) return false;
            switch (kind)
            {
                case BoxKind.Delta:
                case BoxKind.Radar:
                // The ghost's controller with its ghost, in events (it says when the event has none).
                case BoxKind.GhostPad:
                    return f.Delta.InEvent;
                // The HUD's own reading stays a moment over the packet without the lap clock at each line
                // (HudTracker.HoldMs): these boxes stand in for the game's and must not blink as the lap changes.
                case BoxKind.Laps:
                case BoxKind.Times:
                case BoxKind.HudStrip:
                    return f.Hud.InEvent;
                // 0 outside events; 1 all through Rivals and solo events (the game sends no field count).
                case BoxKind.Position:
                    return f.Hud.InEvent && f.Hud.Position > 0;
                case BoxKind.Slip:
                    return f.SlipRecently;
                // Around a drift (its option's default), or all the time while driving.
                case BoxKind.Drift:
                    return f.Drift.Show == DriftShow.Always || f.Drift.Recently;
                // After a car change and standing (the default), or all the time while driving (its option, 2026-12-15).
                case BoxKind.Car:
                    return carShow == CarBoxShow.Driving || f.CarJustChanged || f.Packet!.SpeedKmh < 3f;
                // The rest, the player's pictures too (like the compass): all the time while driving. A picture
                // box with no picture is kept hidden by the overlay manager (ImageBoxes).
                default:
                    return true;
            }
        }
    }

    /// <summary>Turns the stream of packets into what the boxes show. Not thread-safe: lock around it.</summary>
    public sealed class TelemetrySession
    {
        public const uint TraceWindowMs = 8000;
        public const long FreshMs = 1000;
        public const long SlipHoldMs = 2000;
        public const long CarShowMs = 8000;
        /// <summary>
        /// The car's physics this long without a single change is a frozen world (a loading screen), not a car standing:
        /// a standing car still shakes a little in the numbers, and revving at the start changes the engine.
        /// </summary>
        public const long FrozenMs = 700;

        private readonly LapTracker _laps;
        private readonly InputTrace _trace = new InputTrace();
        private readonly SlipJudge _judge = new SlipJudge();
        private readonly SpeedoTracker _speedo;
        private readonly HudTracker _hud = new HudTracker();
        private readonly DriftTracker _drift = new DriftTracker();
        private readonly GForceTracker _gforce;
        private readonly SuspensionTracker _suspension = new SuspensionTracker();
        // The controller boxes' gear flashes: the player's gear, and the ghost's at the player's place.
        private readonly Pad.GearFlash _ownFlash = new Pad.GearFlash();
        private readonly Pad.GearFlash _ghostFlash = new Pad.GearFlash();
        private GhostValues? _ghost;
        private readonly Queue<long> _arrivals = new Queue<long>();
        private Packet? _last;
        private long _lastAt;
        private SlipState _slip = new SlipState();
        private SlipState _alert = new SlipState();
        private readonly SlipHold _slipHold = new SlipHold();
        private long _slipAt = long.MinValue / 2;
        private long _carChangedAt = long.MinValue / 2;
        private int _carOrdinal;
        private long? _stillSince;

        /// <param name="engines">Where the speedometer keeps the learned engine curves (none in the tests).</param>
        /// <param name="gforce">Where the G-force radar keeps each car's records (none in the tests and the samples).</param>
        public TelemetrySession(IReferenceStore? store = null, IEngineStore? engines = null, IGForceStore? gforce = null)
        {
            _speedo = new SpeedoTracker(engines);
            _laps = new LapTracker(store);
            _gforce = new GForceTracker(gforce);
        }

        public LapTracker Laps => _laps;

        /// <summary>The speedometer's lights and gear changes (its thresholds can be set per car).</summary>
        public SpeedoTracker Speedo => _speedo;

        /// <summary>When the slip box warns (its sensitivity and kinds can be set).</summary>
        public SlipJudge Slip => _judge;

        /// <summary>
        /// Which reference the ghost marks on the speedometers and pedals follow (the radar's choice; set
        /// from any thread).
        /// </summary>
        public GhostRef GhostKind { get; set; } = GhostRef.CarBest;

        /// <summary>Which reference the times box's "Target" row shows (its option; set from any thread).</summary>
        public HudTarget HudTarget { get; set; } = HudTarget.CarBest;

        /// <summary>
        /// What the championship says about the race being driven (its laps and kind), or null: the app
        /// sets it while the championship's race "now" is the one driven, and the demo with its lap's
        /// length (set from any thread).
        /// </summary>
        public HudRace? HudRace { get; set; }

        /// <summary>The angle (degrees, 5–30) a drift needs, for the drift angle box (its option; set from any thread).</summary>
        public float DriftThreshold { get; set; } = DriftTracker.DefaultThreshold;

        /// <summary>When the drift angle box shows (its option; set from any thread).</summary>
        public DriftShow DriftShow { get; set; } = DriftShow.Drifting;

        /// <summary>The G-force radar's smoothing, 0–0.95 (its option; FH Companion's 0.4 by default; set from any thread).</summary>
        public float GForceSmoothing { get; set; } = GForceTracker.DefaultSmoothing;

        /// <summary>
        /// The G-force radar's records per car: reset the car in use (<see cref="GForceTracker.ResetCar"/>),
        /// write them when the app closes (<see cref="GForceTracker.Flush"/>), or export and import them.
        /// </summary>
        public GForceTracker GForce => _gforce;

        /// <summary>The last car driven (a packet with a car), or null: its number, class and PI.</summary>
        public Packet? LastCar { get; private set; }

        public void Update(Packet p, long nowMs)
        {
            if (_last != null && p.HasCar && SamePhysics(_last, p)) _stillSince ??= _lastAt;
            else _stillSince = null;
            _last = p;
            _lastAt = nowMs;
            _arrivals.Enqueue(nowMs);
            while (_arrivals.Count > 0 && nowMs - _arrivals.Peek() > 1000) _arrivals.Dequeue();

            _laps.Update(p);
            _hud.Update(p, _laps.State, nowMs, HudTarget);
            _drift.Threshold = DriftThreshold;
            _drift.Show = DriftShow;
            _drift.Update(p, nowMs);
            _gforce.Smoothing = GForceSmoothing;
            _gforce.Update(p, nowMs);
            _suspension.Update(p, _laps.State, nowMs);
            var ghost = GhostMarks.At(_laps.State, GhostKind);
            _ghost = ghost;
            _ownFlash.Update(p.HasCar ? p.Gear : -1, nowMs);
            _ghostFlash.Update(ghost?.Gear ?? -1, nowMs);
            _trace.Add(p, ghost);
            _speedo.Update(p, nowMs);
            _speedo.Reading.Ghost = ghost;
            _slip = SlipAnalyzer.Analyze(p);
            _alert = _judge.Update(p, nowMs, _slip);
            _alert.Angle = _drift.Angle;
            _alert.SideG = p.AccelerationX / GForceTracker.G;
            _alert.Ratio = p.TireSlipRatio;
            _slipHold.Step(_alert);
            if (_alert.Any) _slipAt = nowMs;
            if (p.HasCar) LastCar = p;
            if (p.HasCar && p.CarOrdinal != _carOrdinal)
            {
                _carOrdinal = p.CarOrdinal;
                _carChangedAt = nowMs;
            }
        }

        public Frame Snapshot(long nowMs)
        {
            while (_arrivals.Count > 0 && nowMs - _arrivals.Peek() > 1000) _arrivals.Dequeue();
            var fresh = _last != null && nowMs - _lastAt <= FreshMs;
            var delta = fresh ? _laps.State : DeltaState.None;
            return new Frame
            {
                Packet = _last,
                Fresh = fresh,
                Frozen = fresh && _stillSince.HasValue && nowMs - _stillSince.Value >= FrozenMs,
                PacketsPerSecond = _arrivals.Count,
                Delta = delta,
                Trace = _trace.Window(TraceWindowMs),
                Slip = _slip,
                SlipAlert = _alert,
                LastSlip = _slipHold.Last,
                SlipRecently = nowMs - _slipAt <= SlipHoldMs,
                CarJustChanged = nowMs - _carChangedAt <= CarShowMs,
                Speedo = _speedo.Reading.Clone(),
                Hud = _hud.Read(_last, fresh, delta, nowMs, HudRace),
                Drift = DriftOf(fresh, nowMs),
                GForce = _gforce.Read(fresh, nowMs),
                Suspension = _suspension.Read(fresh, nowMs),
                Pad = fresh && _last!.HasCar ? Pad.PadInputs.FromPacket(_last, _ownFlash, nowMs) : Pad.PadInputs.Nothing,
                // The same ghost as the marks on the speedometers and pedals, at the player's place.
                GhostPad = delta.InEvent && _ghost.HasValue ? Pad.PadInputs.FromGhost(_ghost.Value, _ghostFlash, nowMs) : Pad.PadInputs.Nothing,
            };
        }

        /// <summary>Whether two packets carry the very same physics: the car's place, speeds, turning, forces and engine.</summary>
        private static bool SamePhysics(Packet a, Packet b) =>
            a.PositionX == b.PositionX && a.PositionY == b.PositionY && a.PositionZ == b.PositionZ
            && a.VelocityX == b.VelocityX && a.VelocityY == b.VelocityY && a.VelocityZ == b.VelocityZ
            && a.AngularVelocityX == b.AngularVelocityX && a.AngularVelocityY == b.AngularVelocityY && a.AngularVelocityZ == b.AngularVelocityZ
            && a.AccelerationX == b.AccelerationX && a.AccelerationY == b.AccelerationY && a.AccelerationZ == b.AccelerationZ
            && a.CurrentEngineRpm == b.CurrentEngineRpm;

        /// <summary>The drift reading, with the box's options as they are now (they may change between packets).</summary>
        private DriftReading DriftOf(bool fresh, long nowMs)
        {
            _drift.Threshold = DriftThreshold;
            _drift.Show = DriftShow;
            return _drift.Read(fresh, nowMs);
        }
    }
}
