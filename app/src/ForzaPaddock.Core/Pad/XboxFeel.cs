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
        /// <summary>"Saindo de frente": the front slides sideways more than the rear (the slip box's numbers), on the light right grip unless the player picks another (<see cref="XboxFeel.understeerPlace"/>).</summary>
        Understeer,
        /// <summary>"Saindo de traseira": the rear slides sideways more than the front, never with the handbrake pulled, on the heavy left grip unless the player picks another (<see cref="XboxFeel.oversteerPlace"/>).</summary>
        Oversteer,
        Kerbs,
        Impacts,
        Engine,
    }

    /// <summary>Which grip an effect is felt on (ADR-0043): the left motor is the heavy one, the right motor the light one.</summary>
    public enum GripPlace
    {
        Left,
        Right,
        Both,
    }

    /// <summary>
    /// The player's choices for the Xbox controller, saved with the app's settings. The effects follow
    /// the DualSense's rules (<see cref="LiveTriggers"/>, <see cref="LiveHaptics"/>), with what an Xbox
    /// motor can do: it only shakes, without a pitch of its own, so every effect's frequency is a rhythm
    /// here, pulses a second, and at the top of the range the motor stays on (ADR-0028 item 4, ADR-0035).
    /// Each effect keeps its settings in a <see cref="FeelSetting"/>, whose hz and hzTop are those pulses.
    /// The four slip effects (<see cref="Staged"/>) work in two stages instead since the test build of
    /// 2026-12-17 (ADR-0039 proposal, <see cref="SlipWatch"/>): they read only their strength, their
    /// sensitivity (<see cref="FeelSetting.sens"/>) and, on the triggers, their pedal; their old numbers
    /// stay in the file so beta 5 can read it back.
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

        /// <summary>
        /// The brake's pedal gate for a file from before the two stages whose gate was the old default (3%) or less:
        /// half the pedal (the owner's decision, 2026-12-17). About 1 in 13 to 20 real locks starts with the foot below
        /// half, almost always letting off into a corner: those do not vibrate.
        /// </summary>
        public const float BrakePedal = 0.5f;

        /// <summary>The old brake pedal default: a file at or below it gets <see cref="BrakePedal"/> once.</summary>
        private const float OldBrakePedal = 0.03f;

        /// <summary>How long a rough surface goes on before the kerbs' rumble fades (<see cref="kerbsFadeAfterMs"/>): the range, its step and the default.</summary>
        public const int KerbFadeMinMs = 1000, KerbFadeMaxMs = 10000, KerbFadeStepMs = 500, KerbFadeDefaultMs = 3000;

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
        /// <summary>
        /// The kerbs' rumble fades out on a surface that stays rough, dirt or grass (<see cref="KerbFade"/>), and comes
        /// back at the next kerb. On until the player turns it off, old files too.
        /// </summary>
        [DataMember(Order = 15)] public bool kerbsFade = true;
        /// <summary>How long the rough surface goes on before the fade starts, in ms (<see cref="KerbFadeMinMs"/>–<see cref="KerbFadeMaxMs"/>).</summary>
        [DataMember(Order = 16)] public int kerbsFadeAfterMs = KerbFadeDefaultMs;
        /// <summary>
        /// Which grip understeer and oversteer are felt on, <see cref="GripPlace"/> names (the owner, 2026-12-23: "é bom
        /// deixar a pessoa escolher qual motor ela quer que ative. Esquerdo, Direito, ambos"). Files from before the
        /// choice get the motor each always had: the right (light) and the left (heavy) one.
        /// </summary>
        [DataMember(Order = 17)] public string understeerPlace = nameof(GripPlace.Right);
        /// <inheritdoc cref="understeerPlace"/>
        [DataMember(Order = 18)] public string oversteerPlace = nameof(GripPlace.Left);

        public XboxFeel()
        {
            Clean();
        }

        /// <summary>
        /// How each effect comes. The four slip effects warn a little before the tyre is lost (sensitivity 30, the
        /// agent's suggestion) and the brake's counts from half the pedal (the owner's decision, 2026-12-17); their
        /// old numbers (start and top intensity and rhythm, slip starts and top) are kept only so beta 5 can read
        /// the file back. The brake's light rumble and the engine are options, off (ADR-0028). Understeer and
        /// oversteer start on, at a moderate strength, and the shift cue is one firm bump (ADR-0035; the agent's
        /// suggestions, waiting for the owner's test in the game).
        /// </summary>
        public static FeelSetting Default(XboxEffect effect) => effect switch
        {
            XboxEffect.BrakeLock => new FeelSetting(true, 1f, 5f, Steady, 0.25f, 6.2f, BrakePedal, 0.25f, strengthStart: 0.45f, sens: SlipScale.DefaultSens),
            XboxEffect.BrakeWeight => new FeelSetting(false, 0.25f, Steady),
            XboxEffect.Wheelspin => new FeelSetting(true, 0.8f, 6f, Steady, 3.3f, 3.4f, 0.15f, 0.25f, strengthStart: 0.35f, sens: SlipScale.DefaultSens),
            XboxEffect.ShiftCue => new FeelSetting(true, 0.8f, Steady),
            // The front tyres scrubbing: the light motor.
            XboxEffect.Understeer => new FeelSetting(true, 0.55f, 9f, 13f, strengthStart: 0.25f, sens: SlipScale.DefaultSens),
            // The rear stepping out: the heavy motor, stronger.
            XboxEffect.Oversteer => new FeelSetting(true, 0.7f, 4f, 7f, strengthStart: 0.35f, sens: SlipScale.DefaultSens),
            XboxEffect.Kerbs => new FeelSetting(true, 0.7f, Steady),
            XboxEffect.Impacts => new FeelSetting(true, 0.9f, Steady),
            _ => new FeelSetting(false, 0.2f, Steady),
        };

        /// <summary>
        /// The four slip effects in two stages (ADR-0039 proposal): a wheel locking, a wheel spinning, understeer and
        /// oversteer. Weak taps while the tyre nears its "perdeu", steady at their strength once it is lost; the page
        /// shows their strength, their sensitivity and, on the triggers, their pedal.
        /// </summary>
        public static bool Staged(XboxEffect effect) =>
            effect == XboxEffect.BrakeLock || effect == XboxEffect.Wheelspin || effect == XboxEffect.Understeer || effect == XboxEffect.Oversteer;

        /// <summary>The pulses a second an effect can take (every effect has a rhythm since ADR-0035).</summary>
        public static (float min, float max) RateRange(XboxEffect effect) => effect == XboxEffect.ShiftCue ? (2f, Steady) : (1f, Steady);

        /// <summary>Felt on a trigger (else on the grips; the shift cue can be either, see <see cref="Cue"/>).</summary>
        public static bool OnTrigger(XboxEffect effect) => effect <= XboxEffect.ShiftCue;

        /// <summary>
        /// The two trigger slip effects, with a pedal (and, kept in the file for beta 5, a start on each axle and a
        /// top). The pedal is the one of those still read.
        /// </summary>
        public static bool FollowsSlip(XboxEffect effect) => effect == XboxEffect.BrakeLock || effect == XboxEffect.Wheelspin;

        /// <summary>
        /// The effects that had a start and a top intensity and rhythm until beta 5: the four slip effects. Those
        /// numbers are no longer read (<see cref="Staged"/>), only kept in the file.
        /// </summary>
        public static bool Grows(XboxEffect effect) => FollowsSlip(effect) || effect == XboxEffect.Understeer || effect == XboxEffect.Oversteer;

        /// <summary>How long a rough surface goes on before the kerbs fade, in the range.</summary>
        public long KerbsFadeAfter => kerbsFadeAfterMs <= 0 ? KerbFadeDefaultMs : Math.Max(KerbFadeMinMs, Math.Min(KerbFadeMaxMs, kerbsFadeAfterMs));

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

        /// <summary>The grip understeer is felt on.</summary>
        public GripPlace UndersteerOn => Place(understeerPlace, GripPlace.Right);

        /// <summary>The grip oversteer is felt on.</summary>
        public GripPlace OversteerOn => Place(oversteerPlace, GripPlace.Left);

        private static GripPlace Place(string? name, GripPlace fresh) =>
            Enum.TryParse<GripPlace>(name, out var place) && Enum.IsDefined(typeof(GripPlace), place) ? place : fresh;

        /// <summary>The motors an effect can move with the choices now, 1 for each and 0 for the others (the page lights them on the controller).</summary>
        public XboxMotors Where(XboxEffect effect)
        {
            switch (effect)
            {
                case XboxEffect.BrakeLock:
                case XboxEffect.BrakeWeight: return new XboxMotors(0f, 0f, 1f, 0f);
                case XboxEffect.Wheelspin: return new XboxMotors(0f, 0f, 0f, 1f);
                case XboxEffect.ShiftCue: return new XboxMotors(CueOnBody ? 1f : 0f, CueOnBody ? 1f : 0f, 0f, CueOnTrigger ? 1f : 0f);
                case XboxEffect.Understeer: return On(UndersteerOn);
                case XboxEffect.Oversteer: return On(OversteerOn);
                case XboxEffect.Engine: return On(GripPlace.Right);
                default: return On(GripPlace.Both);
            }
        }

        private static XboxMotors On(GripPlace place) => new XboxMotors(place == GripPlace.Right ? 0f : 1f, place == GripPlace.Left ? 0f : 1f, 0f, 0f);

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
            understeerPlace = UndersteerOn.ToString();
            oversteerPlace = OversteerOn.ToString();
            // On the page's half-second steps, so a hand-edited 1234 is not shown as "1 s" while 1.234 s is used.
            kerbsFadeAfterMs = (int)(Math.Round(KerbsFadeAfter / (double)KerbFadeStepMs) * KerbFadeStepMs);
            return this;
        }

        private static FeelSetting Fix(FeelSetting? s, XboxEffect effect)
        {
            var fresh = Default(effect);
            if (s == null) return fresh;
            s.sens = Sensitivity(s, effect);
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
            s.pedal = Pull(s.pedal, fresh.pedal, 0f, 1f);
            return s;
        }

        /// <summary>
        /// A slip effect's sensitivity, 0–1; null for every other effect, so it is never written. A file from before
        /// the two stages (no sensitivity) gets the default once, not one worked out from its old slip start: that
        /// was a share of the grip limit far below "perdeu" (0.05 or 0.25), which would land near the most
        /// sensitive end. In that same one-time step the brake's pedal, at the old default or below, becomes half
        /// the pedal (<see cref="BrakePedal"/>, the owner's own 0 included); other pedals stay.
        /// </summary>
        private static float? Sensitivity(FeelSetting s, XboxEffect effect)
        {
            if (!Staged(effect)) return null;
            var v = s.sens;
            if (v.HasValue && !float.IsNaN(v.Value)) return Math.Max(0f, Math.Min(1f, v.Value));
            if (effect == XboxEffect.BrakeLock && !(s.pedal > OldBrakePedal)) s.pedal = BrakePedal;
            return SlipScale.DefaultSens;
        }

        private static float Rate(float value, float fresh, (float min, float max) range)
        {
            if (float.IsNaN(value) || value <= 0f) return fresh;
            return Math.Max(range.min, Math.Min(range.max, value));
        }

        private static float Pull(float value, float fresh, float min, float max) =>
            float.IsNaN(value) || value <= 0f && min > 0f ? fresh : Math.Max(min, Math.Min(max, value));

        // The reader does not run the constructor: a file without the overall strength would bring 0, one
        // from before the trigger fold, the kerbs' speed or their fade existed would bring them off (and the
        // fade's delay 0), and an empty cue place marks a file from before the choice (Clean gives it the default).
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            overall = 1f;
            foldTriggers = true;
            kerbsFollowSpeed = true;
            kerbsFade = true;
            kerbsFadeAfterMs = KerbFadeDefaultMs;
            cuePlace = "";
        }
    }

    /// <summary>
    /// The four motors from the telemetry (ADR-0028, ADR-0035): the left trigger for a wheel locking under the
    /// brake, the right trigger for a driven wheel spinning, the shift cue on the right trigger, a bump on both
    /// grips or both, and the grips for understeer and oversteer (right and left unless the player picks others, ADR-0043), kerbs and rough edges on their
    /// own side, and hits and landings on both, leaning to the side of the hit. Deterministic: time comes in.
    /// </summary>
    /// <remarks>
    /// The four slip effects work in two stages since the test build of 2026-12-17 (ADR-0039 proposal, the owner:
    /// "nunca vou querer saber quando o carro está longe de perder tração"): until beta 5 they were one ramp that
    /// started at a quarter of the grip limit (or less), so the brake's trigger shook in almost every braking. Now
    /// each has a fixed "perdeu" (<see cref="SlipScale"/>), watched by a <see cref="SlipWatch"/>, and a
    /// <see cref="SlipPulse"/> plays weak taps with the motor off between them before it, and its whole strength,
    /// steady, once it is lost. The slip box's sensitivity no longer reaches understeer and oversteer: each effect
    /// has its own. The kerbs' rumble fades on a surface that stays rough (<see cref="KerbFade"/>).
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
        /// A trigger's level from 1% up is spread over this to 1: a weak level may not spin a trigger motor
        /// at all (an unverified guess, to tune with the owner).
        /// </summary>
        public const float MinDrive = 0.2f;

        private readonly SlipWatch _lock = SlipWatch.Trigger(SlipScale.LockLost), _spin = SlipWatch.Trigger(SlipScale.SpinLost);
        private readonly SlipWatch _under = SlipWatch.Grip(SlipScale.SlideLost), _over = SlipWatch.Grip(SlipScale.SlideLost);
        private readonly SlipPulse _lockPulse = new SlipPulse(SlipBeat.Trigger), _spinPulse = new SlipPulse(SlipBeat.Trigger);
        private readonly SlipPulse _underPulse = new SlipPulse(SlipBeat.Grip), _overPulse = new SlipPulse(SlipBeat.Grip);
        private readonly KerbFade _kerbFade = new KerbFade();
        private readonly Rhythm _cueBeat = new Rhythm(), _kerbBeat = new Rhythm(), _engineBeat = new Rhythm(), _weightBeat = new Rhythm();
        private long _cueUntil = long.MinValue, _bumpUntil = long.MinValue, _shiftSeenAt = long.MinValue / 2;
        private int _bumpGear = -1;
        private long _lastAt = long.MinValue, _hitAt = long.MinValue / 2;
        private float _ax, _ay, _az, _hit, _hitPan;

        /// <summary>The four slip effects' stages and the lock's and spin's readings at the last packet (for the diagnostics log).</summary>
        public SlipReading Slip { get; private set; }

        /// <param name="shiftNow">The speedometer says shift up now (full throttle at the ideal point).</param>
        public XboxMotors Update(Packet p, XboxFeel feel, long nowMs, bool shiftNow = false)
        {
            if (!p.HasCar)
            {
                _cueUntil = _bumpUntil = long.MinValue;
                _shiftSeenAt = long.MinValue / 2;
                _bumpGear = -1;
                _lastAt = long.MinValue;
                _hit = 0f;
                _lock.Reset();
                _spin.Reset();
                _under.Reset();
                _over.Reset();
                _lockPulse.Stop();
                _spinPulse.Stop();
                _underPulse.Stop();
                _overPulse.Stop();
                _kerbFade.Reset();
                _cueBeat.Stop();
                _kerbBeat.Stop();
                _engineBeat.Stop();
                _weightBeat.Stop();
                Slip = default;
                return XboxMotors.Off;
            }

            // Left trigger: a wheel locking, the rear against its own line (it warns first: it is the axle that
            // locks) and the front against a higher one, else the brake's light rumble, which stays quiet for as
            // long as the lock warns or is lost, so it never fills the gaps between the taps.
            var brake = feel.brakeLock!;
            var brakeSens = SlipScale.SensOf(brake);
            var lockFront = SlipSignals.LockFront(p);
            var lockRear = SlipSignals.LockRear(p);
            var lockStage = _lock.Update(SlipSignals.LockGate(p, brake), lockFront, lockRear,
                SlipScale.LockFrontLine(brakeSens), SlipScale.LockRearLine(brakeSens), nowMs);
            var leftTrigger = TriggerTap(_lockPulse.Level(lockStage, _lock.Progress, brake.Use, nowMs), brake.Use, feel.Overall);
            var weight = feel.brakeWeight!;
            if (lockStage == SlipStage.None && leftTrigger == 0f && weight.Use > 0f && p.Brake01 > 0f)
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

            // Right trigger: a cue on it first (spinning at the shift point is common in the low gears), else a
            // driven wheel spinning. The spin is followed under the cue too, so it is where it should be when the cue ends.
            var spin = feel.wheelspin!;
            var spinning = SlipSignals.Spin(p);
            var spinStage = _spin.Update(SlipSignals.SpinGate(p, spin), spinning, SlipScale.SlideWarnLine(SlipScale.SensOf(spin)), nowMs);
            var spinLevel = TriggerTap(_spinPulse.Level(spinStage, _spin.Progress, spin.Use, nowMs), spin.Use, feel.Overall);
            var rightTrigger = cueOnTrigger ? cueLevel : spinLevel;

            // The grips: kerbs on their side, fading on a surface that stays rough; understeer and oversteer
            // on the grips the player chose (the light and the heavy motor unless changed).
            var s = p.SurfaceRumble;
            var kerbLeft = LiveHaptics.KerbLevel(Math.Max(s.FrontLeft, s.RearLeft));
            var kerbRight = LiveHaptics.KerbLevel(Math.Max(s.FrontRight, s.RearRight));
            var kerbs = feel.kerbs!;
            var kerbGain = kerbs.Use * _kerbFade.Gain(kerbLeft > 0f || kerbRight > 0f, feel.kerbsFade, feel.KerbsFadeAfter, nowMs);
            var leftMotor = kerbGain * kerbLeft;
            var rightMotor = kerbGain * kerbRight;
            if (leftMotor > 0f || rightMotor > 0f)
            {
                if (!_kerbBeat.On(KerbRateAt(kerbs, feel.kerbsFollowSpeed, p.Speed), nowMs)) leftMotor = rightMotor = 0f;
            }
            else _kerbBeat.Stop();

            var under = feel.understeer!;
            var underStage = _under.Update(SlipSignals.SlideGate(p, under), SlipSignals.Understeer(p), SlipScale.SlideWarnLine(SlipScale.SensOf(under)), nowMs);
            Slide(feel.UndersteerOn, GripTap(_underPulse.Level(underStage, _under.Progress, under.Use, nowMs), under.Use, feel.Overall), ref leftMotor, ref rightMotor);
            var over = feel.oversteer!;
            var overStage = _over.Update(SlipSignals.SlideGate(p, over), SlipSignals.Oversteer(p), SlipScale.SlideWarnLine(SlipScale.SensOf(over)), nowMs);
            Slide(feel.OversteerOn, GripTap(_overPulse.Level(overStage, _over.Progress, over.Use, nowMs), over.Use, feel.Overall), ref leftMotor, ref rightMotor);
            Slip = new SlipReading(lockStage, spinStage, underStage, overStage, Math.Max(lockFront, lockRear), spinning);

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

        /// <summary>
        /// The smallest a trigger's warning tap may be once the overall strength is applied: just over
        /// <see cref="Drive"/>'s 1% cut, so the product stays over it after rounding. The tap's own floor
        /// (<see cref="SlipPulse.MinTap"/>) comes before the overall strength, so at a low one (the owner's 10%) and a
        /// modest effect strength the taps fell under the cut and the warning was never felt.
        /// </summary>
        private const float TapFloor = 0.0105f;

        /// <summary>
        /// A trigger slip effect's level (<paramref name="level"/>, 0–1, before the overall strength) with its warning
        /// taps lifted to <see cref="TapFloor"/> after the overall strength, never above the effect's own strength:
        /// "perdeu", which is that strength, stays as it was, and nothing is added between the taps.
        /// </summary>
        private static float TriggerTap(float level, float strength, float overall)
        {
            if (!(level > 0f) || !(overall > 0f)) return level;
            return Math.Max(level, Math.Min(Math.Min(1f, strength), TapFloor / overall));
        }

        /// <summary>
        /// The smallest a grip's warning tap may be once the overall strength is applied (the second round of the
        /// ADR-0039 test): the grips' motors showed none of the first round's slide taps (20–40% of a 55% or 70%
        /// strength, times the owner's 90%), so a tap is lifted to this, never above the effect's own strength.
        /// </summary>
        public const float GripTapFloor = 0.25f;

        /// <summary>
        /// A grip slip effect's level (<paramref name="level"/>, 0–1, before the overall strength) with its warning
        /// taps lifted to <see cref="GripTapFloor"/> after the overall strength, never above the effect's own strength:
        /// "perdeu", which is that strength, stays as it was (a strength under the floor plays it whole), and nothing
        /// is added between the taps. Applied before the grip's other effects (kerbs, hits, the engine), which it
        /// never lifts.
        /// </summary>
        private static float GripTap(float level, float strength, float overall)
        {
            if (!(level > 0f) || !(overall > 0f)) return level;
            return Math.Max(level, Math.Min(Math.Min(1f, strength), GripTapFloor / overall));
        }

        /// <summary>A slide's level on the grips chosen for it, never lowering what is already there.</summary>
        private static void Slide(GripPlace place, float level, ref float left, ref float right)
        {
            if (place != GripPlace.Right) left = Math.Max(left, level);
            if (place != GripPlace.Left) right = Math.Max(right, level);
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

        private static bool OnHalf(double cycles) => cycles - Math.Floor(cycles) < 0.5;

        /// <summary>
        /// One effect as the road would play it, to try it away from the road. <paramref name="progress"/> (0–1)
        /// is how far into the test it is (the brake's light rumble climbs with it; the slip effects follow
        /// <paramref name="elapsedMs"/> instead: <see cref="SlipPulse.Sample"/>); <paramref name="side"/> −1 or 1
        /// picks the kerb's side; <paramref name="elapsedMs"/> is the time into the test.
        /// </summary>
        public static XboxMotors Sample(XboxEffect effect, XboxFeel feel, float progress, long elapsedMs, int side = -1)
        {
            var s = feel[effect];
            float left = 0f, right = 0f, leftTrigger = 0f, rightTrigger = 0f;
            switch (effect)
            {
                case XboxEffect.BrakeLock: leftTrigger = TriggerTap(SlipPulse.Sample(SlipBeat.Trigger, s.Use, SlipScale.SensOf(s), elapsedMs), s.Use, feel.Overall); break;
                case XboxEffect.BrakeWeight: leftTrigger = Beat(s.hz, elapsedMs) ? s.Use * Math.Min(1f, progress * 1.5f) : 0f; break;
                case XboxEffect.Wheelspin: rightTrigger = TriggerTap(SlipPulse.Sample(SlipBeat.Trigger, s.Use, SlipScale.SensOf(s), elapsedMs), s.Use, feel.Overall); break;
                case XboxEffect.ShiftCue:
                    // Three cues as the road gives them, each held for the motors to spin up.
                    var into = elapsedMs % CueSampleGap;
                    var cue = into < CueHold && Beat(s.hz, into) ? s.Use : 0f;
                    if (feel.CueOnTrigger) rightTrigger = cue;
                    if (feel.CueOnBody) left = right = cue;
                    break;
                case XboxEffect.Understeer:
                case XboxEffect.Oversteer:
                    Slide(effect == XboxEffect.Understeer ? feel.UndersteerOn : feel.OversteerOn,
                        GripTap(SlipPulse.Sample(SlipBeat.Grip, s.Use, SlipScale.SensOf(s), elapsedMs), s.Use, feel.Overall), ref left, ref right);
                    break;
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

        /// <summary>
        /// How long trying an effect lasts: a hit is short, the cue is three cues, a slip effect is its warning and
        /// then "perdeu" (only "perdeu" with its sensitivity at 0, which needs <paramref name="feel"/>).
        /// </summary>
        public static long SampleMs(XboxEffect effect, XboxFeel? feel = null)
        {
            if (effect == XboxEffect.Impacts) return HitMs + 50;
            if (effect == XboxEffect.ShiftCue) return 2 * CueSampleGap + CueHold;
            if (XboxFeel.Staged(effect)) return SlipPulse.SampleMs(feel == null ? SlipScale.DefaultSens : SlipScale.SensOf(feel[effect]));
            return 2500;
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
    }
}
