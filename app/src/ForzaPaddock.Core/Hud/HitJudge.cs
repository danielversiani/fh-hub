using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Hud
{
    /// <summary>
    /// How hard a hit was (<see cref="HitJudge"/>). As the times box's option, the smallest hit that flags a lap
    /// (Leve / Média / Forte; Média by default). The order only grows: files keep the number.
    /// </summary>
    public enum HitSize
    {
        None = 0,
        Light = 1,
        Medium = 2,
        Strong = 3,
    }

    /// <summary>What <see cref="HitJudge"/> measured of the last blow it closed (for the tests and the calibration).</summary>
    public readonly struct HitReport
    {
        public readonly HitSize Size;
        /// <summary>The top speed in the quarter second before the blow, and the lowest in the window after it (km/h).</summary>
        public readonly float SpeedBefore, SpeedAfter;
        /// <summary>The biggest acceleration in the ground's plane (sideways and lengthways) and the biggest vertical one (g).</summary>
        public readonly float PeakG, PeakVerticalG;

        public HitReport(HitSize size, float before, float after, float peak, float peakVertical)
        {
            Size = size;
            SpeedBefore = before;
            SpeedAfter = after;
            PeakG = peak;
            PeakVerticalG = peakVertical;
        }

        public float Loss => SpeedBefore - SpeedAfter;
    }

    /// <summary>
    /// Wall and car hits, estimated from the Data Out (the owner, 2026-12-15: "o que invalida a volta no jogo tem que
    /// aparecer dessa forma no HUD"). The game sends no lap-invalid, dirty-lap or collision field (its FH6 field list;
    /// five open-source FH6 parsers; LapScope's notes, MIT): a lap flagged for a crash can only be guessed. Fed every
    /// packet by the <see cref="LapTracker"/>; not thread-safe (the session's lock covers it).
    /// </summary>
    /// <remarks>
    /// The rule (calibrated on the owner's raw recordings of 2026-11-16, -11-27 and -12-03, about 4 h and 38 laps):
    /// - A blow starts when the acceleration in the ground's plane (the car's sideways X and lengthways Z; Y has no
    ///   gravity and is the vertical) reaches <see cref="ArmG"/> and arrives as an impact: up by <see cref="JumpG"/>
    ///   since a packet at most <see cref="StepMs"/> before, or at <see cref="OutrightG"/> outright (packets lost on the
    ///   way). Braking and cornering stay under about 3–4 g and build up over many packets.
    /// - It is weighed <see cref="WindowMs"/> later (the game's clock): the top speed in the <see cref="BeforeMs"/> before
    ///   it against the lowest since. A blow that costs no speed (a single-packet spike) is no hit.
    /// - Never a hit: below <see cref="MinSpeedKmh"/> (a car put back on the road at a stand), a blow mostly vertical
    ///   (kerbs, bumps, the bump stops), within <see cref="AirMs"/> of the four wheels hanging (a landing; none of the
    ///   recorded landings came near the threshold, kept as LapScope's rule does), and across a gap of more than
    ///   <see cref="MaxGapMs"/> without the car (menus, a rewind, packets lost): what was open is dropped.
    /// - The size: <see cref="HitSize.Strong"/> from <see cref="StrongG"/> with <see cref="StrongLossKmh"/> lost, or from
    ///   <see cref="MediumG"/> with <see cref="HugeLossKmh"/>; <see cref="HitSize.Medium"/> from <see cref="MediumG"/>
    ///   with <see cref="MediumLossKmh"/>; <see cref="HitSize.Light"/> from <see cref="LightG"/> with
    ///   <see cref="LightLossKmh"/>. In the recordings every crash (13–93 km/h lost, 6–20 g) was Strong; a touch at
    ///   the same corner exit on five laps of one session (7–19 km/h at 6–10 g, sideways, off the kerbs) four times
    ///   Medium and once Strong; five blows of 4.7–5.3 g (two under full braking, one on the bump stops) Light, which
    ///   is why Light is not the default. No landing, kerb or ordinary braking came out as a hit.
    /// - Light scrapes that cost a few km/h stay under the thresholds: the game may flag a lap the app does not
    ///   (LapScope's open issue 27 says the same of its own rule). The smashable objects' fields
    ///   (<see cref="Packet.SmashableVelDiff"/>) are not used: whether the game flags a lap for them is not known.
    /// </remarks>
    public sealed class HitJudge
    {
        private const float G = 9.81f;

        /// <summary>The ground-plane acceleration (g) that opens a blow, when it arrives as an impact.</summary>
        public const float ArmG = 3f;
        /// <summary>The rise since the packet before (g) that makes it an impact.</summary>
        public const float JumpG = 2f;
        /// <summary>At this (g) it is an impact whatever came before (the packet before was lost or too old).</summary>
        public const float OutrightG = 8f;
        /// <summary>The peaks (g) of a light, a medium and a strong hit.</summary>
        public const float LightG = 4.5f, MediumG = 6f, StrongG = 10f;
        /// <summary>The speed lost (km/h) of a light, a medium and a strong hit; and the loss that makes a medium blow strong.</summary>
        public const float LightLossKmh = 3f, MediumLossKmh = 5f, StrongLossKmh = 10f, HugeLossKmh = 30f;
        /// <summary>The packet before counts for the rise when it came at most this long before (ms).</summary>
        public const uint StepMs = 60;
        /// <summary>A blow is weighed this long after it opened (ms, the game's clock).</summary>
        public const uint WindowMs = 300;
        /// <summary>The speed before is the top speed of this stretch before the blow (ms).</summary>
        public const uint BeforeMs = 250;
        /// <summary>No hit this soon (ms) after the four wheels hung in the air: a landing.</summary>
        public const uint AirMs = 300;
        /// <summary>A gap longer than this (ms) between packets with the car starts again.</summary>
        public const uint MaxGapMs = 250;
        /// <summary>No hit below this speed (km/h).</summary>
        public const float MinSpeedKmh = 20f;
        /// <summary>A wheel hangs (normalised suspension travel, 0 = stretched) below this.</summary>
        public const float HangingTravel = 0.03f;
        /// <summary>A blow is weighed after this many packets at the latest (a clock that stands still).</summary>
        private const int MaxWindowPackets = 96;
        private const int HistorySize = 64;

        private readonly uint[] _historyAt = new uint[HistorySize];
        private readonly float[] _historySpeed = new float[HistorySize];
        private int _historyStart, _historyCount;

        private bool _hasPrevious;
        private uint _previousAt;
        private float _previousG;
        private bool _hasAir;
        private uint _airAt;

        private bool _open;
        private uint _openAt;
        private int _openPackets;
        private float _peak, _peakVertical, _before, _low;

        /// <summary>The last blow weighed (a hit or not), or null.</summary>
        public HitReport? Last { get; private set; }

        /// <summary>The smallest hit <paramref name="smallest"/> lets flag a lap: is <paramref name="hit"/> one?</summary>
        public static bool Flags(HitSize hit, HitSize smallest) =>
            hit != HitSize.None && hit >= (smallest == HitSize.None ? HitSize.Medium : smallest);

        /// <summary>Forgets everything (a new car, the menus).</summary>
        public void Reset()
        {
            _hasPrevious = false;
            _hasAir = false;
            _open = false;
            _historyStart = 0;
            _historyCount = 0;
        }

        /// <summary>One packet; the hit a blow turned out to be when it is weighed at this packet, else None.</summary>
        public HitSize Update(Packet p)
        {
            if (!p.HasCar)
            {
                Reset();
                return HitSize.None;
            }
            var at = p.TimestampMs;
            var dt = _hasPrevious ? unchecked(at - _previousAt) : 0u;
            // A long gap, or the clock going back (a huge unsigned step): what came before says nothing about now.
            if (_hasPrevious && dt > MaxGapMs)
            {
                Reset();
                dt = 0u;
            }
            var g = (float)Math.Sqrt(p.AccelerationX * p.AccelerationX + p.AccelerationZ * p.AccelerationZ) / G;
            var vertical = Math.Abs(p.AccelerationY) / G;
            var speed = p.SpeedKmh;
            var travel = p.SuspensionTravel;
            if (Math.Max(Math.Max(travel.FrontLeft, travel.FrontRight), Math.Max(travel.RearLeft, travel.RearRight)) < HangingTravel)
            {
                _hasAir = true;
                _airAt = at;
            }

            var size = HitSize.None;
            if (_open)
            {
                _openPackets++;
                if (g > _peak) _peak = g;
                if (vertical > _peakVertical) _peakVertical = vertical;
                if (speed < _low) _low = speed;
                if (unchecked(at - _openAt) >= WindowMs || _openPackets >= MaxWindowPackets) size = Close();
            }
            else
            {
                var rise = _hasPrevious && dt <= StepMs ? g - _previousG : 0f;
                var before = Before(at, speed);
                var landing = _hasAir && unchecked(at - _airAt) <= AirMs;
                if (g >= ArmG && (rise >= JumpG || g >= OutrightG) && before >= MinSpeedKmh && !landing)
                {
                    _open = true;
                    _openAt = at;
                    _openPackets = 0;
                    _peak = g;
                    _peakVertical = vertical;
                    _before = before;
                    _low = speed;
                }
            }
            Remember(at, speed);
            _hasPrevious = true;
            _previousAt = at;
            _previousG = g;
            return size;
        }

        private HitSize Close()
        {
            _open = false;
            var size = SizeOf(_peak, _peakVertical, _before - _low);
            Last = new HitReport(size, _before, _low, _peak, _peakVertical);
            return size;
        }

        /// <summary>The size of a blow from its peaks (g) and the speed it cost (km/h).</summary>
        public static HitSize SizeOf(float peakG, float peakVerticalG, float lossKmh)
        {
            // Mostly vertical: a kerb, a bump, a landing on the bump stops.
            if (peakVerticalG >= peakG || peakG < LightG) return HitSize.None;
            if ((peakG >= StrongG && lossKmh >= StrongLossKmh) || (peakG >= MediumG && lossKmh >= HugeLossKmh)) return HitSize.Strong;
            if (peakG >= MediumG && lossKmh >= MediumLossKmh) return HitSize.Medium;
            return lossKmh >= LightLossKmh ? HitSize.Light : HitSize.None;
        }

        /// <summary>The top speed in the <see cref="BeforeMs"/> before <paramref name="at"/>, or <paramref name="now"/> with none.</summary>
        private float Before(uint at, float now)
        {
            var top = float.MinValue;
            for (var k = 0; k < _historyCount; k++)
            {
                var i = (_historyStart + k) % HistorySize;
                if (unchecked(at - _historyAt[i]) <= BeforeMs && _historySpeed[i] > top) top = _historySpeed[i];
            }
            return top == float.MinValue ? now : top;
        }

        private void Remember(uint at, float speed)
        {
            // Drop what is too old for the window before; the oldest goes when it is full.
            while (_historyCount > 0 && unchecked(at - _historyAt[_historyStart]) > BeforeMs)
            {
                _historyStart = (_historyStart + 1) % HistorySize;
                _historyCount--;
            }
            if (_historyCount == HistorySize)
            {
                _historyStart = (_historyStart + 1) % HistorySize;
                _historyCount--;
            }
            var end = (_historyStart + _historyCount) % HistorySize;
            _historyAt[end] = at;
            _historySpeed[end] = speed;
            _historyCount++;
        }
    }
}
