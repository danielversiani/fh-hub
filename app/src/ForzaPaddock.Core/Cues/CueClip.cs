using System;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>
    /// A recorded sound in memory, mono, −1 to 1: the player's own WAV or a phrase of the Windows voice (ADR-0036,
    /// item 6). The app keeps its copies at <see cref="CanonicalRate"/>.
    /// </summary>
    public sealed class CueClip
    {
        /// <summary>The rate of the app's copies (48 kHz, what most sound cards mix at).</summary>
        public const int CanonicalRate = 48000;
        /// <summary>What is kept before the sound starts, when the silence at the start is cut (s).</summary>
        public const float KeepBefore = 0.002f;
        /// <summary>What is kept after the sound ends, when the silence at the end is cut (s).</summary>
        public const float KeepAfter = 0.01f;
        /// <summary>The fade at the end of a clip that was cut (s).</summary>
        public const float CutFade = 0.05f;

        public CueClip(float[] samples, int rate)
        {
            Samples = samples;
            Rate = Math.Max(1, rate);
        }

        public float[] Samples { get; }
        public int Rate { get; }

        public float Seconds => Samples.Length / (float)Rate;

        public float Peak
        {
            get
            {
                var peak = 0f;
                foreach (var s in Samples) peak = Math.Max(peak, Math.Abs(s));
                return peak;
            }
        }

        /// <summary>What counts as sound: 5% of the peak, and never below the hiss of a quiet recording.</summary>
        private float Threshold => Math.Max(0.003f, Peak * 0.05f);

        /// <summary>
        /// Without the silence at the start, so the cue plays the moment it is asked for (ADR-0036, item 6: "com o
        /// silêncio do começo cortado para não atrasar"). Keeps <see cref="KeepBefore"/> before the sound. A silent clip
        /// comes back empty.
        /// </summary>
        public CueClip TrimLeadingSilence()
        {
            var threshold = Threshold;
            var first = Array.FindIndex(Samples, s => Math.Abs(s) >= threshold);
            if (first < 0) return new CueClip(new float[0], Rate);
            var from = Math.Max(0, first - (int)(KeepBefore * Rate));
            if (from == 0) return this;
            var kept = new float[Samples.Length - from];
            Array.Copy(Samples, from, kept, 0, kept.Length);
            return new CueClip(kept, Rate);
        }

        /// <summary>Without the silence at the end (keeps <see cref="KeepAfter"/> after the sound).</summary>
        public CueClip TrimTrailingSilence()
        {
            var threshold = Threshold;
            var last = Array.FindLastIndex(Samples, s => Math.Abs(s) >= threshold);
            if (last < 0) return new CueClip(new float[0], Rate);
            var to = Math.Min(Samples.Length, last + 1 + (int)(KeepAfter * Rate));
            if (to == Samples.Length) return this;
            var kept = new float[to];
            Array.Copy(Samples, kept, to);
            return new CueClip(kept, Rate);
        }

        /// <summary>The first <paramref name="seconds"/>, fading to silence over the last <see cref="CutFade"/>; the same clip when shorter.</summary>
        public CueClip Cut(float seconds)
        {
            var n = (int)(seconds * Rate);
            if (n >= Samples.Length) return this;
            var kept = new float[Math.Max(0, n)];
            Array.Copy(Samples, kept, kept.Length);
            var fade = Math.Min(kept.Length, (int)(CutFade * Rate));
            for (var i = 0; i < fade; i++) kept[kept.Length - 1 - i] *= i / (float)fade;
            return new CueClip(kept, Rate);
        }

        /// <summary>
        /// The clip scaled so its peak is <paramref name="peak"/> (the Windows voices come out at very different levels);
        /// the same clip when it is silent.
        /// </summary>
        public CueClip Normalise(float peak)
        {
            var now = Peak;
            if (now <= 0f) return this;
            var scale = peak / now;
            var scaled = new float[Samples.Length];
            for (var i = 0; i < scaled.Length; i++) scaled[i] = Samples[i] * scale;
            return new CueClip(scaled, Rate);
        }

        /// <summary>The clip at <see cref="CanonicalRate"/> (itself when it already is).</summary>
        public CueClip Canonical() => Rate == CanonicalRate ? this : new CueClip(Resampler.Convert(Samples, Rate, CanonicalRate), CanonicalRate);
    }
}
