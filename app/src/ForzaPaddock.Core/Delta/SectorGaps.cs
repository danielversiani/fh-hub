using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Delta
{
    /// <summary>
    /// How much the player won or lost in each sector against a reference (the wide delta card of the demo the owner
    /// approved on 2026-12-19): the delta at the sector's end less the delta at its start. The sectors are the minimap's
    /// (ADR-0029, <see cref="SectorState"/>: three equal parts of the route), and a sector has a gap once it is done.
    /// Since 2026-12-20 (the owner: the third sector "tem que ficar mais tempo na tela. Até ser substituído") each gap stays
    /// until the same sector of the next lap replaces it: the lap before's are <see cref="Held"/> (drawn dimmer) meanwhile.
    /// </summary>
    public sealed class SectorGaps
    {
        /// <summary>
        /// How long the finished lap's three sectors are shown as its summary into the next lap, in seconds of its clock: the
        /// third one ends at the line, where the next lap starts (an agent suggestion). After it they stay, dimmer, until
        /// replaced.
        /// </summary>
        public const float HoldSeconds = 6f;

        /// <summary>Seconds won (negative) or lost (positive) in each sector; null while it is not known, or with nothing to compare with.</summary>
        public readonly float?[] Gaps = new float?[SectorState.Count];
        /// <summary>The gap is the lap before's, waiting for this lap's to replace it.</summary>
        public readonly bool[] Held = new bool[SectorState.Count];
        /// <summary>The sector the car is in (0–2), or -1 while it is not known or a finished lap's summary is shown.</summary>
        public int Current = -1;
        /// <summary>The gaps are a finished lap's (or run's) summary: the first seconds of the next lap, or the end of the event.</summary>
        public bool Finished;

        /// <param name="kind">The reference; <see cref="DeltaTop.None"/> for the session best.</param>
        public static SectorGaps Of(DeltaState s, DeltaTop kind)
        {
            var gaps = new SectorGaps();
            if (!s.InEvent) return gaps;
            var done = s.FinishedSectors;
            var live = s.Sectors;
            if (done != null && s.LapTime < HoldSeconds && !AnyDone(live))
            {
                gaps.Finished = true;
                gaps.Fill(done.Times, done.SourceOf(kind), done.RouteLength);
                return gaps;
            }
            // The lap before's stay until this lap's replace them, one by one.
            if (done != null)
            {
                gaps.Fill(done.Times, done.SourceOf(kind), done.RouteLength);
                for (var k = 0; k < SectorState.Count; k++) gaps.Held[k] = gaps.Gaps[k].HasValue;
            }
            if (live == null) return gaps;
            gaps.Current = live.Current;
            var now = new SectorGaps();
            now.Fill(live.Times, GapOf(s, kind)?.Source, live.RouteLength);
            for (var k = 0; k < SectorState.Count; k++)
            {
                if (!live.Times[k].HasValue) continue;
                gaps.Gaps[k] = now.Gaps[k];
                gaps.Held[k] = false;
            }
            return gaps;
        }

        /// <summary>
        /// The last lap's (or the run's) three gaps when the event ended at its line, with the third from the gap at the finish
        /// (the lap tracker counts the sectors of a last lap or a run only after the state has gone); else null.
        /// </summary>
        public static SectorGaps? AtFinish(DeltaState last, DeltaTop kind)
        {
            var live = last.Sectors;
            var main = GapOf(last, kind);
            if (!last.InEvent || live == null || main == null || live.RouteLength <= 0f) return null;
            if (live.Current != SectorState.Count - 1 || main.At < live.RouteLength * FinishShare) return null;
            var gaps = Of(last, kind);
            if (gaps.Finished || gaps.Held[0] || gaps.Held[1] || !gaps.Gaps[0].HasValue || !gaps.Gaps[1].HasValue) return null;
            var end = new SectorGaps { Finished = true };
            end.Gaps[0] = gaps.Gaps[0];
            end.Gaps[1] = gaps.Gaps[1];
            // The gaps add up to the delta: the third is what the delta at the line has more than at the second cut.
            end.Gaps[2] = main.Delta - gaps.Gaps[0]!.Value - gaps.Gaps[1]!.Value;
            return end;
        }

        /// <summary>The share of the route behind the car for its last packet to be the finish (as for a whole run in the lap tracker).</summary>
        public const float FinishShare = 0.97f;

        private static bool AnyDone(SectorState? live)
        {
            if (live == null) return false;
            foreach (var t in live.Times) if (t.HasValue) return true;
            return false;
        }

        private void Fill(float?[] times, LapReference? reference, float length)
        {
            if (reference == null || length <= 0f) return;
            // The reference's clock at the start of each sector, cut where this route's sectors are.
            float? from = 0f;
            for (var k = 0; k < SectorState.Count; k++)
            {
                var to = k == SectorState.Count - 1 ? reference.Time : SectorTimes.At(reference.Samples, length * (k + 1) / SectorState.Count);
                if (times[k].HasValue && from.HasValue && to > from) Gaps[k] = times[k] - (to - from);
                from = to;
            }
        }

        internal static RefGap? GapOf(DeltaState s, DeltaTop kind)
        {
            switch (kind)
            {
                case DeltaTop.CarBest: return s.CarBest;
                case DeltaTop.AnyCar: return s.AnyCar;
                case DeltaTop.Previous: return s.Previous;
                case DeltaTop.Imported: return s.Imported;
                default: return s.Session;
            }
        }
    }

    /// <summary>
    /// Keeps the wide card over the finish (2026-12-20): the lap tracker's state goes as the clock stops, at the finish of a run
    /// or of the last lap, and with it the box and the third sector, counted only then. At a finish this keeps the last reading
    /// (the gap at the line) with the lap's or the run's three sectors for <see cref="EndHoldSeconds"/>; the overlay keeps the
    /// box up meanwhile. The next lap, a restart or another event take over at once; a pause or a menu midway keeps nothing
    /// (the box hides, as it always did). One per card on screen, fed with every state it is drawn or shown for.
    /// </summary>
    public sealed class SectorGapsHold
    {
        /// <summary>Seconds the finish stays: the game's finish and the first of its results (an agent suggestion).</summary>
        public const double EndHoldSeconds = 20.0;

        private DeltaState? _lastState;
        private DeltaBarReading? _last;
        private DeltaBarReading? _kept;
        private double _keptUntil;

        /// <param name="s">The lap tracker's state now.</param>
        /// <param name="reading">The card's reading of it.</param>
        /// <param name="now">A clock in seconds that only goes forward.</param>
        /// <returns>The reading to draw: this one, or the finish kept.</returns>
        public DeltaBarReading Next(DeltaState s, DeltaBarReading reading, double now)
        {
            if (s.InEvent)
            {
                _kept = null;
                _lastState = s;
                _last = reading;
                return reading;
            }
            if (_lastState != null && _last != null)
            {
                var end = SectorGaps.AtFinish(_lastState, _last.MainIsSession ? DeltaTop.None : _last.TopKind);
                if (end != null)
                {
                    // The last packet's reading is no one else's by now: it becomes the finish.
                    _last.Sectors = end;
                    _kept = _last;
                    _keptUntil = now + EndHoldSeconds;
                }
            }
            _lastState = null;
            _last = null;
            if (_kept != null && now < _keptUntil) return _kept;
            _kept = null;
            return reading;
        }

        /// <summary>A finish is kept now: the box stays up although the event is over.</summary>
        public bool KeepsFinish(double now) => _kept != null && now < _keptUntil;
    }
}
