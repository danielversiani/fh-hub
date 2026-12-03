using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// A finished lap (circuit) or run (sprint) with every channel the 3D telemetry view draws, one
    /// row every <see cref="Step"/> units of the game's DistanceTraveled (about 5,950 per lap on any
    /// circuit: not metres; <see cref="Metres"/> is the length driven). Kept only on the player's PC
    /// (ADR-0025).
    /// </summary>
    /// <remarks>
    /// The file format is shared with the viewer (src/telemetry3d/lap.ts): <see cref="Channels"/>
    /// names the columns of <see cref="Samples"/>, so new channels can be added without breaking
    /// older files.
    /// </remarks>
    [DataContract]
    public sealed class RecordedLap
    {
        public const float Step = 2f;

        /// <summary>
        /// Column names, in order. Units: d in the game's DistanceTraveled units, t in s, x/y/z in m,
        /// km/h, 0–1, -1–1, rpm, rad/s, normalised slip.
        /// </summary>
        public static readonly string[] ChannelNames =
        {
            "d", "t", "x", "y", "z", "speed", "throttle", "brake", "steer", "rpm", "rpmMax", "gear",
            "yawRate", "slipF", "slipR", "balance",
        };

        [DataMember(Order = 1)] public int Version = 1;
        [DataMember(Order = 2)] public string RecordedAt = "";
        [DataMember(Order = 3)] public int CarOrdinal;
        [DataMember(Order = 4)] public int CarClass;
        [DataMember(Order = 5)] public int PerformanceIndex;
        [DataMember(Order = 6)] public int Drivetrain;
        [DataMember(Order = 7)] public bool IsLap;
        [DataMember(Order = 8)] public int LapNumber;
        [DataMember(Order = 9)] public float Time;
        [DataMember(Order = 10)] public float Distance;
        /// <summary>It became the reference (the best so far) for this car, class and route.</summary>
        [DataMember(Order = 11)] public bool IsBest;
        [DataMember(Order = 12)] public List<string> Channels = new List<string>(ChannelNames);
        [DataMember(Order = 13)] public List<float[]> Samples = new List<float[]>();
        /// <summary>The length driven, in metres, from the positions.</summary>
        [DataMember(Order = 14)] public float Metres;

        /// <summary>Metres driven along rows of channels (a jump of 50 m or more is not driving).</summary>
        public static float PathMetres(List<float[]> rows)
        {
            double sum = 0;
            for (var i = 1; i < rows.Count; i++)
            {
                double dx = rows[i][2] - rows[i - 1][2], dy = rows[i][3] - rows[i - 1][3], dz = rows[i][4] - rows[i - 1][4];
                var step = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (step < 50) sum += step;
            }
            return (float)sum;
        }

        /// <summary>One row of channels for a packet, at a distance and time into the lap.</summary>
        public static float[] Row(Packet p, float d, float t)
        {
            var angles = p.TireSlipAngle;
            var front = (Math.Abs(angles.FrontLeft) + Math.Abs(angles.FrontRight)) / 2f;
            var rear = (Math.Abs(angles.RearLeft) + Math.Abs(angles.RearRight)) / 2f;
            return new[]
            {
                R(d, 1), R(t, 3), R(p.PositionX, 1), R(p.PositionY, 1), R(p.PositionZ, 1),
                R(p.SpeedKmh, 1), R(p.Throttle01, 2), R(p.Brake01, 2), R(p.Steer01, 2),
                R(p.CurrentEngineRpm, 0), R(p.EngineMaxRpm, 0), p.Gear,
                R(p.AngularVelocityY, 3),
                R(Math.Abs(p.TireCombinedSlip.Front), 2), R(Math.Abs(p.TireCombinedSlip.Rear), 2),
                // Positive when the rear slides more than the front (oversteer), negative for understeer.
                R(rear - front, 2),
            };
        }

        /// <summary>
        /// A file name that sorts by date and carries what the list of laps needs (car, class, kind,
        /// time, length in game units and in metres, and start), so the list is read without opening
        /// every file.
        /// </summary>
        public string FileName()
        {
            DateTime at;
            var stamp = DateTime.TryParse(RecordedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out at)
                ? at.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                : "00000000-000000";
            var start = Samples.Count > 0 ? Samples[0] : new float[5];
            return string.Format(CultureInfo.InvariantCulture, "{0}_{1}-{2}_{3}_{4:0.000}_d{5:0}_m{6:0}_s{7:0}_{8:0}.json",
                stamp, CarOrdinal, CarClass, IsLap ? "lap" : "run", Time, Distance, Metres, start[2], start[4]);
        }

        /// <summary>
        /// What <see cref="FileName"/> says, or null for a name it did not make. Files from before
        /// 2026-11-27 have no length in metres (0).
        /// </summary>
        public static LapInfo? Describe(string fileName)
        {
            var m = System.Text.RegularExpressions.Regex.Match(fileName,
                @"^(\d{8})-(\d{6})_(-?\d+)-(\d+)_(lap|run)_(\d+(?:\.\d+)?)_d(\d+)(?:_m(\d+))?_s(-?\d+)_(-?\d+)\.json$");
            if (!m.Success) return null;
            DateTime at;
            if (!DateTime.TryParseExact(m.Groups[1].Value + m.Groups[2].Value, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at)) return null;
            return new LapInfo
            {
                file = fileName,
                recordedAt = at.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                carOrdinal = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                carClass = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                isLap = m.Groups[5].Value == "lap",
                time = double.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture),
                distance = double.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture),
                metres = m.Groups[8].Success ? double.Parse(m.Groups[8].Value, CultureInfo.InvariantCulture) : 0,
                startX = double.Parse(m.Groups[9].Value, CultureInfo.InvariantCulture),
                startZ = double.Parse(m.Groups[10].Value, CultureInfo.InvariantCulture),
            };
        }

        private static float R(float v, int digits) => (float)Math.Round(v, digits);
    }

    /// <summary>One entry of the list of laps the 3D view gets (field names as the viewer reads them).</summary>
    [DataContract]
    public sealed class LapInfo
    {
#pragma warning disable IDE1006 // JSON names, read by src/telemetry3d/lap.ts
        [DataMember(Order = 1)] public string file = "";
        [DataMember(Order = 2)] public string recordedAt = "";
        [DataMember(Order = 3)] public int carOrdinal;
        [DataMember(Order = 4)] public int carClass;
        [DataMember(Order = 5)] public bool isLap;
        [DataMember(Order = 6)] public double time;
        [DataMember(Order = 7)] public double distance;
        [DataMember(Order = 8)] public double startX;
        [DataMember(Order = 9)] public double startZ;
        /// <summary>Length driven in metres; 0 for files from before 2026-11-27.</summary>
        [DataMember(Order = 10)] public double metres;
        /// <summary>The player marked it (<see cref="LapStore.SetFavorite"/>).</summary>
        [DataMember(Order = 11)] public bool favorite;
        /// <summary>The car's name when the app knows it; filled for the 3D view.</summary>
        [DataMember(Order = 12)] public string carName = "";
        /// <summary>
        /// Collaborators' app: "lap" or "benchmark" once sent, "sending" meanwhile, "" otherwise;
        /// filled for the 3D view.
        /// </summary>
        [DataMember(Order = 13)] public string sent = "";
#pragma warning restore IDE1006

        /// <summary>The file's size (not sent to the 3D view).</summary>
        public long Bytes;
    }
}
