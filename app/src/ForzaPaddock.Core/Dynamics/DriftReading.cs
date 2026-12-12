namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>When the drift angle box shows (its option): only around a drift (the default), or all the time while driving.</summary>
    public enum DriftShow
    {
        /// <summary>While drifting and for <see cref="DriftTracker.ShowAfterSeconds"/> after the drift ends.</summary>
        Drifting,
        /// <summary>Whenever the car is driven (a dash when the angle cannot be read).</summary>
        Always,
    }

    /// <summary>
    /// The angle between where the car points and where it goes, taken at one moment by
    /// <see cref="DriftTracker.Read"/>. Degrees; positive = the nose points right of the way the car travels
    /// (a slide in a right-hand corner, the tail out to the left).
    /// </summary>
    public sealed class DriftReading
    {
        /// <summary>Nothing to show. Shared: never change it (<see cref="DriftTracker.Read"/> always gives a new one).</summary>
        public static readonly DriftReading None = new DriftReading();

        /// <summary>No drift ended yet (the value of <see cref="SinceEnd"/>).</summary>
        public const float NoDriftYet = 999f;

        /// <summary>
        /// The angle in degrees, lightly smoothed (<see cref="DriftTracker.SmoothMs"/>): positive = the nose
        /// right of the way the car travels. 0 when not <see cref="Valid"/>.
        /// </summary>
        public float Angle;
        /// <summary>
        /// The angle means something: a fresh packet with a car above <see cref="DriftTracker.MinKmh"/>,
        /// moving forwards. Otherwise the box shows nothing or a dash.
        /// </summary>
        public bool Valid;
        /// <summary>
        /// A drift is on: |<see cref="Angle"/>| reached <see cref="Threshold"/> and stayed there for
        /// <see cref="DriftTracker.StartHoldMs"/>; it ends after <see cref="DriftTracker.EndHoldMs"/> below it.
        /// </summary>
        public bool Drifting;
        /// <summary>The side the nose points to: +1 right, −1 left, 0 straight (or not valid).</summary>
        public int Side;
        /// <summary>
        /// The largest |angle| of the drift on now, or of the last one for <see cref="DriftTracker.PeakKeepMs"/>
        /// after it ended; 0 otherwise. Always positive: its side is <see cref="PeakSide"/>.
        /// </summary>
        public float Peak;
        /// <summary>The side of <see cref="Peak"/>: +1 right, −1 left, 0 when there is no peak.</summary>
        public int PeakSide;
        /// <summary>How long the drift on now has lasted (s), or the last one while its <see cref="Peak"/> is kept; else 0.</summary>
        public float DriftSeconds;
        /// <summary>Seconds since the last drift ended: 0 while drifting, <see cref="NoDriftYet"/> before any.</summary>
        public float SinceEnd = NoDriftYet;
        /// <summary>The threshold in use (degrees, the box's option), for the painter's colours.</summary>
        public float Threshold = DriftTracker.DefaultThreshold;
        /// <summary>When the box shows (the box's option), for <see cref="Telemetry.BoxRules"/>.</summary>
        public DriftShow Show;

        /// <summary>Drifting, or a drift ended less than <see cref="DriftTracker.ShowAfterSeconds"/> ago.</summary>
        public bool Recently => Drifting || SinceEnd <= DriftTracker.ShowAfterSeconds;

        /// <summary>A copy that can be changed without touching this one.</summary>
        public DriftReading Clone() => (DriftReading)MemberwiseClone();
    }
}
