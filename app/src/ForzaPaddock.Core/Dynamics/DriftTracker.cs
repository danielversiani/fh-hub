using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>
    /// Follows the drift angle for the drift angle box (the owner, 2026-12-11): fed every packet from
    /// <see cref="TelemetrySession.Update"/>, read in <see cref="TelemetrySession.Snapshot"/>. Not
    /// thread-safe: the session's lock covers it.
    /// </summary>
    /// <remarks>
    /// The angle is the one between where the car points and where it goes, from the car-space velocity:
    /// atan2(−VelocityX, VelocityZ). Checked on the owner's Data Out recordings (diagnostics 20261127-143336,
    /// -152813, -154451 and 20261203-171156, read on 2026-12-11):
    /// - The car-space X axis is the car's right: in grip cornering (body slip under 3°, |Steer| over 20,
    ///   |AccelerationX| over 3 m/s², 65,000 packets) Steer had the sign of AccelerationX in 93–99.5% of the
    ///   packets and of AngularVelocityY in 95–99% (Steer &gt; 0 = right, <see cref="Packet.Steer"/>).
    /// - In a slide the velocity points out of the corner: at 10° and more (above 20 km/h, moving
    ///   forwards) atan2(VelocityX, VelocityZ) had the sign opposite to AccelerationX (the side the corner
    ///   turns to) in 98.8–100% of 10,700 packets of the three race recordings (90% of 201 slow packets in
    ///   the short off-road one). So the nose points into the corner, and with the minus sign the angle is
    ///   positive with the nose right of the way the car goes, as in a right-hand corner.
    /// - Counter-steer, as the spec expected, shows only in the big slides: in the clearest fishtail
    ///   (-152813, 971–976 s: 26°, −29°, then 71°) Steer had the sign opposite to the angle in 80–100% of the
    ///   packets, and at 30° and more in 62–77% of them; but most slides in these recordings are 10–25° at
    ///   the grip limit with the wheel still turned into the corner (Steer with the angle's sign in 69–99.7%
    ///   of the packets at 10° and more). The sign above rests on the corner's side, not on the steering.
    /// </remarks>
    public sealed class DriftTracker
    {
        /// <summary>Below this speed (km/h) the angle is not read: parking moves have no drift.</summary>
        public const float MinKmh = 20f;
        /// <summary>The angle's smoothing time constant (ms): light, a few packets.</summary>
        public const float SmoothMs = 70f;
        /// <summary>A drift starts after the angle stays at or over the threshold this long (ms).</summary>
        public const long StartHoldMs = 250;
        /// <summary>A drift ends after the angle stays under the threshold (or not valid) this long (ms).</summary>
        public const long EndHoldMs = 600;
        /// <summary>The peak of a drift is kept this long (ms) after it ends.</summary>
        public const long PeakKeepMs = 2000;
        /// <summary>With <see cref="DriftShow.Drifting"/>, the box stays this long (s) after a drift ends.</summary>
        public const float ShowAfterSeconds = 1.5f;
        /// <summary>The threshold's default and range (degrees, the box's option).</summary>
        public const float DefaultThreshold = 10f, MinThreshold = 5f, MaxThreshold = 30f;
        /// <summary>Under this |angle| (degrees) the side is 0 (straight).</summary>
        public const float SideDeadband = 1f;
        /// <summary>A gap between packets longer than this (ms) starts the smoothing again.</summary>
        public const long GapMs = 250;

        private float _threshold = DefaultThreshold;
        private bool _hasLast;
        private long _lastAt;
        private bool _valid;
        private float _angle;
        /// <summary>Since when the angle is at or over the threshold, or under it (ms); null when not.</summary>
        private long? _aboveSince, _belowSince;
        /// <summary>The largest |angle| since <see cref="_aboveSince"/>, before the drift is confirmed.</summary>
        private float _runPeak;
        private int _runPeakSide;
        private bool _drifting;
        private long _driftStart;
        private float _peak;
        private int _peakSide;
        private bool _ended;
        private long _endedAt;
        private float _lastSeconds;

        /// <summary>The angle (degrees) a drift needs (the box's option, <see cref="MinThreshold"/>–<see cref="MaxThreshold"/>).</summary>
        public float Threshold
        {
            get => _threshold;
            set => _threshold = float.IsNaN(value) ? DefaultThreshold : Math.Max(MinThreshold, Math.Min(MaxThreshold, value));
        }

        /// <summary>The angle now (degrees, smoothed, signed as <see cref="DriftReading.Angle"/>); 0 when it means nothing.</summary>
        public float Angle => _valid ? _angle : 0f;

        /// <summary>When the box shows (the box's option); carried in the reading for <see cref="BoxRules"/>.</summary>
        public DriftShow Show { get; set; } = DriftShow.Drifting;

        /// <summary>
        /// The angle of this packet in degrees, unsmoothed: positive = the nose points right of the way the
        /// car goes (see the remarks). Null when it does not mean anything: no car, at or under
        /// <see cref="MinKmh"/>, not moving forwards (VelocityZ ≤ 0), or numbers that are not numbers.
        /// </summary>
        public static float? AngleOf(Packet p)
        {
            if (!p.HasCar || !(p.SpeedKmh > MinKmh) || !(p.VelocityZ > 0f) || float.IsNaN(p.VelocityX) || float.IsInfinity(p.VelocityX)
                || float.IsInfinity(p.VelocityZ)) return null;
            return (float)(Math.Atan2(-p.VelocityX, p.VelocityZ) * 180.0 / Math.PI);
        }

        public void Update(Packet p, long nowMs)
        {
            var raw = AngleOf(p);
            var dt = _hasLast ? nowMs - _lastAt : long.MaxValue;
            _hasLast = true;
            _lastAt = nowMs;
            if (raw.HasValue)
            {
                if (!_valid || dt < 0 || dt > GapMs) _angle = raw.Value;
                else _angle += (raw.Value - _angle) * (float)(1.0 - Math.Exp(-Math.Max(1L, dt) / (double)SmoothMs));
            }
            _valid = raw.HasValue;
            if (!_valid) _angle = 0f;

            var size = Math.Abs(_angle);
            var side = Sign(_angle);
            var above = _valid && size >= _threshold;
            if (above)
            {
                _belowSince = null;
                if (_aboveSince == null)
                {
                    _aboveSince = nowMs;
                    _runPeak = 0f;
                }
                if (size > _runPeak)
                {
                    _runPeak = size;
                    _runPeakSide = side;
                }
            }
            else
            {
                _aboveSince = null;
                if (_belowSince == null) _belowSince = nowMs;
            }

            if (!_drifting && above && nowMs - _aboveSince!.Value >= StartHoldMs)
            {
                _drifting = true;
                _driftStart = _aboveSince.Value;
                _peak = _runPeak;
                _peakSide = _runPeakSide;
            }
            if (!_drifting) return;
            // A quick switch to the other side (a chicane) stays the same drift: its peak is either side.
            if (_valid && size > _peak)
            {
                _peak = size;
                _peakSide = side;
            }
            if (!above && nowMs - _belowSince!.Value >= EndHoldMs)
            {
                _drifting = false;
                _ended = true;
                _endedAt = nowMs;
                // The drift lasted until the angle went under the threshold, not until that was confirmed.
                _lastSeconds = Math.Max(0f, (_belowSince.Value - _driftStart) / 1000f);
            }
        }

        /// <summary>The reading now; <paramref name="fresh"/> is whether the session's last packet is recent.</summary>
        public DriftReading Read(bool fresh, long nowMs)
        {
            var r = new DriftReading { Threshold = _threshold, Show = Show };
            if (!fresh) return r;
            r.Valid = _valid;
            r.Angle = _valid ? _angle : 0f;
            r.Side = _valid && Math.Abs(_angle) >= SideDeadband ? Sign(_angle) : 0;
            r.Drifting = _drifting;
            if (_drifting)
            {
                r.Peak = _peak;
                r.PeakSide = _peakSide;
                r.DriftSeconds = Math.Max(0f, (nowMs - _driftStart) / 1000f);
                r.SinceEnd = 0f;
            }
            else if (_ended)
            {
                var since = Math.Max(0L, nowMs - _endedAt);
                r.SinceEnd = Math.Min(DriftReading.NoDriftYet, since / 1000f);
                if (since <= PeakKeepMs)
                {
                    r.Peak = _peak;
                    r.PeakSide = _peakSide;
                    r.DriftSeconds = _lastSeconds;
                }
            }
            return r;
        }

        private static int Sign(float v) => v > 0f ? 1 : v < 0f ? -1 : 0;
    }
}
