using System;
using ForzaPaddock.Core.Pad;
using ForzaPaddock.Core.Races;

namespace ForzaPaddock.Core.Speedo.Light
{
    /// <summary>
    /// Tells where the player is driving, for the light speedometers' three looks (the owner, 2026-12-20): free roam, a race
    /// on asphalt or one off the road; a race on both counts as off the road. The route says it when the app knows which one
    /// it is; otherwise the wheels do: the game makes them rumble on anything rough, all four at once off the road, and only
    /// one side on a kerb. The thresholds are the agent's and were not measured in the game yet.
    /// </summary>
    public sealed class LightContext
    {
        /// <summary>Seconds out of the event's clock before it counts as free roam: the clock also stops at each lap line and in the pause.</summary>
        public const double FreeAfter = 4;
        /// <summary>Seconds on rough ground, and the share of the race's driving they must be, before the race counts as off the road.</summary>
        public const double DirtAfter = 3, DirtShare = .15;
        /// <summary>Under this share it goes back to asphalt: it was one long trip over the grass.</summary>
        public const double RoadShare = .06;

        private double _last = double.NaN, _out = FreeAfter, _rough, _driven, _farthest = double.MinValue;

        public LightMode Mode { get; private set; } = LightMode.Free;

        /// <summary>The last update was the first of another race, with no free roam between the two.</summary>
        public bool NewRace { get; private set; }

        /// <param name="now">Seconds on any clock that only goes forward.</param>
        /// <param name="inEvent">The lap clock runs.</param>
        /// <param name="moving">The car moves (faster than a walk).</param>
        /// <param name="roughWheels">How many wheels the game says are on something rough.</param>
        /// <param name="known">The race's surface when the app knows its route.</param>
        /// <param name="distance">The game's count of the distance in this race: it starts again at the next one.</param>
        public LightMode Update(double now, bool inEvent, bool moving, int roughWheels, RaceSurface known = RaceSurface.Unknown, double distance = 0)
        {
            var dt = double.IsNaN(_last) ? 0 : Math.Max(0, Math.Min(.25, now - _last));
            _last = now;
            NewRace = false;
            if (!inEvent)
            {
                _out += dt;
                if (_out < FreeAfter && Mode != LightMode.Free) return Mode;
                _rough = _driven = 0;
                _farthest = double.MinValue;
                return Mode = LightMode.Free;
            }
            _out = 0;
            // Back near zero, much more than a rewind gives: the next race of a championship starts from nothing.
            NewRace = distance < _farthest - ChampionshipTracker.NewRace;
            if (NewRace)
            {
                _rough = _driven = 0;
                Mode = LightMode.Road;
                _farthest = distance;
            }
            else _farthest = Math.Max(_farthest, distance);
            if (moving)
            {
                _driven += dt;
                if (roughWheels >= 3) _rough += dt;
            }
            if (known != RaceSurface.Unknown) return Mode = known == RaceSurface.Asphalt ? LightMode.Road : LightMode.Dirt;
            if (Mode == LightMode.Free) Mode = LightMode.Road;
            if (_rough >= DirtAfter && _rough >= _driven * DirtShare) Mode = LightMode.Dirt;
            else if (Mode == LightMode.Dirt && _rough < _driven * RoadShare) Mode = LightMode.Road;
            return Mode;
        }
    }
}
