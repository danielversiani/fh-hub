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
        /// km/h, 0–1, -1–1, rpm, rad/s, normalised slip. Version 2 (2026-12-03, the 2D telemetry of the
        /// 3D analysis) added, after them: clutch and handbrake 0–1; power in kW and torque in N·m;
        /// boost in psi and fuel 0–1; lateral and longitudinal acceleration in g; pitch and roll in
        /// rad; the four tyres' temperatures in °C (FL, FR, RL, RR); the four suspensions' travel 0–1
        /// (0 = stretched); the front and rear slip angles in rad.
        /// </summary>
        public static readonly string[] ChannelNames =
        {
            "d", "t", "x", "y", "z", "speed", "throttle", "brake", "steer", "rpm", "rpmMax", "gear",
            "yawRate", "slipF", "slipR", "balance",
            "clutch", "handbrake", "power", "torque", "boost", "fuel", "accLat", "accLong", "pitch", "roll",
            "tempFL", "tempFR", "tempRL", "tempRR", "suspFL", "suspFR", "suspRL", "suspRR", "angleF", "angleR",
        };

        /// <summary>2 since the channels of 2026-12-03; files of version 1 have only the first 16.</summary>
        [DataMember(Order = 1)] public int Version = 2;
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
        /// <summary>
        /// A rewind took the car back during this lap or run (the lap clock went back with the car where the lap was;
        /// ADR-0036, item 8: such laps never count as records). True or false in every lap recorded since 2026-12-13;
        /// null in older files, which do not say (the file leaves it out then). <see cref="Version"/> stays 2: older
        /// apps refuse a newer version when importing, and they simply ignore this field.
        /// </summary>
        [DataMember(Order = 15, EmitDefaultValue = false)] public bool? Rewound;
        /// <summary>
        /// The biggest wall or car hit the app estimated during this lap or run (<see cref="Hud.HitJudge"/>: the Data Out
        /// has no such field), as a <see cref="Hud.HitSize"/> number: 0 none, 1 light, 2 medium, 3 strong. Set in every lap
        /// recorded since 2026-12-15; null in older files (left out then). The records list does not count a lap with a
        /// medium or strong hit (<see cref="Training.RecordBook"/>). <see cref="Version"/> stays 2, as for <see cref="Rewound"/>.
        /// </summary>
        [DataMember(Order = 16, EmitDefaultValue = false)] public int? Hit;
        /// <summary>
        /// The track's condition as the game's screens said it (ADR-0042), by the app's own names ("Summer", "Clear",
        /// "Dry"): each part only when it was known; all three left out in laps recorded before 2026-12-22. The player's own
        /// pick has the surface alone. <see cref="Version"/> stays 2, as for <see cref="Rewound"/>.
        /// </summary>
        [DataMember(Order = 17, EmitDefaultValue = false)] public string? Season;
        [DataMember(Order = 18, EmitDefaultValue = false)] public string? Weather;
        [DataMember(Order = 19, EmitDefaultValue = false)] public string? Surface;
        /// <summary>The tune on the car (<see cref="Garage.TuneStamp"/>): its id and its name, never its creator; not in exported or sent laps.</summary>
        [DataMember(Order = 20, EmitDefaultValue = false)] public string? TuneId;
        [DataMember(Order = 21, EmitDefaultValue = false)] public string? TuneName;
        /// <summary>The tune is only the likeliest one (the app did not see it put on the car).</summary>
        [DataMember(Order = 22, EmitDefaultValue = false)] public bool TuneGuess;

        /// <summary>The condition, or null when the file does not say it.</summary>
        public TrackState? Track
        {
            get => TrackState.Of(Season, Weather, Surface);
            set
            {
                Season = value?.Season?.ToString();
                Weather = value?.Weather?.ToString();
                Surface = value == null || value.Surface == TrackSurface.Unknown ? null : value.Surface.ToString();
            }
        }

        /// <summary>The lap without what only its player's own list needs (the tune): for a lap that leaves this PC.</summary>
        public RecordedLap ForOthers()
        {
            var copy = (RecordedLap)MemberwiseClone();
            copy.TuneId = null;
            copy.TuneName = null;
            copy.TuneGuess = false;
            return copy;
        }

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
                R(p.Clutch01, 2), R(p.HandBrake01, 2), R(p.Power / 1000f, 1), R(p.Torque, 1), R(p.Boost, 1), R(p.Fuel, 3),
                R(p.AccelerationX / G, 2), R(p.AccelerationZ / G, 2), R(p.Pitch, 3), R(p.Roll, 3),
                R(Celsius(p.TireTempF.FrontLeft), 1), R(Celsius(p.TireTempF.FrontRight), 1),
                R(Celsius(p.TireTempF.RearLeft), 1), R(Celsius(p.TireTempF.RearRight), 1),
                R(p.SuspensionTravel.FrontLeft, 2), R(p.SuspensionTravel.FrontRight, 2),
                R(p.SuspensionTravel.RearLeft, 2), R(p.SuspensionTravel.RearRight, 2),
                R((angles.FrontLeft + angles.FrontRight) / 2f, 3), R((angles.RearLeft + angles.RearRight) / 2f, 3),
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
            return string.Format(CultureInfo.InvariantCulture, "{0}_{1}-{2}_{3}_{4:0.000}_d{5:0}_m{6:0}_s{7:0}_{8:0}{9}{10}.json",
                stamp, CarOrdinal, CarClass, IsLap ? "lap" : "run", Time, Distance, Metres, start[2], start[4],
                Track is TrackState track ? "_c" + track.Code() : "",
                Garage.TuneStamp.IsId(TuneId) ? "_u" + TuneId + (TuneGuess ? "q" : "") : "");
        }

        /// <summary>
        /// What <see cref="FileName"/> says, or null for a name it did not make. Files from before
        /// 2026-11-27 have no length in metres (0); those from before 2026-12-22 no condition nor tune.
        /// </summary>
        public static LapInfo? Describe(string fileName)
        {
            var m = System.Text.RegularExpressions.Regex.Match(fileName,
                @"^(\d{8})-(\d{6})_(-?\d+)-(\d+)_(lap|run)_(\d+(?:\.\d+)?)_d(\d+)(?:_m(\d+))?_s(-?\d+)_(-?\d+)(?:_c([0-9a-f]{3}))?(?:_u([0-9a-f]{8})(q)?)?\.json$");
            if (!m.Success) return null;
            DateTime at;
            if (!DateTime.TryParseExact(m.Groups[1].Value + m.Groups[2].Value, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at)) return null;
            var track = m.Groups[11].Success ? TrackState.FromCode(m.Groups[11].Value) : null;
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
                season = track?.Season?.ToString() ?? "",
                weather = track?.Weather?.ToString() ?? "",
                surface = track?.Surface.ToString() ?? "",
                TuneId = m.Groups[12].Value,
                tuneGuess = m.Groups[13].Success,
            };
        }

        private static float R(float v, int digits) => (float)Math.Round(v, digits);

        private const float G = 9.81f;

        private static float Celsius(float f) => (f - 32f) * 5f / 9f;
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
        /// <summary>The game's route this lap is, by its shape (<see cref="RouteMatcher"/>); "" when not known.</summary>
        [DataMember(Order = 14)] public string route = "";
        /// <summary>No route of the game has this shape: an EventLab route ("custom").</summary>
        [DataMember(Order = 15)] public bool custom;
        /// <summary>The player's own name for the track, when given.</summary>
        [DataMember(Order = 16)] public string trackName = "";
        /// <summary>Another player's lap (imported, since 2026-12-04): its file is <see cref="ImportedLaps.Prefix"/> + name.</summary>
        [DataMember(Order = 17)] public bool imported;
        /// <summary>The name its driver put on an imported lap ("" = none).</summary>
        [DataMember(Order = 18)] public string by = "";
        /// <summary>The track's condition by the app's names ("Summer", "Clear", "Dry"); "" = not known (ADR-0042).</summary>
        [DataMember(Order = 19)] public string season = "";
        [DataMember(Order = 20)] public string weather = "";
        [DataMember(Order = 21)] public string surface = "";
        /// <summary>The tune's name, when known; filled from <see cref="TuneId"/> for the lists and the 3D view.</summary>
        [DataMember(Order = 22)] public string tune = "";
        /// <summary>The tune is only the likeliest one.</summary>
        [DataMember(Order = 23)] public bool tuneGuess;
#pragma warning restore IDE1006

        /// <summary>The tune's id from the file's name ("" = none; not sent to the 3D view).</summary>
        public string TuneId = "";

        public TrackState? Track => TrackState.Of(season, weather, surface);

        /// <summary>The file's size (not sent to the 3D view).</summary>
        public long Bytes;
    }
}
