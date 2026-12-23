using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Training
{
    /// <summary>
    /// The records list's rules (ADR-0036, item 8): which of the player's laps break a record, which record, and the
    /// time it had before. Fed the player's own laps in the order they were driven, from the stored laps and then live.
    /// Not thread-safe: lock around it.
    /// </summary>
    /// <remarks>
    /// - Only the player's own laps come in: never other players' laps (imported or chosen as ghosts), never the game's
    ///   leaderboards or servers.
    /// - Never counted: a lap a rewind took back (it sets no base either), the demo's made-up car, and laps the app
    ///   joined midway (the tracker never gives those). Since 2026-12-15 also a lap with a hit of at least
    ///   <see cref="HitLevel"/> (the agent's suggestion: like the game's dirty laps; the hit is estimated, see
    ///   <see cref="Hud.HitJudge"/>), which sets no base either.
    /// - "Same route" is the delta's rule: the start within <see cref="LapTracker.StartMatch"/> (30 m) and the path within
    ///   <see cref="LapTracker.PathMatch"/> (40 m) at a quarter, half and three quarters of the shorter line, circuit with
    ///   circuit and sprint with sprint.
    /// - The kinds: the car in its class (the same car in A and in S1 counts apart, like the delta), the class, any car.
    /// - Each condition of the track (dry, wet, snow) has records of its own (ADR-0042; the owner, 2026-12-22). A condition
    ///   with no record yet is compared with the one from before the conditions, and a lap whose condition is not known with
    ///   the fastest of all; those rows are marked (<see cref="RecordFall.unsure"/>).
    /// - The length rule is the delta's too (LapTracker.Beats): within 3% of the holder's length it is a record only when
    ///   faster; more than 3% longer it replaces the holder silently (the holder was an abandoned run); more than 3%
    ///   shorter it is ignored (an unfinished sprint never counts).
    /// - The first lap of a car (in its class) on a route only sets the base: no record to break. The class and any-car
    ///   records still fall on it when a holder exists (the agent's suggestion).
    /// - The laps of one event (the same car and route, each lap starting within <see cref="EventGapSeconds"/> of the
    ///   last one's end, as in Rivals) share one row: the last time, and per kind the time before the event.
    /// </remarks>
    public sealed class RecordBook
    {
        /// <summary>Two laps are as long within this share (the delta's 3%).</summary>
        public const float SameLength = 0.03f;
        /// <summary>A lap starting within this of the last lap's end, same car and route, is in the same event (s).</summary>
        public const double EventGapSeconds = 30;
        /// <summary>A lap with a hit this big or bigger never counts (the times box's default sensitivity).</summary>
        public const Hud.HitSize HitLevel = Hud.HitSize.Medium;

        private readonly RecordsFile _file;
        private readonly List<RecordRoute> _routes;
        private readonly List<RecordBest> _bests;
        private readonly List<RecordRow> _rows;
        /// <summary>The events going on, by route, car and class: when the last lap ended and the row they share (memory only).</summary>
        private readonly Dictionary<(int route, int car, int carClass), EventState> _events = new Dictionary<(int, int, int), EventState>();
        /// <summary>What the last lap changed, so a rewind across the line can take it back.</summary>
        private Undo? _undo;

        public RecordBook(RecordsFile? file = null)
        {
            _file = file ?? new RecordsFile();
            _routes = _file.routes ??= new List<RecordRoute>();
            _bests = _file.bests ??= new List<RecordBest>();
            _rows = _file.rows ??= new List<RecordRow>();
        }

        /// <summary>The state, as records.json keeps it.</summary>
        public RecordsFile File => _file;

        /// <summary>The records that fell, newest first.</summary>
        public IReadOnlyList<RecordRow> Rows => _rows;

        public IReadOnlyList<RecordRoute> Routes => _routes;

        /// <summary>The newest lap read ("" = none), a lap taken back by a rewind included.</summary>
        public string LastAt => _file.lastAt;

        /// <summary>
        /// Whether a stored lap that finished at <paramref name="recordedAt"/> is still to be read: only laps after
        /// <see cref="LastAt"/> are. A lap a rewind took back keeps <see cref="LastAt"/> where it moved it, so its file,
        /// written before the rewind, is not read again at the next start (where nothing would undo it any more).
        /// </summary>
        public bool Unread(string recordedAt) => string.CompareOrdinal(recordedAt, _file.lastAt) > 0;

        /// <summary>The records the last lap taken in broke, the highest first (empty when none): for the counts and, later, the celebration.</summary>
        public IReadOnlyList<RecordFall> LastFalls { get; private set; } = new RecordFall[0];

        public RecordRoute? Route(int id) => _routes.Find(r => r.id == id);

        /// <summary>
        /// Takes one lap or run in: the row it made or joined when it broke a record, else null (its route, bases and
        /// event are kept all the same).
        /// </summary>
        public RecordRow? Add(LapFacts lap)
        {
            LastFalls = new RecordFall[0];
            if (lap.Car == SyntheticDrive.DemoCar || lap.Line.Count < 2 || !(lap.Time > 0f)) return null;
            var undo = new Undo(lap);
            if (string.CompareOrdinal(lap.At, _file.lastAt) > 0) _file.lastAt = lap.At;

            var route = Find(lap);
            if (route == null)
            {
                route = new RecordRoute { id = NextId(), isLap = lap.IsLap, distance = lap.Distance, metres = lap.Metres, line = Copy(lap.Line) };
                _routes.Add(route);
                undo.NewRoute = route;
            }
            else if (lap.Distance > route.distance * (1f + SameLength))
            {
                // The route's line was a run that stopped short: the longer one is its shape.
                undo.Route = route;
                undo.RouteBefore = (route.distance, route.metres, route.line, route.game, route.named);
                route.distance = lap.Distance;
                route.metres = lap.Metres;
                route.line = Copy(lap.Line);
                route.game = "";
                route.named = "";
            }

            // The event: a lap that starts right after the last one of the same car on the same route.
            var key = (route.id, lap.Car, lap.CarClass);
            _events.TryGetValue(key, out var before);
            undo.EventKey = key;
            undo.EventBefore = before;
            var end = LapFacts.Seconds(lap.At);
            var sameEvent = before != null && end.HasValue && before.End.HasValue && Math.Abs(end.Value - lap.Time - before.End.Value) <= EventGapSeconds;
            var state = new EventState { End = end, Row = sameEvent ? before!.Row : null };
            _events[key] = state;
            _undo = undo;

            if (lap.Rewound == true || Hud.HitJudge.Flags(lap.Hit, HitLevel)) return null;

            var falls = new List<RecordFall>();
            var surface = lap.Track == null ? null : lap.Track.Surface.ToString();
            foreach (var kind in RecordKinds.Ranked)
            {
                var best = FindBest(route.id, kind, lap, surface, any: false);
                var rival = surface == null ? FindBest(route.id, kind, lap, null, any: true) : best ?? FindBest(route.id, kind, lap, null, any: false);
                var fresh = new RecordBest
                {
                    route = route.id, kind = RecordKinds.Name(kind), car = lap.Car, carClass = lap.CarClass,
                    time = lap.Time, distance = lap.Distance, at = lap.At, surface = surface,
                };
                if (rival == null)
                {
                    // The first of its kind here: the base, nothing broken.
                    _bests.Add(fresh);
                    undo.Bests.Add((fresh, null));
                    continue;
                }
                // Too short: an unfinished run, neither a record nor a base.
                var sameLength = Math.Abs(lap.Distance - rival.distance) <= rival.distance * SameLength;
                if (!sameLength && lap.Distance < rival.distance) continue;
                if (sameLength && lap.Time < rival.time)
                    falls.Add(new RecordFall
                    {
                        kind = fresh.kind, previous = rival.time, previousAt = rival.at, previousCar = rival.car, previousClass = rival.carClass,
                        unsure = !ReferenceEquals(rival, best) || surface == null,
                    });
                if (best == null)
                {
                    // The first of its condition here: its base, whatever the one it was compared with.
                    _bests.Add(fresh);
                    undo.Bests.Add((fresh, null));
                }
                else if (Math.Abs(lap.Distance - best.distance) <= best.distance * SameLength ? lap.Time < best.time : lap.Distance > best.distance)
                {
                    // Faster, or the holder stopped short (an abandoned run): this one holds it now.
                    undo.Bests.Add((best, best.Copy()));
                    best.Take(fresh);
                }
            }
            if (falls.Count == 0) return null;
            LastFalls = falls.ConvertAll(f => f.Copy());

            RecordRow row;
            var shared = state.Row;
            var index = shared == null ? -1 : _rows.IndexOf(shared);
            if (shared != null && index >= 0)
            {
                // The same event: one row, the latest time, and per kind the time from before the event.
                row = shared;
                undo.Merged = row;
                undo.MergedBefore = row.Copy();
                undo.MergedIndex = index;
                foreach (var fall in falls)
                    if (!row.kinds!.Exists(k => k.kind == fall.kind)) row.kinds.Add(fall);
                row.kinds!.Sort((a, b) => RecordKinds.Rank(a.kind).CompareTo(RecordKinds.Rank(b.kind)));
                row.at = lap.At;
                row.time = lap.Time;
                row.file = lap.File;
                row.laps++;
                row.unknownRewind |= lap.Rewound == null;
                Say(row, lap);
                _rows.RemoveAt(index);
                _rows.Insert(0, row);
            }
            else
            {
                row = new RecordRow
                {
                    at = lap.At, route = route.id, car = lap.Car, carClass = lap.CarClass, time = lap.Time, file = lap.File,
                    laps = 1, unknownRewind = lap.Rewound == null, kinds = falls,
                };
                Say(row, lap);
                _rows.Insert(0, row);
                undo.Added = row;
            }
            state.Row = row;
            return row;
        }

        /// <summary>
        /// A rewind across the line took this lap back (LapTracker.LapTakenBack): when it is the last lap taken in, all it
        /// changed is undone, but <see cref="LastAt"/>, so the lap's file is never read again as new (see
        /// <see cref="Unread"/>). True when it was.
        /// </summary>
        public bool TakeBack(LapFacts lap)
        {
            var undo = _undo;
            if (undo == null || undo.At != lap.At || undo.Car != lap.Car || undo.Time != lap.Time) return false;
            _undo = null;
            if (undo.Added != null) _rows.Remove(undo.Added);
            if (undo.Merged != null && undo.MergedBefore != null)
            {
                undo.Merged.Take(undo.MergedBefore);
                _rows.Remove(undo.Merged);
                _rows.Insert(Math.Min(undo.MergedIndex, _rows.Count), undo.Merged);
            }
            for (var i = undo.Bests.Count - 1; i >= 0; i--)
            {
                var (best, was) = undo.Bests[i];
                if (was == null) _bests.Remove(best);
                else best.Take(was);
            }
            if (undo.EventBefore == null) _events.Remove(undo.EventKey);
            else _events[undo.EventKey] = undo.EventBefore;
            if (undo.Route != null)
            {
                var (distance, metres, line, game, named) = undo.RouteBefore;
                undo.Route.distance = distance;
                undo.Route.metres = metres;
                undo.Route.line = line;
                undo.Route.game = game;
                undo.Route.named = named;
            }
            if (undo.NewRoute != null) _routes.Remove(undo.NewRoute);
            return true;
        }

        /// <summary>The route of this lap among those known (the delta's rule), or null.</summary>
        public RecordRoute? Find(LapFacts lap)
        {
            foreach (var r in _routes)
                if (r.isLap == lap.IsLap && r.line != null && r.line.Count >= 2 && SameRoute(r.line, lap.Line)) return r;
            return null;
        }

        /// <summary>Same start, and the same path at a quarter, half and three quarters of the shorter line.</summary>
        public static bool SameRoute(List<float[]> a, List<float[]> b)
        {
            if (a.Count < 2 || b.Count < 2) return false;
            if (!Near(a[0][1], a[0][2], b[0][1], b[0][2], LapTracker.StartMatch)) return false;
            var length = Math.Min(a[a.Count - 1][0], b[b.Count - 1][0]);
            for (var k = 1; k <= 3; k++)
            {
                var d = length * k / 4f;
                LapFacts.PositionAt(a, d, out var ax, out var az);
                LapFacts.PositionAt(b, d, out var bx, out var bz);
                if (!Near(ax, az, bx, bz, LapTracker.PathMatch)) return false;
            }
            return true;
        }

        private static void Say(RecordRow row, LapFacts lap)
        {
            row.season = lap.Track?.Season?.ToString();
            row.weather = lap.Track?.Weather?.ToString();
            row.surface = lap.Track?.Surface.ToString();
            row.tune = lap.Tune;
            row.tuneGuess = lap.TuneGuess;
        }

        /// <summary>The holder of a kind in one condition (null = not known), or with <paramref name="any"/> the fastest of the longest whatever the condition.</summary>
        private RecordBest? FindBest(int route, RecordKind kind, LapFacts lap, string? surface, bool any)
        {
            RecordBest? found = null;
            var name = RecordKinds.Name(kind);
            foreach (var b in _bests)
            {
                if (b.route != route || b.kind != name) continue;
                if (kind == RecordKind.Car && (b.car != lap.Car || b.carClass != lap.CarClass)) continue;
                if (kind == RecordKind.Class && b.carClass != lap.CarClass) continue;
                if (!any)
                {
                    if (b.surface == surface) return b;
                    continue;
                }
                var longer = found != null && b.distance > found.distance * (1f + SameLength);
                var shorter = found != null && b.distance < found.distance * (1f - SameLength);
                if (found == null || longer || (!shorter && b.time < found.time)) found = b;
            }
            return found;
        }

        private int NextId()
        {
            var id = 0;
            foreach (var r in _routes) id = Math.Max(id, r.id);
            return id + 1;
        }

        private static List<float[]> Copy(List<float[]> line)
        {
            var copy = new List<float[]>(line.Count);
            foreach (var p in line) copy.Add((float[])p.Clone());
            return copy;
        }

        private static bool Near(float ax, float az, float bx, float bz, float max)
        {
            var dx = ax - bx;
            var dz = az - bz;
            return dx * dx + dz * dz <= max * max;
        }

        private sealed class EventState
        {
            public double? End;
            public RecordRow? Row;
        }

        private sealed class Undo
        {
            public Undo(LapFacts lap)
            {
                At = lap.At;
                Car = lap.Car;
                Time = lap.Time;
            }

            public readonly string At;
            public readonly int Car;
            public readonly float Time;
            public RecordRoute? NewRoute;
            public RecordRoute? Route;
            public (float distance, float metres, List<float[]>? line, string game, string named) RouteBefore;
            public (int, int, int) EventKey;
            public EventState? EventBefore;
            /// <summary>Each best changed: the object in the list and its values before (null = it was added).</summary>
            public readonly List<(RecordBest best, RecordBest? was)> Bests = new List<(RecordBest, RecordBest?)>();
            public RecordRow? Added;
            public RecordRow? Merged;
            public RecordRow? MergedBefore;
            public int MergedIndex;
        }
    }
}
