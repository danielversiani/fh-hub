using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>
    /// What the minimap shows (ADR-0029): the route from above with your car and the ghost on it, the
    /// sectors' colours, and the times under it. No screen reading: the route is known by its path
    /// (a lap of it kept by the app), and a route driven for the first time is drawn as the car goes.
    /// </summary>
    public sealed class MinimapReading
    {
        public static readonly MinimapReading None = new MinimapReading();

        public bool InEvent;
        /// <summary>The route's outline: a whole lap or run of it, or the path driven so far on a new route.</summary>
        public IReadOnlyList<LapSample> Path = new LapSample[0];
        /// <summary>The outline is the whole route (false: it grows as the car drives).</summary>
        public bool Whole;
        /// <summary>The same object while the outline stays the same, so it is drawn once.</summary>
        public object? PathKey;
        /// <summary>Your car and the ghost on the map (game metres).</summary>
        public float CarX, CarZ;
        public bool HasGhost;
        public float GhostX, GhostZ;
        /// <summary>
        /// Every ghost on the map, the first one (<see cref="GhostX"/>, <see cref="GhostZ"/>) first: up to
        /// three when the player chose more than one for the track (ADR-0029, stage 3).
        /// </summary>
        public MapGhost[] Ghosts = new MapGhost[0];
        public GhostRef Kind = GhostRef.Session;
        /// <summary>The first ghost is one the player chose for this track, not the radar's reference.</summary>
        public bool Chosen;
        /// <summary>The first ghost's lap gets the "!" (<see cref="RefGap.Mark"/>).</summary>
        public bool GhostUnsure;
        public SectorState? Sectors;
        /// <summary>
        /// The lap clock, the estimated lap and its gap (the app's main delta, <see cref="EstimateOf"/>: the sweep of 2026-12-20
        /// found the minimap's "Estimada" taken from the radar's ghost, another lap than the delta bar's), the last lap, the
        /// session best, and this car's best here.
        /// </summary>
        public float LapTime;
        public float? Estimate, EstimateGap, Last, SessionBest, CarBest;
        /// <summary>The reference the estimate is from (for its small tag); null without an estimate.</summary>
        public DeltaRef? EstimateRef;
        /// <summary>That reference gets the "!" (<see cref="RefGap.Mark"/>).</summary>
        public bool EstimateUnsure;
        /// <summary>
        /// A circuit (true) or a sprint (false), from a whole lap or run of this route; null while none is known (a route
        /// driven for the first time, still on its first lap). A sprint's times are named as a run's, like the Times box and
        /// the delta bar do (the sweep of 2026-12-20).
        /// </summary>
        public bool? Circuit;

        /// <summary>
        /// The minimap of the event the car is in, with the ghosts chosen for the track, or else the ghost of
        /// <paramref name="kind"/> (after the chosen ones too, with <paramref name="alsoReference"/>).
        /// </summary>
        /// <param name="main">The delta bar's main-delta rule (<see cref="DeltaMainRule.Of(DeltaBarDesign)"/>); null, the default bar's.</param>
        public static MinimapReading From(DeltaState s, GhostRef kind, bool alsoReference = false, DeltaMainRule? main = null)
        {
            if (!s.InEvent) return None;
            var r = new MinimapReading
            {
                InEvent = true,
                CarX = s.X,
                CarZ = s.Z,
                Kind = kind,
                Chosen = s.Chosen.Length > 0,
                Sectors = s.Sectors,
                LapTime = s.LapTime,
                Last = s.LastLapTime,
                SessionBest = s.Session?.Time,
                CarBest = s.CarBest?.Time,
                Circuit = s.WholeRoute?.IsLap ?? (s.LapNumber > 0 ? true : (bool?)null),
            };
            EstimateOf(s, main ?? DeltaMainRule.Default, r);
            if (s.MapRoute != null && s.MapRoute.Samples.Count >= 2)
            {
                r.Path = s.MapRoute.Samples;
                r.Whole = true;
                r.PathKey = s.MapRoute;
            }
            else if (s.DrivenPath != null)
            {
                r.Path = s.DrivenPath;
                r.PathKey = s.DrivenPath;
            }
            var ghosts = new List<MapGhost>();
            foreach (var gap in Delta.Ghosts.Of(s, kind, alsoReference))
            {
                var source = gap.Source;
                if (source == null || source.Samples.Count < 2) continue;
                source.PositionAt(source.DistanceAtTime(s.LapTime), out var gx, out var gz);
                ghosts.Add(new MapGhost { X = gx, Z = gz });
                if (ghosts.Count > 1) continue;
                r.GhostUnsure = gap.Mark != ConditionMark.None;
                r.GhostX = gx;
                r.GhostZ = gz;
                r.HasGhost = true;
            }
            r.Ghosts = ghosts.ToArray();
            return r;
        }

        /// <summary>
        /// The estimated lap (or finish) and its gap: the main delta's reference (<see cref="DeltaMainRule"/>, the number the delta
        /// bar draws biggest; with the classic bars the session best, as their "volta estimada") plus the gap now. None while
        /// neither of the bar's references has a lap on this path.
        /// </summary>
        public static void EstimateOf(DeltaState s, DeltaMainRule rule, MinimapReading r)
        {
            var main = rule.Pick(s);
            if (main == null || float.IsNaN(main.Delta) || float.IsInfinity(main.Delta)) return;
            r.Estimate = Math.Max(0f, main.Gap.Time + main.Delta);
            r.EstimateGap = main.Delta;
            r.EstimateRef = main.Reference;
            r.EstimateUnsure = main.Gap.Mark != ConditionMark.None;
        }
    }

    /// <summary>One ghost's dot on the minimap.</summary>
    public struct MapGhost
    {
        public float X, Z;
    }

    /// <summary>A made-up lap for the minimap's previews and the boxes editor: a winding circuit, the ghost far enough ahead to be seen.</summary>
    public static class MinimapDemo
    {
        /// <summary>The ghost's head start: it got a better run out of the last corner.</summary>
        private const float Lead = 1.3f;
        private static readonly LapReference You = Build(60.33f);
        private static readonly LapReference Ghost = Build(60.19f);
        /// <summary>Two more chosen ghosts, for the preview of three (ADR-0029, stage 3): one a little ahead, one behind.</summary>
        private static readonly LapReference[] Others = { Build(60.55f), Build(61.1f) };
        private static readonly float[] OthersLead = { 0.55f, -0.9f };

        /// <param name="ghosts">How many ghosts (1 to 3): more than one are ghosts chosen for the track.</param>
        public static MinimapReading At(double time, GhostRef kind, int ghosts = 1)
        {
            var lap = You.Time;
            var clock = (float)(((time % lap) + lap) % lap);
            var d = You.DistanceAtTime(clock);
            You.PositionAt(d, out var x, out var z);
            Ghost.PositionAt(Ghost.DistanceAtTime(Math.Min(Ghost.Time, clock + Lead)), out var gx, out var gz);
            var ghostLap = Ghost.Time - Lead;
            var gap = clock - Math.Max(0f, (Ghost.TimeAt(d) ?? clock) - Lead);
            var length = You.Distance;
            var current = d < length / 3f ? 0 : d < length * 2f / 3f ? 1 : 2;
            var thisLap = new[] { SectorMark.Faster, SectorMark.SessionBest, SectorMark.Slower };
            var lastLap = new[] { SectorMark.Slower, SectorMark.Faster, SectorMark.Slower };
            var sectors = new SectorState
            {
                RouteLength = length,
                Current = current,
                Laps = 5,
                Best = new float?[] { 19.21f, 19.88f, 19.37f },
                BestLap = new[] { 3, 5, 2 },
            };
            for (var k = 0; k < SectorState.Count; k++)
            {
                sectors.Marks[k] = k < current ? thisLap[k] : k == current ? SectorMark.InProgress : lastLap[k];
                sectors.Times[k] = k < current ? (k == 0 ? 20.1f : 19.7f) : (float?)null;
            }
            var dots = new List<MapGhost> { new MapGhost { X = gx, Z = gz } };
            for (var i = 0; i < Math.Min(ghosts, GhostPicks.Max) - 1; i++)
            {
                var other = Others[i];
                other.PositionAt(other.DistanceAtTime(Math.Max(0f, Math.Min(other.Time, clock + OthersLead[i]))), out var ox, out var oz);
                dots.Add(new MapGhost { X = ox, Z = oz });
            }
            return new MinimapReading
            {
                InEvent = true,
                Ghosts = dots.ToArray(),
                Chosen = ghosts > 1,
                Path = You.Samples,
                Whole = true,
                PathKey = You,
                CarX = x,
                CarZ = z,
                HasGhost = true,
                GhostX = gx,
                GhostZ = gz,
                Kind = kind,
                Sectors = sectors,
                Circuit = true,
                LapTime = clock,
                Estimate = ghostLap + gap,
                EstimateGap = gap,
                EstimateRef = DeltaRef.Session,
                Last = 60.94f,
                SessionBest = ghostLap,
                CarBest = 58.42f,
            };
        }

        /// <summary>A winding closed circuit of about 5,950 units, driven in <paramref name="time"/> seconds, slower in the bends.</summary>
        private static LapReference Build(float time)
        {
            const int n = 1190;
            var samples = new List<LapSample>(n + 1);
            var clock = 0f;
            float px = 0f, pz = 0f;
            for (var i = 0; i <= n; i++)
            {
                var a = Math.PI * 2 * i / n;
                var radius = 120.0 + 38.0 * Math.Sin(3 * a + 0.4) + 18.0 * Math.Cos(5 * a + 1.3) + 10.0 * Math.Sin(2 * a);
                var x = (float)(radius * Math.Cos(a) * 1.3);
                var z = (float)(radius * Math.Sin(a));
                if (i > 0)
                {
                    var step = (float)Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    clock += step / (float)(32.0 + 12.0 * Math.Cos(6 * a));
                }
                samples.Add(new LapSample(i * 5f, clock, x, z));
                px = x;
                pz = z;
            }
            var scale = time / clock;
            foreach (var s in samples) s.T *= scale;
            return new LapReference { IsLap = true, Time = time, Distance = n * 5f, Samples = samples };
        }
    }
}
