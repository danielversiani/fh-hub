using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using ForzaPaddock.Core.Presets;
using ForzaPaddock.Core.Telemetry;
using ForzaPaddock.Core.Training;

namespace ForzaPaddock.App.Training
{
    /// <summary>
    /// The records list's file and its keeping (ADR-0036, item 8). The first time, the list is built from the laps the
    /// player recorded, oldest first; from then on, from records.json and every lap that finishes (recorded or not).
    /// Everything runs on a thread of its own at low priority: the telemetry thread only hands the lap over, and the
    /// reading of the stored laps waits while the game is in front (the owner's frames come first). Writes are put
    /// together, at most one every <see cref="WriteEveryMs"/>, and one more on closing.
    /// </summary>
    internal sealed class RecordsStore : IDisposable
    {
        public const int WriteEveryMs = 2000;

        /// <summary>Where the list is.</summary>
        public enum Stage
        {
            Loading,
            /// <summary>Reading the stored laps (<see cref="Done"/> of <see cref="Total"/>).</summary>
            Building,
            Ready,
            /// <summary>records.json was written by a newer app: shown as unreadable, never written over.</summary>
            Newer,
        }

        /// <summary>Why the list is kept in memory only and never written (the page says so).</summary>
        public enum Hold
        {
            None,
            /// <summary>
            /// The laps folder could not be read: writing would move the newest lap read past laps never read, which
            /// would then never be. The next start tries again.
            /// </summary>
            LapsUnread,
            /// <summary>records.json is there but could not be read, or was damaged and could not be put aside: it is never written over.</summary>
            FileKept,
        }

        private readonly LapStore _laps;
        private readonly RouteMatcher _matcher;
        private readonly string _file;
        private readonly bool _saves;
        private readonly object _gate = new object();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly ConcurrentQueue<(LapFacts facts, bool takeBack)> _incoming = new ConcurrentQueue<(LapFacts, bool)>();
        /// <summary>The stored laps the build read: a lap that also came live while it ran is not counted twice.</summary>
        private HashSet<string> _built = new HashSet<string>(StringComparer.Ordinal);
        private RecordBook _book = new RecordBook();
        private Thread? _thread;
        private volatile bool _stop;
        private volatile bool _paused;
        private volatile int _version;
        private volatile int _done;
        private volatile int _total;
        private volatile Stage _state = Stage.Loading;
        private volatile Hold _hold = Hold.None;
        private bool _dirty;
        private int _lastWrite = Environment.TickCount;

        public RecordsStore(LapStore laps, RouteMatcher matcher, string file, bool saves)
        {
            _laps = laps;
            _matcher = matcher;
            _file = file;
            _saves = saves;
        }

        public Stage State => _state;
        public int Done => _done;
        public int Total => _total;
        /// <summary>The damaged file was put aside under this name ("" when none was).</summary>
        public string SetAside { get; private set; } = "";

        /// <summary>Why the list is not written (<see cref="Hold.None"/> when it is), and the system's message.</summary>
        public Hold Held => _hold;

        public string HoldDetail { get; private set; } = "";

        /// <summary>Grows with each change, so the page knows when to draw the list again.</summary>
        public int Version => _version;

        /// <summary>The reading of the stored laps waits while this is true (the window sets it: the game in front).</summary>
        public bool Paused
        {
            get => _paused;
            set => _paused = value;
        }

        public void Start()
        {
            if (_thread != null) return;
            _thread = new Thread(Run) { IsBackground = true, Name = "Lap records", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        /// <summary>A lap or run finished (TelemetryHub.LapDone, on the telemetry thread): only its line is thinned here.</summary>
        public void OnLapDone(RecordedLap lap, string file) => Take(LapFacts.From(lap, file), takeBack: false);

        /// <summary>A rewind across the line took a lap back (TelemetryHub.LapTakenBack).</summary>
        public void OnLapTakenBack(RecordedLap lap) => Take(LapFacts.From(lap, ""), takeBack: true);

        private void Take(LapFacts? facts, bool takeBack)
        {
            if (facts == null || _state == Stage.Newer) return;
            _incoming.Enqueue((facts, takeBack));
            _wake.Set();
        }

        /// <summary>The records that fell, newest first (copies: the page may keep them).</summary>
        public List<RecordRow> Rows()
        {
            lock (_gate) return _book.Rows.Select(r => r.Copy()).ToList();
        }

        /// <summary>The routes: kind, length, start and the game's route found by their shape (copies, without their lines).</summary>
        public Dictionary<int, RecordRoute> Routes()
        {
            lock (_gate)
                return _book.Routes.ToDictionary(r => r.id, r => new RecordRoute
                {
                    id = r.id, isLap = r.isLap, distance = r.distance, metres = r.metres, game = r.game, named = r.named,
                    line = r.line != null && r.line.Count > 0 ? new List<float[]> { (float[])r.line[0].Clone() } : new List<float[]>(),
                });
        }

        public void Dispose()
        {
            _stop = true;
            _wake.Set();
            if (_thread != null && !_thread.Join(3000)) return;
            Drain();
            Flush();
        }

        /// <summary>Writes the file now when something changed; the text is made outside the lock.</summary>
        public void Flush()
        {
            RecordsFile? copy = null;
            lock (_gate)
            {
                if (_dirty && _state == Stage.Ready && _saves && _hold == Hold.None)
                {
                    copy = Snapshot(_book.File);
                    _dirty = false;
                }
            }
            if (copy == null) return;
            try
            {
                Paths.WriteText(_file, RecordsJson.Write(copy));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                lock (_gate) _dirty = true;
            }
            _lastWrite = Environment.TickCount;
        }

        /// <summary>
        /// A copy to write while laps keep coming: the bests and rows are copied (the book changes them in place), the
        /// routes' lines are shared (the book only ever replaces a line, never changes one).
        /// </summary>
        private static RecordsFile Snapshot(RecordsFile file) => new RecordsFile
        {
            lastAt = file.lastAt,
            routes = (file.routes ?? new List<RecordRoute>()).Select(r => new RecordRoute
            {
                id = r.id, isLap = r.isLap, distance = r.distance, metres = r.metres, line = r.line, game = r.game, named = r.named,
            }).ToList(),
            bests = (file.bests ?? new List<RecordBest>()).Select(b => b.Copy()).ToList(),
            rows = (file.rows ?? new List<RecordRow>()).Select(r => r.Copy()).ToList(),
        };

        private void Run()
        {
            try
            {
                Load();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Never past this thread, which would close the app and its overlays (mid-race, maybe): the list goes on
                // with the laps that finish, unsaved, and the next start tries again.
                HoldOn(Hold.LapsUnread, e);
                _state = Stage.Ready;
                _version++;
            }
            while (!_stop)
            {
                Drain();
                NameRoutes();
                if (Environment.TickCount - _lastWrite >= WriteEveryMs) Flush();
                _wake.WaitOne(WriteEveryMs);
            }
        }

        /// <summary>The laps handed over since, in order.</summary>
        private void Drain()
        {
            if (_state != Stage.Ready) return;
            while (_incoming.TryDequeue(out var item))
            {
                var (facts, takeBack) = item;
                lock (_gate)
                {
                    if (takeBack)
                    {
                        if (!_book.TakeBack(facts)) continue;
                    }
                    else
                    {
                        // Read from its file by the build already.
                        if (facts.File.Length > 0 && _built.Remove(facts.File)) continue;
                        _book.Add(facts);
                    }
                    _dirty = true;
                }
                _version++;
            }
        }

        /// <summary>The file, or the stored laps the first time; then the laps recorded since the file's newest.</summary>
        private void Load()
        {
            string? text = null;
            if (File.Exists(_file))
            {
                try
                {
                    text = File.ReadAllText(_file, Encoding.UTF8);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // There, but not readable now (another program has it): built again from the laps for this session,
                    // never written over it.
                    HoldOn(Hold.FileKept, e);
                }
            }
            else text = Pending();
            RecordsFile? file = null;
            if (text != null)
            {
                file = RecordsJson.Read(text, out var problem);
                if (problem == RecordsProblem.Newer)
                {
                    _state = Stage.Newer;
                    while (_incoming.TryDequeue(out _))
                    {
                    }
                    _version++;
                    return;
                }
                if (file == null && _saves)
                {
                    // Damaged, or not ours: kept aside, never deleted, and the list built again from the laps.
                    var aside = Path.Combine(Path.GetDirectoryName(_file)!, "records.bad-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");
                    try
                    {
                        File.Move(_file, aside);
                        SetAside = Path.GetFileName(aside);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        // Not put aside: then never written over either ("nunca apagado").
                        HoldOn(Hold.FileKept, e);
                    }
                }
            }
            var book = new RecordBook(file);
            List<LapInfo> stored;
            try
            {
                stored = _laps.List();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
            {
                // The folder gone between the look and the listing, or not ours to read: what the file has, and the laps
                // that finish, unsaved (see Hold.LapsUnread).
                stored = new List<LapInfo>();
                HoldOn(Hold.LapsUnread, e);
            }
            stored.Reverse();
            // Only the laps after the newest read (a lap a rewind took back counts as read: RecordBook.Unread).
            var todo = stored.Where(l => book.Unread(l.recordedAt)).ToList();
            _total = todo.Count;
            _done = 0;
            _state = Stage.Building;
            _version++;
            var built = new HashSet<string>(StringComparer.Ordinal);
            foreach (var info in todo)
            {
                while (_paused && !_stop) Thread.Sleep(500);
                if (_stop) return;
                var facts = Read(_laps, info.file);
                if (facts != null)
                {
                    book.Add(facts);
                    built.Add(info.file);
                }
                _done++;
                if (_done % 10 == 0) _version++;
            }
            lock (_gate)
            {
                _book = book;
                _built = built;
                _dirty = true;
            }
            _state = Stage.Ready;
            _version++;
            Drain();
            Flush();
        }

        /// <summary>The facts of a stored lap, or null when it cannot be read.</summary>
        public static LapFacts? Read(LapStore laps, string file)
        {
            try
            {
                var text = laps.Read(file);
                var lap = text == null ? null : Json.Read<RecordedLap>(text);
                return lap == null ? null : LapFacts.From(lap, file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.Serialization.SerializationException
                                      || e is System.Xml.XmlException || e is ArgumentException || e is InvalidOperationException || e is OverflowException)
            {
                // A file that is not a lap after all: skipped, like one that cannot be read.
                return null;
            }
        }

        /// <summary>
        /// records.json as left by a write that stopped between taking the old file away and putting the new one in its
        /// place (TextFile writes the whole new file first, under ".tmp"): used only when it reads as a records file.
        /// </summary>
        private string? Pending()
        {
            var text = Paths.ReadText(_file + ".tmp");
            return text != null && RecordsJson.Read(text, out var problem) != null && problem == RecordsProblem.None ? text : null;
        }

        private void HoldOn(Hold hold, Exception e)
        {
            HoldDetail = T.SystemError(e);
            _hold = hold;
            _version++;
        }

        /// <summary>The game's route of each route not worked out yet, by its shape (the lap list's rule), outside the lock.</summary>
        private void NameRoutes()
        {
            if (_state != Stage.Ready || _matcher.Count == 0) return;
            var signature = _matcher.Signature;
            List<(int id, bool isLap, List<float[]> line)> todo;
            lock (_gate)
                todo = _book.Routes.Where(r => r.named != signature && r.line != null).Select(r => (r.id, r.isLap, r.line!)).ToList();
            if (todo.Count == 0) return;
            var found = new List<(int id, List<float[]> line, string game)>();
            foreach (var (id, isLap, line) in todo)
            {
                if (_stop) return;
                var points = line.Select(p => ((double)p[1], (double)p[2])).ToList();
                found.Add((id, line, _matcher.Match(points, isLap, out _)?.id ?? ""));
            }
            lock (_gate)
            {
                foreach (var (id, line, game) in found)
                {
                    var route = _book.Route(id);
                    // A longer lap may have given the route another line meanwhile: worked out again next time.
                    if (route == null || !ReferenceEquals(route.line, line)) continue;
                    route.game = game;
                    route.named = signature;
                }
                _dirty = true;
            }
            _version++;
        }
    }
}
