using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>A point of a lap: distance from the lap start (m), time (s) and map position.</summary>
    [DataContract]
    public sealed class LapSample
    {
        [DataMember(Order = 1)] public float D;
        [DataMember(Order = 2)] public float T;
        [DataMember(Order = 3)] public float X;
        [DataMember(Order = 4)] public float Z;

        public LapSample(float d, float t, float x, float z)
        {
            D = d;
            T = t;
            X = x;
            Z = z;
        }
    }

    /// <summary>
    /// The player's best lap (circuit) or run (sprint) for one car and class on one route, kept only on
    /// the player's PC (ADR-0025). The route is not named: it is the path itself, matched by position.
    /// </summary>
    [DataContract]
    public sealed class LapReference
    {
        /// <summary>Car ordinal and class, e.g. "247/4".</summary>
        [DataMember(Order = 1)] public string CarKey = "";
        /// <summary>True for a circuit lap, false for a whole sprint run.</summary>
        [DataMember(Order = 2)] public bool IsLap;
        [DataMember(Order = 3)] public float Time;
        [DataMember(Order = 4)] public float Distance;
        [DataMember(Order = 5)] public string RecordedAt = "";
        [DataMember(Order = 6)] public List<LapSample> Samples = new List<LapSample>();

        /// <summary>Time at a lap distance, or null outside the recorded part.</summary>
        public float? TimeAt(float d)
        {
            if (Samples.Count == 0) return null;
            var i = IndexAfter(d);
            if (i == 0) return null;
            if (i == Samples.Count) return d <= Samples[i - 1].D + 0.01f ? Samples[i - 1].T : (float?)null;
            var a = Samples[i - 1];
            var b = Samples[i];
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            return a.T + (b.T - a.T) * f;
        }

        /// <summary>Map position at a lap distance (clamped to the recorded part).</summary>
        public void PositionAt(float d, out float x, out float z)
        {
            var i = IndexAfter(d);
            if (i <= 0)
            {
                x = Samples[0].X;
                z = Samples[0].Z;
                return;
            }
            if (i >= Samples.Count)
            {
                x = Samples[Samples.Count - 1].X;
                z = Samples[Samples.Count - 1].Z;
                return;
            }
            var a = Samples[i - 1];
            var b = Samples[i];
            var f = b.D > a.D ? (d - a.D) / (b.D - a.D) : 0f;
            x = a.X + (b.X - a.X) * f;
            z = a.Z + (b.Z - a.Z) * f;
        }

        /// <summary>Index of the first sample beyond d (binary search; samples grow with D).</summary>
        private int IndexAfter(float d)
        {
            int lo = 0, hi = Samples.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (Samples[mid].D <= d) lo = mid + 1;
                else hi = mid;
            }
            return lo;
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
    }

    /// <summary>
    /// Live delta against the player's own best, by distance: at each metre of the lap, how much
    /// slower or faster than the reference at the same metre.
    /// </summary>
    /// <remarks>
    /// Circuits: a lap ends when the game's lap number changes, with the game's own lap time.
    /// Sprints: the lap number stays 0, so the run ends when the event ends (race time stops,
    /// resets, or the event closes). A sprint run only replaces the reference when it is as long
    /// (within 3%) and faster, or clearly longer (the old one was abandoned midway).
    /// Rewinds move distance and time back, and the samples past that point are dropped.
    /// </remarks>
    public sealed class LapTracker
    {
        public const float SampleStep = 5f;
        public const float StartMatch = 30f;
        public const float PathMatch = 40f;
        public const float MinRunDistance = 200f;

        private readonly List<LapReference> _references = new List<LapReference>();
        private readonly IReferenceStore? _store;
        private Segment? _segment;
        private bool _inEvent;
        private bool _lapFinishedInEvent;
        private float _lastRaceTime;
        private float? _lastLapTime;
        private bool _lastWasBest;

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

        public DeltaState State { get; private set; } = DeltaState.None;

        /// <summary>Every finished lap or run, best or not, with all its channels (for the 3D view).</summary>
        public event Action<RecordedLap>? LapFinished;

        public void Update(Packet p)
        {
            if (!p.InTimedEvent)
            {
                if (_inEvent) EndEvent();
                State = DeltaState.None;
                return;
            }

            // A race clock back near zero is a restart (or the next event). A rewind also moves the
            // clock back, but not to the start.
            if (_inEvent && p.CurrentRaceTime < 1f && _lastRaceTime > 2f) EndEvent();
            if (!_inEvent || _segment == null)
            {
                _inEvent = true;
                _lapFinishedInEvent = false;
                _lastLapTime = null;
                _lastWasBest = false;
                // Joined midway (the app started during the event): no reference from this part.
                _segment = new Segment(p, complete: p.CurrentRaceTime < 1f);
            }
            _lastRaceTime = p.CurrentRaceTime;

            if (p.LapNumber > _segment.LapNumber)
            {
                var lapTime = p.LastLap > 0f ? p.LastLap : p.CurrentRaceTime - _segment.StartRaceTime;
                _lastWasBest = Finish(_segment, lapTime, isLap: true);
                _lastLapTime = lapTime;
                _lapFinishedInEvent = true;
                _segment = new Segment(p, complete: true);
            }
            else if (p.LapNumber < _segment.LapNumber)
            {
                // Rewound across the line: the lap restarts midway and cannot be a reference.
                _segment = new Segment(p, complete: false);
            }

            var d = p.DistanceTraveled - _segment.StartDistance;
            var t = p.CurrentRaceTime - _segment.StartRaceTime;
            _segment.Add(d, t, p);

            var reference = Match(_segment, d, p.PositionX, p.PositionZ);
            var refTime = reference?.TimeAt(d);
            State = new DeltaState
            {
                InEvent = true,
                LapNumber = p.LapNumber,
                LapTime = t,
                Delta = refTime.HasValue ? t - refTime.Value : (float?)null,
                ReferenceTime = reference?.Time,
                ReferenceIsLap = reference?.IsLap ?? false,
                LastLapTime = _lastLapTime,
                LastWasBest = _lastWasBest,
            };
        }

        private void EndEvent()
        {
            var seg = _segment;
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
                    var lap = FindSameRoute(seg.CarKey, true, seg.Samples);
                    if (lap != null && Math.Abs(last.D - lap.Distance) <= lap.Distance * 0.03f)
                        Finish(seg, last.T, isLap: true);
                }
            }
            _segment = null;
            _inEvent = false;
        }

        /// <summary>Keeps the finished lap or run if it is a better reference. True when it was kept.</summary>
        private bool Finish(Segment seg, float time, bool isLap)
        {
            if (!seg.Complete || seg.Samples.Count < 10 || seg.Samples[0].D > 15f || time <= 0f) return false;
            var distance = seg.Samples[seg.Samples.Count - 1].D;
            if (!isLap && distance < MinRunDistance) return false;
            var kept = Keep(seg, time, isLap, distance);
            LapFinished?.Invoke(new RecordedLap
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
            });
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
            };
            var existing = FindSameRoute(seg.CarKey, isLap, candidate.Samples);
            if (existing != null)
            {
                var sameLength = Math.Abs(distance - existing.Distance) <= existing.Distance * 0.03f;
                var better = sameLength ? time < existing.Time : !isLap && distance > existing.Distance;
                if (!better) return false;
                _references.Remove(existing);
            }
            _references.Add(candidate);
            _store?.Save(candidate, existing);
            return true;
        }

        private LapReference? FindSameRoute(string carKey, bool isLap, List<LapSample> samples)
        {
            foreach (var r in _references)
            {
                if (r.CarKey != carKey || r.IsLap != isLap) continue;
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
            LapReference? best = null;
            foreach (var r in _references)
            {
                if (r.CarKey != seg.CarKey || d > r.Distance) continue;
                if (!Near(r.Samples[0].X, r.Samples[0].Z, seg.Samples[0].X, seg.Samples[0].Z, StartMatch)) continue;
                r.PositionAt(d, out var rx, out var rz);
                if (!Near(rx, rz, x, z, PathMatch)) continue;
                // Laps first: an abandoned first lap can also be stored as a short run.
                if (best == null || (r.IsLap && !best.IsLap) || (r.IsLap == best.IsLap && r.Time < best.Time)) best = r;
            }
            return best;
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

        private sealed class Segment
        {
            public readonly string CarKey;
            public readonly int LapNumber;
            public readonly float StartDistance;
            public readonly float StartRaceTime;
            /// <summary>Started at the line: only then can it become a reference.</summary>
            public readonly bool Complete;
            public readonly List<LapSample> Samples = new List<LapSample>();
            /// <summary>All channels, every <see cref="RecordedLap.Step"/> metres.</summary>
            public readonly List<float[]> Rows = new List<float[]>();
            public readonly int CarOrdinal, CarClass, PerformanceIndex, Drivetrain;

            public Segment(Packet p, bool complete)
            {
                Complete = complete;
                CarOrdinal = p.CarOrdinal;
                CarClass = p.CarClass;
                PerformanceIndex = p.CarPerformanceIndex;
                Drivetrain = p.DrivetrainType;
                CarKey = CarKeyOf(p);
                LapNumber = p.LapNumber;
                StartDistance = p.DistanceTraveled;
                StartRaceTime = p.CurrentRaceTime;
            }

            public void Add(float d, float t, Packet p)
            {
                float x = p.PositionX, z = p.PositionZ;
                // Rewind: drop what lies past the point the game went back to.
                while (Samples.Count > 0 && (Samples[Samples.Count - 1].D > d + 1f || Samples[Samples.Count - 1].T > t + 0.05f))
                    Samples.RemoveAt(Samples.Count - 1);
                while (Rows.Count > 0 && (Rows[Rows.Count - 1][0] > d + 1f || Rows[Rows.Count - 1][1] > t + 0.05f))
                    Rows.RemoveAt(Rows.Count - 1);
                d = Math.Max(0f, d);
                if (Rows.Count == 0 || (d >= Rows[Rows.Count - 1][0] + RecordedLap.Step && t > Rows[Rows.Count - 1][1]))
                    Rows.Add(RecordedLap.Row(p, d, t));
                if (Samples.Count == 0)
                {
                    Samples.Add(new LapSample(d, t, x, z));
                    return;
                }
                var last = Samples[Samples.Count - 1];
                // A frozen clock (after the finish line) adds nothing.
                if (d >= last.D + SampleStep && t > last.T) Samples.Add(new LapSample(d, t, x, z));
            }
        }

        public static string CarKeyOf(Packet p) =>
            p.CarOrdinal.ToString(CultureInfo.InvariantCulture) + "/" + p.CarClass.ToString(CultureInfo.InvariantCulture);
    }
}
