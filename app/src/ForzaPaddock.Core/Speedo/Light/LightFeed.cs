using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Delta;
using ForzaPaddock.Core.Hud;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Speedo.Light
{
    /// <summary>
    /// Turns the telemetry into what the light speedometers draw (<see cref="LightState"/>): the units, the place on the
    /// track, the ghost and the situation. One for all the speedometers; not thread-safe.
    /// </summary>
    public sealed class LightFeed
    {
        /// <summary>The track's outline has this many points at most, evenly spaced.</summary>
        public const int MostPoints = 260;
        /// <summary>Metres between two points of the path driven, and how many of them free roam shows (about 1.5 km).</summary>
        public const double TrailStep = 12;
        public const int TrailFree = 125, TrailMost = 420;

        private readonly LightContext _context = new LightContext();
        private readonly List<TrackPoint> _trail = new List<TrackPoint>();
        private TrackPoint[] _track = new TrackPoint[0];
        private object? _outlineOf;
        private TrackPoint[] _outline = new TrackPoint[0];
        private bool _outlineClosed;
        private double _outlineMetres, _prog;
        private bool _wasFree = true;
        private int _gears = 6;
        private (int car, int pi, float rpm) _car;
        private DeltaState? _held;
        private double _heldAt;
        private float _heldRace;

        public LightMode Mode => _context.Mode;

        /// <summary>
        /// The main delta's rule, the one the delta bar, the HUD strip and the delta cards share (sugestão do agente, 2026-12-21):
        /// the app sets it to theirs; null = <see cref="MainOf"/> with the reference given to <see cref="Read"/>.
        /// </summary>
        public Func<DeltaState, RefGap?>? Main { get; set; }

        /// <summary>The order the references stand in for the one asked while it has no lap on this route.</summary>
        public static readonly GhostRef[] Fallback = { GhostRef.Session, GhostRef.CarBest, GhostRef.AnyCar, GhostRef.Previous, GhostRef.Imported };

        /// <param name="f">The telemetry now.</param>
        /// <param name="r">The reading with the needle eased (the speedometer's animator).</param>
        /// <param name="time">Seconds on the speedometers' clock.</param>
        /// <param name="units">The player's units.</param>
        /// <param name="ghost">Which reference the ghost is; also the delta's, when <see cref="Main"/> is not set.</param>
        /// <param name="surface">The race's surface when its route is known.</param>
        public LightState Read(Frame f, SpeedoReading r, double time, LightUnits units, GhostRef ghost, RaceSurface surface = RaceSurface.Unknown)
        {
            var p = f.Packet;
            var s = f.Delta;
            // Another car, or another tune with another engine or class on the same one.
            if (p != null && p.HasCar && (p.CarOrdinal, p.CarPerformanceIndex, p.EngineMaxRpm) != _car)
            {
                _car = (p.CarOrdinal, p.CarPerformanceIndex, p.EngineMaxRpm);
                _gears = 6;
            }
            var forward = r.Gear >= 1 && r.Gear <= 10 ? r.Gear : 0;
            _gears = Math.Max(_gears, forward);

            var t = new LightState { Time = time, Gears = _gears, Mode = _context.Update(time, s.InEvent, r.Speed > 2f, p == null ? 0 : RoughWheels(p.SurfaceRumble), surface, p == null ? 0 : Sane(p.DistanceTraveled)) };
            Engine(t, r, units);
            t.GearNumber = forward;
            t.Gear = SpeedoMath.GearText(r.Gear);
            t.Speed = Sane(r.Speed) * 3.6;
            t.Thr = Share(r.Throttle);
            t.Brk = Share(r.Brake);
            t.Gx = Sane(r.LatG);
            t.Gz = Sane(r.LongG);
            t.Tc = r.Tc;
            t.Abs = r.Abs;
            t.Stab = r.Stab > 0;
            t.Drift = f.Drift.Valid ? Sane(f.Drift.Angle) : 0;
            if (p == null) return t;

            t.Steer = Math.Max(-1, Math.Min(1, Sane(p.Steer01)));
            // Measured on the owner's laps (2026-12-20): the game's pitch is negative uphill, its roll negative with the left
            // side down. Here nose up and left side down are positive, as in the mock-up.
            t.Pitch = -Sane(p.Pitch) * 180 / Math.PI;
            t.Bank = -Sane(p.Roll) * 180 / Math.PI;
            t.Handbrake = Sane(p.HandBrake01) > .33;
            if (p.HasCar && p.CarPerformanceIndex > 0)
            {
                t.Cls = Packet.ClassName(p.CarClass);
                t.Pi = p.CarPerformanceIndex;
            }
            s = Hold(s, p, time);
            Place(t, p, s);
            Ghost(t, s, ghost);
            if (s.InEvent && r.Ghost is GhostValues marks) t.Marks = MarksOf(marks, units);
            return t;
        }

        /// <summary>
        /// The event's last state through the packet without the lap clock the game sends at each line (as the HUD boxes do):
        /// without it the map, the gap and the ghost blinked there.
        /// </summary>
        private DeltaState Hold(DeltaState s, Packet p, double time)
        {
            if (s.InEvent)
            {
                _held = s;
                _heldAt = time;
                _heldRace = p.CurrentRaceTime;
                return s;
            }
            if (_held != null && p.HasCar && p.CarOrdinal == _car.car && time - _heldAt <= HudTracker.HoldMs / 1000.0 && p.CurrentRaceTime > 0 && p.CurrentRaceTime >= _heldRace - .05f) return _held;
            _held = null;
            return s;
        }

        /// <summary>The wheels on something rough (the game says 0 on a smooth road).</summary>
        public static int RoughWheels(WheelSet rumble)
        {
            var n = 0;
            for (var i = 0; i < 4; i++)
                if (rumble[i] > 0.01f) n++;
            return n;
        }

        /// <summary>The part that comes from the engine, also for the made-up drive (<see cref="Of"/>).</summary>
        private static void Engine(LightState t, SpeedoReading r, LightUnits units)
        {
            t.MaxRpm = r.MaxRpm > 1000f ? Sane(r.MaxRpm) : 8000;
            t.Rpm = Math.Max(0, Math.Min(t.MaxRpm * 1.02, Sane(r.Rpm)));
            var known = r.MaxRpm > 1000f;
            t.Red = known ? SpeedoMath.RedFrom(r) : t.MaxRpm * SpeedoMath.UnknownRedShare;
            t.ShiftRpm = known ? SpeedoMath.ShiftTarget(r) : t.Red;
            // The cue fills over the last fifth before the shift point, as in the mock-up, by the engine and not the needle.
            t.Shift = known && r.Gear >= 1 && r.Gear <= 10 ? Share((Sane(r.CueRpm) + Sane(r.LeadRpm) - t.ShiftRpm * .78) / (t.ShiftRpm * .22)) : 0;
            t.ShiftNow = known && (SpeedoMath.PastShift(r) || SpeedoMath.ShiftUp(r));
            t.Power = Math.Round(Math.Max(0, Sane(SpeedoMath.PowerIn(r.Power, units.Power))));
            t.PowerMax = Math.Max(1, Math.Max(t.Power, Sane(SpeedoMath.PowerIn(r.PeakPower, units.Power))));
            var boost = Measure.UnitText.BoostFactor(units.Boost ?? Measure.UnitChoice.Bar);
            // An engine without a turbo reads a hair over zero at times: under 1 psi it counts as none.
            t.BoostMax = r.MaxBoost >= 1f ? Sane(r.MaxBoost) * boost : 0;
            t.Boost = t.BoostMax > 0 ? Math.Max(0, Math.Min(t.BoostMax, Sane(r.Boost) * boost)) : 0;
        }

        /// <summary>The state for a made-up reading with no telemetry behind it (while placing the boxes), over a moment of the demo lap.</summary>
        public static LightState Of(SpeedoReading r, double time, LightUnits units, LightMode mode = LightMode.Road)
        {
            var t = LightDemo.Snap("subindo", "turbo", mode);
            Engine(t, r, units);
            t.Time = time;
            t.GearNumber = r.Gear >= 1 && r.Gear <= 10 ? r.Gear : 0;
            t.Gear = SpeedoMath.GearText(r.Gear);
            t.Speed = r.Speed * 3.6;
            t.Thr = Share(r.Throttle);
            t.Brk = Share(r.Brake);
            t.Gx = r.LatG;
            t.Gz = r.LongG;
            t.Tc = r.Tc;
            t.Abs = r.Abs;
            t.Stab = r.Stab > 0;
            t.Prog = time / 78 % 1;
            if (t.Ghost != null) t.Ghost.Prog = (t.Prog + .004) % 1;
            t.Marks = mode != LightMode.Free && r.Ghost is GhostValues marks ? MarksOf(marks, units) : null;
            if (t.LapTime.HasValue) t.LapTime = time % 78;
            return t;
        }

        // ---- The track ----

        private void Place(LightState t, Packet p, DeltaState s)
        {
            if (!p.HasCar || Bad(p.PositionX) || Bad(p.PositionZ)) return;
            // Seen from above with the north up: the game's Z grows to the north, a picture's y to the south.
            var here = new TrackPoint(p.PositionX, -p.PositionZ);
            // A race begins: the path driven starts there (the clock also stops and starts at each lap line, in the same race).
            if (t.Mode != LightMode.Free && (_wasFree || _context.NewRace)) Restart(here);
            _wasFree = t.Mode == LightMode.Free;
            Trail(here);
            // Only a whole one: a run given up half way would end the map there, with the car stuck at its end.
            var route = s.InEvent ? s.WholeRoute : null;
            if (route != null && route.Samples.Count >= 2)
            {
                if (!ReferenceEquals(_outlineOf, route))
                {
                    _outlineOf = route;
                    _outlineClosed = route.IsLap;
                    _outline = Even(route.Samples, route.IsLap, MostPoints, out _outlineMetres);
                    _prog = Nearest(_outline, _outlineClosed, here, double.NaN, _outlineMetres);
                }
                _prog = Nearest(_outline, _outlineClosed, here, _prog, _outlineMetres);
                t.Track = _outline;
                t.TrackClosed = _outlineClosed;
                t.Prog = _prog;
                return;
            }
            if (!s.InEvent && t.Mode == LightMode.Free) _outlineOf = null;
            t.TrackClosed = false;
            t.Track = _track;
            t.Prog = TrailProg(here);
        }

        /// <summary>Starts the path driven again (a race begins, or the car was put elsewhere).</summary>
        private void Restart(TrackPoint here)
        {
            _trail.Clear();
            _trail.Add(here);
            _track = new TrackPoint[0];
        }

        private void Trail(TrackPoint here)
        {
            if (_trail.Count == 0)
            {
                _trail.Add(here);
                return;
            }
            var d = Distance(_trail[_trail.Count - 1], here);
            if (d > 90)
            {
                Restart(here);
                return;
            }
            if (d < TrailStep) return;
            _trail.Add(here);
            var most = _context.Mode == LightMode.Free ? TrailFree : TrailMost;
            if (_trail.Count > most) _trail.RemoveRange(0, _trail.Count - most);
            // A new array only when a point comes in: the drawings keep their pictures of the track by it.
            _track = _trail.Count >= 2 ? _trail.ToArray() : new TrackPoint[0];
        }

        /// <summary>
        /// The car's place on the path driven: one step behind its end and moving with the car, so the map slides instead of
        /// jumping at each new point. Twelve metres are not seen on it.
        /// </summary>
        private double TrailProg(TrackPoint here)
        {
            var n = _track.Length;
            if (n < 2) return 1;
            var step = Math.Min(1, Distance(_track[n - 1], here) / TrailStep);
            return (n - 2 + step) / (n - 1);
        }

        /// <summary>A lap's points at even steps along its path.</summary>
        public static TrackPoint[] Even(IReadOnlyList<LapSample> samples, bool closed, int most, out double metres)
        {
            var line = new List<TrackPoint>(samples.Count + 1);
            var along = new List<double>(samples.Count + 1);
            metres = 0;
            foreach (var q in samples)
            {
                if (Bad(q.X) || Bad(q.Z)) continue;
                var at = new TrackPoint(q.X, -q.Z);
                if (line.Count > 0)
                {
                    var d = Distance(line[line.Count - 1], at);
                    if (d < .5) continue;
                    metres += d;
                }
                line.Add(at);
                along.Add(metres);
            }
            if (line.Count < 2)
            {
                metres = 0;
                return new TrackPoint[0];
            }
            if (closed)
            {
                metres += Distance(line[line.Count - 1], line[0]);
                line.Add(line[0]);
                along.Add(metres);
            }
            // About one point each 12 m, and never more than a map of this size can show.
            var n = Math.Max(8, Math.Min(most, (int)(metres / 12)));
            var even = new TrackPoint[n];
            var k = 0;
            for (var i = 0; i < n; i++)
            {
                // A circuit's last point is one step before its first; a sprint's is its end.
                var want = metres * i / (closed ? n : n - 1);
                while (k < line.Count - 2 && along[k + 1] < want) k++;
                var u = Math.Max(0, Math.Min(1, (want - along[k]) / Math.Max(1e-6, along[k + 1] - along[k])));
                even[i] = new TrackPoint(line[k].X + (line[k + 1].X - line[k].X) * u, line[k].Y + (line[k + 1].Y - line[k].Y) * u);
            }
            return even;
        }

        /// <summary>
        /// The place on the track nearest to a point, 0–1. Near where the car was, when it is still by the track there: a road
        /// that crosses itself, or comes back beside itself, does not steal the car.
        /// </summary>
        public static double Nearest(TrackPoint[] track, bool closed, TrackPoint at, double before, double metres)
        {
            var n = track.Length;
            if (n < 2) return 0;
            var last = closed ? n : n - 1;
            double best = double.MaxValue, place = 0, near = double.MaxValue, nearPlace = 0;
            var reach = Math.Max(.01, 150 / Math.Max(1, metres));
            for (var i = 0; i < last; i++)
            {
                TrackPoint a = track[i], b = track[(i + 1) % n];
                double dx = b.X - a.X, dy = b.Y - a.Y, long2 = dx * dx + dy * dy;
                var u = long2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((at.X - a.X) * dx + (at.Y - a.Y) * dy) / long2));
                double ex = a.X + dx * u - at.X, ey = a.Y + dy * u - at.Y, d = ex * ex + ey * ey;
                var p = (i + u) / last;
                if (d < best)
                {
                    best = d;
                    place = p;
                }
                if (double.IsNaN(before) || d >= near) continue;
                var away = Math.Abs(p - before);
                if (closed && away > .5) away = 1 - away;
                if (away > reach) continue;
                near = d;
                nearPlace = p;
            }
            if (near < 30 * 30) place = nearPlace;
            return closed && place >= 1 ? 0 : place;
        }

        // ---- The ghost ----

        /// <summary>
        /// The gap to show: the reference asked, or the first of <see cref="Fallback"/> with a lap on this route (the owner,
        /// 2026-12-21: in the first lap of a Rivals event there is no session best yet, and the speedometer showed the boost
        /// where he had put the delta). Null without any.
        /// </summary>
        public static RefGap? MainOf(DeltaState s, GhostRef asked)
        {
            if (!s.InEvent) return null;
            var gap = Usable(Of(s, asked));
            foreach (var kind in Fallback)
                gap ??= Usable(Of(s, kind));
            return gap;
        }

        /// <summary>Which reference a gap of this state is; null when it is none of them (a ghost chosen in LABS).</summary>
        public static GhostRef? KindOf(DeltaState s, RefGap? gap)
        {
            if (gap == null) return null;
            foreach (var kind in Fallback)
                if (ReferenceEquals(Of(s, kind), gap)) return kind;
            return null;
        }

        private static RefGap? Of(DeltaState s, GhostRef kind)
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

        private static RefGap? Usable(RefGap? gap) => gap == null || float.IsNaN(gap.Delta) || float.IsInfinity(gap.Delta) ? null : gap;

        /// <summary>The ghost's marks in the speedometers' units.</summary>
        private static LightGhostMarks MarksOf(GhostValues g, LightUnits units) => new LightGhostMarks
        {
            Speed = Math.Max(0, Sane(g.Speed) * 3.6),
            Rpm = Math.Max(0, Sane(g.Rpm)),
            Gear = SpeedoMath.GearText(g.Gear),
            Power = Math.Round(Math.Max(0, Sane(SpeedoMath.PowerIn(g.Power, units.Power)))),
            Boost = Math.Max(0, Sane(g.Boost) * Measure.UnitText.BoostFactor(units.Boost ?? Measure.UnitChoice.Bar)),
        };

        private void Ghost(LightState t, DeltaState s, GhostRef kind)
        {
            if (!s.InEvent) return;
            t.LapTime = Math.Max(0, Sane(s.LapTime));
            // The number as the delta bar has it, not eased: every box shows the same value at the same moment (T1).
            var main = Usable(Main != null ? Main(s) : MainOf(s, kind));
            if (main != null)
            {
                t.Delta = main.Delta;
                t.DeltaRef = KindOf(s, main);
                t.DeltaUnsure = main.Mark != ConditionMark.None;
            }
            // The ghost on the map and the radar is the first one, as on the classic speedometers and the radar box.
            var gap = Usable(Ghosts.First(s, kind));
            if (gap == null) return;
            var source = gap.Source;
            if (source == null || source.Samples.Count < 2) return;
            // The same rule as the close radar's (the owner, 2026-12-21: 1.5 s ahead must read far ahead, not "a bit").
            var ahead = Sane(GhostRadarReading.AlongPath(gap, s.LapTime, out var at));
            source.PositionAt(at, out var gx, out var gz);
            if (Bad(gx) || Bad(gz)) return;
            double side = 0;
            if (s.HasHeading)
            {
                // How far to the right of the car the ghost's line passes, here.
                source.PositionAt(gap.At, out var lx, out var lz);
                side = Sane((lx - s.X) * Math.Cos(s.Heading) - (lz - s.Z) * Math.Sin(s.Heading));
            }
            t.Ghost = new LightGhost
            {
                Ahead = ahead,
                Side = side,
                Gap = Sane(gap.Delta),
                Prog = t.TrackClosed || ReferenceEquals(t.Track, _outline)
                    ? Nearest(_outline, _outlineClosed, new TrackPoint(gx, -gz), Around(_prog + ahead / Math.Max(1, _outlineMetres), _outlineClosed), _outlineMetres)
                    : t.Prog,
            };
        }

        private static double Around(double p, bool closed) => closed ? p - Math.Floor(p) : Math.Max(0, Math.Min(1, p));

        private static double Distance(TrackPoint a, TrackPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        private static bool Bad(float v) => float.IsNaN(v) || float.IsInfinity(v);
        private static double Sane(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        private static double Share(double v) => Math.Max(0, Math.Min(1, Sane(v)));
    }
}
