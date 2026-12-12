using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Dynamics
{
    /// <summary>
    /// Follows the car's acceleration for the G-force radar (the owner, 2026-12-11, after FH Companion's
    /// G-meter, MIT: see THIRD_PARTY_NOTICES): the G now, a trail of the last seconds, and what each car
    /// held, kept per car across sessions. Fed every packet from <see cref="TelemetrySession.Update"/>, read
    /// in <see cref="TelemetrySession.Snapshot"/>. Not thread-safe: the session's lock covers it.
    /// </summary>
    /// <remarks>
    /// FH Companion's rules, written again here (no code taken): G = Acceleration / 9.80665 in the car's
    /// own axes (X right, Z forward; Y is up, without gravity); samples over 8 G on any axis are crashes and
    /// are left out; a peak counts only when it was held (the smallest of the 100 ms means over 0.25 s), so
    /// kerbs and contact never count; the records are per car; the scale follows the car's largest held
    /// value; how near the G is to the car's limit counts only after a minute of driving it.
    /// What the owner's recordings show (diagnostics 20261127-143336, -152813 and 20261203-171156, 46 min
    /// of driving at about 87 packets a second, read on 2026-12-11):
    /// - AccelerationZ is + under throttle (median +0.3 G, matching the speed gained) and − braking
    ///   (median −1.2 to −1.4 G); AccelerationX has the steering's sign (+ turning right); Y stays about 0.
    /// - Samples over 8 G came in 12 short episodes (hits). Held values over 3.2 G came four times: two
    ///   fast corners (3.4 G, and 3.9 G at 258 km/h) and two crashes. One (220 → 40 km/h in 1.2 s, about
    ///   5 G held for 0.6 s) had samples over 8 G: that is why nothing counts for <see cref="CrashQuietMs"/>
    ///   after such a sample (FH Companion also counts nothing during and just after an impact). Replaying
    ///   the rule, that car's scale stays at 3.5 G with it and jumps to 8 G for good without it. The other
    ///   (119 → 2 km/h, 3.3 G braking held, no sample over 8 G) still counts: that car's scale came out at
    ///   4 G. The box page's reset button clears such a record.
    /// </remarks>
    public sealed class GForceTracker
    {
        /// <summary>Standard gravity (m/s²): one G.</summary>
        public const float G = 9.80665f;
        /// <summary>Over this (G, any axis) a sample is a crash: left out.</summary>
        public const float CrashG = 8f;
        /// <summary>After a crash sample nothing counts as a peak for this long (ms).</summary>
        public const long CrashQuietMs = 1000;
        /// <summary>The means a peak is taken from (ms).</summary>
        public const long MeanMs = 100;
        /// <summary>A peak is the smallest mean held over this window (ms)…</summary>
        public const long HoldMs = 250;
        /// <summary>…once the window spans at least this (ms).</summary>
        public const long HoldReadyMs = 200;
        /// <summary>Peaks, envelope and driving time count only above this speed (m/s), with the race on.</summary>
        public const float MinSpeed = 1f;
        /// <summary>The envelope's sectors (10° each).</summary>
        public const int Sectors = 36;
        /// <summary>The trail keeps this many seconds (the longest the box draws, <see cref="Presets.BoxOptions.MaxTrailSeconds"/>)…</summary>
        public const float TrailSeconds = Presets.BoxOptions.MaxTrailSeconds;
        /// <summary>…at most 60 points a second (one every this many ms, on average).</summary>
        public const double TrailStepMs = 1000.0 / 60;
        /// <summary>The scale before the car's own is known (G).</summary>
        public const float DefaultScale = 2f;
        /// <summary>The car's own scale is used after this much driving (s).</summary>
        public const float ScaleAfterSeconds = 20f;
        /// <summary><see cref="GForceReading.Nearness"/> counts after this much driving (s).</summary>
        public const float NearnessAfterSeconds = 60f;
        /// <summary>No nearness under this combined G, nor where the envelope is under <see cref="NearnessMinEnvelope"/>.</summary>
        public const float NearnessMinG = 0.2f, NearnessMinEnvelope = 0.3f;
        /// <summary>The records are written at most this often while driving (ms), and at each car change.</summary>
        public const long SaveEveryMs = 30_000;
        /// <summary>A gap between packets longer than this (ms) starts the smoothing and the held windows again.</summary>
        public const long GapMs = 500;
        /// <summary>FH Companion's default smoothing.</summary>
        public const float DefaultSmoothing = 0.4f, MaxSmoothing = 0.95f;

        private struct Sample
        {
            public long T;
            public float X, Z;

            public Sample(long t, float x, float z)
            {
                T = t;
                X = x;
                Z = z;
            }
        }

        private readonly IGForceStore? _store;
        private Dictionary<int, GForceCar> _records = new Dictionary<int, GForceCar>();
        private int _car;
        private GForceCar _cur = new GForceCar();
        private float _smoothing = DefaultSmoothing;

        private bool _hasLast, _hadCar;
        private long _lastAt;
        private bool _hasValue;
        private float _x, _z;
        private bool _hasCrash;
        private long _crashAt;

        private readonly Queue<Sample> _raw = new Queue<Sample>();
        private readonly Queue<Sample> _means = new Queue<Sample>();
        private readonly Sample[] _trail = new Sample[(int)(TrailSeconds * 1000 / TrailStepMs) + 16];
        private int _trailStart, _trailCount;
        /// <summary>When the next trail point is due (ms): a point every <see cref="TrailStepMs"/> on average.</summary>
        private double _trailDue = double.MinValue;

        private bool _dirty;
        private long _savedAt;

        /// <param name="store">Where the records are kept (none in the tests, the demo and the previews).</param>
        public GForceTracker(IGForceStore? store = null)
        {
            _store = store;
            var loaded = store?.Load();
            if (loaded != null) Import(loaded);
        }

        /// <summary>
        /// How much the G shown keeps of the value before, per 1/60 s (0 = none, up to <see cref="MaxSmoothing"/>):
        /// an exponential mean, FH Companion's 0.4 by default. Only the G now and its trail; peaks use the raw values.
        /// </summary>
        public float Smoothing
        {
            get => _smoothing;
            set => _smoothing = float.IsNaN(value) ? DefaultSmoothing : Math.Max(0f, Math.Min(MaxSmoothing, value));
        }

        /// <summary>The car whose records are in use (CarOrdinal; 0 before any).</summary>
        public int Car => _car;

        public void Update(Packet p, long nowMs)
        {
            if (!p.HasCar)
            {
                // Pause, menus, a rewind: the held windows do not bridge them.
                _hadCar = false;
                ClearWindows();
                return;
            }
            _hadCar = true;
            if (p.CarOrdinal != _car) Switch(p.CarOrdinal, nowMs);

            var x = p.AccelerationX / G;
            var z = p.AccelerationZ / G;
            var y = p.AccelerationY / G;
            if (!Finite(x) || !Finite(y) || !Finite(z)) return;
            var gap = _hasLast ? nowMs - _lastAt : long.MaxValue;
            var dt = _hasLast ? Math.Max(0L, Math.Min(250L, gap)) : 0L;
            _hasLast = true;
            _lastAt = nowMs;

            if (Math.Abs(x) > CrashG || Math.Abs(z) > CrashG || Math.Abs(y) > CrashG)
            {
                _hasCrash = true;
                _crashAt = nowMs;
                ClearWindows();
                return;
            }

            if (!_hasValue || gap < 0 || gap > GapMs)
            {
                _x = x;
                _z = z;
            }
            else
            {
                // The smoothing is set per 1/60 s, so it feels the same at any packet rate.
                var keep = _smoothing <= 0f ? 0.0 : Math.Pow(_smoothing, Math.Max(1L, gap) * 60.0 / 1000.0);
                _x = (float)(_x * keep + x * (1.0 - keep));
                _z = (float)(_z * keep + z * (1.0 - keep));
            }
            _hasValue = true;

            var driving = p.IsRaceOn && p.Speed > MinSpeed;
            if (!driving || gap < 0 || gap > GapMs) ClearWindows();
            if (driving)
            {
                _cur.seconds += dt / 1000f;
                // The demo's made-up car learns in memory only: it is no car of the game.
                if (_car != SyntheticDrive.DemoCar) _dirty = true;
                if (nowMs >= _trailDue)
                {
                    AddTrail(new Sample(nowMs, _x, _z));
                    // On schedule, so ~87 packets a second (the game's, measured) still give ~60 points.
                    _trailDue = nowMs - _trailDue > 2 * TrailStepMs ? nowMs + TrailStepMs : _trailDue + TrailStepMs;
                }
                if (_hasCrash && nowMs - _crashAt < CrashQuietMs) ClearWindows();
                else Hold(nowMs, x, z);
            }
            if (_dirty && nowMs - _savedAt >= SaveEveryMs) Flush(nowMs);
        }

        /// <summary>The reading now; <paramref name="fresh"/> is whether the session's last packet is recent.</summary>
        public GForceReading Read(bool fresh, long nowMs)
        {
            var r = new GForceReading
            {
                Car = _car,
                Right = _cur.right,
                Left = _cur.left,
                Accel = _cur.accel,
                Brake = _cur.brake,
                Envelope = (float[])_cur.envelope.Clone(),
                DrivingSeconds = _cur.seconds,
                Limit = LimitOf(_cur),
            };
            r.Scale = AutoScale(r.Limit, r.DrivingSeconds);
            if (!fresh || !_hadCar || !_hasValue) return r;
            r.Valid = true;
            r.X = _x;
            r.Z = _z;
            r.Nearness = Nearness(_cur, _x, _z);
            // Straight into an array of the right size: this runs for every overlay tick.
            var count = 0;
            for (var i = 0; i < _trailCount; i++)
                if (InTrail(nowMs, _trail[(_trailStart + i) % _trail.Length])) count++;
            var trail = new GPoint[count];
            var n = 0;
            for (var i = 0; i < _trailCount && n < count; i++)
            {
                var s = _trail[(_trailStart + i) % _trail.Length];
                if (InTrail(nowMs, s)) trail[n++] = new GPoint(s.X, s.Z, (nowMs - s.T) / 1000f);
            }
            r.Trail = trail;
            return r;
        }

        private static bool InTrail(long nowMs, Sample s)
        {
            var age = (nowMs - s.T) / 1000f;
            return age <= TrailSeconds && age >= 0f;
        }

        /// <summary>Clears the records of the car in use (the box page's "Zerar os recordes deste carro") and writes them.</summary>
        public void ResetCar() => ResetCar(_car);

        /// <summary>
        /// Clears one car's records and writes them: the car the player confirmed, even when another is in use
        /// by the time he clicks (the game may change car while the question is open).
        /// </summary>
        public void ResetCar(int car)
        {
            if (car == 0) return;
            var fresh = new GForceCar { car = car };
            if (car == _car)
            {
                _cur = fresh;
                ClearWindows();
                _trailStart = _trailCount = 0;
            }
            if (car == SyntheticDrive.DemoCar) return;
            _records[car] = fresh;
            _dirty = true;
            Flush(_lastAt);
        }

        /// <summary>A copy of every car's records, the car in use included (for the app to write).</summary>
        public GForceRecords Export()
        {
            var records = new GForceRecords();
            var cars = new List<int>(_records.Keys);
            cars.Sort();
            foreach (var car in cars)
            {
                var c = _records[car];
                if (c.seconds <= 0f && LimitOf(c) <= 0f && c.right <= 0f && c.left <= 0f && c.accel <= 0f && c.brake <= 0f) continue;
                records.cars.Add(c.Copy());
            }
            return records;
        }

        /// <summary>
        /// Takes records kept before (the app's file). The car in use keeps the larger of what it learned
        /// now and what the file says.
        /// </summary>
        public void Import(GForceRecords? records)
        {
            var copy = new GForceRecords { version = records?.version ?? GForceRecords.CurrentVersion };
            if (records?.cars != null)
                foreach (var c in records.cars)
                    if (c != null) copy.cars.Add(c.Copy());
            copy.Clean();
            var live = _car != 0 && _car != SyntheticDrive.DemoCar ? _cur : null;
            _records = new Dictionary<int, GForceCar>();
            // A demo car's records, written by a build of 2026-12-11 before it was left out, are dropped.
            foreach (var c in copy.cars)
                if (c.car != SyntheticDrive.DemoCar) _records[c.car] = c;
            if (live == null) return;
            if (_records.TryGetValue(_car, out var kept))
            {
                kept.right = Math.Max(kept.right, live.right);
                kept.left = Math.Max(kept.left, live.left);
                kept.accel = Math.Max(kept.accel, live.accel);
                kept.brake = Math.Max(kept.brake, live.brake);
                for (var i = 0; i < Sectors; i++) kept.envelope[i] = Math.Max(kept.envelope[i], live.envelope[i]);
                kept.seconds = Math.Max(kept.seconds, live.seconds);
                _cur = kept;
            }
            else
            {
                _records[_car] = live;
            }
        }

        /// <summary>Writes the records if something changed since the last time (and the app closing calls it too).</summary>
        public void Flush(long nowMs = 0)
        {
            _savedAt = nowMs;
            if (!_dirty) return;
            _dirty = false;
            _store?.Save(Export());
        }

        /// <summary>The sector of the direction (x, z): of atan2(z, x), from −180° (sector 0) round to +180°.</summary>
        public static int SectorOf(float x, float z)
        {
            var u = (Math.Atan2(z, x) + Math.PI) / (2 * Math.PI);
            return Math.Max(0, Math.Min(Sectors - 1, (int)(u * Sectors)));
        }

        /// <summary>The middle of a sector, in radians of atan2(Z, X): its envelope point is (r·cos, r·sin) = (X, Z).</summary>
        public static double SectorAngle(int sector) => -Math.PI + (sector + 0.5) * 2 * Math.PI / Sectors;

        /// <summary>
        /// A scale over <paramref name="g"/> on round values: steps of 0.25 G up to 2 G, 0.5 G up to 4 G,
        /// then 1 G, kept between 0.5 and 8 G.
        /// </summary>
        public static float RoundScale(float g)
        {
            if (float.IsNaN(g)) return DefaultScale;
            var step = g <= 2f ? 0.25 : g <= 4f ? 0.5 : 1.0;
            var rounded = Math.Ceiling(g / step - 0.001) * step;
            return (float)Math.Max(0.5, Math.Min(CrashG, rounded));
        }

        /// <summary>The car's own scale: its limit × 1.1 rounded up once driven long enough, else <see cref="DefaultScale"/>.</summary>
        public static float AutoScale(float limit, float drivingSeconds) =>
            drivingSeconds < ScaleAfterSeconds || limit < NearnessMinEnvelope ? DefaultScale : RoundScale(limit * 1.1f);

        private static float LimitOf(GForceCar c)
        {
            var most = 0f;
            foreach (var v in c.envelope) most = Math.Max(most, v);
            return most;
        }

        private static float Nearness(GForceCar c, float x, float z)
        {
            if (c.seconds < NearnessAfterSeconds) return 0f;
            var combined = (float)Math.Sqrt(x * x + z * z);
            if (combined < NearnessMinG) return 0f;
            var s = SectorOf(x, z);
            var limit = Math.Max(c.envelope[s], Math.Max(c.envelope[(s + 1) % Sectors], c.envelope[(s + Sectors - 1) % Sectors]));
            return limit < NearnessMinEnvelope ? 0f : combined / limit;
        }

        /// <summary>The held rule: the 100 ms mean now, and the smallest of those means over the last 0.25 s.</summary>
        private void Hold(long nowMs, float x, float z)
        {
            _raw.Enqueue(new Sample(nowMs, x, z));
            while (_raw.Count > 0 && nowMs - _raw.Peek().T >= MeanMs) _raw.Dequeue();
            if (_raw.Count < 2) return;
            double sx = 0, sz = 0;
            foreach (var s in _raw)
            {
                sx += s.X;
                sz += s.Z;
            }
            var mx = (float)(sx / _raw.Count);
            var mz = (float)(sz / _raw.Count);
            _means.Enqueue(new Sample(nowMs, mx, mz));
            while (_means.Count > 0 && nowMs - _means.Peek().T > HoldMs) _means.Dequeue();
            if (_means.Count == 0 || nowMs - _means.Peek().T < HoldReadyMs) return;

            float right = float.MaxValue, left = float.MaxValue, accel = float.MaxValue, brake = float.MaxValue, combined = float.MaxValue;
            foreach (var m in _means)
            {
                right = Math.Min(right, m.X);
                left = Math.Min(left, -m.X);
                accel = Math.Min(accel, m.Z);
                brake = Math.Min(brake, -m.Z);
                combined = Math.Min(combined, (float)Math.Sqrt(m.X * m.X + m.Z * m.Z));
            }
            _cur.right = Math.Max(_cur.right, right);
            _cur.left = Math.Max(_cur.left, left);
            _cur.accel = Math.Max(_cur.accel, accel);
            _cur.brake = Math.Max(_cur.brake, brake);
            if (combined > 0.05f)
            {
                var sector = SectorOf(mx, mz);
                _cur.envelope[sector] = Math.Max(_cur.envelope[sector], combined);
            }
        }

        private void AddTrail(Sample s)
        {
            if (_trailCount == _trail.Length)
            {
                _trailStart = (_trailStart + 1) % _trail.Length;
                _trailCount--;
            }
            _trail[(_trailStart + _trailCount) % _trail.Length] = s;
            _trailCount++;
            // Points older than the trail's length go (the oldest first).
            while (_trailCount > 0 && s.T - _trail[_trailStart].T > (long)(TrailSeconds * 1000))
            {
                _trailStart = (_trailStart + 1) % _trail.Length;
                _trailCount--;
            }
        }

        private void Switch(int car, long nowMs)
        {
            // Written at each change of car (and the car before keeps its records in memory).
            if (_car != 0) Flush(nowMs);
            _car = car;
            if (!_records.TryGetValue(car, out var c))
            {
                c = new GForceCar { car = car };
                // The demo's made-up car ("Testar sem o jogo") is never written to the records.
                if (car != SyntheticDrive.DemoCar) _records[car] = c;
            }
            _cur = c;
            ClearWindows();
            _trailStart = _trailCount = 0;
            _hasValue = false;
            _hasCrash = false;
        }

        private void ClearWindows()
        {
            _raw.Clear();
            _means.Clear();
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
