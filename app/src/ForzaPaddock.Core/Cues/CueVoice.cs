using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>
    /// One mono sound of the training cues, made at the rate of whatever plays it and always the same for the same
    /// settings (no randomness). Like the DualSense's <c>HapticVoice</c>, but for the ear: no pan, smooth (raised
    /// cosine) edges so no sound starts or ends with a click, and a place in the mixer's speech slot.
    /// </summary>
    public abstract class CueVoice
    {
        private const float DefaultAttack = 0.005f;
        private const float DefaultRelease = 0.015f;

        private readonly float _attack;
        private readonly float _release;

        protected CueVoice(float seconds, float gain, float attack = DefaultAttack, float release = DefaultRelease)
        {
            Seconds = Math.Max(0.005f, seconds);
            Gain = Math.Max(0f, gain);
            _attack = Math.Max(0f, Math.Min(attack, Seconds / 2f));
            _release = Math.Max(0f, Math.Min(release, Seconds / 2f));
        }

        public float Seconds { get; }
        public float Gain { get; }

        /// <summary>Frames already mixed.</summary>
        protected long Position;

        /// <summary>The voice's sample at <paramref name="t"/> seconds from its start, before gain and edges (−1 to 1).</summary>
        protected abstract float Sample(double t);

        /// <summary>Frames left at this rate (0 once it has ended).</summary>
        public long FramesLeft(int rate) => Math.Max(0, Total(rate) - Position);

        protected long Total(int rate) => (long)Math.Round(Seconds * rate);

        /// <summary>Adds the next frames to a mono buffer from its start; false once the voice has ended.</summary>
        public bool Mix(float[] mono, int frames, int rate) => Mix(mono, 0, frames, rate);

        /// <summary>Adds the next <paramref name="frames"/> frames to <paramref name="mono"/> from <paramref name="offset"/>; false once the voice has ended.</summary>
        public virtual bool Mix(float[] mono, int offset, int frames, int rate)
        {
            var total = Total(rate);
            for (var i = 0; i < frames && Position < total; i++, Position++)
            {
                var t = (double)Position / rate;
                mono[offset + i] += Sample(t) * Gain * Edge(t);
            }
            return Position < total;
        }

        /// <summary>The raised-cosine fade in and out: 0 at both ends, 1 in between.</summary>
        private float Edge(double t)
        {
            var e = 1.0;
            if (_attack > 0f && t < _attack) e = 0.5 - 0.5 * Math.Cos(Math.PI * t / _attack);
            var left = Seconds - t;
            if (_release > 0f && left < _release) e = Math.Min(e, 0.5 - 0.5 * Math.Cos(Math.PI * Math.Max(0.0, left) / _release));
            return (float)e;
        }
    }

    /// <summary>A sum of sines (a beep, a bell), optionally dying away.</summary>
    public sealed class ToneVoice : CueVoice
    {
        private readonly float[] _hz;
        private readonly float[] _amps;
        private readonly float _decay;

        /// <param name="hz">The partials' frequencies.</param>
        /// <param name="amps">Their levels (summing to 1 or less keeps the peak at the gain).</param>
        /// <param name="decay">Seconds for the level to fall to 1/e; 0 = steady.</param>
        public ToneVoice(float[] hz, float[] amps, float seconds, float gain, float decay = 0f, float attack = 0.005f, float release = 0.015f)
            : base(seconds, gain, attack, release)
        {
            _hz = hz;
            _amps = amps;
            _decay = decay;
        }

        protected override float Sample(double t)
        {
            var v = 0.0;
            for (var k = 0; k < _hz.Length; k++) v += _amps[k] * Math.Sin(2 * Math.PI * _hz[k] * t);
            if (_decay > 0f) v *= Math.Exp(-t / _decay);
            return (float)v;
        }
    }

    /// <summary>A tone gliding from one frequency to another, evenly in pitch (exponentially in Hz).</summary>
    public sealed class SweepVoice : CueVoice
    {
        private readonly double _from;
        private readonly double _log;

        public SweepVoice(float fromHz, float toHz, float seconds, float gain)
            : base(seconds, gain)
        {
            _from = fromHz;
            _log = Math.Log(Math.Max(1e-6, toHz / (double)fromHz));
        }

        /// <summary>The frequency now (Hz).</summary>
        public double HzAt(double t) => _from * Math.Exp(_log * t / Seconds);

        protected override float Sample(double t)
        {
            // The phase is the integral of the frequency, so the glide has no jumps.
            var phase = Math.Abs(_log) < 1e-9
                ? _from * t
                : _from * Seconds / _log * (Math.Exp(_log * t / Seconds) - 1.0);
            return (float)Math.Sin(2 * Math.PI * phase);
        }
    }

    /// <summary>Other voices, each starting at its own moment (a double beep, an arpeggio, the countdown).</summary>
    public sealed class SequenceVoice : CueVoice
    {
        private readonly (float at, CueVoice voice)[] _parts;
        private readonly bool[] _done;

        public SequenceVoice(IEnumerable<(float at, CueVoice voice)> parts)
            : this(new List<(float, CueVoice)>(parts).ToArray())
        {
        }

        private SequenceVoice((float at, CueVoice voice)[] parts)
            : base(Length(parts), 1f, 0f, 0f)
        {
            _parts = parts;
            _done = new bool[parts.Length];
        }

        private static float Length((float at, CueVoice voice)[] parts)
        {
            var end = 0f;
            foreach (var (at, voice) in parts) end = Math.Max(end, at + voice.Seconds);
            return end;
        }

        /// <summary>When each part starts (seconds), for the tests.</summary>
        public IEnumerable<float> Onsets()
        {
            foreach (var (at, _) in _parts) yield return at;
        }

        protected override float Sample(double t) => 0f;

        public override bool Mix(float[] mono, int offset, int frames, int rate)
        {
            var start = Position;
            var end = Position + frames;
            for (var k = 0; k < _parts.Length; k++)
            {
                if (_done[k]) continue;
                var from = (long)Math.Round(_parts[k].at * rate);
                if (from >= end) continue;
                var s = Math.Max(start, from);
                if (!_parts[k].voice.Mix(mono, offset + (int)(s - start), (int)(end - s), rate)) _done[k] = true;
            }
            Position = end;
            return Array.Exists(_done, d => !d);
        }
    }

    /// <summary>
    /// A recorded sound (the player's own WAV, or a phrase of the Windows voice), played at any rate: when the clip's
    /// rate differs from the output's, it is read between samples (linear), which is plenty for a cue.
    /// </summary>
    public sealed class ClipVoice : CueVoice
    {
        private readonly CueClip _clip;

        public ClipVoice(CueClip clip, float gain)
            : base(clip.Samples.Length / (float)Math.Max(1, clip.Rate), gain, 0.002f, 0.005f)
        {
            _clip = clip;
        }

        protected override float Sample(double t)
        {
            var samples = _clip.Samples;
            if (samples.Length == 0) return 0f;
            var x = t * _clip.Rate;
            var i = (int)x;
            if (i >= samples.Length - 1) return samples[samples.Length - 1];
            var f = (float)(x - i);
            return samples[i] + (samples[i + 1] - samples[i]) * f;
        }
    }
}
