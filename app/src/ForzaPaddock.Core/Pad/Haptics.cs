using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>The body-haptics samples the controller lab plays (ADR-0026, stage 1).</summary>
    public enum HapticSample
    {
        KerbLeft,
        KerbRight,
        Asphalt,
        Dirt,
        Gravel,
        Shift,
        Crash,
        Engine,
    }

    /// <summary>
    /// One sound for the DualSense's two body actuators. The controller plays them as audio: by USB its
    /// sound card has 4 channels, and channels 3 and 4 move the left and right actuators.
    /// </summary>
    /// <remarks>
    /// Everything is made here, from a fixed seed, so the same voice always gives the same samples.
    /// Pan runs −1 (left actuator only) to 1 (right only); 0 drives both in full, since they are two
    /// motors in the hands, not a stereo picture.
    /// </remarks>
    public abstract class HapticVoice
    {
        private const float FadeIn = 0.003f;
        private const float FadeOut = 0.008f;

        private readonly float _left;
        private readonly float _right;
        private long _n;

        protected HapticVoice(float seconds, float gain, float pan)
        {
            Seconds = Math.Max(0.01f, seconds);
            Gain = Math.Max(0f, gain);
            pan = Math.Max(-1f, Math.Min(1f, pan));
            _left = Math.Min(1f, 1f - pan);
            _right = Math.Min(1f, 1f + pan);
        }

        public float Seconds { get; }
        public float Gain { get; }

        /// <summary>The voice's next sample at time <paramref name="t"/> (seconds), before gain and pan.</summary>
        protected abstract float Sample(double t, int rate);

        /// <summary>Adds the next frames to the two actuators; false once the voice has ended.</summary>
        public virtual bool Mix(float[] left, float[] right, int frames, int rate)
        {
            var total = (long)(Seconds * rate);
            for (var i = 0; i < frames && _n < total; i++, _n++)
            {
                var t = (double)_n / rate;
                var envelope = (float)Math.Min(1.0, Math.Min(t / FadeIn, (Seconds - t) / FadeOut));
                var v = Sample(t, rate) * Gain * Math.Max(0f, envelope);
                left[i] += v * _left;
                right[i] += v * _right;
            }
            return _n < total;
        }

        /// <summary>A repeatable noise source (xorshift), −1 to 1.</summary>
        protected struct Noise
        {
            private uint _s;

            public Noise(uint seed)
            {
                _s = seed == 0 ? 0x9E3779B9u : seed;
            }

            public float Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (_s / (float)uint.MaxValue) * 2f - 1f;
            }
        }
    }

    /// <summary>A single knock that dies away: a gear change, a hit.</summary>
    public sealed class Thump : HapticVoice
    {
        private readonly float _hz;
        private readonly float _decay;
        private readonly float _noiseShare;
        private Noise _noise;

        public Thump(float hz, float decaySeconds, float seconds, float gain, float pan = 0f, float noiseShare = 0f, uint seed = 1)
            : base(seconds, gain, pan)
        {
            _hz = hz;
            _decay = Math.Max(0.001f, decaySeconds);
            _noiseShare = Math.Max(0f, Math.Min(1f, noiseShare));
            _noise = new Noise(seed);
        }

        protected override float Sample(double t, int rate)
        {
            var tone = (float)Math.Sin(2 * Math.PI * _hz * t);
            var mixed = tone * (1f - _noiseShare) + _noise.Next() * _noiseShare;
            return mixed * (float)Math.Exp(-t / _decay);
        }
    }

    /// <summary>A row of short knocks at a steady rate: running over a kerb.</summary>
    public sealed class Bumps : HapticVoice
    {
        private readonly float _rate;
        private readonly float _hz;
        private readonly float _decay;

        public Bumps(float perSecond, float hz, float decaySeconds, float seconds, float gain, float pan = 0f)
            : base(seconds, gain, pan)
        {
            _rate = Math.Max(0.1f, perSecond);
            _hz = hz;
            _decay = Math.Max(0.001f, decaySeconds);
        }

        protected override float Sample(double t, int rate)
        {
            var since = t % (1.0 / _rate);
            return (float)(Math.Sin(2 * Math.PI * _hz * since) * Math.Exp(-since / _decay));
        }
    }

    /// <summary>
    /// A rough surface: noise kept to the low frequencies the hands feel, with stones (short knocks)
    /// at random moments for dirt and gravel.
    /// </summary>
    public sealed class Surface : HapticVoice
    {
        private readonly float _cutoff;
        private readonly float _stonesPerSecond;
        private Noise _noise;
        private Noise _dice;
        private float _low;
        private double _stoneAt = -1;

        public Surface(float cutoffHz, float stonesPerSecond, float seconds, float gain, float pan = 0f, uint seed = 7)
            : base(seconds, gain, pan)
        {
            _cutoff = Math.Max(10f, cutoffHz);
            _stonesPerSecond = Math.Max(0f, stonesPerSecond);
            _noise = new Noise(seed);
            _dice = new Noise(seed * 2654435761u + 1);
        }

        protected override float Sample(double t, int rate)
        {
            var a = (float)(1 - Math.Exp(-2 * Math.PI * _cutoff / rate));
            _low += a * (_noise.Next() - _low);
            // The one-pole filter loses level as the cutoff drops; this keeps the samples comparable.
            var body = _low * (float)Math.Sqrt(rate / (Math.PI * _cutoff));
            if (_stonesPerSecond > 0 && (_dice.Next() + 1f) * 0.5f < _stonesPerSecond / rate) _stoneAt = t;
            var stone = 0f;
            if (_stoneAt >= 0)
            {
                var since = t - _stoneAt;
                stone = (float)(Math.Sin(2 * Math.PI * 150 * since) * Math.Exp(-since / 0.012));
            }
            return Math.Max(-1f, Math.Min(1f, body * 0.6f)) + stone * 0.8f;
        }
    }

    /// <summary>The engine: a buzz at the cylinders' firing rate, swept from one rate to another.</summary>
    public sealed class EngineHum : HapticVoice
    {
        private readonly float _fromHz;
        private readonly float _toHz;
        private double _phase;
        private float _low;

        public EngineHum(float fromHz, float toHz, float seconds, float gain, float pan = 0f)
            : base(seconds, gain, pan)
        {
            _fromHz = fromHz;
            _toHz = toHz;
        }

        protected override float Sample(double t, int rate)
        {
            var hz = _fromHz + (_toHz - _fromHz) * (t / Seconds);
            _phase = (_phase + hz / rate) % 1.0;
            var saw = (float)(_phase * 2 - 1);
            var a = (float)(1 - Math.Exp(-2 * Math.PI * 300 / rate));
            _low += a * (saw - _low);
            return _low;
        }
    }

    public static class HapticSamples
    {
        /// <summary>The voice for one of the lab's samples.</summary>
        public static HapticVoice Make(HapticSample sample)
        {
            switch (sample)
            {
                case HapticSample.KerbLeft: return new Bumps(16, 80, 0.025f, 1.2f, 0.9f, -1f);
                case HapticSample.KerbRight: return new Bumps(16, 80, 0.025f, 1.2f, 0.9f, 1f);
                case HapticSample.Asphalt: return new Surface(90, 0, 1.5f, 0.35f);
                case HapticSample.Dirt: return new Surface(160, 6, 1.5f, 0.55f);
                case HapticSample.Gravel: return new Surface(300, 30, 1.5f, 0.6f);
                case HapticSample.Shift: return new Thump(70, 0.025f, 0.12f, 1f);
                case HapticSample.Crash: return new Thump(40, 0.12f, 0.6f, 1f, 0f, 0.5f);
                default: return new EngineHum(50, 220, 2f, 0.45f);
            }
        }
    }

    /// <summary>
    /// Mixes the voices playing now into the controller's sound card. Voices are added from any thread;
    /// the sound thread calls <see cref="Render"/>.
    /// </summary>
    public sealed class HapticMixer
    {
        private readonly object _gate = new object();
        private readonly List<HapticVoice> _voices = new List<HapticVoice>();
        private float[] _left = new float[0];
        private float[] _right = new float[0];
        private volatile float _volume = 1f;

        public HapticMixer(int sampleRate)
        {
            SampleRate = sampleRate;
        }

        public int SampleRate { get; }

        /// <summary>The player's overall strength, 0–1.</summary>
        public float Volume
        {
            get => _volume;
            set => _volume = Math.Max(0f, Math.Min(1f, value));
        }

        public bool Playing
        {
            get
            {
                lock (_gate) return _voices.Count > 0;
            }
        }

        public void Play(HapticVoice voice)
        {
            lock (_gate) _voices.Add(voice);
        }

        public void Stop()
        {
            lock (_gate) _voices.Clear();
        }

        /// <summary>
        /// Fills <paramref name="frames"/> frames of an interleaved buffer of <paramref name="channels"/>
        /// channels: the left actuator at <paramref name="leftChannel"/>, the right one at
        /// <paramref name="rightChannel"/>, silence everywhere else.
        /// </summary>
        public void Render(float[] output, int frames, int channels, int leftChannel = 2, int rightChannel = 3)
        {
            if (_left.Length < frames)
            {
                _left = new float[frames];
                _right = new float[frames];
            }
            Array.Clear(_left, 0, frames);
            Array.Clear(_right, 0, frames);
            lock (_gate)
            {
                for (var v = _voices.Count - 1; v >= 0; v--)
                    if (!_voices[v].Mix(_left, _right, frames, SampleRate)) _voices.RemoveAt(v);
            }
            var volume = _volume;
            Array.Clear(output, 0, frames * channels);
            for (var i = 0; i < frames; i++)
            {
                if (leftChannel < channels) output[i * channels + leftChannel] = Limit(_left[i] * volume);
                if (rightChannel < channels) output[i * channels + rightChannel] = Limit(_right[i] * volume);
            }
        }

        /// <summary>Straight up to 0.8, then bent softly towards 1, so voices that add up never clip hard.</summary>
        public static float Limit(float x)
        {
            var a = Math.Abs(x);
            if (a <= 0.8f) return x;
            var bent = 0.8f + 0.2f * (float)Math.Tanh((a - 0.8f) / 0.2f);
            return x < 0 ? -bent : bent;
        }
    }
}
