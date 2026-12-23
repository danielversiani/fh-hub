using System;
using System.Collections.Generic;
using System.Globalization;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.Core.Training
{
    /// <summary>
    /// What the records list needs of one of the player's laps or runs (ADR-0036, item 8): when, which car and class,
    /// circuit or sprint, the time and length, whether a rewind took it back, its file, and its line thinned to at most
    /// <see cref="MaxLinePoints"/> points, enough to tell its route by the delta's rule without reading the file again.
    /// </summary>
    public sealed class LapFacts
    {
        /// <summary>The most points kept of a lap's line.</summary>
        public const int MaxLinePoints = 256;

        /// <summary>When it finished, UTC ("2026-12-13T18:02:11Z").</summary>
        public string At = "";
        public int Car;
        public int CarClass;
        /// <summary>A circuit lap; false for a whole sprint run.</summary>
        public bool IsLap;
        /// <summary>Seconds.</summary>
        public float Time;
        /// <summary>The game's DistanceTraveled units (about 5,950 a lap; not metres).</summary>
        public float Distance;
        public float Metres;
        /// <summary>True: a rewind took the car back; false: none; null: a file from before 2026-12-13, which does not say.</summary>
        public bool? Rewound;
        /// <summary>The biggest wall or car hit the app estimated (<see cref="RecordedLap.Hit"/>); None in files from before 2026-12-15.</summary>
        public Hud.HitSize Hit;
        /// <summary>The track's condition; null when not known (every file from before 2026-12-22).</summary>
        public TrackState? Track;
        /// <summary>The tune's name; null when not known.</summary>
        public string? Tune;
        public bool TuneGuess;
        /// <summary>Its file in the laps folder; "" when it was not recorded.</summary>
        public string File = "";
        /// <summary>The line: rows of [d, x, z] (d in DistanceTraveled units from the lap's start, x and z in m).</summary>
        public List<float[]> Line = new List<float[]>();

        /// <summary>The facts of a recorded lap, or null for one without d, x and z (or without a time).</summary>
        public static LapFacts? From(RecordedLap lap, string file)
        {
            if (lap?.Channels == null || lap.Samples == null) return null;
            int d = lap.Channels.IndexOf("d"), x = lap.Channels.IndexOf("x"), z = lap.Channels.IndexOf("z");
            if (d < 0 || x < 0 || z < 0 || !(lap.Time > 0f)) return null;
            var need = Math.Max(d, Math.Max(x, z));
            var rows = new List<float[]>(lap.Samples.Count);
            foreach (var row in lap.Samples)
                if (row != null && row.Length > need) rows.Add(row);
            if (rows.Count < 2) return null;
            return new LapFacts
            {
                At = lap.RecordedAt ?? "",
                Car = lap.CarOrdinal,
                CarClass = lap.CarClass,
                IsLap = lap.IsLap,
                Time = lap.Time,
                Distance = lap.Distance,
                Metres = lap.Metres,
                Rewound = lap.Rewound,
                Hit = HitOf(lap.Hit),
                Track = lap.Track,
                Tune = lap.TuneName,
                TuneGuess = lap.TuneGuess,
                File = file ?? "",
                Line = Thin(rows, d, x, z, MaxLinePoints),
            };
        }

        /// <summary>A file's hit number as a size (an unknown number counts as none).</summary>
        public static Hud.HitSize HitOf(int? hit) =>
            hit.HasValue && hit.Value >= (int)Hud.HitSize.Light && hit.Value <= (int)Hud.HitSize.Strong ? (Hud.HitSize)hit.Value : Hud.HitSize.None;

        /// <summary>At most <paramref name="max"/> points evenly spread by distance, the first and last kept, rounded to 0.1.</summary>
        public static List<float[]> Thin(List<float[]> rows, int d, int x, int z, int max)
        {
            var line = new List<float[]>(Math.Min(rows.Count, max));
            if (rows.Count <= max)
            {
                foreach (var r in rows) Append(line, r, d, x, z);
                return line;
            }
            float first = rows[0][d], last = rows[rows.Count - 1][d];
            var i = 0;
            for (var k = 0; k < max; k++)
            {
                if (k == max - 1) i = rows.Count - 1;
                else
                {
                    var target = first + (last - first) * k / (max - 1);
                    while (i < rows.Count - 1 && rows[i][d] < target) i++;
                }
                Append(line, rows[i], d, x, z);
            }
            return line;
        }

        private static void Append(List<float[]> line, float[] row, int d, int x, int z)
        {
            var p = new[] { R(row[d]), R(row[x]), R(row[z]) };
            // The distance only grows along a line.
            if (line.Count == 0 || p[0] > line[line.Count - 1][0]) line.Add(p);
        }

        private static float R(float v) => (float)Math.Round(v, 1);

        /// <summary>The map position at a distance along a line (clamped to its ends).</summary>
        public static void PositionAt(List<float[]> line, float d, out float x, out float z)
        {
            int lo = 0, hi = line.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (line[mid][0] <= d) lo = mid + 1;
                else hi = mid;
            }
            if (lo <= 0)
            {
                x = line[0][1];
                z = line[0][2];
                return;
            }
            if (lo >= line.Count)
            {
                x = line[line.Count - 1][1];
                z = line[line.Count - 1][2];
                return;
            }
            var a = line[lo - 1];
            var b = line[lo];
            var f = b[0] > a[0] ? (d - a[0]) / (b[0] - a[0]) : 0f;
            x = a[1] + (b[1] - a[1]) * f;
            z = a[2] + (b[2] - a[2]) * f;
        }

        /// <summary>An ISO time of the lap files as seconds (UTC), or null when it is not one.</summary>
        public static double? Seconds(string at) =>
            DateTime.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
                ? t.Ticks / (double)TimeSpan.TicksPerSecond
                : (double?)null;
    }
}
