using System;
using System.Collections.Generic;
using System.Linq;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Races
{
    public enum RaceState
    {
        /// <summary>Still to come ("próxima").</summary>
        Later,
        /// <summary>The race being run, or the one about to start ("agora").</summary>
        Now,
        /// <summary>Finished ("feita").</summary>
        Done,
        /// <summary>Already running when the player joined ("não corrida").</summary>
        Missed,
    }

    /// <summary>One race of the championship, as the box shows it.</summary>
    public sealed class RaceSlot
    {
        /// <summary>From 1.</summary>
        public int Number;
        /// <summary>Null when the name was not read or matched no route.</summary>
        public RouteShape? Route;
        /// <summary>The whole race's length in km, when read.</summary>
        public double? Km;
        /// <summary>Null on a sprint or when not read.</summary>
        public int? Laps;
        /// <summary>The season, time of day and weather the sign-up said (2026-12-19); blank where not read.</summary>
        public RaceConditions Conditions;
        /// <summary>What the sign-up's last read said that differs from <see cref="Conditions"/> (<see cref="RaceConditions.Settle"/>).</summary>
        internal RaceConditions Waiting;
        public RaceState State;

        /// <summary>
        /// A known route says it; the laps decide only when the route is not known. The OCR can take a
        /// stray number on a sprint's line for its laps, and the box then closed the sprint's line into a
        /// loop (the owner, 2026-12-08).
        /// </summary>
        public bool IsCircuit => Route != null ? Route.IsCircuit : Laps.HasValue;

        /// <summary>The laps read, dropped on a route known to be a sprint.</summary>
        internal static int? LapsOf(RouteShape? route, int? laps) => route != null && !route.IsCircuit ? null : laps;

        internal RaceSlot Copy() => (RaceSlot)MemberwiseClone();
    }

    /// <summary>A moment of the championship: what the box draws.</summary>
    public sealed class ChampionshipView
    {
        public IReadOnlyList<RaceSlot> Slots = new RaceSlot[0];
        /// <summary>The sign-up (or the car choice after it) is on: the time to pick a car.</summary>
        public bool AtSignUp;
        /// <summary>The last race is done.</summary>
        public bool Over;
        /// <summary>The class letter read on a screen ("A"), or null.</summary>
        public string? Class;
        /// <summary>The class's PI, when the screen before a start said it with the class ("A 700"); null otherwise.</summary>
        public int? Pi;
        /// <summary>When the last championship screen was read.</summary>
        public DateTime SeenAt;

        public RaceSlot? Now => Slots.FirstOrDefault(s => s.State == RaceState.Now);
    }

    /// <summary>
    /// The championship the player is in (ADR-0030, items 2 and 4), from the screens the app reads and
    /// from the Data Out: the sign-up starts it, the screen before each start says which race is on,
    /// and a race driven to its end makes the next one "now". It ends after the last race, after
    /// driving in free roam, in the garage or on the tunes screen once it has started, or without a
    /// screen or a race for a while (sooner when no race was ever started: a championship called off
    /// for want of players, the owner, 2026-12-08). A screen never brings back a race already done
    /// nor a championship over: the screens after a race can read like the ones before it. The last
    /// sign-up read is kept apart, so a screen before a start that does not fit the championship (the
    /// sign-up read badly, too briefly, or forgotten) takes its routes from it when they agree
    /// (2026-12-09). Safe to use from several threads.
    /// </summary>
    public sealed class ChampionshipTracker
    {
        /// <summary>
        /// No screen of the championship and no race for this long: it is over (10 minutes until
        /// 2026-12-08; between two races there are only the results and the screen before the start).
        /// </summary>
        public static readonly TimeSpan Forgotten = TimeSpan.FromMinutes(5);
        /// <summary>After the last race the box still shows this long (the podium, the menus).</summary>
        public static readonly TimeSpan OverShows = TimeSpan.FromMinutes(3);
        /// <summary>
        /// A sign-up with no race started and no championship screen for this long is over: the game
        /// called it off, or the player left it (the owner, 2026-12-08: the box stayed after a
        /// championship ended for want of players).
        /// </summary>
        public static readonly TimeSpan SignUpForgotten = TimeSpan.FromMinutes(3);
        /// <summary>
        /// Driving in free roam this long ends the championship (90 s until 2026-12-08; the car rolls
        /// on after the finish for some seconds, and there is no free roam between the races).
        /// </summary>
        public static readonly TimeSpan FreeRoamEnds = TimeSpan.FromSeconds(30);
        /// <summary>A race whose clock stops after most of a lap's worth of driving and stays stopped this long is over.</summary>
        public static readonly TimeSpan StoppedEnds = TimeSpan.FromSeconds(20);
        /// <summary>Most of a lap or a whole sprint, in the game's distance units (<see cref="LapTracker.RouteDone"/>).</summary>
        public const float StoppedAfter = LapTracker.RouteDone * 0.8f;
        /// <summary>The distance going back this much (units) is a new race.</summary>
        public const float NewRace = 1000f;
        /// <summary>Free roam: moving faster than this (km/h) without a lap clock.</summary>
        public const float FreeRoamKmh = 10f;
        /// <summary>
        /// The last sign-up read is kept this long after it was last seen, apart from the championship,
        /// so the screen before a start can take the routes from it (2026-12-09: the owner saw only race
        /// 1's route after choosing a new car; the sign-up was read badly or too briefly).
        /// </summary>
        public static readonly TimeSpan SignUpKept = TimeSpan.FromMinutes(10);
        /// <summary>
        /// After a race ends by its distance, the clock off this long means the race is behind (one
        /// packet without the clock comes at every lap line, at race speed: it is no end).
        /// </summary>
        public static readonly TimeSpan AfterFinishClears = TimeSpan.FromSeconds(3);

        /// <summary>Each decision in one short line (routes, numbers, never a player's name), for the races log.</summary>
        public Action<string>? Log { get; set; }

        private readonly object _lock = new object();
        /// <summary>The last sign-up read, whatever became of it: its routes in order and the race joined.</summary>
        private List<RaceRow>? _signUp;
        private int _signUpJoined;
        private DateTime _signUpAt;
        private DateTime _clockOffSince = DateTime.MinValue;
        private List<RaceSlot>? _slots;
        private string? _class;
        private int? _pi;
        private bool _atSignUp;
        private bool _over;
        /// <summary>A screen before a start was read, or a race was driven: past the sign-up.</summary>
        private bool _started;
        private DateTime _seenAt, _overAt;
        // The race being driven, from the Data Out.
        private bool _racing;
        /// <summary>A race just ended by its distance: the rest of its packets do not start another.</summary>
        private bool _afterFinish;
        private float _startDistance, _maxDistance;
        private DateTime _stoppedAt = DateTime.MinValue;
        private DateTime _roamingSince = DateTime.MinValue;

        /// <summary>A championship screen was read.</summary>
        public void Seen(RaceScreen screen, DateTime now)
        {
            lock (_lock)
            {
                var taken = screen.Kind == RaceScreenKind.SignUp ? SeenSignUp(screen, now) : SeenLobby(screen, now);
                if (!taken) return;
                if (screen.Class != null)
                {
                    if (screen.Pi.HasValue || screen.Class != _class) _pi = screen.Pi;
                    _class = screen.Class;
                }
                _afterFinish = false;
                _seenAt = now;
                _roamingSince = DateTime.MinValue;
            }
        }

        /// <returns>False when the screen was left aside.</returns>
        private bool SeenSignUp(RaceScreen screen, DateTime now)
        {
            var joined = screen.Number >= 1 && screen.Number <= screen.Rows.Count ? screen.Number : 1;
            if (_slots != null && Agrees(_slots, screen.Rows))
            {
                // The same routes after the last race: the championship's own screens, not a new one.
                if (_over)
                {
                    Note("sign-up " + Describe(screen.Rows) + ": the finished championship's own, left aside");
                    return false;
                }
                // The same sign-up read again: what was missing comes in, the states stay.
                Remember(screen, joined, now);
                var before = Known(_slots);
                for (var i = 0; i < _slots.Count; i++) Reread(_slots[i], screen.Rows[i]);
                KeepConditions();
                if (Known(_slots) > before) Note("sign-up again: now " + Describe(_slots));
                if (!_racing) _atSignUp = true;
                return true;
            }
            if (_slots != null && screen.Header == null && Inside(_slots, screen.Rows) is int[] places)
            {
                // Fewer rows and no fraction: a piece of the sign-up already known, never a shorter one.
                if (_over) return false;
                Remember(screen, joined, now);
                for (var i = 0; i < places.Length; i++)
                    if (screen.Rows[i].Route != null) Reread(_slots[places[i]], screen.Rows[i]);
                KeepConditions();
                Note("sign-up read short " + Describe(screen.Rows) + ": kept " + Describe(_slots));
                if (!_racing) _atSignUp = true;
                return true;
            }
            // Only a sign-up taken is kept: a finished championship's own must not lend its routes to the next.
            Remember(screen, joined, now, anew: true);
            Note("sign-up " + screen.Number + "/" + screen.Total + (screen.Partial ? " (rows missing)" : "") + (screen.Header == null ? " (no fraction)" : "")
                 + ": new championship " + Describe(screen.Rows) + (_slots == null ? "" : ", in place of " + Describe(_slots) + (_over ? " (finished)" : "")));
            _slots = screen.Rows
                .Select((row, i) => new RaceSlot
                {
                    Number = i + 1,
                    Route = row.Route,
                    Km = row.Km,
                    Laps = RaceSlot.LapsOf(row.Route, row.Laps),
                    Conditions = row.Conditions,
                    State = i + 1 < joined ? RaceState.Missed : i + 1 == joined ? RaceState.Now : RaceState.Later,
                })
                .ToList();
            _class = null;
            _atSignUp = true;
            _over = false;
            _racing = false;
            _started = false;
            return true;
        }

        /// <returns>False when the screen was left aside.</returns>
        private bool SeenLobby(RaceScreen screen, DateTime now)
        {
            var row = screen.Rows.FirstOrDefault() ?? new RaceRow();
            var n = screen.Number;
            var what = "screen before race " + n + "/" + screen.Total + " " + Id(row.Route);
            var fits = _slots != null && screen.Total == _slots.Count && n >= 1 && n <= _slots.Count
                && (row.Route == null || _slots[n - 1].Route == null || _slots[n - 1].Route!.id == row.Route.id);
            // The results after a race read like the screen before it: a race done, or a championship
            // over, is not brought back (the owner, 2026-12-08: the box stayed after a championship).
            if (fits && (_over || _slots![n - 1].State == RaceState.Done)) return false;
            if (!fits)
            {
                // A championship seen first here: only this race is known, unless the sign-up read
                // before it agrees (below). A screen that names none of the app's routes is too little
                // to start one.
                if (row.Route == null) return false;
                Note(what + ": does not fit " + (_slots == null ? "(no championship)" : Describe(_slots) + (_over ? " (finished)" : "")) + ", new championship");
                var total = Math.Max(screen.Total, n);
                _slots = Enumerable.Range(1, total)
                    .Select(i => new RaceSlot { Number = i, State = i < n ? RaceState.Done : i == n ? RaceState.Now : RaceState.Later })
                    .ToList();
                _class = null;
                _over = false;
            }
            else if (_slots![n - 1].State != RaceState.Now) Note(what + ": race " + n + " now");
            foreach (var slot in _slots!)
            {
                if (slot.Number < n && slot.State != RaceState.Missed) slot.State = RaceState.Done;
                else if (slot.Number == n) slot.State = RaceState.Now;
                else if (slot.Number > n && slot.State == RaceState.Now) slot.State = RaceState.Later;
            }
            if (n >= 1) Fill(_slots![n - 1], row);
            FromSignUp(now);
            _atSignUp = false;
            _racing = false;
            _started = true;
            return true;
        }

        /// <summary>
        /// Keeps the sign-up just read: another read of the same one fills what it missed, a short read
        /// of it changes nothing, anything else takes its place.
        /// </summary>
        /// <param name="anew">
        /// It starts a championship. The same routes in other weather are then another one (the review of 2026-12-19): the
        /// conditions kept from the one before, called off a few minutes ago, go.
        /// </param>
        private void Remember(RaceScreen screen, int joined, DateTime now, bool anew = false)
        {
            var kept = _signUp != null && now - _signUpAt <= SignUpKept;
            var places = kept && screen.Header == null ? Inside(_signUp!, screen.Rows) : null;
            if (kept && Agrees(_signUp!, screen.Rows))
            {
                if (anew && Enumerable.Range(0, _signUp!.Count).Any(i => _signUp[i].Conditions.Differs(screen.Rows[i].Conditions)))
                    foreach (var row in _signUp) row.Conditions = default;
                for (var i = 0; i < _signUp!.Count; i++) Fill(_signUp[i], screen.Rows[i]);
                // A read with its fraction says the race joined; one without says 1 by default.
                if (screen.Header != null) _signUpJoined = joined;
            }
            else if (places != null)
            {
                for (var i = 0; i < places.Length; i++)
                    if (screen.Rows[i].Route != null) Fill(_signUp![places[i]], screen.Rows[i]);
            }
            else
            {
                _signUp = screen.Rows.Select(r => new RaceRow { Route = r.Route, Km = r.Km, Laps = r.Laps, Conditions = r.Conditions }).ToList();
                _signUpJoined = joined;
            }
            _signUpAt = now;
        }

        /// <summary>
        /// The routes the championship does not know yet, from the sign-up read before, when it is the
        /// same one: as many races, and a route in common at its place with none that differs.
        /// </summary>
        private void FromSignUp(DateTime now)
        {
            if (_slots == null || _signUp == null || now - _signUpAt > SignUpKept || !Agrees(_slots, _signUp)) return;
            var before = Known(_slots);
            for (var i = 0; i < _slots.Count; i++)
            {
                Fill(_slots[i], _signUp[i]);
                // The races before the one joined were never raced.
                if (i + 1 < _signUpJoined && _slots[i].State == RaceState.Done) _slots[i].State = RaceState.Missed;
            }
            if (Known(_slots) > before) Note("routes from the sign-up read " + (int)(now - _signUpAt).TotalSeconds + " s before: " + Describe(_slots));
        }

        /// <summary>
        /// The garage ("My Cars") or the tunes screen was read. Once a championship has started neither
        /// shows until it ends: it is over (the tunes screen since 2026-12-08: the owner went there after
        /// a championship and the box stayed). At the sign-up the player may still be choosing the car
        /// and its tune, so it stays.
        /// </summary>
        public void CarMenus(DateTime now)
        {
            lock (_lock)
            {
                if (_slots != null && _started && !_racing) End("garage or tunes screen after the start");
            }
        }

        /// <summary>
        /// The same championship: as many races, a route in common at its place, and none that differs.
        /// Until 2026-12-09 two lists with no route known at the same place counted as the same.
        /// </summary>
        private static bool Agrees(IReadOnlyList<RaceSlot> slots, IReadOnlyList<RaceRow> rows) =>
            Agrees(slots.Select(s => s.Route).ToList(), rows.Select(r => r.Route).ToList());

        private static bool Agrees(IReadOnlyList<RaceRow> mine, IReadOnlyList<RaceRow> rows) =>
            Agrees(mine.Select(s => s.Route).ToList(), rows.Select(r => r.Route).ToList());

        private static bool Agrees(List<RouteShape?> a, List<RouteShape?> b)
        {
            if (a.Count != b.Count) return false;
            var common = false;
            for (var i = 0; i < a.Count; i++)
            {
                if (a[i] == null || b[i] == null) continue;
                if (a[i]!.id != b[i]!.id) return false;
                common = true;
            }
            return common;
        }

        /// <summary>
        /// A shorter read with no fraction, as a piece of the longer list: where each of its rows goes,
        /// in the same order, or null. A route goes to the same route, or else to a place not known yet;
        /// at least one must be the same route.
        /// </summary>
        private static int[]? Inside(IReadOnlyList<RaceSlot> slots, IReadOnlyList<RaceRow> rows) =>
            Inside(slots.Select(s => s.Route).ToList(), rows.Select(r => r.Route).ToList());

        private static int[]? Inside(IReadOnlyList<RaceRow> mine, IReadOnlyList<RaceRow> rows) =>
            Inside(mine.Select(s => s.Route).ToList(), rows.Select(r => r.Route).ToList());

        private static int[]? Inside(List<RouteShape?> longer, List<RouteShape?> shorter)
        {
            if (shorter.Count >= longer.Count) return null;
            var places = new int[shorter.Count];
            var at = -1;
            var same = false;
            for (var i = 0; i < shorter.Count; i++)
            {
                var route = shorter[i];
                int found;
                if (route == null) found = at + 1;
                else
                {
                    found = longer.FindIndex(at + 1, r => r != null && r.id == route.id);
                    if (found >= 0) same = true;
                    else found = longer.FindIndex(at + 1, r => r == null);
                }
                // Room left for the rows still to place.
                if (found < 0 || found > longer.Count - (shorter.Count - i)) return null;
                places[i] = found;
                at = found;
            }
            return same ? places : null;
        }

        private static void Fill(RaceRow mine, RaceRow read)
        {
            mine.Route ??= read.Route;
            mine.Km ??= read.Km;
            mine.Laps ??= RaceSlot.LapsOf(mine.Route, read.Laps);
            mine.Conditions.Fill(read.Conditions);
        }

        private static int Known(IReadOnlyList<RaceSlot> slots) => slots.Count(s => s.Route != null);

        private static string Id(RouteShape? route) => route?.id ?? "?";

        /// <summary>"[ito-sprint, ?, hokubu-circuit]": route ids only.</summary>
        private static string Describe(IEnumerable<RaceRow> rows) => "[" + string.Join(", ", rows.Select(r => Id(r.Route))) + "]";

        private static string Describe(IEnumerable<RaceSlot> slots) =>
            "[" + string.Join(", ", slots.Select(s => Id(s.Route) + (s.State == RaceState.Done ? " done" : s.State == RaceState.Now ? " now" : s.State == RaceState.Missed ? " missed" : ""))) + "]";

        private void Note(string text) => Log?.Invoke(text);

        /// <summary>
        /// The sign-up on screen read again: as <see cref="Fill(RaceSlot, RaceRow)"/>, and its conditions settle. A row of a
        /// short read whose route is not known never comes here: which race it is, is a guess.
        /// </summary>
        private void Reread(RaceSlot slot, RaceRow row)
        {
            var before = slot.Conditions;
            slot.Conditions.Settle(row.Conditions, ref slot.Waiting);
            if (before.Differs(slot.Conditions)) Note("race " + slot.Number + " was " + before + ", two reads say " + slot.Conditions);
            Fill(slot, row);
        }

        /// <summary>The conditions settled on go to the sign-up kept apart, which lends them to a championship seen first at a start.</summary>
        private void KeepConditions()
        {
            if (_signUp == null || !Agrees(_slots!, _signUp)) return;
            for (var i = 0; i < _signUp.Count; i++) _signUp[i].Conditions = _slots![i].Conditions;
        }

        /// <summary>
        /// The last read of the sign-up says another season, time or weather than the box shows: read again soon, and the
        /// second read that says the same is taken.
        /// </summary>
        public bool Unsettled
        {
            get
            {
                lock (_lock) return _atSignUp && _slots != null && _slots.Any(s => s.Waiting.Any);
            }
        }

        private static void Fill(RaceSlot slot, RaceRow row)
        {
            slot.Route ??= row.Route;
            slot.Laps = RaceSlot.LapsOf(slot.Route, slot.Laps ?? row.Laps);
            slot.Km ??= row.Km;
            slot.Conditions.Fill(row.Conditions);
        }

        /// <summary>A packet of the Data Out: a race driven to its end, or free roam.</summary>
        public void Packet(Packet p, DateTime now)
        {
            lock (_lock)
            {
                if (_slots == null) return;
                if (p.InTimedEvent)
                {
                    _roamingSince = DateTime.MinValue;
                    _clockOffSince = DateTime.MinValue;
                    if (_afterFinish)
                    {
                        // Still the race just ended (or the rest of a circuit taken for a sprint): the
                        // player is racing, so the championship is not forgotten meanwhile.
                        if (p.DistanceTraveled >= _maxDistance - NewRace)
                        {
                            _seenAt = now;
                            return;
                        }
                        _afterFinish = false;
                    }
                    _stoppedAt = DateTime.MinValue;
                    var slot = _slots.FirstOrDefault(s => s.State == RaceState.Now);
                    if (!_racing || p.DistanceTraveled < _maxDistance - NewRace)
                    {
                        _racing = true;
                        _startDistance = _maxDistance = p.DistanceTraveled;
                        Note("race clock on: race " + (slot?.Number.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?") + " " + Id(slot?.Route));
                    }
                    _maxDistance = Math.Max(_maxDistance, p.DistanceTraveled);
                    _atSignUp = false;
                    _started = true;
                    _seenAt = now;
                    // The game counts about 5,950 of its distance units for every lap or whole sprint.
                    var laps = slot == null ? (int?)null : slot.Laps ?? (slot.IsCircuit ? (int?)null : 1);
                    if (laps.HasValue && _maxDistance - _startDistance >= laps.Value * LapTracker.RouteDone)
                        Finish(now, laps.Value + (slot!.Laps.HasValue ? " laps read" : slot.Route != null ? " (a sprint)" : " (route not known: taken as a sprint)"));
                    return;
                }
                // One packet without the clock comes at every lap line: only a while without it means
                // the race just ended is behind (until 2026-12-09 that packet let the rest of a circuit
                // whose laps were not known end the next races too).
                if (_afterFinish)
                {
                    if (_clockOffSince == DateTime.MinValue) _clockOffSince = now;
                    else if (now - _clockOffSince >= AfterFinishClears) _afterFinish = false;
                }
                if (_racing)
                {
                    // The clock stopped: after a lap's worth of driving and a while without it, the race is over.
                    if (_stoppedAt == DateTime.MinValue) _stoppedAt = now;
                    else if (now - _stoppedAt >= StoppedEnds)
                    {
                        if (_maxDistance - _startDistance >= StoppedAfter) Finish(now, "the clock stopped");
                        else
                        {
                            _racing = false;
                            Note("race clock off before a lap's worth: no race ended");
                        }
                    }
                }
                if (p.HasCar && !p.InTimedEvent && p.SpeedKmh > FreeRoamKmh)
                {
                    if (_roamingSince == DateTime.MinValue) _roamingSince = now;
                    else if (now - _roamingSince >= FreeRoamEnds) End("free roam");
                }
            }
        }

        private void Finish(DateTime now, string why)
        {
            _racing = false;
            _afterFinish = true;
            _clockOffSince = DateTime.MinValue;
            _stoppedAt = DateTime.MinValue;
            if (_slots == null) return;
            var current = _slots.FindIndex(s => s.State == RaceState.Now);
            if (current < 0) return;
            _slots[current].State = RaceState.Done;
            var next = _slots.FindIndex(current + 1, s => s.State == RaceState.Later);
            if (next >= 0) _slots[next].State = RaceState.Now;
            else
            {
                _over = true;
                _overAt = now;
                // Its sign-up is done with: the next championship's lobby must not take its routes.
                _signUp = null;
            }
            _seenAt = now;
            Note("race " + (current + 1) + " ended (" + why + ")" + (_over ? ": championship over" : "") + " " + Describe(_slots));
        }

        private void End(string why)
        {
            if (_slots != null) Note("championship forgotten: " + why);
            // A sign-up that started racing is done with, like one whose last race ended. One that never
            // started stays (left for free roam or a car choice that took long, then its first race).
            if (_started) _signUp = null;
            _slots = null;
            _class = null;
            _atSignUp = _over = _racing = _afterFinish = _started = false;
            _roamingSince = DateTime.MinValue;
        }

        /// <summary>The championship now, or null when there is none.</summary>
        public ChampionshipView? View(DateTime now)
        {
            lock (_lock)
            {
                if (_slots == null) return null;
                if ((_over && now - _overAt >= OverShows) || (!_racing && now - _seenAt >= (_started ? Forgotten : SignUpForgotten)))
                {
                    End(_over ? "shown long enough after the last race" : _started ? "nothing seen for " + Forgotten.TotalMinutes + " min" : "sign-up never started");
                    return null;
                }
                return new ChampionshipView
                {
                    Slots = _slots.Select(s => s.Copy()).ToList(),
                    AtSignUp = _atSignUp,
                    Over = _over,
                    Class = _class,
                    Pi = _class == null ? null : _pi,
                    SeenAt = _seenAt,
                };
            }
        }

        /// <summary>Forgets the championship (the player can clear the box).</summary>
        public void Clear()
        {
            lock (_lock)
            {
                End("cleared by the player");
                _signUp = null;
            }
        }
    }
}
