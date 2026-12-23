using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>
    /// A lap one player exports for another (the owner, 2026-12-04: "exportar um 'fantasma' que
    /// essencialmente é a telemetria da sua volta pra outro jogador poder carregar lá no app dele e depois
    /// usar como referência de delta"): the recorded lap as the app keeps it, and the name its driver chose
    /// to put on it, if any. A file the player saves and passes on however they like; the app sends nothing
    /// (ADR-0025).
    /// </summary>
    [DataContract]
    public sealed class SharedLap
    {
        public const string FormatName = "forza-paddock-lap";
        public const string Extension = ".fplap";
        /// <summary>Larger than any lap the app records (a long sprint is a few MB).</summary>
        public const long MaxBytes = 40L * 1024 * 1024;
        public const int MaxDriver = 40;
        /// <summary>Rows of a lap: a 60 km sprint at one row every 2 units is about 40,000.</summary>
        public const int MaxRows = 200000;
        public const int MaxChannels = 64;

#pragma warning disable IDE1006 // JSON names
        [DataMember(Order = 1)] public string format = FormatName;
        [DataMember(Order = 2)] public int version = 1;
        /// <summary>The name the driver typed in the app (optional; nothing else about them).</summary>
        [DataMember(Order = 3)] public string driver = "";
        /// <summary>The app version that wrote it.</summary>
        [DataMember(Order = 4)] public string app = "";
        [DataMember(Order = 5)] public RecordedLap? lap;
#pragma warning restore IDE1006

        /// <summary>Why a file could not be imported.</summary>
        public enum Problem
        {
            None,
            /// <summary>Not a lap exported by the app (another file, or broken).</summary>
            NotALap,
            TooBig,
            /// <summary>A lap, but with values that cannot be (a row too short, a time that goes back…).</summary>
            Damaged,
            /// <summary>Written by a newer app.</summary>
            Newer,
            AlreadyThere,
            /// <summary>The folder could not be written.</summary>
            CannotSave,
        }

        /// <summary>The file's text for this lap (the driver's name cleaned and cut).</summary>
        public static string Write(RecordedLap lap, string driver, string appVersion) =>
            Json.Write(new SharedLap { driver = CleanName(driver), app = appVersion ?? "", lap = lap.ForOthers() }, indent: false);

        /// <summary>
        /// The lap in a file another player made, checked as data from outside: only the known fields,
        /// every number a real one, rows as long as the columns, distance and time never going back, and
        /// the driver's name cut short. Null with the reason when it cannot be used.
        /// </summary>
        public static RecordedLap? Read(string text, out string driver, out Problem problem)
        {
            driver = "";
            problem = Problem.NotALap;
            if (text == null) return null;
            if (Encoding.UTF8.GetByteCount(text) > MaxBytes)
            {
                problem = Problem.TooBig;
                return null;
            }
            SharedLap? shared;
            try
            {
                shared = Json.Read<SharedLap>(text);
            }
            catch (Exception e) when (e is System.Xml.XmlException || e is InvalidCastException || e is OverflowException ||
                                      e is ArgumentException || e is FormatException || e is InvalidOperationException)
            {
                return null;
            }
            if (shared == null || shared.format != FormatName || shared.lap == null) return null;
            if (shared.version > 1)
            {
                problem = Problem.Newer;
                return null;
            }
            var lap = shared.lap;
            problem = Problem.Damaged;
            if (!Valid(lap)) return null;
            lap.IsBest = false;
            // The condition only in the words the app knows (as data from outside), and never a tune (ADR-0042).
            lap = lap.ForOthers();
            lap.Track = lap.Track;
            lap.Metres = RecordedLap.PathMetres(lap.Samples);
            driver = CleanName(shared.driver);
            problem = Problem.None;
            return lap;
        }

        private static bool Valid(RecordedLap lap)
        {
            if (lap.Version < 1 || lap.Version > 2) return false;
            if (!DateTime.TryParse(lap.RecordedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out _)) return false;
            if (lap.CarOrdinal < 0 || lap.CarOrdinal > 1000000 || lap.CarClass < 0 || lap.CarClass > 9) return false;
            if (lap.PerformanceIndex < 0 || lap.PerformanceIndex > 1000 || lap.Drivetrain < 0 || lap.Drivetrain > 3) return false;
            if (!Finite(lap.Time) || lap.Time <= 0f || lap.Time > 3600f) return false;
            if (!Finite(lap.Distance) || lap.Distance <= 0f) return false;
            var channels = lap.Channels;
            if (channels == null || channels.Count < 5 || channels.Count > MaxChannels) return false;
            // The first five are where the app and the viewer look for them.
            for (var i = 0; i < 5; i++)
                if (channels[i] != RecordedLap.ChannelNames[i]) return false;
            if (channels.Any(c => c == null || c.Length == 0 || c.Length > 24 || !c.All(char.IsLetterOrDigit))) return false;
            if (channels.Distinct(StringComparer.Ordinal).Count() != channels.Count) return false;
            var rows = lap.Samples;
            if (rows == null || rows.Count < 10 || rows.Count > MaxRows) return false;
            float lastD = float.MinValue, lastT = float.MinValue;
            foreach (var row in rows)
            {
                if (row == null || row.Length != channels.Count) return false;
                foreach (var v in row)
                    if (!Finite(v)) return false;
                // A rewind is cut out of the lap before it is kept, so neither goes back.
                if (row[0] < lastD - 0.01f || row[1] < lastT - 0.001f) return false;
                lastD = row[0];
                lastT = row[1];
            }
            return lastT <= lap.Time + 5f;
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>The name as typed, without line breaks or control characters, and short.</summary>
        public static string CleanName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var clean = new string(name!.Where(c => !char.IsControl(c)).ToArray()).Trim();
            return clean.Length > MaxDriver ? clean.Substring(0, MaxDriver).TrimEnd() : clean;
        }

        /// <summary>The lap as a reference for the delta bar and the radar, with its driver's name.</summary>
        public static LapReference Reference(RecordedLap lap, string driver)
        {
            var r = new LapReference
            {
                CarKey = lap.CarOrdinal.ToString(CultureInfo.InvariantCulture) + "/" + lap.CarClass.ToString(CultureInfo.InvariantCulture),
                IsLap = lap.IsLap,
                Time = lap.Time,
                Distance = lap.Distance,
                RecordedAt = lap.RecordedAt,
                Driver = driver,
                Track = lap.Track,
            };
            int d = lap.Channels.IndexOf("d"), t = lap.Channels.IndexOf("t"), x = lap.Channels.IndexOf("x"), z = lap.Channels.IndexOf("z");
            if (d < 0 || t < 0 || x < 0 || z < 0) return r;
            // The car values for the ghost marks (ADR-0029), when the file has them.
            int speed = lap.Channels.IndexOf("speed"), rpm = lap.Channels.IndexOf("rpm"), gear = lap.Channels.IndexOf("gear"),
                throttle = lap.Channels.IndexOf("throttle"), brake = lap.Channels.IndexOf("brake"),
                power = lap.Channels.IndexOf("power"), boost = lap.Channels.IndexOf("boost");
            // The steering, clutch and handbrake for the ghost's controller box (2026-12-12); files of version 1 have only the steering.
            int steer = lap.Channels.IndexOf("steer"), clutch = lap.Channels.IndexOf("clutch"), handbrake = lap.Channels.IndexOf("handbrake");
            foreach (var row in lap.Samples)
            {
                if (row.Length <= Math.Max(Math.Max(d, t), Math.Max(x, z))) continue;
                var s = new LapSample(row[d], row[t], row[x], row[z]);
                if (speed >= 0 && rpm >= 0 && gear >= 0 && throttle >= 0 && brake >= 0
                    && row.Length > Math.Max(Math.Max(speed, rpm), Math.Max(gear, Math.Max(throttle, brake))))
                {
                    s.Speed = row[speed] / 3.6f;
                    s.Rpm = row[rpm];
                    s.Gear = (int)Math.Round(row[gear]);
                    s.Throttle = row[throttle];
                    s.Brake = row[brake];
                    if (power >= 0 && row.Length > power) s.Power = row[power] * 1000f;
                    if (boost >= 0 && row.Length > boost) s.Boost = row[boost];
                }
                if (steer >= 0 && row.Length > steer)
                {
                    s.Steer = Math.Max(-1f, Math.Min(1f, row[steer]));
                    if (clutch >= 0 && row.Length > clutch) s.Clutch = Math.Max(0f, Math.Min(1f, row[clutch]));
                    if (handbrake >= 0 && row.Length > handbrake) s.Handbrake = Math.Max(0f, Math.Min(1f, row[handbrake]));
                }
                r.Samples.Add(s);
            }
            return r;
        }
    }

    /// <summary>
    /// Laps other players exported, kept apart from the player's own (a folder of their own): they never
    /// count as the player's best, are never sent to the site as theirs, and "clean laps" leaves them
    /// alone. Each has the name its driver put on it.
    /// </summary>
    public sealed class ImportedLaps
    {
        /// <summary>What the lap list and the 3D view put before an imported lap's file name.</summary>
        public const string Prefix = "imported:";

        private readonly object _lock = new object();
        private Dictionary<string, string>? _drivers;

        public ImportedLaps(string folder)
        {
            Store = new LapStore(folder);
        }

        /// <summary>The files, as for the player's own laps (the same names, list and reading).</summary>
        public LapStore Store { get; }

        private string DriversFile => Path.Combine(Store.Folder, "drivers.json");

        public static string Id(string file) => Prefix + file;

        /// <summary>The file name of an imported lap's id; false for the player's own laps.</summary>
        public static bool IsId(string id, out string file)
        {
            file = id != null && id.StartsWith(Prefix, StringComparison.Ordinal) ? id.Substring(Prefix.Length) : "";
            return file.Length > 0;
        }

        /// <summary>Checks and keeps a lap file another player exported; the lap's file name when it went in.</summary>
        public string? Import(string path, out SharedLap.Problem problem)
        {
            problem = SharedLap.Problem.NotALap;
            string text;
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) return null;
                if (info.Length > SharedLap.MaxBytes)
                {
                    problem = SharedLap.Problem.TooBig;
                    return null;
                }
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return null;
            }
            return Add(text, out problem);
        }

        /// <summary>The same as <see cref="Import"/>, from the file's text.</summary>
        public string? Add(string text, out SharedLap.Problem problem)
        {
            var lap = SharedLap.Read(text, out var driver, out problem);
            if (lap == null) return null;
            var file = lap.FileName();
            lock (_lock)
            {
                if (File.Exists(Path.Combine(Store.Folder, file)))
                {
                    problem = SharedLap.Problem.AlreadyThere;
                    return null;
                }
                var drivers = Drivers();
                drivers[file] = driver;
                try
                {
                    TextFile.Write(Path.Combine(Store.Folder, file), Json.Write(lap, indent: false));
                    TextFile.Write(DriversFile, Json.Write(drivers));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    drivers.Remove(file);
                    problem = SharedLap.Problem.CannotSave;
                    return null;
                }
            }
            Store.NotifyChanged();
            return file;
        }

        /// <summary>The name its driver put on an imported lap ("" = none).</summary>
        public string Driver(string file)
        {
            lock (_lock) return Drivers().TryGetValue(file, out var name) ? name : "";
        }

        /// <summary>The imported laps, newest first, with their driver's name and the "imported" mark (file names as kept).</summary>
        public List<LapInfo> List()
        {
            var laps = Store.List();
            lock (_lock)
            {
                var drivers = Drivers();
                foreach (var lap in laps)
                {
                    lap.imported = true;
                    lap.by = drivers.TryGetValue(lap.file, out var name) ? name : "";
                }
            }
            return laps;
        }

        public int Delete(IEnumerable<string> files)
        {
            var list = files.ToList();
            var gone = Store.Delete(list);
            lock (_lock)
            {
                var drivers = Drivers();
                if (list.Count(drivers.Remove) > 0)
                {
                    try
                    {
                        TextFile.Write(DriversFile, Json.Write(drivers));
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // Names of laps no longer there do no harm.
                    }
                }
            }
            return gone;
        }

        /// <summary>Every imported lap as a reference for the delta bar and the radar.</summary>
        public List<LapReference> References()
        {
            var refs = new List<LapReference>();
            foreach (var info in List())
            {
                var text = Store.Read(info.file);
                var lap = text == null ? null : Json.Read<RecordedLap>(text);
                if (lap == null) continue;
                var r = SharedLap.Reference(lap, info.by);
                if (r.Samples.Count >= 2) refs.Add(r);
            }
            return refs;
        }

        private Dictionary<string, string> Drivers()
        {
            if (_drivers != null) return _drivers;
            var text = TextFile.Read(DriversFile);
            _drivers = (text == null ? null : Json.Read<Dictionary<string, string>>(text)) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            return _drivers;
        }
    }
}
