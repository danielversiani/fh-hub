using System.Collections.Generic;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>One point of the input trace.</summary>
    public struct InputSample
    {
        /// <summary>Game clock in ms.</summary>
        public uint T;
        public float Throttle, Brake, Steer, Clutch, HandBrake;
        /// <summary>The ghost's pedals at the same place on the track (ADR-0029), NaN without a ghost.</summary>
        public float GhostThrottle, GhostBrake;

        public bool HasGhost => !float.IsNaN(GhostThrottle);
    }

    /// <summary>The last seconds of pedals and steering, like the input trace of a racing sim.</summary>
    public sealed class InputTrace
    {
        private readonly InputSample[] _ring;
        private int _next;
        private int _count;

        public InputTrace(int capacity = 4096)
        {
            _ring = new InputSample[capacity];
        }

        public void Add(Packet p, GhostValues? ghost = null)
        {
            if (!p.HasCar) return;
            // The game clock going back means a new session: start a fresh trace.
            if (_count > 0 && p.TimestampMs < Latest.T) Clear();
            _ring[_next] = new InputSample
            {
                T = p.TimestampMs,
                Throttle = p.Throttle01,
                Brake = p.Brake01,
                Steer = p.Steer01,
                Clutch = p.Clutch01,
                HandBrake = p.HandBrake01,
                GhostThrottle = ghost.HasValue ? ghost.Value.Throttle : float.NaN,
                GhostBrake = ghost.HasValue ? ghost.Value.Brake : float.NaN,
            };
            _next = (_next + 1) % _ring.Length;
            if (_count < _ring.Length) _count++;
        }

        public void Clear()
        {
            _next = 0;
            _count = 0;
        }

        private InputSample Latest => _ring[(_next - 1 + _ring.Length) % _ring.Length];

        /// <summary>The samples of the last <paramref name="windowMs"/>, oldest first.</summary>
        public InputSample[] Window(uint windowMs)
        {
            if (_count == 0) return new InputSample[0];
            var end = Latest.T;
            var list = new List<InputSample>();
            for (var k = _count; k >= 1; k--)
            {
                var s = _ring[(_next - k + _ring.Length) % _ring.Length];
                if (end - s.T <= windowMs) list.Add(s);
            }
            return list.ToArray();
        }
    }
}
