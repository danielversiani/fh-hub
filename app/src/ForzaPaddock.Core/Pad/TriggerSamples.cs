using System;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>The trigger effects the controller lab lets the player try (ADR-0026, stage 1).</summary>
    public enum TriggerSample
    {
        Off,
        /// <summary>A brake pedal that firms up along its travel, along a curve.</summary>
        BrakeRamp,
        /// <summary>A light pedal that meets a hard wall: where the wheels would lock.</summary>
        BrakeWall,
        /// <summary>The pedal kicking back, like ABS working.</summary>
        Abs,
        /// <summary>The throttle shaking, like the rear wheels spinning.</summary>
        Wheelspin,
        /// <summary>A light, even weight on the throttle.</summary>
        ThrottleWeight,
    }

    public static class TriggerSamples
    {
        /// <summary>The brake's curve to start with: in between an even ramp (0) and a steep one (1).</summary>
        public const float DefaultCurve = 0.5f;

        /// <summary>The frequency each shaking sample starts with, in hertz.</summary>
        public static int DefaultFrequency(TriggerSample sample) => sample == TriggerSample.Abs ? 22 : sample == TriggerSample.Wheelspin ? 45 : 0;

        /// <summary>
        /// The effect for a sample. <paramref name="strength"/> runs 0–1 (0 is no force at all);
        /// <paramref name="frequency"/> is used by the shaking samples; <paramref name="wall"/> is the
        /// zone (1–9) where the brake wall starts; <paramref name="curve"/> shapes the brake ramp (see
        /// <see cref="BrakeCurve"/>).
        /// </summary>
        public static TriggerEffect Make(TriggerSample sample, float strength, int frequency = 0, int wall = 6, float curve = DefaultCurve)
        {
            var level = Level(strength);
            if (level == 0 || sample == TriggerSample.Off) return TriggerEffect.Off;
            if (frequency <= 0) frequency = DefaultFrequency(sample);
            switch (sample)
            {
                case TriggerSample.BrakeRamp:
                    return BrakeCurve(strength, curve);
                case TriggerSample.BrakeWall:
                    {
                        wall = Math.Max(1, Math.Min(9, wall));
                        var zones = new int[TriggerEffect.Zones];
                        for (var i = 1; i < TriggerEffect.Zones; i++) zones[i] = i < wall ? 1 : level;
                        return TriggerEffect.ZoneFeedback(zones);
                    }
                case TriggerSample.Abs:
                    return TriggerEffect.Vibration(2, level, frequency);
                case TriggerSample.Wheelspin:
                    return TriggerEffect.Vibration(1, level, frequency);
                case TriggerSample.ThrottleWeight:
                    return TriggerEffect.Feedback(1, level);
                default:
                    return TriggerEffect.Off;
            }
        }

        /// <summary>
        /// A brake pedal that firms up along its whole travel, zone by zone: the lightest force (1) just
        /// past rest and the full <paramref name="strength"/> at the bottom. <paramref name="curve"/> 0 is an
        /// even ramp; towards 1 the pedal stays light for longer and firms up faster near the end, like a
        /// real pedal. Zone 0 (the trigger at rest) stays free.
        /// </summary>
        /// <remarks>
        /// The owner found the even 1-to-4 ramp felt like a fixed point, not a progression (2026-12-03):
        /// the lightest levels are hard to feel, so only the last steps stood out. The curve now reaches
        /// the strength in full and uses every level in between.
        /// </remarks>
        public static TriggerEffect BrakeCurve(float strength, float curve = DefaultCurve)
        {
            var peak = Level(strength);
            if (peak == 0) return TriggerEffect.Off;
            curve = float.IsNaN(curve) ? DefaultCurve : Math.Max(0f, Math.Min(1f, curve));
            var power = 1.0 + 2.0 * curve;
            var zones = new int[TriggerEffect.Zones];
            for (var i = 1; i < zones.Length; i++)
            {
                var share = Math.Pow((i - 1) / (double)(zones.Length - 2), power);
                zones[i] = Math.Max(1, (int)Math.Round(1 + (peak - 1) * share, MidpointRounding.AwayFromZero));
            }
            return TriggerEffect.ZoneFeedback(zones);
        }

        /// <summary>The force (0–8) in each of a feedback effect's 10 zones, 0 where the trigger is free.</summary>
        public static int[] Strengths(TriggerEffect effect)
        {
            var zones = new int[TriggerEffect.Zones];
            if (effect.Kind != TriggerKind.Feedback) return zones;
            var active = effect[1] | (effect[2] << 8);
            var packed = (uint)(effect[3] | (effect[4] << 8) | (effect[5] << 16) | (effect[6] << 24));
            for (var i = 0; i < zones.Length; i++)
                if ((active & (1 << i)) != 0) zones[i] = (int)((packed >> (3 * i)) & 7) + 1;
            return zones;
        }

        /// <summary>0–1 to the controller's 0–8.</summary>
        public static int Level(float strength)
        {
            if (float.IsNaN(strength) || strength <= 0) return 0;
            return Math.Min(8, (int)Math.Round(strength * 8, MidpointRounding.AwayFromZero));
        }
    }
}
