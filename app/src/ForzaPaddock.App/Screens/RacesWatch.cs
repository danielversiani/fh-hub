using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ForzaPaddock.Core.Catalog;
using ForzaPaddock.Core.Garage;
using ForzaPaddock.Core.Pad;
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
            /// <summary>The car and race <see cref="Tune"/> is for (2026-12-19).</summary>
            public int TuneCar;
            public string TuneRoute = "";
            public RaceTune? Tune;
        }

        /// <summary>A championship screen not read whole is read again sooner for this long (the sign-up slides in and out).</summary>
        private static readonly TimeSpan EagerFor = TimeSpan.FromSeconds(2);
        /// <summary>At most this long in a row: a screen that stays and is never read whole goes back to the usual pace.</summary>
        private static readonly TimeSpan EagerAtMost = TimeSpan.FromSeconds(5);
        /// <summary>The same reading goes to the log again only after this long.</summary>
        private static readonly TimeSpan SameReadLogged = TimeSpan.FromSeconds(10);

        private readonly RacesLog? _log;
        private long _eagerUntil;
        // The reading thread's: when the faster reading began (0 = not since a whole or a plain screen).
        private DateTime _eagerSince;
        // The races box is in the layout (from the window's thread each tick).
        private volatile bool _wanted;
        private bool _logging;
        // The reading thread's last lines in the log.
        private string _lastScreen = "", _lastRead = "";
        private DateTime _lastReadAt;
        // The window thread's.
        private string _lastReading = "";

        private volatile Known _known = new Known();
        private int _busy;
        private volatile bool _lapsChanged = true;
        private readonly Dictionary<int, (string name, bool guess, bool unnamed)> _names = new Dictionary<int, (string, bool, bool)>();
        private int _namesVersion, _namesDriven;

        public RacesWatch(LapStore laps, LapRoutes routes, GarageStore garage, CatalogStore catalog, Func<int, string> carName, RacesLog? log = null)
        {
            _log = log;
            Tracker.Log = Note;
            Condition.Log = Note;
            _laps = laps;
            _routes = routes;
            _garage = garage;
            _catalog = catalog;
            _carName = carName;
            Names = new RouteNames(routes.Matcher.Routes.Values);
            laps.Changed += () => _lapsChanged = true;
            // Each number's classes in the laps: a guess they contradict is not shown (2026-12-12).
            garage.WatchLaps(laps);
        }

        public ChampionshipTracker Tracker { get; } = new ChampionshipTracker();

        /// <summary>The track's condition from the Rivals page, an event's card or the player's pick (ADR-0042).</summary>
        public ConditionWatch Condition { get; } = new ConditionWatch();

        /// <summary>The condition of the event on now or about to start, the championship's race included; null when nothing said it.</summary>
        public TrackState? Track()
        {
            var now = DateTime.UtcNow;
            return Condition.Now(Tracker.View(now), now);
        }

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
                    Points = slot.Route?.shape,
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
                new RaceSlot { Number = 1, Route = Route("shirakawa-circuit", "Shirakawa Circuit", "circuit"), Laps = 3, Km = 11.4, State = RaceState.Done,
                    Conditions = new RaceConditions { Season = RaceSeason.Autumn, Weather = RaceWeather.Fog, Time = RaceTime.Morning } },
                new RaceSlot { Number = 2, Route = Route("hokubu-circuit", "Hokubu Circuit", "circuit"), Laps = 3, Km = 9.6, State = RaceState.Now,
                    Conditions = new RaceConditions { Season = RaceSeason.Summer, Weather = RaceWeather.Clear, Time = RaceTime.LateAfternoon } },
                new RaceSlot { Number = 3, Route = Route("tateyama-kurobe-sprint", "Tateyama Kurobe Sprint", "sprint"), Km = 8.2, State = RaceState.Later,
                    Conditions = new RaceConditions { Season = RaceSeason.Winter, Weather = RaceWeather.Rain, Time = RaceTime.Night } },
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
                    Tune = slots[i].State == RaceState.Now ? RaceTune.Example("Road GT3 Strong") : null,
                    Points = route.shape,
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

        /// <summary>A line for the races log (route ids and numbers only).</summary>
        public void Note(string text) => _log?.Note(text);

        /// <summary>Set each tick by the overlay: the races box is in the layout or the track's condition is read, so the log is kept.</summary>
        public bool Logging
        {
            set
            {
                _wanted = value;
                if (value == _logging || _log == null) return;
                if (!value) Note("log paused: no races box and the track's condition is not read");
                _log.On = _logging = value;
                if (!value) return;
                // Back on: the state of things is written again, not taken as already said.
                _lastScreen = "";
                _lastRead = "";
                _lastReading = "";
            }
        }

        /// <summary>
        /// A championship screen was seen but not read whole a moment ago: the screen reading goes faster
        /// and reads even a picture that looks unchanged, so a sign-up on screen for a second or two is
        /// read whole (2026-12-09).
        /// </summary>
        public bool Eager => _wanted && DateTime.UtcNow.Ticks < Interlocked.Read(ref _eagerUntil);

        /// <summary>
        /// Reading faster for a while more, on a sign-up not read whole or a screen that looks like one;
        /// never past <see cref="EagerAtMost"/> in a row. Null ends it.
        /// </summary>
        private void Hurry(DateTime now, bool on)
        {
            if (!on)
            {
                _eagerSince = default;
                Interlocked.Exchange(ref _eagerUntil, 0);
                return;
            }
            if (_eagerSince == default) _eagerSince = now;
            if (now - _eagerSince <= EagerAtMost) Interlocked.Exchange(ref _eagerUntil, (now + EagerFor).Ticks);
        }

        /// <summary>From the window's thread: whether the screen is read now, and why not (logged when it changes).</summary>
        public void Reading(bool on, string whyNot)
        {
            var text = on ? "screen reading on" : "screen reading off: " + whyNot;
            if (text == _lastReading) return;
            _lastReading = text;
            Note(text);
        }

        /// <summary>
        /// From the screen reading thread: the lines just read, the picture for the class card, and the
        /// kind of screen the tunes box saw (the tunes screen, like the garage, ends a started championship).
        /// </summary>
        public void Screen(IReadOnlyList<OcrLine> lines, byte[] bgra, int width, int height, int stride, ScreenKind kind, Box? highlight = null)
        {
            var now = DateTime.UtcNow;
            var carMenus = kind == ScreenKind.Tunes || ScreenParser.IsGarage(lines, height);
            var label = kind == ScreenKind.Tunes ? "tunes" : carMenus ? "garage" : kind.ToString();
            if (label != _lastScreen)
            {
                _lastScreen = label;
                Note("screen: " + label + ", " + lines.Count + " lines, " + width + "x" + height);
            }
            if (carMenus) Tracker.CarMenus(now);
            var screen = RaceReader.Read(lines, width, height, Names);
            if (screen == null)
            {
                // The other events' own screens (ADR-0042). A car list's lime frame is a car's card.
                var ev = carMenus ? null : EventReader.Read(lines, bgra, width, height, stride, kind == ScreenKind.CarList ? null : highlight);
                if (ev != null)
                {
                    Condition.Seen(ev, now);
                    Hurry(now, false);
                    return;
                }
                var looks = RaceReader.LooksLikeOne(lines);
                Hurry(now, looks);
                if (looks) Logged("a length and a race number, read as no championship screen", now);
                return;
            }
            if (screen.Kind == RaceScreenKind.SignUp && screen.Class == null && screen.Header.HasValue)
                screen.Class = ClassBadge.Find(bgra, width, height, stride, screen.Header.Value);
            RaceReader.ReadSeasons(screen, bgra, width, height, stride);
            Logged("read " + screen.Describe(), now);
            Tracker.Seen(screen, now);
            // A sign-up only: the screen before the start shows one route, and results read like it stay up
            // with no route known (those are read at the usual pace).
            // Conditions that differ from the ones shown: the next read says which is right (2026-12-19).
            Hurry(now, screen.Kind == RaceScreenKind.SignUp && (!screen.Whole || Tracker.Unsettled));
        }

        /// <summary>A reading in the log, unless it says the same as the last one a moment ago.</summary>
        private void Logged(string text, DateTime now)
        {
            if (text == _lastRead && now - _lastReadAt < SameReadLogged) return;
            _lastRead = text;
            _lastReadAt = now;
            Note(text);
        }

        /// <summary>Each tick, with the last packet when it is fresh (else null: the menus or no game).</summary>
        public void Packet(Packet? fresh)
        {
            var now = DateTime.UtcNow;
            Tracker.Packet(fresh ?? new Packet(), now);
            Condition.Packet(fresh, now);
        }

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
            var car = lastCar?.CarOrdinal ?? 0;
            var nowRoute = view.Now?.Route;
            var tuneHere = known.TuneCar == car && known.TuneRoute == (nowRoute?.id ?? "");
            if ((known.Key != key || !tuneHere || _lapsChanged || now - known.At >= LapsEvery) && Interlocked.Exchange(ref _busy, 1) == 0)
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
                        _known = Work(key, slots, classNumber, offMeta, keep, car, nowRoute);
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
            foreach (var slot in view.Slots)
            {
                var tile = new RaceTile { Slot = slot, Closed = slot.IsCircuit };
                if (slot.Route != null)
                {
                    if (known.Lines.TryGetValue(slot.Route.id, out var line)) tile.Line = line;
                    tile.Points = slot.Route.shape;
                    var mine = known.Times.Where(t => t.CarOrdinal == car && t.RouteId == slot.Route.id && t.IsLap == slot.Route.IsCircuit).ToList();
                    if (mine.Count > 0) tile.Best = mine.Min(t => t.Seconds);
                    if (slot.State == RaceState.Now && tuneHere && known.Key == key) tile.Tune = known.Tune;
                }
                board.Tiles.Add(tile);
            }
            if (board.ShowPicks && known.Key == key)
                foreach (var row in known.Picks)
                {
                    var (name, guess, unnamed) = NameOf(row.CarOrdinal);
                    board.Picks.Add(new CarPickLine { Row = row, Name = name, Guess = guess, Unnamed = unnamed, Meta = known.Meta.Contains(row.CarOrdinal) });
                }
            return board;
        }

        /// <summary>
        /// A car's name for the picks, kept until a link or the laps change (a car corrected shows at once).
        /// Only a name the app can stand by (2026-12-12): a link a screen or the player proved shows its name,
        /// a guess from the save's tunes a "?" after it, and a guess the number's own laps contradict (an
        /// S2 car in 110 laps of class A) or no link at all the number ("Car no. 77").
        /// </summary>
        private (string name, bool guess, bool unnamed) NameOf(int ordinal)
        {
            var version = _garage.LinksVersion;
            var driven = _garage.DrivenVersion;
            if (version != _namesVersion || driven != _namesDriven)
            {
                _names.Clear();
                _namesVersion = version;
                _namesDriven = driven;
            }
            if (_names.TryGetValue(ordinal, out var known)) return known;
            var name = _carName(ordinal);
            var link = _garage.LinkOf(ordinal);
            var guess = link != null && CarLinkSource.IsGuess(link.Source);
            if (name.Length > 0 && guess && link != null && _garage.Check(_catalog.Catalog)?.Doubtful(ordinal, link.CarId) == true) name = "";
            known = name.Length == 0 ? (T.Format("car.number", ordinal), false, true) : (name, guess, false);
            _names[ordinal] = known;
            return known;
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
        private Known Work(string key, IReadOnlyList<RaceSlot> slots, int classNumber, bool offMeta, Dictionary<string, List<(double x, double y)>>? keep, int car, RouteShape? nowRoute)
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
            var check = _garage.Check(catalog);
            bool IsMeta(int ordinal)
            {
                var id = catalog == null ? null : garage.Ordinals.CarOf(ordinal);
                if (id == null) return false;
                // A guess the number's laps contradict is not that car: its meta tag would be another car's.
                if (CarLinkSource.IsGuess(garage.Ordinals.SourceOf(ordinal)) && check?.Doubtful(ordinal, id) == true) return false;
                return catalog!.TunesFor(id).Any(t => (t.tier == "meta-plus" || t.tier == "meta") && (letter == null || t.cls == letter));
            }
            // A tune of the car driven last for the race on now, as the demo's card says it (2026-12-19); none for a car the app cannot stand by.
            known.TuneCar = car;
            known.TuneRoute = nowRoute?.id ?? "";
            var carId = car == 0 ? null : garage.Ordinals.CarOf(car);
            if (carId != null && CarLinkSource.IsGuess(garage.Ordinals.SourceOf(car)) && check?.Doubtful(car, carId) == true) carId = null;
            known.Tune = RaceTune.Of(catalog, carId, garage.Applied(car), letter, RaceSurfaces.Of(nowRoute));
            foreach (var ordinal in known.Times.Select(t => t.CarOrdinal).Distinct())
                if (IsMeta(ordinal)) known.Meta.Add(ordinal);
            known.Picks = CarPick.Rank(known.Times, slots, classNumber, offMeta ? known.Meta.Contains : (Func<int, bool>?)null);
            // Which name each pick gets (2026-12-12): the number, the site's car id and the link's source only.
            if (known.Picks.Count > 0)
                Note("car picks for class " + (letter ?? "?") + ": " + string.Join(", ", known.Picks.Take(8).Select(r =>
                {
                    var link = garage.Ordinals.LinkOf(r.CarOrdinal);
                    if (link == null) return r.CarOrdinal + " unlinked";
                    var doubtful = CarLinkSource.IsGuess(link.Source) && check?.Doubtful(r.CarOrdinal, link.CarId) == true;
                    return r.CarOrdinal + " " + link.CarId + " (" + link.Source + (doubtful ? ", contradicted by its laps: number shown" : "") + ")";
                })));
            return known;
        }
    }
}
