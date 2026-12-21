using System;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>The one thing the slip box's card says first.</summary>
    public enum SlipVerdict { None, Lockup, Oversteer, Understeer, WheelSpin }

    /// <summary>What an end of the car (or a wheel) is doing with its grip.</summary>
    public enum GripState { Holding, Limit, Sliding }

    /// <summary>
    /// The slip box's reading in words (the owner, 2026-12-19, of the first card: "não ficou muito otimizada pra melhor leitura
    /// do que está acontecendo com o carro"): what happened, which end of the car and to which side, from what the box
    /// warns about (<see cref="SlipState"/>).
    /// </summary>
    public static class SlipStory
    {
        /// <summary>The classic tyres box's limits: near the limit past this, past it at 1.</summary>
        public const float NearLimit = 0.8f;
        /// <summary>The combined slip at the end of the meters: the limit falls at two thirds, as in the classic grip bar.</summary>
        public const float MeterTo = 1.5f;
        /// <summary>Under this angle (degrees) the side is told by the corner, and no degrees are written.</summary>
        public const float MinAngle = 2f;
        private const float MinSideG = 0.15f;

        /// <summary>A locked wheel first (it is what to let go of), then the balance, then wheelspin. What else goes on at the same time: <see cref="Has"/>.</summary>
        public static SlipVerdict Verdict(SlipState s) =>
            s.Lockup ? SlipVerdict.Lockup
            : s.Balance == Balance.Oversteer ? SlipVerdict.Oversteer
            : s.Balance == Balance.Understeer ? SlipVerdict.Understeer
            : s.WheelSpin ? SlipVerdict.WheelSpin : SlipVerdict.None;

        /// <summary>Whether a warning is on, the verdict or not: the card says every one of them, as the classic box does.</summary>
        public static bool Has(SlipState s, SlipVerdict warning)
        {
            switch (warning)
            {
                case SlipVerdict.Lockup: return s.Lockup;
                case SlipVerdict.Oversteer: return s.Balance == Balance.Oversteer;
                case SlipVerdict.Understeer: return s.Balance == Balance.Understeer;
                case SlipVerdict.WheelSpin: return s.WheelSpin;
                default: return !s.Any;
            }
        }

        public static GripState StateOf(float slip) => slip > SlipAnalyzer.Limit ? GripState.Sliding : slip > NearLimit ? GripState.Limit : GripState.Holding;

        /// <summary>An end's slip: the mean of its two tyres, as the judge reads the balance; the worse one when a wheel spins or locks.</summary>
        public static float Axle(SlipState s, bool front)
        {
            var left = front ? s.Grip.FrontLeft : s.Grip.RearLeft;
            var right = front ? s.Grip.FrontRight : s.Grip.RearRight;
            var verdict = Verdict(s);
            return verdict == SlipVerdict.Lockup || verdict == SlipVerdict.WheelSpin ? Math.Max(left, right) : (left + right) / 2f;
        }

        /// <summary>
        /// The side the sliding end goes to: +1 right, −1 left, 0 not known. The tail goes the other way from the nose; a
        /// sliding front runs to the outside of the corner.
        /// </summary>
        public static int Side(SlipState s)
        {
            var verdict = Verdict(s);
            if (verdict != SlipVerdict.Oversteer && verdict != SlipVerdict.Understeer) return 0;
            if (verdict == SlipVerdict.Oversteer && Math.Abs(s.Angle) >= MinAngle) return s.Angle > 0f ? -1 : 1;
            return Math.Abs(s.SideG) < MinSideG ? 0 : s.SideG > 0f ? -1 : 1;
        }

        /// <summary>
        /// The wheels the verdict is about, one bit each (1 front left, 2 front right, 4 rear left, 8 rear right): the ones
        /// spinning or locked; an end for the balance. With no wheel past the limit any more, the driven ones (wheelspin) or
        /// the front ones (a lock).
        /// </summary>
        /// <param name="drivetrain">0 front, 1 rear, 2 all (<see cref="Packet.DrivetrainType"/>).</param>
        public static int Wheels(SlipState s, int drivetrain)
        {
            switch (Verdict(s))
            {
                case SlipVerdict.Understeer: return 3;
                case SlipVerdict.Oversteer: return 12;
                case SlipVerdict.None: return 0;
            }
            var wheels = Past(s.Ratio, s.Lockup);
            if (wheels != 0) return wheels;
            return s.Lockup || drivetrain == 0 ? 3 : drivetrain == 1 ? 12 : 15;
        }

        /// <summary>The wheels locked, or spinning, by their slip ratio: one bit each.</summary>
        internal static int Past(WheelSet ratio, bool locked)
        {
            var wheels = 0;
            for (var i = 0; i < 4; i++)
                if (locked ? ratio[i] < -SlipAnalyzer.Limit : ratio[i] > SlipAnalyzer.Limit) wheels |= 1 << i;
            return wheels;
        }

        /// <summary>How hard the worst wheel locks, or spins.</summary>
        internal static float Worst(WheelSet ratio, bool locked)
        {
            var worst = 0f;
            for (var i = 0; i < 4; i++) worst = Math.Max(worst, locked ? -ratio[i] : ratio[i]);
            return worst;
        }
    }

    /// <summary>
    /// The last warning as the slip box keeps showing it for a moment: the slide at its worst, not at its last instant, when
    /// the tyres already grip again (2026-12-19, for the card; what the classic box shows of it is the same as before).
    /// It also keeps which wheels lock or spin while the warning is on: the judge lets go of a warning only a moment after
    /// the wheels grip again (<see cref="SlipJudge.Merge"/>), and a rear lock must not be told as the front's meanwhile.
    /// Not thread-safe: the session is locked around it.
    /// </summary>
    public sealed class SlipHold
    {
        private bool _on;
        /// <summary>The ratios when a wheel was last past the limit in this warning; null before one was.</summary>
        private WheelSet? _locked, _spinning;

        public SlipState Last { get; private set; } = new SlipState();

        /// <param name="alert">The warning now; its <see cref="SlipState.Ratio"/> is replaced by the last one that tells the wheels, when this one no longer does.</param>
        public void Step(SlipState alert)
        {
            _locked = alert.Lockup ? SlipStory.Past(alert.Ratio, true) != 0 ? alert.Ratio : _locked : null;
            _spinning = alert.WheelSpin ? SlipStory.Past(alert.Ratio, false) != 0 ? alert.Ratio : _spinning : null;
            if (!alert.Any)
            {
                _on = false;
                return;
            }
            alert.Ratio = (alert.Lockup ? _locked : _spinning) ?? alert.Ratio;
            var before = Last;
            var same = _on && before.Balance == alert.Balance && before.WheelSpin == alert.WheelSpin && before.Lockup == alert.Lockup;
            _on = true;
            Last = alert.Copy();
            if (!same) return;
            if (before.Grip.Max > alert.Grip.Max)
            {
                Last.Grip = before.Grip;
                Last.SideG = before.SideG;
            }
            if (SlipStory.Worst(before.Ratio, alert.Lockup) > SlipStory.Worst(alert.Ratio, alert.Lockup)) Last.Ratio = before.Ratio;
            if (Math.Abs(before.Angle) > Math.Abs(alert.Angle)) Last.Angle = before.Angle;
        }
    }
}
