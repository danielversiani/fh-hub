using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>
    /// Follows the four wheels' suspension for the suspension box (the owner, 2026-12-11): the travel, the
    /// bump-stop hits, the wheels hanging and the last seconds. Fed every packet from
    /// <see cref="TelemetrySession.Update"/>, read in <see cref="TelemetrySession.Snapshot"/>. Not
    /// thread-safe: the session's lock covers it.
    /// </summary>
    /// <remarks>
    /// What the owner's recordings show (diagnostics 20261127-143336, -152813, -154451 and
    /// 20261203-171156, five cars, read on 2026-12-11):
    /// - SuspensionTravel (0 = fully stretched, 1 = fully compressed) rests at 0.33–0.42 with the car
    ///   standing; driving, its median is 0.37–0.58 (on one car the rear sat at 0.56–0.58, the front at
    ///   0.37–0.41) and it reaches both ends.
    /// - At or over 0.98 in 0–0.55% of the packets while moving. Entries into it (from under 0.9) per
    ///   wheel: 31–34 in 8 min on one car, 7–39 in 16–20 min on another, 0–3 in 13 min on a third, none on
    ///   a fourth (its highest was 0.92).
    /// - At or under 0.02 in 0–0.6% of the packets on circuits, 3.1–3.3% in the short off-road recording.
    /// - SuspensionTravelMeters is exactly linear in the travel on every wheel of every car (r = 1.000):
    ///   metres = k × travel + c, k = 0.076–0.163 m (the wheel's whole travel: 76–163 mm by car, the
    ///   front and the rear differing on one car, 128 and 88 mm), and c puts 0 at about the car at rest
    ///   (standing medians −5 to +4 mm). So it is not the compression from fully stretched: the millimetres
    ///   shown are the travel × k, k learned from two packets far enough apart (<see cref="LearnSpread"/>).
    /// </remarks>
    public sealed class SuspensionTracker
    {
        /// <summary>At or over this travel the wheel is at its bump stop…</summary>
        public const float BottomAt = 0.98f;
        /// <summary>…and it must go under this before the next hit counts (so one hit is not counted many times).</summary>
        public const float ReArmBelow = 0.9f;
        /// <summary>At or under this travel the wheel hangs (in the air).</summary>
        public const float TopAt = 0.02f;
        /// <summary>The bump stop and the hanging wheel are flagged at least this long (ms), so a flash is seen.</summary>
        public const long FlagMs = 300;
        /// <summary>The peak travel is the highest of this long (ms).</summary>
        public const long PeakMs = 3000;
        /// <summary>In free roam the bump-stop hits of this long (ms) are counted.</summary>
        public const long FreeRoamCountMs = 60_000;
        /// <summary>The trace keeps this many seconds…</summary>
        public const float HistorySeconds = 10f;
        /// <summary>…about 30 samples a second (one every this many ms, on average).</summary>
        public const double HistoryStepMs = 1000.0 / 30;
        /// <summary>The travel's smoothing time constant (ms): light.</summary>
        public const float SmoothMs = 50f;
        /// <summary>The millimetres are learned once a wheel's travel spread this much between two packets.</summary>
        public const float LearnSpread = 0.1f;
        /// <summary>A learned whole travel outside this (m) is not believed.</summary>
        public const float MinRangeMetres = 0.02f, MaxRangeMetres = 1f;
        /// <summary>
        /// A packet without the lap clock this soon (ms) after one with it is still the event: the game
        /// sends one at each line (<see cref="Hud.HudTracker.HoldMs"/>).
        /// </summary>
        public const long EventHoldMs = 300;
        /// <summary>A gap between packets longer than this (ms) starts the smoothing again.</summary>
        public const long GapMs = 250;

        private const int Buckets = (int)(PeakMs / 100);

        private sealed class Wheel
        {
            public float Smoothed, Metres;
            public bool HasValue;
            /// <summary>The highest and lowest raw travel since the last trace sample.</summary>
            public float SampleHigh = -1f, SampleLow = 2f;
            public long BottomAt = long.MinValue / 2, TopAt = long.MinValue / 2;
            public bool Armed = true;
            public int LapHits;
            public readonly Queue<long> Hits = new Queue<long>();
            public readonly float[] BucketMax = new float[Buckets];
            public readonly long[] BucketId = new long[Buckets];
            public bool HasLow, HasHigh, Known;
            public float LowTravel, LowMetres, HighTravel, HighMetres, RangeMetres;

            public Wheel()
            {
                for (var i = 0; i < Buckets; i++) BucketId[i] = long.MinValue;
            }
        }

        private Wheel[] _wheels = NewWheels();
        private bool _hadCar, _hasLast;
        private long _lastAt;
        private int _carOrdinal, _carPi;

        private bool _inEvent, _hasLap;
        private long _eventSeenAt = long.MinValue / 2;
        /// <summary>When the counts started again (ms): free roam counts no hit from before (an event's).</summary>
        private long _countsSince = long.MinValue / 2;
        private int _lapNumber, _stateLap;
        private float _lapTime, _raceTime;

        private readonly long[] _historyAt = new long[(int)(HistorySeconds * 1000 / HistoryStepMs) + 16];
        private readonly WheelSet[] _history;
        private int _historyStart, _historyCount;
        /// <summary>When the next trace sample is due (ms).</summary>
        private double _historyDue = double.MinValue;

        public SuspensionTracker()
        {
            _history = new WheelSet[_historyAt.Length];
        }

        /// <param name="state">The <see cref="LapTracker"/>'s state after this packet (for the laps).</param>
        public void Update(Packet p, DeltaState state, long nowMs)
        {
            if (!p.HasCar)
            {
                // Pause, menus, a rewind: the counts and the trace stay.
                _hadCar = false;
                return;
            }
            _hadCar = true;
            if (p.CarOrdinal != _carOrdinal || p.CarPerformanceIndex != _carPi)
            {
                // Another car, or another tune: another suspension.
                _carOrdinal = p.CarOrdinal;
                _carPi = p.CarPerformanceIndex;
                _wheels = NewWheels();
                _historyStart = _historyCount = 0;
            }
            var gap = _hasLast ? nowMs - _lastAt : long.MaxValue;
            _hasLast = true;
            _lastAt = nowMs;

            Laps(p, state, nowMs);

            var travel = p.SuspensionTravel;
            var metres = p.SuspensionMetres;
            var smoothing = gap < 0 || gap > GapMs ? 1.0 : 1.0 - Math.Exp(-Math.Max(1L, gap) / (double)SmoothMs);
            for (var i = 0; i < 4; i++)
            {
                var w = _wheels[i];
                var raw = travel[i];
                if (float.IsNaN(raw) || float.IsInfinity(raw)) continue;
                raw = Math.Max(0f, Math.Min(1f, raw));
                w.Smoothed = w.HasValue ? (float)(w.Smoothed + (raw - w.Smoothed) * smoothing) : raw;
                w.HasValue = true;
                w.SampleHigh = Math.Max(w.SampleHigh, raw);
                w.SampleLow = Math.Min(w.SampleLow, raw);
                var m = metres[i];
                w.Metres = float.IsNaN(m) || float.IsInfinity(m) ? 0f : m;

                if (raw >= BottomAt)
                {
                    w.BottomAt = nowMs;
                    if (w.Armed)
                    {
                        w.Armed = false;
                        w.LapHits++;
                        w.Hits.Enqueue(nowMs);
                    }
                }
                else if (raw < ReArmBelow)
                {
                    w.Armed = true;
                }
                if (raw <= TopAt) w.TopAt = nowMs;
                while (w.Hits.Count > 0 && nowMs - w.Hits.Peek() > FreeRoamCountMs) w.Hits.Dequeue();

                var bucket = nowMs / 100;
                var slot = (int)(((bucket % Buckets) + Buckets) % Buckets);
                if (w.BucketId[slot] != bucket)
                {
                    w.BucketId[slot] = bucket;
                    w.BucketMax[slot] = raw;
                }
                else
                {
                    w.BucketMax[slot] = Math.Max(w.BucketMax[slot], raw);
                }

                Learn(w, raw);
            }

            if (nowMs >= _historyDue)
            {
                _historyDue = nowMs - _historyDue > 2 * HistoryStepMs ? nowMs + HistoryStepMs : _historyDue + HistoryStepMs;
                if (_historyCount == _historyAt.Length)
                {
                    _historyStart = (_historyStart + 1) % _historyAt.Length;
                    _historyCount--;
                }
                var at = (_historyStart + _historyCount) % _historyAt.Length;
                _historyAt[at] = nowMs;
                _history[at] = new WheelSet(TraceValue(_wheels[0]), TraceValue(_wheels[1]), TraceValue(_wheels[2]), TraceValue(_wheels[3]));
                _historyCount++;
                while (_historyCount > 0 && nowMs - _historyAt[_historyStart] > (long)(HistorySeconds * 1000))
                {
                    _historyStart = (_historyStart + 1) % _historyAt.Length;
                    _historyCount--;
                }
            }
        }

        /// <summary>
        /// A wheel's trace sample: the smoothed travel, but the raw one when the wheel hit its bump stop or
        /// hung since the last sample (then starts the next sample's range). A hit mostly lasts one packet
        /// (the owner's recordings, 2026-12-11: median 0 ms at 98% or more), which the smoothing and the
        /// ~30 samples a second would cut to about 87%: the line must reach the red band when the bars and
        /// the count say the wheel hit.
        /// </summary>
        private static float TraceValue(Wheel w)
        {
            var value = w.SampleHigh >= BottomAt ? w.SampleHigh : w.SampleLow <= TopAt ? w.SampleLow : w.Smoothed;
            w.SampleHigh = -1f;
            w.SampleLow = 2f;
            return value;
        }

        /// <summary>The reading now; <paramref name="fresh"/> is whether the session's last packet is recent.</summary>
        public SuspensionReading Read(bool fresh, long nowMs)
        {
            var r = new SuspensionReading();
            if (!fresh || !_hadCar) return r;
            r.Valid = true;
            r.PerLap = _inEvent;
            var allKnown = true;
            var bucketNow = nowMs / 100;
            for (var i = 0; i < 4; i++)
            {
                var w = _wheels[i];
                var peak = 0f;
                for (var b = 0; b < Buckets; b++)
                    if (w.BucketId[b] > bucketNow - Buckets && w.BucketId[b] <= bucketNow) peak = Math.Max(peak, w.BucketMax[b]);
                var recent = 0;
                foreach (var t in w.Hits)
                    if (nowMs - t <= FreeRoamCountMs && t >= _countsSince) recent++;
                var wheel = new SuspensionWheel
                {
                    Travel01 = w.Smoothed,
                    Metres = w.Metres,
                    BottomOut = nowMs - w.BottomAt <= FlagMs,
                    TopOut = nowMs - w.TopAt <= FlagMs,
                    Peak = peak,
                    BottomOuts = _inEvent ? w.LapHits : recent,
                };
                if (w.Known)
                {
                    wheel.HasMillimetres = true;
                    wheel.RangeMm = w.RangeMetres * 1000f;
                    wheel.Millimetres = w.Smoothed * wheel.RangeMm;
                }
                else
                {
                    allKnown = false;
                }
                r.Wheels[i] = wheel;
            }
            r.HasMillimetres = allKnown;
            // Straight into an array of the right size: this runs for every overlay tick.
            var count = 0;
            for (var i = 0; i < _historyCount; i++)
                if (InHistory(nowMs, (_historyStart + i) % _historyAt.Length)) count++;
            var history = new SuspensionSample[count];
            var n = 0;
            for (var i = 0; i < _historyCount && n < count; i++)
            {
                var at = (_historyStart + i) % _historyAt.Length;
                if (InHistory(nowMs, at)) history[n++] = new SuspensionSample((nowMs - _historyAt[at]) / 1000f, _history[at]);
            }
            r.History = history;
            return r;
        }

        private bool InHistory(long nowMs, int at)
        {
            var age = (nowMs - _historyAt[at]) / 1000f;
            return age >= 0f && age <= HistorySeconds;
        }

        /// <summary>
        /// The bump-stop counts start again at each lap (LapNumber, the lap tracker's lap, or the lap clock
        /// starting again at the line with the race clock going on, as at a circuit's start) and when an
        /// event starts or ends (free roam then counts the hits since, up to a minute back). A rewind takes
        /// both clocks back: not a lap.
        /// </summary>
        private void Laps(Packet p, DeltaState state, long nowMs)
        {
            var clocked = state.InEvent;
            if (clocked) _eventSeenAt = nowMs;
            var inEvent = clocked || (_inEvent && nowMs - _eventSeenAt <= EventHoldMs);
            if (inEvent != _inEvent)
            {
                StartCounts(nowMs);
            }
            else if (clocked && _hasLap
                     && (p.LapNumber != _lapNumber || state.LapNumber != _stateLap
                         || (state.LapTime < _lapTime - 0.5f && p.CurrentRaceTime >= _raceTime - 0.05f)))
            {
                StartCounts(nowMs);
            }
            _inEvent = inEvent;
            if (clocked)
            {
                _hasLap = true;
                _lapNumber = p.LapNumber;
                _stateLap = state.LapNumber;
                _lapTime = state.LapTime;
                _raceTime = p.CurrentRaceTime;
            }
            else if (!inEvent)
            {
                _hasLap = false;
            }
        }

        private void StartCounts(long nowMs)
        {
            _countsSince = nowMs;
            foreach (var w in _wheels) w.LapHits = 0;
        }

        /// <summary>
        /// The wheel's whole travel in metres, from the lowest and highest travel seen with the game's
        /// metres (exactly linear in the recordings). A game that sends no metres (all 0) never gives one.
        /// </summary>
        private static void Learn(Wheel w, float travel)
        {
            if (w.Metres == 0f) return;
            if (!w.HasLow || travel < w.LowTravel)
            {
                w.HasLow = true;
                w.LowTravel = travel;
                w.LowMetres = w.Metres;
            }
            if (!w.HasHigh || travel > w.HighTravel)
            {
                w.HasHigh = true;
                w.HighTravel = travel;
                w.HighMetres = w.Metres;
            }
            var spread = w.HighTravel - w.LowTravel;
            if (spread < LearnSpread) return;
            var range = (w.HighMetres - w.LowMetres) / spread;
            if (range >= MinRangeMetres && range <= MaxRangeMetres)
            {
                w.RangeMetres = range;
                w.Known = true;
            }
        }

        private static Wheel[] NewWheels() => new[] { new Wheel(), new Wheel(), new Wheel(), new Wheel() };
    }
}
