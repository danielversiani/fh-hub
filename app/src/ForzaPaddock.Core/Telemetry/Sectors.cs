using System;
using System.Collections.Generic;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// The colour a sector gets on the minimap (ADR-0029): red slower, green faster, magenta the best of
    /// the session. <see cref="First"/>: driven, but nothing to compare with yet (the first lap here).
    /// </summary>
    public enum SectorMark { None, InProgress, First, Slower, Faster, SessionBest }

    /// <summary>
    /// What a finished sector is compared with to be "slower" or "faster" (the owner's choice, 2026-12-04):
    /// the same sector of the previous lap, of the session's best lap, or the session's best sector.
    /// Beating the session's best sector is magenta whatever the choice.
    /// </summary>
    public enum SectorBasis { Previous, SessionBestLap, SessionBestSector }

    /// <summary>
    /// The sectors of the route the car is on (ADR-0029): three equal parts of the game's DistanceTraveled,
    /// which is the same at the same place on every lap, so they work on any route, EventLab included.
    /// </summary>
    public sealed class SectorState
    {
        public const int Count = 3;

        /// <summary>The route's length in DistanceTraveled units: the sectors end at a third and two thirds of it.</summary>
        public float RouteLength;
        /// <summary>The sector the car is in (0–2).</summary>
        public int Current;
        /// <summary>This lap's finished sectors, in seconds (null: not yet).</summary>
        public float?[] Times = new float?[Count];
        /// <summary>
        /// Each sector's colour: this lap's for the sectors behind, <see cref="SectorMark.InProgress"/> for the
        /// one the car is in, and the last lap's for the sectors ahead.
        /// </summary>
        public SectorMark[] Marks = new SectorMark[Count];
        /// <summary>The session's best time of each sector (this car, this route), and the lap it came from (1 = the first lap here).</summary>
        public float?[] Best = new float?[Count];
        public int[] BestLap = new int[Count];
        /// <summary>Laps (or runs) finished on this route this session.</summary>
        public int Laps;

        /// <summary>The sum of the session's best sectors, when all three are known (ADR-0029: "possível melhor").</summary>
        public float? PossibleBest
        {
            get
            {
                var sum = 0f;
                foreach (var b in Best)
                {
                    if (!b.HasValue) return null;
                    sum += b.Value;
                }
                return sum;
            }
        }

        /// <summary>Where sector <paramref name="k"/> (1 or 2) starts, in DistanceTraveled units from the line.</summary>
        public float Cut(int k) => RouteLength * k / Count;
    }

    /// <summary>
    /// The sectors of the lap that just ended and the references it ran against (2026-12-19, the delta's wide card): kept
    /// apart, as by the next lap this one may be the reference itself.
    /// </summary>
    public sealed class FinishedSectors
    {
        public float RouteLength;
        public float?[] Times = new float?[SectorState.Count];
        public LapReference? CarBest, AnyCar, Session, Previous, Imported;

        /// <param name="kind">The reference; <see cref="Delta.DeltaTop.None"/> for the session best.</param>
        public LapReference? SourceOf(Delta.DeltaTop kind)
        {
            switch (kind)
            {
                case Delta.DeltaTop.CarBest: return CarBest;
                case Delta.DeltaTop.AnyCar: return AnyCar;
                case Delta.DeltaTop.Previous: return Previous;
                case Delta.DeltaTop.Imported: return Imported;
                default: return Session;
            }
        }
    }

    /// <summary>The sector times of one route for one car this session (in memory only).</summary>
    internal sealed class SectorRecord
    {
        public string CarKey = "";
        /// <summary>A lap or run of the route, to know it again by its path.</summary>
        public LapReference Route = new LapReference();
        public float Length;
        /// <summary>The track's condition its laps were driven in: each has sectors of its own (ADR-0042).</summary>
        public TrackSurface Surface;
        public readonly float[] Best = { float.NaN, float.NaN, float.NaN };
        public readonly int[] BestLap = new int[SectorState.Count];
        /// <summary>The last finished lap's sector times (NaN: none) and colours.</summary>
        public readonly float[] Previous = { float.NaN, float.NaN, float.NaN };
        public readonly SectorMark[] LastMarks = new SectorMark[SectorState.Count];
        public int Laps;

        public float Cut(int k) => Length * k / SectorState.Count;

        /// <summary>The colour of a finished sector, against the session so far (before this lap counts).</summary>
        public SectorMark Judge(int k, float time, SectorBasis basis, float[]? bestLap)
        {
            var best = Best[k];
            if (float.IsNaN(best)) return SectorMark.First;
            if (time < best) return SectorMark.SessionBest;
            float against;
            switch (basis)
            {
                case SectorBasis.SessionBestLap:
                    against = bestLap != null ? bestLap[k] : float.NaN;
                    break;
                case SectorBasis.SessionBestSector:
                    against = best;
                    break;
                default:
                    against = Previous[k];
                    break;
            }
            if (float.IsNaN(against)) return SectorMark.First;
            return time < against ? SectorMark.Faster : SectorMark.Slower;
        }

        /// <summary>Counts a finished lap: its times become the previous lap's, and the bests move.</summary>
        public void Add(float[] times, SectorMark[] marks)
        {
            Laps++;
            for (var k = 0; k < SectorState.Count; k++)
            {
                Previous[k] = times[k];
                LastMarks[k] = marks[k];
                if (float.IsNaN(Best[k]) || times[k] < Best[k])
                {
                    Best[k] = times[k];
                    BestLap[k] = Laps;
                }
            }
        }
    }

    /// <summary>Sector times from a lap's samples.</summary>
    public static class SectorTimes
    {
        /// <summary>
        /// The three sector times of a whole lap or run of <paramref name="time"/> seconds, with the sectors
        /// cut at thirds of <paramref name="length"/>; null when the samples do not reach the second cut.
        /// </summary>
        public static float[]? Of(IReadOnlyList<LapSample> samples, float time, float length)
        {
            var a = At(samples, length / SectorState.Count);
            var b = At(samples, length * 2f / SectorState.Count);
            if (!a.HasValue || !b.HasValue || time <= b.Value) return null;
            return new[] { a.Value, b.Value - a.Value, time - b.Value };
        }

        /// <summary>The lap clock where the samples pass <paramref name="d"/>, or null outside them.</summary>
        public static float? At(IReadOnlyList<LapSample> samples, float d)
        {
            if (samples.Count < 2 || d < samples[0].D || d > samples[samples.Count - 1].D) return null;
            int lo = 0, hi = samples.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (samples[mid].D <= d) lo = mid + 1;
                else hi = mid;
            }
            if (lo >= samples.Count) return samples[samples.Count - 1].T;
            var p = samples[Math.Max(0, lo - 1)];
            var q = samples[lo];
            var f = q.D > p.D ? (d - p.D) / (q.D - p.D) : 0f;
            return p.T + (q.T - p.T) * f;
        }
    }
}
