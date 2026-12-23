using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Training
{
    /// <summary>The three kinds of lap record (ADR-0036, item 8): the car (in its class) on the route, the class on the route, any car on the route.</summary>
    public enum RecordKind
    {
        Car,
        Class,
        Any,
    }

    public static class RecordKinds
    {
        /// <summary>The highest first: any car, then the class, then the car.</summary>
        public static readonly RecordKind[] Ranked = { RecordKind.Any, RecordKind.Class, RecordKind.Car };

        /// <summary>The kind's name in the file.</summary>
        public static string Name(RecordKind kind) => kind == RecordKind.Any ? "any" : kind == RecordKind.Class ? "class" : "car";

        public static RecordKind? Parse(string? name) =>
            name == "any" ? RecordKind.Any : name == "class" ? RecordKind.Class : name == "car" ? RecordKind.Car : (RecordKind?)null;

        public static int Rank(string? name) => name == "any" ? 0 : name == "class" ? 1 : 2;
    }

    /// <summary>
    /// The records list's file, records.json in the app's folder (ADR-0036, item 8): the routes found in the player's
    /// own laps, the best time of each kind on each, the records that fell (newest first) and the newest lap read.
    /// </summary>
    [DataContract]
    public sealed class RecordsFile
    {
        public const string FormatName = "forza-paddock-records";
        /// <summary>2 since 2026-12-22 (the track's condition, ADR-0042): an older app must not mix the conditions again.</summary>
        public const int CurrentVersion = 2;

        [DataMember(Order = 1)] public string format = FormatName;
        [DataMember(Order = 2)] public int version = CurrentVersion;
        /// <summary>The newest lap the list has read (its finish, UTC); laps after it are read at the next start.</summary>
        [DataMember(Order = 3)] public string lastAt = "";
        [DataMember(Order = 4)] public List<RecordRoute>? routes = new List<RecordRoute>();
        [DataMember(Order = 5)] public List<RecordBest>? bests = new List<RecordBest>();
        /// <summary>The records that fell, newest first.</summary>
        [DataMember(Order = 6)] public List<RecordRow>? rows = new List<RecordRow>();

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            format = "";
            version = 0;
            lastAt = "";
            routes = new List<RecordRoute>();
            bests = new List<RecordBest>();
            rows = new List<RecordRow>();
        }
    }

    /// <summary>A route found in the player's laps: where it starts and goes (its line), circuit or sprint, and its length.</summary>
    [DataContract]
    public sealed class RecordRoute
    {
        [DataMember(Order = 1)] public int id;
        [DataMember(Order = 2)] public bool isLap;
        /// <summary>DistanceTraveled units of its longest lap or run.</summary>
        [DataMember(Order = 3)] public float distance;
        [DataMember(Order = 4)] public float metres;
        /// <summary>Rows of [d, x, z], at most <see cref="LapFacts.MaxLinePoints"/>.</summary>
        [DataMember(Order = 5)] public List<float[]>? line = new List<float[]>();
        /// <summary>The game's route with this shape (RouteMatcher's id); "" for a route of the player's own (EventLab), or not worked out yet.</summary>
        [DataMember(Order = 6)] public string game = "";
        /// <summary>The routes' signature <see cref="game"/> was worked out with; "" = not yet.</summary>
        [DataMember(Order = 7)] public string named = "";

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            line = new List<float[]>();
            game = "";
            named = "";
        }
    }

    /// <summary>The best time of one kind on one route (for the car kind, of one car in one class; for the class kind, of one class).</summary>
    [DataContract]
    public sealed class RecordBest
    {
        [DataMember(Order = 1)] public int route;
        /// <summary>"car", "class" or "any".</summary>
        [DataMember(Order = 2)] public string kind = "";
        /// <summary>The car that holds it.</summary>
        [DataMember(Order = 3)] public int car;
        [DataMember(Order = 4)] public int carClass;
        [DataMember(Order = 5)] public float time;
        [DataMember(Order = 6)] public float distance;
        [DataMember(Order = 7)] public string at = "";
        /// <summary>The track's condition ("Dry", "Wet", "Snow"): each has records of its own; left out when not known.</summary>
        [DataMember(Order = 8, EmitDefaultValue = false)] public string? surface;

        public RecordBest Copy() => new RecordBest { route = route, kind = kind, car = car, carClass = carClass, time = time, distance = distance, at = at, surface = surface };

        public void Take(RecordBest other)
        {
            car = other.car;
            carClass = other.carClass;
            time = other.time;
            distance = other.distance;
            at = other.at;
        }
    }

    /// <summary>One line of the list: a lap (or, merged, the laps of one event) that broke one or more records.</summary>
    [DataContract]
    public sealed class RecordRow
    {
        /// <summary>When its (last) lap finished, UTC.</summary>
        [DataMember(Order = 1)] public string at = "";
        [DataMember(Order = 2)] public int route;
        [DataMember(Order = 3)] public int car;
        [DataMember(Order = 4)] public int carClass;
        /// <summary>The new time (the last of the event, when merged).</summary>
        [DataMember(Order = 5)] public float time;
        /// <summary>The lap's file in the laps folder, "" when it was not recorded.</summary>
        [DataMember(Order = 6)] public string file = "";
        /// <summary>How many laps of the event broke a record (1 when not merged).</summary>
        [DataMember(Order = 7)] public int laps = 1;
        /// <summary>A lap from before 2026-12-13, whose file does not say whether a rewind took it back.</summary>
        [DataMember(Order = 8)] public bool unknownRewind;
        /// <summary>The kinds that fell, the highest first, each with the time it had before (before the event, when merged).</summary>
        [DataMember(Order = 9)] public List<RecordFall>? kinds = new List<RecordFall>();
        /// <summary>The track's condition by the app's names, each part only when known (ADR-0042).</summary>
        [DataMember(Order = 10, EmitDefaultValue = false)] public string? season;
        [DataMember(Order = 11, EmitDefaultValue = false)] public string? weather;
        [DataMember(Order = 12, EmitDefaultValue = false)] public string? surface;
        /// <summary>The tune's name, when known.</summary>
        [DataMember(Order = 13, EmitDefaultValue = false)] public string? tune;
        [DataMember(Order = 14, EmitDefaultValue = false)] public bool tuneGuess;

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            at = "";
            file = "";
            laps = 1;
            kinds = new List<RecordFall>();
        }

        /// <summary>The fall shown: the one of <paramref name="kind"/>, or the highest when none is given; null when that kind did not fall.</summary>
        public RecordFall? Shown(RecordKind? kind)
        {
            if (kinds == null || kinds.Count == 0) return null;
            if (kind == null) return kinds[0];
            var name = RecordKinds.Name(kind.Value);
            return kinds.Find(k => k.kind == name);
        }

        public RecordRow Copy()
        {
            var copy = new RecordRow
            {
                at = at, route = route, car = car, carClass = carClass, time = time, file = file, laps = laps, unknownRewind = unknownRewind,
                kinds = new List<RecordFall>(),
                season = season, weather = weather, surface = surface, tune = tune, tuneGuess = tuneGuess,
            };
            foreach (var k in kinds ?? new List<RecordFall>()) copy.kinds.Add(k.Copy());
            return copy;
        }

        public void Take(RecordRow other)
        {
            at = other.at;
            route = other.route;
            car = other.car;
            carClass = other.carClass;
            time = other.time;
            file = other.file;
            laps = other.laps;
            unknownRewind = other.unknownRewind;
            season = other.season;
            weather = other.weather;
            surface = other.surface;
            tune = other.tune;
            tuneGuess = other.tuneGuess;
            kinds = other.Copy().kinds;
        }
    }

    /// <summary>One kind of record that fell, with the time, date and car it had before.</summary>
    [DataContract]
    public sealed class RecordFall
    {
        [DataMember(Order = 1)] public string kind = "";
        [DataMember(Order = 2)] public float previous;
        [DataMember(Order = 3)] public string previousAt = "";
        [DataMember(Order = 4)] public int previousCar;
        [DataMember(Order = 5)] public int previousClass;
        /// <summary>One of the two laps has no condition: compared all the same, and marked with a "!" (the owner, 2026-12-22).</summary>
        [DataMember(Order = 6, EmitDefaultValue = false)] public bool unsure;

        public RecordFall Copy() => new RecordFall { kind = kind, previous = previous, previousAt = previousAt, previousCar = previousCar, previousClass = previousClass, unsure = unsure };
    }

    /// <summary>Why records.json could not be used.</summary>
    public enum RecordsProblem
    {
        None,
        /// <summary>Some other file under the name.</summary>
        NotRecords,
        /// <summary>Written by a newer app: shown as unreadable and never written over.</summary>
        Newer,
        /// <summary>Not readable (cut short, edited by hand…).</summary>
        Damaged,
    }

    public static class RecordsJson
    {
        [DataContract]
        private sealed class Head
        {
            [DataMember(Order = 1)] public string format = "";
            [DataMember(Order = 2)] public int version = -1;
        }

        public static RecordsFile? Read(string text, out RecordsProblem problem)
        {
            Head? head;
            RecordsFile? file;
            try
            {
                // The name and version first: a newer file may not read as this version at all.
                head = Json.Read<Head>(text);
                file = head == null || head.format != RecordsFile.FormatName || head.version > RecordsFile.CurrentVersion ? null : Json.Read<RecordsFile>(text);
            }
            catch (Exception e) when (e is System.Xml.XmlException || e is ArgumentException || e is InvalidOperationException || e is OverflowException)
            {
                head = null;
                file = null;
            }
            if (head == null)
            {
                problem = RecordsProblem.Damaged;
                return null;
            }
            if (head.format != RecordsFile.FormatName)
            {
                problem = RecordsProblem.NotRecords;
                return null;
            }
            if (head.version > RecordsFile.CurrentVersion)
            {
                problem = RecordsProblem.Newer;
                return null;
            }
            if (file == null)
            {
                problem = RecordsProblem.Damaged;
                return null;
            }
            Clean(file);
            problem = RecordsProblem.None;
            return file;
        }

        public static string Write(RecordsFile file) => Json.Write(file, indent: false);

        /// <summary>Drops what cannot be right (empty entries, lines without three numbers per point).</summary>
        private static void Clean(RecordsFile file)
        {
            file.lastAt ??= "";
            file.routes = (file.routes ?? new List<RecordRoute>()).FindAll(r => r != null);
            foreach (var r in file.routes)
            {
                r.line = (r.line ?? new List<float[]>()).FindAll(p => p != null && p.Length >= 3);
                r.game ??= "";
                r.named ??= "";
            }
            file.routes.RemoveAll(r => r.line!.Count < 2);
            file.bests = (file.bests ?? new List<RecordBest>()).FindAll(b => b != null && RecordKinds.Parse(b.kind) != null);
            foreach (var b in file.bests) b.at ??= "";
            file.rows = (file.rows ?? new List<RecordRow>()).FindAll(r => r != null);
            foreach (var row in file.rows)
            {
                row.at ??= "";
                row.file ??= "";
                row.kinds = (row.kinds ?? new List<RecordFall>()).FindAll(k => k != null && RecordKinds.Parse(k.kind) != null);
                foreach (var k in row.kinds) k.previousAt ??= "";
            }
            file.rows.RemoveAll(r => r.kinds!.Count == 0);
        }
    }
}
