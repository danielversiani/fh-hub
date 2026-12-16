using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>What a speedometer shows at one moment, from the last packet (not smoothed yet).</summary>
    public sealed class SpeedoReading
    {
        public float Rpm;
        /// <summary>The end of the game's rev counter: the engine cuts below it (see <see cref="LimiterRpm"/>).</summary>
        public float MaxRpm;
        public float IdleRpm;
        /// <summary>Where this engine cuts (rpm), learned from its curve; 0 while not known.</summary>
        public float LimiterRpm;
        /// <summary>
        /// Where this engine's red zone starts (rpm): its power peak, learned from its curve; 0 while not
        /// known (see <see cref="EngineCurve.RedLine"/>).
        /// </summary>
        public float RedRpm;
        /// <summary>Metres per second.</summary>
        public float Speed;
        /// <summary>0 = reverse, 11 = neutral (the game's numbers).</summary>
        public int Gear;
        /// <summary>Watts the engine gives now (0 when it brakes).</summary>
        public float Power;
        /// <summary>N·m the engine gives now.</summary>
        public float Torque;
        /// <summary>
        /// This gear's shift point from the engine's learned curve (rpm), or 0 while the curve is not known
        /// yet: then the red zone's start is the shift point.
        /// </summary>
        public float ShiftRpm;
        /// <summary>Where this gear's ideal zone starts (rpm), with <see cref="ShiftRpm"/>.</summary>
        public float ZoneStartRpm;
        /// <summary>One gear down would give clearly more power now (from the learned curve).</summary>
        public bool ShiftDown;
        /// <summary>PSI (negative = vacuum).</summary>
        public float Boost;
        public float Throttle;
        public float Brake;
        /// <summary>RPM per second, smoothed: for the shift arrow that comes a little early.</summary>
        public float RpmRate;
        public bool Tc;
        public bool Abs;
        /// <summary>0 calm, 1 at the limit (about to slide), 2 sliding.</summary>
        public int Stab;
        public float RaceTime;
        public float LapTime;
        /// <summary>Seconds since the last gear change (for the gear's pop).</summary>
        public float SinceGearChange = 99f;
        public int CarOrdinal;
        /// <summary>The raw values behind the lights, to show "now" next to the sensitivity sliders.</summary>
        public float SpinNow;
        public float LockNow;
        public float StabNow;
        /// <summary>The road's slope where the car is: rise over run (0.06 = 6% up, negative = down), 0 when unknown.</summary>
        public float Grade;
        /// <summary>How fast the car gains speed (m/s², smoothed; negative = losing speed).</summary>
        public float Accel;
        /// <summary>
        /// Rpm the shift lights look ahead by: how much the rpm will climb in a reaction time (0.2 s), so
        /// they come sooner where it climbs fast (downhill) and later where it climbs slowly (uphill).
        /// 0 when the player turned the slope off.
        /// </summary>
        public float LeadRpm;
        /// <summary>A climb is costing speed at full throttle, so the down arrow comes sooner.</summary>
        public bool Climbing;
        /// <summary>
        /// What the ghost did at the same place on the track (ADR-0029, stage 2), or null without a ghost
        /// (no reference yet, out of an event, or a reference recorded before 2026-12-04).
        /// </summary>
        public GhostValues? Ghost;

        public float RpmShare => MaxRpm > 0f ? Math.Max(0f, Math.Min(1.05f, Rpm / MaxRpm)) : 0f;

        /// <summary>
        /// The engine's rpm as the last packet gave it, when <see cref="Rpm"/> is the needle's eased one (the animator sets
        /// both); NaN when <see cref="Rpm"/> is the engine's own. The shift lights, the shift arrow, the flashes and the red
        /// warnings follow the engine, never the needle (2026-12-15: with the needle smoothed at 95% they came about 0.3 s
        /// late, so the lights never filled before the shift).
        /// </summary>
        public float EngineRpm = float.NaN;

        /// <summary>The rpm the cues follow: the engine's (<see cref="EngineRpm"/>) when known, else <see cref="Rpm"/>.</summary>
        public float CueRpm => float.IsNaN(EngineRpm) ? Rpm : EngineRpm;

        /// <summary>At the cut (from the engine's rpm): the learned one, or 98.5% of the max while it is not known.</summary>
        public bool AtLimiter => MaxRpm > 0f && CueRpm >= (LimiterRpm > 0f ? LimiterRpm - 75f : MaxRpm * 0.985f);

        /// <summary>
        /// Where the needle was a moment ago (rpm), for the Legacy needle's trail; NaN when not known (the
        /// gallery's still pictures).
        /// </summary>
        public float TrailRpm = float.NaN;

        /// <summary>
        /// The engine's peak power (W): from its learned curve, or the most seen with this car so far; 0 when
        /// not known. Legacy's power dial is scaled by it and marks it in pink.
        /// </summary>
        public float PeakPower;
        /// <summary>The most boost (psi) this engine has made at full throttle; 0 when not known.</summary>
        public float MaxBoost;
        /// <summary>
        /// The car's acceleration in g, smoothed: sideways (positive to the right) and lengthways (positive
        /// speeding up, negative braking), as the game's Data Out gives it (checked on the owner's laps of
        /// 2026-12-05: positive sideways while steering right).
        /// </summary>
        public float LatG;
        public float LongG;
        /// <summary>Where the g-force dot was a moment ago, newest first, as (sideways, lengthways) pairs; null when not known.</summary>
        public float[]? GTrail;
        /// <summary>The boost and the power a moment ago, for the small dials' needle trails; NaN when not known.</summary>
        public float TrailBoost = float.NaN;
        public float TrailPower = float.NaN;

        public SpeedoReading Clone() => (SpeedoReading)MemberwiseClone();
    }

    /// <summary>
    /// When the TC, ABS and STAB lights come on, from three sliders (0–100, 50 = the thresholds as measured;
    /// since 2026-12-12 the app starts at TC 0, ABS 100 and STAB 0, the owner's choice).
    /// </summary>
    /// <remarks>
    /// The game normalises slip so that 1 is the grip limit. The default thresholds are the ones FH
    /// Companion measured on 60 of its laps (see THIRD_PARTY_NOTICES): braking, the game's own ABS keeps
    /// the wheel near -1.6, and a real lock is below -3; under power, a driven wheel is above 1.5 only 5%
    /// of the time; in corners, combined slip is above 2 for 9% of the time and above 3 for 3%. A slider
    /// at 0 doubles the threshold (fewer lights), at 100 halves it (more lights).
    /// </remarks>
    public sealed class LightThresholds
    {
        public LightThresholds(float spin, float lockup, float stabWarn, float stabSlide)
        {
            Spin = spin;
            Lock = lockup;
            StabWarn = stabWarn;
            StabSlide = stabSlide;
        }

        public float Spin { get; }
        public float Lock { get; }
        public float StabWarn { get; }
        public float StabSlide { get; }

        /// <summary>The thresholds as measured (every slider at 50), until the app gives the player's.</summary>
        public static LightThresholds Default { get; } = From(50, 50, 50);

        public static LightThresholds From(int tc, int abs, int stab)
        {
            var s = Factor(stab);
            return new LightThresholds(1.5f * Factor(tc), 3f * Factor(abs), 2f * s, 3f * s);
        }

        /// <summary>2 at 0, 1 at 50, 0.5 at 100.</summary>
        public static float Factor(int slider) => (float)Math.Pow(2.0, (50 - Math.Max(0, Math.Min(100, slider))) / 50.0);
    }

    /// <summary>A light that waits before going on (80 ms over) and off (250 ms under 85%), so it does not flicker.</summary>
    internal sealed class Lamp
    {
        private readonly long _onMs;
        private long _overSince = -1;
        private long _underSince = -1;

        public Lamp(long onMs = 80)
        {
            _onMs = onMs;
        }

        public bool On { get; private set; }

        public bool Set(float value, float threshold, long nowMs)
        {
            if (value > threshold)
            {
                _underSince = -1;
                if (_overSince < 0) _overSince = nowMs;
                if (!On && nowMs - _overSince >= _onMs) On = true;
            }
            else
            {
                _overSince = -1;
                if (value < threshold * 0.85f)
                {
                    if (_underSince < 0) _underSince = nowMs;
                    if (On && nowMs - _underSince >= 250) On = false;
                }
                else
                {
                    _underSince = -1;
                }
            }
            return On;
        }
    }

    /// <summary>
    /// Turns the packets into the speedometer's reading: the lights (with their delay), the gear's last
    /// change and how fast the RPM climbs. Not thread-safe: the hub locks around it, as for the session.
    /// </summary>
    public sealed class SpeedoTracker
    {
        private readonly Lamp _tc = new Lamp();
        private readonly Lamp _abs = new Lamp();
        private readonly Lamp _warn = new Lamp();
        private readonly Lamp _slide = new Lamp();
        // The down arrow waits a quarter of a second, so a moment off the throttle does not flash it.
        private readonly Lamp _down = new Lamp(250);
        private SpeedoReading _reading = new SpeedoReading();
        private long _gearAt = -100_000;
        private int _gear = -1;
        private long _rpmAt = -1;
        private float _rpmBefore;
        private float _rate;
        private int _car;
        // The g-force, smoothed (a packet alone shakes with every bump), and the most power and boost seen
        // with this car since it was picked (until its engine's curve knows better).
        private float _latG, _longG;
        private float _powerSeen, _boostSeen;
        // The slope, from the car's height over the last metres driven (not the body's pitch, which
        // squats under power and dives under brakes), and the acceleration.
        private bool _hasSlopeAnchor;
        private float _slopeX, _slopeY, _slopeZ, _grade;
        private long _speedAt = -1;
        private float _speedBefore, _accel;

        /// <summary>Metres of road over which the slope is measured.</summary>
        public const float SlopeRun = 12f;
        /// <summary>A climb this steep (and losing speed at full throttle) brings the down arrow sooner.</summary>
        public const float SteepClimb = 0.04f;

        /// <param name="engines">Where the learned engine curves are kept (none in the tests).</param>
        public SpeedoTracker(IEngineStore? engines = null)
        {
            Engines = new EngineLearner(engines);
        }

        /// <summary>The thresholds of the lights for each car (the player can keep some per car).</summary>
        public Func<int, LightThresholds> Thresholds { get; set; } = _ => LightThresholds.Default;

        /// <summary>Each car's engine curve and gear ratios, learned while driving.</summary>
        public EngineLearner Engines { get; }

        /// <summary>
        /// The shift cues take the slope in (the owner's idea of 2026-11-28; how, my proposal): the lights
        /// lead by how fast the rpm climbs, and on a climb that bleeds speed the down arrow comes sooner.
        /// </summary>
        public bool SlopeAware { get; set; } = true;

        public SpeedoReading Reading => _reading;

        public void Update(Packet p, long nowMs)
        {
            if (p.Gear != _gear || p.CarOrdinal != _car)
            {
                _gear = p.Gear;
                _gearAt = nowMs;
                _rate = 0f;
            }
            else if (_rpmAt >= 0 && nowMs - _rpmAt > 3 && nowMs - _rpmAt < 250)
            {
                var rate = (p.CurrentEngineRpm - _rpmBefore) / ((nowMs - _rpmAt) / 1000f);
                _rate += (Math.Max(-20000f, Math.Min(20000f, rate)) - _rate) * 0.25f;
            }
            _rpmBefore = p.CurrentEngineRpm;
            _rpmAt = nowMs;
            if (p.CarOrdinal != _car)
            {
                _powerSeen = 0f;
                _boostSeen = 0f;
                _latG = 0f;
                _longG = 0f;
            }
            _car = p.CarOrdinal;
            if (p.Power > _powerSeen && p.Power < 5_000_000f) _powerSeen = p.Power;
            if (p.Throttle01 >= 0.5f && !float.IsNaN(p.Boost) && p.Boost > _boostSeen && p.Boost < 60f) _boostSeen = p.Boost;
            // About a tenth of a second of smoothing at 60 packets a second; a hit's spike is cut at 5 g.
            if (!float.IsNaN(p.AccelerationX) && !float.IsNaN(p.AccelerationZ))
            {
                _latG += (Math.Max(-5f, Math.Min(5f, p.AccelerationX / 9.80665f)) - _latG) * 0.2f;
                _longG += (Math.Max(-5f, Math.Min(5f, p.AccelerationZ / 9.80665f)) - _longG) * 0.2f;
            }
            Engines.Update(p, nowMs);
            Slope(p, nowMs);

            var t = Thresholds(p.CarOrdinal);
            var m = Measure(p);
            // Only where it means something: throttle for TC, brake for ABS, moving (above 25 km/h) for STAB.
            var spin = p.Throttle01 > 0.1f ? m.spin : 0f;
            var lockup = p.Brake01 > 0.1f ? m.lockup : 0f;
            var stab = p.Speed > 7f ? m.stab : 0f;
            var warn = _warn.Set(stab, t.StabWarn, nowMs);
            var slide = _slide.Set(stab, t.StabSlide, nowMs);
            _reading = new SpeedoReading
            {
                Rpm = p.CurrentEngineRpm,
                MaxRpm = p.EngineMaxRpm,
                IdleRpm = p.EngineIdleRpm,
                Speed = Math.Max(0f, p.Speed),
                Gear = p.Gear,
                Power = Math.Max(0f, p.Power),
                Torque = Math.Max(0f, p.Torque),
                Boost = p.Boost,
                Throttle = p.Throttle01,
                Brake = p.Brake01,
                RpmRate = _rate,
                Tc = _tc.Set(spin, t.Spin, nowMs),
                Abs = _abs.Set(lockup, t.Lock, nowMs),
                Stab = slide ? 2 : warn ? 1 : 0,
                RaceTime = p.CurrentRaceTime,
                LapTime = p.CurrentLap,
                SinceGearChange = (nowMs - _gearAt) / 1000f,
                CarOrdinal = p.CarOrdinal,
                SpinNow = spin,
                LockNow = lockup,
                StabNow = stab,
                Grade = _grade,
                Accel = _accel,
                LeadRpm = SlopeAware && p.EngineMaxRpm > 1000f ? Math.Max(0f, Math.Min(p.EngineMaxRpm * 0.08f, _rate * 0.2f)) : 0f,
                LatG = _latG,
                LongG = _longG,
                PeakPower = _powerSeen,
                MaxBoost = _boostSeen,
            };

            // From the learned curve: this gear's ideal zone, its shift point, and whether a gear down
            // would pull harder (only when the player wants to go, or is braking for a corner).
            var curve = Engines.Current;
            if (p.HasCar && curve != null)
            {
                // What the engine is known to do, when it knows more than this drive has shown.
                if (curve.Power.Count > 0) _reading.PeakPower = Math.Max(_reading.PeakPower, curve.PeakPower);
                _reading.MaxBoost = Math.Max(_reading.MaxBoost, curve.MaxBoost);
                // Where this engine cuts (the limiter) and where its red zone starts (its power peak).
                _reading.LimiterRpm = curve.Limiter;
                _reading.RedRpm = curve.RedLine;
            }
            var gear = p.Gear;
            if (p.HasCar && curve != null && curve.Ready && gear >= 1 && gear <= EngineCurve.MaxGears)
            {
                _reading.ShiftRpm = curve.ShiftPoint(gear);
                _reading.ZoneStartRpm = curve.ZoneStart(gear);
                // On a climb that bleeds speed at full throttle, any real gain a gear down is worth it:
                // staying in this gear, the car only slows more.
                _reading.Climbing = SlopeAware && _grade >= SteepClimb && p.Throttle01 >= 0.85f && _accel <= -0.3f;
                var gain = _reading.Climbing ? 1.02f : 1.08f;
                var wanted = (p.Throttle01 >= 0.5f || p.Brake01 >= 0.3f) && p.Speed > 5f && _reading.SinceGearChange >= 0.6f &&
                             curve.DownshiftWorth(gear, p.CurrentEngineRpm, gain);
                _reading.ShiftDown = _down.Set(wanted ? 1f : 0f, 0.5f, nowMs);
            }
            else
            {
                _down.Set(0f, 0.5f, nowMs);
            }
        }

        /// <summary>The slope over the last <see cref="SlopeRun"/> m and the acceleration, smoothed.</summary>
        private void Slope(Packet p, long nowMs)
        {
            if (!p.HasCar)
            {
                _hasSlopeAnchor = false;
                return;
            }
            if (_speedAt >= 0 && nowMs - _speedAt > 3 && nowMs - _speedAt < 250)
            {
                var a = (p.Speed - _speedBefore) / ((nowMs - _speedAt) / 1000f);
                _accel += (Math.Max(-40f, Math.Min(40f, a)) - _accel) * 0.12f;
            }
            _speedBefore = p.Speed;
            _speedAt = nowMs;

            var dx = p.PositionX - _slopeX;
            var dz = p.PositionZ - _slopeZ;
            var run = (float)Math.Sqrt(dx * dx + dz * dz);
            if (!_hasSlopeAnchor || run > 60f)
            {
                // A start, or a jump (a rewind, a fast travel): measure again from here.
                _hasSlopeAnchor = true;
                _grade = 0f;
            }
            else if (run >= SlopeRun)
            {
                var raw = (p.PositionY - _slopeY) / run;
                // A jump or a landing is not a road: past 35% it is ignored.
                if (Math.Abs(raw) <= 0.35f) _grade += (raw - _grade) * 0.5f;
            }
            else
            {
                return;
            }
            _slopeX = p.PositionX;
            _slopeY = p.PositionY;
            _slopeZ = p.PositionZ;
        }

        /// <summary>
        /// The three raw values: wheel spin (the most slip of a driven wheel), lock (the most negative slip,
        /// as a positive number) and stability (the most combined slip of a wheel running sideways).
        /// </summary>
        internal static (float spin, float lockup, float stab) Measure(Packet p)
        {
            float spin = 0f, lockup = 0f, stab = 0f;
            for (var i = 0; i < 4; i++)
            {
                var ratio = p.TireSlipRatio[i];
                var angle = Math.Abs(p.TireSlipAngle[i]);
                var combined = Math.Abs(p.TireCombinedSlip[i]);
                if (float.IsNaN(ratio) || float.IsNaN(angle) || float.IsNaN(combined)) continue;
                // Drivetrain: 0 = FWD, 1 = RWD, 2 = AWD. Wheels: 0, 1 front; 2, 3 rear.
                var driven = p.DrivetrainType == 0 ? i < 2 : p.DrivetrainType == 1 ? i >= 2 : true;
                if (driven) spin = Math.Max(spin, ratio);
                lockup = Math.Max(lockup, -ratio);
                if (angle >= 0.3f) stab = Math.Max(stab, combined);
            }
            return (spin, lockup, stab);
        }
    }

    /// <summary>Small sums the painter and the tests share.</summary>
    public static class SpeedoMath
    {
        /// <summary>
        /// Until the engine's curve is learned, the red zone starts at 83% of the max: where the game's own
        /// rev counter started it in the owner's prints of 2026-12-04 (about 7,490 of 9,000), and near the
        /// middle of where the owner's 70 learned engines make their peak power (64% to 98% of the max).
        /// </summary>
        public const float UnknownRedShare = 0.83f;

        /// <summary>
        /// Where the red zone starts (rpm), on every speedometer: this engine's power peak, learned from its
        /// curve (<see cref="EngineCurve.RedLine"/>); 83% of the max until then. No slider: the owner's
        /// request of 2026-12-07.
        /// </summary>
        public static float RedFrom(SpeedoReading r) =>
            r.RedRpm > 0f && r.RedRpm <= r.MaxRpm ? r.RedRpm : r.MaxRpm * UnknownRedShare;

        /// <summary>The red zone's start as a share of the max rpm (the end of the scale).</summary>
        public static float RedShare(SpeedoReading r) =>
            r.MaxRpm > 0f ? Math.Max(0.5f, Math.Min(1f, RedFrom(r) / r.MaxRpm)) : UnknownRedShare;

        /// <summary>
        /// The rpm to shift up at: this gear's point from the engine's learned curve, or, until the curve
        /// is known, the red zone's start (never past 98.5% of the max).
        /// </summary>
        public static float ShiftTarget(SpeedoReading r) =>
            Math.Min(r.ShiftRpm > 0f ? r.ShiftRpm : RedFrom(r), r.MaxRpm * 0.985f);

        /// <summary>Where this gear's ideal zone starts: from the learned curve, or 70% of the shift point until then.</summary>
        public static float ZoneStart(SpeedoReading r)
        {
            var end = ShiftTarget(r);
            return r.ShiftRpm > 0f && r.ZoneStartRpm > 0f && r.ZoneStartRpm < end ? r.ZoneStartRpm : end * 0.7f;
        }

        /// <summary>
        /// Time to shift up: full throttle and the RPM at the shift point, or about to be there in 0.2 s
        /// (a reaction time; at most 8% early), so the arrow comes before the point, not after it.
        /// </summary>
        public static bool ShiftUp(SpeedoReading r)
        {
            if (r.MaxRpm <= 1000f || r.Gear < 1 || r.Gear > 10 || r.Throttle < 0.8f) return false;
            var target = ShiftTarget(r);
            var ahead = Math.Max(0f, Math.Min(r.MaxRpm * 0.08f, r.RpmRate * 0.2f));
            return r.CueRpm + ahead >= target;
        }

        /// <summary>Past the shift point (the engine's rpm, not the needle's): the lights flash.</summary>
        public static bool PastShift(SpeedoReading r) => r.MaxRpm > 1000f && r.Gear >= 1 && r.Gear <= 10 && r.CueRpm >= ShiftTarget(r);

        /// <summary>The engine in the red zone (its rpm, not the needle's): the red warnings (the gear's border, the rpm in red, the pulse).</summary>
        public static bool InRed(SpeedoReading r) => r.MaxRpm > 0f && Math.Min(1.02f, Math.Max(0f, r.CueRpm / r.MaxRpm)) >= RedShare(r);

        /// <summary>
        /// How many shift lights are on. They fill across the gear's ideal zone, from where
        /// <paramref name="fromShare"/> of it has gone (0 = its start) to the shift point: none below it,
        /// all at the shift point. With the slope on, the rpm is taken a reaction time ahead
        /// (<see cref="SpeedoReading.LeadRpm"/>). The engine's rpm, not the needle's (<see cref="SpeedoReading.CueRpm"/>).
        /// </summary>
        public static int ShiftLightsOn(SpeedoReading r, float fromShare, int count)
        {
            if (r.MaxRpm <= 1000f) return 0;
            var end = ShiftTarget(r);
            var zone = ZoneStart(r);
            var start = zone + (end - zone) * Math.Max(0f, Math.Min(0.95f, fromShare));
            // Looking ahead by the rpm's climb: sooner downhill, later uphill (when the slope is on).
            var rpm = r.CueRpm + Math.Max(0f, r.LeadRpm);
            if (rpm < start) return 0;
            if (rpm >= end) return count;
            var u = (rpm - start) / Math.Max(1f, end - start);
            // A hair under, so halfway lights exactly half (float sums land just above).
            return Math.Max(1, Math.Min(count, (int)Math.Ceiling(u * count - 1e-3f)));
        }

        public static float SpeedIn(float metresPerSecond, bool mph) => metresPerSecond * (mph ? 2.2369363f : 3.6f);

        /// <summary>Power in the unit chosen: "hp" (mechanical), "cv" (metric, PT-BR's "cavalos") or "kw".</summary>
        public static float PowerIn(float watts, string unit)
        {
            switch (unit)
            {
                case "kw": return watts / 1000f;
                case "cv": return watts / 735.49875f;
                default: return watts / 745.69987f;
            }
        }

        /// <summary>The gear as the game's HUD writes it: R, N or the number.</summary>
        public static string GearText(int gear) => gear == 0 ? "R" : gear >= 11 || gear < 0 ? "N" : gear.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A drive that moves, for the preview and the gallery: a car goes up through five gears, shifts at
    /// the red zone, brakes and goes down again. <paramref name="t"/> in seconds; a 9 s loop.
    /// </summary>
    public static class SpeedoDemo
    {
        /// <summary>The made-up reading at a time, with a ghost a little faster at the same place.</summary>
        public static SpeedoReading At(double t)
        {
            var r = Plain(t);
            var g = Plain(t + 0.35);
            r.Ghost = new GhostValues { Speed = g.Speed, Rpm = g.Rpm, Gear = g.Gear, Throttle = g.Throttle, Brake = g.Brake, Power = g.Power, Boost = g.Boost };
            return r;
        }

        private static SpeedoReading Plain(double t)
        {
            const float max = 8500f;
            var cycle = (float)(t % 9.0);
            var r = new SpeedoReading
            {
                // The made-up engine cuts at 8,100 rpm, under the scale's end like the game's engines, and makes
                // its most power at 7,300: red from there.
                MaxRpm = max, LimiterRpm = 8100f, RedRpm = 7300f, IdleRpm = 900f, CarOrdinal = 1, RaceTime = (float)t + 63.4f, LapTime = (float)(t % 80.0),
                // The made-up engine's peak (at the top of its pulls) and its most boost.
                PeakPower = 380_000f * 8400f / max, MaxBoost = 14f * 8400f / max,
            };
            if (cycle < 7f)
            {
                var gear = 1 + (int)(cycle / 1.4f);
                var u = cycle % 1.4f / 1.4f;
                r.Gear = gear;
                r.Rpm = 4800f + u * 3600f;
                // A made-up curve: the ideal zone from 5,300 rpm, the shift at 7,900.
                r.ShiftRpm = 7900f;
                r.ZoneStartRpm = 5300f;
                r.Torque = 520f;
                r.Speed = (gear * 40f + u * 38f) / 3.6f;
                r.Throttle = 1f;
                r.RpmRate = 3600f / 1.4f;
                r.SinceGearChange = cycle % 1.4f;
                r.Power = 380_000f * (r.Rpm / max);
                r.Boost = 14f * (r.Rpm / max);
                r.Tc = gear == 1 && r.SinceGearChange < 0.5f;
                // Pulling out of a long left-hander: pushed back, and a little outward.
                r.LongG = 0.55f - 0.07f * gear;
                r.LatG = -0.7f * (float)Math.Cos(cycle * 0.45);
            }
            else
            {
                var u = (cycle - 7f) / 2f;
                r.Gear = 5 - (int)(u * 3f);
                r.Rpm = 7200f - u * 4200f;
                r.Speed = (230f - u * 150f) / 3.6f;
                r.Brake = 0.85f;
                r.RpmRate = -2100f;
                r.SinceGearChange = (cycle - 7f) % 0.67f;
                r.Boost = -2f;
                r.Abs = r.SinceGearChange < 0.25f;
                // Braking hard, then turning in to the right.
                r.LongG = -1.35f + 0.4f * u;
                r.LatG = 1.1f * u;
                r.ShiftRpm = 7900f;
                r.ZoneStartRpm = 5300f;
                // Late in the braking, a gear down would pull harder out of the corner.
                r.ShiftDown = cycle > 8.3f;
                // Braking into the corner: first the warning, then a moment of sliding.
                r.Stab = cycle > 7.3f && cycle < 7.75f ? 1 : cycle >= 7.75f && cycle < 8.05f ? 2 : 0;
            }
            return r;
        }

        /// <summary>A still moment that shows most things (the gallery's pictures).</summary>
        public static SpeedoReading Still() => At(5.3);
    }
}
