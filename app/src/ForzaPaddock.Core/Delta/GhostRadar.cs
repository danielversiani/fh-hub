using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Speedo;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>The lap the ghost drives: the delta bar's upper reference, or one picked for the radar.</summary>
    public enum GhostRef { DeltaTop, Session, CarBest, AnyCar, Previous }

    /// <summary>
    /// The radar of the delta's reference (the owner, 2026-11-29: the top-down view "is not very
    /// different from what the delta bar does", so it is a variation of it, and some players may want
    /// both on at once). A box of its own, so it can be on with the bar or alone, set on the Delta page;
    /// it takes the bar's faster and slower colours. The 3D ghost in the game was dropped: most players,
    /// the owner included, drive with the chase camera, where it cannot sit still.
    /// </summary>
    [DataContract]
    public sealed class GhostRadarDesign
    {
        /// <summary>How far ahead the radar sees, in metres (from the car to its top edge).</summary>
        public static readonly float[] Ranges = { 25f, 40f, 80f };

        [DataMember(Order = 1)] public string reference = nameof(GhostRef.DeltaTop);
        [DataMember(Order = 2)] public float range = 40f;
        /// <summary>The ghost's line ahead, dotted.</summary>
        [DataMember(Order = 3)] public bool showPath = true;
        /// <summary>The distance and the time gap under the radar.</summary>
        [DataMember(Order = 4)] public bool showNumbers = true;
        [DataMember(Order = 5)] public string ghostColour = "#FF5AD1FF";
        /// <summary>The distance rings (10 m, 20 m…) and their numbers.</summary>
        [DataMember(Order = 6)] public bool showRings = true;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new GhostRadarDesign();
            foreach (var field in typeof(GhostRadarDesign).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public GhostRef Reference => Enum.TryParse(reference, out GhostRef r) && Enum.IsDefined(typeof(GhostRef), r) ? r : GhostRef.DeltaTop;

        /// <summary>The reference the radar follows, with the bar's choice when it follows the bar (no upper reference: the session best).</summary>
        public GhostRef Resolve(DeltaTop barTop)
        {
            if (Reference != GhostRef.DeltaTop) return Reference;
            switch (barTop)
            {
                case DeltaTop.CarBest: return GhostRef.CarBest;
                case DeltaTop.AnyCar: return GhostRef.AnyCar;
                case DeltaTop.Previous: return GhostRef.Previous;
                default: return GhostRef.Session;
            }
        }

        public void Clean()
        {
            reference = Reference.ToString();
            var nearest = Ranges[0];
            foreach (var r in Ranges)
                if (Math.Abs(r - range) < Math.Abs(nearest - range)) nearest = r;
            range = float.IsNaN(range) ? 40f : nearest;
            ghostColour = SpeedoColour.TryParse(ghostColour, out var c) ? SpeedoColour.Text(c) : "#FF5AD1FF";
        }

        public GhostRadarDesign Copy() => Json.Read<GhostRadarDesign>(Json.Write(this)) ?? new GhostRadarDesign();
    }

    /// <summary>
    /// Where the ghost is, seen from the car: metres to the right and ahead, with the car going up the
    /// radar. The ghost is where the reference was when its clock read what the lap clock reads now.
    /// </summary>
    public sealed class GhostRadarReading
    {
        public bool HasGhost;
        public GhostRef Kind = GhostRef.CarBest;
        /// <summary>The reference is a lap (false: a whole sprint run).</summary>
        public bool IsLap = true;
        /// <summary>Seconds you are behind (positive) or ahead (negative) of it: the delta.</summary>
        public float Gap;
        /// <summary>Metres along the path from you to the ghost (positive: it is ahead).</summary>
        public float Ahead;
        /// <summary>The ghost's place from the car, in metres: to the right, and ahead.</summary>
        public float Right, Forward;
        /// <summary>The ghost's heading against the car's (radians, positive = turned right).</summary>
        public float Turn;
        /// <summary>The ghost's line around it, from the car's place to a little past the radar's top, as (right, ahead) in metres.</summary>
        public float[] PathRight = new float[0], PathForward = new float[0];
        /// <summary>The reference ended before this lap clock: the ghost waits at the line.</summary>
        public bool Finished;

        public static readonly GhostRadarReading None = new GhostRadarReading();

        /// <summary>The ghost of one of the references the delta follows, or <see cref="None"/>.</summary>
        public static GhostRadarReading From(DeltaState s, GhostRef kind, float range)
        {
            if (!s.InEvent || !s.HasHeading) return None;
            var gap = Pick(s, kind);
            var source = gap?.Source;
            if (gap == null || source == null || source.Samples.Count < 2) return None;

            var dGhost = source.DistanceAtTime(s.LapTime);
            source.PositionAt(dGhost, out var gx, out var gz);
            var r = new GhostRadarReading
            {
                HasGhost = true,
                Kind = kind,
                IsLap = gap.IsLap,
                Gap = gap.Delta,
                Ahead = source.MetresAt(dGhost) - source.MetresAt(gap.At),
                Finished = s.LapTime > source.Time,
            };
            Local(s, gx, gz, out r.Right, out r.Forward);

            // The ghost's own heading, from its path a few metres either side.
            var mGhost = source.MetresAt(dGhost);
            source.PositionAt(source.DistanceAtMetres(mGhost - 3f), out var ax, out var az);
            source.PositionAt(source.DistanceAtMetres(mGhost + 3f), out var bx, out var bz);
            if ((bx - ax) * (bx - ax) + (bz - az) * (bz - az) > 0.25f)
                r.Turn = Wrap((float)Math.Atan2(bx - ax, bz - az) - s.Heading);

            // Its line, from a little behind the nearer of the two to past the radar's top, every 2 m.
            var mCar = source.MetresAt(gap.At);
            var from = Math.Min(mCar, mGhost) - range * 0.4f;
            var to = Math.Max(mCar, mGhost) + range * 1.15f;
            var right = new List<float>();
            var ahead = new List<float>();
            for (var m = from; m <= to; m += 2f)
            {
                source.PositionAt(source.DistanceAtMetres(m), out var px, out var pz);
                Local(s, px, pz, out var pr, out var pf);
                right.Add(pr);
                ahead.Add(pf);
            }
            r.PathRight = right.ToArray();
            r.PathForward = ahead.ToArray();
            return r;
        }

        /// <summary>
        /// A world point seen from the car. The game's axes are left-handed (the 3D view turns them), so
        /// from above, with the car going toward +Z, +X is on its right.
        /// </summary>
        private static void Local(DeltaState s, float x, float z, out float right, out float forward)
        {
            var dx = x - s.X;
            var dz = z - s.Z;
            var sin = (float)Math.Sin(s.Heading);
            var cos = (float)Math.Cos(s.Heading);
            forward = dx * sin + dz * cos;
            right = dx * cos - dz * sin;
        }

        private static float Wrap(float a)
        {
            while (a > Math.PI) a -= (float)(Math.PI * 2);
            while (a < -Math.PI) a += (float)(Math.PI * 2);
            return a;
        }

        private static RefGap? Pick(DeltaState s, GhostRef kind)
        {
            switch (kind)
            {
                case GhostRef.Session: return s.Session;
                case GhostRef.AnyCar: return s.AnyCar;
                case GhostRef.Previous: return s.Previous;
                default: return s.CarBest;
            }
        }
    }

    /// <summary>A made-up ghost for the Delta page's preview and the boxes editor: it drifts ahead and behind along a bending road.</summary>
    public static class GhostRadarDemo
    {
        public static GhostRadarReading At(double t, GhostRef kind)
        {
            var p = (float)(((t % DeltaBarDemo.Lap) + DeltaBarDemo.Lap) % DeltaBarDemo.Lap / DeltaBarDemo.Lap);
            // The same gaps as the delta bar's made-up lap, so the two previews agree.
            var bar = DeltaBarDemo.At(t, kind == GhostRef.Session ? DeltaTop.None : DeltaTop.CarBest);
            var gap = kind == GhostRef.Session ? bar.Session?.Delta ?? 0f : bar.Top?.Delta ?? 0f;
            // About 45 m a second: the gap in metres follows the gap in seconds.
            var ahead = gap * 42f;
            var bend = 0.012f * (float)Math.Sin(Math.PI * 2 * p * 2);
            var right = new List<float>();
            var forward = new List<float>();
            for (var m = -30f; m <= 110f; m += 2f)
            {
                right.Add(Lateral(m, bend, p));
                forward.Add(m);
            }
            var turn = (float)Math.Atan(2 * bend * ahead);
            return new GhostRadarReading
            {
                HasGhost = true,
                Kind = kind,
                Gap = gap,
                Ahead = ahead,
                Forward = ahead,
                Right = Lateral(ahead, bend, p),
                Turn = turn,
                PathRight = right.ToArray(),
                PathForward = forward.ToArray(),
            };
        }

        /// <summary>The ghost's line drifts across the road a little as it bends.</summary>
        private static float Lateral(float m, float bend, float p) => bend * m * m * 0.5f + 1.2f * (float)Math.Sin(Math.PI * 2 * p * 3 + m / 40f);
    }
}
