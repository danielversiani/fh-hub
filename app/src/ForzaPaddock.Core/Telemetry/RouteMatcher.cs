using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace ForzaPaddock.Core.Telemetry
{
    /// <summary>A route of the game as the app knows it: its name and its shape (centred, unit spread).</summary>
    [DataContract]
    public sealed class RouteShape
    {
#pragma warning disable IDE1006 // JSON names, as pnpm app:routes writes them
        [DataMember(Order = 1)] public string id = "";
        [DataMember(Order = 2)] public string name = "";
        /// <summary>"circuit" or "sprint".</summary>
        [DataMember(Order = 3)] public string kind = "";
        /// <summary>Points of the line, x and y (y = −z of the game's map plane, as the route pictures are drawn).</summary>
        [DataMember(Order = 4)] public List<double[]> shape = new List<double[]>();
#pragma warning restore IDE1006

        public bool IsCircuit => kind == "circuit";
    }

    /// <summary>
    /// Names a recorded lap by its shape (the owner, 2026-12-03: "identificar qual o nome do circuito pelo
    /// formato e o que for de eventlab ele colocar uma tag 'custom'"). The same comparison the pipeline
    /// recognises recordings with (pipeline/telemetry/routes.ts, ADR-0021): both lines centred and scaled
    /// to a unit spread, then the mean distance from each to the other. Size and position do not count,
    /// so a route picture and a driven lap compare.
    /// </summary>
    public sealed class RouteMatcher
    {
        /// <summary>Above this the best route is not trusted (0.03–0.14 for right matches, 0.33 for an unlisted route).</summary>
        public const double Limit = 0.25;

        private readonly List<(RouteShape route, List<(double x, double y)> line, List<(double x, double y)> thin)> _routes =
            new List<(RouteShape, List<(double, double)>, List<(double, double)>)>();

        public RouteMatcher(IEnumerable<RouteShape> routes)
        {
            foreach (var r in routes)
            {
                var line = r.shape.Where(p => p.Length >= 2).Select(p => (p[0], p[1])).ToList();
                if (line.Count < 2) continue;
                _routes.Add((r, line, Thin(line, 200)));
            }
        }

        public int Count => _routes.Count;

        /// <summary>
        /// Changes whenever the routes do (a route added, like the Edo Circuit on 2026-12-04, or a better
        /// shape): FNV-1a over every id and point, so the laps already named are named again.
        /// </summary>
        public string Signature => _signature ??= MakeSignature();

        private string? _signature;

        private string MakeSignature()
        {
            unchecked
            {
                var hash = 14695981039346656037UL;
                void Add(ulong v)
                {
                    for (var i = 0; i < 8; i++)
                    {
                        hash ^= (v >> (i * 8)) & 0xff;
                        hash *= 1099511628211UL;
                    }
                }
                foreach (var (route, line, _) in _routes)
                {
                    foreach (var c in route.id) Add(c);
                    foreach (var c in route.kind) Add(c);
                    foreach (var (x, y) in line)
                    {
                        Add((ulong)BitConverter.DoubleToInt64Bits(x));
                        Add((ulong)BitConverter.DoubleToInt64Bits(y));
                    }
                }
                return _routes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        /// <summary>The routes by id.</summary>
        public IReadOnlyDictionary<string, RouteShape> Routes => _byId ??= _routes.GroupBy(r => r.route.id).ToDictionary(g => g.Key, g => g.First().route, StringComparer.Ordinal);

        private Dictionary<string, RouteShape>? _byId;

        /// <summary>The routes in the app's file (Data/routes.json); empty when the text is not one.</summary>
        public static RouteMatcher Load(string? json)
        {
            var list = json == null ? null : Presets.Json.Read<List<RouteShape>>(json);
            return new RouteMatcher(list ?? new List<RouteShape>());
        }

        /// <summary>
        /// The route this driven line is (x and z of the game's map plane), among the routes of the same
        /// kind (a lap of a circuit, or a point-to-point run); null when none is close enough.
        /// </summary>
        public RouteShape? Match(IReadOnlyList<(double x, double z)> driven, bool isLap, out double score)
        {
            var best = Closest(driven, isLap, out score);
            return score <= Limit ? best : null;
        }

        /// <summary>The route of the same kind closest to this driven line, however far (for checks); null when there are none.</summary>
        public RouteShape? Closest(IReadOnlyList<(double x, double z)> driven, bool isLap, out double score)
        {
            score = double.PositiveInfinity;
            if (driven.Count < 10) return null;
            var line = Normalise(Thin(driven.Select(p => (p.x, -p.z)).ToList(), 400));
            RouteShape? best = null;
            foreach (var (route, shape, thin) in _routes)
            {
                if (route.IsCircuit != isLap) continue;
                var s = MeanNearest(line, shape) + MeanNearest(thin, line);
                if (s >= score) continue;
                score = s;
                best = route;
            }
            return best;
        }

        /// <summary>The line moved to its centre and scaled so its points spread over about 1.</summary>
        public static List<(double x, double y)> Normalise(List<(double x, double y)> pts)
        {
            var n = pts.Count;
            double cx = pts.Sum(p => p.x) / n, cy = pts.Sum(p => p.y) / n;
            var r = Math.Sqrt(pts.Sum(p => (p.x - cx) * (p.x - cx) + (p.y - cy) * (p.y - cy)) / n);
            if (r == 0) r = 1;
            return pts.Select(p => ((p.x - cx) / r, (p.y - cy) / r)).ToList();
        }

        internal static List<T> Thin<T>(List<T> pts, int max)
        {
            var step = Math.Max(1, pts.Count / max);
            var thin = new List<T>();
            for (var i = 0; i < pts.Count; i += step) thin.Add(pts[i]);
            return thin;
        }

        /// <summary>Mean distance from each point of <paramref name="a"/> to the nearest point of <paramref name="b"/>, each capped at 1.</summary>
        internal static double MeanNearest(List<(double x, double y)> a, List<(double x, double y)> b)
        {
            const double cell = 0.05;
            var grid = new Dictionary<(long, long), List<(double x, double y)>>();
            foreach (var p in b)
            {
                var k = ((long)Math.Round(p.x / cell, MidpointRounding.AwayFromZero), (long)Math.Round(p.y / cell, MidpointRounding.AwayFromZero));
                if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<(double, double)>();
                list.Add(p);
            }
            double sum = 0;
            foreach (var p in a)
            {
                var gx = (long)Math.Round(p.x / cell, MidpointRounding.AwayFromZero);
                var gy = (long)Math.Round(p.y / cell, MidpointRounding.AwayFromZero);
                var best = double.PositiveInfinity;
                for (var r = 0; r < 12 && best > (r - 1) * cell; r++)
                {
                    for (var dx = -r; dx <= r; dx++)
                    {
                        for (var dy = -r; dy <= r; dy++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                            if (!grid.TryGetValue((gx + dx, gy + dy), out var near)) continue;
                            foreach (var q in near)
                            {
                                var d = Math.Sqrt((p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y));
                                if (d < best) best = d;
                            }
                        }
                    }
                }
                sum += Math.Min(best, 1);
            }
            return sum / a.Count;
        }

        /// <summary>The driven line of a lap file (its x and z columns); empty when the file has none.</summary>
        public static List<(double x, double z)> Line(RecordedLap lap)
        {
            var line = new List<(double, double)>();
            int x = lap.Channels.IndexOf("x"), z = lap.Channels.IndexOf("z");
            if (x < 0 || z < 0) return line;
            foreach (var row in lap.Samples)
                if (row.Length > Math.Max(x, z)) line.Add((row[x], row[z]));
            return line;
        }
    }

    /// <summary>
    /// Which route each recorded lap is, worked out once per file and kept in a small file next to the
    /// laps (reading every lap each time the list shows would be slow). "" = no route of the game: an
    /// EventLab route, tagged "custom". The file also keeps the routes' <see cref="RouteMatcher.Signature"/>:
    /// when an app update brings other routes, every lap is worked out again.
    /// </summary>
    public sealed class LapRoutes
    {
        private readonly LapStore _store;
        private readonly RouteMatcher _matcher;
        private readonly string _file;
        private readonly object _lock = new object();
        private Dictionary<string, string>? _known;

        /// <summary>The entry that holds the routes' signature (no lap file starts with "#").</summary>
        private const string SignatureKey = "#routes";

        public LapRoutes(LapStore store, RouteMatcher matcher, string file)
        {
            _store = store;
            _matcher = matcher;
            _file = file;
        }

        public RouteMatcher Matcher => _matcher;

        private Dictionary<string, string> Known()
        {
            if (_known != null) return _known;
            var text = TextFile.Read(_file);
            var read = text == null ? null : Presets.Json.Read<Dictionary<string, string>>(text);
            // Worked out with other routes (or before the signature was kept): start again.
            if (read == null || !read.TryGetValue(SignatureKey, out var signature) || signature != _matcher.Signature)
                read = new Dictionary<string, string>(StringComparer.Ordinal) { [SignatureKey] = _matcher.Signature };
            _known = read;
            return _known;
        }

        /// <summary>The route id of a lap already worked out ("" = custom); false when not yet.</summary>
        public bool TryGet(string file, out string route)
        {
            lock (_lock) return Known().TryGetValue(file, out route!);
        }

        /// <summary>Works out the laps not known yet (reads their files). True when any was added.</summary>
        public bool Fill(IEnumerable<LapInfo> laps)
        {
            if (_matcher.Count == 0) return false;
            List<LapInfo> missing;
            lock (_lock) missing = laps.Where(l => !Known().ContainsKey(l.file)).ToList();
            if (missing.Count == 0) return false;
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var info in missing)
            {
                var text = _store.Read(info.file);
                var lap = text == null ? null : Presets.Json.Read<RecordedLap>(text);
                if (lap == null) continue;
                found[info.file] = _matcher.Match(RouteMatcher.Line(lap), info.isLap, out _)?.id ?? "";
            }
            if (found.Count == 0) return false;
            lock (_lock)
            {
                var known = Known();
                foreach (var pair in found) known[pair.Key] = pair.Value;
                // Laps deleted since: forgotten.
                var present = new HashSet<string>(laps.Select(l => l.file), StringComparer.Ordinal);
                foreach (var gone in known.Keys.Where(k => k != SignatureKey && !present.Contains(k)).ToList()) known.Remove(gone);
                TextFile.Write(_file, Presets.Json.Write(known));
            }
            return true;
        }

        /// <summary>
        /// Puts the route's name and the "custom" mark on each lap, and the player's own name for its
        /// track when there is one.
        /// </summary>
        public void Name(IEnumerable<LapInfo> laps, IReadOnlyList<TrackName> names)
        {
            var routes = _matcher.Routes;
            foreach (var lap in laps)
            {
                lap.route = "";
                lap.custom = false;
                if (TryGet(lap.file, out var id))
                {
                    if (id.Length == 0) lap.custom = true;
                    else if (routes.TryGetValue(id, out var r)) lap.route = r.name;
                }
                lap.trackName = TrackName.For(lap, names)?.name ?? "";
            }
        }
    }

    /// <summary>The player's name for a track (a custom route, or any other), found again by its start and length.</summary>
    [DataContract]
    public sealed class TrackName
    {
#pragma warning disable IDE1006
        [DataMember(Order = 1)] public bool isLap;
        [DataMember(Order = 2)] public double startX;
        [DataMember(Order = 3)] public double startZ;
        [DataMember(Order = 4)] public double distance;
        [DataMember(Order = 5)] public string name = "";
#pragma warning restore IDE1006

        public static TrackName From(LapInfo lap, string name) =>
            new TrackName { isLap = lap.isLap, startX = lap.startX, startZ = lap.startZ, distance = lap.distance, name = name };

        /// <summary>The name for this lap's track (the same rule that puts laps on one track).</summary>
        public static TrackName? For(LapInfo lap, IReadOnlyList<TrackName> names)
        {
            foreach (var n in names)
            {
                var probe = new LapInfo { isLap = n.isLap, startX = n.startX, startZ = n.startZ, distance = n.distance };
                if (LapLibrary.SameTrack(probe, lap)) return n;
            }
            return null;
        }
    }
}
