using System.Collections.Generic;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>The kinds of box a preset can hold.</summary>
    public enum BoxKind
    {
        Delta,
        Inputs,
        Tyres,
        Slip,
        Car,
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
        public SlipState Slip = new SlipState();
        /// <summary>The last slip that happened, for the moments the box stays up after it.</summary>
        public SlipState LastSlip = new SlipState();
        /// <summary>A slip happened in the last moments, so the slip box stays up a little.</summary>
        public bool SlipRecently;
        /// <summary>The car changed a few seconds ago.</summary>
        public bool CarJustChanged;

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
            if (!f.Driving) return false;
            switch (kind)
            {
                case BoxKind.Delta:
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
        public const long SlipHoldMs = 1500;
        public const long CarShowMs = 8000;

        private readonly LapTracker _laps;
        private readonly InputTrace _trace = new InputTrace();
        private readonly Queue<long> _arrivals = new Queue<long>();
        private Packet? _last;
        private long _lastAt;
        private SlipState _slip = new SlipState();
        private SlipState _lastSlip = new SlipState();
        private long _slipAt = long.MinValue / 2;
        private long _carChangedAt = long.MinValue / 2;
        private int _carOrdinal;

        public TelemetrySession(IReferenceStore? store = null)
        {
            _laps = new LapTracker(store);
        }

        public LapTracker Laps => _laps;

        public void Update(Packet p, long nowMs)
        {
            _last = p;
            _lastAt = nowMs;
            _arrivals.Enqueue(nowMs);
            while (_arrivals.Count > 0 && nowMs - _arrivals.Peek() > 1000) _arrivals.Dequeue();

            _laps.Update(p);
            _trace.Add(p);
            _slip = SlipAnalyzer.Analyze(p);
            if (_slip.Any)
            {
                _slipAt = nowMs;
                _lastSlip = _slip;
            }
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
                LastSlip = _lastSlip,
                SlipRecently = nowMs - _slipAt <= SlipHoldMs,
                CarJustChanged = nowMs - _carChangedAt <= CarShowMs,
            };
        }
    }
}
