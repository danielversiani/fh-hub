using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Hud;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// A point of a lap: place from the lap start (D, in DistanceTraveled units, not metres), lap clock
    /// (s) and map position (m). Since 2026-12-04 also what the car did there, for the ghost marks on the
    /// speedometers and the pedals (ADR-0029, stage 2); points recorded before that have none.
    /// </summary>
    [DataContract]
    public sealed class LapSample
    {
        [DataMember(Order = 1)] public float D;
        [DataMember(Order = 2)] public float T;
        [DataMember(Order = 3)] public float X;
        [DataMember(Order = 4)] public float Z;
        /// <summary>Metres per second.</summary>
        [DataMember(Order = 5)] public float Speed;
        [DataMember(Order = 6)] public float Rpm;
        /// <summary>The game's numbers: 0 = reverse, 11 = neutral.</summary>
        [DataMember(Order = 7)] public int Gear;
        /// <summary>0–1.</summary>
        [DataMember(Order = 8)] public float Throttle;
        /// <summary>0–1.</summary>
        [DataMember(Order = 9)] public float Brake;
        /// <summary>Watts.</summary>
        [DataMember(Order = 10)] public float Power;
        /// <summary>PSI (negative = vacuum).</summary>
        [DataMember(Order = 11)] public float Boost;
        /// <summary>
        /// -1 (full left) to 1 (full right), for the ghost's controller box (the owner, 2026-12-12). Null on
        /// points recorded before it, so "not recorded" is told from "straight": the file leaves it out then.
        /// </summary>
        [DataMember(Order = 12, EmitDefaultValue = false)] public float? Steer;
        /// <summary>0–1. Left out of the file at 0 (most of a lap): before 2026-12-12 it reads 0 too, and <see cref="HasInputs"/> tells.</summary>
        [DataMember(Order = 13, EmitDefaultValue = false)] public float Clutch;
        /// <summary>0–1; left out at 0, as <see cref="Clutch"/>.</summary>
        [DataMember(Order = 14, EmitDefaultValue = false)] public float Handbrake;

        public LapSample(float d, float t, float x, float z)
        {
            D = d;
            T = t;
            X = x;
            Z = z;
        }

        /// <summary>A point with what the car did there, from its packet.</summary>
        public LapSample(float d, float t, Packet p)
            : this(d, t, p.PositionX, p.PositionZ)
        {
            Speed = Round(p.Speed, 2);
            Rpm = Round(p.CurrentEngineRpm, 0);
            Gear = p.Gear;
            Throttle = Round(p.Throttle01, 3);
            Brake = Round(p.Brake01, 3);
            Power = Round(p.Power, 0);
            Boost = Round(p.Boost, 2);
            Steer = Round(p.Steer01, 3);
            Clutch = Round(p.Clutch01, 2);
            Handbrake = Round(p.HandBrake01, 2);
        }

        /// <summary>Recorded with what the car did (an engine always turns, so 0 rpm means an older point).</summary>
        public bool HasChannels => Rpm > 0f;

        /// <summary>Recorded with the steering, clutch and handbrake (since 2026-12-12; imported laps when their file has the steering).</summary>
        public bool HasInputs => Steer.HasValue;

        /// <summary>The same car values at another place and clock (where a lap closes at the line).</summary>
        public LapSample Moved(float d, float t, float x, float z) =>
            new LapSample(d, t, x, z)
            {
                Speed = Speed, Rpm = Rpm, Gear = Gear, Throttle = Throttle, Brake = Brake, Power = Power, Boost = Boost,
                Steer = Steer, Clutch = Clutch, Handbrake = Handbrake,
            };

        // Rounded so the files stay small (the JSON writes the shortest exact number).
        private static float Round(float v, int digits) => (float)Math.Round(v, digits);
    }

    /// <summary>What a recorded lap's car did at one place: what the ghost marks show (ADR-0029).</summary>
    public struct GhostValues
    {
        /// <summary>Metres per second.</summary>
        public float Speed;
        public float Rpm;
        /// <summary>The game's numbers: 0 = reverse, 11 = neutral.</summary>
        public int Gear;
        public float Throttle;
        public float Brake;
        /// <summary>Watts.</summary>
        public float Power;
        public float Boost;
        /// <summary>-1..1 (left negative); 0 when not <see cref="HasInputs"/>.</summary>
        public float Steer;
        /// <summary>0..1 (0 when not recorded).</summary>
        public float Clutch;
        public float Handbrake;
        /// <summary>Both points around the place had the steering (laps recorded since 2026-12-12, or imported with it).</summary>
        public bool HasInputs;
    }

    /// <summary>
    /// The player's best lap (circuit) or run (sprint) for one car and class on one route, kept only on
    /// the player's PC (ADR-0025). The route is not named: it is the path itself, matched by position.
    /// </summary>
    [DataContract]
    public sealed class LapReference
    {
        /// <summary>How far past its end a reference still gives a time (DistanceTraveled units).</summary>
        public const float EndSlack = 10f;

        /// <summary>Car ordinal and class, e.g. "247/4".</summary>
        [DataMember(Order = 1)] public string CarKey = "";
        /// <summary>True for a circuit lap, false for a whole sprint run.</summary>
        [DataMember(Order = 2)] public bool IsLap;
        [DataMember(Order = 3)] public float Time;
        [DataMember(Order = 4)] public float Distance;
        [DataMember(Order = 5)] public string RecordedAt = "";
        [DataMember(Order = 6)] public List<LapSample> Samples = new List<LapSample>();
        /// <summary>The track's condition, as in <see cref="RecordedLap.Season"/>; left out when not known (all laps from before 2026-12-22).</summary>
        [DataMember(Order = 7, EmitDefaultValue = false)] public string? Season;
        [DataMember(Order = 8, EmitDefaultValue = false)] public string? Weather;
        [DataMember(Order = 9, EmitDefaultValue = false)] public string? SurfaceName;
        /// <summary>The event it was driven in since the app opened (0 = before): laps of one event ran on the same track.</summary>
        internal int Event;

        public TrackState? Track
        {
            get => TrackState.Of(Season, Weather, SurfaceName);
            set
            {
                Season = value?.Season?.ToString();
                Weather = value?.Weather?.ToString();
                SurfaceName = value == null || value.Surface == TrackSurface.Unknown ? null : value.Surface.ToString();
                _surface = null;
            }
        }

        private TrackSurface? _surface;

        /// <summary>The surface, worked out once (it is asked at every packet).</summary>
        public TrackSurface Surface => _surface ?? (_surface = Track?.Surface ?? TrackSurface.Unknown).Value;

        /// <summary>For a lap another player exported (<see cref="SharedLap"/>): the name they put on it; not kept with the player's own.</summary>
        public string Driver = "";

        /// <summary>
        /// Time at a lap distance, or null outside the recorded part. Up to <see cref="EndSlack"/>
        /// past the end it goes on at the last speed: laps of one circuit end a few units apart.
        /// </summary>
        public float? TimeAt(float d)
        {
            if (Samples.Count == 0) return null;
            var i = SamplePath.IndexAfter(Samples, d);
            if (i == 0) return null;
            if (i == Samples.Count)
            {
                var end = Samples[i - 1];
                if (d <= end.D + 0.01f) return end.T;
                if (d > end.D + EndSlack || i < 2) return null;
                var before = Samples[i - 2];
                var speed = end.T > before.T ? (end.D - before.D) / (end.T - before.T) : 0f;
                return speed > 0f ? end.T + (d - end.D) / speed : (float?)null;
            }
            var a = Samples[i - 1];
            var b = Samples[i];
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            return a.T + (b.T - a.T) * f;
        }

        /// <summary>Map position at a lap distance (clamped to the recorded part).</summary>
        public void PositionAt(float d, out float x, out float z) => SamplePath.PositionAt(Samples, d, out x, out z);

        /// <summary>
        /// What the lap's car did at a lap distance (the gear from the nearer point, the rest in between),
        /// or null outside the recorded part (up to <see cref="EndSlack"/> past the end it keeps the last
        /// point) and for points recorded before the car values were kept.
        /// </summary>
        public GhostValues? GhostAt(float d)
        {
            if (Samples.Count == 0) return null;
            var i = SamplePath.IndexAfter(Samples, d);
            if (i == 0) return null;
            if (i == Samples.Count)
            {
                var end = Samples[i - 1];
                return d <= end.D + EndSlack && end.HasChannels ? Values(end, end, 0f) : (GhostValues?)null;
            }
            var a = Samples[i - 1];
            var b = Samples[i];
            if (!a.HasChannels || !b.HasChannels) return null;
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            return Values(a, b, f);
        }

        /// <summary>Some point was kept before the car values (2026-12-04).</summary>
        public bool LacksChannels => Samples.Exists(p => !p.HasChannels);

        /// <summary>Some point was kept before the steering, clutch and handbrake (2026-12-12).</summary>
        public bool LacksInputs => Samples.Exists(p => !p.HasInputs);

        /// <summary>
        /// Gives the points kept before the car values (or, since 2026-12-12, before the steering, clutch and
        /// handbrake) those of the same lap's recording (LABS › Voltas), so a best lap from before still
        /// shows the ghost marks and the ghost's controller. False when the recording is another lap (car,
        /// class, kind or time differ) or gave nothing.
        /// </summary>
        public bool FillFrom(RecordedLap lap)
        {
            if (Samples.Count == 0 || !(LacksChannels || LacksInputs) || lap.IsLap != IsLap || Math.Abs(lap.Time - Time) > 0.002f) return false;
            if (CarKey != lap.CarOrdinal.ToString(CultureInfo.InvariantCulture) + "/" + lap.CarClass.ToString(CultureInfo.InvariantCulture)) return false;
            var source = SharedLap.Reference(lap, "");
            if (source.Samples.Count < 2 || !source.Samples[0].HasChannels) return false;
            var filled = 0;
            foreach (var p in Samples)
            {
                if (p.HasChannels && p.HasInputs) continue;
                // The recording's first row can come a fraction after this lap's first point.
                var g = source.GhostAt(Math.Max(p.D, source.Samples[0].D));
                if (!g.HasValue) continue;
                var changed = false;
                if (!p.HasChannels)
                {
                    p.Speed = g.Value.Speed;
                    p.Rpm = g.Value.Rpm;
                    p.Gear = g.Value.Gear;
                    p.Throttle = g.Value.Throttle;
                    p.Brake = g.Value.Brake;
                    p.Power = g.Value.Power;
                    p.Boost = g.Value.Boost;
                    changed = true;
                }
                if (!p.HasInputs && g.Value.HasInputs)
                {
                    p.Steer = (float)Math.Round(g.Value.Steer, 3);
                    p.Clutch = (float)Math.Round(g.Value.Clutch, 2);
                    p.Handbrake = (float)Math.Round(g.Value.Handbrake, 2);
                    changed = true;
                }
                if (changed) filled++;
            }
            return filled > 0;
        }

        private static GhostValues Values(LapSample a, LapSample b, float f)
        {
            var inputs = a.HasInputs && b.HasInputs;
            return new GhostValues
            {
                Speed = a.Speed + (b.Speed - a.Speed) * f,
                Rpm = a.Rpm + (b.Rpm - a.Rpm) * f,
                Gear = f < 0.5f ? a.Gear : b.Gear,
                Throttle = a.Throttle + (b.Throttle - a.Throttle) * f,
                Brake = a.Brake + (b.Brake - a.Brake) * f,
                Power = a.Power + (b.Power - a.Power) * f,
                Boost = a.Boost + (b.Boost - a.Boost) * f,
                Steer = inputs ? a.Steer!.Value + (b.Steer!.Value - a.Steer.Value) * f : 0f,
                Clutch = inputs ? a.Clutch + (b.Clutch - a.Clutch) * f : 0f,
                Handbrake = inputs ? a.Handbrake + (b.Handbrake - a.Handbrake) * f : 0f,
                HasInputs = inputs,
            };
        }

        /// <summary>
        /// Where the lap was (its distance) when its clock read <paramref name="t"/>: the ghost's place.
        /// Clamped to the recorded part (before the start: the start; after the end: the end).
        /// </summary>
        public float DistanceAtTime(float t)
        {
            if (Samples.Count == 0) return 0f;
            int lo = 0, hi = Samples.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (Samples[mid].T <= t) lo = mid + 1;
                else hi = mid;
            }
            if (lo <= 0) return Samples[0].D;
            if (lo >= Samples.Count) return Samples[Samples.Count - 1].D;
            var a = Samples[lo - 1];
            var b = Samples[lo];
            var f = b.T > a.T ? (t - a.T) / (b.T - a.T) : 0f;
            return a.D + (b.D - a.D) * f;
        }

        /// <summary>Metres driven from the start to each sample (made once, on first use).</summary>
        private float[]? _metres;

        /// <summary>Metres along the lap's path from its start to a lap distance (clamped to the recorded part).</summary>
        public float MetresAt(float d)
        {
            if (Samples.Count == 0) return 0f;
            var metres = Metres();
            var i = SamplePath.IndexAfter(Samples, d);
            if (i <= 0) return 0f;
            if (i >= Samples.Count) return metres[metres.Length - 1];
            var a = Samples[i - 1];
            var b = Samples[i];
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            return metres[i - 1] + (metres[i] - metres[i - 1]) * f;
        }

        /// <summary>The lap distance at so many metres along the path (clamped to the recorded part).</summary>
        public float DistanceAtMetres(float m)
        {
            if (Samples.Count == 0) return 0f;
            var metres = Metres();
            int lo = 0, hi = metres.Length;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (metres[mid] <= m) lo = mid + 1;
                else hi = mid;
            }
            if (lo <= 0) return Samples[0].D;
            if (lo >= metres.Length) return Samples[Samples.Count - 1].D;
            var span = metres[lo] - metres[lo - 1];
            var f = span > 0f ? (m - metres[lo - 1]) / span : 0f;
            return Samples[lo - 1].D + (Samples[lo].D - Samples[lo - 1].D) * f;
        }

        private float[] Metres()
        {
            var known = _metres;
            if (known != null && known.Length == Samples.Count) return known;
            var metres = new float[Samples.Count];
            for (var i = 1; i < Samples.Count; i++)
            {
                var dx = Samples[i].X - Samples[i - 1].X;
                var dz = Samples[i].Z - Samples[i - 1].Z;
                metres[i] = metres[i - 1] + (float)Math.Sqrt(dx * dx + dz * dz);
            }
            _metres = metres;
            return metres;
        }
    }

    /// <summary>Lookups along samples that grow with distance.</summary>
    internal static class SamplePath
    {
        /// <summary>Index of the first sample beyond d (binary search).</summary>
        public static int IndexAfter(List<LapSample> samples, float d)
        {
            int lo = 0, hi = samples.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (samples[mid].D <= d) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        /// <summary>Map position at a distance (clamped to the recorded part; needs one sample).</summary>
        public static void PositionAt(List<LapSample> samples, float d, out float x, out float z)
        {
            var i = IndexAfter(samples, d);
            if (i <= 0)
            {
                x = samples[0].X;
                z = samples[0].Z;
                return;
            }
            if (i >= samples.Count)
            {
                x = samples[samples.Count - 1].X;
                z = samples[samples.Count - 1].Z;
                return;
            }
            var a = samples[i - 1];
            var b = samples[i];
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            x = a.X + (b.X - a.X) * f;
            z = a.Z + (b.Z - a.Z) * f;
        }
    }

    /// <summary>Where references are kept between sessions (a folder on the player's PC).</summary>
    public interface IReferenceStore
    {
        IEnumerable<LapReference> Load();

        /// <summary>Stores a new or better reference; <paramref name="replaced"/> is the one it beats.</summary>
        void Save(LapReference reference, LapReference? replaced);
    }

    /// <summary>What the delta box shows.</summary>
    public sealed class DeltaState
    {
        /// <summary>No gaps (declared before <see cref="None"/>, which uses it).</summary>
        internal static readonly RefGap[] NoGaps = new RefGap[0];
        public static readonly DeltaState None = new DeltaState();

        public bool InEvent;
        /// <summary>Lap number as the game counts it (0 = first lap; a sprint stays at 0).</summary>
        public int LapNumber;
        public float LapTime;
        public float? Delta;
        public float? ReferenceTime;
        public bool ReferenceIsLap;
        public float? LastLapTime;
        /// <summary>The last finished lap or run became the new reference.</summary>
        public bool LastWasBest;
        /// <summary>
        /// The gap here to each kind of reference, or null when there is none on this path yet: this car's
        /// best ever (the same as <see cref="Delta"/>), the best of any car of its class (since 2026-12-08), this car's best since the app
        /// opened, this car's last finished lap or run, and a lap another player exported (since
        /// 2026-12-04: of this car's class when there is one, else the fastest).
        /// </summary>
        public RefGap? CarBest, AnyCar, Session, Previous, Imported;
        /// <summary>
        /// The ghosts the player chose for this track (LABS › Voltas; ADR-0029, stage 3) whose path the car
        /// is on, in the order chosen; empty when none.
        /// </summary>
        public RefGap[] Chosen = NoGaps;
        /// <summary>The car's map position (m) and the way it is going (radians: 0 = +Z, π/2 = +X), for the radar.</summary>
        public float X, Z, Heading;
        /// <summary>The car has moved enough for <see cref="Heading"/> to mean something.</summary>
        public bool HasHeading;
        /// <summary>The sectors of this route (ADR-0029), or null while the route's length is not known.</summary>
        public SectorState? Sectors;
        /// <summary>The sectors of the lap finished before this one in the same event, with what it ran against; null without one.</summary>
        public FinishedSectors? FinishedSectors;
        /// <summary>A lap or run of this route, for the minimap's outline; null on a route not driven before.</summary>
        public LapReference? MapRoute;
        /// <summary>On a route not driven before: this lap's path so far, for the minimap to draw as it grows.</summary>
        public IReadOnlyList<LapSample>? DrivenPath;
        /// <summary>
        /// A rewind took the car back during this lap (the clock went back with the car where the lap
        /// was then; the game flags such a lap, "REWIND USED").
        /// </summary>
        public bool LapRewound;
        /// <summary>The last finished lap had such a rewind.</summary>
        public bool LastRewound;
        /// <summary>
        /// The biggest wall or car hit of this lap so far (<see cref="HitJudge"/>, estimated: the Data Out has no such
        /// field; since 2026-12-15).
        /// </summary>
        public HitSize LapHit;
        /// <summary>The biggest hit of the last finished lap.</summary>
        public HitSize LastHit;

        /// <summary>
        /// A whole lap (circuit) or a whole run (sprint: one that reached the finish) of this route among
        /// the references here, for the route's length; null while none is known. Not <see cref="MapRoute"/>
        /// alone: an event that ends midway stores the part driven as a short run (the owner's recording
        /// of 2026-11-27, a car put back on the road), and that is not the route's length.
        /// </summary>
        public LapReference? WholeRoute
        {
            get
            {
                LapReference? run = null;
                foreach (var r in RouteCandidates())
                {
                    if (r == null || r.Samples.Count < 2 || r.Distance <= 0f) continue;
                    if (r.IsLap) return r;
                    if (run == null && r.Distance >= LapTracker.RouteDone) run = r;
                }
                return run;
            }
        }

        /// <summary>
        /// <see cref="WholeRoute"/>'s length in DistanceTraveled units, or null. A run counts from its go, on
        /// the grid a little behind the start line.
        /// </summary>
        public float? RouteLength => WholeRoute?.Distance;

        /// <summary><see cref="WholeRoute"/>'s length in metres along its path, or null.</summary>
        public float? RouteMetres
        {
            get
            {
                var route = WholeRoute;
                if (route == null) return null;
                var metres = route.MetresAt(route.Distance);
                return metres > 0f ? metres : (float?)null;
            }
        }

        private IEnumerable<LapReference?> RouteCandidates()
        {
            yield return MapRoute;
            yield return Session?.Source;
            yield return Previous?.Source;
            yield return CarBest?.Source;
            yield return AnyCar?.Source;
            yield return Imported?.Source;
            foreach (var g in Chosen) yield return g.Source;
        }
    }

    /// <summary>The gap to one reference at this point of the lap.</summary>
    public sealed class RefGap
    {
        /// <summary>Seconds slower (positive) or faster (negative) than the reference at this point.</summary>
        public float Delta;
        /// <summary>The reference's whole lap or run time.</summary>
        public float Time;
        /// <summary>A circuit lap; false for a whole sprint run.</summary>
        public bool IsLap;
        /// <summary>The reference itself (never changed once kept), for the ghost on the radar.</summary>
        public LapReference? Source;
        /// <summary>Where the car is on this lap (lap distance), as the gap was taken.</summary>
        public float At;
        /// <summary>The "!" beside the reference: its track's condition is not known, or is not this lap's (ADR-0042).</summary>
        public ConditionMark Mark;
    }

    /// <summary>
    /// Live delta against the player's own best: at each point of the lap, how much slower or faster
    /// than the reference at the same point.
    /// </summary>
    /// <remarks>
    /// What Forza Horizon 6 sends, as measured by FH Companion (MIT, see THIRD_PARTY_NOTICES) and in
    /// the owner's laps of 2026-11-27:
    /// - IsRaceOn is 1 whenever the player drives, free roam included, and 0 in pause and menus.
    /// - The lap clock (CurrentLap) runs only in an event; in free roam it stays at 0.
    /// - DistanceTraveled is not metres: a lap of any circuit counts about 5,950. It is the progress
    ///   along the route, the same at the same place on every lap within a few units. Here it is the
    ///   lap's "where" (D); metres come from the positions.
    /// - At the start the car rolls in with the clock running, and the clock jumps back at the go.
    ///
    /// So time is the game's lap clock, and place is DistanceTraveled counted from the lap's start:
    /// - Pause and menus: the lap waits.
    /// - The clock going back is a rewind when the car is where this lap was at that time, and the lap
    ///   goes on from there. Back near zero, it is a restart or the next race. Near the start, it is
    ///   the go, and the lap starts there. Anything else is another event.
    /// - The lap number going down is a rewind across the line: back to the lap before.
    /// - The car far from where it was, with the clock going on: another event (a fast travel).
    /// - Driving 150 m with the clock stopped: free roam, and the event is over.
    /// - Joined midway (the app started during a lap, or after a jump): the lap cannot become a
    ///   reference, but the delta locks onto a reference whose path the car is on.
    /// Circuits: a lap ends when the lap number goes up, with the game's lap time. Sprints: the lap
    /// number stays 0, so the run ends when the event ends. A sprint run only replaces the reference
    /// when it is as long (within 3%) and faster, or clearly longer (the old one was abandoned).
    /// </remarks>
    public sealed partial class LapTracker
    {
        /// <summary>A sample every this many units of DistanceTraveled.</summary>
        public const float SampleStep = 5f;
        /// <summary>Two laps start at the same place within this (m).</summary>
        public const float StartMatch = 30f;
        /// <summary>The car is on a reference's path within this (m).</summary>
        public const float PathMatch = 40f;
        /// <summary>A sprint run shorter than this (units) is not kept.</summary>
        public const float MinRunDistance = 200f;
        /// <summary>
        /// A run shorter than this (m or s) is not kept: the roll-in before the go is not a run (one of
        /// 40 m and 2.8 s was recorded on 2026-11-27).
        /// </summary>
        public const float MinRunMetres = 200f, MinRunSeconds = 10f;
        /// <summary>
        /// A lap or a whole sprint counts about 5,950 units of DistanceTraveled on any route (measured on
        /// circuits and sprints, 2026-11-27). Past this, the route is done.
        /// </summary>
        public const float RouteDone = 5920f;
        /// <summary>
        /// "Race off" packets (about 3 s) after the whole route before it counts as the finish: Rivals
        /// sends 1.2 s of "race off" at each line before the next lap (2026-11-27).
        /// </summary>
        public const int FinishOffPackets = 200;
        /// <summary>For the clock going back to be a rewind, the car is this close to where the lap was (m).</summary>
        public const float RewindMatch = 8f;
        /// <summary>A move between two packets beyond this, plus what the speed explains, is a jump (m).</summary>
        public const float JumpMetres = 50f;
        /// <summary>Driving this far with the lap clock stopped is free roam (m): more than the roll-in before the go.</summary>
        public const float FreeRoamMetres = 150f;
        /// <summary>To lock onto a reference midway, the car is this close to its path (m).</summary>
        public const float LockMatch = 15f;
        /// <summary>A lap clock back under this (s) is a restart or the next race.</summary>
        public const float RestartClock = 1f;
        /// <summary>The go comes within this many seconds of the clock starting.</summary>
        public const float GoWindow = 15f;

        private readonly List<LapReference> _references = new List<LapReference>();
        /// <summary>The best lap or run of each car and route since the app opened (in memory only).</summary>
        private readonly List<LapReference> _session = new List<LapReference>();
        /// <summary>The last finished lap or run of each car and route since the app opened (in memory only).</summary>
        private readonly List<LapReference> _latest = new List<LapReference>();
        /// <summary>Laps other players exported (replaced whole when the player imports or deletes one).</summary>
        private volatile List<LapReference> _imported = new List<LapReference>();
        /// <summary>The ghosts the player chose, each on its own track, in the order chosen (replaced whole).</summary>
        private volatile List<LapReference> _chosen = new List<LapReference>();
        private readonly IReferenceStore? _store;
        /// <summary>The sector times of each car and route since the app opened (in memory only; ADR-0029).</summary>
        private readonly List<SectorRecord> _sectorBook = new List<SectorRecord>();
        /// <summary>The track's condition now, from the screens or the player (any thread; <see cref="Races.ConditionWatch"/>).</summary>
        private volatile TrackState? _track;
        /// <summary>The tune on each build driven (<see cref="SetTune"/>), under this tracker's own lock-step (the hub locks).</summary>
        private readonly Dictionary<string, Garage.TuneStamp?> _tunes = new Dictionary<string, Garage.TuneStamp?>(StringComparer.Ordinal);
        /// <summary>Counts the events since the app opened (<see cref="LapReference.Event"/>).</summary>
        private int _event;
        private Segment? _segment;
        /// <summary>The lap just finished, in case a rewind takes the car back across the line.</summary>
        private Segment? _previous;
        private bool _inEvent;
        private bool _lapFinishedInEvent;
        private float? _lastLapTime;
        /// <summary>The last finished lap's sectors (<see cref="DeltaState.FinishedSectors"/>).</summary>
        private FinishedSectors? _finishedSectors;
        private bool _lastWasBest;
        /// <summary>The last finished lap had a rewind (for the HUD's flag on it).</summary>
        private bool _lastRewound;
        /// <summary>Wall and car hits, from every packet with the car (2026-12-15).</summary>
        private readonly HitJudge _hits = new HitJudge();
        /// <summary>The biggest hit of the last finished lap (for the HUD's flag on it).</summary>
        private HitSize _lastHit;
        private float _freeRoamMetres;
        private int _offPackets;
        /// <summary>A line crossed with the lap clock stopped: the lap it started, and where.</summary>
        private int _lineLap = -1;
        private float _lineDistance, _lineX, _lineZ;
        private bool _hasPosition;
        private float _x, _y, _z;
        /// <summary>Where the heading was last measured from, and the heading (the way the car moves).</summary>
        private bool _hasAnchor, _hasHeading;
        private float _anchorX, _anchorZ, _heading;

        public LapTracker(IReferenceStore? store = null)
        {
            _store = store;
            if (store != null)
            {
                foreach (var r in store.Load())
                    if (r.Samples.Count >= 2) _references.Add(r);
            }
        }

        public IReadOnlyList<LapReference> References => _references;

        /// <summary>
        /// The condition of the track of the event on now or about to start; null while nothing said it. A lap takes it as it
        /// starts, or later when it was not known then; only the player's own pick changes a lap's condition midway.
        /// </summary>
        public TrackState? Track
        {
            get => _track;
            set => _track = value;
        }

        /// <summary>The tune on a build (<see cref="Speedo.EngineCurve.KeyOf"/>), for the laps recorded with it; null = not known.</summary>
        public void SetTune(string build, Garage.TuneStamp? tune) => _tunes[build] = tune;

        /// <summary>The laps of other players the delta bar can compare with (any thread).</summary>
        public void SetImported(IEnumerable<LapReference> laps) =>
            _imported = laps.Where(r => r.Samples.Count >= 2).ToList();

        /// <summary>The ghosts the player chose in LABS › Voltas, own or imported, in their order (any thread).</summary>
        public void SetChosen(IEnumerable<LapReference> laps) =>
            _chosen = laps.Where(r => r.Samples.Count >= 2).ToList();

        public DeltaState State { get; private set; } = DeltaState.None;

        /// <summary>What a finished sector is compared with (the minimap's option; set from any thread).</summary>
        public SectorBasis SectorBasis { get; set; } = SectorBasis.Previous;

        /// <summary>Every finished lap or run, best or not, with all its channels (for the 3D view).</summary>
        public event Action<RecordedLap>? LapFinished;

        /// <summary>
        /// A rewind across the line took back a lap already given by <see cref="LapFinished"/> (the same object): the
        /// game throws that finish away, and the lap is given again, with <see cref="RecordedLap.Rewound"/> set, when the
        /// car crosses the line once more. The records list undoes what that first finish did (ADR-0036, item 8).
        /// </summary>
        public event Action<RecordedLap>? LapTakenBack;

        public void Update(Packet p)
        {
            // Weighed a moment after the blow (HitJudge.WindowMs): a hit in the last 0.3 s before a line counts on the
            // next lap.
            var hit = _hits.Update(p);
            if (!p.HasCar)
            {
                // Pause and menus: the lap waits, it does not end. But at the end of a sprint, and at the
                // last line of a circuit, the game sends no lap change, only "race off" (measured
                // 2026-11-27): with the whole route behind, that is the finish, and it is kept now
                // rather than when the next event starts.
                _offPackets++;
                if (_offPackets == FinishOffPackets && _segment != null && _segment.HasLast && _segment.LastD >= RouteDone) EndEvent();
                State = DeltaState.None;
                return;
            }
            _offPackets = 0;
            var moved = Moved(p);
            if (!p.InTimedEvent)
            {
                // The lap clock stopped while driving: the countdown, the roll after the finish, or free
                // roam. Only free roam goes on for 150 m.
                if (_segment != null && p.LapNumber == _segment.LapNumber + 1 && CarKeyOf(p) == _segment.CarKey)
                    FinishLap(_segment, p, next: false);
                if (_inEvent)
                {
                    _freeRoamMetres += moved;
                    if (_freeRoamMetres >= FreeRoamMetres) EndEvent();
                }
                State = DeltaState.None;
                return;
            }
            _freeRoamMetres = 0f;
            var clock = p.CurrentLap;

            var seg = _segment;
            if (seg != null)
            {
                if (CarKeyOf(p) != seg.CarKey)
                {
                    EndEvent();
                }
                else if (p.LapNumber == seg.LapNumber + 1)
                {
                    FinishLap(seg, p, next: true);
                }
                else if (p.LapNumber < seg.LapNumber)
                {
                    // Rewound across the line: back to the lap before, from where the car is.
                    if (_previous != null && _previous.LapNumber == p.LapNumber && _previous.RewindTo(p))
                    {
                        _segment = _previous;
                        // Its first finish no longer stands (the lap is given again at the line, marked as rewound).
                        var taken = _previous.Emitted;
                        _previous.Emitted = null;
                        _finishedSectors = null;
                        if (taken != null) LapTakenBack?.Invoke(taken);
                    }
                    else
                        EndEvent();
                    _previous = null;
                }
                else if (p.LapNumber != seg.LapNumber)
                {
                    EndEvent();
                }
                else if (clock < seg.LastT - 0.05f)
                {
                    if (clock < RestartClock && seg.LastT > 2f) EndEvent();
                    else if (seg.RewindTo(p)) { }
                    else if (IsGo(seg, p)) _segment = new Segment(p, complete: true);
                    else EndEvent();
                }
                else if (Jumped(seg, p))
                {
                    EndEvent();
                }
            }
            else if (_inEvent)
            {
                // The clock runs again after a line crossed with it stopped: the next lap if the car is
                // still there, or else the next race.
                if (p.LapNumber == _lineLap && Near(_lineX, _lineZ, p.PositionX, p.PositionZ, JumpMetres + Math.Abs(p.Speed)))
                    _segment = new Segment(p, complete: true, anchor: _lineDistance);
                else
                    EndEvent();
                _lineLap = -1;
            }

            if (_segment == null)
            {
                _inEvent = true;
                _lapFinishedInEvent = false;
                _lastLapTime = null;
                _finishedSectors = null;
                _lastWasBest = false;
                _lastRewound = false;
                _lastHit = HitSize.None;
                _previous = null;
                // Joined midway (the app started during the lap): no reference from this part.
                _segment = new Segment(p, complete: clock < RestartClock);
                _event++;
            }

            var s = _segment;
            s.Event = _event;
            var track = _track;
            if (track != null && (s.Track == null || track.Picked)) s.Track = track;
            if (hit > s.Hit) s.Hit = hit;
            if (!s.Complete && s.Locked == null) LockOn(s, p);
            var d = p.DistanceTraveled - s.Anchor;
            s.Add(d, clock, p);

            var reference = Match(s, d, p.PositionX, p.PositionZ);
            var refTime = reference?.TimeAt(d);
            var carBest = Gap(reference, d, clock, s);
            // "Any car" is any car of this car's class (the owner, 2026-12-08: a lap in another class
            // says nothing about this one).
            var anyCar = Gap(MatchIn(_references, s, d, p.PositionX, p.PositionZ, anyCar: true, carClass: ClassOf(s.CarKey)), d, clock, s);
            var session = Gap(MatchIn(_session, s, d, p.PositionX, p.PositionZ, anyCar: false), d, clock, s);
            var previous = Gap(MatchIn(_latest, s, d, p.PositionX, p.PositionZ, anyCar: false, anySurface: true), d, clock, s);
            var imported = Gap(MatchImported(s, d, p.PositionX, p.PositionZ), d, clock, s);
            var chosen = ChosenHere(s, d, p.PositionX, p.PositionZ, clock);
            // A lap of this route: its length cuts the sectors, and the minimap draws its path.
            var route = session?.Source ?? previous?.Source ?? carBest?.Source ?? anyCar?.Source ?? imported?.Source
                        ?? (chosen.Length > 0 ? chosen[0].Source : null);
            var sectors = SectorsNow(s, d, clock, route);
            var mapRoute = route ?? s.Record?.Route;
            State = new DeltaState
            {
                InEvent = true,
                LapNumber = p.LapNumber,
                LapTime = clock,
                Delta = refTime.HasValue ? clock - refTime.Value : (float?)null,
                ReferenceTime = reference?.Time,
                ReferenceIsLap = reference?.IsLap ?? false,
                LastLapTime = _lastLapTime,
                LastWasBest = _lastWasBest,
                CarBest = carBest,
                AnyCar = anyCar,
                Session = session,
                Previous = previous,
                Imported = imported,
                Chosen = chosen,
                X = p.PositionX,
                Z = p.PositionZ,
                Heading = _heading,
                HasHeading = _hasHeading,
                Sectors = sectors,
                FinishedSectors = _finishedSectors,
                MapRoute = mapRoute,
                DrivenPath = mapRoute == null ? s.Snapshot() : null,
                LapRewound = s.Rewound,
                LastRewound = _lastRewound,
                LapHit = s.Hit,
                LastHit = _lastHit,
            };
        }

        /// <summary>
        /// The sectors now (ADR-0029): a sector gets its time and colour as the car leaves it, a rewind to
        /// before its end takes them back, and the sectors ahead keep the last lap's colours.
        /// </summary>
        private SectorState? SectorsNow(Segment s, float d, float clock, LapReference? route)
        {
            if (!s.Complete) return null;
            if (s.Record == null && s.Samples.Count != s.SearchedAt)
            {
                s.SearchedAt = s.Samples.Count;
                var found = FindRecord(s.CarKey, s.Samples, s.Surface);
                if (found == null && route != null)
                {
                    found = new SectorRecord { CarKey = s.CarKey, Route = route, Length = route.Distance, Surface = s.Surface };
                    _sectorBook.Add(found);
                }
                s.Record = found;
            }
            var record = s.Record;
            if (record == null || record.Length <= 0f) return null;
            for (var k = 0; k < SectorState.Count - 1; k++)
            {
                var cut = record.Cut(k + 1);
                if (s.CutClock[k].HasValue && d < cut - 1f)
                {
                    // Rewound to before the sector's end: it is not done any more.
                    s.CutClock[k] = null;
                    s.SectorTimes[k] = null;
                    s.SectorMarks[k] = SectorMark.None;
                }
                else if (!s.CutClock[k].HasValue && d >= cut && (k == 0 || s.CutClock[k - 1].HasValue))
                {
                    var at = ClockAtCut(s, cut, d, clock);
                    if (!at.HasValue) continue;
                    var time = at.Value - (k == 0 ? 0f : s.CutClock[k - 1]!.Value);
                    if (time <= 0f) continue;
                    s.CutClock[k] = at;
                    s.SectorTimes[k] = time;
                    s.SectorMarks[k] = record.Judge(k, time, SectorBasis, BestLapSectors(s.CarKey, record));
                }
            }
            var current = d < record.Cut(1) ? 0 : d < record.Cut(2) ? 1 : 2;
            var view = new SectorState { RouteLength = record.Length, Current = current, Laps = record.Laps };
            for (var k = 0; k < SectorState.Count; k++)
            {
                view.Times[k] = k < current ? s.SectorTimes[k] : null;
                view.Marks[k] = k < current ? s.SectorMarks[k] : k == current ? SectorMark.InProgress : record.LastMarks[k];
                view.Best[k] = float.IsNaN(record.Best[k]) ? (float?)null : record.Best[k];
                view.BestLap[k] = record.BestLap[k];
            }
            return view;
        }

        /// <summary>The lap clock where the car passed a sector's end: from the samples, or between the last one and now.</summary>
        private static float? ClockAtCut(Segment s, float cut, float d, float clock)
        {
            var t = SectorTimes.At(s.Samples, cut);
            if (t.HasValue) return t;
            if (s.Samples.Count == 0) return null;
            var last = s.Samples[s.Samples.Count - 1];
            if (last.D > cut || d <= last.D || clock < last.T) return null;
            return last.T + (clock - last.T) * (cut - last.D) / (d - last.D);
        }

        /// <summary>The session's best lap's sector times, when the sectors are compared with it.</summary>
        private float[]? BestLapSectors(string carKey, SectorRecord record)
        {
            if (SectorBasis != SectorBasis.SessionBestLap) return null;
            foreach (var r in _session)
                if (r.CarKey == carKey && r.Surface == record.Surface && SameRoute(r, record.Route.Samples)) return SectorTimes.Of(r.Samples, r.Time, record.Length);
            return null;
        }

        private SectorRecord? FindRecord(string carKey, List<LapSample> samples, TrackSurface surface)
        {
            if (samples.Count == 0) return null;
            foreach (var r in _sectorBook)
                if (r.CarKey == carKey && r.Surface == surface && r.Route.Samples.Count >= 2 && SameRoute(r.Route, samples)) return r;
            return null;
        }

        /// <summary>A finished lap or run: its sectors count for the session (ADR-0029).</summary>
        private void CountSectors(Segment seg, float time, bool isLap, float distance)
        {
            var record = seg.Record != null && seg.Record.Surface == seg.Surface && SameRoute(seg.Record.Route, seg.Samples)
                ? seg.Record : FindRecord(seg.CarKey, seg.Samples, seg.Surface);
            if (record == null)
            {
                var route = new LapReference { CarKey = seg.CarKey, IsLap = isLap, Time = time, Distance = distance, Samples = new List<LapSample>(seg.Samples) };
                record = new SectorRecord { CarKey = seg.CarKey, Route = route, Length = distance, Surface = seg.Surface };
                _sectorBook.Add(record);
            }
            // An abandoned run is not a whole route: its last sector would be too short.
            if (distance < record.Length * 0.97f) return;
            var times = SectorTimes.Of(seg.Samples, time, record.Length);
            if (times == null) return;
            var bestLap = BestLapSectors(seg.CarKey, record);
            var marks = new SectorMark[SectorState.Count];
            for (var k = 0; k < SectorState.Count; k++) marks[k] = record.Judge(k, times[k], SectorBasis, bestLap);
            record.Add(times, marks);
            // The state is still the last packet's of this lap: its references are the ones the lap ran against.
            _finishedSectors = new FinishedSectors
            {
                RouteLength = record.Length,
                Times = new float?[] { times[0], times[1], times[2] },
                CarBest = State.CarBest?.Source,
                AnyCar = State.AnyCar?.Source,
                Session = State.Session?.Source,
                Previous = State.Previous?.Source,
                Imported = State.Imported?.Source,
            };
        }

        private static RefGap? Gap(LapReference? r, float d, float clock, Segment seg)
        {
            var t = r?.TimeAt(d);
            if (!t.HasValue) return null;
            // Laps of one event ran on the same track, whether the app knows which or not.
            var mark = r!.Event != 0 && r.Event == seg.Event ? ConditionMark.None : ConditionMarks.Of(seg.Surface, r.Surface);
            return new RefGap { Delta = clock - t.Value, Time = r.Time, IsLap = r.IsLap, Source = r, At = d, Mark = mark };
        }

        /// <summary>Metres driven since the last packet with a car (jumps do not count).</summary>
        private float Moved(Packet p)
        {
            var step = 0f;
            if (_hasPosition)
            {
                var dx = p.PositionX - _x;
                var dy = p.PositionY - _y;
                var dz = p.PositionZ - _z;
                step = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (step > JumpMetres) step = 0f;
            }
            _hasPosition = true;
            _x = p.PositionX;
            _y = p.PositionY;
            _z = p.PositionZ;
            // The way the car moves, measured over 1.5 m so it does not shake (a jump starts again).
            var hx = p.PositionX - _anchorX;
            var hz = p.PositionZ - _anchorZ;
            var far = hx * hx + hz * hz;
            if (!_hasAnchor || far > JumpMetres * JumpMetres)
            {
                _hasAnchor = true;
                _hasHeading = false;
                _anchorX = p.PositionX;
                _anchorZ = p.PositionZ;
            }
            else if (far >= 1.5f * 1.5f)
            {
                _heading = (float)Math.Atan2(hx, hz);
                _hasHeading = true;
                _anchorX = p.PositionX;
                _anchorZ = p.PositionZ;
            }
            return step;
        }

        /// <summary>The game counted the next lap: the segment is a whole lap, from line to line.</summary>
        private void FinishLap(Segment seg, Packet p, bool next)
        {
            var lapTime = p.LastLap > 0f ? p.LastLap : seg.LastT;
            _finishedSectors = null;
            seg.CloseAtLine(p.DistanceTraveled - seg.Anchor, lapTime, p.PositionX, p.PositionZ);
            _lastWasBest = Finish(seg, lapTime, isLap: true);
            _lastLapTime = lapTime;
            _lastRewound = seg.Rewound;
            _lastHit = seg.Hit;
            _lapFinishedInEvent = true;
            _previous = seg;
            if (next)
            {
                _segment = new Segment(p, complete: true) { Track = seg.Track };
                return;
            }
            // The clock stopped at the line: the next lap starts when it runs again, or that was the last.
            _segment = null;
            _lineLap = p.LapNumber;
            _lineDistance = p.DistanceTraveled;
            _lineX = p.PositionX;
            _lineZ = p.PositionZ;
        }

        /// <summary>The car is far from where it was, more than its speed explains.</summary>
        private static bool Jumped(Segment seg, Packet p)
        {
            if (!seg.HasLast) return false;
            var seconds = Math.Min(1f, unchecked(p.TimestampMs - seg.LastTimestamp) / 1000f);
            return !Near(seg.LastX, seg.LastZ, p.PositionX, p.PositionZ, JumpMetres + Math.Abs(p.Speed) * seconds);
        }

        /// <summary>The clock jumped back early in the first lap, near where the car rolled in: the go.</summary>
        private bool IsGo(Segment seg, Packet p) =>
            seg.LapNumber == 0 && !_lapFinishedInEvent && seg.LastT < GoWindow &&
            Near(seg.FirstX, seg.FirstZ, p.PositionX, p.PositionZ, 300f);

        private void EndEvent()
        {
            var seg = _segment;
            seg?.Close();
            if (seg != null && seg.Samples.Count > 0)
            {
                var last = seg.Samples[seg.Samples.Count - 1];
                if (!_lapFinishedInEvent)
                {
                    Finish(seg, last.T, isLap: false);
                }
                else
                {
                    // Some finishes do not change the lap number: accept the last lap when it is
                    // as long as the laps already finished on this route.
                    var lap = FindSameRoute(_references, seg.CarKey, true, seg.Samples, null);
                    if (lap != null && Math.Abs(last.D - lap.Distance) <= lap.Distance * 0.03f)
                        Finish(seg, last.T, isLap: true);
                }
            }
            _segment = null;
            _previous = null;
            _freeRoamMetres = 0f;
            _lineLap = -1;
            _inEvent = false;
        }

        /// <summary>Keeps the finished lap or run if it is a better reference. True when it was kept.</summary>
        private bool Finish(Segment seg, float time, bool isLap)
        {
            if (!seg.Complete || seg.Samples.Count < 10 || seg.Samples[0].D > 15f || time <= 0f) return false;
            var distance = seg.Samples[seg.Samples.Count - 1].D;
            if (!isLap && (distance < MinRunDistance || time < MinRunSeconds || RecordedLap.PathMetres(seg.Rows) < MinRunMetres)) return false;
            // A screen that said another length was not this event's: the lap has no condition then (ADR-0042).
            if (seg.Track != null && !seg.Track.Fits(RecordedLap.PathMetres(seg.Rows))) seg.Track = null;
            _tunes.TryGetValue(seg.Build, out var tune);
            CountSectors(seg, time, isLap, distance);
            var kept = Keep(seg, time, isLap, distance);
            var lap = new RecordedLap
            {
                RecordedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                CarOrdinal = seg.CarOrdinal,
                CarClass = seg.CarClass,
                PerformanceIndex = seg.PerformanceIndex,
                Drivetrain = seg.Drivetrain,
                IsLap = isLap,
                LapNumber = seg.LapNumber,
                Time = time,
                Distance = distance,
                IsBest = kept,
                Samples = new List<float[]>(seg.Rows),
                Metres = RecordedLap.PathMetres(seg.Rows),
                // Since 2026-12-13 the file says whether a rewind took the car back (ADR-0036, item 8).
                Rewound = seg.Rewound,
                // Since 2026-12-15, the biggest wall or car hit the app estimated (HitJudge; 0 = none).
                Hit = (int)seg.Hit,
                Track = seg.Track,
                TuneId = tune?.Id,
                TuneName = tune?.Name,
                TuneGuess = tune != null && !tune.Sure,
            };
            seg.Emitted = lap;
            LapFinished?.Invoke(lap);
            return kept;
        }

        private bool Keep(Segment seg, float time, bool isLap, float distance)
        {
            var candidate = new LapReference
            {
                CarKey = seg.CarKey,
                IsLap = isLap,
                Time = time,
                Distance = distance,
                RecordedAt = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Samples = new List<LapSample>(seg.Samples),
                Track = seg.Track,
                Event = seg.Event,
            };
            var surface = candidate.Surface;
            // Best or not, it is the previous lap for the next one; and maybe the best since the app opened.
            Replace(_latest, FindSameRoute(_latest, seg.CarKey, isLap, candidate.Samples, null), candidate);
            var inSession = FindSameRoute(_session, seg.CarKey, isLap, candidate.Samples, surface);
            if (inSession == null || Beats(candidate, inSession)) Replace(_session, inSession, candidate);

            // One best per condition (ADR-0042): the snow's never takes the place of the dry's.
            var existing = FindSameRoute(_references, seg.CarKey, isLap, candidate.Samples, surface);
            if (existing != null && !Beats(candidate, existing)) return false;
            Replace(_references, existing, candidate);
            _store?.Save(candidate, existing);
            // The first of its condition is kept to compare with, but it is the player's best only when no lap from before the
            // conditions was faster.
            var before = existing == null && surface != TrackSurface.Unknown ? FindSameRoute(_references, seg.CarKey, isLap, candidate.Samples, TrackSurface.Unknown) : null;
            return before == null || Beats(candidate, before);
        }

        /// <summary>As long (within 3%) and faster, or a clearly longer run (the old one was abandoned).</summary>
        private static bool Beats(LapReference candidate, LapReference existing)
        {
            var sameLength = Math.Abs(candidate.Distance - existing.Distance) <= existing.Distance * 0.03f;
            return sameLength ? candidate.Time < existing.Time : !candidate.IsLap && candidate.Distance > existing.Distance;
        }

        private static void Replace(List<LapReference> list, LapReference? old, LapReference fresh)
        {
            if (old != null) list.Remove(old);
            list.Add(fresh);
        }

        /// <param name="surface">Only laps of this condition; null = any.</param>
        private static LapReference? FindSameRoute(List<LapReference> list, string carKey, bool isLap, List<LapSample> samples, TrackSurface? surface)
        {
            foreach (var r in list)
            {
                if (r.CarKey != carKey || r.IsLap != isLap || (surface.HasValue && r.Surface != surface.Value)) continue;
                if (SameRoute(r, samples)) return r;
            }
            return null;
        }

        /// <summary>Same start, and the same path at a quarter, half and three quarters of the shorter one.</summary>
        private static bool SameRoute(LapReference r, List<LapSample> samples)
        {
            if (!Near(r.Samples[0].X, r.Samples[0].Z, samples[0].X, samples[0].Z, StartMatch)) return false;
            var length = Math.Min(r.Distance, samples[samples.Count - 1].D);
            for (var k = 1; k <= 3; k++)
            {
                var d = length * k / 4f;
                var s = SampleAt(samples, d);
                r.PositionAt(d, out var x, out var z);
                if (!Near(x, z, s.X, s.Z, PathMatch)) return false;
            }
            return true;
        }

        /// <summary>The fastest reference for this car whose path matches the segment so far.</summary>
        private LapReference? Match(Segment seg, float d, float x, float z)
        {
            if (seg.Locked != null)
            {
                var r = seg.Locked;
                r.PositionAt(d, out var lx, out var lz);
                if (d <= r.Distance + LapReference.EndSlack && Near(lx, lz, x, z, PathMatch)) return r;
                // Off that path now: look again.
                seg.Unlock();
                return null;
            }
            return MatchIn(_references, seg, d, x, z, anyCar: false);
        }

        /// <summary>
        /// Another player's lap on this path: of this car's class when there is one (a lap in a faster
        /// class says little), else the fastest of any.
        /// </summary>
        private LapReference? MatchImported(Segment seg, float d, float x, float z)
        {
            var imported = _imported;
            if (imported.Count == 0) return null;
            return MatchIn(imported, seg, d, x, z, anyCar: true, carClass: ClassOf(seg.CarKey))
                   ?? MatchIn(imported, seg, d, x, z, anyCar: true);
        }

        /// <summary>The chosen ghosts whose path the car is on, in their order (any car).</summary>
        private RefGap[] ChosenHere(Segment seg, float d, float x, float z, float clock)
        {
            var chosen = _chosen;
            if (chosen.Count == 0) return DeltaState.NoGaps;
            List<RefGap>? here = null;
            foreach (var r in chosen)
            {
                if (!OnPath(r, seg, d, x, z)) continue;
                var gap = Gap(r, d, clock, seg);
                if (gap == null) continue;
                (here ??= new List<RefGap>()).Add(gap);
            }
            return here == null ? DeltaState.NoGaps : here.ToArray();
        }

        /// <summary>The class part of a car key ("247/4" → "4").</summary>
        private static string ClassOf(string carKey)
        {
            var slash = carKey.IndexOf('/');
            return slash < 0 ? "" : carKey.Substring(slash + 1);
        }

        /// <summary>
        /// The fastest reference of a list (of this car, or of any car; of one class when given) whose path
        /// matches the segment so far. Joined midway and locked onto a reference, the lap's start is
        /// unknown: only the place counts. One driven in this lap's condition comes before a faster one of another (ADR-0042);
        /// without one, the fastest of all is compared all the same, and its gap is marked (<see cref="RefGap.Mark"/>).
        /// </summary>
        /// <param name="anySurface">The conditions do not choose (the previous lap is the last one driven).</param>
        private static LapReference? MatchIn(List<LapReference> list, Segment seg, float d, float x, float z, bool anyCar, string? carClass = null, bool anySurface = false)
        {
            var surface = anySurface ? TrackSurface.Unknown : seg.Surface;
            if (seg.Samples.Count == 0 || (!seg.Complete && seg.Locked == null)) return null;
            LapReference? best = null;
            foreach (var r in list)
            {
                if (!anyCar && r.CarKey != seg.CarKey) continue;
                if (carClass != null && ClassOf(r.CarKey) != carClass) continue;
                if (!OnPath(r, seg, d, x, z)) continue;
                // Laps first: an abandoned first lap can also be stored as a short run.
                if (best == null || (r.IsLap && !best.IsLap)) best = r;
                else if (r.IsLap == best.IsLap)
                {
                    var here = surface != TrackSurface.Unknown && r.Surface == surface;
                    var there = surface != TrackSurface.Unknown && best.Surface == surface;
                    if (here == there ? r.Time < best.Time : here) best = r;
                }
            }
            return best;
        }

        /// <summary>The car is on this reference's path here: the same start (when the lap's start is known) and the same place.</summary>
        private static bool OnPath(LapReference r, Segment seg, float d, float x, float z)
        {
            if (seg.Samples.Count == 0 || (!seg.Complete && seg.Locked == null) || d > r.Distance + LapReference.EndSlack) return false;
            if (seg.Complete && !Near(r.Samples[0].X, r.Samples[0].Z, seg.Samples[0].X, seg.Samples[0].Z, StartMatch)) return false;
            r.PositionAt(d, out var rx, out var rz);
            return Near(rx, rz, x, z, PathMatch);
        }

        /// <summary>
        /// Joined midway: finds where the car is on a reference of this car, going the same way, and
        /// counts the lap's place from there. Where a path crosses itself, the point whose time is
        /// closest to the lap clock wins.
        /// </summary>
        private void LockOn(Segment seg, Packet p)
        {
            if (!seg.HasLast) return;
            var hx = p.PositionX - seg.LastX;
            var hz = p.PositionZ - seg.LastZ;
            var heading = (float)Math.Sqrt(hx * hx + hz * hz);
            if (heading < 0.3f) return;
            LapReference? best = null;
            float bestD = 0f, bestGap = float.MaxValue;
            foreach (var r in _references)
            {
                if (r.CarKey != seg.CarKey) continue;
                for (var i = 0; i + 1 < r.Samples.Count; i++)
                {
                    var a = r.Samples[i];
                    if (!Near(a.X, a.Z, p.PositionX, p.PositionZ, LockMatch)) continue;
                    var b = r.Samples[i + 1];
                    var tx = b.X - a.X;
                    var tz = b.Z - a.Z;
                    var tl = (float)Math.Sqrt(tx * tx + tz * tz);
                    if (tl < 0.01f || (hx * tx + hz * tz) / (heading * tl) < 0.7f) continue;
                    var gap = Math.Abs(a.T - p.CurrentLap);
                    if (gap >= bestGap) continue;
                    var along = ((p.PositionX - a.X) * tx + (p.PositionZ - a.Z) * tz) / (tl * tl);
                    best = r;
                    bestGap = gap;
                    bestD = a.D + (b.D - a.D) * Math.Max(0f, Math.Min(1f, along));
                }
            }
            if (best != null) seg.Lock(best, p.DistanceTraveled - bestD);
        }

        private static LapSample SampleAt(List<LapSample> samples, float d)
        {
            foreach (var s in samples)
                if (s.D >= d) return s;
            return samples[samples.Count - 1];
        }

        private static bool Near(float ax, float az, float bx, float bz, float max)
        {
            var dx = ax - bx;
            var dz = az - bz;
            return dx * dx + dz * dz <= max * max;
        }

        private sealed partial class Segment
        {
            public readonly string CarKey;
            public readonly int LapNumber;
            /// <summary>Started at the line (or the go): only then can it become a reference.</summary>
            public readonly bool Complete;
            public readonly List<LapSample> Samples = new List<LapSample>();
            /// <summary>All channels, every <see cref="RecordedLap.Step"/> units.</summary>
            public readonly List<float[]> Rows = new List<float[]>();
            public readonly int CarOrdinal, CarClass, PerformanceIndex, Drivetrain;
            public readonly float FirstX, FirstZ;
            /// <summary>The build driven (<see cref="Speedo.EngineCurve.KeyOf"/>), for the tune's name.</summary>
            public readonly string Build;
            /// <summary>The track's condition, once known.</summary>
            public TrackState? Track;
            public TrackSurface Surface => Track?.Surface ?? TrackSurface.Unknown;
            public int Event;
            /// <summary>DistanceTraveled at the lap's start: the lap's place is DistanceTraveled minus this.</summary>
            public float Anchor { get; private set; }
            /// <summary>Joined midway and found on this reference.</summary>
            public LapReference? Locked { get; private set; }
            /// <summary>A rewind took the car back during this lap (<see cref="RewindTo"/> said so).</summary>
            public bool Rewound;
            /// <summary>The biggest wall or car hit during this lap (<see cref="HitJudge"/>).</summary>
            public HitSize Hit;
            /// <summary>What <see cref="LapFinished"/> gave for this segment, until a rewind across the line takes it back.</summary>
            public RecordedLap? Emitted;
            /// <summary>Where and when the last packet put the car.</summary>
            public bool HasLast;
            public float LastD, LastT, LastX, LastZ;
            public uint LastTimestamp;
            /// <summary>The last point with the clock running (after the finish it stops).</summary>
            private LapSample? _lastRunning;
            /// <summary>The session's sector times of this route (ADR-0029), once known; and at how many samples it was last looked for.</summary>
            public SectorRecord? Record;
            public int SearchedAt = -1;
            /// <summary>The lap clock at each sector's end, and each finished sector's time and colour.</summary>
            public readonly float?[] CutClock = new float?[SectorState.Count];
            public readonly float?[] SectorTimes = new float?[SectorState.Count];
            public readonly SectorMark[] SectorMarks = new SectorMark[SectorState.Count];
            private LapSample[] _snapshot = new LapSample[0];

            /// <summary>The path so far, for the minimap: a copy, made again every 10 samples, that any thread can read.</summary>
            public IReadOnlyList<LapSample> Snapshot()
            {
                if (Samples.Count >= _snapshot.Length + 10 || Samples.Count < _snapshot.Length) _snapshot = Samples.ToArray();
                return _snapshot;
            }

            public Segment(Packet p, bool complete, float? anchor = null)
            {
                Complete = complete;
                CarOrdinal = p.CarOrdinal;
                CarClass = p.CarClass;
                PerformanceIndex = p.CarPerformanceIndex;
                Drivetrain = p.DrivetrainType;
                CarKey = CarKeyOf(p);
                Build = Speedo.EngineCurve.KeyOf(p);
                LapNumber = p.LapNumber;
                Anchor = anchor ?? p.DistanceTraveled;
                FirstX = p.PositionX;
                FirstZ = p.PositionZ;
            }

            public void Add(float d, float t, Packet p)
            {
                float x = p.PositionX, z = p.PositionZ;
                HasLast = true;
                LastD = d;
                LastT = t;
                LastX = x;
                LastZ = z;
                LastTimestamp = p.TimestampMs;
                // Rewind: drop what lies past the point the game went back to.
                while (Samples.Count > 0 && (Samples[Samples.Count - 1].D > d + 1f || Samples[Samples.Count - 1].T > t + 0.05f))
                    Samples.RemoveAt(Samples.Count - 1);
                while (Rows.Count > 0 && (Rows[Rows.Count - 1][0] > d + 1f || Rows[Rows.Count - 1][1] > t + 0.05f))
                {
                    Rows.RemoveAt(Rows.Count - 1);
                    Edits++;
                }
                d = Math.Max(0f, d);
                if (_lastRunning == null || t > _lastRunning.T || t < _lastRunning.T - 0.05f)
                    _lastRunning = new LapSample(d, t, p);
                if (Rows.Count == 0 || (d >= Rows[Rows.Count - 1][0] + RecordedLap.Step && t > Rows[Rows.Count - 1][1]))
                    Rows.Add(RecordedLap.Row(p, d, t));
                if (Samples.Count == 0)
                {
                    Samples.Add(new LapSample(d, t, p));
                    return;
                }
                var last = Samples[Samples.Count - 1];
                // A frozen clock adds nothing.
                if (d >= last.D + SampleStep && t > last.T) Samples.Add(new LapSample(d, t, p));
            }

            /// <summary>
            /// The clock went back: if the car is where this lap was when the clock read the same, it is
            /// a rewind, and the lap's place is counted from there whatever DistanceTraveled did.
            /// </summary>
            public bool RewindTo(Packet p)
            {
                var clock = p.CurrentLap;
                if (Samples.Count == 0 || clock < Samples[0].T - 0.05f) return false;
                float d, x, z;
                var i = 0;
                while (i < Samples.Count && Samples[i].T <= clock) i++;
                if (i >= Samples.Count)
                {
                    var last = Samples[Samples.Count - 1];
                    d = last.D;
                    x = last.X;
                    z = last.Z;
                }
                else
                {
                    var a = Samples[i - 1 < 0 ? 0 : i - 1];
                    var b = Samples[i];
                    var f = b.T > a.T ? (clock - a.T) / (b.T - a.T) : 0f;
                    d = a.D + (b.D - a.D) * f;
                    x = a.X + (b.X - a.X) * f;
                    z = a.Z + (b.Z - a.Z) * f;
                }
                if (!Near(x, z, p.PositionX, p.PositionZ, RewindMatch)) return false;
                Anchor = p.DistanceTraveled - d;
                Rewound = true;
                return true;
            }

            public void Lock(LapReference reference, float anchor)
            {
                Locked = reference;
                Anchor = anchor;
                // What came before was counted from an unknown start.
                Samples.Clear();
                Rows.Clear();
                Edits++;
                _lastRunning = null;
            }

            public void Unlock() => Locked = null;

            /// <summary>Ends the samples at the last point with the clock running, not up to 5 units before.</summary>
            public void Close()
            {
                if (_lastRunning != null) Append(_lastRunning);
            }

            /// <summary>Ends the samples at the line, with the lap time the game gave.</summary>
            public void CloseAtLine(float d, float t, float x, float z)
            {
                Close();
                // The car values of the line are the last ones the lap recorded.
                var near = _lastRunning ?? (Samples.Count > 0 ? Samples[Samples.Count - 1] : null);
                Append(near != null ? near.Moved(d, t, x, z) : new LapSample(d, t, x, z));
            }

            private void Append(LapSample s)
            {
                var last = Samples.Count > 0 ? Samples[Samples.Count - 1] : null;
                if (last == null || (s.D > last.D + 0.01f && s.T > last.T)) Samples.Add(s);
            }
        }

        public static string CarKeyOf(Packet p) =>
            p.CarOrdinal.ToString(CultureInfo.InvariantCulture) + "/" + p.CarClass.ToString(CultureInfo.InvariantCulture);
    }
}
