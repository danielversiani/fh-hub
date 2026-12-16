using System;
using System.Collections.Generic;
using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Cues
{
    /// <summary>
    /// Mixes the training cues for one sound output (ADR-0036, item 6: "os bipes nunca esperam. A voz fala uma frase
    /// por vez e fica mais baixa durante um bipe"): a lane of tones that all play at once, and one phrase of speech
    /// that a new phrase replaces and that is turned down while a tone plays. Voices are added from any thread; the
    /// sound thread calls <see cref="Render"/>.
    /// </summary>
    public sealed class CueMixer
    {
        /// <summary>Tones playing at once; a new one past this pushes the oldest out.</summary>
        public const int MaxTones = 8;
        /// <summary>The speech's level while a tone plays.</summary>
        public const float Duck = 0.35f;
        /// <summary>How long the speech takes to go down or back up (s).</summary>
        public const float DuckSeconds = 0.02f;
        /// <summary>A phrase replaced by a new one fades out over this (s), so it does not click.</summary>
        public const float ReplaceFadeSeconds = 0.01f;

        private readonly object _gate = new object();
        private readonly List<CueVoice> _tones = new List<CueVoice>();
        private CueVoice? _speech;
        private CueVoice? _fading;
        private int _fadeLeft;
        private int _fadeTotal;
        private float _duck = 1f;
        private float[] _toneBuffer = new float[0];
        private float[] _speechBuffer = new float[0];
        private float[] _fadeBuffer = new float[0];
        private volatile float _volume = 1f;
        private volatile int _rate;

        public CueMixer(int sampleRate)
        {
            _rate = Math.Max(1, sampleRate);
        }

        /// <summary>The output's rate (Hz); the sound thread changes it when it opens another output.</summary>
        public int SampleRate
        {
            get => _rate;
            set => _rate = Math.Max(1, value);
        }

        /// <summary>The overall volume, 0–1.</summary>
        public float Volume
        {
            get => _volume;
            set => _volume = Math.Max(0f, Math.Min(1f, value));
        }

        public bool Playing
        {
            get
            {
                lock (_gate) return _tones.Count > 0 || _speech != null || _fading != null;
            }
        }

        /// <summary>The speech's level now (1, or down to <see cref="Duck"/> under a tone), for the tests.</summary>
        public float SpeechLevel
        {
            get
            {
                lock (_gate) return _duck;
            }
        }

        /// <summary>A tone (a beep, a bell, the player's own sound): it starts in the next block, whatever else plays.</summary>
        public void Play(CueVoice tone)
        {
            lock (_gate)
            {
                if (_tones.Count >= MaxTones) _tones.RemoveAt(0);
                _tones.Add(tone);
            }
        }

        /// <summary>A phrase of speech: it replaces the one playing, which fades out quickly.</summary>
        public void Say(CueVoice speech)
        {
            lock (_gate)
            {
                if (_speech != null)
                {
                    _fading = _speech;
                    _fadeTotal = Math.Max(1, (int)(ReplaceFadeSeconds * _rate));
                    _fadeLeft = _fadeTotal;
                }
                _speech = speech;
            }
        }

        public void Stop()
        {
            lock (_gate)
            {
                _tones.Clear();
                _speech = null;
                _fading = null;
                _duck = 1f;
            }
        }

        /// <summary>
        /// Fills <paramref name="frames"/> frames of an interleaved buffer of <paramref name="channels"/> channels: the mix
        /// on <paramref name="left"/> and <paramref name="right"/> (the front pair; channel 0 alone on a mono output) and
        /// silence on every other channel, so nothing else a sound card does with its channels is ever driven.
        /// </summary>
        public void Render(float[] output, int frames, int channels, int left = 0, int right = 1)
        {
            if (_toneBuffer.Length < frames)
            {
                _toneBuffer = new float[frames];
                _speechBuffer = new float[frames];
                _fadeBuffer = new float[frames];
            }
            Array.Clear(_toneBuffer, 0, frames);
            Array.Clear(_speechBuffer, 0, frames);
            var rate = _rate;
            lock (_gate)
            {
                // How far into this block some tone still sounds: the speech stays down until then.
                var toneUntil = 0;
                for (var v = _tones.Count - 1; v >= 0; v--)
                {
                    var voice = _tones[v];
                    toneUntil = Math.Max(toneUntil, (int)Math.Min(frames, voice.FramesLeft(rate)));
                    if (!voice.Mix(_toneBuffer, frames, rate)) _tones.RemoveAt(v);
                }
                if (_speech != null && !_speech.Mix(_speechBuffer, frames, rate)) _speech = null;
                if (_fading != null)
                {
                    Array.Clear(_fadeBuffer, 0, frames);
                    var n = Math.Min(frames, _fadeLeft);
                    _fading.Mix(_fadeBuffer, n, rate);
                    for (var i = 0; i < n; i++) _speechBuffer[i] += _fadeBuffer[i] * ((_fadeLeft - i) / (float)_fadeTotal);
                    _fadeLeft -= n;
                    if (_fadeLeft <= 0) _fading = null;
                }
                var step = 1f / Math.Max(1f, DuckSeconds * rate);
                var duck = _duck;
                for (var i = 0; i < frames; i++)
                {
                    var target = i < toneUntil ? Duck : 1f;
                    if (duck < target) duck = Math.Min(target, duck + step * (1f - Duck));
                    else if (duck > target) duck = Math.Max(target, duck - step * (1f - Duck));
                    _speechBuffer[i] *= duck;
                }
                _duck = duck;
            }
            var volume = _volume;
            Array.Clear(output, 0, frames * channels);
            for (var i = 0; i < frames; i++)
            {
                var mix = (_toneBuffer[i] + _speechBuffer[i]) * volume;
                // Never anything but a number to the output (a clip is checked when read; this is the last guard).
                if (float.IsNaN(mix) || float.IsInfinity(mix)) mix = 0f;
                var v = HapticMixer.Limit(mix);
                if (left < channels) output[i * channels + left] = v;
                if (right < channels && right != left) output[i * channels + right] = v;
            }
        }
    }
}
