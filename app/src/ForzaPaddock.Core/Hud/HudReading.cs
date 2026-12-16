namespace ForzaPaddock.Core.Hud
{
    /// <summary>
    /// Which reference the times box's "Target" row shows (the box's option): the delta bar's references,
    /// or none.
    /// </summary>
    public enum HudTarget
    {
        /// <summary>This car's best ever on this route (the delta bar's own reference; the default).</summary>
        CarBest,
        /// <summary>The best of any car of this car's class on this route.</summary>
        AnyCar,
        /// <summary>This car's best on this route since the app opened.</summary>
        Session,
        /// <summary>A lap another player exported (LABS › Voltas).</summary>
        Imported,
        /// <summary>No target.</summary>
        None,
    }

    /// <summary>
    /// What the app knows about the race being driven from outside the Data Out: the championship's
    /// screens (ADR-0030) give its laps and whether it is a circuit; the demo drive also gives its lap's
    /// length. Immutable, so any thread can swap it.
    /// </summary>
    public sealed class HudRace
    {
        /// <summary>The race's laps, or null when not known (sprints have none).</summary>
        public readonly int? TotalLaps;
        /// <summary>True for a circuit, false for a sprint, null when not known.</summary>
        public readonly bool? Circuit;
        /// <summary>
        /// DistanceTraveled of a lap or of the whole sprint, when it is not the game's (about 5,950): the
        /// made-up drive of the demo counts metres (<see cref="Telemetry.SyntheticDrive.LapLength"/>). Null
        /// for the game.
        /// </summary>
        public readonly float? LapUnits;

        public HudRace(int? totalLaps, bool? circuit, float? lapUnits = null)
        {
            TotalLaps = totalLaps.HasValue && totalLaps.Value > 0 ? totalLaps : null;
            Circuit = circuit;
            LapUnits = lapUnits.HasValue && lapUnits.Value > 0f ? lapUnits : null;
        }
    }

    /// <summary>
    /// What the boxes that stand in for the game's HUD draw (laps, times, position, compass), taken at
    /// one moment by <see cref="HudTracker.Read"/>. Times are seconds.
    /// </summary>
    public sealed class HudReading
    {
        /// <summary>Nothing to show. Shared: never change it (<see cref="HudTracker.Read"/> always gives a new one).</summary>
        public static readonly HudReading None = new HudReading();

        /// <summary>
        /// The lap clock runs (<see cref="Telemetry.DeltaState.InEvent"/>), or stopped only a moment ago in
        /// the same event (the packet at each line has no lap clock: <see cref="HudTracker.HoldMs"/>).
        /// </summary>
        public bool InEvent;
        /// <summary>
        /// The lap shown, like the game's counter: 0 while the car is still on the grid behind the line
        /// at the start, then 1, 2… (the game's LapNumber + 1). In a sprint it is not drawn.
        /// </summary>
        public int Lap;
        /// <summary>The race's laps, from the championship (null when not known: Rivals, events not read).</summary>
        public int? TotalLaps;
        /// <summary>True for a circuit, false for a sprint, null while not known.</summary>
        public bool? Circuit;
        /// <summary>How much of this lap (circuit) or run (sprint) is done, 0–1; the grid stretch counts as 0.</summary>
        public float? Progress;
        /// <summary>How much of the whole race is done, 0–1: known on a circuit with its laps known, and in a sprint.</summary>
        public float? RaceProgress;
        /// <summary>
        /// Metres to the finish, when a stored lap (circuit) or whole run (sprint) of this route gives its
        /// path, and on a circuit the laps left are known.
        /// </summary>
        public float? RemainingMetres;
        /// <summary>The race clock (the game's, from the go; only meaningful <see cref="InEvent"/>).</summary>
        public float RaceTime;
        /// <summary>The lap clock (on a circuit it starts again at the line).</summary>
        public float LapTime;
        /// <summary>The last finished lap of this event, or null.</summary>
        public float? LastLap;
        /// <summary>The best finished lap of this event (null in a sprint and before the first lap ends).</summary>
        public float? EventBest;
        /// <summary>The last finished lap is this event's best.</summary>
        public bool LastWasEventBest;
        /// <summary>The event's best lap had a rewind.</summary>
        public bool EventBestRewound;
        /// <summary>The biggest wall or car hit of the event's best lap (<see cref="HitJudge"/>).</summary>
        public HitSize EventBestHit;
        /// <summary>The chosen reference's whole lap or run time (<see cref="HudTarget"/>), or null.</summary>
        public float? Target;
        /// <summary>A rewind happened during this lap (the game flags such a lap; Auto Drive cannot be seen).</summary>
        public bool LapRewound;
        /// <summary>The last finished lap had a rewind.</summary>
        public bool LastRewound;
        /// <summary>
        /// The biggest wall or car hit of this lap so far (the game flags a lap for a crash too; the Data Out has no such
        /// field, so <see cref="HitJudge"/> estimates it). The times box flags it from the size its option asks.
        /// </summary>
        public HitSize LapHit;
        /// <summary>The biggest hit of the last finished lap.</summary>
        public HitSize LastHit;
        /// <summary>The race position (the game's; 1 in solo events), 0 when not in an event.</summary>
        public int Position;
        /// <summary>Places won (positive) or lost (negative) in the last change of position.</summary>
        public int PositionChange;
        /// <summary>The position changed in the last few seconds (<see cref="HudTracker.ChangeHoldMs"/>).</summary>
        public bool PositionChangedRecently;
        /// <summary>
        /// Where the car faces, in degrees clockwise from +Z (0–360; 90 = +X). The app takes +Z as north,
        /// like its maps; that was never checked against the game's own compass.
        /// </summary>
        public float Heading;
        /// <summary>A packet with a car is fresh, so <see cref="Heading"/> means something (free roam too).</summary>
        public bool HasHeading;

        /// <summary>A copy that can be changed without touching this one.</summary>
        public HudReading Clone() => (HudReading)MemberwiseClone();
    }
}
