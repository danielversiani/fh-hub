using System;
using System.Collections.Generic;
using System.Linq;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// What the Home's cards say of the recorded laps (2026-12-19): the lap a lap is compared with, its three sectors, and a
    /// car's best lap. The track and the car are told apart as in the list of laps (<see cref="LapLibrary"/>).
    /// </summary>
    public static class LapGlance
    {
        /// <summary>The fastest lap before this one on the same track, with the same car in the same class; null for the first.</summary>
        public static LapInfo? BestBefore(LapInfo lap, IEnumerable<LapInfo> laps) =>
            Fastest(laps.Where(l => l.file != lap.file && string.CompareOrdinal(l.recordedAt, lap.recordedAt) < 0
                                    && l.carOrdinal == lap.carOrdinal && l.carClass == lap.carClass && LapLibrary.SameTrack(l, lap)));

        /// <summary>A car's best lap on the track and in the class it was driven in last; null for a car with no lap.</summary>
        public static LapInfo? BestOf(int carOrdinal, IEnumerable<LapInfo> laps)
        {
            var own = laps.Where(l => l.carOrdinal == carOrdinal).ToList();
            var last = own.OrderByDescending(l => l.recordedAt, StringComparer.Ordinal).FirstOrDefault();
            return last == null ? null : Fastest(own.Where(l => l.carClass == last.carClass && LapLibrary.SameTrack(l, last)));
        }

        private static LapInfo? Fastest(IEnumerable<LapInfo> laps) =>
            laps.Where(l => l.time > 0).OrderBy(l => l.time).ThenBy(l => l.recordedAt, StringComparer.Ordinal).FirstOrDefault();

        /// <summary>The three sector times of a recorded lap, cut as on the minimap; null when its samples do not reach them.</summary>
        public static float[]? Sectors(RecordedLap? lap)
        {
            if (lap?.Channels == null || lap.Samples == null || !(lap.Time > 0f) || !(lap.Distance > 0f)) return null;
            int d = lap.Channels.IndexOf("d"), t = lap.Channels.IndexOf("t");
            if (d < 0 || t < 0) return null;
            var need = Math.Max(d, t);
            var samples = lap.Samples.Where(r => r != null && r.Length > need).Select(r => new LapSample(r[d], r[t], 0f, 0f)).ToList();
            return SectorTimes.Of(samples, lap.Time, lap.Distance);
        }

        /// <summary>
        /// The sector that beat the compared lap's by most, or -1: none did, or there is nothing to compare with.
        /// </summary>
        public static int BestSector(float[]? sectors, float[]? against)
        {
            if (sectors == null || against == null || sectors.Length != against.Length) return -1;
            var best = -1;
            var gain = 0f;
            for (var k = 0; k < sectors.Length; k++)
            {
                var g = against[k] - sectors[k];
                if (!(g > gain)) continue;
                best = k;
                gain = g;
            }
            return best;
        }
    }
}
