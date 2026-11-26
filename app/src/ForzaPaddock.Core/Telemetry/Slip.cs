using System;

namespace ForzaPaddock.Core.Telemetry
{
    public enum Balance
    {
        Neutral,
        Understeer,
        Oversteer,
    }

    /// <summary>What the tyres are doing right now.</summary>
    public sealed class SlipState
    {
        public bool WheelSpin;
        public bool Lockup;
        public Balance Balance;
        /// <summary>Combined slip per wheel: 0 = full grip, above 1 = past the limit.</summary>
        public WheelSet Grip;

        public bool Any => WheelSpin || Lockup || Balance != Balance.Neutral;
    }

    /// <summary>
    /// Reads slip from the game's own normalised values: Forza documents slip ratio, slip angle and
    /// combined slip as 0 = full grip and |value| &gt; 1 = grip lost.
    /// </summary>
    /// <remarks>The margins are first guesses, to be tuned with real laps.</remarks>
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

        private static WheelSet Abs(WheelSet w) =>
            new WheelSet(Math.Abs(w.FrontLeft), Math.Abs(w.FrontRight), Math.Abs(w.RearLeft), Math.Abs(w.RearRight));
    }
}
