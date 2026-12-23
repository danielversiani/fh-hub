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
    public enum GhostRef { DeltaTop, Session, CarBest, AnyCar, Previous, Imported }

    /// <summary>
    /// The box's two models (ADR-0029): the whole track from above with you and the ghost on it (the
    /// minimap, the default), or the radar close around your car, turning with it.
    /// </summary>
    public enum RadarModel { Map, Close }

    /// <summary>
    /// How much of the track the minimap shows (the owner, 2026-12-04): the whole route, or the part
    /// around the car, which stays in the middle while the map moves under it.
    /// </summary>
    public enum MapView { Whole, Follow }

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

        /// <summary>Whose lap the ghost is. The session best by default since 2026-12-04 (ADR-0029); a new name drops the old default.</summary>
        [DataMember(Name = "ghost", Order = 1)] public string reference = nameof(GhostRef.Session);
        [DataMember(Order = 2)] public float range = 40f;
        /// <summary>The ghost's line ahead, dotted.</summary>
        [DataMember(Order = 3)] public bool showPath = true;
        /// <summary>The distance and the time gap under the radar.</summary>
        [DataMember(Order = 4)] public bool showNumbers = true;
        /// <summary>Purple, the ghost's colour on every overlay (ADR-0029); a new name drops the old cyan default.</summary>
        [DataMember(Name = "ghostTint", Order = 5)] public string ghostColour = DefaultGhost;
        /// <summary>The distance rings (10 m, 20 m…) and their numbers.</summary>
        [DataMember(Order = 6)] public bool showRings = true;
        [DataMember(Order = 7)] public string model = nameof(RadarModel.Map);
        /// <summary>What a finished sector is compared with (the owner's choice, 2026-12-04).</summary>
        [DataMember(Order = 8)] public string sectorBasis = nameof(SectorBasis.Previous);
        /// <summary>The minimap's parts: the sectors' colours, the times under the map, the possible best.</summary>
        [DataMember(Order = 9)] public bool showSectors = true;
        [DataMember(Order = 10)] public bool showTimes = true;
        [DataMember(Order = 11)] public bool showPossibleBest = true;
        /// <summary>
        /// With ghosts chosen for the track (LABS › Voltas), the radar's reference comes after them on the
        /// map as one more (ADR-0029, stage 3); off: the chosen ones alone.
        /// </summary>
        [DataMember(Order = 12)] public bool alsoReference;
        /// <summary>The whole route, or the part around the car (the owner, 2026-12-04: a zoom with the exact distance).</summary>
        [DataMember(Order = 13)] public string mapView = nameof(MapView.Whole);
        /// <summary>Following the car: metres from the car to the map's top edge (and to each side's, on a square map).</summary>
        [DataMember(Order = 14)] public float mapRange = 250f;
        /// <summary>The whole route turned to fill the box best (it does not turn with the car).</summary>
        [DataMember(Order = 15)] public bool fitTurn = true;
        /// <summary>The dots' size, 1 = the standard (the owner, 2026-12-04: the ghost's dot was too big to see the gap).</summary>
        [DataMember(Order = 16)] public float dotSize = 1f;

        public const float MinMapRange = 50f, MaxMapRange = 1000f, MinDot = 0.5f, MaxDot = 2f;

        /// <summary>The ghost's purple, and the session best's magenta on the sectors (ADR-0029: never the same).</summary>
        public const string DefaultGhost = "#FF9B6BFF";
        public const string SessionBestColour = "#FFFF3DAA";

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            var fresh = new GhostRadarDesign();
            foreach (var field in typeof(GhostRadarDesign).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(this, field.GetValue(fresh));
        }

        public GhostRef Reference => Enum.TryParse(reference, out GhostRef r) && Enum.IsDefined(typeof(GhostRef), r) ? r : GhostRef.Session;

        public RadarModel Model => Enum.TryParse(model, out RadarModel m) && Enum.IsDefined(typeof(RadarModel), m) ? m : RadarModel.Map;

        public SectorBasis Basis => Enum.TryParse(sectorBasis, out SectorBasis b) && Enum.IsDefined(typeof(SectorBasis), b) ? b : SectorBasis.Previous;

        public MapView View => Enum.TryParse(mapView, out MapView v) && Enum.IsDefined(typeof(MapView), v) ? v : MapView.Whole;

        /// <summary>The reference the radar follows, with the bar's choice when it follows the bar (no upper reference: the session best).</summary>
        public GhostRef Resolve(DeltaTop barTop)
        {
            if (Reference != GhostRef.DeltaTop) return Reference;
            switch (barTop)
            {
                case DeltaTop.CarBest: return GhostRef.CarBest;
                case DeltaTop.AnyCar: return GhostRef.AnyCar;
                case DeltaTop.Previous: return GhostRef.Previous;
                case DeltaTop.Imported: return GhostRef.Imported;
                default: return GhostRef.Session;
            }
        }

        public void Clean()
        {
            reference = Reference.ToString();
            model = Model.ToString();
            sectorBasis = Basis.ToString();
            mapView = View.ToString();
            mapRange = float.IsNaN(mapRange) ? 250f : (float)Math.Round(Math.Max(MinMapRange, Math.Min(MaxMapRange, mapRange)) / 10f) * 10f;
            dotSize = float.IsNaN(dotSize) ? 1f : (float)Math.Round(Math.Max(MinDot, Math.Min(MaxDot, dotSize)) * 20f) / 20f;
            var nearest = Ranges[0];
            foreach (var r in Ranges)
                if (Math.Abs(r - range) < Math.Abs(nearest - range)) nearest = r;
            range = float.IsNaN(range) ? 40f : nearest;
            ghostColour = SpeedoColour.TryParse(ghostColour, out var c) ? SpeedoColour.Text(c) : DefaultGhost;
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
        /// <summary>The ghost is one the player chose for this track (its first), not <see cref="Kind"/>.</summary>
        public bool Chosen;
        /// <summary>The ghost's lap gets the "!" (<see cref="RefGap.Mark"/>).</summary>
        public bool Unsure;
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
            var gap = Ghosts.First(s, kind);
            var source = gap?.Source;
            if (gap == null || source == null || source.Samples.Count < 2) return None;

            var along = AlongPath(gap, s.LapTime, out var dGhost);
            source.PositionAt(dGhost, out var gx, out var gz);
            var r = new GhostRadarReading
            {
                HasGhost = true,
                Kind = kind,
                Chosen = s.Chosen.Length > 0,
                Unsure = gap.Mark != ConditionMark.None,
                IsLap = gap.IsLap,
                Gap = gap.Delta,
                Ahead = along,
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
        /// Metres along the reference's own path from the player's place on it to the ghost's (positive: the ghost is ahead):
        /// the ghost is where the reference was when its clock read <paramref name="lapTime"/>. The one rule for every ghost
        /// radar, the close one and the light speedometers' (the owner, 2026-12-21: "Tem que ser mais preciso").
        /// </summary>
        /// <param name="at">The ghost's place as the reference counts it (its distance), for <see cref="LapReference.PositionAt"/>.</param>
        public static float AlongPath(RefGap gap, float lapTime, out float at)
        {
            var source = gap.Source!;
            at = source.DistanceAtTime(lapTime);
            return source.MetresAt(at) - source.MetresAt(gap.At);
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

        internal static RefGap? Pick(DeltaState s, GhostRef kind)
        {
            switch (kind)
            {
                case GhostRef.Session: return s.Session;
                case GhostRef.AnyCar: return s.AnyCar;
                case GhostRef.Previous: return s.Previous;
                case GhostRef.Imported: return s.Imported;
                default: return s.CarBest;
            }
        }
    }

    /// <summary>
    /// What the ghost did at the player's place on the track, for the marks on the speedometers and the
    /// pedals (ADR-0029, stage 2). The same place, not the ghost's place now: so the marks compare like
    /// with like (the radar shows where the ghost is). With ghosts chosen for the track, the first of them.
    /// </summary>
    public static class GhostMarks
    {
        public static GhostValues? At(DeltaState s, GhostRef kind)
        {
            if (!s.InEvent) return null;
            var gap = Ghosts.First(s, kind);
            return gap?.Source?.GhostAt(gap.At);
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
