using System;
using System.Collections.Generic;
using System.Linq;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>One track with its recorded laps.</summary>
    public sealed class LapTrack
    {
        public LapTrack(int number, LapInfo oldest)
        {
            Number = number;
            Oldest = oldest;
        }

        /// <summary>Circuits and point-to-point tracks are numbered apart, in the order first driven.</summary>
        public int Number { get; }

        /// <summary>The lap the others are compared with.</summary>
        public LapInfo Oldest { get; }

        public bool IsLap => Oldest.isLap;

        /// <summary>The longest length in metres among its laps; 0 when none has it.</summary>
        public double Metres { get; internal set; }

        /// <summary>Newest first.</summary>
        public List<LapInfo> Laps { get; } = new List<LapInfo>();
    }

    /// <summary>
    /// What the list of recorded laps needs: the laps by track, the best ones, and which laps a
    /// clean-up takes away. The tracks follow the same rules as the 3D analysis (sameTrack, sameRoute
    /// and groupTracks in src/telemetry3d/lap.ts), so "Circuit 3" is the same track in both.
    /// </summary>
    public static class LapLibrary
    {
        /// <summary>
        /// Same kind and start (within 50 m), and a length within 3%: the same track, with any car. The
        /// length is the game's own count (about 5,950 for a lap of any circuit), so the start is what
        /// tells tracks apart.
        /// </summary>
        public static bool SameTrack(LapInfo a, LapInfo b)
        {
            double dx = a.startX - b.startX, dz = a.startZ - b.startZ;
            return a.isLap == b.isLap
                && Math.Sqrt(dx * dx + dz * dz) <= 50
                && Math.Abs(a.distance - b.distance) <= Math.Max(a.distance, b.distance) * 0.03;
        }

        /// <summary>The laps by track, the track driven most recently first.</summary>
        public static List<LapTrack> Tracks(IEnumerable<LapInfo> laps)
        {
            var tracks = new List<LapTrack>();
            int circuits = 0, sprints = 0;
            foreach (var lap in laps.OrderBy(l => l.recordedAt, StringComparer.Ordinal))
            {
                var track = tracks.Find(t => SameTrack(t.Oldest, lap));
                if (track == null)
                {
                    track = new LapTrack(lap.isLap ? ++circuits : ++sprints, lap);
                    tracks.Add(track);
                }
                track.Laps.Add(lap);
                track.Metres = Math.Max(track.Metres, lap.metres);
            }
            foreach (var t in tracks) t.Laps.Reverse();
            return tracks.OrderByDescending(t => t.Laps[0].recordedAt, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// The files of the best laps: the fastest of each car, in each class it was driven in, on each
        /// track and in each condition of it (ADR-0042: dry, wet and snow apart, and the laps that do not
        /// say it), the older one when two have the same time.
        /// </summary>
        public static HashSet<string> Best(IEnumerable<LapInfo> laps)
        {
            var best = Tracks(laps)
                .SelectMany(t => t.Laps.GroupBy(l => (l.carOrdinal, l.carClass, l.Track?.Surface ?? TrackSurface.Unknown)))
                .Select(car => car.OrderBy(l => l.time).ThenBy(l => l.recordedAt, StringComparer.Ordinal).First().file);
            return new HashSet<string>(best, StringComparer.Ordinal);
        }

        /// <summary>
        /// The laps a clean-up takes away: every lap but the ones the player keeps, and never one chosen as
        /// a ghost (<paramref name="ghosts"/>: the files of the chosen ghosts).
        /// </summary>
        public static List<LapInfo> ToDelete(IReadOnlyCollection<LapInfo> laps, bool keepFavorites, bool keepBest, ICollection<string>? ghosts = null)
        {
            var best = keepBest ? Best(laps) : new HashSet<string>();
            return laps.Where(l => !(keepFavorites && l.favorite) && !best.Contains(l.file) && (ghosts == null || !ghosts.Contains(l.file))).ToList();
        }
    }
}
