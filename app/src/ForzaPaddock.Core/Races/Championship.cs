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
        public RaceState State;

        public bool IsCircuit => Laps.HasValue || (Route?.IsCircuit ?? false);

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
        /// <summary>When the last championship screen was read.</summary>
        public DateTime SeenAt;

        public RaceSlot? Now => Slots.FirstOrDefault(s => s.State == RaceState.Now);
    }

    /// <summary>
    /// The championship the player is in (ADR-0030, items 2 and 4), from the screens the app reads and
    /// from the Data Out: the sign-up starts it, the screen before each start says which race is on,
    /// and a race driven to its end makes the next one "now". It ends after the last race, after
    /// driving in free roam, or without a screen or a race for a while. Safe to use from several threads.
    /// </summary>
    public sealed class ChampionshipTracker
    {
        /// <summary>No screen of the championship and no race for this long: it is over.</summary>
        public static readonly TimeSpan Forgotten = TimeSpan.FromMinutes(10);
        /// <summary>After the last race the box still shows this long (the podium, the menus).</summary>
        public static readonly TimeSpan OverShows = TimeSpan.FromMinutes(3);
        /// <summary>Driving in free roam this long ends the championship.</summary>
        public static readonly TimeSpan FreeRoamEnds = TimeSpan.FromSeconds(90);
        /// <summary>A race whose clock stops after most of a lap's worth of driving and stays stopped this long is over.</summary>
        public static readonly TimeSpan StoppedEnds = TimeSpan.FromSeconds(20);
        /// <summary>Most of a lap or a whole sprint, in the game's distance units (<see cref="LapTracker.RouteDone"/>).</summary>
        public const float StoppedAfter = LapTracker.RouteDone * 0.8f;
        /// <summary>The distance going back this much (units) is a new race.</summary>
        public const float NewRace = 1000f;
        /// <summary>Free roam: moving faster than this (km/h) without a lap clock.</summary>
        public const float FreeRoamKmh = 10f;

        private readonly object _lock = new object();
        private List<RaceSlot>? _slots;
        private string? _class;
        private bool _atSignUp;
        private bool _over;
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
                if (screen.Kind == RaceScreenKind.SignUp) SeenSignUp(screen, now);
                else SeenLobby(screen, now);
                if (screen.Class != null) _class = screen.Class;
                _afterFinish = false;
                _seenAt = now;
                _roamingSince = DateTime.MinValue;
            }
        }

        private void SeenSignUp(RaceScreen screen, DateTime now)
        {
            var joined = screen.Number >= 1 && screen.Number <= screen.Rows.Count ? screen.Number : 1;
            if (_slots != null && !_over && Same(_slots, screen.Rows))
            {
                // The same sign-up read again: what was missing comes in, the states stay.
                for (var i = 0; i < _slots.Count; i++) Fill(_slots[i], screen.Rows[i]);
                if (!_racing) _atSignUp = true;
                return;
            }
            _slots = screen.Rows
                .Select((row, i) => new RaceSlot
                {
                    Number = i + 1,
                    Route = row.Route,
                    Km = row.Km,
                    Laps = row.Laps,
                    State = i + 1 < joined ? RaceState.Missed : i + 1 == joined ? RaceState.Now : RaceState.Later,
                })
                .ToList();
            _class = null;
            _atSignUp = true;
            _over = false;
            _racing = false;
        }

        private void SeenLobby(RaceScreen screen, DateTime now)
        {
            var row = screen.Rows.FirstOrDefault() ?? new RaceRow();
            var n = screen.Number;
            var fits = _slots != null && !_over && screen.Total == _slots.Count && n >= 1 && n <= _slots.Count
                && (row.Route == null || _slots[n - 1].Route == null || _slots[n - 1].Route!.id == row.Route.id);
            if (!fits)
            {
                // A championship seen first here (the sign-up was missed): only this race is known.
                var total = Math.Max(screen.Total, n);
                _slots = Enumerable.Range(1, total)
                    .Select(i => new RaceSlot { Number = i, State = i < n ? RaceState.Done : i == n ? RaceState.Now : RaceState.Later })
                    .ToList();
                _class = null;
                _over = false;
            }
            foreach (var slot in _slots!)
            {
                if (slot.Number < n && slot.State != RaceState.Missed) slot.State = RaceState.Done;
                else if (slot.Number == n) slot.State = RaceState.Now;
                else if (slot.Number > n && slot.State == RaceState.Now) slot.State = RaceState.Later;
            }
            if (n >= 1) Fill(_slots![n - 1], row);
            _atSignUp = false;
            _racing = false;
        }

        /// <summary>The same championship: as many races, and no route that differs.</summary>
        private static bool Same(List<RaceSlot> slots, List<RaceRow> rows) =>
            slots.Count == rows.Count && slots.Zip(rows, (s, r) => s.Route == null || r.Route == null || s.Route.id == r.Route.id).All(x => x);

        private static void Fill(RaceSlot slot, RaceRow row)
        {
            slot.Route ??= row.Route;
            slot.Laps ??= row.Laps;
            slot.Km ??= row.Km;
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
                    if (_afterFinish)
                    {
                        if (p.DistanceTraveled >= _maxDistance - NewRace) return;
                        _afterFinish = false;
                    }
                    _stoppedAt = DateTime.MinValue;
                    if (!_racing || p.DistanceTraveled < _maxDistance - NewRace)
                    {
                        _racing = true;
                        _startDistance = _maxDistance = p.DistanceTraveled;
                    }
                    _maxDistance = Math.Max(_maxDistance, p.DistanceTraveled);
                    _atSignUp = false;
                    _seenAt = now;
                    var slot = _slots.FirstOrDefault(s => s.State == RaceState.Now);
                    // The game counts about 5,950 of its distance units for every lap or whole sprint.
                    var laps = slot == null ? (int?)null : slot.Laps ?? (slot.IsCircuit ? (int?)null : 1);
                    if (laps.HasValue && _maxDistance - _startDistance >= laps.Value * LapTracker.RouteDone) Finish(now);
                    return;
                }
                _afterFinish = false;
                if (_racing)
                {
                    // The clock stopped: after a lap's worth of driving and a while without it, the race is over.
                    if (_stoppedAt == DateTime.MinValue) _stoppedAt = now;
                    else if (now - _stoppedAt >= StoppedEnds)
                    {
                        if (_maxDistance - _startDistance >= StoppedAfter) Finish(now);
                        else _racing = false;
                    }
                }
                if (p.HasCar && !p.InTimedEvent && p.SpeedKmh > FreeRoamKmh)
                {
                    if (_roamingSince == DateTime.MinValue) _roamingSince = now;
                    else if (now - _roamingSince >= FreeRoamEnds) End();
                }
            }
        }

        private void Finish(DateTime now)
        {
            _racing = false;
            _afterFinish = true;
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
            }
            _seenAt = now;
        }

        private void End()
        {
            _slots = null;
            _class = null;
            _atSignUp = _over = _racing = _afterFinish = false;
            _roamingSince = DateTime.MinValue;
        }

        /// <summary>The championship now, or null when there is none.</summary>
        public ChampionshipView? View(DateTime now)
        {
            lock (_lock)
            {
                if (_slots == null) return null;
                if ((_over && now - _overAt >= OverShows) || (!_racing && now - _seenAt >= Forgotten))
                {
                    End();
                    return null;
                }
                return new ChampionshipView
                {
                    Slots = _slots.Select(s => s.Copy()).ToList(),
                    AtSignUp = _atSignUp,
                    Over = _over,
                    Class = _class,
                    SeenAt = _seenAt,
                };
            }
        }

        /// <summary>Forgets the championship (the player can clear the box).</summary>
        public void Clear()
        {
            lock (_lock) End();
        }
    }
}
