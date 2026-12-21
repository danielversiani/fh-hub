using System;

namespace ForzaPaddock.Core.Telemetry
{
    public enum Balance
    {
        Neutral,
        Understeer,
        Oversteer,
    }

    /// <summary>How easily the slip box warns: fewer warnings (Low), the default (Medium) or more (High).</summary>
    public enum SlipSensitivity
    {
        Low,
        Medium,
        High,
    }

    /// <summary>What the tyres are doing right now, or what the slip box warns about.</summary>
    public sealed class SlipState
    {
        public bool WheelSpin;
        public bool Lockup;
        public Balance Balance;
        /// <summary>Combined slip per wheel: 0 = full grip, above 1 = past the limit.</summary>
        public WheelSet Grip;
        /// <summary>
        /// Km/h lost off the brakes while the car slid (understeer or oversteer): what the slide cost.
        /// 0 for the instant reading and for wheelspin and locks.
        /// </summary>
        public float SpeedLost;
        /// <summary>How long the slide has lasted, in seconds (0 for the instant reading).</summary>
        public float Seconds;
        // What the slip's card draws (2026-12-19), filled by the session; 0 in the instant reading.
        /// <summary>
        /// The angle between where the car points and where it goes, in degrees, as <see cref="Dynamics.DriftReading.Angle"/>:
        /// positive = the nose right of the way it goes. In the last warning, the largest of the slide.
        /// </summary>
        public float Angle;
        /// <summary>The car's sideways G, + = towards its right (a right-hand corner).</summary>
        public float SideG;
        /// <summary>Slip ratio per wheel: above 1 spinning, under −1 locked.</summary>
        public WheelSet Ratio;

        public bool Any => WheelSpin || Lockup || Balance != Balance.Neutral;

        public SlipState Copy() => (SlipState)MemberwiseClone();
    }

    /// <summary>
    /// Reads slip from the game's own normalised values: Forza documents slip ratio, slip angle and
    /// combined slip as 0 = full grip and |value| &gt; 1 = grip lost.
    /// </summary>
    /// <remarks>
    /// This is the instant reading (the tyres box draws it). It reacts to any small slide, so the slip
    /// box does not warn from it directly: <see cref="SlipJudge"/> decides what is worth a warning.
    /// </remarks>
    public static class SlipAnalyzer
    {
        public const float Limit = 1f;
        /// <summary>How much more one axle has to slide than the other to call a balance.</summary>
        public const float BalanceMargin = 0.25f;
        /// <summary>Below this speed (m/s) there is no understeer or oversteer to speak of.</summary>
        public const float BalanceMinSpeed = 8f;

        public static SlipState Analyze(Packet p)
        {
            var state = new SlipState { Grip = Abs(p.TireCombinedSlip) };
            if (!p.HasCar) return state;

            var ratio = p.TireSlipRatio;
            var frontDriven = p.DrivetrainType != 1;
            var rearDriven = p.DrivetrainType != 0;
            var spin = (frontDriven && Math.Max(ratio.FrontLeft, ratio.FrontRight) > Limit)
                       || (rearDriven && Math.Max(ratio.RearLeft, ratio.RearRight) > Limit);
            state.WheelSpin = spin && p.Throttle01 > 0.2f;

            // A rear lock with the handbrake pulled is on purpose (drift, hairpin).
            var frontLock = Math.Min(ratio.FrontLeft, ratio.FrontRight) < -Limit;
            var rearLock = Math.Min(ratio.RearLeft, ratio.RearRight) < -Limit && p.HandBrake01 < 0.1f;
            state.Lockup = (frontLock || rearLock) && p.Brake01 > 0.1f;

            if (p.Speed >= BalanceMinSpeed)
            {
                var front = state.Grip.Front;
                var rear = state.Grip.Rear;
                if (front > Limit && front - rear > BalanceMargin) state.Balance = Balance.Understeer;
                else if (rear > Limit && rear - front > BalanceMargin) state.Balance = Balance.Oversteer;
            }
            return state;
        }

        /// <summary>The most slip of a driven wheel (positive = spinning).</summary>
        internal static float DrivenSpin(Packet p)
        {
            var r = p.TireSlipRatio;
            var front = Math.Max(r.FrontLeft, r.FrontRight);
            var rear = Math.Max(r.RearLeft, r.RearRight);
            return p.DrivetrainType == 0 ? front : p.DrivetrainType == 1 ? rear : Math.Max(front, rear);
        }

        /// <summary>The most a wheel locks, as a positive number (a rear wheel with the handbrake pulled does not count).</summary>
        internal static float Lock(Packet p)
        {
            var r = p.TireSlipRatio;
            var front = -Math.Min(r.FrontLeft, r.FrontRight);
            var rear = p.HandBrake01 < 0.1f ? -Math.Min(r.RearLeft, r.RearRight) : 0f;
            return Math.Max(front, rear);
        }

        private static WheelSet Abs(WheelSet w) =>
            new WheelSet(Math.Abs(w.FrontLeft), Math.Abs(w.FrontRight), Math.Abs(w.RearLeft), Math.Abs(w.RearRight));
    }

    /// <summary>
    /// Decides when a slide is worth a warning (the owner, 2026-11-28: "today any small slip shows
    /// 'saindo de frente/traseira', and it becomes noise; warn when the slip costs speed or passes a
    /// relevant amount"). Each kind of slip is followed as an episode, from when it starts until it has
    /// been gone for a moment, and it warns only when one of these holds:
    /// - understeer or oversteer: it lasted a moment and either cost speed off the brakes, went well
    ///   past the limit, or went on for long;
    /// - wheelspin: well past what the game's own traction control lets through, for a moment, or a big spike;
    /// - a lock: past what the game's ABS keeps (about −1.6), for a moment.
    /// </summary>
    /// <remarks>
    /// The numbers are first choices of mine, to be tuned with the owner's laps. The spin and lock limits
    /// are the ones the speedometer's TC and ABS lights have with their sliders at 50 (FH Companion's measurements, see
    /// THIRD_PARTY_NOTICES): under power a driven wheel is above 1.5 only 5% of the time, and a real lock
    /// is below −3. Not thread-safe: the session is locked around it.
    /// </remarks>
    public sealed class SlipJudge
    {
        /// <summary>A slide that comes back within this (ms) is the same slide.</summary>
        public const long Merge = 150;
        public const float SpinLimit = 1.5f, LockLimit = 3f;
        /// <summary>For understeer and oversteer: the sliding axle is past this and this much past the other.</summary>
        public const float BalanceLimit = 1.1f, BalanceMargin = 0.35f;

        private readonly Episode _spin = new Episode();
        private readonly Episode _lock = new Episode();
        private readonly Episode _under = new Episode();
        private readonly Episode _over = new Episode();
        private SlipState _state = new SlipState();

        public SlipSensitivity Sensitivity { get; set; } = SlipSensitivity.Medium;
        public bool WarnSpin { get; set; } = true;
        public bool WarnLock { get; set; } = true;
        public bool WarnUnder { get; set; } = true;
        public bool WarnOver { get; set; } = true;

        /// <summary>What the slip box warns about now (nothing most of the time).</summary>
        public SlipState State => _state;

        /// <summary>Thresholds are multiplied by this: higher means fewer warnings.</summary>
        private float Factor => Sensitivity == SlipSensitivity.Low ? 1.4f : Sensitivity == SlipSensitivity.High ? 0.7f : 1f;

        public SlipState Update(Packet p, long nowMs, SlipState instant)
        {
            if (!p.HasCar)
            {
                _state = new SlipState { Grip = instant.Grip };
                return _state;
            }
            var k = Factor;
            var speed = p.SpeedKmh;
            var offBrakes = p.Brake01 < 0.1f;

            var spin = p.Throttle01 > 0.2f ? SlipAnalyzer.DrivenSpin(p) : 0f;
            _spin.Step(spin > SpinLimit, spin, speed, false, nowMs);
            var lockup = p.Brake01 > 0.1f ? SlipAnalyzer.Lock(p) : 0f;
            _lock.Step(lockup > LockLimit, lockup, speed, false, nowMs);

            var front = instant.Grip.Front;
            var rear = instant.Grip.Rear;
            var moving = p.Speed >= SlipAnalyzer.BalanceMinSpeed;
            // Oversteer with the handbrake pulled is on purpose (drift, hairpin).
            _under.Step(moving && front > BalanceLimit && front - rear > BalanceMargin, front, speed, offBrakes, nowMs);
            _over.Step(moving && p.HandBrake01 < 0.1f && rear > BalanceLimit && rear - front > BalanceMargin, rear, speed, offBrakes, nowMs);

            var state = new SlipState { Grip = instant.Grip };
            // Wheelspin: 0.3 s past the limit, or a big spike. A lock: 0.15 s past the limit.
            state.WheelSpin = WarnSpin && _spin.Warns(0.08f, peak: SpinLimit * 2f * k, longer: 0.3f * k);
            state.Lockup = WarnLock && _lock.Warns(0.15f * k, longer: 0.15f * k);
            // Understeer or oversteer: half a second at least, then a cost of 3 km/h, or 1.9 of combined
            // slip (well past the limit), or 1.2 s of sliding.
            var under = WarnUnder && _under.Warns(0.45f * k, peak: 1f + 0.9f * k, lost: 3f * k, longer: 1.2f * k);
            // Oversteer comes a little sooner: it turns into a spin faster than understeer runs wide.
            var over = WarnOver && _over.Warns(0.35f * k, peak: 1f + 0.9f * k, lost: 3f * k, longer: 1.2f * k);
            if (under && over) under = _under.Lost >= _over.Lost;
            if (under)
            {
                state.Balance = Balance.Understeer;
                state.SpeedLost = _under.Lost;
                state.Seconds = _under.Seconds(nowMs);
            }
            else if (over)
            {
                state.Balance = Balance.Oversteer;
                state.SpeedLost = _over.Lost;
                state.Seconds = _over.Seconds(nowMs);
            }
            _state = state;
            return state;
        }

        /// <summary>One kind of slip, from its start until it has been gone for <see cref="Merge"/> ms.</summary>
        private sealed class Episode
        {
            private bool _on;
            private long _since, _lastSeen;
            private float _peak, _lastSpeed;

            /// <summary>Km/h lost off the brakes during the episode.</summary>
            public float Lost { get; private set; }

            /// <summary>The episode reached a warning (it stays one until the slide ends).</summary>
            private bool _warned;

            public float Seconds(long nowMs) => _on ? (_lastSeen - _since) / 1000f : 0f;

            public void Step(bool sliding, float value, float speedKmh, bool countLoss, long nowMs)
            {
                if (sliding)
                {
                    if (!_on)
                    {
                        _on = true;
                        _since = nowMs;
                        _peak = 0f;
                        Lost = 0f;
                        _warned = false;
                        _lastSpeed = speedKmh;
                    }
                    _lastSeen = nowMs;
                    _peak = Math.Max(_peak, value);
                }
                else if (_on && nowMs - _lastSeen > Merge)
                {
                    _on = false;
                    _warned = false;
                }
                if (_on)
                {
                    var drop = _lastSpeed - speedKmh;
                    if (countLoss && drop > 0f && drop < 30f) Lost += drop;
                    _lastSpeed = speedKmh;
                }
            }

            /// <param name="seconds">How long it must last first.</param>
            /// <param name="peak">Past this, it warns as soon as it lasted.</param>
            /// <param name="lost">Km/h lost off the brakes that make it worth a warning.</param>
            /// <param name="longer">Lasting this long makes it worth a warning anyway.</param>
            public bool Warns(float seconds, float peak = float.MaxValue, float lost = float.MaxValue, float longer = float.MaxValue)
            {
                if (!_on) return false;
                if (_warned) return true;
                var lasted = (_lastSeen - _since) / 1000f;
                if (lasted < seconds) return false;
                _warned = _peak >= peak || Lost >= lost || lasted >= longer;
                return _warned;
            }
        }
    }
}
