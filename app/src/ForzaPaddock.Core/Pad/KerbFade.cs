using System;

namespace ForzaPaddock.Core.Pad
{
    /// <summary>
    /// Fades the kerbs' rumble out on a surface that stays rough (the owner, 2026-12-17, from another program's
    /// option: on dirt or grass the game's rough-surface signal never stops, so the kerbs' rumble would stay on for
    /// as long as the car is off the tarmac). Once the rough surface has gone on for the player's delay, the rumble
    /// fades to nothing over <see cref="FadeMs"/>, and it comes back whole at the next kerb. Gaps shorter than
    /// <see cref="GapMs"/> are the same stretch (dirt is not rough on every packet). Deterministic: time comes in.
    /// </summary>
    public sealed class KerbFade
    {
        /// <summary>A gap in the rough surface shorter than this is the same stretch; this long smooth starts afresh.</summary>
        public const long GapMs = 500;
        /// <summary>From full to nothing once the fade starts.</summary>
        public const long FadeMs = 2000;

        private const long NoTime = long.MinValue;

        private long _since = NoTime, _lastRough = NoTime;

        /// <summary>How long the rough surface has gone on (0 when it is not on).</summary>
        public long RoughMs(long nowMs) => _since == NoTime ? 0 : Math.Max(0, nowMs - _since);

        public void Reset()
        {
            _since = _lastRough = NoTime;
        }

        /// <summary>
        /// One packet: whether either side is rough now, and the share (0–1) of the kerbs' rumble to keep. With
        /// <paramref name="on"/> false it always keeps it whole (the stretch is still followed, so turning it on
        /// mid-stretch applies at once).
        /// </summary>
        /// <param name="afterMs">How long the rough surface goes on before the fade starts.</param>
        public float Gain(bool rough, bool on, long afterMs, long nowMs)
        {
            if (_lastRough != NoTime && (nowMs < _lastRough || nowMs - _lastRough >= GapMs)) Reset();
            if (rough)
            {
                if (_since == NoTime) _since = nowMs;
                _lastRough = nowMs;
            }
            if (!on || _since == NoTime) return 1f;
            var into = nowMs - _since - Math.Max(0, afterMs);
            if (into <= 0) return 1f;
            return Math.Max(0f, 1f - into / (float)FadeMs);
        }
    }
}
