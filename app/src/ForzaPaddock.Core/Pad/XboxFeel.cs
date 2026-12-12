using System;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// The four motors of an Xbox controller (ADR-0028), each 0–1: the heavy one in the left grip, the
    /// light one in the right grip, and one in each trigger. The Elite Series 2 has the same four.
    /// </summary>
    public readonly struct XboxMotors : IEquatable<XboxMotors>
    {
        public static readonly XboxMotors Off = default;

        public XboxMotors(float leftMotor, float rightMotor, float leftTrigger, float rightTrigger)
        {
            LeftMotor = Step(leftMotor);
            RightMotor = Step(rightMotor);
            LeftTrigger = Step(leftTrigger);
            RightTrigger = Step(rightTrigger);
        }

        public float LeftMotor { get; }
        public float RightMotor { get; }
        public float LeftTrigger { get; }
        public float RightTrigger { get; }

        public bool IsOff => LeftMotor == 0f && RightMotor == 0f && LeftTrigger == 0f && RightTrigger == 0f;

        /// <summary>The same with every motor times <paramref name="gain"/> (the overall strength).</summary>
        public XboxMotors Times(float gain) => new XboxMotors(LeftMotor * gain, RightMotor * gain, LeftTrigger * gain, RightTrigger * gain);

        /// <summary>
        /// The triggers moved to the grip on their side, for a way with no trigger motors (XInput, ADR-0034):
        /// each grip takes the stronger of itself and its trigger, and the triggers are left at zero.
        /// </summary>
        public XboxMotors FoldTriggers() => new XboxMotors(Math.Max(LeftMotor, LeftTrigger), Math.Max(RightMotor, RightTrigger), 0f, 0f);

        /// <summary>In 2% steps, so a change too small to feel is not sent.</summary>
        private static float Step(float v) => float.IsNaN(v) ? 0f : (float)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 50f) / 50f;

        public bool Equals(XboxMotors other) =>
            LeftMotor == other.LeftMotor && RightMotor == other.RightMotor && LeftTrigger == other.LeftTrigger && RightTrigger == other.RightTrigger;

        public override bool Equals(object? obj) => obj is XboxMotors m && Equals(m);

        public override int GetHashCode() => (LeftMotor, RightMotor, LeftTrigger, RightTrigger).GetHashCode();

        public override string ToString() => $"L {LeftMotor:0.00} R {RightMotor:0.00} LT {LeftTrigger:0.00} RT {RightTrigger:0.00}";
    }

    /// <summary>
    /// The live effects on an Xbox controller (ADR-0028, ADR-0035): four on the triggers (the shift cue can
    /// also be a bump on both grips), five on the grips.
    /// </summary>
    public enum XboxEffect
    {
        BrakeLock,
        BrakeWeight,
        Wheelspin,
        ShiftCue,
        /// <summary>"Saindo de frente": the front slides sideways more than the rear (the slip box's numbers), on the light right grip.</summary>
        Understeer,
        /// <summary>"Saindo de traseira": the rear slides sideways more than the front, never with the handbrake pulled, on the heavy left grip.</summary>
        Oversteer,
        Kerbs,
        Impacts,
        Engine,
    }

    /// <summary>
    /// The player's choices for the Xbox controller, saved with the app's settings. The effects follow
    /// the DualSense's rules (<see cref="LiveTriggers"/>, <see cref="LiveHaptics"/>), with what an Xbox
    /// motor can do: it only shakes, without a pitch of its own, so every effect's frequency is a rhythm
    /// here, pulses a second, and at the top of the range the motor stays on (ADR-0028 item 4, ADR-0035).
    /// Each effect keeps its settings in a <see cref="FeelSetting"/>, whose hz and hzTop are those pulses.
    /// Off until the player turns it on: the game's own vibration must be off first, or the two fight.
    /// </summary>
    [DataContract]
    public sealed class XboxFeel
    {
        /// <summary>From this many pulses a second the motor stays on: the packets come 60 times a second, so faster would not be a rhythm any more.</summary>
        public const float Steady = 15f;

        /// <summary>
        /// The start intensity a slip effect gets from a file written before it existed (2026-12-12), as a
        /// share of its strength: it then climbs to the strength as the tyre slips more.
        /// </summary>
        public const float StartShare = 0.45f;

        /// <summary>The shift cue's rhythm before 2026-12-12 (10 a second): a file still on it gets the new one, a firm bump.</summary>
        private const float OldCueRate = 10f;

        [DataMember(Order = 1)] public bool live;
        /// <summary>Everything at once, 0–1.</summary>
        [DataMember(Order = 2)] public float overall = 1f;
        [DataMember(Order = 3)] public FeelSetting? brakeLock;
        [DataMember(Order = 4)] public FeelSetting? brakeWeight;
        [DataMember(Order = 5)] public FeelSetting? wheelspin;
        [DataMember(Order = 6)] public FeelSetting? shiftCue;
        [DataMember(Order = 7)] public FeelSetting? kerbs;
        [DataMember(Order = 8)] public FeelSetting? impacts;
        [DataMember(Order = 9)] public FeelSetting? engine;
        /// <summary>
        /// When only XInput reaches the controller (the grips, no trigger motors), the trigger effects go to
        /// the grip on their side (ADR-0034). On until the player turns it off.
        /// </summary>
        [DataMember(Order = 10)] public bool foldTriggers = true;
        /// <summary>
        /// Where the shift cue is felt, a <see cref="CuePlace"/> name: the right trigger, a bump on both grips
        /// (Body, the owner's default, 2026-12-12) or both. Files from before the choice get Body.
        /// </summary>
        [DataMember(Order = 11)] public string cuePlace = nameof(CuePlace.Body);
        /// <summary>The kerbs' rhythm follows the speed (slow knocks, faster with the speed) up to their frequency; off, it stays at it.</summary>
        [DataMember(Order = 12)] public bool kerbsFollowSpeed = true;
        [DataMember(Order = 13)] public FeelSetting? understeer;
        [DataMember(Order = 14)] public FeelSetting? oversteer;

        public XboxFeel()
        {
            Clean();
        }

        /// <summary>
        /// How each effect comes. The slip effects start where the DualSense's do (Race Element's, as the
        /// owner set it); their intensity climbs from the start one to the top and their rhythm from a
        /// slow pulse to the motor staying on. The brake's light rumble and the engine are options, off
        /// (ADR-0028). Understeer and oversteer start on, at a moderate strength, and the shift cue is one
        /// firm bump (ADR-0035; the agent's suggestions, waiting for the owner's test in the game).
        /// </summary>
        public static FeelSetting Default(XboxEffect effect) => effect switch
        {
            XboxEffect.BrakeLock => new FeelSetting(true, 1f, 5f, Steady, 0.25f, 6.2f, 0.03f, 0.25f, strengthStart: 0.45f),
            XboxEffect.BrakeWeight => new FeelSetting(false, 0.25f, Steady),
            XboxEffect.Wheelspin => new FeelSetting(true, 0.8f, 6f, Steady, 3.3f, 3.4f, 0.15f, 0.25f, strengthStart: 0.35f),
            XboxEffect.ShiftCue => new FeelSetting(true, 0.8f, Steady),
            // The front tyres scrubbing: a fast throb on the light motor.
            XboxEffect.Understeer => new FeelSetting(true, 0.55f, 9f, 13f, strengthStart: 0.25f),
            // The rear stepping out: a slower, stronger throb on the heavy motor.
            XboxEffect.Oversteer => new FeelSetting(true, 0.7f, 4f, 7f, strengthStart: 0.35f),
            XboxEffect.Kerbs => new FeelSetting(true, 0.7f, Steady),
            XboxEffect.Impacts => new FeelSetting(true, 0.9f, Steady),
            _ => new FeelSetting(false, 0.2f, Steady),
        };

        /// <summary>The pulses a second an effect can take (every effect has a rhythm since ADR-0035).</summary>
        public static (float min, float max) RateRange(XboxEffect effect) => effect == XboxEffect.ShiftCue ? (2f, Steady) : (1f, Steady);

        /// <summary>Felt on a trigger (else on the grips; the shift cue can be either, see <see cref="Cue"/>).</summary>
        public static bool OnTrigger(XboxEffect effect) => effect <= XboxEffect.ShiftCue;

        /// <summary>The two effects that start before the grip limit, with a start on each axle, a top and a pedal.</summary>
        public static bool FollowsSlip(XboxEffect effect) => effect == XboxEffect.BrakeLock || effect == XboxEffect.Wheelspin;

        /// <summary>
        /// The effects whose intensity and rhythm climb with the slip, from a start value to a top one: the
        /// two slip effects, understeer and oversteer. Between their pulses the motor does not stop.
        /// </summary>
        public static bool Grows(XboxEffect effect) => FollowsSlip(effect) || effect == XboxEffect.Understeer || effect == XboxEffect.Oversteer;

        public FeelSetting this[XboxEffect effect] => effect switch
        {
            XboxEffect.BrakeLock => brakeLock!,
            XboxEffect.BrakeWeight => brakeWeight!,
            XboxEffect.Wheelspin => wheelspin!,
            XboxEffect.ShiftCue => shiftCue!,
            XboxEffect.Understeer => understeer!,
            XboxEffect.Oversteer => oversteer!,
            XboxEffect.Kerbs => kerbs!,
            XboxEffect.Impacts => impacts!,
            _ => engine!,
        };

        /// <summary>The overall strength, 0–1.</summary>
        public float Overall => float.IsNaN(overall) ? 1f : Math.Max(0f, Math.Min(1f, overall));

        public CuePlace Cue => Enum.TryParse<CuePlace>(cuePlace, out var place) && Enum.IsDefined(typeof(CuePlace), place) ? place : CuePlace.Body;

        public bool CueOnTrigger => Cue != CuePlace.Body;

        public bool CueOnBody => Cue != CuePlace.Trigger;

        /// <summary>Fills what an older or hand-edited file lacks and pulls numbers into range.</summary>
        public XboxFeel Clean()
        {
            brakeLock = Fix(brakeLock, XboxEffect.BrakeLock);
            brakeWeight = Fix(brakeWeight, XboxEffect.BrakeWeight);
            wheelspin = Fix(wheelspin, XboxEffect.Wheelspin);
            shiftCue = Fix(shiftCue, XboxEffect.ShiftCue);
            understeer = Fix(understeer, XboxEffect.Understeer);
            oversteer = Fix(oversteer, XboxEffect.Oversteer);
            kerbs = Fix(kerbs, XboxEffect.Kerbs);
            impacts = Fix(impacts, XboxEffect.Impacts);
            engine = Fix(engine, XboxEffect.Engine);
            overall = Overall;
            // A file from before the cue's place (2026-12-12) never had the choice: it gets the owner's
            // default, the grips' bump, and its cue's rhythm, if still the old default, the new firm one.
            if (string.IsNullOrEmpty(cuePlace) && shiftCue.hz == OldCueRate) shiftCue.hz = Steady;
            cuePlace = Cue.ToString();
            return this;
        }

        private static FeelSetting Fix(FeelSetting? s, XboxEffect effect)
        {
            var fresh = Default(effect);
            if (s == null) return fresh;
            s.strength = float.IsNaN(s.strength) ? fresh.strength : Math.Max(0f, Math.Min(1f, s.strength));
            var range = RateRange(effect);
            // Before 2026-12-12 only the slip effects and the cue had a rhythm: the others come with 0, now steady.
            s.hz = Rate(s.hz, fresh.hz, range);
            if (Grows(effect))
            {
                s.hzTop = Rate(s.hzTop, fresh.hzTop, range);
                if (s.hzTop < s.hz) s.hzTop = s.hz;
                if (float.IsNaN(s.strengthStart) || s.strengthStart <= 0f)
                    s.strengthStart = (float)Math.Round(StartShare * s.strength * 20f) / 20f;
                // The start stays at or below the top.
                s.strengthStart = Math.Max(0f, Math.Min(s.strength, s.strengthStart));
            }
            else s.hzTop = s.strengthStart = 0f;
            if (!FollowsSlip(effect))
            {
                s.slipStart = s.slipFull = s.pedal = s.slipStartRear = 0f;
                return s;
            }
            s.slipStart = Pull(s.slipStart, fresh.slipStart, PadFeel.SlipMin, PadFeel.SlipMax);
            s.slipStartRear = Pull(s.slipStartRear, fresh.slipStartRear, PadFeel.SlipMin, PadFeel.SlipMax);
            s.slipFull = Pull(s.slipFull, fresh.slipFull, 0.25f, PadFeel.SlipFullMax);
            s.pedal = Pull(s.pedal, fresh.pedal, 0f, 0.5f);
            return s;
        }

        private static float Rate(float value, float fresh, (float min, float max) range)
        {
            if (float.IsNaN(value) || value <= 0f) return fresh;
            return Math.Max(range.min, Math.Min(range.max, value));
        }

        private static float Pull(float value, float fresh, float min, float max) =>
            float.IsNaN(value) || value <= 0f && min > 0f ? fresh : Math.Max(min, Math.Min(max, value));

        // The reader does not run the constructor: a file without the overall strength would bring 0, one
        // from before the trigger fold or the kerbs' speed existed would bring them off, and an empty cue
        // place marks a file from before the choice (Clean gives it the default).
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            overall = 1f;
            foldTriggers = true;
            kerbsFollowSpeed = true;
            cuePlace = "";
        }
    }

    /// <summary>
    /// The four motors from the telemetry (ADR-0028, ADR-0035), with the DualSense's rules: the left trigger
    /// throbs while the braked tyres slip (a lock, the ABS), the right trigger while the driven tyres spin,
    /// the shift cue goes to the right trigger, a bump on both grips or both, and the grips take
    /// understeer (right) and oversteer (left), kerbs and rough edges on their own side, and hits and
    /// landings on both, leaning to the side of the hit. Deterministic: time comes in.
    /// </summary>
    /// <remarks>
    /// Why the triggers did less than the DualSense's with the same slip starts (the owner's test,
    /// 2026-12-12): a pulse was on half of each beat and off the other half, at one strength, and its beat
    /// ran on the clock rather than from the slip's start, so a short slip could fall in an "off" half and
    /// not be felt at all; at the slip's start (5–6 pulses a second) that is 80–100 ms of nothing. The
    /// DualSense's trigger shakes the whole time the tyre slips. So now: the beat starts "on" when the slip
    /// starts and carries its phase as the rate changes; between pulses the motor drops to
    /// <see cref="PulseFloor"/> of its level instead of stopping; the level climbs with the slip; a slip is
    /// held <see cref="SlipHold"/> after it ends so a motor has time to spin up; and a trigger never gets
    /// less than <see cref="MinDrive"/>. The numbers are the agent's guesses, to be tuned with the owner.
    /// </remarks>
    public sealed class LiveXbox
    {
        /// <summary>
        /// The shift cue is held this long, so a motor has time to spin up even when the cue lasts one packet;
        /// on the grips it is the whole bump.
        /// </summary>
        public const long CueHold = 200;
        /// <summary>
        /// The grips' bump comes again only after "shift now" has been gone this long, or in another gear: a
        /// throttle or rpm that wavers at the point is the same point, not a new one.
        /// </summary>
        public const long CueReArm = 300;
        /// <summary>A hit or a landing on the grips: how long it lasts, fading out.</summary>
        public const long HitMs = 220;
        /// <summary>
        /// A slip effect stays this long after its slip ends, while its pedal is still down (a guess: a
        /// motor needs a few tens of milliseconds to spin up, so a slip of one packet was not felt).
        /// </summary>
        public const long SlipHold = 60;
        /// <summary>Between the pulses of a slip effect the motor drops to this share of its level, so it throbs rather than stops (a guess).</summary>
        public const float PulseFloor = 0.35f;
        /// <summary>
        /// A trigger's level from 1% up is spread over this to 1: a weak level may not spin a trigger motor
        /// at all (an unverified guess, to tune with the owner).
        /// </summary>
        public const float MinDrive = 0.2f;

        // The slip box's sensitivity (SlipJudge's factor: higher warns less) and how far past the limit its
        // "well past" goes (the judge's peak is 1 + 0.9 × the factor).
        private const float LowFactor = 1.4f, HighFactor = 0.7f, BalanceTopPast = 0.9f;

        private readonly Throb _lock = new Throb(), _spin = new Throb(), _under = new Throb(), _over = new Throb();
        private readonly Rhythm _cueBeat = new Rhythm(), _kerbBeat = new Rhythm(), _engineBeat = new Rhythm(), _weightBeat = new Rhythm();
        private long _cueUntil = long.MinValue, _bumpUntil = long.MinValue, _shiftSeenAt = long.MinValue / 2;
        private int _bumpGear = -1;
        private long _lastAt = long.MinValue, _hitAt = long.MinValue / 2;
        private float _ax, _ay, _az, _hit, _hitPan;

        /// <param name="shiftNow">The speedometer says shift up now (full throttle at the ideal point).</param>
        /// <param name="sensitivity">The slip box's sensitivity, for understeer and oversteer.</param>
        public XboxMotors Update(Packet p, XboxFeel feel, long nowMs, bool shiftNow = false, SlipSensitivity sensitivity = SlipSensitivity.Medium)
        {
            if (!p.HasCar)
            {
                _cueUntil = _bumpUntil = long.MinValue;
                _shiftSeenAt = long.MinValue / 2;
                _bumpGear = -1;
                _lastAt = long.MinValue;
                _hit = 0f;
                _lock.Stop();
                _spin.Stop();
                _under.Stop();
                _over.Stop();
                _cueBeat.Stop();
                _kerbBeat.Stop();
                _engineBeat.Stop();
                _weightBeat.Stop();
                return XboxMotors.Off;
            }

            // Left trigger: the lock's throb, else the brake's light rumble.
            var brake = feel.brakeLock!;
            var braking = Pressed(p.Brake01, brake.pedal);
            var locking = 0f;
            var locks = brake.Use > 0f && braking && LiveTriggers.Slipping(p, brake, out locking);
            var leftTrigger = _lock.Level(brake, locks, locking, braking, nowMs);
            var weight = feel.brakeWeight!;
            if (leftTrigger == 0f && weight.Use > 0f && p.Brake01 > 0f)
                leftTrigger = _weightBeat.On(weight.hz, nowMs) ? weight.Use * p.Brake01 : 0f;
            else _weightBeat.Stop();

            // The shift cue, from the speedometer. "Shift now" stays true while the player stays flat past
            // the point, up to the limiter and in top gear. On the trigger the cue lasts that long and
            // CueHold more, so the motor spins up (the DualSense's way). On the grips it is one bump of
            // CueHold each time the point comes (the owner asked for a bump): held, it would hide
            // understeer, oversteer, kerbs and hits for as long as the foot stays down.
            if (shiftNow)
            {
                var fresh = nowMs - _shiftSeenAt > CueReArm || p.Gear != _bumpGear;
                // A new cue starts on its strong half.
                if (fresh || nowMs >= _cueUntil) _cueBeat.Stop();
                _cueUntil = nowMs + CueHold;
                if (fresh)
                {
                    _bumpUntil = nowMs + CueHold;
                    _bumpGear = p.Gear;
                }
                _shiftSeenAt = nowMs;
            }
            var cue = feel.shiftCue!;
            var cueOnTrigger = cue.Use > 0f && feel.CueOnTrigger && nowMs < _cueUntil;
            var cueOnBody = cue.Use > 0f && feel.CueOnBody && nowMs < _bumpUntil;
            var cueLevel = 0f;
            if (cueOnTrigger || cueOnBody) cueLevel = _cueBeat.On(cue.hz, nowMs) ? cue.Use : 0f;
            else _cueBeat.Stop();

            // Right trigger: a cue on it first (spinning at the shift point is common in the low gears), else the spin's throb.
            var spin = feel.wheelspin!;
            var throttle = Pressed(p.Throttle01, spin.pedal);
            var spinning = 0f;
            var spins = spin.Use > 0f && throttle && LiveTriggers.Slipping(p, spin, out spinning);
            var spinLevel = _spin.Level(spin, spins, spinning, throttle, nowMs);
            var rightTrigger = cueOnTrigger ? cueLevel : spinLevel;

            // The grips: kerbs on their side; understeer on the light motor, oversteer on the heavy one.
            var s = p.SurfaceRumble;
            var kerbs = feel.kerbs!;
            var leftMotor = kerbs.Use * LiveHaptics.KerbLevel(Math.Max(s.FrontLeft, s.RearLeft));
            var rightMotor = kerbs.Use * LiveHaptics.KerbLevel(Math.Max(s.FrontRight, s.RearRight));
            if (leftMotor > 0f || rightMotor > 0f)
            {
                if (!_kerbBeat.On(KerbRateAt(kerbs, feel.kerbsFollowSpeed, p.Speed), nowMs)) leftMotor = rightMotor = 0f;
            }
            else _kerbBeat.Stop();

            var balance = BalanceOf(p, sensitivity, out var past);
            var noHandbrake = p.HandBrake01 < 0.1f;
            rightMotor = Math.Max(rightMotor, _under.Level(feel.understeer!, balance == Balance.Understeer, past, true, nowMs));
            leftMotor = Math.Max(leftMotor, _over.Level(feel.oversteer!, balance == Balance.Oversteer, past, noHandbrake, nowMs));

            // Hits and landings on both, buzzing at their rhythm inside the fade.
            Jolt(p, feel.impacts!, nowMs);
            var since = nowMs - _hitAt;
            if (_hit > 0f && since < HitMs && Beat(feel.impacts!.hz, since))
            {
                var hit = _hit * (1f - since / (float)HitMs);
                leftMotor = Math.Max(leftMotor, hit * Math.Min(1f, 1f - _hitPan));
                rightMotor = Math.Max(rightMotor, hit * Math.Min(1f, 1f + _hitPan));
            }

            // The engine on the light motor.
            var engine = feel.engine!;
            if (engine.Use > 0f)
            {
                if (_engineBeat.On(engine.hz, nowMs))
                {
                    var revs = p.EngineMaxRpm > 0f ? Math.Max(0.2f, Math.Min(1f, p.CurrentEngineRpm / p.EngineMaxRpm)) : 0.5f;
                    rightMotor = Math.Max(rightMotor, engine.Use * (0.3f + 0.7f * p.Throttle01) * revs);
                }
            }
            else _engineBeat.Stop();

            // The cue's bump on both grips.
            if (cueOnBody)
            {
                leftMotor = Math.Max(leftMotor, cueLevel);
                rightMotor = Math.Max(rightMotor, cueLevel);
            }

            return Mix(leftMotor, rightMotor, leftTrigger, rightTrigger, feel.Overall);
        }

        /// <summary>A jump of the acceleration between two packets: a hit or a landing (the DualSense's rule).</summary>
        private void Jolt(Packet p, FeelSetting impacts, long nowMs)
        {
            if (_lastAt != long.MinValue && nowMs - _lastAt <= LiveHaptics.PacketGap && impacts.Use > 0f && nowMs - _hitAt >= LiveHaptics.JoltGap)
            {
                float dx = p.AccelerationX - _ax, dy = p.AccelerationY - _ay, dz = p.AccelerationZ - _az;
                var jolt = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (jolt > LiveHaptics.JoltStart)
                {
                    _hitAt = nowMs;
                    _hit = impacts.Use * (0.35f + 0.65f * LiveTriggers.Share(jolt, LiveHaptics.JoltStart, LiveHaptics.JoltFull));
                    // A hit from the side leans to that side; the push is the other way round.
                    _hitPan = Math.Max(-0.6f, Math.Min(0.6f, -dx / jolt));
                }
            }
            _ax = p.AccelerationX;
            _ay = p.AccelerationY;
            _az = p.AccelerationZ;
            _lastAt = nowMs;
        }

        /// <summary>The four motors times the overall strength, with the triggers lifted past their dead zone (<see cref="Drive"/>).</summary>
        private static XboxMotors Mix(float leftMotor, float rightMotor, float leftTrigger, float rightTrigger, float overall) =>
            new XboxMotors(leftMotor * overall, rightMotor * overall, Drive(leftTrigger * overall), Drive(rightTrigger * overall));

        /// <summary>
        /// What a trigger motor is told for a level (0–1): nothing below 1%, else the level spread over
        /// <see cref="MinDrive"/> to 1, so a weak one still moves the motor and a stronger one stays stronger.
        /// </summary>
        public static float Drive(float level) => float.IsNaN(level) || level < 0.01f ? 0f : MinDrive + (1f - MinDrive) * Math.Min(1f, level);

        /// <summary>A growing effect's level at <paramref name="share"/> (0–1) of the way from its start to its top.</summary>
        public static float LevelAt(FeelSetting s, float share)
        {
            var top = s.Use;
            var start = Math.Max(0f, Math.Min(top, s.strengthStart));
            return start + (top - start) * Clamp01(share);
        }

        /// <summary>A growing effect's pulses a second at <paramref name="share"/> (0–1) of the way from its start to its top.</summary>
        public static float RateAt(FeelSetting s, float share) => s.hz + (s.hzTop - s.hz) * Clamp01(share);

        /// <summary>
        /// Understeer or oversteer now, with the slip box's numbers (<see cref="SlipJudge"/>: at speed, the
        /// sliding axle past 1.1 and 0.35 past the other one, oversteer never with the handbrake pulled), but
        /// read from the tyres' sideways slip (<see cref="Packet.TireSlipAngle"/>, the game's normalised slip
        /// angle) and without the judge's wait. The box reads the combined slip, which also carries the slip
        /// ratio: a straight-line wheelspin or brake lock would look like a slide there, and its wait and
        /// cost gates come too late to feel, so the controller reads only the sideways part. The
        /// <paramref name="sensitivity"/> multiplies the start, the margin and the top (Low = fewer
        /// rumbles; the box multiplies its waits and its peak instead). <paramref name="past"/> is how far
        /// the sliding axle is from the start (0) to the judge's "well past the limit" (1).
        /// </summary>
        public static Balance BalanceOf(Packet p, SlipSensitivity sensitivity, out float past)
        {
            past = 0f;
            if (p.Speed < SlipAnalyzer.BalanceMinSpeed) return Balance.Neutral;
            var a = p.TireSlipAngle;
            var front = (Math.Abs(a.FrontLeft) + Math.Abs(a.FrontRight)) / 2f;
            var rear = (Math.Abs(a.RearLeft) + Math.Abs(a.RearRight)) / 2f;
            var k = sensitivity == SlipSensitivity.Low ? LowFactor : sensitivity == SlipSensitivity.High ? HighFactor : 1f;
            var start = 1f + (SlipJudge.BalanceLimit - 1f) * k;
            var margin = SlipJudge.BalanceMargin * k;
            var top = 1f + BalanceTopPast * k;
            if (front > start && front - rear > margin)
            {
                past = LiveTriggers.Share(front, start, top);
                return Balance.Understeer;
            }
            if (p.HandBrake01 < 0.1f && rear > start && rear - front > margin)
            {
                past = LiveTriggers.Share(rear, start, top);
                return Balance.Oversteer;
            }
            return Balance.Neutral;
        }

        /// <summary>
        /// Whether a motor pulsing <paramref name="rate"/> times a second is on <paramref name="sinceMs"/> into
        /// its beat (the first half of each beat; on for good from <see cref="XboxFeel.Steady"/>).
        /// </summary>
        public static bool Beat(float rate, long sinceMs)
        {
            if (rate >= XboxFeel.Steady) return true;
            if (rate <= 0f) return false;
            return OnHalf(sinceMs * (double)rate / 1000.0);
        }

        /// <summary>The kerb's knocks a second at this speed (m/s): the DualSense's, slowed for a motor; steady when fast.</summary>
        public static float KerbRate(float speed) => Math.Max(4f, Math.Min(XboxFeel.Steady, speed / 2.5f));

        /// <summary>The kerbs' rhythm: with the speed up to their frequency, or fixed at it.</summary>
        public static float KerbRateAt(FeelSetting kerbs, bool followSpeed, float speed) => followSpeed ? Math.Min(kerbs.hz, KerbRate(speed)) : kerbs.hz;

        /// <summary>The pedal is down at least <paramref name="from"/> (and at all).</summary>
        private static bool Pressed(float pedal, float from) => pedal > 0f && pedal >= from;

        private static bool OnHalf(double cycles) => cycles - Math.Floor(cycles) < 0.5;

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(1f, v));

        /// <summary>
        /// One effect as the road would play it, to try it away from the road. <paramref name="progress"/>
        /// (0–1) is how far a growing effect has gone from its start to its top (it is
        /// <paramref name="elapsedMs"/> over the test's length); <paramref name="side"/> −1 or 1 picks the
        /// kerb's side; <paramref name="elapsedMs"/> is the time into the test.
        /// </summary>
        public static XboxMotors Sample(XboxEffect effect, XboxFeel feel, float progress, long elapsedMs, int side = -1)
        {
            var s = feel[effect];
            float left = 0f, right = 0f, leftTrigger = 0f, rightTrigger = 0f;
            switch (effect)
            {
                case XboxEffect.BrakeLock: leftTrigger = Ramp(s, progress, elapsedMs); break;
                case XboxEffect.BrakeWeight: leftTrigger = Beat(s.hz, elapsedMs) ? s.Use * Math.Min(1f, progress * 1.5f) : 0f; break;
                case XboxEffect.Wheelspin: rightTrigger = Ramp(s, progress, elapsedMs); break;
                case XboxEffect.ShiftCue:
                    // Three cues as the road gives them, each held for the motors to spin up.
                    var into = elapsedMs % CueSampleGap;
                    var cue = into < CueHold && Beat(s.hz, into) ? s.Use : 0f;
                    if (feel.CueOnTrigger) rightTrigger = cue;
                    if (feel.CueOnBody) left = right = cue;
                    break;
                case XboxEffect.Understeer: right = Ramp(s, progress, elapsedMs); break;
                case XboxEffect.Oversteer: left = Ramp(s, progress, elapsedMs); break;
                case XboxEffect.Kerbs:
                    var knock = Beat(KerbRateAt(s, feel.kerbsFollowSpeed, 25f), elapsedMs) ? s.Use : 0f;
                    if (side < 0) left = knock;
                    else right = knock;
                    break;
                case XboxEffect.Impacts:
                    left = right = elapsedMs < HitMs && Beat(s.hz, elapsedMs) ? s.Use * (1f - elapsedMs / (float)HitMs) : 0f;
                    break;
                default: right = Beat(s.hz, elapsedMs) ? s.Use * 0.65f : 0f; break;
            }
            return Mix(left, right, leftTrigger, rightTrigger, feel.Overall);
        }

        /// <summary>The shift cue's test: a cue every this many milliseconds.</summary>
        private const long CueSampleGap = 600;

        /// <summary>How long trying an effect lasts (a hit is short; the cue is three cues).</summary>
        public static long SampleMs(XboxEffect effect) => effect == XboxEffect.Impacts ? HitMs + 50 : effect == XboxEffect.ShiftCue ? 2 * CueSampleGap + CueHold : 2500;

        /// <summary>
        /// A growing effect on a test that climbs evenly from its start to its top: its level, throbbing at a
        /// rhythm that climbs with it (the beats counted over the climb, so they stay even).
        /// </summary>
        private static float Ramp(FeelSetting s, float progress, long elapsedMs)
        {
            var share = Clamp01(progress);
            var rate = RateAt(s, share);
            // The rate grows evenly from hz: the beats so far are the time times the mean of hz and now.
            var on = rate >= XboxFeel.Steady || OnHalf(elapsedMs * (double)(s.hz + rate) / 2000.0);
            return LevelAt(s, share) * (on ? 1f : PulseFloor);
        }

        /// <summary>
        /// One motor's beat, carried from packet to packet: a change of rate does not jump the phase, and a
        /// fresh start begins on the "on" half, so an effect is felt the moment it starts.
        /// </summary>
        private sealed class Rhythm
        {
            private double _cycles;
            private long _at = long.MinValue;

            public void Stop() => _at = long.MinValue;

            public bool On(float rate, long nowMs)
            {
                if (_at == long.MinValue || nowMs < _at) _cycles = 0;
                else _cycles = (_cycles + Math.Max(0f, rate) * (nowMs - _at) / 1000.0) % 1.0;
                _at = nowMs;
                if (rate >= XboxFeel.Steady) return true;
                return rate > 0f && OnHalf(_cycles);
            }
        }

        /// <summary>
        /// A growing effect: its level climbs with the slip, it throbs at a rhythm that climbs too (down to
        /// <see cref="PulseFloor"/> between pulses, not off), and it is held <see cref="SlipHold"/> after
        /// the slip ends while <c>hold</c> says so (its pedal still down).
        /// </summary>
        private sealed class Throb
        {
            private readonly Rhythm _beat = new Rhythm();
            private long _until = long.MinValue;
            private float _share;

            public void Stop()
            {
                _beat.Stop();
                _until = long.MinValue;
            }

            public float Level(FeelSetting s, bool slipping, float share, bool hold, long nowMs)
            {
                if (s.Use <= 0f)
                {
                    Stop();
                    return 0f;
                }
                if (slipping)
                {
                    _share = share;
                    _until = nowMs + SlipHold;
                }
                else if (!hold || nowMs >= _until)
                {
                    Stop();
                    return 0f;
                }
                return LevelAt(s, _share) * (_beat.On(RateAt(s, _share), nowMs) ? 1f : PulseFloor);
            }
        }
    }
}
