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

        /// <summary>In 2% steps, so a change too small to feel is not sent.</summary>
        private static float Step(float v) => float.IsNaN(v) ? 0f : (float)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 50f) / 50f;

        public bool Equals(XboxMotors other) =>
            LeftMotor == other.LeftMotor && RightMotor == other.RightMotor && LeftTrigger == other.LeftTrigger && RightTrigger == other.RightTrigger;

        public override bool Equals(object? obj) => obj is XboxMotors m && Equals(m);

        public override int GetHashCode() => (LeftMotor, RightMotor, LeftTrigger, RightTrigger).GetHashCode();

        public override string ToString() => $"L {LeftMotor:0.00} R {RightMotor:0.00} LT {LeftTrigger:0.00} RT {RightTrigger:0.00}";
    }

    /// <summary>The live effects on an Xbox controller (ADR-0028): four on the triggers, three on the grips.</summary>
    public enum XboxEffect
    {
        BrakeLock,
        BrakeWeight,
        Wheelspin,
        ShiftCue,
        Kerbs,
        Impacts,
        Engine,
    }

    /// <summary>
    /// The player's choices for the Xbox controller, saved with the app's settings. The effects follow
    /// the DualSense's rules (<see cref="LiveTriggers"/>, <see cref="LiveHaptics"/>), with what an Xbox
    /// motor can do: it only shakes, at one strength, so a DualSense frequency becomes a rhythm here,
    /// pulses a second, and at the top of the range the motor stays on. Each effect keeps its settings
    /// in a <see cref="FeelSetting"/>, whose hz and hzTop are those pulses. Off until the player turns
    /// it on: the game's own vibration must be off first, or the two fight.
    /// </summary>
    [DataContract]
    public sealed class XboxFeel
    {
        /// <summary>From this many pulses a second the motor stays on: the packets come 60 times a second, so faster would not be a rhythm any more.</summary>
        public const float Steady = 15f;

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

        public XboxFeel()
        {
            Clean();
        }

        /// <summary>
        /// How each effect comes. The slip effects start where the DualSense's do (Race Element's, as the
        /// owner set it); their rhythm climbs from a slow pulse to the motor staying on. The brake's
        /// light weight and the engine are options, off (ADR-0028).
        /// </summary>
        public static FeelSetting Default(XboxEffect effect) => effect switch
        {
            XboxEffect.BrakeLock => new FeelSetting(true, 1f, 5f, Steady, 0.25f, 6.2f, 0.03f, 0.25f),
            XboxEffect.BrakeWeight => new FeelSetting(false, 0.25f),
            XboxEffect.Wheelspin => new FeelSetting(true, 0.8f, 6f, Steady, 3.3f, 3.4f, 0.15f, 0.25f),
            XboxEffect.ShiftCue => new FeelSetting(true, 0.8f, 10f),
            XboxEffect.Kerbs => new FeelSetting(true, 0.7f),
            XboxEffect.Impacts => new FeelSetting(true, 0.9f),
            _ => new FeelSetting(false, 0.2f),
        };

        /// <summary>The pulses a second an effect can take, or null for one with no rhythm of its own.</summary>
        public static (float min, float max)? RateRange(XboxEffect effect) => effect switch
        {
            XboxEffect.BrakeLock => (1f, Steady),
            XboxEffect.Wheelspin => (1f, Steady),
            XboxEffect.ShiftCue => (2f, Steady),
            _ => null,
        };

        /// <summary>Felt on a trigger (else on the grips).</summary>
        public static bool OnTrigger(XboxEffect effect) => effect <= XboxEffect.ShiftCue;

        /// <summary>The two effects that start before the grip limit and pulse faster as the tyre slips more.</summary>
        public static bool FollowsSlip(XboxEffect effect) => effect == XboxEffect.BrakeLock || effect == XboxEffect.Wheelspin;

        public FeelSetting this[XboxEffect effect] => effect switch
        {
            XboxEffect.BrakeLock => brakeLock!,
            XboxEffect.BrakeWeight => brakeWeight!,
            XboxEffect.Wheelspin => wheelspin!,
            XboxEffect.ShiftCue => shiftCue!,
            XboxEffect.Kerbs => kerbs!,
            XboxEffect.Impacts => impacts!,
            _ => engine!,
        };

        /// <summary>The overall strength, 0–1.</summary>
        public float Overall => float.IsNaN(overall) ? 1f : Math.Max(0f, Math.Min(1f, overall));

        /// <summary>Fills what an older or hand-edited file lacks and pulls numbers into range.</summary>
        public XboxFeel Clean()
        {
            brakeLock = Fix(brakeLock, XboxEffect.BrakeLock);
            brakeWeight = Fix(brakeWeight, XboxEffect.BrakeWeight);
            wheelspin = Fix(wheelspin, XboxEffect.Wheelspin);
            shiftCue = Fix(shiftCue, XboxEffect.ShiftCue);
            kerbs = Fix(kerbs, XboxEffect.Kerbs);
            impacts = Fix(impacts, XboxEffect.Impacts);
            engine = Fix(engine, XboxEffect.Engine);
            overall = Overall;
            return this;
        }

        private static FeelSetting Fix(FeelSetting? s, XboxEffect effect)
        {
            var fresh = Default(effect);
            if (s == null) return fresh;
            s.strength = float.IsNaN(s.strength) ? fresh.strength : Math.Max(0f, Math.Min(1f, s.strength));
            var range = RateRange(effect);
            s.hz = Rate(s.hz, fresh.hz, range);
            if (!FollowsSlip(effect))
            {
                s.hzTop = s.slipStart = s.slipFull = s.pedal = s.slipStartRear = 0f;
                return s;
            }
            s.hzTop = Rate(s.hzTop, fresh.hzTop, range);
            if (s.hzTop < s.hz) s.hzTop = s.hz;
            s.slipStart = Pull(s.slipStart, fresh.slipStart, PadFeel.SlipMin, PadFeel.SlipMax);
            s.slipStartRear = Pull(s.slipStartRear, fresh.slipStartRear, PadFeel.SlipMin, PadFeel.SlipMax);
            s.slipFull = Pull(s.slipFull, fresh.slipFull, 0.25f, PadFeel.SlipFullMax);
            s.pedal = Pull(s.pedal, fresh.pedal, 0f, 0.5f);
            return s;
        }

        private static float Rate(float value, float fresh, (float min, float max)? range)
        {
            if (range == null) return 0f;
            if (float.IsNaN(value) || value <= 0f) return fresh;
            return Math.Max(range.Value.min, Math.Min(range.Value.max, value));
        }

        private static float Pull(float value, float fresh, float min, float max) =>
            float.IsNaN(value) || value <= 0f && min > 0f ? fresh : Math.Max(min, Math.Min(max, value));

        // The reader does not run the constructor: a file without the overall strength would bring 0.
        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            overall = 1f;
        }
    }

    /// <summary>
    /// The four motors from the telemetry (ADR-0028), with the DualSense's rules: the left trigger pulses
    /// while the braked tyres slip (a lock, the ABS), the right trigger while the driven tyres spin and
    /// at the shift point, and the grips take kerbs and rough edges on their own side, and hits and
    /// landings on both, leaning to the side of the hit. Deterministic: time comes in.
    /// </summary>
    public sealed class LiveXbox
    {
        /// <summary>The shift cue is held this long, so a motor has time to spin up even when the cue lasts one packet.</summary>
        public const long CueHold = 200;
        /// <summary>A hit or a landing on the grips: how long it lasts, fading out.</summary>
        public const long HitMs = 220;

        private long _cueUntil = long.MinValue;
        private long _lastAt = long.MinValue, _hitAt = long.MinValue / 2;
        private float _ax, _ay, _az, _hit, _hitPan;

        /// <param name="shiftNow">The speedometer says shift up now (full throttle at the ideal point).</param>
        public XboxMotors Update(Packet p, XboxFeel feel, long nowMs, bool shiftNow = false)
        {
            if (!p.HasCar)
            {
                _cueUntil = long.MinValue;
                _lastAt = long.MinValue;
                _hit = 0f;
                return XboxMotors.Off;
            }

            // Left trigger: the lock's pulse, else the brake's light weight.
            var brake = feel.brakeLock!;
            float leftTrigger;
            if (brake.Use > 0f && Pressed(p.Brake01, brake.pedal) && LiveTriggers.Slipping(p, brake, out var locking))
                leftTrigger = Pulse(brake, locking, nowMs);
            else leftTrigger = feel.brakeWeight!.Use * p.Brake01;

            // Right trigger: the cue first (spinning at the shift point is common in the low gears), else the spin's pulse.
            if (shiftNow) _cueUntil = nowMs + CueHold;
            var cue = feel.shiftCue!;
            var spin = feel.wheelspin!;
            float rightTrigger = 0f;
            if (cue.Use > 0f && nowMs < _cueUntil) rightTrigger = Beat(cue.hz, nowMs) ? cue.Use : 0f;
            else if (spin.Use > 0f && Pressed(p.Throttle01, spin.pedal) && LiveTriggers.Slipping(p, spin, out var spinning))
                rightTrigger = Pulse(spin, spinning, nowMs);

            // The grips: kerbs on their side, knocking with the speed; hits on both; the engine on the light motor.
            var s = p.SurfaceRumble;
            var kerbs = feel.kerbs!.Use;
            var kerbBeat = Beat(KerbRate(p.Speed), nowMs);
            var leftMotor = kerbBeat ? kerbs * LiveHaptics.KerbLevel(Math.Max(s.FrontLeft, s.RearLeft)) : 0f;
            var rightMotor = kerbBeat ? kerbs * LiveHaptics.KerbLevel(Math.Max(s.FrontRight, s.RearRight)) : 0f;

            Jolt(p, feel.impacts!, nowMs);
            var since = nowMs - _hitAt;
            if (_hit > 0f && since < HitMs)
            {
                var hit = _hit * (1f - since / (float)HitMs);
                leftMotor = Math.Max(leftMotor, hit * Math.Min(1f, 1f - _hitPan));
                rightMotor = Math.Max(rightMotor, hit * Math.Min(1f, 1f + _hitPan));
            }

            var engine = feel.engine!.Use;
            if (engine > 0f)
            {
                var revs = p.EngineMaxRpm > 0f ? Math.Max(0.2f, Math.Min(1f, p.CurrentEngineRpm / p.EngineMaxRpm)) : 0.5f;
                rightMotor = Math.Max(rightMotor, engine * (0.3f + 0.7f * p.Throttle01) * revs);
            }

            return new XboxMotors(leftMotor, rightMotor, leftTrigger, rightTrigger).Times(feel.Overall);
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

        /// <summary>A slip effect at <paramref name="share"/> of the way from its start to its top: its strength, on the beat.</summary>
        public static float Pulse(FeelSetting s, float share, long nowMs) => Beat(s.hz + (s.hzTop - s.hz) * Math.Max(0f, Math.Min(1f, share)), nowMs) ? s.Use : 0f;

        /// <summary>Whether a motor pulsing <paramref name="rate"/> times a second is on now (half on, half off; on for good from <see cref="XboxFeel.Steady"/>).</summary>
        public static bool Beat(float rate, long nowMs)
        {
            if (rate >= XboxFeel.Steady) return true;
            if (rate <= 0f) return false;
            var period = 1000.0 / rate;
            var phase = ((nowMs % period) + period) % period;
            return phase < period / 2;
        }

        /// <summary>The kerb's knocks a second at this speed (m/s): the DualSense's, slowed for a motor; steady when fast.</summary>
        public static float KerbRate(float speed) => Math.Max(4f, Math.Min(XboxFeel.Steady, speed / 2.5f));

        /// <summary>The pedal is down at least <paramref name="from"/> (and at all).</summary>
        private static bool Pressed(float pedal, float from) => pedal > 0f && pedal >= from;

        /// <summary>
        /// One effect as the road would play it, to try it away from the road. <paramref name="progress"/>
        /// (0–1) is how far a slip effect has gone from its start to its top; <paramref name="side"/> −1 or 1
        /// picks the kerb's side; <paramref name="elapsedMs"/> is the time into the test.
        /// </summary>
        public static XboxMotors Sample(XboxEffect effect, XboxFeel feel, float progress, long elapsedMs, int side = -1)
        {
            var s = feel[effect];
            XboxMotors m;
            switch (effect)
            {
                case XboxEffect.BrakeLock: m = new XboxMotors(0f, 0f, Pulse(s, progress, elapsedMs), 0f); break;
                case XboxEffect.BrakeWeight: m = new XboxMotors(0f, 0f, s.Use * Math.Min(1f, progress * 1.5f), 0f); break;
                case XboxEffect.Wheelspin: m = new XboxMotors(0f, 0f, 0f, Pulse(s, progress, elapsedMs)); break;
                case XboxEffect.ShiftCue: m = new XboxMotors(0f, 0f, 0f, Beat(s.hz, elapsedMs) ? s.Use : 0f); break;
                case XboxEffect.Kerbs:
                    var knock = Beat(KerbRate(25f), elapsedMs) ? s.Use : 0f;
                    m = side < 0 ? new XboxMotors(knock, 0f, 0f, 0f) : new XboxMotors(0f, knock, 0f, 0f);
                    break;
                case XboxEffect.Impacts:
                    var hit = elapsedMs < HitMs ? s.Use * (1f - elapsedMs / (float)HitMs) : 0f;
                    m = new XboxMotors(hit, hit, 0f, 0f);
                    break;
                default: m = new XboxMotors(0f, s.Use * 0.65f, 0f, 0f); break;
            }
            return m.Times(feel.Overall);
        }

        /// <summary>How long trying an effect lasts (a hit is short).</summary>
        public static long SampleMs(XboxEffect effect) => effect == XboxEffect.Impacts ? HitMs + 50 : effect == XboxEffect.ShiftCue ? 1000 : 2500;
    }
}
