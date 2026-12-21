using System;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// Where a slip effect is (ADR-0039 proposal, the owner's test build of 2026-12-17): nothing, a weak warning
    /// in taps before the tyre lets go, or the tyre gone ("perdeu"), felt strong and steady.
    /// </summary>
    public enum SlipStage : byte
    {
        None,
        Warn,
        Lost,
    }

    /// <summary>
    /// The words the Xbox page shows for a sensitivity (0 = only when it is lost, 100 = well before the limit). The
    /// cut points depend on the effect (<see cref="SlipScale.Band"/>): the lock has no "at the limit" band.
    /// </summary>
    public enum SlipBand
    {
        /// <summary>0: «Só quando trava/patina/sai».</summary>
        OnlyWhenLost,
        /// <summary>Lock 1–20, slides 1–9: «Só bem perto de travar/patinar/sair».</summary>
        RightBefore,
        /// <summary>Lock 21–50, slides 26–55: «Um pouco antes».</summary>
        ABitBefore,
        /// <summary>Slides 10–25 (the line on the grip's plateau, 1.2): «No limite do pneu».</summary>
        AtTheLimit,
        /// <summary>Lock 51–100, slides 56–100: «Antes do limite».</summary>
        BeforeTheLimit,
    }

    /// <summary>
    /// What the four Xbox slip effects read from a packet, and when each may count at all. The lock and the spin read
    /// the slip ratio (the wheel turning slower or faster than the car), not the combined slip the effects read until
    /// beta 5: that one also carries the tyre sliding sideways, so "the brake slipping" fired in almost every corner
    /// entry without a wheel locking. Understeer and oversteer read the sideways slip only, so a straight-line lock or
    /// spin is never a slide.
    /// </summary>
    public static class SlipSignals
    {
        /// <summary>Below this the brake effect does not count (parking, a crawl).</summary>
        public const float LockMinKmh = 10f;
        /// <summary>Below this the spin effect does not count (a launch from a standstill spins by design).</summary>
        public const float SpinMinKmh = 5f;
        /// <summary>The spin effect counts only with the brake off (left-foot braking against the throttle is not a spin).</summary>
        public const float SpinMaxBrake = 0.03f;
        /// <summary>A pulled handbrake: a rear lock or a rear slide is then on purpose (drift, a tight corner).</summary>
        public const float HandbrakeOn = 0.1f;
        /// <summary>
        /// One axle slides "more" than the other when the other is at most this share of it: both axles sliding alike
        /// is a four-wheel drift, neither understeer nor oversteer.
        /// </summary>
        public const float SlideMargin = 0.65f;

        /// <summary>How much a front wheel locks, as a positive number (0 when neither is slower than the car).</summary>
        public static float LockFront(Packet p)
        {
            var r = p.TireSlipRatio;
            return Positive(Math.Max(-r.FrontLeft, -r.FrontRight));
        }

        /// <summary>How much a rear wheel locks, as a positive number; 0 with the handbrake pulled.</summary>
        public static float LockRear(Packet p)
        {
            if (p.HandBrake01 >= HandbrakeOn) return 0f;
            var r = p.TireSlipRatio;
            return Positive(Math.Max(-r.RearLeft, -r.RearRight));
        }

        /// <summary>
        /// How much a driven wheel spins, as a positive number: the fronts on a front-wheel drive (0), the rears on a
        /// rear-wheel drive (1), all four on four-wheel drive (2) and on anything the game might add.
        /// </summary>
        public static float Spin(Packet p) => Positive(SlipAnalyzer.DrivenSpin(p));

        /// <summary>The fronts' sideways slip (the mean of both), when the rears slide at most <see cref="SlideMargin"/> of it; else 0.</summary>
        public static float Understeer(Packet p)
        {
            var a = p.TireSlipAngle;
            var front = (Math.Abs(a.FrontLeft) + Math.Abs(a.FrontRight)) / 2f;
            var rear = (Math.Abs(a.RearLeft) + Math.Abs(a.RearRight)) / 2f;
            return rear <= SlideMargin * front ? Positive(front) : 0f;
        }

        /// <summary>
        /// The rears' sideways slip (the mean of both), when the fronts slide at most <see cref="SlideMargin"/> of it
        /// and the handbrake is not pulled; else 0.
        /// </summary>
        public static float Oversteer(Packet p)
        {
            if (p.HandBrake01 >= HandbrakeOn) return 0f;
            var a = p.TireSlipAngle;
            var front = (Math.Abs(a.FrontLeft) + Math.Abs(a.FrontRight)) / 2f;
            var rear = (Math.Abs(a.RearLeft) + Math.Abs(a.RearRight)) / 2f;
            return front <= SlideMargin * rear ? Positive(rear) : 0f;
        }

        /// <summary>The brake effect counts: on, the brake down at least its setting, and moving.</summary>
        public static bool LockGate(Packet p, FeelSetting s) =>
            p.HasCar && s.Use > 0f && Pressed(p.Brake01, s.pedal) && p.SpeedKmh >= LockMinKmh;

        /// <summary>The spin effect counts: on, the throttle down at least its setting, the brake off, and moving.</summary>
        public static bool SpinGate(Packet p, FeelSetting s) =>
            p.HasCar && s.Use > 0f && Pressed(p.Throttle01, s.pedal) && p.Brake01 < SpinMaxBrake && p.SpeedKmh >= SpinMinKmh;

        /// <summary>Understeer or oversteer counts: on, and fast enough for a slide to mean anything (29 km/h, the slip box's).</summary>
        public static bool SlideGate(Packet p, FeelSetting s) =>
            p.HasCar && s.Use > 0f && p.Speed >= SlipAnalyzer.BalanceMinSpeed;

        /// <summary>The pedal is down at least <paramref name="from"/> (and at all): the rule the slip effects always had.</summary>
        public static bool Pressed(float pedal, float from) => pedal > 0f && pedal >= from;

        private static float Positive(float v) => float.IsNaN(v) || v < 0f ? 0f : v;
    }

    /// <summary>
    /// The lines of the four slip effects. Each has a fixed "perdeu" P, where the tyre is gone: a wheel locked (turning
    /// at about 60% of the car's speed) or spinning (about 14% faster), or an axle past the end of its sideways grip.
    /// The player only picks how early the weak warning comes, the sensitivity s (0–100, stored 0–1): 0 never warns.
    /// On the slides (spin, understeer, oversteer) 10 warns from the start of the grip's plateau (1.2) and 100 from
    /// about 70% of the sideways grip (0.4), following the grip curve measured on the owner's recordings. On the lock
    /// the rear warns first, since it is the axle that locks (117 of the 124 locks recorded), and the front a whole
    /// point later. Second round of the ADR-0039 test (2026-12-17, evening): the first round's lines, P^(1 − s/50)
    /// and then 0.4^((s − 50)/50), sat a step from "perdeu" at 30, and the owner felt the warning only from 80 up.
    /// The numbers come from under an hour of four AWD class-A cars: to be checked in the game.
    /// </summary>
    public static class SlipScale
    {
        /// <summary>A wheel locked: the slip box's lock limit (3).</summary>
        public const float LockLost = SlipJudge.LockLimit;
        /// <summary>A driven wheel spinning: the slip box's spin limit (1.5).</summary>
        public const float SpinLost = SlipJudge.SpinLimit;
        /// <summary>An axle sliding past the end of its sideways grip.</summary>
        public const float SlideLost = 1.5f;
        /// <summary>The sensitivity of a file or an effect that never had one: a little before it is lost (the agent's suggestion).</summary>
        public const float DefaultSens = 0.3f;
        /// <summary>Below this sensitivity a slide's line runs straight from "perdeu" down to <see cref="PlateauLine"/>.</summary>
        public const float PlateauSens = 10f;
        /// <summary>Where the sideways grip's plateau starts: the slide line at sensitivity 10, "at the tyre's limit".</summary>
        public const float PlateauLine = 1.2f;
        /// <summary>The share of the sideways grip in use at the slide line at sensitivity 100 (70%).</summary>
        public const float FarGrip = 0.7f;
        /// <summary>The front's lock line is never above this: it stays flat here up to sensitivity 28.</summary>
        public const float LockFrontTop = 2.85f;

        // The share of the sideways grip in use → the slip angle where it is reached, measured on the owner's
        // recordings (ADR-0039): the plateau starts at 1.2, about 70% of the grip is at 0.4.
        private static readonly float[] GripKnots = { 0.60f, 0.70f, 0.81f, 0.88f, 0.915f, 0.94f, 0.965f, 0.985f, 1.00f };
        private static readonly float[] SlipKnots = { 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.80f, 0.90f, 1.00f, 1.20f };

        /// <summary>An effect's sensitivity, 0–1 (<see cref="DefaultSens"/> when never set).</summary>
        public static float SensOf(FeelSetting s)
        {
            var v = s.sens;
            return v.HasValue && !float.IsNaN(v.Value) ? Math.Max(0f, Math.Min(1f, v.Value)) : DefaultSens;
        }

        /// <summary>
        /// Where the warning starts for a slide (the spin, understeer, oversteer; "perdeu" 1.5) at sensitivity
        /// <paramref name="sens"/> (0–1): never (positive infinity) at 0; from 1 to 9 a straight line from 1.5 down to
        /// the plateau's start, 1.2, at 10; from 10 to 100 the slip where a share of the sideways grip is in use, 100%
        /// at 10 down to 70% at 100 in a straight line (<see cref="GripToSlip"/>): 1.35 at 5, 0.99 at 15, 0.91 at 20,
        /// 0.77 at 30, 0.58 at 50, 0.46 at 80, 0.40 at 100. Never higher as s grows. The spin reads the same line
        /// (its "perdeu" is the same 1.5; should that move, this line scales with it).
        /// </summary>
        public static float SlideWarnLine(float sens)
        {
            var s = Hundred(sens);
            if (s <= 0f) return float.PositiveInfinity;
            if (s < PlateauSens) return SlideLost + (PlateauLine - SlideLost) * s / PlateauSens;
            return GripToSlip(1f - (1f - FarGrip) * (s - PlateauSens) / (100f - PlateauSens));
        }

        /// <summary>
        /// The slip angle at which a share of the sideways grip (<paramref name="grip"/>, 0–1) is in use: a straight
        /// line between the measured knots (60% at 0.3, 70% at 0.4, 81% at 0.5, 88% at 0.6, 91.5% at 0.7, 94% at 0.8,
        /// 96.5% at 0.9, 98.5% at 1.0, 100% at 1.2), held at the ends.
        /// </summary>
        public static float GripToSlip(float grip)
        {
            if (float.IsNaN(grip) || grip <= GripKnots[0]) return SlipKnots[0];
            for (var i = 1; i < GripKnots.Length; i++)
            {
                if (grip > GripKnots[i]) continue;
                var share = (grip - GripKnots[i - 1]) / (GripKnots[i] - GripKnots[i - 1]);
                return SlipKnots[i - 1] + (SlipKnots[i] - SlipKnots[i - 1]) * share;
            }
            return SlipKnots[SlipKnots.Length - 1];
        }

        /// <summary>
        /// The rear wheels' warning line for the brake, 0.8 + 1.8·(1 − s/100)^1.6 (2.32 at 10, 1.82 at 30, 1.39 at 50,
        /// 0.94 at 80, 0.80 at 100): the rear warns first, because it is the axle that locks (117 of the 124 locks
        /// recorded; ADR-0039 question E2, option d, waiting for the owner's word). Never (positive infinity) at 0.
        /// </summary>
        public static float LockRearLine(float sens)
        {
            var s = Hundred(sens);
            if (s <= 0f) return float.PositiveInfinity;
            return 0.8f + 1.8f * (float)Math.Pow(1.0 - s / 100.0, 1.6);
        }

        /// <summary>
        /// The front wheels' warning line for the brake: the rear's plus 1.0, never above <see cref="LockFrontTop"/>
        /// (2.85 up to 28, 2.82 at 30, 2.39 at 50, 1.94 at 80, 1.80 at 100). Never (positive infinity) at 0.
        /// </summary>
        public static float LockFrontLine(float sens)
        {
            var rear = LockRearLine(sens);
            return float.IsInfinity(rear) ? rear : Math.Min(LockFrontTop, rear + 1f);
        }

        /// <summary>
        /// How far a warning has gone, 0 at its line to 1 at "perdeu", on a log scale (each step multiplies the slip):
        /// ln(v/W) / ln(P/W), 0–1. 0 with no line.
        /// </summary>
        public static float Progress(float value, float line, float lost)
        {
            if (float.IsNaN(value) || !(line > 0f) || float.IsInfinity(line) || value <= line) return 0f;
            if (lost <= line * 1.0001f) return 1f;
            var x = Math.Log(value / line) / Math.Log(lost / line);
            return (float)Math.Max(0.0, Math.Min(1.0, x));
        }

        /// <summary>
        /// The words for a sensitivity (0–1), in the page's bands. The lock: 0, 1–20, 21–50 and 51–100 (no "at the
        /// limit": its scale was not measured in grip). The slides (spin, understeer, oversteer): 0, 1–9, 10–25 (the
        /// line on the grip's plateau, 1.2: at the tyre's limit), 26–55 and 56–100.
        /// </summary>
        public static SlipBand Band(XboxEffect effect, float sens)
        {
            var s = Rounded(sens);
            if (s <= 0) return SlipBand.OnlyWhenLost;
            if (effect == XboxEffect.BrakeLock)
            {
                if (s <= 20) return SlipBand.RightBefore;
                if (s <= 50) return SlipBand.ABitBefore;
                return SlipBand.BeforeTheLimit;
            }
            if (s <= 9) return SlipBand.RightBefore;
            if (s <= 25) return SlipBand.AtTheLimit;
            if (s <= 55) return SlipBand.ABitBefore;
            return SlipBand.BeforeTheLimit;
        }

        /// <summary>
        /// For understeer and oversteer from 10 up: about how much of the sideways grip is in use when the warning
        /// starts, in steps of 5 (100 at 10, 95 at 20 and 30, 90 at 40, 85 at 50 and 60, 80 at 70, 75 at 80 and 90,
        /// 70 at 100: a straight line, 100 − 30·(s − 10)/90). Null below 10, where the line is past the plateau's start.
        /// </summary>
        public static int? GripPercent(float sens)
        {
            var s = Rounded(sens);
            if (s < PlateauSens) return null;
            var x = 100.0 - 100.0 * (1.0 - FarGrip) * (s - PlateauSens) / (100.0 - PlateauSens);
            return (int)(Math.Round(x / 5.0, MidpointRounding.AwayFromZero) * 5.0);
        }

        /// <summary>The sensitivity as the page shows it, 0–100.</summary>
        public static int Rounded(float sens) => (int)Math.Round(Hundred(sens), MidpointRounding.AwayFromZero);

        private static float Hundred(float sens) => float.IsNaN(sens) ? 0f : 100f * Math.Max(0f, Math.Min(1f, sens));
    }

    /// <summary>
    /// One slip effect's stage, packet by packet, on time rather than packet counts so it behaves the same from 60 to
    /// 100 packets a second. Deterministic: time comes in. Allocates nothing per packet.
    /// </summary>
    /// <remarks>
    /// "Perdeu" starts when at least <see cref="LostNeeds"/> of the last <see cref="LostOf"/> readings are at P or
    /// past, the first of them at least <see cref="LostSpanMs"/> before the latest: the wheel often passes the point
    /// and comes back several times in 10–20 ms touches, and this joins that back-and-forth while one lone touch is
    /// ignored. Once lost it lasts at least the minimum (a motor needs some tens of milliseconds to spin up) and ends
    /// only after <see cref="BridgeMs"/> below <see cref="EndShare"/> of P (short dips are joined), or at once when
    /// its gate closes (the pedal let go, too slow, no car). The warning reads the last few readings with its gate
    /// open (at least <see cref="WarnNeeds"/> of them): on a trigger the top of the last <see cref="TriggerMeanOf"/>,
    /// on a grip the mean of the last <see cref="GripMeanOf"/>. It comes on at its line and goes off below
    /// <see cref="WarnOffShare"/> of it, but not before its minimum (<see cref="TriggerMinWarnMs"/>,
    /// <see cref="GripMinWarnMs"/>): in the first round half the warnings lasted under 0.1 s and were never felt. The
    /// minimum does not survive the gate closing or a stale gap, and "perdeu" always wins.
    /// </remarks>
    public sealed class SlipWatch
    {
        public const int LostOf = 5;
        public const int LostNeeds = 3;
        public const long LostSpanMs = 20;
        public const long BridgeMs = 80;
        public const float EndShare = 0.9f;
        public const float WarnOffShare = 0.9f;
        /// <summary>A trigger effect, once lost, lasts at least this long.</summary>
        public const long TriggerMinLostMs = 120;
        /// <summary>A grip effect, once lost, lasts at least this long (the heavier motors spin up slower).</summary>
        public const long GripMinLostMs = 200;
        /// <summary>
        /// The warning's window on a trigger effect, in readings; it reads the window's top, not its mean: a lock or a
        /// spin comes in 10–20 ms touches that a mean of five diluted below the line.
        /// </summary>
        public const int TriggerMeanOf = 3;
        /// <summary>The warning's mean on a grip effect, in readings (a slide builds slower than a lock).</summary>
        public const int GripMeanOf = 8;
        /// <summary>
        /// The warning comes on only once this many readings are in since its gate opened (or the whole window, if
        /// shorter): with the brake hovering around its pedal setting, each press starts a new window, and a reading
        /// alone would otherwise start a whole tap, which always finishes.
        /// </summary>
        public const int WarnNeeds = 3;
        /// <summary>A trigger's warning, once on, stays at least this long (unless its gate closes or it is lost).</summary>
        public const long TriggerMinWarnMs = 370;
        /// <summary>A grip's warning, once on, stays at least this long (the heavier motors need longer to be felt).</summary>
        public const long GripMinWarnMs = 420;
        /// <summary>Readings further apart than this do not join up (a pause, a lost connection): it starts afresh.</summary>
        public const long StaleMs = 250;

        private const long NoTime = long.MinValue;

        private readonly float _lost;
        private readonly long _minLostMs, _minWarnMs;
        private readonly bool _useMax;
        private readonly float[] _front, _rear;
        private readonly float[] _recent = new float[LostOf];
        private readonly long[] _recentAt = new long[LostOf];
        private int _count, _next, _recentCount, _recentNext;
        private long _lastAt = NoTime, _lostAt = NoTime, _belowAt = NoTime, _warnAt = NoTime;
        private bool _warn;

        /// <param name="lost">"Perdeu", P.</param>
        /// <param name="meanOf">The warning's window, in readings.</param>
        /// <param name="minLostMs">How long "perdeu" lasts at least.</param>
        /// <param name="useMax">The warning reads the window's top instead of its mean.</param>
        /// <param name="minWarnMs">How long the warning stays at least, once on.</param>
        public SlipWatch(float lost, int meanOf, long minLostMs, bool useMax = false, long minWarnMs = 0)
        {
            _lost = lost;
            _minLostMs = Math.Max(0, minLostMs);
            _minWarnMs = Math.Max(0, minWarnMs);
            _useMax = useMax;
            var n = Math.Max(1, meanOf);
            _front = new float[n];
            _rear = new float[n];
        }

        /// <summary>A watch for a trigger effect (the lock, the spin): the top of the last three readings, a 370 ms minimum.</summary>
        public static SlipWatch Trigger(float lost) => new SlipWatch(lost, TriggerMeanOf, TriggerMinLostMs, useMax: true, minWarnMs: TriggerMinWarnMs);

        /// <summary>A watch for a grip effect (understeer, oversteer): the mean of the last eight readings, a 420 ms minimum.</summary>
        public static SlipWatch Grip(float lost) => new SlipWatch(lost, GripMeanOf, GripMinLostMs, useMax: false, minWarnMs: GripMinWarnMs);

        /// <summary>"Perdeu", P.</summary>
        public float Lost => _lost;

        /// <summary>The stage after the last reading.</summary>
        public SlipStage Stage { get; private set; }

        /// <summary>While warning: how far the warning has gone, 0–1 (the larger of front and rear); else 0.</summary>
        public float Progress { get; private set; }

        /// <summary>Back to nothing, with no reading remembered.</summary>
        public void Reset()
        {
            _count = _next = _recentCount = _recentNext = 0;
            _lastAt = _lostAt = _belowAt = _warnAt = NoTime;
            _warn = false;
            Stage = SlipStage.None;
            Progress = 0f;
        }

        /// <summary>One reading of a single signal (the spin, understeer, oversteer).</summary>
        public SlipStage Update(bool gate, float value, float warnLine, long nowMs) =>
            Update(gate, value, 0f, warnLine, float.PositiveInfinity, nowMs);

        /// <summary>
        /// One reading. "Perdeu" reads the larger of <paramref name="front"/> and <paramref name="rear"/>; the warning
        /// reads each against its own line (<paramref name="rearLine"/> positive infinity: the rear never warns).
        /// </summary>
        public SlipStage Update(bool gate, float front, float rear, float warnLine, float rearLine, long nowMs)
        {
            if (_lastAt != NoTime && (nowMs < _lastAt || nowMs - _lastAt > StaleMs)) Reset();
            if (!gate)
            {
                Reset();
                return SlipStage.None;
            }
            _lastAt = nowMs;
            front = Clean(front);
            rear = Clean(rear);
            var reading = Math.Max(front, rear);
            Remember(reading, nowMs);
            StepLost(reading, nowMs);
            StepWarn(front, rear, warnLine, rearLine, nowMs);
            Stage = _lostAt != NoTime ? SlipStage.Lost : _warn ? SlipStage.Warn : SlipStage.None;
            return Stage;
        }

        private void Remember(float reading, long nowMs)
        {
            _recent[_recentNext] = reading;
            _recentAt[_recentNext] = nowMs;
            _recentNext = (_recentNext + 1) % LostOf;
            if (_recentCount < LostOf) _recentCount++;
        }

        private void StepLost(float reading, long nowMs)
        {
            if (_lostAt == NoTime)
            {
                if (reading >= _lost && Fires(nowMs))
                {
                    _lostAt = nowMs;
                    _belowAt = NoTime;
                }
                return;
            }
            if (reading < EndShare * _lost)
            {
                if (_belowAt == NoTime) _belowAt = nowMs;
            }
            else _belowAt = NoTime;
            if (nowMs - _lostAt >= _minLostMs && _belowAt != NoTime && nowMs - _belowAt >= BridgeMs) _lostAt = NoTime;
        }

        /// <summary>At least <see cref="LostNeeds"/> of the remembered readings at P or past, the first of them <see cref="LostSpanMs"/> ago or more.</summary>
        private bool Fires(long nowMs)
        {
            var high = 0;
            var first = long.MaxValue;
            for (var i = 0; i < _recentCount; i++)
            {
                if (_recent[i] < _lost) continue;
                high++;
                if (_recentAt[i] < first) first = _recentAt[i];
            }
            return high >= LostNeeds && nowMs - first >= LostSpanMs;
        }

        private void StepWarn(float front, float rear, float line, float rearLine, long nowMs)
        {
            _front[_next] = front;
            _rear[_next] = rear;
            _next = (_next + 1) % _front.Length;
            if (_count < _front.Length) _count++;
            // The window's top (a trigger) or its mean (a grip), front and rear apart.
            float levelFront = 0f, levelRear = 0f;
            for (var i = 0; i < _count; i++)
            {
                if (_useMax)
                {
                    if (_front[i] > levelFront) levelFront = _front[i];
                    if (_rear[i] > levelRear) levelRear = _rear[i];
                }
                else
                {
                    levelFront += _front[i];
                    levelRear += _rear[i];
                }
            }
            if (!_useMax)
            {
                levelFront /= _count;
                levelRear /= _count;
            }
            if (_count >= Math.Min(_front.Length, WarnNeeds) && (levelFront >= line || levelRear >= rearLine))
            {
                if (!_warn) _warnAt = nowMs;
                _warn = true;
            }
            else if (_warn && levelFront < WarnOffShare * line && levelRear < WarnOffShare * rearLine && nowMs - _warnAt >= _minWarnMs)
            {
                _warn = false;
            }
            Progress = _warn ? Math.Max(SlipScale.Progress(levelFront, line, _lost), SlipScale.Progress(levelRear, rearLine, _lost)) : 0f;
        }

        private static float Clean(float v) => float.IsNaN(v) || v < 0f ? 0f : v;
    }

    /// <summary>The shape of a slip effect's warning taps on one kind of motor.</summary>
    public readonly struct SlipBeat
    {
        public SlipBeat(long onMs, long slowGapMs, long fastGapMs, long kickMs)
        {
            OnMs = onMs;
            SlowGapMs = slowGapMs;
            FastGapMs = fastGapMs;
            KickMs = kickMs;
        }

        /// <summary>
        /// The triggers: taps of 140 ms, 210 ms apart at the warning's start down to 110 ms near "perdeu" (about 2.9
        /// to 4 a second). The first round's 100 ms taps at 20–40% were under what the tablet's motor showed.
        /// </summary>
        public static readonly SlipBeat Trigger = new SlipBeat(140, 210, 110, 0);

        /// <summary>The grips: pulses of 160 ms, 240 down to 120 ms apart, each opening with a 90 ms kick so the heavy motor spins up and is felt.</summary>
        public static readonly SlipBeat Grip = new SlipBeat(160, 240, 120, 90);

        /// <summary>How long a tap is on.</summary>
        public long OnMs { get; }

        /// <summary>The gap between taps at the warning's start.</summary>
        public long SlowGapMs { get; }

        /// <summary>The gap between taps near "perdeu".</summary>
        public long FastGapMs { get; }

        /// <summary>How long each tap opens stronger (0: no kick).</summary>
        public long KickMs { get; }

        /// <summary>The gap at warning progress <paramref name="progress"/> (0–1).</summary>
        public long GapAt(float progress) =>
            (long)Math.Round(SlowGapMs + (FastGapMs - SlowGapMs) * (double)SlipPulse.Clamp01(progress));
    }

    /// <summary>
    /// What one motor does for a slip effect: weak taps with the motor fully off between them while warning, steady
    /// at the effect's strength once lost. A tap that started always finishes, so a warning that ends mid-tap is
    /// not cut into a blip. The two stages differ in both strength and rhythm, so one is never taken for the other.
    /// </summary>
    public sealed class SlipPulse
    {
        /// <summary>A warning tap's level at the warning's start, as a share of the strength (the first round's 20% was not felt)…</summary>
        public const float WarnFrom = 0.35f;
        /// <summary>…plus this much more near "perdeu" (55% at most).</summary>
        public const float WarnRise = 0.2f;
        /// <summary>A tap is never weaker than this while the effect is on (before the overall strength).</summary>
        public const float MinTap = 0.01f;
        /// <summary>The most a grip's kick can be (never above the effect's own strength, "perdeu").</summary>
        public const float KickTop = 0.45f;
        /// <summary>
        /// A grip's kick is this share of the strength, up to <see cref="KickTop"/>: with the owner's understeer at
        /// 55% and oversteer at 70% the kick comes to 0.41 and 0.45 against a "perdeu" of 0.55 and 0.70. The first
        /// round's kick, min(0.3, F), never reached what the grips' motors show.
        /// </summary>
        public const float KickShare = 0.75f;
        /// <summary>
        /// After "perdeu" the next warning tap waits this long, so the two stay apart. The first round waited a whole
        /// gap, and oversteer's short warnings, which mostly trail a "perdeu", ended before a tap came.
        /// </summary>
        public const long RestAfterLostMs = 120;
        /// <summary>The test button: this long warning, its progress climbing from 0 to 1…</summary>
        public const long SampleWarnMs = 1200;
        /// <summary>…then this long lost (alone with the sensitivity at 0).</summary>
        public const long SampleLostMs = 800;

        private const long NoTime = long.MinValue;

        private readonly SlipBeat _beat;
        private long _tapAt = NoTime, _restAt = NoTime;
        private float _level, _kick;
        /// <summary>The rest in <see cref="_restAt"/> comes from a "perdeu", not from a tap.</summary>
        private bool _restLost;

        public SlipPulse(SlipBeat beat)
        {
            _beat = beat;
        }

        public void Stop()
        {
            _tapAt = _restAt = NoTime;
            _restLost = false;
        }

        /// <summary>The motor's level now (0–1, before the overall strength), for <paramref name="strength"/> 0–1.</summary>
        public float Level(SlipStage stage, float progress, float strength, long nowMs)
        {
            if (!(strength > 0f))
            {
                Stop();
                return 0f;
            }
            strength = Math.Min(1f, strength);
            if (stage == SlipStage.Lost)
            {
                // Steady; when it ends back into a warning, the next tap waits RestAfterLostMs so the two stay apart.
                _tapAt = NoTime;
                _restAt = nowMs;
                _restLost = true;
                return strength;
            }
            if (_tapAt != NoTime)
            {
                var into = nowMs - _tapAt;
                if (into >= 0 && into < _beat.OnMs) return into < _beat.KickMs ? _kick : _level;
                _restAt = _tapAt + _beat.OnMs;
                _restLost = false;
                _tapAt = NoTime;
            }
            if (stage != SlipStage.Warn)
            {
                // Nothing to play. The rest after a tap is dropped, so a warning that starts later taps at once; the
                // rest after a "perdeu" stays, so a warning right behind it still waits its RestAfterLostMs.
                if (!_restLost) _restAt = NoTime;
                return 0f;
            }
            var wait = _restLost ? RestAfterLostMs : _beat.GapAt(progress);
            if (_restAt != NoTime && nowMs >= _restAt && nowMs - _restAt < wait) return 0f;
            _tapAt = nowMs;
            _level = TapLevel(strength, progress);
            _kick = _beat.KickMs > 0 ? Kick(strength, _level) : _level;
            return _beat.KickMs > 0 ? _kick : _level;
        }

        /// <summary>A warning tap's level: 35% of the strength at the warning's start up to 55% near "perdeu", never below <see cref="MinTap"/>.</summary>
        public static float TapLevel(float strength, float progress)
        {
            if (!(strength > 0f)) return 0f;
            return Math.Max(MinTap, Math.Min(1f, strength) * (WarnFrom + WarnRise * Clamp01(progress)));
        }

        /// <summary>A grip pulse's opening: <see cref="KickShare"/> of the strength, up to <see cref="KickTop"/>, never below the tap (so never above the strength).</summary>
        public static float Kick(float strength, float tap) => Math.Max(tap, Math.Min(KickTop, KickShare * Math.Min(1f, strength)));

        /// <summary>How long the test button plays a slip effect: the warning and then "perdeu", or "perdeu" alone with no warning.</summary>
        public static long SampleMs(float sens) => SlipScale.Rounded(sens) > 0 ? SampleWarnMs + SampleLostMs : SampleLostMs;

        /// <summary>
        /// The test button, <paramref name="elapsedMs"/> in: <see cref="SampleWarnMs"/> of taps whose progress climbs
        /// from 0 to 1, then <see cref="SampleLostMs"/> steady; with the sensitivity at 0, the steady part alone.
        /// </summary>
        public static float Sample(SlipBeat beat, float strength, float sens, long elapsedMs)
        {
            if (!(strength > 0f) || elapsedMs < 0) return 0f;
            strength = Math.Min(1f, strength);
            var warnMs = SlipScale.Rounded(sens) > 0 ? SampleWarnMs : 0;
            if (elapsedMs >= warnMs) return elapsedMs < warnMs + SampleLostMs ? strength : 0f;
            // The taps from the start, as the road would play them with the progress climbing evenly.
            long tap = 0;
            while (tap < warnMs)
            {
                var level = TapLevel(strength, tap / (float)warnMs);
                var into = elapsedMs - tap;
                if (into < beat.OnMs) return into < beat.KickMs ? Kick(strength, level) : level;
                var end = tap + beat.OnMs;
                var next = end + beat.GapAt(end / (float)warnMs);
                if (elapsedMs < next) return 0f;
                tap = next;
            }
            return 0f;
        }

        internal static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));
    }

    /// <summary>
    /// What the four slip effects were doing at the last packet, for the diagnostics log: each one's stage and the
    /// lock's and the spin's readings (the larger of the front and rear lock; the driven wheels' spin).
    /// </summary>
    public readonly struct SlipReading
    {
        public SlipReading(SlipStage lockStage, SlipStage spinStage, SlipStage understeer, SlipStage oversteer, float lockValue, float spinValue)
        {
            LockStage = lockStage;
            SpinStage = spinStage;
            Understeer = understeer;
            Oversteer = oversteer;
            LockValue = lockValue;
            SpinValue = spinValue;
        }

        public SlipStage LockStage { get; }
        public SlipStage SpinStage { get; }
        public SlipStage Understeer { get; }
        public SlipStage Oversteer { get; }
        public float LockValue { get; }
        public float SpinValue { get; }
    }
}
