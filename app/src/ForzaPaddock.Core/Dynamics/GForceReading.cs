using System;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>The G-force radar's scale (its option): the car's own (learned), or fixed.</summary>
    public enum GForceScale
    {
        /// <summary>From what the car held (<see cref="GForceReading.Scale"/>; 2 G until it is known).</summary>
        Auto,
        G1,
        G1_5,
        G2,
        G3,
        G4,
    }

    /// <summary>A point of the G-force trail: the car's acceleration in G and how old the point is (s).</summary>
    public struct GPoint
    {
        /// <summary>Sideways, + = the car accelerates to its right (it turns right).</summary>
        public float X;
        /// <summary>Lengthways, + = the car accelerates forwards; braking is negative.</summary>
        public float Z;
        /// <summary>Seconds since the point was taken.</summary>
        public float Age;

        public GPoint(float x, float z, float age)
        {
            X = x;
            Z = z;
            Age = age;
        }
    }

    /// <summary>
    /// What the G-force radar draws, taken at one moment by <see cref="GForceTracker.Read"/>. Every value is
    /// the CAR's acceleration in G (X right +, Z forward +), as the game sends it: the force the driver
    /// feels is the opposite, and the painter flips both signs when the box's "felt force" option is on.
    /// </summary>
    public sealed class GForceReading
    {
        /// <summary>Nothing to show. Shared: never change it (<see cref="GForceTracker.Read"/> always gives a new one).</summary>
        public static readonly GForceReading None = new GForceReading();

        private static readonly GPoint[] NoTrail = new GPoint[0];

        /// <summary>A fresh packet with a car: the values mean something.</summary>
        public bool Valid;
        /// <summary>The car (CarOrdinal) the records belong to; 0 before any.</summary>
        public int Car;
        /// <summary>Sideways G now, smoothed (+ = to the car's right).</summary>
        public float X;
        /// <summary>Lengthways G now, smoothed (+ = forwards, − = braking).</summary>
        public float Z;
        /// <summary>The last seconds of (<see cref="X"/>, <see cref="Z"/>), oldest first (up to <see cref="GForceTracker.TrailSeconds"/>).</summary>
        public GPoint[] Trail = NoTrail;
        /// <summary>The most this car held (G, positive) turning right, turning left, accelerating and braking.</summary>
        public float Right, Left, Accel, Brake;
        /// <summary>
        /// The most combined G this car held in each direction: <see cref="GForceTracker.Sectors"/> sectors of
        /// 10°, sector i around the angle <see cref="GForceTracker.SectorAngle"/>(i) of atan2(Z, X).
        /// </summary>
        public float[] Envelope = new float[GForceTracker.Sectors];
        /// <summary>Seconds this car was driven (above 1 m/s), over every session.</summary>
        public float DrivingSeconds;
        /// <summary>The largest combined G this car held (the largest sector of <see cref="Envelope"/>).</summary>
        public float Limit;
        /// <summary>
        /// The car's own scale (G): <see cref="Limit"/> × 1.1 rounded up (<see cref="GForceTracker.RoundScale"/>)
        /// once the car was driven <see cref="GForceTracker.ScaleAfterSeconds"/>; before that
        /// <see cref="GForceTracker.DefaultScale"/>.
        /// </summary>
        public float Scale = GForceTracker.DefaultScale;
        /// <summary>
        /// How near the G now is to what the car held in this direction (1 = as much as its record). 0 before
        /// <see cref="GForceTracker.NearnessAfterSeconds"/> of driving this car, under 0.2 G, or where the
        /// envelope is under 0.3 G.
        /// </summary>
        public float Nearness;

        /// <summary>The combined G now.</summary>
        public float Combined => (float)Math.Sqrt(X * X + Z * Z);

        /// <summary>The car's limit is known (driven long enough for <see cref="Nearness"/>).</summary>
        public bool LimitKnown => DrivingSeconds >= GForceTracker.NearnessAfterSeconds;

        /// <summary>The scale to draw with (G): the car's own for <see cref="GForceScale.Auto"/>, else the fixed one.</summary>
        public float ScaleFor(GForceScale choice) => choice switch
        {
            GForceScale.G1 => 1f,
            GForceScale.G1_5 => 1.5f,
            GForceScale.G2 => 2f,
            GForceScale.G3 => 3f,
            GForceScale.G4 => 4f,
            _ => Scale,
        };
    }
}
