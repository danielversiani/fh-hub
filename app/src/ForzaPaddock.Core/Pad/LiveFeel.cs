using System;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>The live effects (ADR-0026, stage 2): five on the triggers, five on the body.</summary>
    public enum FeelEffect
    {
        BrakeWeight,
        BrakeLock,
        ThrottleWeight,
        Wheelspin,
        /// <summary>Time to shift up, at the ideal point from the engine's learned curve (on R2, the body or both).</summary>
        ShiftCue,
        Kerbs,
        Puddles,
        Impacts,
        Shifts,
        Engine,
    }

    /// <summary>Where the shift cue is felt.</summary>
    public enum CuePlace
    {
        Trigger,
        Body,
        Both,
    }

    /// <summary>
    /// One live effect: on or off, how strong (0–1) and, for the ones that shake, how fast (Hz). The two
    /// slip effects also say where the shake starts on each axle, where it peaks, and from which pedal
    /// travel it counts.
    /// </summary>
    [DataContract]
    public sealed class FeelSetting
    {
        public FeelSetting(bool on, float strength, float hz = 0f, float hzTop = 0f, float slipStart = 0f, float slipFull = 0f, float pedal = 0f, float slipStartRear = 0f, float strengthStart = 0f, float? sens = null)
        {
            this.on = on;
            this.strength = strength;
            this.hz = hz;
            this.hzTop = hzTop;
            this.slipStart = slipStart;
            this.slipFull = slipFull;
            this.pedal = pedal;
            this.slipStartRear = slipStartRear;
            this.strengthStart = strengthStart;
            this.sens = sens;
        }

        [DataMember(Order = 1)] public bool on;
        [DataMember(Order = 2)] public float strength;
        /// <summary>The shake's frequency in hertz (for a slip effect, at the start); 0 for the effects that do not shake.</summary>
        [DataMember(Order = 3)] public float hz;
        /// <summary>A slip effect's frequency at <see cref="slipFull"/>; in between it follows the slip.</summary>
        [DataMember(Order = 4)] public float hzTop;
        /// <summary>The front tyres' slip where a slip effect starts, as a share of the grip limit (1 = the limit).</summary>
        [DataMember(Order = 5)] public float slipStart;
        /// <summary>The front axle's slip plus the rear axle's where a slip effect reaches <see cref="hzTop"/>.</summary>
        [DataMember(Order = 6)] public float slipFull;
        /// <summary>The pedal travel (0–1) from which a slip effect counts.</summary>
        [DataMember(Order = 7)] public float pedal;
        /// <summary>The rear tyres' slip where a slip effect starts.</summary>
        [DataMember(Order = 8)] public float slipStartRear;
        /// <summary>
        /// The Xbox's effects that grow with the slip (ADR-0035): the strength where the slip starts, climbing
        /// to <see cref="strength"/> at its top. The DualSense keeps one strength (Race Element's amplitude),
        /// so it leaves this at 0, which is never written; 0 in a file means "not set".
        /// </summary>
        [DataMember(Order = 9, EmitDefaultValue = false)] public float strengthStart;
        /// <summary>
        /// The Xbox's four slip effects (ADR-0039 proposal): how early the weak warning comes before "perdeu", 0–1 (the
        /// page shows 0–100; 0 = only when lost; see <see cref="SlipScale"/>). Null means never set: a file from before
        /// it, which <see cref="XboxFeel.Clean"/> moves once to the default, and every other effect and the DualSense,
        /// which never write it.
        /// </summary>
        [DataMember(Order = 10, EmitDefaultValue = false)] public float? sens;

        /// <summary>The strength when on, 0 when off.</summary>
        public float Use => on ? Math.Max(0f, Math.Min(1f, strength)) : 0f;

        /// <summary>A slip effect's frequency at <paramref name="share"/> (0 at the start, 1 at the top).</summary>
        public int HzAt(float share) => (int)Math.Round(hz + (hzTop - hz) * Math.Max(0f, Math.Min(1f, share)), MidpointRounding.AwayFromZero);

        // The reader does not run the constructor; NaN marks a file written before these existed.
        [OnDeserializing]
        private void Unset(StreamingContext context)
        {
            hzTop = slipStart = slipFull = pedal = slipStartRear = float.NaN;
        }
    }

    /// <summary>
    /// The player's choices for the live effects, saved with the app's settings. Everything starts on
    /// except the gear change and the engine, which the owner wanted only as options (2026-12-03), and the
    /// master switch, so a player who uses DSX is not surprised.
    /// </summary>
    [DataContract]
    public sealed class PadFeel
    {
        /// <summary>The live effects run while driving.</summary>
        [DataMember(Order = 1)] public bool live;
        /// <summary>The body haptics overall (the lab's samples too), 0–1.</summary>
        [DataMember(Order = 2)] public float body = 0.8f;
        [DataMember(Order = 3)] public FeelSetting? brakeWeight;
        [DataMember(Order = 4)] public FeelSetting? brakeLock;
        [DataMember(Order = 5)] public FeelSetting? throttleWeight;
        [DataMember(Order = 6)] public FeelSetting? wheelspin;
        /// <summary>Took the place of the limiter buzz (the owner: at the ideal shift point, not at the limiter).</summary>
        [DataMember(Order = 7)] public FeelSetting? shiftCue;
        [DataMember(Order = 8)] public FeelSetting? kerbs;
        [DataMember(Order = 9)] public FeelSetting? puddles;
        [DataMember(Order = 10)] public FeelSetting? impacts;
        [DataMember(Order = 11)] public FeelSetting? shifts;
        [DataMember(Order = 12)] public FeelSetting? engine;
        /// <summary>The brake weight's curve: 0 an even ramp, 1 light for longer and firm at the end.</summary>
        [DataMember(Order = 13)] public float brakeCurve = TriggerSamples.DefaultCurve;
        /// <summary>Where the shift cue is felt: a <see cref="CuePlace"/> name.</summary>
        [DataMember(Order = 14)] public string cuePlace = nameof(CuePlace.Trigger);
        /// <summary>
        /// "Test on change" (the owner, 2026-12-03): letting go of a setting plays that effect for a few
        /// seconds with the new value, away from the game. Off until the player turns it on.
        /// </summary>
        [DataMember(Order = 15)] public bool tryOnChange;

        public PadFeel()
        {
            Clean();
        }

        public static FeelSetting Default(FeelEffect effect) => effect switch
        {
            FeelEffect.BrakeWeight => new FeelSetting(true, 0.75f),
            // Race Element as the owner set it, measured from its commands (2026-12-03): a quarter of the
            // grip limit on either axle starts it (the throttle's front only at 3.3), the frequency
            // follows front plus rear up to 6.2 (brake) or 3.4 (throttle), amplitude 8 and 7 of 8 (85% is level 7).
            FeelEffect.BrakeLock => new FeelSetting(true, 1f, 3f, 87f, 0.25f, 6.2f, 0.03f, 0.25f),
            FeelEffect.ThrottleWeight => new FeelSetting(true, 0.25f),
            FeelEffect.Wheelspin => new FeelSetting(true, 0.85f, 6f, 96f, 3.3f, 3.4f, 0.15f, 0.25f),
            FeelEffect.ShiftCue => new FeelSetting(true, 0.6f, 60f),
            FeelEffect.Kerbs => new FeelSetting(true, 0.8f, 80f),
            FeelEffect.Puddles => new FeelSetting(true, 0.5f, 120f),
            FeelEffect.Impacts => new FeelSetting(true, 0.8f, 45f),
            FeelEffect.Shifts => new FeelSetting(false, 0.5f, 70f),
            _ => new FeelSetting(false, 0.3f),
        };

        /// <summary>
        /// The frequencies a shaking effect can take, or null for a weight or the engine (whose buzz
        /// follows the rpm). The slip effects go down to a slow knock (Race Element's brake starts at
        /// 3 Hz); the body's actuators answer best from about 20 to 300 Hz.
        /// </summary>
        public static (float min, float max)? HzRange(FeelEffect effect) => effect switch
        {
            FeelEffect.BrakeLock => (1f, 150f),
            FeelEffect.Wheelspin => (1f, 150f),
            FeelEffect.ShiftCue => (10f, 200f),
            FeelEffect.Kerbs => (20f, 300f),
            FeelEffect.Puddles => (20f, 300f),
            FeelEffect.Impacts => (20f, 200f),
            FeelEffect.Shifts => (20f, 200f),
            _ => null,
        };

        /// <summary>Whether the effect is felt on a trigger (else on the body; the shift cue can be either).</summary>
        public static bool OnTrigger(FeelEffect effect) => effect <= FeelEffect.ShiftCue;

        /// <summary>The two effects that start before the grip limit and shake faster as the tyre slips more.</summary>
        public static bool FollowsSlip(FeelEffect effect) => effect == FeelEffect.BrakeLock || effect == FeelEffect.Wheelspin;

        /// <summary>The slip where a slip effect can start on an axle, and the sum of both axles where it can peak (1 = the grip limit).</summary>
        public const float SlipMin = 0.05f, SlipMax = 4f, SlipFullMax = 8f;

        public FeelSetting this[FeelEffect effect] => effect switch
        {
            FeelEffect.BrakeWeight => brakeWeight!,
            FeelEffect.BrakeLock => brakeLock!,
            FeelEffect.ThrottleWeight => throttleWeight!,
            FeelEffect.Wheelspin => wheelspin!,
            FeelEffect.ShiftCue => shiftCue!,
            FeelEffect.Kerbs => kerbs!,
            FeelEffect.Puddles => puddles!,
            FeelEffect.Impacts => impacts!,
            FeelEffect.Shifts => shifts!,
            _ => engine!,
        };

        public CuePlace Cue => Enum.TryParse<CuePlace>(cuePlace, out var place) ? place : CuePlace.Trigger;

        public bool CueOnTrigger => Cue != CuePlace.Body;

        public bool CueOnBody => Cue != CuePlace.Trigger;

        /// <summary>Fills what an older or hand-edited file lacks and pulls numbers into range.</summary>
        public PadFeel Clean()
        {
            brakeWeight = Fix(brakeWeight, FeelEffect.BrakeWeight);
            brakeLock = Fix(brakeLock, FeelEffect.BrakeLock);
            throttleWeight = Fix(throttleWeight, FeelEffect.ThrottleWeight);
            wheelspin = Fix(wheelspin, FeelEffect.Wheelspin);
            shiftCue = Fix(shiftCue, FeelEffect.ShiftCue);
            kerbs = Fix(kerbs, FeelEffect.Kerbs);
            puddles = Fix(puddles, FeelEffect.Puddles);
            impacts = Fix(impacts, FeelEffect.Impacts);
            shifts = Fix(shifts, FeelEffect.Shifts);
            engine = Fix(engine, FeelEffect.Engine);
            body = float.IsNaN(body) ? 0.8f : Math.Max(0f, Math.Min(1f, body));
            brakeCurve = float.IsNaN(brakeCurve) ? TriggerSamples.DefaultCurve : Math.Max(0f, Math.Min(1f, brakeCurve));
            cuePlace = Cue.ToString();
            return this;
        }

        private static FeelSetting Fix(FeelSetting? s, FeelEffect effect)
        {
            var fresh = Default(effect);
            if (s == null) return fresh;
            // The lock pulse and the wheelspin shake became slip effects, then followed Race Element's
            // combined slip per axle (both 2026-12-03): a file from before meant something else by its
            // numbers, so they start again from the new ones; on or off stays.
            if (FollowsSlip(effect) && (float.IsNaN(s.hzTop) || float.IsNaN(s.slipStartRear)))
            {
                fresh.on = s.on;
                return fresh;
            }
            s.strength = float.IsNaN(s.strength) ? fresh.strength : Math.Max(0f, Math.Min(1f, s.strength));
            var range = HzRange(effect);
            s.hz = Hz(s.hz, fresh.hz, range);
            if (!FollowsSlip(effect))
            {
                s.hzTop = s.slipStart = s.slipFull = s.pedal = s.slipStartRear = 0f;
                return s;
            }
            s.hzTop = Hz(s.hzTop, fresh.hzTop, range);
            s.slipStart = Pull(s.slipStart, fresh.slipStart, SlipMin, SlipMax);
            s.slipStartRear = Pull(s.slipStartRear, fresh.slipStartRear, SlipMin, SlipMax);
            s.slipFull = Pull(s.slipFull, fresh.slipFull, 0.25f, SlipFullMax);
            s.pedal = Pull(s.pedal, fresh.pedal, 0f, 0.5f);
            return s;
        }

        private static float Hz(float value, float fresh, (float min, float max)? range)
        {
            if (range == null) return 0f;
            if (float.IsNaN(value) || value <= 0f) return fresh;
            return Math.Max(range.Value.min, Math.Min(range.Value.max, value));
        }

        private static float Pull(float value, float fresh, float min, float max) =>
            float.IsNaN(value) ? fresh : Math.Max(min, Math.Min(max, value));

        // The reader does not run the constructor: an older file would come back with these at 0.
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            body = 0.8f;
            brakeCurve = TriggerSamples.DefaultCurve;
            cuePlace = nameof(CuePlace.Trigger);
        }
    }

    /// <summary>
    /// The DualSense's two slip effects in the words of the Xbox's "when to warn" (the owner, 2026-12-23: the same look, each
    /// controller working its own way): 0 to 100 from only when it is lost to where the effect comes set, a quarter of the
    /// grip limit. Nothing new is kept and the shake's rule does not change: the number is read from where the shake starts
    /// and writes there. In between, the start falls by equal shares (3 → 0.25 for the brake, 1.5 → 0.25 for the throttle).
    /// </summary>
    public static class PadWarn
    {
        /// <summary>The start at 100: what Race Element used with the owner's settings.</summary>
        public const float Earliest = 0.25f;

        /// <summary>The slip where the tyre is lost, as for the Xbox: a wheel locked or a driven wheel spinning.</summary>
        public static float Lost(FeelEffect effect) => effect == FeelEffect.BrakeLock ? SlipScale.LockLost : SlipScale.SpinLost;

        /// <summary>The slip where the shake starts at <paramref name="sens"/> (0–1).</summary>
        public static float Line(FeelEffect effect, float sens)
        {
            if (float.IsNaN(sens) || sens <= 0f) return Lost(effect);
            if (sens >= 1f) return Earliest;
            return Lost(effect) * (float)Math.Pow(Earliest / Lost(effect), sens);
        }

        /// <summary>Where the effect stands on the scale now (0–1); the numbers set by hand past its ends read as the end.</summary>
        public static float SensOf(FeelEffect effect, FeelSetting s)
        {
            var line = effect == FeelEffect.BrakeLock ? Math.Min(s.slipStart, s.slipStartRear) : s.slipStartRear;
            if (!(line > Earliest)) return 1f;
            var lost = Lost(effect);
            return line >= lost ? 0f : (float)(Math.Log(lost / line) / Math.Log(lost / Earliest));
        }

        /// <summary>
        /// Moves the start: both axles under braking; on the throttle the rear alone, since the front there counts only when
        /// it slips a lot (3.3, or what the player set by hand).
        /// </summary>
        public static void Set(FeelEffect effect, FeelSetting s, float sens)
        {
            s.slipStartRear = Line(effect, sens);
            if (effect == FeelEffect.BrakeLock) s.slipStart = s.slipStartRear;
        }

        /// <summary>The start in words, by how far it is from the grip limit (1).</summary>
        public static SlipBand Band(FeelEffect effect, float sens)
        {
            var line = Line(effect, sens);
            if (line >= Lost(effect)) return SlipBand.OnlyWhenLost;
            if (line > 1.2f) return SlipBand.RightBefore;
            if (line >= 0.9f) return SlipBand.AtTheLimit;
            return line >= 0.5f ? SlipBand.ABitBefore : SlipBand.BeforeTheLimit;
        }
    }

    /// <summary>
    /// The triggers from the telemetry (ADR-0026, stage 2). L2: the pedal's weight along a curve (the
    /// controller does the curve itself, zone by zone, so it follows the finger without delay), and a
    /// shake while the braked tyres slip. R2: a light weight, a shake while the driven tyres slip, and
    /// the shift cue at the ideal point.
    /// </summary>
    /// <remarks>
    /// The slip shakes do what Race Element did with the owner's settings, as measured from its commands
    /// next to the telemetry (2026-12-03): they follow the game's combined slip (braking and cornering
    /// together; 1 is the grip limit), start when either axle passes its start (a quarter of the limit),
    /// so the car is felt leaving rather than gone, and their frequency climbs with the front axle's slip
    /// plus the rear's, from a slow knock to a buzz. The amplitude stays. Like Race Element's, they follow
    /// each packet with no hold: on the recording, a 90 ms hold was the only difference left, and it made
    /// R2 shake 8% of the time when Race Element did not. The shift cue comes from the speedometer (the
    /// engine's learned curve, a reaction time early) and is held a moment, so it is felt even when it
    /// lasts one packet. Deterministic: time comes in.
    /// </remarks>
    public sealed class LiveTriggers
    {
        public const long Hold = 90;

        private long _cueUntil = long.MinValue;

        /// <param name="shiftNow">The speedometer says shift up now (full throttle at the ideal point).</param>
        public (TriggerEffect left, TriggerEffect right) Update(Packet p, PadFeel feel, long nowMs, bool shiftNow = false)
        {
            if (!p.HasCar)
            {
                _cueUntil = long.MinValue;
                return (TriggerEffect.Off, TriggerEffect.Off);
            }

            var brake = feel.brakeLock!;
            TriggerEffect left;
            if (brake.Use > 0f && Pressed(p.Brake01, brake.pedal) && Slipping(p, brake, out var locking)) left = SlipShake(brake, locking);
            else left = TriggerSamples.BrakeCurve(feel.brakeWeight!.Use, feel.brakeCurve);

            var spin = feel.wheelspin!;
            var spinning = 0f;
            var spins = spin.Use > 0f && Pressed(p.Throttle01, spin.pedal) && Slipping(p, spin, out spinning);
            if (shiftNow) _cueUntil = nowMs + Hold;
            TriggerEffect right;
            // The cue first: spinning at the shift point is common in the low gears, and the cue is what to act on.
            if (feel.shiftCue!.Use > 0f && feel.CueOnTrigger && nowMs < _cueUntil)
                right = TriggerEffect.Vibration(1, TriggerSamples.Level(feel.shiftCue.Use), (int)feel.shiftCue.hz);
            else if (spins) right = SlipShake(spin, spinning);
            else right = TriggerSamples.Make(TriggerSample.ThrottleWeight, feel.throttleWeight!.Use);
            return (left, right);
        }

        /// <summary>
        /// A slip effect's shake at <paramref name="share"/> of the way from its start to its top: the
        /// strength stays (Race Element's amplitude), the frequency follows. Over the whole travel, so it is
        /// felt however lightly the trigger is pressed.
        /// </summary>
        public static TriggerEffect SlipShake(FeelSetting s, float share) =>
            TriggerEffect.Vibration(0, Math.Max(1, TriggerSamples.Level(s.Use)), s.HzAt(share));

        /// <summary>
        /// Whether either axle's combined slip passed its start; <paramref name="share"/> is then where
        /// front plus rear sits on the way to <see cref="FeelSetting.slipFull"/> (0–1).
        /// </summary>
        public static bool Slipping(Packet p, FeelSetting s, out float share)
        {
            var c = p.TireCombinedSlip;
            var front = Math.Max(Math.Abs(c.FrontLeft), Math.Abs(c.FrontRight));
            var rear = Math.Max(Math.Abs(c.RearLeft), Math.Abs(c.RearRight));
            share = Math.Min(1f, (front + rear) / Math.Max(0.01f, s.slipFull));
            return front > s.slipStart || rear > s.slipStartRear;
        }

        /// <summary>The pedal is down at least <paramref name="from"/> (and at all).</summary>
        private static bool Pressed(float pedal, float from) => pedal > 0f && pedal >= from;

        /// <summary>
        /// What one effect puts on its trigger, to try it away from the road: (left, right), null for the
        /// trigger it leaves alone, both null for a body effect. <paramref name="progress"/> (0–1) is how
        /// far a slip effect has gone from its start to its top.
        /// </summary>
        public static (TriggerEffect? left, TriggerEffect? right) Sample(FeelEffect effect, PadFeel feel, float progress = 1f)
        {
            var s = feel[effect];
            switch (effect)
            {
                case FeelEffect.BrakeWeight: return (TriggerSamples.BrakeCurve(s.Use, feel.brakeCurve), null);
                case FeelEffect.BrakeLock: return (SlipShake(s, progress), null);
                case FeelEffect.ThrottleWeight: return (null, TriggerSamples.Make(TriggerSample.ThrottleWeight, s.Use));
                case FeelEffect.Wheelspin: return (null, SlipShake(s, progress));
                case FeelEffect.ShiftCue:
                    return feel.CueOnTrigger ? (null, TriggerEffect.Vibration(1, TriggerSamples.Level(s.Use), (int)s.hz)) : (null, null);
                default: return (null, null);
            }
        }

        /// <summary>Where <paramref name="value"/> sits between start (0) and full (1).</summary>
        public static float Share(float value, float start, float full) =>
            value <= start ? 0f : Math.Min(1f, (value - start) / (full - start));
    }

    /// <summary>What the continuous rumble should play now. Made whole and swapped in one go.</summary>
    public sealed class RumbleTarget
    {
        public static readonly RumbleTarget Silent = new RumbleTarget();

        /// <summary>The kerb's level on each side (0–1), its knocks per second and its tone (Hz).</summary>
        public float KerbLeft, KerbRight, KerbRate = 20f, KerbHz = 80f;
        /// <summary>Water under the tyres (0–1) and how deep its rumble goes (Hz, the noise's cutoff).</summary>
        public float Puddle, PuddleHz = 120f;
        /// <summary>The engine's level (0–1) and its buzz (Hz, the cylinders' firing rate).</summary>
        public float Engine, EngineHz = 60f;
        /// <summary>The shift cue on the body (0–1) and its buzz (Hz).</summary>
        public float Cue, CueHz = 60f;
    }

    /// <summary>
    /// The continuous part of the live body haptics: kerbs and rough edges on their own side, puddles,
    /// the engine and the shift cue. Its target is set from the telemetry thread and eased in the sound
    /// thread.
    /// </summary>
    public sealed class LiveRumble : HapticVoice
    {
        private const double Ease = 0.010;
        /// <summary>The cue's buzz comes and goes this many times a second, so it stands apart from a kerb.</summary>
        private const double CueBeat = 12;

        private volatile RumbleTarget _target = RumbleTarget.Silent;
        private volatile bool _ended;
        private readonly float _seconds;
        private long _played;
        private float _kl, _kr, _pd, _en, _cu;
        private double _bumpPhase, _sinceBump, _enginePhase, _cuePhase, _beat;
        private float _low, _hum;
        private Noise _noise = new Noise(11);

        /// <param name="seconds">0 plays until <see cref="End"/>; more plays that long (a test of one effect).</param>
        public LiveRumble(float seconds = 0f) : base(1e6f, 1f, 0f)
        {
            _seconds = Math.Max(0f, seconds);
        }

        public void Set(RumbleTarget target) => _target = target ?? RumbleTarget.Silent;

        public void Quiet() => _target = RumbleTarget.Silent;

        /// <summary>Ends the voice (no telemetry): the sound can then stop.</summary>
        public void End() => _ended = true;

        public bool Ended => _ended;

        protected override float Sample(double t, int rate) => 0f;

        public override bool Mix(float[] left, float[] right, int frames, int rate)
        {
            if (_ended) return false;
            // A timed test: its length in frames, now that the rate is known.
            var limit = _seconds > 0f ? (long)(_seconds * rate) : long.MaxValue;
            var target = _target;
            var a = (float)(1 - Math.Exp(-1.0 / (Ease * rate)));
            var lowA = (float)(1 - Math.Exp(-2 * Math.PI * Math.Max(10f, target.PuddleHz) / rate));
            var humA = (float)(1 - Math.Exp(-2 * Math.PI * 300 / rate));
            var kerbRate = Math.Max(1f, target.KerbRate);
            // The one-pole filter's level falls with the square root of its cutoff; this keeps the water as
            // strong at any cutoff as at the first one (120 Hz).
            var waterGain = 3f * (float)Math.Sqrt(120f / Math.Max(10f, target.PuddleHz));
            for (var i = 0; i < frames; i++, _played++)
            {
                if (_played >= limit)
                {
                    _ended = true;
                    return false;
                }
                _kl += a * (target.KerbLeft - _kl);
                _kr += a * (target.KerbRight - _kr);
                _pd += a * (target.Puddle - _pd);
                _en += a * (target.Engine - _en);
                _cu += a * (target.Cue - _cu);
                _bumpPhase += kerbRate / rate;
                if (_bumpPhase >= 1)
                {
                    _bumpPhase -= 1;
                    _sinceBump = 0;
                }
                var bump = (float)(Math.Sin(2 * Math.PI * target.KerbHz * _sinceBump) * Math.Exp(-_sinceBump / 0.02));
                _sinceBump += 1.0 / rate;
                _low += lowA * (_noise.Next() - _low);
                var water = _low * waterGain;
                _enginePhase = (_enginePhase + target.EngineHz / rate) % 1.0;
                _hum += humA * ((float)(_enginePhase * 2 - 1) - _hum);
                _cuePhase = (_cuePhase + target.CueHz / rate) % 1.0;
                _beat = (_beat + CueBeat / rate) % 1.0;
                var cue = _beat < 0.6 ? (float)Math.Sin(2 * Math.PI * _cuePhase) : 0f;
                var shared = _pd * water + _en * _hum + _cu * cue;
                left[i] += _kl * bump + shared;
                right[i] += _kr * bump + shared;
            }
            return true;
        }
    }

    /// <summary>
    /// The body haptics from the telemetry (ADR-0026, stage 2): sets the continuous <see cref="Rumble"/>
    /// and plays one-off knocks for hits and landings and, if wanted, gear changes.
    /// </summary>
    public sealed class LiveHaptics
    {
        /// <summary>A jump of the acceleration between two packets (m/s²) that counts as a hit or a landing; 0.6 a minute in the owner's laps.</summary>
        public const float JoltStart = 20f, JoltFull = 80f;
        public const long JoltGap = 150;
        /// <summary>Two packets further apart than this do not compare (a pause, a lost packet).</summary>
        public const long PacketGap = 50;

        private int _gear = -1;
        private float _ax, _ay, _az;
        // Half the range, so "now minus the last hit" cannot overflow.
        private long _lastAt = long.MinValue, _lastJolt = long.MinValue / 2, _cueUntil = long.MinValue;

        public LiveRumble Rumble { get; private set; } = new LiveRumble();

        /// <summary>A fresh continuous voice, after the last one ended.</summary>
        public LiveRumble Renew()
        {
            Rumble = new LiveRumble();
            return Rumble;
        }

        /// <summary>Where a value of FH6's surface rumble (0.1–0.6) lands: the smallest is still felt.</summary>
        public static float KerbLevel(float surface) => surface <= 0.01f ? 0f : 0.45f + 0.55f * Math.Min(1f, (surface - 0.1f) / 0.5f);

        /// <summary>The engine's buzz: the cylinders' firing rate (two strokes per turn for four-stroke engines).</summary>
        public static float EngineHz(float rpm, int cylinders) => Math.Max(20f, Math.Min(250f, rpm / 60f * Math.Max(1, cylinders) / 2f));

        /// <param name="shiftNow">The speedometer says shift up now (full throttle at the ideal point).</param>
        public void Update(Packet p, PadFeel feel, long nowMs, Action<HapticVoice> play, bool shiftNow = false)
        {
            if (!p.HasCar)
            {
                Rumble.Quiet();
                _gear = -1;
                _lastAt = long.MinValue;
                _cueUntil = long.MinValue;
                return;
            }
            var s = p.SurfaceRumble;
            var kerbs = feel.kerbs!.Use;
            if (shiftNow) _cueUntil = nowMs + LiveTriggers.Hold;
            Rumble.Set(new RumbleTarget
            {
                KerbLeft = kerbs * KerbLevel(Math.Max(s.FrontLeft, s.RearLeft)),
                KerbRight = kerbs * KerbLevel(Math.Max(s.FrontRight, s.RearRight)),
                KerbRate = Math.Max(8f, Math.Min(45f, p.Speed / 1.2f)),
                KerbHz = feel.kerbs.hz,
                Puddle = feel.puddles!.Use * Math.Min(1f, p.PuddleDepth.Max),
                PuddleHz = feel.puddles.hz,
                Engine = feel.engine!.Use * (0.3f + 0.7f * p.Throttle01) * 0.5f,
                EngineHz = EngineHz(p.CurrentEngineRpm, p.NumCylinders),
                Cue = feel.CueOnBody && nowMs < _cueUntil ? feel.shiftCue!.Use : 0f,
                CueHz = feel.shiftCue!.hz,
            });

            if (_lastAt != long.MinValue && nowMs - _lastAt <= PacketGap && feel.impacts!.Use > 0f && nowMs - _lastJolt >= JoltGap)
            {
                float dx = p.AccelerationX - _ax, dy = p.AccelerationY - _ay, dz = p.AccelerationZ - _az;
                var jolt = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (jolt > JoltStart)
                {
                    _lastJolt = nowMs;
                    var gain = feel.impacts.Use * (0.35f + 0.65f * LiveTriggers.Share(jolt, JoltStart, JoltFull));
                    // A hit from the side leans to that side; the push is the other way round.
                    var pan = Math.Max(-0.6f, Math.Min(0.6f, -dx / jolt));
                    play(Hit(feel.impacts.hz, gain, pan, (uint)nowMs));
                }
            }
            if (feel.shifts!.Use > 0f && _gear > 0 && p.Gear > 0 && p.Gear != _gear)
                play(Knock(feel.shifts.hz, feel.shifts.Use));
            _gear = p.Gear;
            _ax = p.AccelerationX;
            _ay = p.AccelerationY;
            _az = p.AccelerationZ;
            _lastAt = nowMs;
        }

        private static HapticVoice Hit(float hz, float gain, float pan, uint seed) => new Thump(hz, 0.09f, 0.35f, gain, pan, 0.4f, seed);

        private static HapticVoice Knock(float hz, float gain) => new Thump(hz, 0.025f, 0.12f, gain);

        /// <summary>
        /// One body effect as the road would play it, with the player's settings, to try it away from the
        /// road; null for an effect felt only on a trigger. <paramref name="side"/> −1 or 1 picks the kerb's side.
        /// </summary>
        public static HapticVoice? Sample(FeelEffect effect, PadFeel feel, int side = -1)
        {
            var s = feel[effect];
            switch (effect)
            {
                case FeelEffect.Kerbs:
                    return Timed(new RumbleTarget { KerbLeft = side < 0 ? s.Use : 0f, KerbRight = side < 0 ? 0f : s.Use, KerbRate = 25f, KerbHz = s.hz }, 1.2f);
                case FeelEffect.Puddles:
                    return Timed(new RumbleTarget { Puddle = s.Use, PuddleHz = s.hz }, 1.5f);
                case FeelEffect.Engine:
                    return Timed(new RumbleTarget { Engine = s.Use * 0.5f, EngineHz = EngineHz(4500f, 6) }, 1.5f);
                case FeelEffect.ShiftCue:
                    return feel.CueOnBody ? Timed(new RumbleTarget { Cue = s.Use, CueHz = s.hz }, 1f) : null;
                case FeelEffect.Impacts: return Hit(s.hz, s.Use, 0f, 1);
                case FeelEffect.Shifts: return Knock(s.hz, s.Use);
                default: return null;
            }
        }

        private static HapticVoice Timed(RumbleTarget target, float seconds)
        {
            var voice = new LiveRumble(seconds);
            voice.Set(target);
            return voice;
        }
    }
}
