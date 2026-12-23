using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Speedo
{
    /// <summary>
    /// One build of a car's engine as the game's telemetry shows it, learned while driving: the power and
    /// torque at full throttle in each 100 rpm band, and each gear's ratio. From these come the ideal
    /// zone of each gear, the upshift point and the downshift hint (the owner's request of 2026-11-28:
    /// "follow the engine's torque and power, not fixed percentages").
    /// </summary>
    /// <remarks>
    /// The best moment to shift up is when the next gear gives more force at the wheels. Force at the
    /// wheels is torque × gear ratio, and after the shift the engine turns slower by the ratio step k, so
    /// the next gear wins once T(r) ≤ k·T(k·r), that is once P(r) ≤ P(k·r): the power now has fallen to
    /// the power the engine will have after the shift. An engine with its torque low down crosses early;
    /// a peaky one crosses late or not at all (then the point is the limiter).
    ///
    /// The ratios come from the driven wheels' spin (rad/s), not the car's speed, so wheelspin does not
    /// spoil them. Only what the game sends in Data Out is used: nothing from the game's files.
    /// </remarks>
    [DataContract]
    public sealed class EngineCurve
    {
        public const float BinRpm = 100f;
        public const int MaxGears = 10;
        /// <summary>A gear's ratio counts after this many samples.</summary>
        public const int RatioReady = 20;

        /// <summary>Car, PI, drivetrain, cylinders and max rpm (<see cref="KeyOf"/>), then "#" and the tune's id when it is known (ADR-0042).</summary>
        [DataMember(Order = 1)] public string Key = "";
        [DataMember(Order = 2)] public int CarOrdinal;
        [DataMember(Order = 3)] public int PerformanceIndex;
        [DataMember(Order = 4)] public float MaxRpm;
        [DataMember(Order = 5)] public float IdleRpm;
        /// <summary>The most power (W) seen at full throttle in each 100 rpm band, and the torque (N·m) of that moment.</summary>
        [DataMember(Order = 6)] public List<float> Power = new List<float>();
        [DataMember(Order = 7)] public List<float> Torque = new List<float>();
        [DataMember(Order = 8)] public List<int> Samples = new List<int>();
        /// <summary>Engine rpm per driven-wheel rad/s, gears 1 to 10 (index 0 is first gear); 0 = not seen.</summary>
        [DataMember(Order = 9)] public List<float> Ratios = new List<float>();
        [DataMember(Order = 10)] public List<int> RatioSamples = new List<int>();
        [DataMember(Order = 11)] public string UpdatedAt = "";
        /// <summary>The most boost (psi) seen at full throttle; 0 for an engine without a turbo, or not seen yet.</summary>
        [DataMember(Order = 12)] public float MaxBoost;
        /// <summary>
        /// Packets seen at full throttle with no power at the top of the curve: the limiter cutting (counted
        /// up to <see cref="CutReady"/>).
        /// </summary>
        [DataMember(Order = 13)] public int CutSamples;
        /// <summary>The tune this curve is of (<see cref="Garage.TuneStamp.Id"/>); left out when not known (all curves from before 2026-12-22).</summary>
        [DataMember(Order = 14, EmitDefaultValue = false)] public string? Tune;

        /// <summary>
        /// How much of the engine driven now is learned, while this is another tune's curve of the same engine standing in for
        /// it (<see cref="EngineLearner"/>); null for the engine's own curve.
        /// </summary>
        public float? StandsInAt { get; set; }

        /// <summary>The cut counts as seen after this many packets.</summary>
        public const int CutReady = 5;

        private int _version;
        private int _cached = -1;
        private float[] _smooth = new float[0];
        private float[] _smoothTorque = new float[0];
        private float _peakPower, _peakPowerRpm, _peakTorque, _peakTorqueRpm, _lowRpm, _topRpm, _fallRpm;
        private bool _ready;
        private float _coverage;
        private float[] _shift = new float[MaxGears + 1];

        [OnDeserialized]
        private void Fix(StreamingContext context)
        {
            Power = Power ?? new List<float>();
            Torque = Torque ?? new List<float>();
            Samples = Samples ?? new List<int>();
            Ratios = Ratios ?? new List<float>();
            RatioSamples = RatioSamples ?? new List<int>();
            while (Torque.Count < Power.Count) Torque.Add(0f);
            while (Samples.Count < Power.Count) Samples.Add(0);
            while (RatioSamples.Count < Ratios.Count) RatioSamples.Add(0);
            // The reader runs no initialisers: the working arrays are made here.
            _shift = new float[MaxGears + 1];
            _smooth = new float[0];
            _smoothTorque = new float[0];
            _cached = -1;
        }

        public static string KeyOf(Packet p) => string.Join("/",
            p.CarOrdinal.ToString(CultureInfo.InvariantCulture), p.CarPerformanceIndex.ToString(CultureInfo.InvariantCulture),
            p.DrivetrainType.ToString(CultureInfo.InvariantCulture), p.NumCylinders.ToString(CultureInfo.InvariantCulture),
            ((int)Math.Round(p.EngineMaxRpm)).ToString(CultureInfo.InvariantCulture));

        /// <summary>The build of a curve's key, without the tune.</summary>
        internal static string BuildOf(string key)
        {
            var at = key.IndexOf('#');
            return at < 0 ? key : key.Substring(0, at);
        }

        /// <summary>The same car with the same cylinders and max rpm: most likely the same engine, whatever the PI.</summary>
        internal static bool SameEngine(string build, string other)
        {
            string[] a = build.Split('/'), b = other.Split('/');
            return a.Length == 5 && b.Length == 5 && a[0] == b[0] && a[3] == b[3] && a[4] == b[4];
        }

        public static EngineCurve For(Packet p, string? tune = null) => new EngineCurve
        {
            Key = tune == null ? KeyOf(p) : KeyOf(p) + "#" + tune,
            Tune = tune,
            CarOrdinal = p.CarOrdinal,
            PerformanceIndex = p.CarPerformanceIndex,
            MaxRpm = p.EngineMaxRpm,
            IdleRpm = p.EngineIdleRpm,
        };

        public EngineCurve Copy()
        {
            var c = (EngineCurve)MemberwiseClone();
            c.Power = new List<float>(Power);
            c.Torque = new List<float>(Torque);
            c.Samples = new List<int>(Samples);
            c.Ratios = new List<float>(Ratios);
            c.RatioSamples = new List<int>(RatioSamples);
            c._shift = new float[MaxGears + 1];
            c._cached = -1;
            return c;
        }

        // ---- Learning ----

        /// <summary>
        /// Takes what a packet says. <paramref name="steadyGear"/>: the gear has not changed for a moment
        /// (a shift is not a ratio). True when something was learned.
        /// </summary>
        public bool Learn(Packet p, bool steadyGear)
        {
            if (!steadyGear || p.Gear < 1 || p.Gear > MaxGears || p.Clutch01 > 0.05f) return false;
            var rpm = p.CurrentEngineRpm;
            if (float.IsNaN(rpm) || rpm <= IdleRpm + 150f) return false;
            var learned = false;

            var wheel = DrivenWheelSpeed(p);
            if (wheel > 5f) learned |= LearnRatio(p.Gear, rpm / wheel);

            // Full throttle, not cut by the limiter: the engine's real curve.
            if (p.Throttle01 >= 0.95f && p.Power > 1000f && p.Torque > 0f && rpm < MaxRpm * 0.99f && p.Speed > 2f)
            {
                var bin = (int)(rpm / BinRpm);
                while (Power.Count <= bin)
                {
                    Power.Add(0f);
                    Torque.Add(0f);
                    Samples.Add(0);
                }
                if (p.Power > Power[bin])
                {
                    Power[bin] = p.Power;
                    Torque[bin] = p.Torque;
                }
                Samples[bin]++;
                // The most boost seen at full throttle: the pink mark on Legacy's boost dial.
                if (!float.IsNaN(p.Boost) && p.Boost > MaxBoost + 0.05f && p.Boost < 60f) MaxBoost = p.Boost;
                learned = true;
            }
            // Full throttle, no power, at the top of the curve or above: the limiter is cutting. Each engine
            // cuts at its own rpm, below the max the game sends (the owner's laps of 2026-12-07: 450 to 850
            // rpm below it; the 412 at 700 cuts near 8,250 of 9,000).
            else if (p.Throttle01 >= 0.95f && p.Power <= 1000f && p.Speed > 2f && Power.Count > 0 && CutSamples < CutReady &&
                     rpm >= (Power.Count - 1) * BinRpm && rpm < MaxRpm * 1.01f)
            {
                CutSamples++;
                learned = true;
            }
            if (learned)
            {
                _version++;
                UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            return learned;
        }

        /// <summary>The driven wheels' mean spin (rad/s): RWD the rear, FWD the front, AWD all four.</summary>
        internal static float DrivenWheelSpeed(Packet p)
        {
            var w = p.WheelRotationSpeed;
            float sum;
            switch (p.DrivetrainType)
            {
                case 0: sum = Math.Abs(w.FrontLeft) + Math.Abs(w.FrontRight); return sum / 2f;
                case 1: sum = Math.Abs(w.RearLeft) + Math.Abs(w.RearRight); return sum / 2f;
                default: return (Math.Abs(w.FrontLeft) + Math.Abs(w.FrontRight) + Math.Abs(w.RearLeft) + Math.Abs(w.RearRight)) / 4f;
            }
        }

        private bool LearnRatio(int gear, float value)
        {
            if (float.IsNaN(value) || value <= 0f || float.IsInfinity(value)) return false;
            var i = gear - 1;
            while (Ratios.Count <= i)
            {
                Ratios.Add(0f);
                RatioSamples.Add(0);
            }
            var n = RatioSamples[i];
            // Once known, a value far off is a shift, a clutch kick or a wheel in the air.
            if (n >= 10 && Math.Abs(value - Ratios[i]) > Ratios[i] * 0.08f) return false;
            var weight = Math.Min(n, 200);
            Ratios[i] = n == 0 ? value : (Ratios[i] * weight + value) / (weight + 1);
            RatioSamples[i] = n + 1;
            return true;
        }

        // ---- What the curve says ----

        /// <summary>
        /// Enough of the curve to trust: most 100 rpm bands from 35% to 97% of the max rpm, up to 88% of it
        /// at least (above the usual shift point, where the curve bends) or up to where the engine was seen
        /// cutting.
        /// </summary>
        public bool Ready
        {
            get
            {
                Analyse();
                return _ready;
            }
        }

        /// <summary>0–1: how much of the needed rpm range has been driven at full throttle.</summary>
        public float Coverage
        {
            get
            {
                Analyse();
                return _coverage;
            }
        }

        public float PeakPower => Get(ref _peakPower);
        public float PeakPowerRpm => Get(ref _peakPowerRpm);
        public float PeakTorque => Get(ref _peakTorque);
        public float PeakTorqueRpm => Get(ref _peakTorqueRpm);
        /// <summary>The learned range, rpm.</summary>
        public float LowRpm => Get(ref _lowRpm);
        public float TopRpm => Get(ref _topRpm);

        /// <summary>
        /// Where the engine cuts (rpm): the top of its full-throttle curve, once the curve is ready or the cut
        /// has been seen there; 0 while not known. The limiter's flash comes from it.
        /// </summary>
        public float Limiter
        {
            get
            {
                Analyse();
                var seen = CutSamples >= CutReady && _topRpm >= MaxRpm * 0.75f;
                if (_topRpm <= 0f || !(_ready || seen)) return 0f;
                return Math.Min(MaxRpm, _topRpm + BinRpm / 2f);
            }
        }

        /// <summary>
        /// Where the red zone starts (rpm): where the power, past its peak, has fallen <see cref="RedFall"/>
        /// below it (the end of the curve's flat top), once the cut is known (so the curve has been driven
        /// past it); 0 while not known. From there each extra rpm gives clearly less power. In real engines
        /// the red line sits a little above the power peak (the safe top, set by the moving parts), and the
        /// limiter at it or above it. The game does not send its own red line: it was measured on its rev
        /// counter in the owner's video of 2026-12-07 (five engines, 6,950 to 10,200 rpm, 82% to 94% of the
        /// max). This rule came within 40 to 220 rpm on four of them and 410 on the fifth; the peak itself
        /// came 0 to 950 rpm early, and a fixed share of the max up to 1,000 off. The owner, 2026-12-07: the
        /// red zone is not "where the engine hits the limit", and it varies a lot from engine to engine.
        /// </summary>
        public float RedLine
        {
            get
            {
                var cut = Limiter;
                return cut > 0f && _fallRpm > 0f ? Math.Min(_fallRpm, cut) : 0f;
            }
        }

        /// <summary>How far the power falls past its peak where the red zone starts (0.5%).</summary>
        public const float RedFall = 0.005f;

        private float Get(ref float field)
        {
            Analyse();
            return field;
        }

        /// <summary>Full-throttle power (W) at an rpm, or NaN outside the learned range.</summary>
        public float PowerAt(float rpm)
        {
            Analyse();
            return Sample(_smooth, rpm);
        }

        /// <summary>Full-throttle torque (N·m) at an rpm, or NaN outside the learned range.</summary>
        public float TorqueAt(float rpm)
        {
            Analyse();
            return Sample(_smoothTorque, rpm);
        }

        public bool KnowsGear(int gear) => gear >= 1 && gear <= Ratios.Count && RatioSamples[gear - 1] >= RatioReady;

        /// <summary>
        /// How much slower the engine turns after shifting up from this gear (the next ratio over this
        /// one, under 1), or NaN when a ratio is unknown.
        /// </summary>
        public float Step(int gear)
        {
            if (!KnowsGear(gear) || !KnowsGear(gear + 1)) return float.NaN;
            var k = Ratios[gear] / Ratios[gear - 1];
            return k > 0.3f && k < 0.98f ? k : float.NaN;
        }

        /// <summary>The rpm to shift up from this gear at, or 0 before the curve is ready.</summary>
        public float ShiftPoint(int gear)
        {
            if (!Ready || gear < 1 || gear > MaxGears) return 0f;
            if (_shift[gear] > 0f) return _shift[gear];
            var top = Math.Min(_topRpm, MaxRpm * 0.985f);
            var k = Step(gear);
            float point;
            if (float.IsNaN(k))
            {
                // Next gear unknown: a little past the power peak, where the power has fallen 4%.
                point = top;
                for (var r = _peakPowerRpm; r <= top; r += 25f)
                {
                    if (PowerAt(r) >= _peakPower * 0.96f) continue;
                    point = r;
                    break;
                }
            }
            else
            {
                point = top;
                for (var r = _peakPowerRpm * 0.95f; r <= top; r += 25f)
                {
                    var now = PowerAt(r);
                    var after = PowerAt(r * k);
                    if (float.IsNaN(now) || float.IsNaN(after) || now > after) continue;
                    point = r;
                    break;
                }
            }
            _shift[gear] = point;
            return point;
        }

        /// <summary>
        /// Where this gear's ideal zone starts: where the engine lands after shifting up into it at the
        /// right moment. For first gear (or without the ratios), where the power reaches 85% of its peak.
        /// </summary>
        public float ZoneStart(int gear)
        {
            if (!Ready) return 0f;
            float start;
            var before = gear >= 2 ? Step(gear - 1) : float.NaN;
            var after = Step(gear);
            if (!float.IsNaN(before)) start = ShiftPoint(gear - 1) * before;
            else if (!float.IsNaN(after)) start = ShiftPoint(gear) * after;
            else
            {
                start = _peakPowerRpm;
                for (var r = _lowRpm; r <= _peakPowerRpm; r += 25f)
                {
                    if (PowerAt(r) < _peakPower * 0.85f) continue;
                    start = r;
                    break;
                }
            }
            return Math.Min(start, ShiftPoint(gear) * 0.92f);
        }

        /// <summary>
        /// One gear down gives clearly more power here (8% or more, or <paramref name="gain"/>) without
        /// going past that gear's shift point: the hint to shift down.
        /// </summary>
        public bool DownshiftWorth(int gear, float rpm, float gain = 1.08f)
        {
            if (!Ready || gear < 2 || gear > MaxGears) return false;
            var k = Step(gear - 1);
            if (float.IsNaN(k)) return false;
            var lower = rpm / k;
            if (lower > ShiftPoint(gear - 1) * 0.96f) return false;
            var now = PowerAt(rpm);
            var then = PowerAt(lower);
            if (float.IsNaN(then)) return false;
            if (float.IsNaN(now)) now = rpm < _lowRpm ? 0f : float.MaxValue;
            return then >= now * gain;
        }

        private static float Sample(float[] bins, float rpm)
        {
            if (float.IsNaN(rpm) || bins.Length == 0) return float.NaN;
            var x = rpm / BinRpm - 0.5f;
            var i = (int)Math.Floor(x);
            // Half a band past the first and the last centres still reads that band.
            if (i < 0) return x >= -0.5f ? bins[0] : float.NaN;
            if (i >= bins.Length - 1) return i == bins.Length - 1 && x - i <= 0.5f ? bins[i] : float.NaN;
            var a = bins[i];
            var b = bins[i + 1];
            if (float.IsNaN(a) || float.IsNaN(b)) return float.NaN;
            return a + (b - a) * (x - i);
        }

        /// <summary>Smooths the bands (median of three: one odd sample does not bend the curve), fills short gaps and finds the peaks.</summary>
        private void Analyse()
        {
            if (_cached == _version && _smooth.Length == Power.Count) return;
            _cached = _version;
            Array.Clear(_shift, 0, _shift.Length);
            var n = Power.Count;
            _smooth = new float[n];
            _smoothTorque = new float[n];
            for (var i = 0; i < n; i++)
            {
                _smooth[i] = Samples[i] > 0 ? Median(i, Power) : float.NaN;
                _smoothTorque[i] = Samples[i] > 0 ? Median(i, Torque) : float.NaN;
            }
            // Gaps of up to 4 bands (400 rpm) are filled in a straight line; longer ones stay unknown.
            for (var i = 0; i < n; i++)
            {
                if (!float.IsNaN(_smooth[i])) continue;
                var j = i;
                while (j < n && float.IsNaN(_smooth[j])) j++;
                if (i > 0 && j < n && j - i <= 4)
                {
                    for (var k = i; k < j; k++)
                    {
                        var f = (k - i + 1) / (float)(j - i + 1);
                        _smooth[k] = _smooth[i - 1] + (_smooth[j] - _smooth[i - 1]) * f;
                        _smoothTorque[k] = _smoothTorque[i - 1] + (_smoothTorque[j] - _smoothTorque[i - 1]) * f;
                    }
                }
                i = j;
            }
            _peakPower = _peakTorque = 0f;
            _peakPowerRpm = _peakTorqueRpm = 0f;
            _lowRpm = _topRpm = _fallRpm = 0f;
            var peakBin = -1;
            for (var i = 0; i < n; i++)
            {
                if (float.IsNaN(_smooth[i])) continue;
                var rpm = (i + 0.5f) * BinRpm;
                if (_lowRpm == 0f) _lowRpm = rpm;
                _topRpm = rpm;
                if (_smooth[i] > _peakPower)
                {
                    _peakPower = _smooth[i];
                    _peakPowerRpm = rpm;
                    peakBin = i;
                }
                if (_smoothTorque[i] > _peakTorque)
                {
                    _peakTorque = _smoothTorque[i];
                    _peakTorqueRpm = rpm;
                }
            }
            // Past the peak, where the power first falls RedFall below it (between two bands' centres); the
            // top of the curve when it never does.
            if (peakBin >= 0)
            {
                var floor = _peakPower * (1f - RedFall);
                _fallRpm = _topRpm;
                for (var i = peakBin + 1; i < n && !float.IsNaN(_smooth[i]); i++)
                {
                    if (_smooth[i] >= floor) continue;
                    var a = _smooth[i - 1];
                    var f = a > _smooth[i] ? (a - floor) / (a - _smooth[i]) : 0f;
                    _fallRpm = (i - 0.5f + f) * BinRpm;
                    break;
                }
            }
            var lo = (int)(Math.Max(IdleRpm + 300f, MaxRpm * 0.35f) / BinRpm);
            var hi = (int)(MaxRpm * 0.97f / BinRpm);
            int need = 0, have = 0;
            for (var i = lo; i < hi; i++)
            {
                need++;
                if (i < n && Samples[i] >= 2) have++;
            }
            _coverage = need > 0 ? have / (float)need : 0f;
            // High enough: 88% of the max, or the limiter seen cutting (an engine can cut below 88%).
            var high = _topRpm >= MaxRpm * 0.88f || (CutSamples >= CutReady && _topRpm >= MaxRpm * 0.75f);
            _ready = MaxRpm > 1000f && _coverage >= 0.6f && high && _peakPower > 0f;
        }

        private float Median(int i, List<float> values)
        {
            var list = new List<float>(3);
            for (var k = i - 1; k <= i + 1; k++)
                if (k >= 0 && k < values.Count && Samples[k] > 0) list.Add(values[k]);
            list.Sort();
            return list[list.Count / 2];
        }
    }

    /// <summary>Where the learned curves are kept between sessions (a file on the player's PC).</summary>
    public interface IEngineStore
    {
        IEnumerable<EngineCurve> Load();

        void Save(IEnumerable<EngineCurve> curves);
    }

    /// <summary>
    /// The curve of the car being driven, learned packet by packet, and kept: written when the car
    /// changes, every 30 s while learning, and when the app closes. Not thread-safe (the hub locks).
    /// </summary>
    /// <remarks>
    /// Each tune has its own curve (ADR-0042; the owner, 2026-12-20: "quando eu troco a tunagem no mesmo carro o conta-giros
    /// fica errado"). Until 2026-12-22 the build alone named it, so two tunes with the same PI and max rpm shared one curve,
    /// the highest power of both. Two more things keep the rev counter right:
    /// - While a tune's own curve is not learned yet, a learned one of the same engine stands in (the same tune with another
    ///   PI first, then the same PI, then the newest), with the gears seen now; not when its shape does not fit.
    /// - A curve that no longer fits is learned again: the tune edited, or two tunes the app could not tell apart. What is
    ///   driven since the last menu is also learned apart, and takes the kept curve's place when it shows clearly less power
    ///   (a curve only keeps the most it saw, so it can never come down by itself) or other gears.
    /// </remarks>
    public sealed class EngineLearner
    {
        /// <summary>This many packets without a car (about 1 s) are a menu: the tune may be another one after it.</summary>
        private const int MenuPackets = 60;
        /// <summary>What was driven since the menu speaks against the kept curve from this many full-throttle packets on (about 15 s), in this many bands.</summary>
        private const int FreshPackets = 900, FreshBands = 12;
        /// <summary>The engine gives clearly less than its kept curve (the middle band's share of it).</summary>
        private const float Weaker = 0.95f;
        /// <summary>A gear is another one past this share.</summary>
        private const float OtherGear = 0.025f;
        private const long CheckMs = 1000;

        private readonly IEngineStore? _store;
        private readonly Dictionary<string, EngineCurve> _curves = new Dictionary<string, EngineCurve>();
        /// <summary>The curve being learned, what was learned since the last menu, and the other curve standing in for it.</summary>
        private EngineCurve? _own, _fresh, _standIn;
        private string _tunedBuild = "";
        private string? _tune;
        private int _off;
        private int _gear = -1;
        private long _gearSince;
        private long _savedAt;
        private long _checkedAt = long.MinValue / 2;
        private bool _dirty;

        public EngineLearner(IEngineStore? store = null)
        {
            _store = store;
            if (store == null) return;
            foreach (var c in store.Load())
                if (c != null && c.Key.Length > 0) _curves[c.Key] = c;
        }

        /// <summary>The curve to go by for the last car driven: its own, or another standing in (<see cref="EngineCurve.StandsInAt"/>); null before the first car.</summary>
        public EngineCurve? Current => _own == null || _own.Ready ? _own : _standIn ?? _own;

        /// <summary>The tune on a build (null = not known); it goes for that build until told otherwise.</summary>
        public void SetTune(string build, string? tune)
        {
            _tunedBuild = build;
            _tune = tune;
        }

        public void Update(Packet p, long nowMs)
        {
            if (!p.HasCar)
            {
                _off++;
                return;
            }
            if (p.EngineMaxRpm < 1000f) return;
            var build = EngineCurve.KeyOf(p);
            var tune = _tunedBuild == build ? _tune : null;
            var key = tune == null ? build : build + "#" + tune;
            if (_own == null || _own.Key != key)
            {
                Flush(nowMs);
                if (!_curves.TryGetValue(key, out var curve))
                {
                    curve = EngineCurve.For(p, tune);
                    _curves[key] = curve;
                }
                _own = curve;
                _fresh = null;
                _standIn = null;
                _gear = -1;
                _checkedAt = long.MinValue / 2;
            }
            if (_fresh == null || _off >= MenuPackets) _fresh = EngineCurve.For(p, tune);
            _off = 0;
            if (p.Gear != _gear)
            {
                _gear = p.Gear;
                _gearSince = nowMs;
            }
            var steady = nowMs - _gearSince >= 300;
            if (_own.Learn(p, steady)) _dirty = true;
            if (!ReferenceEquals(_fresh, _own)) _fresh.Learn(p, steady);
            if (nowMs - _checkedAt >= CheckMs)
            {
                _checkedAt = nowMs;
                if (!ReferenceEquals(_fresh, _own) && NoLongerFits(_own, _fresh))
                {
                    _curves[key] = _own = _fresh;
                    _dirty = true;
                }
                _standIn = _own.Ready ? null : StandIn(_own);
            }
            if (_dirty && nowMs - _savedAt >= 30_000) Flush(nowMs);
        }

        /// <summary>What was driven since the menu is of another engine or gearbox than the kept curve.</summary>
        private static bool NoLongerFits(EngineCurve kept, EngineCurve fresh)
        {
            var gears = 0;
            for (var i = 0; i < Math.Min(kept.Ratios.Count, fresh.Ratios.Count); i++)
                if (kept.RatioSamples[i] >= EngineCurve.RatioReady && fresh.RatioSamples[i] >= 3 * EngineCurve.RatioReady
                    && Math.Abs(fresh.Ratios[i] - kept.Ratios[i]) > kept.Ratios[i] * OtherGear) gears++;
            if (gears >= 2) return true;
            var shares = Shares(kept, fresh, out var packets);
            return packets >= FreshPackets && shares.Count >= FreshBands && shares[shares.Count / 2] < Weaker;
        }

        /// <summary>The power seen now over a curve's, in each band both know well, smallest first.</summary>
        private static List<float> Shares(EngineCurve curve, EngineCurve now, out int packets)
        {
            var shares = new List<float>();
            packets = 0;
            for (var i = 0; i < Math.Min(curve.Power.Count, now.Power.Count); i++)
            {
                if (now.Samples[i] < 5 || curve.Samples[i] < 2 || curve.Power[i] <= 0f) continue;
                packets += now.Samples[i];
                shares.Add(now.Power[i] / curve.Power[i]);
            }
            shares.Sort();
            return shares;
        }

        /// <summary>A learned curve of the same engine for one still being learned, with the gears this one has seen; null when there is none that fits.</summary>
        private EngineCurve? StandIn(EngineCurve own)
        {
            var build = EngineCurve.BuildOf(own.Key);
            EngineCurve? best = null;
            var bestRank = 0;
            foreach (var c in _curves.Values)
            {
                if (ReferenceEquals(c, own) || !EngineCurve.SameEngine(EngineCurve.BuildOf(c.Key), build) || !c.Ready) continue;
                var rank = own.Tune != null && c.Tune == own.Tune ? 3 : c.PerformanceIndex == own.PerformanceIndex ? 2 : 1;
                if (rank < bestRank || (rank == bestRank && string.CompareOrdinal(c.UpdatedAt, best!.UpdatedAt) <= 0)) continue;
                // Another shape (a swapped cam, a turbo): the shift points would be another engine's.
                var shares = Shares(c, own, out _);
                if (shares.Count >= 6 && shares[shares.Count * 3 / 4] - shares[shares.Count / 4] > 0.08f * shares[shares.Count / 2]) continue;
                best = c;
                bestRank = rank;
            }
            if (best == null) return null;
            var standIn = best.Copy();
            standIn.Key = own.Key;
            standIn.StandsInAt = own.Coverage;
            for (var i = 0; i < EngineCurve.MaxGears; i++)
            {
                var known = own.KnowsGear(i + 1);
                // The other tune's gears are not this one's: a gear not seen yet has none.
                if (!known && bestRank == 3) continue;
                while (standIn.Ratios.Count <= i)
                {
                    standIn.Ratios.Add(0f);
                    standIn.RatioSamples.Add(0);
                }
                standIn.Ratios[i] = known ? own.Ratios[i] : 0f;
                standIn.RatioSamples[i] = known ? own.RatioSamples[i] : 0;
            }
            return standIn;
        }

        /// <summary>Writes the curves if something was learned.</summary>
        public void Flush(long nowMs = 0)
        {
            _savedAt = nowMs;
            if (!_dirty) return;
            _dirty = false;
            _store?.Save(_curves.Values);
        }

        /// <summary>Starts this build's curve again (a bad learn, or the player asked).</summary>
        public void Forget(string key)
        {
            if (!_curves.Remove(key)) return;
            if (_own != null && _own.Key == key) _own = _fresh = _standIn = null;
            _dirty = true;
            Flush();
        }
    }

    /// <summary>
    /// A made-up engine, learned the way the app learns one: for the --preview pictures. It cuts near 8,000
    /// rpm, under the 8,500 the game would send as its max, as the game's engines do.
    /// </summary>
    public static class EngineDemo
    {
        private static readonly float[] Ratios = { 110f, 78f, 58f, 45f, 37f };

        public static EngineCurve Curve()
        {
            var learner = new EngineLearner();
            long now = 0;
            for (var gear = 1; gear <= Ratios.Length; gear++)
                for (var rpm = 1800f; rpm <= 7950f; rpm += 15f)
                    learner.Update(Pull(rpm, gear), now += 16);
            return learner.Current!;
        }

        /// <summary>Torque rising to 3,600 rpm, then falling: the power peaks near 6,000 rpm, the shifts come before 7,000.</summary>
        private static float TorqueAt(float rpm) => rpm < 3600f ? 400f + 0.06f * (rpm - 1800f) : 508f - 0.06f * (rpm - 3600f);

        private static Packet Pull(float rpm, int gear)
        {
            var wheel = rpm / Ratios[gear - 1];
            var torque = TorqueAt(rpm);
            return new Packet
            {
                IsRaceOn = true,
                CarOrdinal = 1,
                CarPerformanceIndex = 800,
                DrivetrainType = 1,
                NumCylinders = 6,
                EngineMaxRpm = 8500f,
                EngineIdleRpm = 900f,
                CurrentEngineRpm = rpm,
                Gear = gear,
                Accel = 255,
                Torque = torque,
                Power = torque * rpm * 2f * (float)Math.PI / 60f,
                Speed = wheel * 0.33f,
                WheelRotationSpeed = new WheelSet(wheel, wheel, wheel, wheel),
            };
        }
    }
}
