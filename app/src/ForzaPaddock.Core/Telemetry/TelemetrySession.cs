using System.Collections.Generic;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Speedo;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>The kinds of box a preset can hold.</summary>
    public enum BoxKind
    {
        Delta,
        /// <summary>The ghost of the delta's reference seen from above (a radar), alone or with the bar.</summary>
        Radar,
        Inputs,
        Tyres,
        Slip,
        Car,
        /// <summary>A context box: the Forza Paddock's tunes for the car on a car or tune screen.</summary>
        Tunes,
        /// <summary>A context box: the car on screen, the tune on it and the player's notes.</summary>
        CarNotes,
        /// <summary>The configurable speedometer (its look is a <see cref="SpeedoDesign"/>).</summary>
        Speedometer,
    }

    /// <summary>Everything the boxes draw, taken at one moment.</summary>
    public sealed class Frame
    {
        public Packet? Packet;
        /// <summary>A packet arrived in the last second.</summary>
        public bool Fresh;
        public int PacketsPerSecond;
        public DeltaState Delta = DeltaState.None;
        public InputSample[] Trace = new InputSample[0];
        /// <summary>The tyres right now (any small slide shows here).</summary>
        public SlipState Slip = new SlipState();
        /// <summary>What the slip box warns about now: only slides worth it (see <see cref="SlipJudge"/>).</summary>
        public SlipState SlipAlert = new SlipState();
        /// <summary>The last warning, for the moments the box stays up after it.</summary>
        public SlipState LastSlip = new SlipState();
        /// <summary>A warning came in the last moments, so the slip box stays up a little.</summary>
        public bool SlipRecently;
        /// <summary>The car changed a few seconds ago.</summary>
        public bool CarJustChanged;
        /// <summary>What the screen shows, read by OCR in the menus (null when not read).</summary>
        public ScreenContext? Screen;
        /// <summary>The car's name and its likely tune, when the app knows them (the car box).</summary>
        public Garage.CarInfo? Car;
        /// <summary>The speedometer's reading from the last packet.</summary>
        public SpeedoReading Speedo = new SpeedoReading();

        public bool Driving => Fresh && Packet != null && Packet.HasCar;
    }

    /// <summary>
    /// When each box shows by itself, once a preset is loaded (ADR-0025). These are the first rules
    /// of the prototype, to be adjusted with the owner.
    /// </summary>
    public static class BoxRules
    {
        public static bool ShouldShow(BoxKind kind, Frame f)
        {
            // Context boxes follow the screen, not the driving. On a car list, only for a car the site
            // knows: another screen with a lime frame and a year in it must not bring the box up.
            if (kind == BoxKind.Tunes)
            {
                var s = f.Screen;
                return s != null && s.Info.Kind != ScreenKind.None &&
                       (s.Info.Kind == ScreenKind.Tunes || s.Car != null || !s.CatalogLoaded);
            }
            if (kind == BoxKind.CarNotes) return f.Screen != null && f.Screen.Info.Kind != ScreenKind.None && f.Screen.Car != null;
            if (!f.Driving) return false;
            switch (kind)
            {
                case BoxKind.Delta:
                case BoxKind.Radar:
                    return f.Delta.InEvent;
                case BoxKind.Slip:
                    return f.SlipRecently;
                case BoxKind.Car:
                    return f.CarJustChanged || f.Packet!.SpeedKmh < 3f;
                default:
                    return true;
            }
        }
    }

    /// <summary>Turns the stream of packets into what the boxes show. Not thread-safe: lock around it.</summary>
    public sealed class TelemetrySession
    {
        public const uint TraceWindowMs = 8000;
        public const long FreshMs = 1000;
        public const long SlipHoldMs = 2000;
        public const long CarShowMs = 8000;

        private readonly LapTracker _laps;
        private readonly InputTrace _trace = new InputTrace();
        private readonly SlipJudge _judge = new SlipJudge();
        private readonly SpeedoTracker _speedo;
        private readonly Queue<long> _arrivals = new Queue<long>();
        private Packet? _last;
        private long _lastAt;
        private SlipState _slip = new SlipState();
        private SlipState _alert = new SlipState();
        private SlipState _lastSlip = new SlipState();
        private long _slipAt = long.MinValue / 2;
        private long _carChangedAt = long.MinValue / 2;
        private int _carOrdinal;

        /// <param name="engines">Where the speedometer keeps the learned engine curves (none in the tests).</param>
        public TelemetrySession(IReferenceStore? store = null, IEngineStore? engines = null)
        {
            _speedo = new SpeedoTracker(engines);
            _laps = new LapTracker(store);
        }

        public LapTracker Laps => _laps;

        /// <summary>The speedometer's lights and gear changes (its thresholds can be set per car).</summary>
        public SpeedoTracker Speedo => _speedo;

        /// <summary>When the slip box warns (its sensitivity and kinds can be set).</summary>
        public SlipJudge Slip => _judge;

        /// <summary>The last car driven (a packet with a car), or null: its number, class and PI.</summary>
        public Packet? LastCar { get; private set; }

        public void Update(Packet p, long nowMs)
        {
            _last = p;
            _lastAt = nowMs;
            _arrivals.Enqueue(nowMs);
            while (_arrivals.Count > 0 && nowMs - _arrivals.Peek() > 1000) _arrivals.Dequeue();

            _laps.Update(p);
            _trace.Add(p);
            _speedo.Update(p, nowMs);
            _slip = SlipAnalyzer.Analyze(p);
            _alert = _judge.Update(p, nowMs, _slip);
            if (_alert.Any)
            {
                _slipAt = nowMs;
                _lastSlip = _alert;
            }
            if (p.HasCar) LastCar = p;
            if (p.HasCar && p.CarOrdinal != _carOrdinal)
            {
                _carOrdinal = p.CarOrdinal;
                _carChangedAt = nowMs;
            }
        }

        public Frame Snapshot(long nowMs)
        {
            while (_arrivals.Count > 0 && nowMs - _arrivals.Peek() > 1000) _arrivals.Dequeue();
            var fresh = _last != null && nowMs - _lastAt <= FreshMs;
            return new Frame
            {
                Packet = _last,
                Fresh = fresh,
                PacketsPerSecond = _arrivals.Count,
                Delta = fresh ? _laps.State : DeltaState.None,
                Trace = _trace.Window(TraceWindowMs),
                Slip = _slip,
                SlipAlert = _alert,
                LastSlip = _lastSlip,
                SlipRecently = nowMs - _slipAt <= SlipHoldMs,
                CarJustChanged = nowMs - _carChangedAt <= CarShowMs,
                Speedo = _speedo.Reading.Clone(),
            };
        }
    }
}
