using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Races;
using ForzaPaddock.Core.Screens;
using ForzaPaddock.Core.Telemetry;

namespace ForzaPaddock.App.Screens
{
    /// <summary>
    /// The upcoming races box's data (ADR-0030): the championship screens the screen reading sees, the
    /// Data Out's packets, and the player's own laps for the routes' lines, the best times and the car
    /// to pick. The laps are read on a pool thread, never while the box is drawn.
    /// </summary>
    internal sealed class RacesWatch
    {
        /// <summary>The laps are looked at again this often while a championship is on.</summary>
        private static readonly TimeSpan LapsEvery = TimeSpan.FromSeconds(30);
        /// <summary>A lap's line is drawn with at most this many points.</summary>
        private const int LinePoints = 240;

        private readonly LapStore _laps;
        private readonly LapRoutes _routes;
        private readonly GarageStore _garage;
        private readonly CatalogStore _catalog;
        private readonly Func<int, string> _carName;

        /// <summary>What the pool thread worked out from the laps, replaced whole.</summary>
        private sealed class Known
        {
            public string Key = "";
            public DateTime At;
            public List<DrivenTime> Times = new List<DrivenTime>();
            public Dictionary<string, List<(double x, double y)>> Lines = new Dictionary<string, List<(double x, double y)>>(StringComparer.Ordinal);
            public List<CarPickRow> Picks = new List<CarPickRow>();
            public HashSet<int> Meta = new HashSet<int>();
        }

        private volatile Known _known = new Known();
        private int _busy;
        private volatile bool _lapsChanged = true;
        private readonly Dictionary<int, string> _names = new Dictionary<int, string>();

        public RacesWatch(LapStore laps, LapRoutes routes, GarageStore garage, CatalogStore catalog, Func<int, string> carName)
        {
            _laps = laps;
            _routes = routes;
            _garage = garage;
            _catalog = catalog;
            _carName = carName;
            Names = new RouteNames(routes.Matcher.Routes.Values);
            laps.Changed += () => _lapsChanged = true;
        }

        public ChampionshipTracker Tracker { get; } = new ChampionshipTracker();

        /// <summary>The app's routes by id.</summary>
        public IReadOnlyDictionary<string, RouteShape> Routes => _routes.Matcher.Routes;

        /// <summary>A board from a championship alone, with the routes' own lines and no laps (the pictures of --ocr).</summary>
        public static RacesBoard FromView(ChampionshipView view, BoxOptions options)
        {
            var board = new RacesBoard
            {
                View = view,
                ShowPicks = options.racesCarPick && view.AtSignUp,
                OffMeta = options.racesOffMeta,
                Class = view.Class,
            };
            foreach (var slot in view.Slots)
                board.Tiles.Add(new RaceTile
                {
                    Slot = slot,
                    Closed = slot.IsCircuit,
                    Line = slot.Route != null && RouteDrawing.InOrder(slot.Route) ? slot.Route.shape.Select(p => (p[0], p[1])).ToList() : null,
                });
            return board;
        }

        /// <summary>
        /// A made-up championship for the box's example and while the boxes are placed (the mockup's:
        /// Shirakawa done, Hokubu now, Tateyama Kurobe next), with made-up times and cars.
        /// </summary>
        public static RacesBoard Sample(IReadOnlyDictionary<string, RouteShape>? routes, BoxOptions options)
        {
            RouteShape Route(string id, string name, string kind) =>
                routes != null && routes.TryGetValue(id, out var known) ? known : new RouteShape { id = id, name = name, kind = kind };
            var slots = new List<RaceSlot>
            {
                new RaceSlot { Number = 1, Route = Route("shirakawa-circuit", "Shirakawa Circuit", "circuit"), Laps = 3, Km = 11.4, State = RaceState.Done },
                new RaceSlot { Number = 2, Route = Route("hokubu-circuit", "Hokubu Circuit", "circuit"), Laps = 3, Km = 9.6, State = RaceState.Now },
                new RaceSlot { Number = 3, Route = Route("tateyama-kurobe-sprint", "Tateyama Kurobe Sprint", "sprint"), Km = 8.2, State = RaceState.Later },
            };
            var best = new double?[] { 74.512, 61.873, null };
            var board = new RacesBoard
            {
                View = new ChampionshipView { Slots = slots, AtSignUp = true, Class = "A", SeenAt = DateTime.UtcNow },
                ShowPicks = options.racesCarPick,
                OffMeta = options.racesOffMeta,
                Class = "A",
            };
            for (var i = 0; i < slots.Count; i++)
            {
                var route = slots[i].Route!;
                board.Tiles.Add(new RaceTile
                {
                    Slot = slots[i],
                    Closed = route.IsCircuit,
                    Best = best[i],
                    Line = RouteDrawing.InOrder(route) ? route.shape.Select(p => (p[0], p[1])).ToList() : null,
                });
            }
            var cars = new (string name, double seconds, int routes, bool meta)[]
            {
                ("Lexus RC F", 581.4, 3, true),
                ("BMW M4 Competition", 583.9, 3, false),
                ("Honda Civic Type R", 586.2, 3, false),
                ("Toyota GR Supra", 590.7, 3, true),
                ("Ford Mustang GT", 402.5, 2, false),
            };
            var first = double.NaN;
            foreach (var (name, seconds, count, meta) in cars)
            {
                if (meta && options.racesOffMeta) continue;
                var complete = count == slots.Count;
                if (complete && double.IsNaN(first)) first = seconds;
                board.Picks.Add(new CarPickLine
                {
                    Name = name,
                    Meta = meta,
                    Row = new CarPickRow { Routes = count, Of = slots.Count, Seconds = seconds, Gap = complete ? seconds - first : double.NaN },
                });
            }
            return board;
        }

        public RouteNames Names { get; }

        /// <summary>From the screen reading thread: the lines just read, and the picture for the class card.</summary>
        public void Screen(IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride)
        {
            var screen = RaceReader.Read(lines, width, height, Names);
            if (screen == null) return;
            if (screen.Kind == RaceScreenKind.SignUp && screen.Class == null && screen.Header.HasValue)
                screen.Class = ClassBadge.Find(bgra, width, height, stride, screen.Header.Value);
            Tracker.Seen(screen, DateTime.UtcNow);
        }

        /// <summary>Each tick, with the last packet when it is fresh (else null: the menus or no game).</summary>
        public void Packet(Packet? fresh) => Tracker.Packet(fresh ?? new Packet(), DateTime.UtcNow);

        /// <summary>What the box draws now, or null when there is no championship. On the window's thread.</summary>
        public RacesBoard? Board(Packet? lastCar, BoxOptions options)
        {
            var now = DateTime.UtcNow;
            var view = Tracker.View(now);
            if (view == null) return null;
            var classNumber = ClassNumber(view.Class);
            var fromCar = classNumber < 0 && lastCar != null && lastCar.CarOrdinal != 0;
            if (fromCar) classNumber = lastCar!.CarClass;
            var key = string.Join(",", view.Slots.Select(s => (s.Route?.id ?? "?") + ":" + s.Laps + ":" + (s.State == RaceState.Missed ? "m" : "")))
                      + "|" + classNumber + "|" + options.racesOffMeta;
            var known = _known;
            if ((known.Key != key || _lapsChanged || now - known.At >= LapsEvery) && Interlocked.Exchange(ref _busy, 1) == 0)
            {
                var slots = view.Slots;
                var offMeta = options.racesOffMeta;
                // The lines already drawn are kept while no lap was added or deleted.
                var keep = _lapsChanged ? null : known.Lines;
                _lapsChanged = false;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        _known = Work(key, slots, classNumber, offMeta, keep);
                    }
                    catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
                    {
                        // The laps' folder is busy: next time.
                    }
                    finally
                    {
                        _busy = 0;
                    }
                });
            }

            var board = new RacesBoard
            {
                View = view,
                ShowPicks = options.racesCarPick && view.AtSignUp,
                OffMeta = options.racesOffMeta,
                Class = classNumber >= 0 ? Core.Telemetry.Packet.ClassName(classNumber) : null,
                ClassFromCar = fromCar,
                Visible = options.racesHide <= 0 || (now - view.SeenAt).TotalSeconds < options.racesHide,
            };
            var car = lastCar?.CarOrdinal ?? 0;
            foreach (var slot in view.Slots)
            {
                var tile = new RaceTile { Slot = slot, Closed = slot.IsCircuit };
                if (slot.Route != null)
                {
                    if (known.Lines.TryGetValue(slot.Route.id, out var line)) tile.Line = line;
                    var mine = known.Times.Where(t => t.CarOrdinal == car && t.RouteId == slot.Route.id && t.IsLap == slot.Route.IsCircuit).ToList();
                    if (mine.Count > 0) tile.Best = mine.Min(t => t.Seconds);
                }
                board.Tiles.Add(tile);
            }
            if (board.ShowPicks && known.Key == key)
                foreach (var row in known.Picks)
                    board.Picks.Add(new CarPickLine { Row = row, Name = NameOf(row.CarOrdinal), Meta = known.Meta.Contains(row.CarOrdinal) });
            return board;
        }

        private string NameOf(int ordinal)
        {
            if (_names.TryGetValue(ordinal, out var name)) return name;
            name = _carName(ordinal);
            if (name.Length == 0) return "#" + ordinal;
            _names[ordinal] = name;
            return name;
        }

        /// <summary>The game's class number of a letter, or −1.</summary>
        internal static int ClassNumber(string? letter)
        {
            if (letter == null) return -1;
            for (var i = 0; i <= 7; i++)
                if (Core.Telemetry.Packet.ClassName(i) == letter) return i;
            return -1;
        }

        /// <summary>On a pool thread: the laps' routes, times, lines, and the cars to pick.</summary>
        private Known Work(string key, IReadOnlyList<RaceSlot> slots, int classNumber, bool offMeta, Dictionary<string, List<(double x, double y)>>? keep)
        {
            var laps = _laps.List();
            _routes.Fill(laps);
            var known = new Known { Key = key, At = DateTime.UtcNow };
            var byRoute = new Dictionary<string, List<LapInfo>>(StringComparer.Ordinal);
            foreach (var lap in laps)
            {
                if (!_routes.TryGet(lap.file, out var route) || route.Length == 0 || lap.time <= 0) continue;
                known.Times.Add(new DrivenTime { CarOrdinal = lap.carOrdinal, CarClass = lap.carClass, RouteId = route, IsLap = lap.isLap, Seconds = lap.time });
                if (!byRoute.TryGetValue(route, out var list)) byRoute[route] = list = new List<LapInfo>();
                list.Add(lap);
            }

            // Each route's line: the player's own lap there (the fastest), else the route's own points
            // when they are in order (14 of the 91), else none.
            foreach (var slot in slots)
            {
                var route = slot.Route;
                if (route == null || known.Lines.ContainsKey(route.id)) continue;
                if (keep != null && keep.TryGetValue(route.id, out var kept))
                {
                    known.Lines[route.id] = kept;
                    continue;
                }
                List<(double x, double y)>? line = null;
                if (byRoute.TryGetValue(route.id, out var driven))
                {
                    foreach (var lap in driven.Where(l => l.isLap == route.IsCircuit).OrderBy(l => l.time).Take(3))
                    {
                        var text = _laps.Read(lap.file);
                        var recorded = text == null ? null : Json.Read<RecordedLap>(text);
                        if (recorded == null) continue;
                        var points = RouteMatcher.Line(recorded);
                        if (points.Count < 10) continue;
                        var step = Math.Max(1, points.Count / LinePoints);
                        line = new List<(double x, double y)>();
                        for (var i = 0; i < points.Count; i += step) line.Add((points[i].x, -points[i].z));
                        break;
                    }
                }
                if (line == null && RouteDrawing.InOrder(route))
                    line = route.shape.Where(p => p.Length >= 2).Select(p => (p[0], p[1])).ToList();
                if (line != null) known.Lines[route.id] = line;
            }

            // The cars on a meta list in this class (the site's tiers), to mark them and leave them out on request.
            var catalog = _catalog.Catalog;
            var garage = _garage.View();
            var letter = classNumber >= 0 ? Core.Telemetry.Packet.ClassName(classNumber) : null;
            bool IsMeta(int ordinal)
            {
                var id = catalog == null ? null : garage.Ordinals.CarOf(ordinal);
                if (id == null) return false;
                return catalog!.TunesFor(id).Any(t => (t.tier == "meta-plus" || t.tier == "meta") && (letter == null || t.cls == letter));
            }
            foreach (var ordinal in known.Times.Select(t => t.CarOrdinal).Distinct())
                if (IsMeta(ordinal)) known.Meta.Add(ordinal);
            known.Picks = CarPick.Rank(known.Times, slots, classNumber, offMeta ? known.Meta.Contains : (Func<int, bool>?)null);
            return known;
        }
    }
}
