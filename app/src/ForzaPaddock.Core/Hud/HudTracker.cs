using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Hud
{
    /// <summary>
    /// Follows what the game's own HUD shows in an event (laps, times, position) and the heading, from
    /// the Data Out, for the boxes that stand in for it. Fed every packet after the
    /// <see cref="LapTracker"/> (<see cref="TelemetrySession.Update"/>); read in
    /// <see cref="TelemetrySession.Snapshot"/>. Not thread-safe: the session's lock covers it.
    /// </summary>
    /// <remarks>
    /// How FH6 fills the race fields, from the owner's Data Out recordings of 2026-11-27 and 2026-12-03
    /// (diagnostics 20261127-143336, -152813 and 20261203-171156; checked again 2026-12-10):
    /// - At the go the car stands on the grid behind the start line: DistanceTraveled is negative
    ///   (−23 to −218), LapNumber is 0, and the lap clock and the race clock both start near 0.
    /// - On a circuit (and in Rivals) the lap clock starts again when DistanceTraveled crosses 0 at the
    ///   line (−1.34 → 0.52, −0.23 → 0.95, −0.14 → 0.15, …, 2–3.4 s after the go) while the race clock
    ///   goes on and LapNumber stays 0. LapNumber goes up only at the next line (D ≈ 5,950), with one
    ///   packet without the lap clock. The game's counter reads "0/3" on the grid and "1/3" from the line
    ///   (its HUD in the owner's video of 2026-12-05), so the lap shown is 0 while LapNumber is 0 and
    ///   DistanceTraveled is negative, then LapNumber + 1.
    /// - In a sprint the lap clock equals the race clock all the way and LapNumber stays 0. So a lap clock
    ///   behind the race clock with LapNumber 0 already tells a circuit, from the first line on, and a lap
    ///   clock still equal to it past the line tells a sprint (never met on a circuit, 2026-12-10).
    /// - At each line one packet has the car but no lap clock (the packets with it either side were
    ///   23–201 ms apart): the reading before it is held over it, so the boxes do not blink.
    /// - DistanceTraveled goes on across the laps: LapNumber went up every 5,951–5,955 units on every
    ///   recorded circuit, the first time at about 5,952 (lap 1 starts at 0, the line).
    /// - The race clock goes back only on a rewind (to where the rewind went) or a restart and the next
    ///   event (to about 0.01 s).
    /// - A pause through the menus mid-race (race clock 0 for a few seconds, then going on) ends the lap
    ///   tracker's event and stores the part driven as a short run; for the HUD it is the same race.
    /// Replaying those recordings through the session gave the lap counter, the progress and the
    /// positions the game showed and the rewinds flagged (2026-12-10).
    /// </remarks>
    public sealed class HudTracker
    {
        /// <summary>DistanceTraveled of a lap or a whole sprint on any route (about 5,950; see <see cref="LapTracker.RouteDone"/>).</summary>
        public const float GameLapUnits = 5950f;
        /// <summary>A change of position shows this long (ms).</summary>
        public const long ChangeHoldMs = 4000;
        /// <summary>The lap clock this far behind the race clock (s) with LapNumber 0: it started again at the line, so a circuit.</summary>
        public const float ClockSplit = 0.5f;
        /// <summary>
        /// The lap clock this close to the race clock (s) with LapNumber 0, more than <see cref="MinLapUnits"/>
        /// past the line: it did not start again there, so a sprint.
        /// </summary>
        public const float SameClock = 0.05f;
        /// <summary>Two lines closer than this (DistanceTraveled) are not a lap (packets lost, a rewind across the line).</summary>
        public const float MinLapUnits = 100f;
        /// <summary>
        /// A packet with the car but no lap clock this soon (ms) after the last one with it shows the last
        /// reading again (<see cref="Read"/>): the packet at each line, so the boxes do not blink there.
        /// </summary>
        public const long HoldMs = 300;

        private sealed class FinishedLap
        {
            public int Number;
            public float Time;
            public bool Rewound;
            public HitSize Hit;
        }

        /// <summary>The laps finished in this event, in order (a rewind across the line takes the last back).</summary>
        private readonly List<FinishedLap> _laps = new List<FinishedLap>();
        /// <summary>DistanceTraveled where each lap of this event began (LapNumber went up); lap 0 begins at 0, the line.</summary>
        private readonly Dictionary<int, float> _anchors = new Dictionary<int, float>();
        /// <summary>DistanceTraveled of a lap of this event, from two lines seen in it; null before.</summary>
        private float? _lapUnits;
        private bool _hasEvent;
        /// <summary>The event was joined after its first line (the app started during it): laps before were not seen.</summary>
        private bool _partial;
        private string _carKey = "";
        /// <summary>The last packet in an event: its race clock, lap clock and lap number.</summary>
        private float _raceTime, _lapClock;
        private int _lapNumber;
        /// <summary>A rewind seen by the race clock during this lap.</summary>
        private bool _rewound;
        /// <summary>
        /// The biggest hit of this lap (the lap tracker's, kept here too: a pause through the menus ends the tracker's
        /// event, not the HUD's race).
        /// </summary>
        private HitSize _hit;
        private HudTarget _targetKind = HudTarget.CarBest;
        private float? _target;
        private int _position, _positionChange;
        private long _positionAt = long.MinValue / 2;

        /// <summary>Counts the events begun, so a reading is never held into the next one.</summary>
        private int _event;
        /// <summary>When the last packet with the lap clock came (ms).</summary>
        private long _inEventAt = long.MinValue / 2;
        /// <summary>The last reading with the lap clock (a copy of its own) and the event it belongs to.</summary>
        private HudReading? _held;
        private int _heldEvent;

        /// <param name="state">The <see cref="LapTracker"/>'s state after this packet.</param>
        /// <param name="target">Which reference the "Target" row follows.</param>
        public void Update(Packet p, DeltaState state, long nowMs, HudTarget target = HudTarget.CarBest)
        {
            // Pause, menus, a rewind, the line's packet without the lap clock, free roam: the event's laps
            // are kept.
            if (!p.HasCar || !state.InEvent) return;

            var carKey = LapTracker.CarKeyOf(p);
            var raceTime = p.CurrentRaceTime;
            var back = _hasEvent && raceTime < _raceTime - 0.05f;
            // Every event starts with the race clock near 0, a restart too; a rewind takes it back less far.
            if (!_hasEvent || carKey != _carKey || (back && raceTime < LapTracker.RestartClock))
            {
                Begin(carKey, p);
            }
            else
            {
                Laps(p, state, back);
                Places(p, nowMs, back);
            }
            if (state.LapHit > _hit) _hit = state.LapHit;
            _raceTime = raceTime;
            _lapClock = p.CurrentLap;
            _lapNumber = p.LapNumber;
            _inEventAt = nowMs;

            if (target != _targetKind)
            {
                _targetKind = target;
                _target = null;
            }
            // The target stays while the car is off the reference's path a moment.
            var gap = GapOf(state, target);
            if (gap != null) _target = gap.Time;
        }

        /// <summary>
        /// The reading now. <paramref name="last"/> and <paramref name="fresh"/> are the session's last
        /// packet and whether it is recent; <paramref name="state"/> is the delta state the frame shows.
        /// A packet with the car but no lap clock within <see cref="HoldMs"/> of the last one with it gives
        /// the last reading again (<see cref="Held"/>).
        /// </summary>
        /// <param name="race">What the championship says about this race, or null.</param>
        public HudReading Read(Packet? last, bool fresh, DeltaState state, long nowMs, HudRace? race = null)
        {
            var r = new HudReading();
            if (!fresh || last == null || !last.HasCar) return r;
            r.HasHeading = true;
            r.Heading = Degrees(last.Yaw);
            if (!state.InEvent) return Held(last, nowMs) ?? r;

            var p = last;
            var lapNumber = state.LapNumber;
            r.InEvent = true;
            r.RaceTime = p.CurrentRaceTime;
            r.LapTime = state.LapTime;
            r.Lap = lapNumber == 0 && p.DistanceTraveled < 0f ? 0 : lapNumber + 1;

            // The kind: the championship's word, then what the game shows of laps and its two clocks, then a
            // whole stored lap or run of this route.
            var circuit = race?.Circuit;
            var total = race?.TotalLaps;
            if (lapNumber > 0 || p.CurrentRaceTime - p.CurrentLap > ClockSplit)
            {
                // Only circuits count laps and start the lap clock again at the line: a championship that
                // says "sprint" speaks of another race.
                if (circuit == false) total = null;
                circuit = true;
            }
            else if (lapNumber == 0 && p.CurrentLap > 0f && p.DistanceTraveled > MinLapUnits
                     && Math.Abs(p.CurrentRaceTime - p.CurrentLap) < SameClock && race?.LapUnits == null)
            {
                // Past the line and the lap clock is still the race clock: a sprint. A circuit starts its lap
                // clock again at the line (1.9–3.4 s behind the race clock past it on every recorded
                // circuit), so a championship that says "circuit" speaks of another race (its next one, a
                // restart of a sprint, a stray number read as laps); and a sprint with neither the
                // championship nor a stored run is known from here on. Replaying the owner's four
                // recordings, no circuit ever met this (2026-12-10). The demo's made-up circuit
                // (race.LapUnits) has no grid behind the line, so its clocks run together on its first lap:
                // never for it.
                circuit = false;
                total = null;
            }
            var route = state.WholeRoute;
            if (circuit == null) circuit = total.HasValue ? true : route?.IsLap;
            if (circuit == false || (total.HasValue && r.Lap > total.Value)) total = null;
            r.Circuit = circuit;
            r.TotalLaps = total;

            var sprint = circuit == false;
            var units = Units(state, race, sprint);
            // DistanceTraveled is 0 at the start line (negative on the grid) and goes on across the laps:
            // a lap counts from where it began, or else from its share of the laps before.
            var lapD = lapNumber == 0 ? p.DistanceTraveled
                : _anchors.TryGetValue(lapNumber, out var anchor) ? p.DistanceTraveled - anchor
                : p.DistanceTraveled - lapNumber * units;
            var progress = Clamp01(lapD / units);
            r.Progress = progress;
            if (sprint) r.RaceProgress = progress;
            else if (circuit == true && total.HasValue) r.RaceProgress = Clamp01((lapNumber + progress) / total.Value);
            r.RemainingMetres = Remaining(route, sprint, circuit == true ? total : null, lapNumber, progress, units, p.DistanceTraveled);

            if (circuit != false) Times(r, p);
            r.LapRewound = state.LapRewound || _rewound;
            r.LapHit = state.LapHit > _hit ? state.LapHit : _hit;
            r.Target = _target;
            r.Position = p.RacePosition;
            r.PositionChange = _positionChange;
            r.PositionChangedRecently = _positionChange != 0 && nowMs - _positionAt <= ChangeHoldMs;
            _held = r.Clone();
            _heldEvent = _event;
            return r;
        }

        /// <summary>
        /// The last reading with the lap clock again, over a packet with the car but none (the packet at
        /// each line), when it comes within <see cref="HoldMs"/> of the last packet with the lap clock: the
        /// boxes would blink as the lap changes. In the owner's recordings the packets with the lap clock
        /// either side of a line were 23–201 ms apart (2026-12-10). Its values stay as they were; only the
        /// heading follows the car. Never for another car, nor once the race clock went back (the menus
        /// mid-race send it as 0, a restart, the next event), nor into an event begun since. A "race off"
        /// without the car (Rivals at a line, a rewind) still hides every box, as before.
        /// </summary>
        private HudReading? Held(Packet p, long nowMs)
        {
            var held = _held;
            if (held == null || _heldEvent != _event || p.InTimedEvent) return null;
            if (nowMs < _inEventAt || nowMs - _inEventAt > HoldMs) return null;
            if (LapTracker.CarKeyOf(p) != _carKey || p.CurrentRaceTime < held.RaceTime - 0.05f) return null;
            var copy = held.Clone();
            copy.HasHeading = true;
            copy.Heading = Degrees(p.Yaw);
            return copy;
        }

        /// <summary>
        /// Metres to the finish along a whole stored lap or run of this route: in a sprint from the run's
        /// end back (a stored run starts on its own grid slot, behind the line), on a circuit the rest of
        /// this lap and the laps left. Null when no such path is known or the laps are not.
        /// </summary>
        private static float? Remaining(LapReference? route, bool sprint, int? total, int lapNumber, float progress, float units, float d)
        {
            if (route == null || route.Samples.Count < 2 || route.Distance <= 0f || route.IsLap == sprint) return null;
            if (!sprint && !total.HasValue) return null;
            var whole = route.MetresAt(route.Distance);
            if (whole <= 0f) return null;
            if (sprint)
            {
                var left = Math.Max(0f, units - Math.Max(0f, d));
                return Math.Max(0f, whole - route.MetresAt(Math.Max(0f, route.Distance - left)));
            }
            var thisLap = whole - route.MetresAt(progress * route.Distance);
            return Math.Max(0f, thisLap) + Math.Max(0, total!.Value - lapNumber - 1) * whole;
        }

        /// <summary>A new event (or a restart): its laps, target and places start again.</summary>
        private void Begin(string carKey, Packet p)
        {
            _event++;
            _hasEvent = true;
            _partial = p.LapNumber > 0;
            _carKey = carKey;
            _laps.Clear();
            _anchors.Clear();
            _lapUnits = null;
            _rewound = false;
            _hit = HitSize.None;
            _target = null;
            // The first position is the grid slot: never a change.
            _position = p.RacePosition;
            _positionChange = 0;
            _positionAt = long.MinValue / 2;
        }

        /// <summary>The laps finished, and the rewind and hit flags of the lap being driven.</summary>
        private void Laps(Packet p, DeltaState state, bool rewind)
        {
            if (p.LapNumber == _lapNumber + 1)
            {
                // The lap tracker's time (the game's LastLap, or its own clock), else the game's.
                var time = state.LastLapTime ?? (p.LastLap > 0f ? p.LastLap : (float?)null);
                if (time.HasValue && time.Value > 0f)
                {
                    var hit = state.LastHit > _hit ? state.LastHit : _hit;
                    _laps.Add(new FinishedLap { Number = _lapNumber, Time = time.Value, Rewound = state.LastRewound || _rewound, Hit = hit });
                }
                _rewound = false;
                _hit = HitSize.None;
                // Lap 0 begins at the line, where DistanceTraveled is 0; a later one where it was first seen.
                var began = _lapNumber == 0 ? 0f : _anchors.TryGetValue(_lapNumber, out var a) ? a : (float?)null;
                if (began.HasValue && p.DistanceTraveled - began.Value > MinLapUnits) _lapUnits = p.DistanceTraveled - began.Value;
                _anchors[p.LapNumber] = p.DistanceTraveled;
            }
            else if (p.LapNumber < _lapNumber)
            {
                // Rewound across the line: the lap went back to is not finished any more.
                _laps.RemoveAll(l => l.Number >= p.LapNumber);
                var later = new List<int>();
                foreach (var k in _anchors.Keys)
                    if (k > p.LapNumber) later.Add(k);
                foreach (var k in later) _anchors.Remove(k);
                _rewound = false;
                _hit = HitSize.None;
            }
            else if (p.LapNumber != _lapNumber)
            {
                // Laps skipped (packets lost): their times are not known.
                _rewound = false;
                _hit = HitSize.None;
            }
            else if (!rewind && p.CurrentLap < _lapClock - 0.5f)
            {
                // The line at a circuit's start: the lap clock starts again, the race clock goes on. What
                // happened on the grid stretch is not part of the lap.
                _rewound = false;
                _hit = HitSize.None;
            }
            if (rewind) _rewound = true;
        }

        /// <summary>A change of position; a rewind puts the places back as they were, which is not a change.</summary>
        private void Places(Packet p, long nowMs, bool rewind)
        {
            if (rewind)
            {
                _positionChange = 0;
                _positionAt = long.MinValue / 2;
                if (p.RacePosition > 0) _position = p.RacePosition;
                return;
            }
            if (p.RacePosition <= 0) return;
            if (_position > 0 && p.RacePosition != _position)
            {
                _positionChange = _position - p.RacePosition;
                _positionAt = nowMs;
            }
            _position = p.RacePosition;
        }

        private void Times(HudReading r, Packet p)
        {
            FinishedLap? last = null, best = null;
            foreach (var lap in _laps)
            {
                last = lap;
                if (best == null || lap.Time < best.Time) best = lap;
            }
            r.LastLap = last?.Time;
            r.LastRewound = last?.Rewound ?? false;
            r.LastHit = last?.Hit ?? HitSize.None;
            r.EventBest = best?.Time;
            r.EventBestRewound = best?.Rewound ?? false;
            r.EventBestHit = best?.Hit ?? HitSize.None;
            if (_partial)
            {
                // Joined midway (the app started during the race): the laps before come from the game's
                // own fields (its best of this event, and its last lap until one ends here).
                if (last == null && p.LastLap > 0f) r.LastLap = p.LastLap;
                if (p.BestLap > 0f && (best == null || p.BestLap < best.Time - 0.0005f))
                {
                    r.EventBest = p.BestLap;
                    r.EventBestRewound = false;
                    r.EventBestHit = HitSize.None;
                }
            }
            r.LastWasEventBest = r.LastLap.HasValue && r.EventBest.HasValue && r.LastLap.Value <= r.EventBest.Value + 0.0005f;
        }

        /// <summary>
        /// DistanceTraveled of a lap here: measured in this event between two lines, else the app's word
        /// (the demo counts metres), else a whole stored lap of this route, else the game's. A sprint's
        /// run is the game's (or the app's): a stored run counts from its own grid slot, up to 218 units
        /// behind the line, so its length is not the route's.
        /// </summary>
        private float Units(DeltaState state, HudRace? race, bool sprint)
        {
            if (sprint) return race?.LapUnits ?? GameLapUnits;
            if (_lapUnits.HasValue) return _lapUnits.Value;
            if (race?.LapUnits != null) return race.LapUnits.Value;
            var route = state.WholeRoute;
            return route != null && route.IsLap ? route.Distance : GameLapUnits;
        }

        private static RefGap? GapOf(DeltaState state, HudTarget target) => target switch
        {
            HudTarget.CarBest => state.CarBest,
            HudTarget.AnyCar => state.AnyCar,
            HudTarget.Session => state.Session,
            HudTarget.Imported => state.Imported,
            _ => null,
        };

        /// <summary>The game's yaw (radians, 0 = facing +Z, π/2 = facing +X) as degrees 0–360 clockwise.</summary>
        public static float Degrees(float yaw)
        {
            var degrees = (float)(yaw * 180.0 / Math.PI) % 360f;
            if (degrees < 0f) degrees += 360f;
            return degrees >= 360f ? 0f : degrees;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
